using System;
using System.IO;
using System.Linq;
using Unity.Web.Stripping.Editor;
using UnityEditor;
using UnityEngine;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Levers;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.WebStripping
{
    /// <summary>
    /// The profile → strip loop for L2, driven from the menu or from batchmode.
    /// <para>
    /// Judge the result by the wasm size, never by the exit code: when the tool cannot do its job it
    /// logs an error, returns <c>false</c>, and batchmode still exits 0.
    /// </para>
    /// </summary>
    public static class SubmoduleStrippingTool
    {
        public const string StripModeVariable = "WEBSLIM_STRIP_MODE";

        private const string SettingsPath = "Assets/DefaultSubmoduleStrippingSettings.asset";
        private const string LeverId = "L2";

        // wasm2023's feature set, which is what the build was compiled with. The input fails to
        // validate if it uses anything outside it, and then the pass is skipped rather than guessed.
        private const string WasmFeatures = "--enable-sign-ext --enable-nontrapping-float-to-int " +
            "--enable-bulk-memory --enable-simd --enable-exception-handling --enable-mutable-globals";

        private static string WasmOptPath => ExternalProcess.WebBuildTool("Emscripten", "binaryen", "bin", "wasm-opt");

        /// <summary>
        /// A release build the strip pass can actually work on. The tool maps wasm functions to
        /// submodules through the debug symbols and fails with "Build is missing debug information"
        /// on a <c>debugSymbolMode = Off</c> build. The strip pass drops the symbols again, so the
        /// shipped wasm carries none.
        /// </summary>
        [MenuItem("Tools/WebSlim/Submodule Stripping/Build For Stripping")]
        public static void BuildForStripping()
        {
            _PrepareForStripping();

            try
            {
                WebSlimBuild.Run();
            }
            finally
            {
                // Cleared here, not by the strip pass: those are separate editor sessions in
                // batchmode, and an interactive editor must not carry the symbols into the next
                // ordinary build.
                WebSlimSession.KeepDebugSymbols = false;
            }
        }

        [MenuItem("Tools/WebSlim/Submodule Stripping/Build + Add Profiling")]
        public static void BuildAndInstrument()
        {
            var log = new WebSlimLog();

            _PrepareForStripping();
            var built = false;

            try
            {
                built = WebSlimBuild.Run() != null;
            }
            finally
            {
                WebSlimSession.KeepDebugSymbols = false;
            }

            if (built == false)
                return;

            var build = _Build(log);

            if (build == null)
                return;

            if (WebBuildProcessor.InstrumentBuild(build))
                log.Info($"L2: profiling overlay added to '{WebSlimBuild.DefaultOutputPath}'. Serve " +
                    "the folder, play through every feature, then save the downloaded report to " +
                    $"'{SubmoduleProfileResolver.VersionedPath(WebSlimSettings.Resolve().SubmoduleStripping, Application.unityVersion)}'.");
            else
                log.Error("L2: InstrumentBuild failed — see the messages above.");
        }

        [MenuItem("Tools/WebSlim/Submodule Stripping/Strip From Report")]
        public static void StripFromReport()
        {
            var log = new WebSlimLog();
            var options = WebSlimSettings.Resolve().SubmoduleStripping;

            if (SubmoduleProfileResolver.TryResolve(
                    Environment.GetEnvironmentVariable(SubmoduleProfileResolver.EnvironmentVariable),
                    options, Application.unityVersion, File.Exists, out var profilePath,
                    out var refusal) == false)
            {
                log.Error(refusal);
                return;
            }

            var profile = SubmoduleProfile.Parse(File.ReadAllText(profilePath));

            if (profile == null)
            {
                log.Error($"L2: '{profilePath}' is not a submodule profiling report.");
                return;
            }

            if (SubmoduleProfileResolver.VersionInFileName(profilePath) == null)
            {
                // The cross-version check reads the version out of the filename, so a profile named
                // anything else slips past it entirely. Say so rather than letting the silence read
                // as a pass.
                log.Warn($"L2: '{profilePath}' does not name an editor version, so it cannot be " +
                    "checked against this editor. Name profiles " +
                    $"submodule_report-<version>.json — replaying one recorded on another version " +
                    "strips the wrong things and says nothing.");
            }

            var mismatch = SubmoduleProfileResolver.VersionMismatch(profilePath, Application.unityVersion);

            if (mismatch != null)
            {
                log.Error($"L2: '{profilePath}' is a profile for Unity {mismatch}, and this editor " +
                    $"is {Application.unityVersion}. The submodule taxonomy changes between minor " +
                    "releases — 184 submodules with 50 used became 165 with 67 used across one " +
                    "upgrade — so replaying it would strip the wrong things and say nothing. " +
                    "Re-record the profile.");
                return;
            }

            var build = _Build(log);

            if (build == null)
                return;

            var settings = AssetDatabase.LoadAssetAtPath<SubmoduleStrippingSettings>(SettingsPath)
                ?? SubmoduleStrippingSettings.Create(SettingsPath);

            var unused = profile.Unused;
            var release = Environment.GetEnvironmentVariable(StripModeVariable) == "release" ||
                options.ReleaseMode;

            settings.SubmodulesToStrip = unused.ToList();
            settings.OptimizeCodeAfterStripping = true;
            settings.RemoveEmbeddedDebugSymbols = true;

            // LogError keeps a stripped call visible in the browser console without killing the
            // player, at the cost of shipping functions.json/labels.json (~13 MB). It is the
            // default here on purpose: a first run should surface an unplayed path as a log line,
            // not a dead build.
            settings.MissingSubmoduleErrorHandling = release
                ? MissingSubmoduleErrorHandlingType.Ignore
                : MissingSubmoduleErrorHandlingType.LogError;
            settings.Save();

            var before = _WasmBytes();

            log.Verbose($"L2: profile '{profilePath}', {profile.Submodules.Count} submodule(s) " +
                $"known to it, {profile.UsedCount} used, {unused.Count} unused. Mode " +
                $"{(release ? "release (Ignore)" : "test (LogError)")}. wasm before {before:N0} B.");

            bool stripped;

            try
            {
                stripped = WebBuildProcessor.StripBuild(build, settings);
            }
            finally
            {
                // The Embedded symbols the strip pass needs would otherwise leak into the next
                // build (+2.2 MB of wasm), so the release value goes back as soon as they are
                // spent — including when the strip throws or the check below fails the run.
                WebSlimSession.KeepDebugSymbols = false;
                PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
                AssetDatabase.SaveAssets();
            }

            _RequireShrunkWasm(log, stripped, before, _WasmBytes());
            _OptimizeAgain(log, options);
            _Recompress(log);
        }

        /// <summary>
        /// One more <c>wasm-opt -Oz</c> over the stripped wasm. The tool already runs its own pass
        /// straight after it removes functions. The whole -Oz pipeline over that output was still
        /// worth −41,937 B on the wire on 6000.6.2f1 (4,812,241 to 4,770,304 B), and every demo of
        /// the reference project played. <c>--converge</c> added only −185 B for twelve minutes,
        /// so this is a single pass. If the pass fails, the stripped wasm stays as it is.
        /// </summary>
        private static void _OptimizeAgain(WebSlimLog log, SubmoduleStrippingProfileSettings options)
        {
            if (options.SecondOptimizePass == false)
            {
                log.Verbose("L2: second -Oz pass off (submoduleStripping.secondOptimizePass).");
                return;
            }

            if (PlayerSettings.WebGL.wasm2023 == false)
            {
                log.Info("L2: second -Oz pass skipped. It enables wasm2023's feature set, and this " +
                    "build is not wasm2023.");
                return;
            }

            var wasm = _WasmFiles().SingleOrDefault();

            if (wasm == null)
            {
                log.Warn("L2: second -Oz pass skipped: no single wasm file in the build.");
                return;
            }

            var compressed = BrotliRecompressor.IsBrotliFile(wasm);

            if (compressed == false && wasm.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase) == false)
            {
                log.Info("L2: second -Oz pass skipped. The wasm is gzip-compressed, and the pass reads " +
                    "only Brotli or uncompressed files.");
                return;
            }

            var input = wasm + ".webslim-in";
            var output = wasm + ".webslim-out";
            var packed = wasm + ".webslim-packed";

            try
            {
                if (compressed && BrotliRecompressor.Decompress(wasm, input, log) == false)
                    return;

                if (compressed == false)
                    File.Copy(wasm, input, true);

                if (ExternalProcess.Run(WasmOptPath, $"\"{input}\" -o \"{output}\" {WasmFeatures} -Oz",
                        log, LeverId) == false)
                {
                    log.Warn("L2: second -Oz pass failed; the stripped wasm is kept as it is.");
                    return;
                }

                if (compressed && BrotliRecompressor.Compress(output, packed, BrotliRecompressor.UnityWindow,
                        BrotliRecompressor.HasUnityMarker(wasm), log) == false)
                    return;

                if (compressed == false)
                    File.Copy(output, packed, true);

                var before = new FileInfo(wasm).Length;
                var after = new FileInfo(packed).Length;

                if (after >= before)
                {
                    log.Info($"L2: second -Oz pass: {before:N0} to {after:N0} B, not smaller; kept the " +
                        "stripped wasm.");
                    return;
                }

                File.Copy(packed, wasm, true);
                log.Info($"L2: second -Oz pass: wasm {before:N0} to {after:N0} B ({after - before:N0} B).");

                var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out _);
                record?.Note($"L2 second -Oz pass wasm {before:N0} to {after:N0} B");
                record?.Save(LeverRunRecord.DefaultPath);
            }
            finally
            {
                File.Delete(input);
                File.Delete(output);
                File.Delete(packed);
            }
        }

        /// <summary>
        /// L9 once the wasm is final. The strip pass, and the second -Oz pass after it, write the
        /// wasm with Unity's window, so the recompression that ran after the build is undone here.
        /// </summary>
        private static void _Recompress(WebSlimLog log)
        {
            var settings = WebSlimSettings.Resolve();

            if (settings.IsDisabled(BrotliRecompressor.LeverId))
            {
                log.Verbose($"{BrotliRecompressor.LeverId}: disabled in this project.");
                return;
            }

            BrotliRecompressor.Recompress(WebSlimBuild.DefaultOutputPath, settings.BrotliWindow, log);
        }

        /// <summary>
        /// Throws when the strip did not do what it said. This is the whole reason the check exists:
        /// the tool logs an error, returns <c>false</c>, and batchmode still exits 0 — so a CI run
        /// reading exit codes sees a green build with an unstripped wasm. An exception out of an
        /// <c>-executeMethod</c> entry point is what makes the run fail; in an interactive editor it
        /// is a console error and nothing else.
        /// </summary>
        private static void _RequireShrunkWasm(WebSlimLog log, bool stripped, long before, long after)
        {
            var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out _);

            if (stripped == false)
            {
                record?.Note("L2 strip reported failure");
                record?.Save(LeverRunRecord.DefaultPath);

                throw new WebSlimStripFailedException(
                    "[WebSlim] L2: StripBuild reported failure — see the messages above. The " +
                    "stripping tool lets batchmode exit 0 after this, so the run is failed here " +
                    "instead.");
            }

            if (after >= before)
            {
                record?.Note($"L2 stripped nothing: wasm {before:N0} B unchanged");
                record?.Save(LeverRunRecord.DefaultPath);

                throw new WebSlimStripFailedException(
                    $"[WebSlim] L2: the wasm did not shrink ({before:N0} B before, {after:N0} B " +
                    "after) although the strip reported success. Judge this lever by the wasm size, " +
                    "never by the exit code.");
            }

            log.Info($"L2: wasm {before:N0} to {after:N0} B " +
                $"({after - before:N0} B, {(after - before) * 100.0 / before:F1} %).");

            record?.Note($"L2 wasm {before:N0} to {after:N0} B");
            record?.Save(LeverRunRecord.DefaultPath);
        }

        private static void _PrepareForStripping()
        {
            _DeleteStaleBackups(new WebSlimLog());

            // L1 runs as a build callback and would set the symbols back to Off mid-build.
            WebSlimSession.KeepDebugSymbols = true;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Embedded;
            PlayerSettings.WebGL.enableSubmoduleStrippingCompatibility = true;
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Deletes the stripping tool's backup of the previous build before a new one is made.
        /// <para>
        /// <c>StripBuild</c> treats an existing <c>WebGL.wasm.unityweb.bak</c> as "this build was
        /// stripped before" and restores it over the wasm it was given, then strips that. The
        /// backup lives in <c>Library/</c>, in a folder named after the build GUID. The tool
        /// deletes it before a rebuild only when <c>build-guid.txt</c> is still in the output
        /// folder. If the output folder was deleted and the project is unchanged (so the GUID is
        /// the same), the new build is silently replaced by the previous one. Measured on
        /// 6000.6.2f1: a fresh 8,032,634 B wasm was stripped from the previous build's
        /// 8,022,646 B backup, and the log still reported the fresh size as "before".
        /// </para>
        /// </summary>
        private static void _DeleteStaleBackups(WebSlimLog log)
        {
            var root = Path.Combine("Library", "com.unity.web.stripping-tool");

            if (Directory.Exists(root) == false)
                return;

            var pattern = Path.GetFileName(WebSlimBuild.DefaultOutputPath) + "-*";

            foreach (var folder in Directory.GetDirectories(root, pattern))
            {
                foreach (var backup in Directory.GetFiles(folder, "*.bak"))
                {
                    File.Delete(backup);
                    log.Verbose($"L2: deleted the previous build's backup '{backup}' before a new build.");
                }
            }
        }

        /// <summary>
        /// The build list persisted in <c>UserSettings/</c> loses the build GUID between editor
        /// sessions (<c>m_BuildGuid</c> serializes as <c>{}</c>), which points the tool at an empty
        /// backup folder and forgets that the build is instrumented. <c>UpdateBuild</c> re-reads
        /// <c>build-guid.txt</c> and the <c>Build/</c> folder, so it is called every time.
        /// </summary>
        private static WebBuildReport _Build(WebSlimLog log)
        {
            var build = WebBuildReportList.Instance.UpdateBuild(WebSlimBuild.DefaultOutputPath);

            if (build == null)
                log.Error($"L2: '{WebSlimBuild.DefaultOutputPath}' is not registered with the " +
                    "stripping tool. Build once with the package installed first.");

            return build;
        }

        private static long _WasmBytes() => _WasmFiles().Sum(file => new FileInfo(file).Length);

        private static string[] _WasmFiles()
        {
            var directory = Path.Combine(WebSlimBuild.DefaultOutputPath, "Build");

            if (Directory.Exists(directory) == false)
                return Array.Empty<string>();

            return Directory.GetFiles(directory, "*.wasm*", SearchOption.AllDirectories);
        }
    }
}
