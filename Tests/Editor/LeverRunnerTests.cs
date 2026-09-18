using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class LeverRunnerTests
    {
        private WebSlimSettings _settings;

        [SetUp]
        public void CreateSettings() => _settings = ScriptableObject.CreateInstance<WebSlimSettings>();

        [TearDown]
        public void DestroySettings() => UnityEngine.Object.DestroyImmediate(_settings);

        [Test]
        public void DuplicateIds_Throw()
        {
            var levers = new IWebSlimLever[] { new FakeLever("L5"), new FakeLever("L5") };

            var exception = Assert.Throws<BuildFailedException>(() => LeverRunner.Order(levers));

            Assert.That(exception.Message, Does.Contain("L5").And.Contain("FakeLever"),
                "A duplicate id must name both claimants; otherwise a guard violation can no " +
                "longer say which lever stopped paying.");
        }

        [Test]
        public void DisabledLever_IsSkippedByConfig_AndContributesNoDenyEntries()
        {
            _Disable("L5");
            var lever = new FakeLever("L5");

            var record = LeverRunner.Run(_Context(), new IWebSlimLever[] { lever });

            Assert.That(record.Outcomes["L5"], Is.EqualTo(LeverOutcome.SkippedByConfig));
            Assert.That(lever.WasApplied, Is.False, "A disabled lever must not run at all.");
            Assert.That(record.ActiveDenyList, Is.Empty,
                "A lever that was off must not make the build fail for shipping the asset it was " +
                "never asked to remove.");
        }

        [Test]
        public void UnsupportedLever_IsSkippedByPrecondition()
        {
            var lever = new FakeLever("L3") { Supported = false };

            var record = LeverRunner.Run(_Context(), new IWebSlimLever[] { lever });

            Assert.That(record.Outcomes["L3"], Is.EqualTo(LeverOutcome.SkippedByPrecondition));
            Assert.That(record.ActiveDenyList, Is.Empty);
        }

        [Test]
        public void NothingToDo_IsRecorded_AndDoesNotContributeDenyEntries()
        {
            var lever = new FakeLever("L7", LeverOutcome.NothingToDo);

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "L7 .*changed nothing"));

            var record = LeverRunner.Run(_Context(), new IWebSlimLever[] { lever });

            Assert.That(record.Outcomes["L7"], Is.EqualTo(LeverOutcome.NothingToDo));
            Assert.That(record.ActiveDenyList, Is.Empty,
                "Only levers that reported Applied contribute deny entries — that is what tells " +
                "'our lever broke' apart from 'Unity fixed it'.");
        }

        [Test]
        public void AppliedLeverWithNoDeclaredEffect_IsWarnedAbout()
        {
            var lever = new FakeLever("L9") { Denied = new List<DenyListEntry>() };

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
                "L9 reports Applied but declares nothing"));

            var record = LeverRunner.Run(_Context(), new IWebSlimLever[] { lever });

            Assert.That(record.Outcomes["L9"], Is.EqualTo(LeverOutcome.Applied));
        }

        [Test]
        public void ThrowingLever_FailsTheRun()
        {
            var lever = new FakeLever("L1") { ThrowOnApply = new InvalidOperationException("boom") };

            LogAssert.ignoreFailingMessages = true;

            try
            {
                var exception = Assert.Throws<BuildFailedException>(() =>
                    LeverRunner.Run(_Context(), new IWebSlimLever[] { lever }));

                Assert.That(exception.Message, Does.Contain("L1").And.Contain("boom"),
                    "A half-applied lever produces a build nobody can attribute, so it fails the " +
                    "build and says which lever and why.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [Test]
        public void LeversOff_SkipsEverything_AndDisablesGuard()
        {
            var lever = new FakeLever("L5");

            var record = LeverRunner.Run(_Context(leversOff: true), new IWebSlimLever[] { lever });

            Assert.That(record.Outcomes.Values, Is.All.EqualTo(LeverOutcome.SkippedByConfig));
            Assert.That(lever.WasApplied, Is.False);
            Assert.That(record.GuardEnabled, Is.False,
                "A zero-point build is supposed to contain every denied asset; guarding it would " +
                "break the matched-pair method the whole catalogue is measured with.");
        }

        [Test]
        public void ExtraDenyPatterns_AreOwnedByUser()
        {
            _AddExtraPattern("*Default-Skybox*");

            var record = LeverRunner.Run(_Context(), Array.Empty<IWebSlimLever>());

            Assert.That(record.ActiveDenyList.Count, Is.EqualTo(1));
            Assert.That(record.ActiveDenyList[0].LeverId, Is.EqualTo("user"));
        }

        [Test]
        public void Record_RoundTripsThroughJson()
        {
            LogAssert.ignoreFailingMessages = true;

            var original = LeverRunner.Run(_Context(), new IWebSlimLever[]
            {
                new FakeLever("L5"), new FakeLever("L1", LeverOutcome.NothingToDo)
            });

            var path = Path.Combine(Path.GetTempPath(), "webslim-lever-run-test.json");

            try
            {
                Assert.That(original.Save(path), Is.True);

                var loaded = LeverRunRecord.Load(path, out var failure);

                Assert.That(loaded, Is.Not.Null, failure);
                Assert.That(loaded.Outcomes, Is.EquivalentTo(original.Outcomes));
                Assert.That(loaded.ActiveDenyList.Select(entry => entry.Pattern),
                    Is.EqualTo(original.ActiveDenyList.Select(entry => entry.Pattern)),
                    "The record crosses a domain reload as JSON; if it does not round-trip, the " +
                    "guard silently checks nothing.");
                Assert.That(loaded.GuardEnabled, Is.EqualTo(original.GuardEnabled));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;

                if (File.Exists(path))
                    File.Delete(path);
            }
        }

        private WebSlimContext _Context(bool leversOff = false) =>
            new WebSlimContext(BuildTarget.WebGL, false, _settings, new WebSlimLog(), leversOff);

        private void _Disable(string leverId) => _AppendTo("disabledLeverIds", leverId);

        private void _AddExtraPattern(string pattern) => _AppendTo("extraDenyPatterns", pattern);

        private void _AppendTo(string propertyName, string value)
        {
            var serialized = new SerializedObject(_settings);
            var list = serialized.FindProperty(propertyName);
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
