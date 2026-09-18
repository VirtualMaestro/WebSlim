using UnityEditor.Build.Reporting;

namespace WebSlim.BuildLevers.Reporting
{
    /// <summary>
    /// An extra report written alongside the core markdown. Sinks are discovered by
    /// <c>TypeCache</c> and are best-effort: one that throws is logged and skipped, never allowed
    /// to fail a build. This is the seam optional tooling plugs into — the core assembly knows
    /// this interface and nothing about who implements it.
    /// </summary>
    public interface IReportSink
    {
        /// <summary>Stable identifier, used in log lines when the sink fails.</summary>
        string Id { get; }

        void Write(BuildReport report, PackedAssetIndex index, string outputDirectory);
    }
}
