#if UNITY_WEBGL
using NUnit.Framework;
using UnityEditor;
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

        private WebSlimContext _Context(BuildTarget target, bool development) =>
            new WebSlimContext(target, development, _settings, new WebSlimLog(), false);

        private sealed class FakeWasmSettings : IWasmSettingsAccess
        {
            public WebGLExceptionSupport ExceptionSupport { get; set; } =
                WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

            public bool Wasm2023 { get; set; }

            public WebGLDebugSymbolMode DebugSymbolMode { get; set; } = WebGLDebugSymbolMode.Embedded;

            public WasmCodeOptimization CodeOptimization { get; set; } = WasmCodeOptimization.RuntimeSpeed;

            public int Saves { get; private set; }

            public void Save() => Saves++;
        }
    }
}
#endif
