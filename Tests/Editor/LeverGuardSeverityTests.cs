using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class LeverGuardSeverityTests
    {
        private WebSlimSettings _settings;
        private string _reportDirectory;

        [SetUp]
        public void CreateSettings()
        {
            _settings = ScriptableObject.CreateInstance<WebSlimSettings>();
            _reportDirectory = Path.Combine(Path.GetTempPath(), "webslim-guard-tests");
            _Set("reportDirectory", _reportDirectory);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(_settings);

            if (Directory.Exists(_reportDirectory))
                Directory.Delete(_reportDirectory, true);
        }

        [Test]
        public void FailBuild_Throws_AndLeavesTheEvidenceOnDisk()
        {
            var exception = Assert.Throws<BuildFailedException>(() =>
                LeverGuard.Enforce(_OneViolation(), _Record(), _settings, new WebSlimLog()));

            Assert.That(exception.Message, Does.Contain("L5"));
            Assert.That(File.Exists(Path.Combine(_reportDirectory, "webslim-guard.md")), Is.True,
                "The report is written before the throw, so a CI run that only keeps artifacts " +
                "still has the evidence.");
        }

        [Test]
        public void WarnOnly_DoesNotThrow()
        {
            _SetSeverity(GuardSeverity.WarnOnly);
            LogAssert.ignoreFailingMessages = true;

            try
            {
                Assert.DoesNotThrow(() =>
                    LeverGuard.Enforce(_OneViolation(), _Record(), _settings, new WebSlimLog()));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private static GuardViolation[] _OneViolation() => new[]
        {
            new GuardViolation("*Default-Skybox*", "L5", "skybox lever removed it",
                "Assets/Scenes/Resources/Default-Skybox-Cubemap.asset", 4096)
        };

        private static LeverRunRecord _Record()
        {
            var record = new LeverRunRecord();
            record.Record("L5", LeverOutcome.Applied);
            return record;
        }

        private void _SetSeverity(GuardSeverity severity)
        {
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty("guardSeverity").enumValueIndex = (int)severity;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void _Set(string propertyName, string value)
        {
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty(propertyName).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
