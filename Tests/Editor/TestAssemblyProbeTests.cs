using System;
using System.Collections.Generic;
using NUnit.Framework;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// The probe decides whether L4's precondition test is a test or just a file. Every case below
    /// was a real shape of a real project before it was a test case: the defect that prompted this
    /// class shipped because "the file is there" was treated as "the guard runs".
    /// </summary>
    public sealed class TestAssemblyProbeTests
    {
        private const string EditModeTestAsmdef =
            "{\"name\":\"Host.Tests\"," +
            "\"references\":[\"Host.Runtime\",\"UnityEngine.TestRunner\",\"UnityEditor.TestRunner\"]," +
            "\"includePlatforms\":[\"Editor\"]}";

        private const string RuntimeAsmdef =
            "{\"name\":\"Host.Runtime\",\"references\":[],\"includePlatforms\":[]}";

        private const string PlayModeTestAsmdef =
            "{\"name\":\"Host.PlayTests\"," +
            "\"references\":[\"UnityEngine.TestRunner\",\"UnityEditor.TestRunner\"]," +
            "\"includePlatforms\":[]}";

        [Test]
        public void EditModeTestAsmdef_IsAccepted()
        {
            Assert.That(TestAssemblyProbe.IsEditModeTestAssembly(EditModeTestAsmdef), Is.True);
        }

        [Test]
        public void RuntimeAsmdef_IsRejected()
        {
            Assert.That(TestAssemblyProbe.IsEditModeTestAssembly(RuntimeAsmdef), Is.False,
                "An assembly that does not reference the Test Runner cannot hold a collectable " +
                "fixture, whatever else is in it.");
        }

        [Test]
        public void PlayModeTestAsmdef_IsRejected()
        {
            Assert.That(TestAssemblyProbe.IsEditModeTestAssembly(PlayModeTestAsmdef), Is.False,
                "A test assembly built for every platform is a PlayMode assembly. The precondition " +
                "test has to be in the EditMode run, which is what a build-time check can rely on.");
        }

        [Test]
        public void MalformedAsmdef_IsRejectedRatherThanThrowing()
        {
            Assert.That(TestAssemblyProbe.IsEditModeTestAssembly("not json at all"), Is.False);
            Assert.That(TestAssemblyProbe.IsEditModeTestAssembly(""), Is.False);
            Assert.That(TestAssemblyProbe.IsEditModeTestAssembly(null), Is.False);
        }

        [Test]
        public void NearestAsmdefUpwards_Wins()
        {
            // Assets/Tests/EditMode/Deep/X.cs, with the asmdef two folders up.
            var tree = new FakeTree()
                .With("Assets/Tests", "Assets/Tests/Host.Tests.asmdef")
                .With("Assets/Tests/EditMode")
                .With("Assets/Tests/EditMode/Deep");

            var found = TestAssemblyProbe.TryFindNearestAsmdef(
                "Assets/Tests/EditMode/Deep/X.cs", tree.FilesIn, out var asmdefPath, out _);

            Assert.That(found, Is.True);
            Assert.That(asmdefPath, Is.EqualTo("Assets/Tests/Host.Tests.asmdef"));
        }

        [Test]
        public void ClosestAsmdefWins_OverAnAncestor()
        {
            var tree = new FakeTree()
                .With("Assets/Tests", "Assets/Tests/Outer.asmdef")
                .With("Assets/Tests/EditMode", "Assets/Tests/EditMode/Inner.asmdef");

            TestAssemblyProbe.TryFindNearestAsmdef("Assets/Tests/EditMode/X.cs", tree.FilesIn,
                out var asmdefPath, out _);

            Assert.That(asmdefPath, Is.EqualTo("Assets/Tests/EditMode/Inner.asmdef"),
                "Unity assigns a script to the nearest asmdef at or above it, so a check that " +
                "walked past one would judge the wrong assembly.");
        }

        [Test]
        public void NoAsmdefAnywhere_IsRefusedAndSaysWhy()
        {
            // The exact shape that shipped the defect: the generator's default path in a project
            // whose tests live somewhere else entirely.
            var tree = new FakeTree()
                .With("Assets")
                .With("Assets/Tests")
                .With("Assets/Tests/EditMode");

            var covered = TestAssemblyProbe.IsCoveredByTestAssembly(
                "Assets/Tests/EditMode/WebSlimPreconditionTests.cs", tree.FilesIn,
                _ => throw new InvalidOperationException("Nothing should be read: there is no asmdef."),
                out var refusal);

            Assert.That(covered, Is.False);
            Assert.That(refusal, Does.Contain("predefined assembly"),
                "The refusal has to name the reason, because the symptom — a file that compiles " +
                "and never runs — looks exactly like success.");
        }

        [Test]
        public void FileInANonTestAssembly_IsRefused()
        {
            var tree = new FakeTree().With("Assets/Scripts", "Assets/Scripts/Host.Runtime.asmdef");

            var covered = TestAssemblyProbe.IsCoveredByTestAssembly("Assets/Scripts/X.cs",
                tree.FilesIn, _ => RuntimeAsmdef, out var refusal);

            Assert.That(covered, Is.False);
            Assert.That(refusal, Does.Contain("Host.Runtime.asmdef"));
        }

        [Test]
        public void FileInAnEditModeTestAssembly_IsAccepted()
        {
            var tree = new FakeTree().With("Assets/Tests/EditMode",
                "Assets/Tests/EditMode/Host.Tests.asmdef");

            var covered = TestAssemblyProbe.IsCoveredByTestAssembly(
                "Assets/Tests/EditMode/WebSlimPreconditionTests.cs", tree.FilesIn,
                _ => EditModeTestAsmdef, out var refusal);

            Assert.That(covered, Is.True);
            Assert.That(refusal, Is.Null);
        }

        [Test]
        public void AsmrefIsRefusedRatherThanGuessed()
        {
            var tree = new FakeTree().With("Assets/Tests/EditMode",
                "Assets/Tests/EditMode/Host.asmref");

            var covered = TestAssemblyProbe.IsCoveredByTestAssembly("Assets/Tests/EditMode/X.cs",
                tree.FilesIn, _ => EditModeTestAsmdef, out var refusal);

            Assert.That(covered, Is.False,
                "An asmref names its assembly by GUID. Resolving it would mean guessing, and a " +
                "guard that guesses is the thing this whole class exists to stop.");
            Assert.That(refusal, Does.Contain("Host.asmref"));
        }

        [Test]
        public void PathOutsideAssets_IsRefused()
        {
            var covered = TestAssemblyProbe.IsCoveredByTestAssembly(
                "Packages/com.virtualmaestro.webslim/Tests/Editor/X.cs", new FakeTree().FilesIn,
                _ => EditModeTestAsmdef, out var refusal);

            Assert.That(covered, Is.False);
            Assert.That(refusal, Does.Contain("Assets/"));
        }

        /// <summary>A directory listing without a disk under it.</summary>
        private sealed class FakeTree
        {
            private readonly Dictionary<string, string[]> _files =
                new Dictionary<string, string[]>(StringComparer.Ordinal);

            public FakeTree With(string directory, params string[] files)
            {
                _files[directory] = files;

                return this;
            }

            public string[] FilesIn(string directory) =>
                _files.TryGetValue(directory, out var files) ? files : Array.Empty<string>();
        }
    }
}
