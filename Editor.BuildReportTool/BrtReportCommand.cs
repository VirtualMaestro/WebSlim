using System;
using System.IO;
using UnityEditor;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.BuildReportTool
{
    /// <summary>
    /// Generates a Build Report Tool report from a finished build log, under the name of the build
    /// step.
    /// <para>
    /// This exists because the sink alone cannot do it. BRT reads a build out of an editor
    /// <i>log</i>, and the engine appends the <c>Build Report</c> section to that log only after the
    /// build callbacks have run — so during a build there is nothing there to read. The report has
    /// to be a separate step over the finished log, which is what this is.
    /// </para>
    /// <para>
    /// Without this entry point the adapter's three hard-won workarounds are dead code: the reports
    /// that reach disk are named from BRT's own session timestamp instead of the step, which is the
    /// exact failure they were written to prevent.
    /// </para>
    /// </summary>
    public static class BrtReportCommand
    {
        [MenuItem("Tools/WebSlim/Generate Build Report From Log")]
        public static void Generate()
        {
            var log = new WebSlimLog();
            var logPath = Environment.GetEnvironmentVariable(BrtReportSink.LogPathVariable);

            if (string.IsNullOrEmpty(logPath))
            {
                log.Error("WEBSLIM_BUILD_LOG is not set. Point it at the build step's log, for " +
                    "example 'Builds/logs/step17-build.Editor.log', and set WEBSLIM_REPORT_NAME to " +
                    "the step name.");
                return;
            }

            if (File.Exists(logPath) == false)
            {
                log.Error($"Build log '{logPath}' does not exist.");
                return;
            }

            // A null report is correct here: the build is over, and everything the sink needs comes
            // from the log and from the environment.
            new BrtReportSink().Write(null, null, WebSlimSettings.Resolve().ReportDirectory);
        }
    }
}
