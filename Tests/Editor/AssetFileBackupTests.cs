using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// The regression test for the failure that had to be found twice by hand.
    /// <para>
    /// Restoring a Unity asset is not "write the bytes back". A tool that mutated the loaded object
    /// leaves it dirty, and Unity flushes a dirty object over the file when the editor saves or
    /// quits — so a restore that only writes bytes reports success and is undone minutes later, at
    /// exit. Nothing caught that; the font rebuilder shipped it, and the second verification pass
    /// noticed the restore had no test at all.
    /// </para>
    /// </summary>
    public sealed class AssetFileBackupTests
    {
        private const string ScratchDirectory = "Assets/WebSlimBackupTests";

        private string _path;

        [SetUp]
        public void CreateScratchAsset()
        {
            Directory.CreateDirectory(ScratchDirectory);
            _path = ScratchDirectory + "/Scratch.asset";

            var asset = ScriptableObject.CreateInstance<WebSlimSettings>();
            AssetDatabase.CreateAsset(asset, _path);
            AssetDatabase.SaveAssets();
        }

        [TearDown]
        public void DeleteScratchAsset()
        {
            AssetDatabase.DeleteAsset(_path);
            AssetDatabase.DeleteAsset(ScratchDirectory);
        }

        [Test]
        public void MissingFile_CapturesNothing()
        {
            Assert.That(AssetFileBackup.Capture(ScratchDirectory + "/NotThere.asset"), Is.Null,
                "Without a copy there is no way back, so a destructive edit must be able to see " +
                "that it cannot start.");
        }

        /// <summary>
        /// The comparison L8 leans on, and the shape of a check that cannot fail. Written after the
        /// first attempt at it re-read the file and compared it with itself — always true, always
        /// green, and worth exactly nothing. Both directions are asserted here for that reason.
        /// </summary>
        [Test]
        public void MatchesFileOnDisk_IsTrueUntilTheFileActuallyChanges()
        {
            var backup = AssetFileBackup.Capture(_path);

            Assert.That(backup.MatchesFileOnDisk(out var difference), Is.True, difference);

            _Dirty();
            AssetDatabase.SaveAssets();

            Assert.That(backup.MatchesFileOnDisk(out difference), Is.False,
                "A changed file has to be reported as changed, or a lever that never meant to " +
                "write the asset would report it untouched while it was not.");
            Assert.That(difference, Is.Not.Null.And.Not.Empty,
                "The difference has to be nameable, because it goes into the log line someone " +
                "reads after the build.");

            Assert.That(backup.Restore(out var failure), Is.True, failure);
            Assert.That(backup.MatchesFileOnDisk(out _), Is.True);
        }

        [Test]
        public void Restore_UndoesAChangeThatWasAlreadySavedToDisk()
        {
            var backup = AssetFileBackup.Capture(_path);
            var original = File.ReadAllBytes(_path);

            _Dirty();
            AssetDatabase.SaveAssets();

            Assert.That(File.ReadAllBytes(_path), Is.Not.EqualTo(original),
                "The change has to reach disk first, or the test is not exercising a restore.");

            Assert.That(backup.Restore(out var failure), Is.True, failure);
            Assert.That(File.ReadAllBytes(_path), Is.EqualTo(original));
        }

        [Test]
        public void Restore_LeavesNothingDirtyToBeFlushedLater()
        {
            var backup = AssetFileBackup.Capture(_path);
            var original = File.ReadAllBytes(_path);

            // Dirtied and NOT saved — that is the state the bug needs. Saving here would clear
            // the dirty flag and the test would pass against a restore that never clears it, which
            // is how the first version of this test managed to guard nothing.
            _Dirty();

            Assert.That(backup.Restore(out var failure), Is.True, failure);

            // The bug that shipped: the restore looked correct and Unity wrote the dirty in-memory
            // object back over the file at the next save — minutes later, at quit. This forces
            // that moment to happen where it can be seen.
            AssetDatabase.SaveAssets();

            Assert.That(File.ReadAllBytes(_path), Is.EqualTo(original),
                "A later save must not resurrect the discarded edit — that is precisely how a " +
                "restored 188,403 B font asset came back as a 21,481 B rebuild.");
        }

        /// <summary>Changes the asset and leaves it dirty. Saving is the caller's decision.</summary>
        private void _Dirty()
        {
            var loaded = AssetDatabase.LoadAssetAtPath<WebSlimSettings>(_path);
            var serialized = new SerializedObject(loaded);
            var patterns = serialized.FindProperty("extraDenyPatterns");
            patterns.arraySize = 1;
            patterns.GetArrayElementAtIndex(0).stringValue = "*something-that-changes-the-bytes*";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(loaded);
        }
    }
}
