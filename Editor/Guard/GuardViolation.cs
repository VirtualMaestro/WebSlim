namespace WebSlim.BuildLevers.Guard
{
    /// <summary>
    /// An asset a lever reported removing that is still in the player. Carries everything the
    /// failure message needs, so acting on it never requires opening the plan.
    /// </summary>
    public readonly struct GuardViolation
    {
        public GuardViolation(string pattern, string leverId, string reason, string matchedPath,
            long packedBytes, long maxPackedBytes = 0)
        {
            MaxPackedBytes = maxPackedBytes;
            Pattern = pattern;
            LeverId = leverId;
            Reason = reason;
            MatchedPath = matchedPath;
            PackedBytes = packedBytes;
        }

        public string Pattern { get; }
        public string LeverId { get; }
        public string Reason { get; }
        public string MatchedPath { get; }
        public long PackedBytes { get; }

        /// <summary>The budget the lever promised, or zero when it promised outright absence.</summary>
        public long MaxPackedBytes { get; }

        public string Describe(string leverTitle) =>
            $"{LeverId} '{leverTitle}': `{MatchedPath}` ({PackedBytes:N0} B packed) matches deny " +
            $"pattern `{Pattern}` — " +
            (MaxPackedBytes > 0
                ? $"the lever reported Applied but this is still over the {MaxPackedBytes:N0} B it " +
                  "promises to leave."
                : "the lever reported Applied but the asset is still in the player.") +
            " Either the lever broke, or the engine changed and the lever is now redundant. " +
            $"Reason on record: {(string.IsNullOrEmpty(Reason) ? "(none given)" : Reason)}";
    }
}
