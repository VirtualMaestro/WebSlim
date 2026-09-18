namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// What a lever reported for one build.
    /// <para>
    /// <see cref="NothingToDo"/> is deliberately distinct from both skip values. "I ran and found
    /// nothing" is the failure this package exists to surface: on 2026-09-18 L7 looked for a folder
    /// Core 17.6 had deleted, found nothing, returned normally, and shipped a build 79 KB fatter
    /// with no error, no warning and no log line. Collapsing that into "I was off" is how a lever
    /// is allowed to rot.
    /// </para>
    /// </summary>
    public enum LeverOutcome
    {
        /// <summary>The lever ran and changed something. Only this outcome contributes deny-list entries.</summary>
        Applied,

        /// <summary>The lever ran and changed nothing. Warned about, never silent.</summary>
        NothingToDo,

        /// <summary>Turned off by settings or by <c>WEBSLIM_LEVERS_OFF</c>.</summary>
        SkippedByConfig,

        /// <summary>Not applicable here — no URP, wrong renderer, wrong graphics API.</summary>
        SkippedByPrecondition
    }
}
