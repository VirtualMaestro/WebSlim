using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Urp.Tests
{
    public sealed class ShaderVariantLeverTests
    {
        private const string ScratchDirectory = "Assets/WebSlimPreconditionProbeTests";

        private WebSlimSettings _settings;

        [SetUp]
        public void CreateSettings() => _settings = ScriptableObject.CreateInstance<WebSlimSettings>();

        [TearDown]
        public void DestroySettings() => Object.DestroyImmediate(_settings);

        [Test]
        public void DefaultSet_ExcludesSpriteLitDefault()
        {
            // Sprite-Lit-Default and Mesh2D-Lit-Default are the default sprite materials of the 2D
            // renderer. Clearing their variants stops ordinary sprites rendering, which is a far
            // bigger blast radius than the lights this lever is aimed at.
            Assert.That(ShaderVariantSettings.DefaultShaderNames,
                Does.Not.Contain("Sprite-Lit-Default"));
            Assert.That(ShaderVariantSettings.DefaultShaderNames,
                Does.Not.Contain("Mesh2D-Lit-Default"));
            Assert.That(ShaderVariantSettings.DefaultShaderNames, Does.Contain("Hidden/Light2D"));
        }

        [Test]
        public void PreconditionNotAcknowledged_IsNotSupported()
        {
            // The precondition test file does exist for this project, so this exercises the second
            // gate: the acknowledgement.
            var path = _settings.ShaderVariants.PreconditionTestPath;

            if (File.Exists(path) == false)
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                    "L4 refused.*does not exist"));
            else
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                    "L4 refused.*preconditionAcknowledged"));

            Assert.That(new ShaderVariantLever().IsSupported(_Context()), Is.False,
                "An unacknowledged L4 is a silent renderer bug waiting for someone to add a light.");
        }

        /// <summary>
        /// The regression test for the defect a foreign project found: the file is there, the file
        /// is not a test, and L4 used to take the first fact for the second. The scratch folder has
        /// no asmdef, which is exactly the shape the generator's default path produces in a project
        /// whose tests live elsewhere.
        /// </summary>
        [Test]
        public void PreconditionTestOutsideATestAssembly_IsNotSupported()
        {
            Directory.CreateDirectory(ScratchDirectory);
            var path = ScratchDirectory + "/WebSlimPreconditionTests.cs";
            File.WriteAllText(path, "// not compiled into any test assembly");

            try
            {
                _SetPreconditionPath(path);

                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                    "L4 refused.*never runs"));

                Assert.That(new ShaderVariantLever().IsSupported(_Context()), Is.False,
                    "A precondition test in a predefined assembly is never collected by the Test " +
                    "Runner, so L4 would be clearing variants on the strength of a file nobody runs.");
            }
            finally
            {
                File.Delete(path);
                Directory.Delete(ScratchDirectory, true);
                AssetDatabase.Refresh();
            }
        }

        [Test]
        public void ConfiguredShader_ClearsData()
        {
            var data = _Data(3);

            // Drives the stripper through its own decision surface; Shader and ShaderSnippetData
            // cannot be constructed meaningfully in a test, so the session's two predicates are
            // what is asserted.
            Assert.That(ShaderVariantSession.IsConfigured("Hidden/Light2D"), Is.True);
            Assert.That(ShaderVariantSession.IsConfigured("Sprite-Lit-Default"), Is.False,
                "An unconfigured shader must be left alone.");

            ShaderVariantSession.Reset();
            ShaderVariantSession.RecordCleared("Hidden/Light2D", data.Count);

            Assert.That(ShaderVariantSession.Cleared()["Hidden/Light2D"], Is.EqualTo(3));

            ShaderVariantSession.Reset();
        }

        [Test]
        public void ClearedCounts_SumPerShaderAcrossSnippets()
        {
            ShaderVariantSession.Reset();
            ShaderVariantSession.RecordCleared("Hidden/Light2D", 512);
            ShaderVariantSession.RecordCleared("Hidden/Light2D", 512);

            Assert.That(ShaderVariantSession.Cleared()["Hidden/Light2D"], Is.EqualTo(1024),
                "A shader is compiled once per snippet; the counts have to add up or the recorded " +
                "effect understates what was removed.");

            ShaderVariantSession.Reset();
        }

        [Test]
        public void NeverCompiledShaders_AreReported()
        {
            ShaderVariantSession.Reset();
            var cleared = new Dictionary<string, int> { ["Hidden/Light2D"] = 1024 };

            Assert.That(ShaderVariantSession.NeverCompiled(cleared),
                Does.Contain("Hidden/ShadowProjected2D"),
                "A configured shader that never appeared in the build is how a lever list rots.");
        }

        /// <summary>
        /// preconditionTestPath is a serialized field with no setter — it is host configuration, not
        /// an API — so the test reaches it the way the inspector does.
        /// </summary>
        private void _SetPreconditionPath(string path)
        {
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty("shaderVariants.preconditionTestPath").stringValue = path;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(_settings.ShaderVariants.PreconditionTestPath, Is.EqualTo(path),
                "The rest of this test is meaningless if the path did not actually change.");
        }

        private WebSlimContext _Context() =>
            new WebSlimContext(BuildTarget.WebGL, false, _settings, new WebSlimLog(), false);

        private static IList<ShaderCompilerData> _Data(int count) =>
            new List<ShaderCompilerData>(new ShaderCompilerData[count]);
    }
}
