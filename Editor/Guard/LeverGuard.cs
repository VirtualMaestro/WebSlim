using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.Guard
{
    /// <summary>
    /// Fails the build when an asset a lever reported removing is still in the player.
    /// <para>
    /// This is the gap the package exists to close. There were already tests for "do not break a
    /// lever's precondition" and none for "the lever still pays" — and on 2026-09-18 every
    /// precondition test passed while L7 silently did nothing for three weeks.
    /// </para>
    /// <para>
    /// The guard reads only the run record and the build report. It never re-runs a lever and never
    /// touches project state, so it is safe on any build, including one made by hand.
    /// </para>
    /// </summary>
    public sealed class LeverGuard : IPostprocessBuildWithReport
    {
        private const string GuardReportName = "webslim-guard.md";

        public int callbackOrder => 2000;

        public void OnPostprocessBuild(BuildReport report)
        {
            var log = new WebSlimLog();
            var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out var failure);

            if (record == null)
            {
                // A warning, never a crash — but also never silence: a guard that did not run is
                // exactly the class of failure this package is about.
                log.Warn($"Guard: could not read '{LeverRunRecord.DefaultPath}': {failure}. Skipping.");
                return;
            }

            if (record.GuardEnabled == false)
            {
                log.Info("Guard disabled for this build (levers off).");
                return;
            }

            var deny = record.ActiveDenyList;
            var index = PackedAssetIndex.From(report);

            foreach (var entry in deny)
                log.Verbose($"Guard pattern `{entry.Pattern}` owned by {entry.LeverId}.");

            var violations = FindViolations(index.BySourceAsset, deny);
            var appliedLevers = record.Outcomes.Count(pair => pair.Value == LeverOutcome.Applied);

            if (violations.Count == 0)
            {
                log.Info($"Guard: {deny.Count} deny patterns from {appliedLevers} applied levers, " +
                    "0 violations.");
                return;
            }

            Enforce(violations, record, WebSlimSettings.Resolve(), log);
        }

        /// <summary>
        /// Reporting and severity, split from the callback so the "FailBuild throws, WarnOnly does
        /// not" contract can be tested without a real build.
        /// </summary>
        internal static void Enforce(IReadOnlyList<GuardViolation> violations, LeverRunRecord record,
            WebSlimSettings settings, WebSlimLog log)
        {
            var text = _Describe(violations, record);

            // Written before throwing, so a CI run that only keeps artifacts still has the evidence.
            _WriteGuardReport(settings.ReportDirectory, text, log);

            if (settings.GuardSeverity == GuardSeverity.WarnOnly)
            {
                log.Error(text);
                return;
            }

            throw new BuildFailedException(text);
        }

        /// <summary>
        /// Matching, split out from the callback because <c>BuildReport</c> cannot be constructed
        /// in a test.
        /// </summary>
        internal static IReadOnlyList<GuardViolation> FindViolations(
            IReadOnlyDictionary<string, long> packed, IEnumerable<DenyListEntry> deny)
        {
            var violations = new List<GuardViolation>();

            if (packed == null || deny == null)
                return violations;

            foreach (var entry in deny)
            {
                // Summed per pattern, not per path: a budget is about how much of the build this
                // pattern still accounts for, and two matching paths each under it are not a pass.
                var matches = packed.Where(pair => entry.Matches(pair.Key)).ToArray();
                var total = matches.Sum(pair => pair.Value);

                if (total <= entry.MaxPackedBytes)
                    continue;

                foreach (var match in matches)
                    violations.Add(new GuardViolation(entry.Pattern, entry.LeverId, entry.Reason,
                        match.Key, match.Value, entry.MaxPackedBytes));
            }

            return violations;
        }

        private static string _Describe(IReadOnlyList<GuardViolation> violations, LeverRunRecord record)
        {
            var titles = _TitlesById();
            var text = new StringBuilder();

            text.AppendLine($"[WebSlim] Guard: {violations.Count} asset(s) a lever reported removing " +
                "are still in the player.");

            foreach (var violation in violations)
            {
                var title = titles.TryGetValue(violation.LeverId, out var known) ? known : violation.LeverId;
                text.AppendLine($"  - {violation.Describe(title)}");
            }

            text.AppendLine();
            text.AppendLine("Lever outcomes for this build: " + string.Join(", ",
                record.Outcomes.Select(pair => $"{pair.Key}={pair.Value}")));

            return text.ToString();
        }

        private static Dictionary<string, string> _TitlesById()
        {
            var titles = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var lever in LeverRunner.Discover())
                titles[lever.Id] = lever.Title;

            return titles;
        }

        private static void _WriteGuardReport(string directory, string text, WebSlimLog log)
        {
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, GuardReportName), text);
            }
            catch (Exception exception)
            {
                log.Warn($"Guard: could not write '{GuardReportName}' into '{directory}': " +
                    $"{exception.Message}. The message above is the only copy.");
            }
        }

        /// <summary>
        /// "What is this guard actually checking" must be answerable without reading code.
        /// </summary>
        [MenuItem("Tools/WebSlim/Explain Last Guard Run")]
        public static void ExplainLastRun()
        {
            var log = new WebSlimLog();
            var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out var failure);

            if (record == null)
            {
                log.Warn($"No lever run record at '{LeverRunRecord.DefaultPath}': {failure}. " +
                    "Temp/ is wiped when a batchmode editor quits, so run a build from this editor first.");
                return;
            }

            var text = new StringBuilder();
            text.AppendLine($"Guard {(record.GuardEnabled ? "enabled" : "disabled (levers off)")}.");
            text.AppendLine("Lever outcomes:");

            foreach (var pair in record.Outcomes)
                text.AppendLine($"  {pair.Key}: {pair.Value}");

            text.AppendLine($"Deny list ({record.ActiveDenyList.Count} pattern(s)):");

            foreach (var entry in record.ActiveDenyList)
                text.AppendLine($"  {entry.Pattern}  [{entry.LeverId}] {entry.Reason}");

            log.Info(text.ToString());
        }
    }
}
