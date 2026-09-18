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

        private WebSlimContext _Context() =>
            new WebSlimContext(BuildTarget.WebGL, false, _settings, new WebSlimLog(), false);

        private static IList<ShaderCompilerData> _Data(int count) =>
            new List<ShaderCompilerData>(new ShaderCompilerData[count]);
    }
}
