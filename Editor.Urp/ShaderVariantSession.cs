using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Urp
{
    /// <summary>
    /// What the shader-variant stripper needs while Unity is compiling shaders, and the counts it
    /// leaves behind.
    /// <para>
    /// The stripper is constructed by Unity, so it cannot be handed the settings; it reads them
    /// once through here. The cleared counts go to a side file because the lever reports its
    /// outcome long before the first shader is compiled.
    /// </para>
    /// </summary>
    internal static class ShaderVariantSession
    {
        public const string ClearedPath = "Temp/webslim-shader-variants.txt";

        private const string LeverId = "L4";

        private static bool? _active;
        private static HashSet<string> _shaderNames;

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

        public static bool IsConfigured(string shaderName)
        {
            _shaderNames = _shaderNames ?? new HashSet<string>(
                WebSlimSettings.Resolve().ShaderVariants.ShaderNames, StringComparer.Ordinal);

            return _shaderNames.Contains(shaderName);
        }

        public static void Reset()
        {
            _active = null;
            _shaderNames = null;

            try
            {
                if (File.Exists(ClearedPath))
                    File.Delete(ClearedPath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WebSlim] L4: could not clear '{ClearedPath}': " +
                    $"{exception.Message}. The variant counts may include a previous build.");
            }
        }

        public static void RecordCleared(string shaderName, int variants)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ClearedPath) ?? "Temp");
                File.AppendAllText(ClearedPath,
                    $"{shaderName}\t{variants.ToString(CultureInfo.InvariantCulture)}{Environment.NewLine}");
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WebSlim] L4: could not record {variants} cleared variants of " +
                    $"'{shaderName}': {exception.Message}. The L4 verdict will understate the effect.");
            }
        }

        /// <summary>Cleared variants per shader, summed over every snippet of that shader.</summary>
        public static IReadOnlyDictionary<string, int> Cleared()
        {
            var totals = new Dictionary<string, int>(StringComparer.Ordinal);

            try
            {
                if (File.Exists(ClearedPath) == false)
                    return totals;

                foreach (var line in File.ReadAllLines(ClearedPath))
                {
                    var parts = line.Split('\t');

                    if (parts.Length != 2 ||
                        int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out var variants) == false)
                        continue;

                    totals.TryGetValue(parts[0], out var running);
                    totals[parts[0]] = running + variants;
                }
            }
            catch (Exception)
            {
                return totals;
            }

            return totals;
        }

        /// <summary>Configured shaders that never showed up in this build — a stale list rots quietly.</summary>
        public static IEnumerable<string> NeverCompiled(IReadOnlyDictionary<string, int> cleared) =>
            WebSlimSettings.Resolve().ShaderVariants.ShaderNames
                .Where(name => cleared.ContainsKey(name) == false);
    }
}
