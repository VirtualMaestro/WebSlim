namespace WebSlim.BuildLevers.Core
{
    /// <summary>What the guard does when an asset a lever reported removing is still in the player.</summary>
    public enum GuardSeverity
    {
        /// <summary>Fail the build. The default: a lever that stopped paying is not a detail.</summary>
        FailBuild,

        /// <summary>Log at error level and let the build through.</summary>
        WarnOnly
    }
}
