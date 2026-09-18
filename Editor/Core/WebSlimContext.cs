using System;
using UnityEditor;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// Everything a lever is allowed to know about the build it is running in. Built once per build
    /// by <c>LeverRunner</c>, so every lever sees the same snapshot.
    /// </summary>
    public sealed class WebSlimContext
    {
        public WebSlimContext(BuildTarget target, bool isDevelopmentBuild, WebSlimSettings settings,
            WebSlimLog log, bool leversOff)
        {
            Target = target;
            IsDevelopmentBuild = isDevelopmentBuild;
            Settings = settings != null
                ? settings
                : throw new ArgumentNullException(nameof(settings));
            Log = log ?? throw new ArgumentNullException(nameof(log));
            LeversOff = leversOff;
        }

        public BuildTarget Target { get; }

        public bool IsDevelopmentBuild { get; }

        public WebSlimSettings Settings { get; }

        public WebSlimLog Log { get; }

        /// <summary>
        /// The zero point. <c>WEBSLIM_LEVERS_OFF=1</c> builds the project as if none of these
        /// levers existed, which is the only way to tell "Unity fixed it" apart from "our lever
        /// stopped working" after an engine upgrade. It disables the guard as well — a zero-point
        /// build is supposed to contain every denied asset.
        /// </summary>
        public bool LeversOff { get; }

        /// <summary>The context a build callback runs in: current target, current settings, env off-switch.</summary>
        public static WebSlimContext FromEditorState(BuildTarget target, bool isDevelopmentBuild) =>
            new WebSlimContext(target, isDevelopmentBuild, WebSlimSettings.Resolve(), new WebSlimLog(),
                Environment.GetEnvironmentVariable("WEBSLIM_LEVERS_OFF") == "1");
    }
}
