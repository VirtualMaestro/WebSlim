using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// A Web player build plus the size report, so the lever loop can be driven from batchmode
    /// without a host-project entry point. Ordinary builds made any other way still run every lever
    /// and the guard — those are build callbacks — this only exists so the package's own tools can
    /// say "build, then do the thing".
    /// </summary>
    public static class WebSlimBuild
    {
        public const string DefaultOutputPath = "Builds/WebGL";

        public const string ReportName = "webgl-size-report.md";

        /// <summary>Null when the build could not be started; otherwise the report, failed or not.</summary>
        public static BuildReport Run(string outputPath = DefaultOutputPath)
        {
            var log = new WebSlimLog();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                log.Error($"Active build target is '{EditorUserBuildSettings.activeBuildTarget}', " +
                    "not WebGL. Switch the platform in File > Build Profiles first.");
                return null;
            }

            var scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                log.Error("No enabled scenes in EditorBuildSettings — nothing to build.");
                return null;
            }

            log.Info($"Building WebGL into '{outputPath}' from {scenes.Length} enabled scene(s).");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            });

            // Written for a failed build too — that is exactly when the numbers are wanted.
            var reportDirectory = WebSlimSettings.Resolve().ReportDirectory;
            SizeReport.Write(report, System.IO.Path.Combine(reportDirectory, ReportName));

            if (report.summary.result == BuildResult.Succeeded)
                log.Info($"Build succeeded in {report.summary.totalTime}.");
            else
                log.Error($"Build finished with result '{report.summary.result}' " +
                    $"({report.summary.totalErrors} error(s)). A partial report was still written.");

            return report;
        }
    }
}
