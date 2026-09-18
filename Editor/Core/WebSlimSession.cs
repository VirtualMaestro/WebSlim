using UnityEditor;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// The few facts that have to survive a domain reload but must not outlive the editor session.
    /// <para>
    /// <see cref="KeepDebugSymbols"/> is the one case where two levers want opposite things. L1
    /// forces <c>debugSymbolMode = Off</c>, because leaving it at <c>Embedded</c> silently adds
    /// ~2.2 MB of wasm to the next build. L2 needs <c>Embedded</c> for the build it is about to
    /// strip, because the stripping tool maps wasm functions to submodules through the debug
    /// symbols and fails with "Build is missing debug information" without them.
    /// </para>
    /// <para>
    /// Without this flag the two silently cancel: L2 sets <c>Embedded</c>, the build starts, L1's
    /// preprocess callback sets it back to <c>Off</c>, and the strip pass then refuses a build that
    /// looks correct in every other way.
    /// </para>
    /// </summary>
    public static class WebSlimSession
    {
        private const string KeepDebugSymbolsKey = "WebSlim.KeepDebugSymbols";

        public static bool KeepDebugSymbols
        {
            get => SessionState.GetBool(KeepDebugSymbolsKey, false);
            set => SessionState.SetBool(KeepDebugSymbolsKey, value);
        }
    }
}
