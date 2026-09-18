using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;
using UnityEngine;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// Keeps the Build Report Tool fork honest. The whole point of the three-assembly split is that
    /// the core installs into a project that has neither URP nor Build Report Tool; the day someone
    /// adds a reference to the core assembly, that stops being true and these tests say so.
    /// </summary>
    public sealed class PackageLayoutTests
    {
        private const string PackageRoot = "Packages/com.webslim.buildlevers";
        private const string CoreAssemblyName = "WebSlim.BuildLevers.Editor";

        /// <summary>Assembly-name fragments of the tooling the core must never be linked against.</summary>
        private static readonly string[] OptionalToolingMarkers =
        {
            "BuildReportTool", "Universal", "Rendering", "Stripping"
        };

        /// <summary>
        /// Asserted on the asmdef's declared <c>references</c>, not on
        /// <c>Assembly.assemblyReferences</c>: the latter also lists what Unity auto-references
        /// into every assembly (UnityEngine.UI, the TestRunner assemblies), which no asmdef
        /// controls and which exists in every project anyway.
        /// </summary>
        [Test]
        public void CoreAssembly_DeclaresNoReferences()
        {
            var path = Path.Combine(PackageRoot, "Editor", CoreAssemblyName + ".asmdef");

            Assert.That(File.Exists(path), Is.True, $"'{path}' does not exist.");

            var shape = JsonUtility.FromJson<AsmdefShape>(File.ReadAllText(path));
            var declared = shape.references ?? Array.Empty<string>();

            Assert.That(declared, Is.Empty,
                $"'{CoreAssemblyName}' must reference nothing so the package installs into a bare " +
                "project. It now references: " + string.Join(", ", declared) + ". Move the code " +
                "that needs the reference into an optional assembly gated by versionDefines " +
                "(packages) or defineConstraints (vendored assets).");
        }

        [Test]
        public void CoreAssembly_ResolvesWithoutOptionalTooling()
        {
            var core = CompilationPipeline
                .GetAssemblies(AssembliesType.Editor)
                .FirstOrDefault(assembly => assembly.name == CoreAssemblyName);

            Assert.That(core, Is.Not.Null,
                $"Assembly '{CoreAssemblyName}' was not found among the editor assemblies. The " +
                "package is either not resolved or its asmdef was renamed.");

            var optional = core.assemblyReferences
                .Select(assembly => assembly.name)
                .Where(name => OptionalToolingMarkers.Any(marker =>
                    name.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToArray();

            Assert.That(optional, Is.Empty,
                $"'{CoreAssemblyName}' ended up linked against optional tooling: " +
                string.Join(", ", optional) + ". The core must compile in a project that has " +
                "neither URP, nor Build Report Tool, nor the Web Stripping Tool.");
        }

        [Test]
        public void BrtAdapter_IsConstrainedByDefine()
        {
            var path = Path.Combine(PackageRoot, "Editor.BuildReportTool",
                "WebSlim.BuildLevers.Editor.BuildReportTool.asmdef");

            Assert.That(File.Exists(path), Is.True,
                $"'{path}' does not exist. The Build Report Tool adapter assembly is what keeps BRT " +
                "out of the core; without it the fork is gone.");

            var shape = JsonUtility.FromJson<AsmdefShape>(File.ReadAllText(path));

            Assert.That(shape.defineConstraints, Is.Not.Null.And.Contains("WEBSLIM_BRT"),
                $"'{path}' must declare defineConstraints [\"WEBSLIM_BRT\"]. Without the constraint " +
                "the assembly is compiled in projects that do not have Build Report Tool and its " +
                "dangling assembly reference becomes a compile error.");
        }

        /// <summary>
        /// The adapter reaches Build Report Tool by reflection, not by an assembly reference. A
        /// hard reference deadlocks the project: the scripting define that gates this assembly is
        /// one compile behind the assets, so removing the asset compiles the assembly against a
        /// reference that no longer resolves, and <c>InitializeOnLoad</c> — the only thing that
        /// could clear the define — does not run when compilation fails.
        /// </summary>
        [Test]
        public void BrtAdapter_DeclaresNoReferenceToBuildReportTool()
        {
            var path = Path.Combine(PackageRoot, "Editor.BuildReportTool",
                "WebSlim.BuildLevers.Editor.BuildReportTool.asmdef");

            var shape = JsonUtility.FromJson<AsmdefShape>(File.ReadAllText(path));
            var declared = shape.references ?? Array.Empty<string>();

            Assert.That(declared, Does.Not.Contain("BuildReportTool"),
                "Referencing BuildReportTool directly makes the project uncompilable the moment " +
                "the asset is removed, with no way back. Use BrtApi's reflection facade instead.");
        }

        [Serializable]
        private sealed class AsmdefShape
        {
            public string[] references;
            public string[] defineConstraints;
        }
    }
}
