using System;
using UnityEngine;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// Per-project configuration for L2, submodule stripping.
    /// <para>
    /// A profile is bound to the editor version that produced it. The 2026-09-18 re-record went from
    /// 184 submodules (50 used) to 165 (67 used) with the taxonomy itself changed, so replaying a
    /// profile across versions strips the wrong things and says nothing about it.
    /// </para>
    /// </summary>
    [Serializable]
    public sealed class SubmoduleStrippingProfileSettings
    {
        [Tooltip("Directory holding submodule_report-<unityVersion>.json profiles.")]
        [SerializeField] private string profileDirectory = "docs";

        [Tooltip("Legacy single-file profile path, used only when no versioned profile exists.")]
        [SerializeField] private string legacyProfilePath = "Builds/profiling-report.json";

        [Tooltip("Ship with missing submodules ignored instead of logged. Off by default: the " +
            "first run of this package should surface an unplayed path as a log line, not a dead build.")]
        [SerializeField] private bool releaseMode;

        [Tooltip("Run wasm-opt -Oz once more over the stripped wasm. Only on a wasm2023 build: the " +
            "feature set it enables is wasm2023's, and on an older target it could emit instructions " +
            "the browser floor does not have.")]
        [SerializeField] private bool secondOptimizePass = true;

        public string ProfileDirectory =>
            string.IsNullOrWhiteSpace(profileDirectory) ? "docs" : profileDirectory;

        public string LegacyProfilePath =>
            string.IsNullOrWhiteSpace(legacyProfilePath) ? "Builds/profiling-report.json" : legacyProfilePath;

        public bool ReleaseMode => releaseMode;

        public bool SecondOptimizePass => secondOptimizePass;
    }
}
