using System;
using System.Collections.Generic;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// Finds the submodule profile for the editor version actually running, and refuses clearly
    /// when there is none.
    /// <para>
    /// A profile is expensive — it can only be produced by a human playing through every feature of
    /// an instrumented build — and it is bound to the version that produced it. The 2026-09-18
    /// re-record went from 184 submodules (50 used) to 165 (67 used) with the taxonomy itself
    /// changed: UI Toolkit no longer splits per widget, Animation and Box2D now do. Replaying one
    /// across versions strips the wrong things silently.
    /// </para>
    /// </summary>
    public static class SubmoduleProfileResolver
    {
        public const string EnvironmentVariable = "WEBSLIM_PROFILE_REPORT";

        /// <summary>
        /// Resolution order: the environment variable, the versioned path, the same path under the
        /// short <c>major.minor</c> version, then the legacy single-file path.
        /// </summary>
        public static bool TryResolve(string environmentValue,
            SubmoduleStrippingProfileSettings settings, string unityVersion,
            Func<string, bool> exists, out string path, out string refusal)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            if (exists == null)
                throw new ArgumentNullException(nameof(exists));

            refusal = null;

            foreach (var candidate in Candidates(environmentValue, settings, unityVersion))
            {
                if (exists(candidate) == false)
                    continue;

                path = candidate;
                return true;
            }

            path = null;
            refusal = $"L2: no submodule profile for {unityVersion}. Run BuildAndInstrument, play " +
                $"through every feature, save the report to " +
                $"'{VersionedPath(settings, unityVersion)}'. A profile from another editor version " +
                "describes a different submodule set and must not be replayed.";

            return false;
        }

        internal static IEnumerable<string> Candidates(string environmentValue,
            SubmoduleStrippingProfileSettings settings, string unityVersion)
        {
            if (string.IsNullOrWhiteSpace(environmentValue) == false)
                yield return environmentValue;

            yield return VersionedPath(settings, unityVersion);

            var shortVersion = ShortVersion(unityVersion);

            if (string.Equals(shortVersion, unityVersion, StringComparison.Ordinal) == false)
                yield return $"{settings.ProfileDirectory}/submodule_report-{shortVersion}.json";

            yield return settings.LegacyProfilePath;
        }

        public static string VersionedPath(SubmoduleStrippingProfileSettings settings, string unityVersion) =>
            $"{settings.ProfileDirectory}/submodule_report-{unityVersion}.json";

        /// <summary>
        /// The version a profile file names, when its name follows
        /// <c>submodule_report-&lt;version&gt;.json</c>, or null when it does not.
        /// <para>
        /// This is the cross-version tripwire that actually fires in practice: pointing the strip
        /// pass at <c>submodule_report-6000.3.json</c> while running 6.6. Comparing the profile's
        /// submodule names against the tool's own list would be stronger, but the stripping tool
        /// exposes no list of the submodules it knows about — see <c>SubmoduleProfile.OverlapsWith</c>
        /// for the check a caller that does have one can make.
        /// </para>
        /// </summary>
        public static string VersionInFileName(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            const string marker = "submodule_report-";
            var name = System.IO.Path.GetFileNameWithoutExtension(path) ?? string.Empty;
            var at = name.IndexOf(marker, StringComparison.Ordinal);

            return at < 0 ? null : name.Substring(at + marker.Length);
        }

        /// <summary>The profile's own version when it disagrees with the running editor, else null.</summary>
        public static string VersionMismatch(string path, string unityVersion)
        {
            var declared = VersionInFileName(path);

            if (string.IsNullOrEmpty(declared))
                return null;

            return ShortVersion(declared) == ShortVersion(unityVersion) ? null : declared;
        }

        /// <summary>
        /// <c>6000.6.1f1</c> to <c>6000.6</c>. The profiles are recorded per minor release, because
        /// that is the granularity at which Unity reshapes the submodule taxonomy; a patch release
        /// has never moved it.
        /// </summary>
        public static string ShortVersion(string unityVersion)
        {
            if (string.IsNullOrEmpty(unityVersion))
                return unityVersion;

            var parts = unityVersion.Split('.');

            return parts.Length < 2 ? unityVersion : $"{parts[0]}.{parts[1]}";
        }
    }
}
