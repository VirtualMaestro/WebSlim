using System.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Urp
{
    /// <summary>
    /// Turns L4's armed <c>Applied</c> into the honest outcome, and records what it actually
    /// cleared. The guard cannot check a cleared variant list by asset presence, so this number is
    /// the only evidence L4 leaves behind.
    /// </summary>
    public sealed class ShaderVariantVerdict : IPostprocessBuildWithReport
    {
        private const string LeverId = "L4";

        /// <summary>Ahead of <c>LeverGuard</c> at 2000, so the guard sees the corrected record.</summary>
        public int callbackOrder => 1001;

        public void OnPostprocessBuild(BuildReport report)
        {
            var log = new WebSlimLog();
            var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out var failure);

            if (record == null)
            {
                log.Warn($"L4 verdict: no run record at '{LeverRunRecord.DefaultPath}': {failure}.");
                return;
            }

            if (record.Outcomes.TryGetValue(LeverId, out var outcome) == false ||
                outcome != LeverOutcome.Applied)
                return;

            var cleared = ShaderVariantSession.Cleared();

            foreach (var stale in ShaderVariantSession.NeverCompiled(cleared))
                log.Warn($"L4: '{stale}' was never compiled in this build; the entry may be stale.");

            if (cleared.Count == 0)
            {
                log.Warn($"{LeverId} 'Shader variant stripping' changed nothing. None of the " +
                    "configured shaders was compiled in this build — verify before trusting the " +
                    "build size.");

                record.SetOutcome(LeverId, LeverOutcome.NothingToDo);
                record.Save(LeverRunRecord.DefaultPath);
                return;
            }

            var total = cleared.Values.Sum();
            var detail = string.Join(", ", cleared
                .OrderByDescending(pair => pair.Value)
                .Select(pair => $"{pair.Key} {pair.Value}"));

            log.Info($"L4 cleared {total} shader variant(s) across {cleared.Count} shader(s): {detail}.");

            record.Note($"L4 cleared {total} shader variant(s): {detail}");
            record.Save(LeverRunRecord.DefaultPath);
        }
    }
}
