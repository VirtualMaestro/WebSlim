using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WebSlim.BuildLevers.Reporting
{
    /// <summary>
    /// The package's spine: no lever may be believed without it. One markdown file per build
    /// holding the build summary, the size-deciding player settings that are invisible otherwise,
    /// the bytes actually on disk, and the biggest packed assets.
    /// <para>
    /// Report writing is observation, not a build step. Nothing in here throws out to the caller —
    /// a failed write costs the numbers, it must not cost the build.
    /// </para>
    /// </summary>
    public static class SizeReport
    {
        private const string Tag = "[WebSlim]";
        private const int TopAssetCount = 40;

        /// <summary>
        /// Extensions holding an already-compressed payload. <c>.unityweb</c> is the one that
        /// matters and the one that is easy to miss: Unity names the compressed files <c>.br</c>
        /// only when <c>decompressionFallback</c> is <b>off</b>. With the fallback on, the same
        /// Brotli payload ships as <c>.unityweb</c>, and a filter looking for <c>.br</c> reports a
        /// fully compressed build as having zero compressed bytes.
        /// </summary>
        private static readonly string[] CompressedExtensions = { ".br", ".gz", ".unityweb" };

        /// <summary>
        /// Writes the report to <paramref name="outputPath"/> and returns the markdown, or
        /// <c>null</c> when it could not be written. Works for a failed build too — that is
        /// exactly when the numbers are wanted.
        /// </summary>
        public static string Write(BuildReport report, string outputPath)
        {
            if (report == null)
                throw new ArgumentNullException(nameof(report));

            if (string.IsNullOrEmpty(outputPath))
                throw new ArgumentException("An output path is required.", nameof(outputPath));

            var index = PackedAssetIndex.From(report);
            var summary = report.summary;
            var text = new StringBuilder();

            _AppendHeader(text, summary);
            var onDisk = _AppendOutputFiles(text, summary.outputPath);
            _AppendPackedAssets(text, index);
            _AppendGraphicsSettingsStripping(text);
            EngineModules.Append(text, EngineModules.From(report));

            var markdown = text.ToString();

            if (_TryWrite(outputPath, markdown) == false)
                return null;

            Debug.Log($"{Tag} Size report: Build/ {onDisk.TotalBytes:N0} B, " +
                $"wasm {onDisk.WasmBytes:N0} B, .data {onDisk.DataBytes:N0} B, " +
                $"{index.BySourceAsset.Count} packed source assets " +
                $"({index.TotalPackedBytes:N0} B attributed, " +
                $"{index.UnattributedBytes:N0} B generated). Written to '{outputPath}'.");

            RunSinks(report, index, Path.GetDirectoryName(outputPath));

            return markdown;
        }

        private static bool _TryWrite(string outputPath, string markdown)
        {
            try
            {
                var directory = Path.GetDirectoryName(outputPath);

                if (string.IsNullOrEmpty(directory) == false)
                    Directory.CreateDirectory(directory);

                File.WriteAllText(outputPath, markdown);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"{Tag} Could not write the size report to '{outputPath}': " +
                    $"{exception.Message}. The build itself is unaffected.");
                return false;
            }
        }

        /// <summary>
        /// Internal rather than private so the "a throwing sink does not fail the build" contract
        /// can be tested: <c>BuildReport</c> is not constructible, so the test drives this directly
        /// with a null report.
        /// </summary>
        internal static void RunSinks(BuildReport report, PackedAssetIndex index, string outputDirectory)
        {
            foreach (var type in TypeCache.GetTypesDerivedFrom<IReportSink>())
            {
                if (type.IsAbstract || type.IsInterface)
                    continue;

                IReportSink sink = null;

                try
                {
                    sink = (IReportSink)Activator.CreateInstance(type);
                    sink.Write(report, index, outputDirectory);
                }
                catch (Exception exception)
                {
                    var id = sink?.Id ?? type.FullName;
                    Debug.LogError($"{Tag} Report sink '{id}' failed: {exception.Message}");
                }
            }
        }

        private static void _AppendHeader(StringBuilder text, BuildSummary summary)
        {
            text.AppendLine("# Web size report");
            text.AppendLine();
            text.AppendLine($"- Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            text.AppendLine($"- Unity: {Application.unityVersion}");
            text.AppendLine($"- Result: {summary.result}");
            text.AppendLine($"- Duration: {summary.totalTime}");
            text.AppendLine($"- Errors: {summary.totalErrors}, warnings: {summary.totalWarnings}");
            text.AppendLine($"- Output: `{summary.outputPath}`");
            text.AppendLine($"- BuildReport total size: {_Format(summary.totalSize)}");
            text.AppendLine("- Managed stripping: " +
                $"{PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL)}");
            text.AppendLine(
                $"- IL2CPP: {PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL)} / " +
                $"{PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.WebGL)}");
            text.AppendLine($"- Engine code stripping: {PlayerSettings.stripEngineCode}");
            text.AppendLine($"- Compression: {PlayerSettings.WebGL.compressionFormat}, " +
                $"decompression fallback: {PlayerSettings.WebGL.decompressionFallback}");
            text.AppendLine($"- Exception support: {PlayerSettings.WebGL.exceptionSupport}");
            text.AppendLine($"- Debug symbols: {PlayerSettings.WebGL.debugSymbolMode}");
            text.AppendLine();
        }

        /// <summary>
        /// The only numbers that matter for hosting: what is on disk after the build. The
        /// BuildReport counts uncompressed payload, so this roll-up is the figure a size target is
        /// measured against.
        /// </summary>
        private static OnDiskTotals _AppendOutputFiles(StringBuilder text, string outputPath)
        {
            text.AppendLine("## Output files on disk");
            text.AppendLine();

            if (string.IsNullOrEmpty(outputPath) || Directory.Exists(outputPath) == false)
            {
                text.AppendLine($"`{outputPath}` does not exist — the build produced no output.");
                text.AppendLine();
                return default;
            }

            var files = new DirectoryInfo(outputPath)
                .GetFiles("*", SearchOption.AllDirectories)
                .OrderByDescending(file => file.Length)
                .ToArray();

            var totals = new OnDiskTotals(
                files.Sum(file => file.Length),
                files.Where(file => _IsPayload(file, ".wasm")).Sum(file => file.Length),
                files.Where(file => _IsPayload(file, ".data")).Sum(file => file.Length));

            var compressed = files
                .Where(file => CompressedExtensions.Contains(file.Extension.ToLowerInvariant()))
                .Sum(file => file.Length);

            text.AppendLine($"{files.Length} file(s), {_Format((ulong)totals.TotalBytes)} total.");
            text.AppendLine();
            text.AppendLine($"Compressed ({string.Join(" / ", CompressedExtensions.Select(e => $"`{e}`"))}) " +
                $"share: {_Format((ulong)compressed)}");
            text.AppendLine();

            text.AppendLine("### By extension");
            text.AppendLine();
            text.AppendLine("| Extension | Files | Size |");
            text.AppendLine("|---|---:|---:|");
            foreach (var group in files
                .GroupBy(file => string.IsNullOrEmpty(file.Extension) ? "(none)" : file.Extension)
                .Select(group => new
                {
                    Extension = group.Key,
                    Count = group.Count(),
                    Size = group.Sum(file => file.Length)
                })
                .OrderByDescending(entry => entry.Size))
            {
                text.AppendLine($"| `{group.Extension}` | {group.Count} | " +
                    $"{_Format((ulong)group.Size)} |");
            }

            text.AppendLine();
            text.AppendLine("### Every file");
            text.AppendLine();
            text.AppendLine("| File | Size |");
            text.AppendLine("|---|---:|");

            var rootLength = Path.GetFullPath(outputPath).Length;
            foreach (var file in files)
            {
                var relative = file.FullName
                    .Substring(rootLength)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace('\\', '/');
                text.AppendLine($"| `{relative}` | {_Format((ulong)file.Length)} |");
            }

            text.AppendLine();
            return totals;
        }

        /// <summary>
        /// Matches the payload by name rather than by extension, because the shipped file is
        /// <c>Build.wasm.br</c> or <c>Build.wasm.unityweb</c> as often as it is <c>Build.wasm</c>.
        /// </summary>
        private static bool _IsPayload(FileInfo file, string marker) =>
            file.Name.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0;

        private static void _AppendPackedAssets(StringBuilder text, PackedAssetIndex index)
        {
            var count = index.BySourceAsset.Count;

            text.AppendLine($"## Packed player assets — {count} source(s), " +
                $"{_Format((ulong)index.TotalPackedBytes)} total");
            text.AppendLine();
            text.AppendLine("These are **uncompressed** bytes. An asset lever is judged on the " +
                "compressed delta, and the ratio runs from 6:1 to 3.5:1 by content — a 100 KB drop " +
                "here is worth anywhere from 17 KB to 29 KB on disk.");
            text.AppendLine();
            text.AppendLine($"Generated content with no source asset: " +
                $"{_Format((ulong)index.UnattributedBytes)}.");
            text.AppendLine();
            text.AppendLine("Addressables content is built separately and never appears here — it " +
                "shows up in the on-disk listing under `StreamingAssets/aa/` instead.");
            text.AppendLine();
            text.AppendLine($"### Top {Math.Min(TopAssetCount, count)}");
            text.AppendLine();
            text.AppendLine("| Source asset | Packed size |");
            text.AppendLine("|---|---:|");

            foreach (var entry in index.Largest(TopAssetCount))
                text.AppendLine($"| `{entry.Key}` | {_Format((ulong)entry.Value)} |");

            text.AppendLine();
        }

        /// <summary>
        /// SRP Core dumps which IRenderPipelineGraphicsSettings survived stripping into Temp/, and
        /// Temp/ is wiped when a batchmode editor quits — so the dump is copied into the report.
        /// This is the evidence L3 is judged on (DEC-006): the tool verifies its own effect rather
        /// than trusting settings.
        /// </summary>
        private static void _AppendGraphicsSettingsStripping(StringBuilder text)
        {
            const string dumpPath = "Temp/graphics-settings-stripping.json";

            text.AppendLine("## Graphics settings stripping (SRP Core dump)");
            text.AppendLine();

            if (File.Exists(dumpPath) == false)
            {
                text.AppendLine($"`{dumpPath}` was not written by this build.");
                text.AppendLine();
                return;
            }

            text.AppendLine("```json");
            text.AppendLine(File.ReadAllText(dumpPath).TrimEnd());
            text.AppendLine("```");
            text.AppendLine();
        }

        private static string _Format(ulong bytes)
        {
            if (bytes >= 1024UL * 1024UL)
                return $"{bytes / (1024.0 * 1024.0):F2} MB ({bytes:N0} B)";

            if (bytes >= 1024UL)
                return $"{bytes / 1024.0:F1} KB ({bytes:N0} B)";

            return $"{bytes:N0} B";
        }

        private readonly struct OnDiskTotals
        {
            public OnDiskTotals(long totalBytes, long wasmBytes, long dataBytes)
            {
                TotalBytes = totalBytes;
                WasmBytes = wasmBytes;
                DataBytes = dataBytes;
            }

            public long TotalBytes { get; }
            public long WasmBytes { get; }
            public long DataBytes { get; }
        }
    }
}
