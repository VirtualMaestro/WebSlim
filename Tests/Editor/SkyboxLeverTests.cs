using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Levers;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class SkyboxLeverTests
    {
        private WebSlimSettings _settings;

        [SetUp]
        public void CreateSettings() => _settings = ScriptableObject.CreateInstance<WebSlimSettings>();

        [TearDown]
        public void DestroySettings() => Object.DestroyImmediate(_settings);

        [Test]
        public void PlayMode_NullReport_IsNoOp()
        {
            var before = RenderSettings.skybox;

            new SkyboxLever.SkyboxSceneProcessor().OnProcessScene(default(Scene), null);

            Assert.That(RenderSettings.skybox, Is.EqualTo(before),
                "A null report means Play mode, which must keep the editor lighting the user sees.");
        }

        [Test]
        public void SceneWithSkyboxCamera_IsNotSupported()
        {
            var lever = new SkyboxLever(new FakeScenes(new SceneFacts("Assets/A.unity", true,
                hasSkybox: true, hasLightingData: true, hasBakedLightingData: false,
                hasSkyboxCamera: true, hasReflectionProbe: false)));

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "L5 skipped.*clears to the skybox"));

            Assert.That(lever.IsSupported(_Context()), Is.False);
        }

        [Test]
        public void SceneWithReflectionProbe_IsNotSupported()
        {
            var lever = new SkyboxLever(new FakeScenes(new SceneFacts("Assets/A.unity", true,
                true, true, false, false, hasReflectionProbe: true)));

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "L5 skipped.*reflection probe"));

            Assert.That(lever.IsSupported(_Context()), Is.False);
        }

        [Test]
        public void UnreadableScene_IsNotSupported()
        {
            var lever = new SkyboxLever(new FakeScenes(new SceneFacts("Assets/A.unity", false,
                false, false, false, false, false)));

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "L5 skipped.*could not be inspected"));

            Assert.That(lever.IsSupported(_Context()), Is.False,
                "A lever that cannot see what it is about to remove must refuse, not guess.");
        }

        [Test]
        public void AlreadyCleanScene_ReturnsNothingToDo()
        {
            var lever = new SkyboxLever(new FakeScenes(new SceneFacts("Assets/A.unity", true,
                hasSkybox: false, hasLightingData: false, hasBakedLightingData: false,
                hasSkyboxCamera: false, hasReflectionProbe: false)));

            Assert.That(lever.Apply(_Context()), Is.EqualTo(LeverOutcome.NothingToDo),
                "A project already cleaned by hand should hear that the lever is redundant.");
        }

        [Test]
        public void SceneWithLightingData_IsApplied()
        {
            var lever = new SkyboxLever(new FakeScenes(new SceneFacts("Assets/A.unity", true,
                hasSkybox: false, hasLightingData: true, hasBakedLightingData: false,
                hasSkyboxCamera: false, hasReflectionProbe: false)));

            Assert.That(lever.Apply(_Context()), Is.EqualTo(LeverOutcome.Applied),
                "The lighting data reference is the one that matters: it, not the material, holds " +
                "the 524 KB cubemap.");
        }

        private WebSlimContext _Context() =>
            new WebSlimContext(BuildTarget.WebGL, false, _settings, new WebSlimLog(), false);

        private sealed class FakeScenes : ISceneInspection
        {
            private readonly SceneFacts[] _facts;

            public FakeScenes(params SceneFacts[] facts) => _facts = facts;

            public IReadOnlyList<SceneFacts> EnabledScenes() => _facts;
        }
    }
}
