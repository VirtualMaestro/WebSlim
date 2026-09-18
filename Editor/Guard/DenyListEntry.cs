using System;

namespace WebSlim.BuildLevers.Guard
{
    /// <summary>
    /// One thing that must be absent from the player if the owning lever did its job. The guard's
    /// deny-list is assembled from these, which is what keeps it from drifting away from the levers
    /// it guards: a lever declares its own effect, nobody maintains a list by hand.
    /// </summary>
    public readonly struct DenyListEntry
    {
        /// <summary>
        /// Matched against a <c>sourceAssetPath</c>. A leading and/or trailing <c>*</c> is the only
        /// wildcard; everything else is literal. Matching is done with string operations rather
        /// than a regex on purpose — a malformed pattern must not be able to throw during a build.
        /// </summary>
        public string Pattern { get; }

        /// <summary>Catalogue id of the lever that owns this entry, or <c>"user"</c> for a settings entry.</summary>
        public string LeverId { get; }

        /// <summary>Why this asset is expected to be gone, in a sentence the failure message can print.</summary>
        public string Reason { get; }

        public DenyListEntry(string pattern, string leverId, string reason)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                throw new ArgumentException("A deny-list entry needs a pattern.", nameof(pattern));

            if (string.IsNullOrWhiteSpace(leverId))
                throw new ArgumentException("A deny-list entry needs an owning lever id.", nameof(leverId));

            Pattern = pattern;
            LeverId = leverId;
            Reason = reason ?? string.Empty;
        }

        /// <summary>
        /// Case-insensitive on purpose: the patterns are hand-written while the paths come from
        /// Unity, and a casing slip must not turn into a lever that is silently never checked.
        /// </summary>
        public bool Matches(string sourceAssetPath)
        {
            if (string.IsNullOrEmpty(sourceAssetPath))
                return false;

            var pattern = Pattern;
            var startsWildcard = pattern.Length > 0 && pattern[0] == '*';
            var endsWildcard = pattern.Length > 1 && pattern[pattern.Length - 1] == '*';

            var core = pattern.Substring(startsWildcard ? 1 : 0,
                pattern.Length - (startsWildcard ? 1 : 0) - (endsWildcard ? 1 : 0));

            if (core.Length == 0)
                return true;

            if (startsWildcard && endsWildcard)
                return sourceAssetPath.IndexOf(core, StringComparison.OrdinalIgnoreCase) >= 0;

            if (startsWildcard)
                return sourceAssetPath.EndsWith(core, StringComparison.OrdinalIgnoreCase);

            if (endsWildcard)
                return sourceAssetPath.StartsWith(core, StringComparison.OrdinalIgnoreCase);

            return string.Equals(sourceAssetPath, core, StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString() => $"{Pattern} ({LeverId})";
    }
}
