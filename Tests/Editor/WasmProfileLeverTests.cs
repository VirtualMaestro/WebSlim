#if UNITY_WEBGL
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.WebGL;
using UnityEngine;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Levers;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// Driven through the settings seam, never against real <c>PlayerSettings</c>: a test that
    /// leaves <c>debugSymbolMode = Embedded</c> behind silently adds ~2.2 MB to the next build in
    /// the same session.
    /// </summary>
    public sealed class WasmProfileLeverTests
    {
        private WebSlimSettings _settings;

        [SetUp]
        public void CreateSettings() => _settings = ScriptableObject.CreateInstance<WebSlimSettings>();

        [TearDown]
        public void DestroySettings() => UnityEngine.Object.DestroyImmediate(_settings);

        [Test]
        public void NotWebGL_IsNotSupported()
        {
            var lever = new WasmProfileLever(new FakeWasmSettings());

            Assert.That(lever.IsSupported(_Context(BuildTarget.StandaloneWindows64, false)), Is.False);
        }

        [Test]
        public void DevelopmentBuild_IsNotSupported()
        {
            var lever = new WasmProfileLever(new FakeWasmSettings());

            Assert.That(lever.IsSupported(_Context(BuildTarget.WebGL, true)), Is.False,
                "A development build keeps the debugger; the release profile would take it away.");
        }

        [Test]
        public void AllValuesAlreadySet_ReturnsNothingToDo()
        {
            var access = new FakeWasmSettings
            {
                ExceptionSupport = WebGLExceptionSupport.None,
                DebugSymbolMode = WebGLDebugSymbolMode.Off,
                CodeOptimization = WasmCodeOptimization.DiskSizeLTO,
                Il2CppCodeGeneration = Il2CppCodeGeneration.OptimizeSize,
                ManagedStrippingLevel = ManagedStrippingLevel.High,
                Wasm2023 = false
            };

            LogAssert.ignoreFailingMessages = true;

            try
            {
                Assert.That(new WasmProfileLever(access).Apply(_Context(BuildTarget.WebGL, false)),
                    Is.EqualTo(LeverOutcome.NothingToDo),
                    "A project already built with the release profile must hear that the lever is " +
                    "redundant, not that it worked.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [Test]
        public void BrowserFloorDisallowed_LeavesWasm2023Untouched()
        {
            var access = new FakeWasmSettings { Wasm2023 = false };

            LogAssert.ignoreFailingMessages = true;

            try
            {
                new WasmProfileLever(access).Apply(_Context(BuildTarget.WebGL, false));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }

            Assert.That(access.Wasm2023, Is.False,
                "A package must not silently drop Safari < 16.4 for a host project that never " +
                "asked for it.");
        }

        [Test]
        public void Defaults_OptimizeCodeSizeAndStripHigh()
        {
            var access = new FakeWasmSettings();

            _Apply(access);

            Assert.That(access.Il2CppCodeGeneration, Is.EqualTo(Il2CppCodeGeneration.OptimizeSize));
            Assert.That(access.ManagedStrippingLevel, Is.EqualTo(ManagedStrippingLevel.High));
        }

        [Test]
        public void OnlyCodeGenerationDiffers_ReturnsApplied()
        {
            var access = new FakeWasmSettings
            {
                ExceptionSupport = WebGLExceptionSupport.None,
                DebugSymbolMode = WebGLDebugSymbolMode.Off,
                CodeOptimization = WasmCodeOptimization.DiskSizeLTO,
                ManagedStrippingLevel = ManagedStrippingLevel.High
            };

            Assert.That(_Apply(access), Is.EqualTo(LeverOutcome.Applied),
                "A project whose only change is the code generation must not hear that the lever " +
                "was redundant.");
        }

        [Test]
        public void OptedOut_LeavesCodeGenerationAndStrippingUntouched()
        {
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty("wasmProfile.optimizeCodeSize").boolValue = false;
            serialized.FindProperty("wasmProfile.highManagedStripping").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var access = new FakeWasmSettings();

            _Apply(access);

            Assert.That(access.Il2CppCodeGeneration, Is.EqualTo(Il2CppCodeGeneration.OptimizeSpeed),
                "Opting out means the host's own value stays, not that L1 picks another one.");
            Assert.That(access.ManagedStrippingLevel, Is.EqualTo(ManagedStrippingLevel.Minimal));
        }

        private LeverOutcome _Apply(FakeWasmSettings access)
        {
            LogAssert.ignoreFailingMessages = true;

            try
            {
                return new WasmProfileLever(access).Apply(_Context(BuildTarget.WebGL, false));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private WebSlimContext _Context(BuildTarget target, bool development) =>
            new WebSlimContext(target, development, _settings, new WebSlimLog(), false);

        private sealed class FakeWasmSettings : IWasmSettingsAccess
        {
            public WebGLExceptionSupport ExceptionSupport { get; set; } =
                WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

            public bool Wasm2023 { get; set; }

            public WebGLDebugSymbolMode DebugSymbolMode { get; set; } = WebGLDebugSymbolMode.Embedded;

            public WasmCodeOptimization CodeOptimization { get; set; } = WasmCodeOptimization.RuntimeSpeed;

            public Il2CppCodeGeneration Il2CppCodeGeneration { get; set; } =
                Il2CppCodeGeneration.OptimizeSpeed;

            public ManagedStrippingLevel ManagedStrippingLevel { get; set; } =
                ManagedStrippingLevel.Minimal;

            public int Saves { get; private set; }

            public void Save() => Saves++;
        }
    }
}
#endif
