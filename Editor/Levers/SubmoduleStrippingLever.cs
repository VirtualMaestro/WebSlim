using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// L2 — Web submodule stripping, the largest lever in the catalogue at −1,158,688 B of wasm
    /// (−19.8 %) on Unity 6000.6.1f1.
    /// <para>
    /// It does not run inside a normal player build: it is a post-build pass over the produced
    /// wasm, driven from <c>Tools/WebSlim/Submodule Stripping/…</c> or from batchmode. During an
    /// ordinary build it reports <see cref="LeverOutcome.SkippedByConfig"/> so the guard is not
    /// misled into thinking a strip happened.
    /// </para>
    /// </summary>
    public sealed class SubmoduleStrippingLever : IWebSlimLever
    {
        public string Id => "L2";

        /// <summary>Last: it post-processes a finished wasm.</summary>
        public int Order => 90;

        public string Title => "Web submodule stripping";

        public bool IsSupported(WebSlimContext context) =>
            context.Target == BuildTarget.WebGL && context.IsDevelopmentBuild == false;

        /// <summary>
        /// Empty: submodule removal is invisible in <c>packedAssets</c>. The lever's effect is
        /// asserted by the recorded wasm delta instead.
        /// </summary>
        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context) =>
            Enumerable.Empty<DenyListEntry>();

        public LeverOutcome Apply(WebSlimContext context)
        {
            context.Log.Verbose("L2: submodule stripping is a post-build pass and does not run " +
                "inside a player build. Use Tools/WebSlim/Submodule Stripping/Strip From Report, " +
                "or the matching batchmode entry point.");

            return LeverOutcome.SkippedByConfig;
        }
    }
}
