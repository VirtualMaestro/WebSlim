using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Urp
{
    /// <summary>
    /// What the URP strippers need at the moment Core asks them, and the evidence they leave behind.
    /// <para>
    /// Core queries a stripper's <c>active</c> property while serializing the global settings for
    /// the player, which can be after a domain reload, so the answer comes from the run record on
    /// disk rather than from a static set during the preprocess callback.
    /// </para>
    /// <para>
    /// Each container a stripper actually removes is appended to a side file. That file — not a
    /// guess — is what settles whether L3 still pays on a given URP version.
    /// </para>
    /// </summary>
    internal static class UrpStripSession
    {
        public const string StrippedPath = "Temp/webslim-urp-stripped.txt";

        private const string LeverId = "L3";

        private static bool? _active;

        /// <summary>True when the run record says L3 was applied for this build.</summary>
        public static bool Active
        {
            get
            {
                if (_active.HasValue)
                    return _active.Value;

                var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out _);

                _active = record != null &&
                    record.Outcomes.TryGetValue(LeverId, out var outcome) &&
                    outcome == LeverOutcome.Applied;

                return _active.Value;
            }
        }

        /// <summary>Forgets the cached answer. Called when a run starts, so one editor session can build twice.</summary>
        public static void Reset()
        {
            _active = null;

            try
            {
                if (File.Exists(StrippedPath))
                    File.Delete(StrippedPath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WebSlim] L3: could not clear '{StrippedPath}': " +
                    $"{exception.Message}. The verdict may include a previous build's containers.");
            }
        }

        public static void RecordStripped(string containerTypeName)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StrippedPath) ?? "Temp");
                File.AppendAllText(StrippedPath, containerTypeName + Environment.NewLine);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WebSlim] L3: could not record '{containerTypeName}' as " +
                    $"stripped: {exception.Message}. The L3 verdict will understate the effect.");
            }
        }

        /// <summary>The containers removed during this build, as reported by the strippers themselves.</summary>
        public static IReadOnlyList<string> Stripped()
        {
            try
            {
                if (File.Exists(StrippedPath) == false)
                    return Array.Empty<string>();

                return File.ReadAllLines(StrippedPath);
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
        }
    }
}
