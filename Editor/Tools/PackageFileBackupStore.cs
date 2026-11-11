using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// Backups, on disk, of files a lever rewrites for the length of one build.
    /// <para>
    /// On disk and not in memory, unlike <see cref="AssetFileBackup"/>: the files are package
    /// sources, and a build that dies takes the editor's memory with it. A marker file lists every
    /// original path before that file is touched, so whatever runs next, in this process or the
    /// next one, can put them back.
    /// </para>
    /// </summary>
    internal sealed class PackageFileBackupStore
    {
        private const string MarkerName = "pending-restore.txt";

        private readonly string _root;

        internal PackageFileBackupStore(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
                throw new ArgumentException("A backup folder is required.", nameof(root));

            _root = root;
        }

        private string MarkerPath => Path.Combine(_root, MarkerName);

        /// <summary>True while at least one file may differ from its original.</summary>
        internal bool HasPending => File.Exists(MarkerPath);

        /// <summary>
        /// Copies <paramref name="path"/> aside and records it. Call this before writing the file.
        /// A file that is already backed up keeps its first backup, which is the original.
        /// </summary>
        internal void Backup(string path)
        {
            Directory.CreateDirectory(_root);

            var entries = _ReadMarker();

            if (entries.Any(entry => _SamePath(entry.Original, path)))
                return;

            var name = $"{entries.Count:D4}_{Path.GetFileName(path)}";

            // Copy first, record second: a marker line always has its backup.
            File.Copy(path, Path.Combine(_root, name), true);
            File.AppendAllText(MarkerPath, $"{name}|{Path.GetFullPath(path)}\n");
        }

        /// <summary>
        /// Puts every recorded file back and forgets it. Safe to call when nothing is pending. On
        /// any failure the marker and the remaining backups stay, so the next call tries again.
        /// </summary>
        /// <returns>False when at least one file could not be restored.</returns>
        internal bool RestoreAll(out int restored, out string failure)
        {
            restored = 0;
            failure = null;

            if (HasPending == false)
                return true;

            var failures = new List<string>();

            foreach (var entry in _ReadMarker())
            {
                var backup = Path.Combine(_root, entry.Backup);

                try
                {
                    // File.Copy keeps the timestamp, so the original comes back with the time it
                    // had and the editor has nothing to reimport.
                    File.Copy(backup, entry.Original, true);
                    restored++;
                }
                catch (Exception exception) when (exception is IOException ||
                    exception is UnauthorizedAccessException)
                {
                    failures.Add($"'{entry.Original}' from '{backup}': {exception.Message}");
                }
            }

            if (failures.Count > 0)
            {
                failure = string.Join("; ", failures);
                return false;
            }

            foreach (var entry in _ReadMarker())
                File.Delete(Path.Combine(_root, entry.Backup));

            File.Delete(MarkerPath);
            return true;
        }

        private List<(string Backup, string Original)> _ReadMarker()
        {
            var entries = new List<(string, string)>();

            if (File.Exists(MarkerPath) == false)
                return entries;

            foreach (var line in File.ReadAllLines(MarkerPath))
            {
                var separator = line.IndexOf('|');

                if (separator > 0)
                    entries.Add((line.Substring(0, separator), line.Substring(separator + 1)));
            }

            return entries;
        }

        private static bool _SamePath(string left, string right) =>
            string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
    }
}
