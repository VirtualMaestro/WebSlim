using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Urp;

namespace WebSlim.BuildLevers.Urp.Tests
{
    public sealed class UrpResourceLeverTests
    {
        [Test]
        public void RuntimeTextures_IsInUnsafeSet()
        {
            // DEC-008. UniversalRenderPipeline.SetupPerFrameShaderConstants dereferences
            // bayerMatrixTex on this container every frame with no null check, so a stripper for
            // it ships a player that dies on the first frame. This test is the tripwire.
            Assert.That(UrpResourceLever.UnsafeContainers,
                Does.Contain("UniversalRenderPipelineRuntimeTextures"),
                "Removing this entry is how a future contributor would ship a player that " +
                "null-dereferences bayerMatrixTex every frame.");
        }

        [Test]
        public void NoStripperExistsForAnUnsafeContainer()
        {
            var stripped = typeof(UrpResourceLever).Assembly.GetTypes()
                .SelectMany(type => type.GetInterfaces())
                .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() ==
                    typeof(UnityEngine.Rendering.IRenderPipelineGraphicsSettingsStripper<>))
                .Select(contract => contract.GetGenericArguments()[0].Name)
                .ToArray();

            foreach (var container in UrpResourceLever.UnsafeContainers)
            {
                Assert.That(stripped, Does.Not.Contain(container),
                    $"A stripper for '{container}' exists. That container must never be stripped.");
            }
        }

        [Test]
        public void WebGpuInGraphicsApis_DisablesVrsStripper()
        {
            Assert.That(UrpResourceLever.CanStripVrs(true), Is.False,
                "Vrs.InitializeResources calls GetRenderPipelineSettings unguarded once compute is " +
                "available, so the container has to stay when WebGPU is a target.");
            Assert.That(UrpResourceLever.CanStripVrs(false), Is.True);
        }

        [Test]
        public void StripUnusedVariantsOff_IsNotSupported()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "L3 skipped.*Strip Unused Variants"));

            Assert.That(UrpResourceLever.IsSupported(BuildTarget.WebGL, false,
                stripUnusedVariants: false, log: new WebSlimLog()), Is.False,
                "With URP's own stripping off, every URP asset-level stripper early-returns, so " +
                "the lever would report Applied and do nothing (RISK-006).");
        }

        [Test]
        public void WebGlReleaseBuildWithStrippingOn_IsSupported()
        {
            Assert.That(UrpResourceLever.IsSupported(BuildTarget.WebGL, false, true, new WebSlimLog()),
                Is.True);
            Assert.That(UrpResourceLever.IsSupported(BuildTarget.WebGL, true, true, new WebSlimLog()),
                Is.False, "A development build keeps the debug shaders.");
        }

        [Test]
        public void StrippedContainers_AreRecordedAndClearedPerRun()
        {
            UrpStripSession.Reset();

            Assert.That(UrpStripSession.Stripped(), Is.Empty,
                "A fresh run must not inherit the previous build's containers, or the L3 verdict " +
                "reports an effect that did not happen this time.");

            UrpStripSession.RecordStripped("UniversalRenderPipelineRuntimeXRResources");

            Assert.That(UrpStripSession.Stripped(),
                Does.Contain("UniversalRenderPipelineRuntimeXRResources"));

            UrpStripSession.Reset();
        }
    }
}
