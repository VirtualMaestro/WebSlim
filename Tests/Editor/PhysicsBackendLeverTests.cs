using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Levers;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// Driven through the backend seam, never against the project's DynamicsManager: a test that
    /// left the backend at none would switch 3D physics off for the next build in the session.
    /// </summary>
    public sealed class PhysicsBackendLeverTests
    {
        private WebSlimSettings _settings;

        [SetUp]
        public void CreateSettings() => _settings = ScriptableObject.CreateInstance<WebSlimSettings>();

        [TearDown]
        public void DestroySettings() => Object.DestroyImmediate(_settings);

        [Test]
        public void OffByDefault_LeavesTheBackendAlone()
        {
            var backend = new FakeBackend { Current = PhysicsBackendLever.PhysXBackendId };

            var outcome = new PhysicsBackendLever(_NoUses, backend).Apply(_Context());

            Assert.That(outcome, Is.EqualTo(LeverOutcome.SkippedByConfig));
            Assert.That(backend.Current, Is.EqualTo(PhysicsBackendLever.PhysXBackendId));
        }

        [Test]
        public void AnyPhysicsComponent_RefusesAndLeavesTheBackendAlone()
        {
            _OptIn();
            var backend = new FakeBackend { Current = PhysicsBackendLever.PhysXBackendId };
            var lever = new PhysicsBackendLever(() => new[] { "Assets/Level.unity: BoxCollider" }, backend);

            LogAssert.ignoreFailingMessages = true;

            try
            {
                Assert.That(lever.Apply(_Context()), Is.EqualTo(LeverOutcome.SkippedByPrecondition));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }

            Assert.That(backend.Current, Is.EqualTo(PhysicsBackendLever.PhysXBackendId));
        }

        [Test]
        public void NoPhysicsAnywhere_SetsTheBackendToNone()
        {
            _OptIn();
            var backend = new FakeBackend { Current = PhysicsBackendLever.PhysXBackendId };

            var outcome = new PhysicsBackendLever(_NoUses, backend).Apply(_Context());

            Assert.That(outcome, Is.EqualTo(LeverOutcome.Applied));
            Assert.That(backend.Current, Is.EqualTo(PhysicsBackendLever.NoneBackendId));
        }

        [Test]
        public void AlreadyNone_ReturnsNothingToDo()
        {
            _OptIn();
            var backend = new FakeBackend { Current = PhysicsBackendLever.NoneBackendId };

            Assert.That(new PhysicsBackendLever(_NoUses, backend).Apply(_Context()),
                Is.EqualTo(LeverOutcome.NothingToDo));
        }

        [Test]
        public void Scan_FindsComponentsByClassIdHeader_AndIgnoresThe2DOnes()
        {
            const string text = "--- !u!1 &100\nGameObject:\n--- !u!54 &200\nRigidbody:\n" +
                "--- !u!61 &300\nBoxCollider2D:\n--- !u!50 &400\nRigidbody2D:\n";

            var uses = PhysicsUseScan.Parse("Assets\\Level.prefab", text).ToList();

            Assert.That(uses, Is.EqualTo(new[] { "Assets/Level.prefab: Rigidbody" }));
        }

        private static IReadOnlyList<string> _NoUses() => new string[0];

        private void _OptIn()
        {
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty("disable3dPhysics").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private WebSlimContext _Context() =>
            new WebSlimContext(BuildTarget.WebGL, false, _settings, new WebSlimLog(), false);

        private sealed class FakeBackend : IPhysicsBackend
        {
            public long Current { get; set; }
        }
    }
}
