using System;
using System.IO;
using UnityEditor.Build.Reporting;
using UnityEngine;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.BuildReportTool
{
    /// <summary>
    /// Adds Build Report Tool's per-asset tables to the report set when the asset is present. BRT
    /// is what found L5 and L7 — <c>Textures 832.2 KB</c> collapsing to <c>120.2 KB</c> is a BRT
    /// number — so the capability is worth keeping for whoever owns the asset. It is kept here,
    /// behind <c>WEBSLIM_BRT</c>, rather than in the core, so the package stays installable in a
    /// project that does not have it.
    /// <para>
    /// BRT reads a build out of an editor <i>log</i>, not out of the <c>BuildReport</c> object, and
    /// its own post-build hook runs before the engine appends the <c>Build Report</c> section to
    /// that log. So this sink is useful when the report is written as a separate step after the
    /// build, pointed at the build's log through <c>WEBSLIM_BUILD_LOG</c>. Called during the build
    /// itself it finds no build in the log and says so instead of writing a wrong report.
    /// </para>
    /// </summary>
    internal sealed class BrtReportSink : IReportSink
    {
        private const string Tag = "[WebSlim]";
        private const string SinkId = "build-report-tool";
        internal const string LogPathVariable = "WEBSLIM_BUILD_LOG";
        private const string ReportNameVariable = "WEBSLIM_REPORT_NAME";

        /// <summary>
        /// BRT saves one build info file plus these companions, each named
        /// <c>"&lt;prefix&gt;&lt;build info file name&gt;"</c>, and derives the companion names back
        /// from the build info name when opening. Renaming the whole set keeps that intact.
        /// </summary>
        private static readonly string[] CompanionPrefixes =
        {
            "DEP-", "TextureData-", "MeshData-", "PrefabData-", "UBR-"
        };

        public string Id => SinkId;

        public void Write(BuildReport report, PackedAssetIndex index, string outputDirectory)
        {
            // True only while the scripting define is stale — the asset is gone and the detector
            // has not run yet. One log line, not a compile error; see BrtApi.
            if (BrtApi.IsAvailable == false)
            {
                Debug.Log($"{Tag} {Id}: Build Report Tool is not in this project. Its per-asset " +
                    "tables are skipped; the core report is unaffected.");
                return;
            }

            var logPath = Environment.GetEnvironmentVariable(LogPathVariable);

            if (string.IsNullOrEmpty(logPath))
            {
                Debug.Log($"{Tag} {Id}: {LogPathVariable} is not set, so there is no build log to " +
                    "read. Point it at the build step's log to get the per-asset tables.");
                return;
            }

            logPath = logPath.Replace('\\', '/');

            if (File.Exists(logPath) == false)
            {
                Debug.LogError($"{Tag} {Id}: build log '{logPath}' does not exist.");
                return;
            }

            if (BrtApi.DoesEditorLogHaveBuildInfo(logPath) == false)
            {
                Debug.Log($"{Tag} {Id}: no build found in '{logPath}'. The engine appends the " +
                    "Build Report section to the log after the build callbacks run, so generate " +
                    "the report as a separate step against the finished log.");
                return;
            }

            // Always a "reports" subfolder: BRT writes a set of six files per report, and mixing
            // those into the directory that holds the size report makes both unreadable.
            var reportsPath = string.IsNullOrEmpty(outputDirectory)
                ? "Builds/reports"
                : Path.Combine(outputDirectory, "reports");
            var name = _ResolveName(report);

            Debug.Log($"{Tag} {Id}: reading '{logPath}', writing '{name}' into '{reportsPath}'.");

            try
            {
                _Configure(reportsPath);
                _Generate(logPath, reportsPath, name);
            }
            finally
            {
                // Leaves no override behind. A stale one is what made the tool generate a report
                // from one step's log and name it after another.
                BrtApi.EditorLogOverridePath = string.Empty;
            }
        }

        private static void _Generate(string logPath, string reportsPath, string name)
        {
            Directory.CreateDirectory(reportsPath);
            _PrimeSessionData();

            // CreateReport's customEditorLogPath only guards the "does this log have a build in it"
            // check; ReportGenerator.Init then reads Util.UsedEditorLogPath regardless. So the
            // override is not optional — it is how the log gets in, and it has to name the log
            // being processed or the report silently describes a different build.
            BrtApi.EditorLogOverridePath = Path.GetFullPath(logPath).Replace('\\', '/');

            var saved = BrtApi.CreateReport(logPath, reportsPath);

            if (string.IsNullOrEmpty(saved))
            {
                Debug.LogError($"{Tag} Build Report Tool returned no report for log '{logPath}'. " +
                    "Check EditorLogOverridePath and SaveGetBuildReportNow.");
                return;
            }

            Debug.Log($"{Tag} {SinkId}: '{logPath}' -> '{_RenameSet(saved, name)}'.");
        }

        /// <summary>
        /// Puts BRT's session state into the shape report generation expects. Without it,
        /// <c>CreateReport</c> either throws or silently writes nothing.
        /// <para>
        /// <c>SaveGetBuildReportNow()</c> raises <c>ShouldSaveGottenBuildReportNow</c>, which
        /// <c>OnFinishedGetValues</c> checks before saving anything. Normally only the post-build
        /// hook sets it, so outside of a build the generator does all the work and returns null.
        /// </para>
        /// <para>
        /// <c>SaveBuildTime()</c> + <c>SaveBuildTimeDuration()</c> fill in the build time.
        /// <c>Util.HasBuildTime()</c> is true whenever the session file merely <i>exists</i>, but
        /// <c>BuildTimeDuration</c> is written only by a real build, so <c>Init()</c> reaches
        /// <c>TimeSpan.Parse(null)</c> and throws. <c>LoadBuildTime()</c> clears the start time as
        /// it reads it, so this runs before every report, not once.
        /// </para>
        /// </summary>
        private static void _PrimeSessionData()
        {
            BrtApi.SaveGetBuildReportNow();
            BrtApi.SaveBuildTime();
            BrtApi.SaveBuildTimeDuration();
        }

        /// <summary>Reports belong next to the build snapshots, not in Documents/.</summary>
        private static void _Configure(string reportsPath)
        {
            BrtApi.SaveType = BrtApi.SaveTypeCustom;
            BrtApi.BuildReportCustomOutputPath = reportsPath;
        }

        /// <summary>
        /// The name of the step is the name of the report. BRT otherwise derives the filename from
        /// the last build's timestamp in its own session file while reading assets from whatever
        /// log it was pointed at, and the two silently disagree.
        /// </summary>
        private static string _ResolveName(BuildReport report)
        {
            var name = Environment.GetEnvironmentVariable(ReportNameVariable);

            if (string.IsNullOrEmpty(name) == false)
                return name;

            return report == null ? "build" : report.summary.guid.ToString();
        }

        private static string _RenameSet(string buildInfoPath, string name)
        {
            buildInfoPath = buildInfoPath.Replace('\\', '/');

            var folder = Path.GetDirectoryName(buildInfoPath);
            var oldFile = Path.GetFileName(buildInfoPath);
            var newFile = name + ".xml";

            foreach (var prefix in CompanionPrefixes)
                _Move($"{folder}/{prefix}{oldFile}", $"{folder}/{prefix}{newFile}");

            _Move($"{folder}/ExtraData-{Path.GetFileNameWithoutExtension(oldFile)}.txt",
                $"{folder}/ExtraData-{name}.txt");

            var target = $"{folder}/{newFile}";
            _Move(buildInfoPath, target);

            return target;
        }

        private static void _Move(string from, string to)
        {
            if (from == to || File.Exists(from) == false)
                return;

            File.Delete(to);
            File.Move(from, to);
        }
    }
}
