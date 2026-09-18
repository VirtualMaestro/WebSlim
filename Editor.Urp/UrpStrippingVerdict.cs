using System.IO;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Urp
{
    /// <summary>
    /// Settles whether L3 still pays, and corrects the run record before the guard reads it.
    /// <para>
    /// L3 cannot know its own outcome when it runs: its strippers are called later, while Core
    /// serializes the global settings. So it reports <c>Applied</c> to arm them, and this callback
    /// — ordered ahead of the guard — asks the strippers what they actually removed. Nothing
    /// removed means <c>NothingToDo</c>, the Phase 2 warning fires, and L3's deny entries are
    /// dropped so the guard does not fail a build over assets no lever removed.
    /// </para>
    /// </summary>
    public sealed class UrpStrippingVerdict : IPostprocessBuildWithReport
    {
        private const string LeverId = "L3";
        private const string CoreDumpPath = "Temp/graphics-settings-stripping.json";

        /// <summary>Ahead of <c>LeverGuard</c> at 2000, so the guard sees the corrected record.</summary>
        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport report)
        {
            var log = new WebSlimLog();
            var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out var failure);

            if (record == null)
            {
                log.Warn($"L3 verdict: no run record at '{LeverRunRecord.DefaultPath}': {failure}.");
                return;
            }

            if (record.Outcomes.TryGetValue(LeverId, out var outcome) == false ||
                outcome != LeverOutcome.Applied)
                return;

            var stripped = UrpStripSession.Stripped()
                .Where(line => string.IsNullOrWhiteSpace(line) == false)
                .Distinct()
                .ToArray();

            log.Verbose(File.Exists(CoreDumpPath)
                ? $"L3 verdict: Core's stripping dump is at '{CoreDumpPath}'."
                : $"L3 verdict: Core wrote no stripping dump at '{CoreDumpPath}' for this build.");

            if (stripped.Length > 0)
            {
                log.Info($"L3 removed {stripped.Length} URP resource container(s): " +
                    $"{string.Join(", ", stripped)}.");

                // L3 declares nothing the guard can check, so the container list is the only
                // record of what it did.
                record.Note($"L3 removed {stripped.Length} container(s): {string.Join(", ", stripped)}");
                record.Save(LeverRunRecord.DefaultPath);
                return;
            }

            log.Warn($"{LeverId} 'URP resource containers' changed nothing on this URP version. " +
                "Either it is already applied or the containers it targets no longer exist — " +
                "verify before trusting the build size.");

            record.SetOutcome(LeverId, LeverOutcome.NothingToDo);
            record.RemoveDenyEntriesOwnedBy(LeverId);
            record.Save(LeverRunRecord.DefaultPath);
        }
    }
}
