using System.Collections.Generic;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// One build-size lever. Implement it anywhere in an editor assembly and <c>LeverRunner</c>
    /// finds it through <c>TypeCache</c>.
    /// <para>
    /// <see cref="ExpectedAbsent"/> is the non-negotiable part of the contract: a lever declares,
    /// in code, what must be gone from the player if it worked. That is what makes the guard part
    /// of the core rather than a hand-maintained list bolted on at the end — the deny-list cannot
    /// drift away from the levers it guards, because the levers write it.
    /// </para>
    /// </summary>
    public interface IWebSlimLever
    {
        /// <summary>Catalogue id, e.g. <c>"L5"</c>. Shared with `docs/webgl-size-levers.md`; duplicates are a hard error.</summary>
        string Id { get; }

        /// <summary>Human title used in log lines and in the guard's failure message.</summary>
        string Title { get; }

        /// <summary>Lower runs first.</summary>
        int Order { get; }

        /// <summary>
        /// Preconditions the lever cannot fix: no URP, the wrong renderer, WebGPU in the graphics
        /// API list. It must not consult user configuration — that is <c>disabledLeverIds</c>.
        /// </summary>
        bool IsSupported(WebSlimContext context);

        /// <summary>
        /// What must be absent from the player if this lever did its job. Returning nothing is
        /// allowed but warned about: such a lever is one the guard cannot check.
        /// </summary>
        IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context);

        LeverOutcome Apply(WebSlimContext context);
    }
}
