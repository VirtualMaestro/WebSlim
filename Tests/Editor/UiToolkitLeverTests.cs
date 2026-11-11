using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Levers;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// Driven through the host seam, against files in a temp folder: a test that excluded the real
    /// module or rewrote a real package would break the editor it runs in.
    /// </summary>
    public sealed class UiToolkitLeverTests
    {
        private const string Asmdef =
            "{ \"versionDefines\": [ { \"name\": \"com.unity.modules.uielements\", \"define\": \"PACKAGE_UITOOLKIT\" } ] }";

        private const string Source = "return UIElements.PointerId.mousePointerId;";

        private WebSlimSettings _settings;
        private string _folder;
        private FakeHost _host;
        private PackageFileBackupStore _store;

        [SetUp]
        public void Create()
        {
            _settings = ScriptableObject.CreateInstance<WebSlimSettings>();
            _folder = Path.Combine(Path.GetTempPath(), "webslim-l11-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);

            _host = new FakeHost
            {
                Asmdef = _File("UnityEngine.UI.asmdef", Asmdef),
                InputSource = _File("ExtendedPointerEventData.cs", Source)
            };
            _store = new PackageFileBackupStore(Path.Combine(_folder, "backup"));
        }

        [TearDown]
        public void Destroy()
        {
            Object.DestroyImmediate(_settings);
            Directory.Delete(_folder, true);
        }

        [Test]
        public void OffByDefault_TouchesNothing()
        {
            var outcome = new UiToolkitLever(_host, _store).Apply(_Context());

            Assert.That(outcome, Is.EqualTo(LeverOutcome.SkippedByConfig), "L11 must be opt-in: a UI Toolkit panel draws nothing without the module.");
            _AssertUntouched();
        }

        [Test]
        public void OwnUiToolkitAsset_Refuses()
        {
            _OptIn();
            _host.OwnUses = new[] { "Assets/UI/Hud.uxml" };

            Assert.That(_ApplyIgnoringLogs(), Is.EqualTo(LeverOutcome.SkippedByPrecondition));
            _AssertUntouched();
        }

        [Test]
        public void EditorWithoutTheModuleApi_Refuses()
        {
            _OptIn();
            _host.CanExcludeModule = false;

            Assert.That(_ApplyIgnoringLogs(), Is.EqualTo(LeverOutcome.SkippedByPrecondition),
                "Without ForceExclude a leftover use keeps the module silently; the lever must not half-apply.");
            _AssertUntouched();
        }

        [Test]
        public void Applied_RewritesBothFiles_ExcludesTheModule_AndRestoreUndoesIt()
        {
            _OptIn();
            var lever = new UiToolkitLever(_host, _store);

            Assert.That(lever.Apply(_Context()), Is.EqualTo(LeverOutcome.Applied));

            Assert.That(File.ReadAllText(_host.Asmdef), Does.Not.Contain("uielements"));
            Assert.That(File.ReadAllText(_host.InputSource), Is.EqualTo("return 0;"));
            Assert.That(_host.Excluded, Is.True);
            Assert.That(_store.HasPending, Is.True, "Rewritten files without a pending marker cannot be restored after a failed build.");

            Assert.That(_store.RestoreAll(out var restored, out var failure), Is.True, failure);
            Assert.That(restored, Is.EqualTo(2));
            Assert.That(File.ReadAllText(_host.Asmdef), Is.EqualTo(Asmdef));
            Assert.That(File.ReadAllText(_host.InputSource), Is.EqualTo(Source));
        }

        [Test]
        public void LeftoverFromAFailedBuild_IsRestoredBeforeTheNextRewrite()
        {
            _OptIn();
            var lever = new UiToolkitLever(_host, _store);
            lever.Apply(_Context());

            // The build died here: no restore ran. The next build starts.
            lever.Apply(_Context());
            _store.RestoreAll(out _, out _);

            Assert.That(File.ReadAllText(_host.Asmdef), Is.EqualTo(Asmdef),
                "The second build backed up an already rewritten file, so the original is lost.");
        }

        private void _AssertUntouched()
        {
            Assert.That(File.ReadAllText(_host.Asmdef), Is.EqualTo(Asmdef));
            Assert.That(File.ReadAllText(_host.InputSource), Is.EqualTo(Source));
            Assert.That(_host.Excluded, Is.False);
            Assert.That(_store.HasPending, Is.False);
        }

        private LeverOutcome _ApplyIgnoringLogs()
        {
            LogAssert.ignoreFailingMessages = true;

            try
            {
                return new UiToolkitLever(_host, _store).Apply(_Context());
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private string _File(string name, string text)
        {
            var path = Path.Combine(_folder, name);
            File.WriteAllText(path, text);
            return path;
        }

        private void _OptIn()
        {
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty("stripUiToolkit").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private WebSlimContext _Context() =>
            new WebSlimContext(BuildTarget.WebGL, false, _settings, new WebSlimLog(), false);

        private sealed class FakeHost : IUiToolkitHost
        {
            public string Asmdef;
            public string InputSource;
            public IReadOnlyList<string> OwnUses = new string[0];

            public bool Excluded { get; private set; }

            public bool CanExcludeModule { get; set; } = true;

            public IReadOnlyList<string> FindOwnUses() => OwnUses;

            public IEnumerable<string> PackageAsmdefs() => new[] { Asmdef };

            public IEnumerable<string> InputSystemSources() => new[] { InputSource };

            public string Read(string path) => File.ReadAllText(path);

            public void Write(string path, string text) => File.WriteAllText(path, text);

            public void ExcludeModule() => Excluded = true;

            public void RestoreModule() => Excluded = false;
        }
    }
}
