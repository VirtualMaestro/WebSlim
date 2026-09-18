using UnityEngine;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// One logging surface for the whole package, so every line is greppable by the same prefix and
    /// nothing in here reaches for <c>Debug</c> directly.
    /// <para>
    /// Verbose is on by default, which is this package's policy: a lever that fails silently is the
    /// normal failure mode here, so the build log is the product. Define <c>WEBSLIM_QUIET</c> to
    /// turn the verbose half off without touching code.
    /// </para>
    /// </summary>
    public sealed class WebSlimLog
    {
        private const string Tag = "[WebSlim]";

#if WEBSLIM_QUIET
        public const bool VerboseEnabled = false;
#else
        public const bool VerboseEnabled = true;
#endif

        public void Info(string message) => Debug.Log($"{Tag} {message}");

        public void Verbose(string message)
        {
            if (VerboseEnabled == false)
                return;

            Debug.Log($"{Tag} {message}");
        }

        public void Warn(string message) => Debug.LogWarning($"{Tag} {message}");

        public void Error(string message) => Debug.LogError($"{Tag} {message}");
    }
}
