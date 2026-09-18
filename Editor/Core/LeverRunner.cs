using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// The one place that decides which levers run, records what each reported, and hands that
    /// record to the guard. The recorded outcome is the link between "the lever said it did
    /// nothing" and "the build fails" — without it the guard could only check a static list.
    /// </summary>
    public static class LeverRunner
    {
        /// <summary>Every lever in the project, validated and ordered.</summary>
        public static IReadOnlyList<IWebSlimLever> Discover()
        {
            var levers = new List<IWebSlimLever>();

            foreach (var type in TypeCache.GetTypesDerivedFrom<IWebSlimLever>())
            {
                if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
                    continue;

                // A lever is constructed by the runner, so it needs a public parameterless
                // constructor. Test doubles built by hand do not have one and must not be picked
                // up by a real build — but a real lever missing one is a mistake, so it is named.
                if (type.GetConstructor(Type.EmptyTypes) == null)
                {
                    UnityEngine.Debug.Log($"[WebSlim] Skipping '{type.FullName}': a lever needs a " +
                        "public parameterless constructor to be discovered.");
                    continue;
                }

                levers.Add((IWebSlimLever)Activator.CreateInstance(type));
            }

            return Order(levers);
        }

        /// <summary>
        /// Validation and ordering on an injected set. <c>TypeCache</c> cannot see types declared
        /// inside a test method, so the tests inject their fakes here instead.
        /// </summary>
        internal static IReadOnlyList<IWebSlimLever> Order(IEnumerable<IWebSlimLever> levers)
        {
            var ordered = levers
                .OrderBy(lever => lever.Order)
                .ThenBy(lever => lever.Id, StringComparer.Ordinal)
                .ToList();

            foreach (var group in ordered.GroupBy(lever => lever.Id, StringComparer.Ordinal))
            {
                if (group.Count() < 2)
                    continue;

                var types = string.Join(" and ", group.Select(lever => lever.GetType().FullName));

                // Two levers claiming the same id make the guard's attribution meaningless: a
                // violation could no longer name which lever stopped paying.
                throw new BuildFailedException(
                    $"[WebSlim] Two levers claim id '{group.Key}': {types}. Ids are the catalogue " +
                    "names and must be unique.");
            }

            return ordered;
        }

        public static LeverRunRecord Run(WebSlimContext context) => Run(context, Discover());

        internal static LeverRunRecord Run(WebSlimContext context, IReadOnlyList<IWebSlimLever> levers)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (levers == null)
                throw new ArgumentNullException(nameof(levers));

            var log = context.Log;
            var record = new LeverRunRecord();

            log.Verbose($"Lever run: target {context.Target}, " +
                $"{(context.IsDevelopmentBuild ? "development" : "release")} build, " +
                $"{context.Settings.Describe()}.");

            if (context.LeversOff)
            {
                log.Info($"WEBSLIM_LEVERS_OFF=1 — running 0 of {levers.Count} levers (zero point build).");

                foreach (var lever in levers)
                    record.Record(lever.Id, LeverOutcome.SkippedByConfig);

                // A zero-point build is supposed to contain every denied asset.
                record.GuardEnabled = false;
                return record;
            }

            foreach (var lever in levers)
                _RunOne(context, lever, record);

            _AppendUserDenyPatterns(context, record);
            _LogSummary(context, record, levers.Count);

            return record;
        }

        private static void _RunOne(WebSlimContext context, IWebSlimLever lever, LeverRunRecord record)
        {
            var log = context.Log;

            if (context.Settings.IsDisabled(lever.Id))
            {
                log.Verbose($"{lever.Id} '{lever.Title}' is disabled in settings.");
                record.Record(lever.Id, LeverOutcome.SkippedByConfig);
                return;
            }

            if (lever.IsSupported(context) == false)
            {
                log.Verbose($"{lever.Id} '{lever.Title}' does not apply to this project.");
                record.Record(lever.Id, LeverOutcome.SkippedByPrecondition);
                return;
            }

            var watch = Stopwatch.StartNew();
            LeverOutcome outcome;

            try
            {
                outcome = lever.Apply(context);
            }
            catch (Exception exception)
            {
                // A half-applied lever produces a build nobody can attribute, so this is a build
                // failure rather than a warning.
                log.Error($"{lever.Id} '{lever.Title}' threw: {exception}");
                throw new BuildFailedException(
                    $"[WebSlim] Lever {lever.Id} '{lever.Title}' failed: {exception.Message}");
            }

            watch.Stop();
            record.Record(lever.Id, outcome);
            log.Verbose($"{lever.Id} '{lever.Title}' -> {outcome} in {watch.ElapsedMilliseconds} ms.");

            if (outcome == LeverOutcome.NothingToDo)
            {
                // The line whose absence cost a day on 2026-09-18.
                log.Warn($"{lever.Id} '{lever.Title}' changed nothing. Either it is already applied " +
                    "or the thing it targets no longer exists — verify before trusting the build size.");
                return;
            }

            if (outcome != LeverOutcome.Applied)
                return;

            var declared = 0;

            foreach (var entry in lever.ExpectedAbsent(context) ?? Enumerable.Empty<Guard.DenyListEntry>())
            {
                record.Deny(entry);
                declared++;
            }

            if (declared == 0)
                log.Warn($"{lever.Id} reports Applied but declares nothing the guard can check.");
        }

        private static void _AppendUserDenyPatterns(WebSlimContext context, LeverRunRecord record)
        {
            foreach (var pattern in context.Settings.ExtraDenyPatterns)
            {
                if (string.IsNullOrWhiteSpace(pattern))
                    continue;

                record.Deny(new Guard.DenyListEntry(pattern, "user", "listed in WebSlimSettings.extraDenyPatterns"));
            }
        }

        private static void _LogSummary(WebSlimContext context, LeverRunRecord record, int total)
        {
            var outcomes = record.Outcomes;
            var counts = Enum.GetValues(typeof(LeverOutcome))
                .Cast<LeverOutcome>()
                .Select(outcome => $"{outcome} {outcomes.Values.Count(value => value == outcome)}");

            context.Log.Info($"Levers: {total} discovered, {string.Join(", ", counts)}, " +
                $"{record.ActiveDenyList.Count} deny pattern(s) active.");
        }
    }
}
