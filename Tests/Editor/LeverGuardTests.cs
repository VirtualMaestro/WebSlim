using System;
using System.Collections.Generic;
using NUnit.Framework;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class LeverGuardTests
    {
        private const string SkyboxPath = "Assets/Scenes/Resources/Default-Skybox-Cubemap.asset";

        [Test]
        public void DeniedAssetPresent_IsReported()
        {
            var packed = new Dictionary<string, long> { [SkyboxPath] = 4096 };
            var deny = new[] { new DenyListEntry("*Default-Skybox*", "L5", "skybox lever removed it") };

            var violations = LeverGuard.FindViolations(packed, deny);

            Assert.That(violations.Count, Is.EqualTo(1));
            Assert.That(violations[0].LeverId, Is.EqualTo("L5"));
            Assert.That(violations[0].MatchedPath, Is.EqualTo(SkyboxPath));
            Assert.That(violations[0].PackedBytes, Is.EqualTo(4096));
        }

        [Test]
        public void DeniedAssetAbsent_YieldsNoViolation()
        {
            var packed = new Dictionary<string, long> { ["Assets/Art/atlas.png"] = 100 };
            var deny = new[] { new DenyListEntry("*Default-Skybox*", "L5", "gone") };

            Assert.That(LeverGuard.FindViolations(packed, deny), Is.Empty);
        }

        [Test]
        public void WildcardPattern_MatchesSubpath()
        {
            const string prefab =
                "Packages/com.unity.render-pipelines.core/Runtime/Debugging/Prefabs/DebugUICanvas.prefab";

            var packed = new Dictionary<string, long> { [prefab] = 250_000 };
            var deny = new[]
            {
                new DenyListEntry("Packages/com.unity.render-pipelines.core/Runtime/Debugging/Prefabs/*",
                    "L7", "Rendering Debugger assets are hidden for release builds")
            };

            var violations = LeverGuard.FindViolations(packed, deny);

            Assert.That(violations.Count, Is.EqualTo(1));
            Assert.That(violations[0].MatchedPath, Is.EqualTo(prefab));
        }

        [Test]
        public void EmptyDenyList_YieldsNoViolations()
        {
            var packed = new Dictionary<string, long> { [SkyboxPath] = 4096 };

            Assert.That(LeverGuard.FindViolations(packed, Array.Empty<DenyListEntry>()), Is.Empty);
        }

        [Test]
        public void ByteBudget_PassesUnderAndFailsOver()
        {
            // The measured case: Resources/unity_builtin_extra does not leave the build, because an
            // ordinary project also uses built-in assets that live in it. 538,829 B with L5 off,
            // 6,476 B with it on — so the honest claim is a budget, not absence.
            var deny = new[]
            {
                new DenyListEntry("*unity_builtin_extra*", "L5", "cubemap removed", maxPackedBytes: 65536)
            };

            var under = new Dictionary<string, long> { ["Resources/unity_builtin_extra"] = 6476 };
            var over = new Dictionary<string, long> { ["Resources/unity_builtin_extra"] = 538829 };

            Assert.That(LeverGuard.FindViolations(under, deny), Is.Empty,
                "A container that shipped for more than one reason must not fail the build for the " +
                "kilobytes the lever never claimed.");
            Assert.That(LeverGuard.FindViolations(over, deny).Count, Is.EqualTo(1));
            Assert.That(LeverGuard.FindViolations(over, deny)[0].Describe("Skybox"),
                Does.Contain("65,536"),
                "The message has to say what was promised, or the number in it means nothing.");
        }

        [Test]
        public void ViolationMessage_NamesLeverAndAsset()
        {
            var violation = new GuardViolation("*Default-Skybox*", "L5", "skybox lever removed it",
                SkyboxPath, 4096);

            var message = violation.Describe("Skybox and built-in lighting data");

            Assert.That(message, Does.Contain("L5"));
            Assert.That(message, Does.Contain(SkyboxPath));
            Assert.That(message, Does.Contain("4,096").Or.Contain("4096"));
            Assert.That(message, Does.Contain("still in the player"),
                "The message must stay self-contained enough to act on without opening the plan.");
        }
    }
}
