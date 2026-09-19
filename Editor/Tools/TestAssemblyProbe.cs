using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// Answers one question: is this script path compiled into an assembly the EditMode Test Runner
    /// collects?
    /// <para>
    /// L4's precondition test is the host project's file, and until 0.3.0 both the generator that
    /// writes it and the lever that requires it checked only that a file existed at the path. A path
    /// is not a test. Writing it into a folder no test asmdef governs puts it in a predefined
    /// assembly, which the Test Runner never collects: it compiles, the generator logs success, the
    /// lever sees the file and runs, and L4 ships believing it is guarded. Observed in a real
    /// project on 2026-09-19 — 329 tests ran and the fixture was not one of them.
    /// </para>
    /// <para>
    /// The walk below is not an approximation of Unity's rule, it is the rule: a script belongs to
    /// the assembly of the nearest <c>.asmdef</c> at or above it, and to a predefined assembly when
    /// there is none.
    /// </para>
    /// </summary>
    public static class TestAssemblyProbe
    {
        /// <summary>
        /// The reference every EditMode test assembly declares; without it the Test Runner has no
        /// way to collect the fixture, whatever else the assembly contains.
        /// </summary>
        public const string TestRunnerReference = "UnityEditor.TestRunner";

        /// <summary>Production entry point: the real file system, and a refusal fit for a log line.</summary>
        public static bool IsCoveredByTestAssembly(string assetPath, out string refusal) =>
            IsCoveredByTestAssembly(assetPath, _FilesIn, File.ReadAllText, out refusal);

        /// <summary>
        /// Seam for the tests. <paramref name="filesIn"/> lists a directory's files and must return
        /// an empty array for a directory that does not exist; <paramref name="readText"/> reads one
        /// of them.
        /// </summary>
        public static bool IsCoveredByTestAssembly(string assetPath, Func<string, string[]> filesIn,
            Func<string, string> readText, out string refusal)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
                throw new ArgumentException("A path is required.", nameof(assetPath));

            if (filesIn == null)
                throw new ArgumentNullException(nameof(filesIn));

            if (readText == null)
                throw new ArgumentNullException(nameof(readText));

            if (_IsUnderAssets(assetPath) == false)
            {
                refusal = $"'{assetPath}' is not under 'Assets/'. The precondition test guards this " +
                    "project's own content, so it has to live in this project, in an assembly its " +
                    "own test run collects.";

                return false;
            }

            if (TryFindNearestAsmdef(assetPath, filesIn, out var asmdefPath, out refusal) == false)
                return false;

            if (IsEditModeTestAssembly(readText(asmdefPath)) == false)
            {
                refusal = $"'{assetPath}' is compiled into '{asmdefPath}', which is not an EditMode " +
                    $"test assembly: it does not both reference '{TestRunnerReference}' and target " +
                    "the Editor platform only. The Test Runner never collects a fixture from it, so " +
                    "the file would sit there looking like a guard and guarding nothing. Point " +
                    "shaderVariants.preconditionTestPath at a folder governed by an EditMode test " +
                    "asmdef.";

                return false;
            }

            refusal = null;

            return true;
        }

        /// <summary>
        /// Walks up from the script's own folder, exactly as Unity assigns scripts to assemblies.
        /// An <c>.asmref</c> found on the way is a refusal rather than a resolution: it redirects the
        /// folder into an assembly named by GUID, and guessing which one is how a check starts being
        /// wrong quietly.
        /// </summary>
        public static bool TryFindNearestAsmdef(string assetPath, Func<string, string[]> filesIn,
            out string asmdefPath, out string refusal)
        {
            asmdefPath = null;
            refusal = null;

            var directory = _Parent(assetPath);

            while (string.IsNullOrEmpty(directory) == false)
            {
                var files = filesIn(directory) ?? Array.Empty<string>();

                var asmref = files.FirstOrDefault(file =>
                    file.EndsWith(".asmref", StringComparison.OrdinalIgnoreCase));

                if (asmref != null)
                {
                    refusal = $"'{directory}' is redirected by '{asmref}', which names its assembly " +
                        "by GUID. Whether that assembly is a test assembly cannot be read off the " +
                        "file, so this check refuses rather than assumes. Put the precondition test " +
                        "in a folder governed by an EditMode test asmdef directly.";

                    return false;
                }

                var asmdef = files.FirstOrDefault(file =>
                    file.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase));

                if (asmdef != null)
                {
                    asmdefPath = asmdef;

                    return true;
                }

                if (_IsAssetsRoot(directory))
                    break;

                directory = _Parent(directory);
            }

            refusal = $"No .asmdef governs '{assetPath}'. Unity compiles it into a predefined " +
                "assembly (Assembly-CSharp or Assembly-CSharp-Editor), and the Test Runner collects " +
                "no fixtures from those. The file would compile, and never run. Point " +
                "shaderVariants.preconditionTestPath at a folder that already holds an EditMode test " +
                "asmdef — the one this project's own EditMode tests live in.";

            return false;
        }

        /// <summary>
        /// Two conditions, both necessary: the Test Runner reference is what makes a fixture
        /// collectable, and the Editor-only platform list is what makes it an EditMode assembly
        /// rather than a PlayMode one. The nunit reference is deliberately not required — an
        /// assembly with <c>overrideReferences</c> off gets it without naming it.
        /// </summary>
        public static bool IsEditModeTestAssembly(string asmdefJson)
        {
            if (string.IsNullOrWhiteSpace(asmdefJson))
                return false;

            AsmdefShape shape;

            try
            {
                shape = JsonUtility.FromJson<AsmdefShape>(asmdefJson);
            }
            catch (ArgumentException)
            {
                // A malformed asmdef is Unity's problem to report; here it simply is not proof of a
                // test assembly, which is the only thing this method is allowed to conclude.
                return false;
            }

            if (shape == null)
                return false;

            var references = shape.references ?? Array.Empty<string>();
            var platforms = shape.includePlatforms ?? Array.Empty<string>();

            var referencesTestRunner = references.Any(reference =>
                string.Equals(reference, TestRunnerReference, StringComparison.Ordinal));

            var editorOnly = platforms.Length == 1 &&
                string.Equals(platforms[0], "Editor", StringComparison.Ordinal);

            return referencesTestRunner && editorOnly;
        }

        private static string[] _FilesIn(string directory) =>
            Directory.Exists(directory) ? Directory.GetFiles(directory) : Array.Empty<string>();

        private static string _Parent(string path)
        {
            var directory = Path.GetDirectoryName(path);

            return string.IsNullOrEmpty(directory) ? null : directory.Replace('\\', '/');
        }

        private static bool _IsUnderAssets(string path) =>
            path.Replace('\\', '/').StartsWith("Assets/", StringComparison.Ordinal);

        private static bool _IsAssetsRoot(string directory) =>
            string.Equals(directory.Replace('\\', '/').TrimEnd('/'), "Assets", StringComparison.Ordinal);

        [Serializable]
        private sealed class AsmdefShape
        {
            public string[] references;
            public string[] includePlatforms;
        }
    }
}
