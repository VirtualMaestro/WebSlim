using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build.Reporting;

namespace WebSlim.BuildLevers.Reporting
{
    /// <summary>
    /// <c>BuildReport.packedAssets</c> rolled up per source asset. This is the single source of
    /// packed-asset data for the whole package: the size report prints it, and the guard matches
    /// its deny-list against it. Nothing else may re-read <c>report.packedAssets</c>, or the two
    /// can disagree about what shipped.
    /// <para>
    /// The numbers are <b>uncompressed</b> bytes. An asset lever is judged on the compressed
    /// delta, and the ratio runs from 6:1 to 3.5:1 depending on the content.
    /// </para>
    /// </summary>
    public sealed class PackedAssetIndex
    {
        private readonly Dictionary<string, long> _bySourceAsset;

        private PackedAssetIndex(Dictionary<string, long> bySourceAsset, long unattributedBytes)
        {
            _bySourceAsset = bySourceAsset;
            UnattributedBytes = unattributedBytes;
            TotalPackedBytes = bySourceAsset.Values.Sum();
        }

        /// <summary>Packed bytes per <c>sourceAssetPath</c>, summed over every packed file.</summary>
        public IReadOnlyDictionary<string, long> BySourceAsset => _bySourceAsset;

        /// <summary>Sum of <see cref="BySourceAsset"/>, i.e. attributed bytes only.</summary>
        public long TotalPackedBytes { get; }

        /// <summary>
        /// Bytes belonging to entries with no source asset — generated content, which has no path
        /// and so cannot be named by a lever. Reported so the total stays honest rather than
        /// quietly short.
        /// </summary>
        public long UnattributedBytes { get; }

        public static PackedAssetIndex From(BuildReport report)
        {
            if (report == null)
                throw new ArgumentNullException(nameof(report));

            var entries = report.packedAssets
                .SelectMany(packed => packed.contents)
                .Select(content => (path: content.sourceAssetPath, size: content.packedSize));

            return From(entries);
        }

        internal static PackedAssetIndex From(IEnumerable<(string path, ulong size)> entries)
        {
            var unattributed = 0L;
            var rolled = RollUp(entries, ref unattributed);

            return new PackedAssetIndex(rolled, unattributed);
        }

        /// <summary>
        /// The aggregation itself, split out because <c>PackedAssetInfo</c> is not publicly
        /// constructible and therefore cannot be built in a test.
        /// </summary>
        internal static Dictionary<string, long> RollUp(IEnumerable<(string path, ulong size)> entries,
            ref long unattributedBytes)
        {
            var bySource = new Dictionary<string, long>(StringComparer.Ordinal);

            foreach (var entry in entries)
            {
                if (string.IsNullOrEmpty(entry.path))
                {
                    unattributedBytes += (long)entry.size;
                    continue;
                }

                bySource.TryGetValue(entry.path, out var size);
                bySource[entry.path] = size + (long)entry.size;
            }

            return bySource;
        }

        /// <summary>The <paramref name="count"/> biggest source assets, largest first.</summary>
        public IEnumerable<KeyValuePair<string, long>> Largest(int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), count,
                    "Largest(count) needs a non-negative count.");

            return _bySourceAsset
                .OrderByDescending(entry => entry.Value)
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .Take(count);
        }
    }
}
