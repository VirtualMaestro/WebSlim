using System.IO;
using NUnit.Framework;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class PackageFileBackupStoreTests
    {
        private string _folder;
        private string _file;
        private PackageFileBackupStore _store;

        [SetUp]
        public void CreateFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "webslim-backup-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            _file = Path.Combine(_folder, "Some.asmdef");
            File.WriteAllBytes(_file, new byte[] { 0xEF, 0xBB, 0xBF, (byte)'{', (byte)'}', (byte)'\r', (byte)'\n' });
            _store = new PackageFileBackupStore(Path.Combine(_folder, "backup"));
        }

        [TearDown]
        public void DeleteFolder() => Directory.Delete(_folder, true);

        [Test]
        public void RoundTrip_IsByteExact_AndKeepsTheTimestamp()
        {
            var original = File.ReadAllBytes(_file);
            var written = File.GetLastWriteTimeUtc(_file);

            _store.Backup(_file);
            File.WriteAllText(_file, "rewritten");

            Assert.That(_store.HasPending, Is.True, "The marker must exist before the file is rewritten, or a crash loses the original.");
            Assert.That(_store.RestoreAll(out var restored, out var failure), Is.True, failure);

            Assert.That(restored, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(_file), Is.EqualTo(original), "The BOM and the line ending must survive: the file is a package source.");
            Assert.That(File.GetLastWriteTimeUtc(_file), Is.EqualTo(written), "A new timestamp makes the editor reimport the package file.");
            Assert.That(_store.HasPending, Is.False);
        }

        [Test]
        public void SecondBackupOfTheSameFile_KeepsTheOriginal()
        {
            _store.Backup(_file);
            File.WriteAllText(_file, "rewritten once");
            _store.Backup(_file);
            File.WriteAllText(_file, "rewritten twice");

            _store.RestoreAll(out var restored, out _);

            Assert.That(restored, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(_file).Length, Is.EqualTo(7), "The second backup replaced the original with a rewritten copy.");
        }

        [Test]
        public void RestoreWithNothingPending_DoesNothing()
        {
            Assert.That(_store.RestoreAll(out var restored, out var failure), Is.True);
            Assert.That(restored, Is.Zero);
            Assert.That(failure, Is.Null);
        }

        [Test]
        public void MissingBackup_IsReported_AndTheMarkerStays()
        {
            _store.Backup(_file);

            foreach (var backup in Directory.GetFiles(Path.Combine(_folder, "backup"), "*.asmdef"))
                File.Delete(backup);

            Assert.That(_store.RestoreAll(out _, out var failure), Is.False);
            Assert.That(failure, Does.Contain("Some.asmdef"), "The failure must name the file that was not restored.");
            Assert.That(_store.HasPending, Is.True, "A failed restore must stay pending so the next trigger tries again.");
        }
    }
}
