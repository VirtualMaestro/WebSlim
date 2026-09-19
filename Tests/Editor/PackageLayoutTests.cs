using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;
using UnityEngine;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// Keeps the assembly split honest. The whole point of it is that the core installs into a
    /// project that has neither URP, nor TextMeshPro, nor the Web Stripping Tool; the day someone
    /// adds a reference to the core assembly, that stops being true and this test says so.
    /// </summary>
    public sealed class PackageLayoutTests
    {
        private const string PackageRoot = "Packages/com.virtualmaestro.webslim";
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
                "neither URP, nor TextMeshPro, nor the Web Stripping Tool.");
        }

        [Serializable]
        private sealed class AsmdefShape
        {
            public string[] references;
            public string[] defineConstraints;
        }
    }
}
