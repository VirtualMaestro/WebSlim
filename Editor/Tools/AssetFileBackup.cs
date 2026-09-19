using System;
using System.IO;
using System.Linq;
using UnityEditor;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// A copy of an asset file, and a restore that proves it stuck.
    /// <para>
    /// This exists because putting a Unity asset back is not "write the bytes and reimport". A tool
    /// that mutated the loaded objects leaves them dirty, and Unity writes a dirty object back over
    /// the file when the editor saves or quits — measured on the font rebuilder: a restored
    /// 188,403 B asset reappeared as the 21,481 B rebuild, after the code had already logged that
    /// nothing was written.
    /// </para>
    /// <para>
    /// So the order is load-bearing: the bytes go down first (so a failure anywhere after that
    /// still leaves the good file on disk), the dirty state is dropped, the file is reimported, the
    /// dirty state is dropped again on the freshly loaded objects, a save is forced while it can
    /// still be observed — and only then are the bytes compared. Claiming the asset is untouched
    /// without comparing is the failure this type is named after.
    /// </para>
    /// </summary>
    public sealed class AssetFileBackup
    {
        private readonly byte[] _bytes;

        private AssetFileBackup(string path, byte[] bytes)
        {
            Path = path;
            _bytes = bytes;
        }

        public string Path { get; }

        public int Length => _bytes.Length;

        /// <summary>Null when the file could not be read, which is a reason not to start a destructive edit.</summary>
        public static AssetFileBackup Capture(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                throw new ArgumentException("An asset path is required.", nameof(assetPath));

            try
            {
                return new AssetFileBackup(assetPath, File.ReadAllBytes(assetPath));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Whether the file on disk is still byte-for-byte the copy, without writing anything.
        /// <para>
        /// For a lever that never intends to write the asset at all, this is the whole check: an
        /// unchanged file needs no restore, and a changed one has to be reported before it is put
        /// back. The bytes stay private so the comparison cannot be done by a caller re-reading the
        /// file and comparing it with itself — which is a check that passes always.
        /// </para>
        /// </summary>
        public bool MatchesFileOnDisk(out string difference)
        {
            difference = null;

            try
            {
                var current = File.ReadAllBytes(Path);

                if (current.Length != _bytes.Length)
                {
                    difference = $"{current.Length} bytes on disk against {_bytes.Length} before " +
                        "the edit";

                    return false;
                }

                if (current.SequenceEqual(_bytes))
                    return true;

                difference = $"same length ({_bytes.Length} bytes), different content";

                return false;
            }
            catch (Exception exception)
            {
                difference = exception.Message;

                return false;
            }
        }

        /// <summary>
        /// True only when the file on disk is byte-for-byte the copy again. False means the caller
        /// must say so out loud — the asset is in whatever state the failed edit left it.
        /// </summary>
        public bool Restore(out string failure)
        {
            failure = null;

            try
            {
                // Bytes first: if anything below throws, the good file is already back.
                File.WriteAllBytes(Path, _bytes);

                _ClearDirty();
                AssetDatabase.ImportAsset(Path,
                    ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

                // The reimport reloads the objects; anything still dirty is flushed now, where the
                // comparison below can see it, rather than silently at quit.
                _ClearDirty();
                AssetDatabase.SaveAssets();

                if (File.ReadAllBytes(Path).SequenceEqual(_bytes))
                    return true;

                failure = "the file on disk differs from the copy taken before the edit";
                return false;
            }
            catch (Exception exception)
            {
                failure = exception.Message;
                return false;
            }
        }

        private void _ClearDirty()
        {
            foreach (var loaded in AssetDatabase.LoadAllAssetsAtPath(Path))
            {
                // No null propagation on a UnityEngine.Object: it bypasses Unity's overloaded ==.
                if (loaded != null)
                    EditorUtility.ClearDirty(loaded);
            }
        }
    }
}
