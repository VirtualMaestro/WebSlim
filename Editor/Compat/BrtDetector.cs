using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace WebSlim.BuildLevers.Compat
{
    /// <summary>
    /// Owns the <c>WEBSLIM_BRT</c> scripting define, and is the only code allowed to write it.
    ///
    /// Build Report Tool is a vendored Asset Store asset with its own asmdef, not a UPM package, so
    /// <c>versionDefines</c> — which resolves package dependencies — cannot see it. A scripting
    /// define driven by a type probe is the only mechanism that can, and the adapter assembly is
    /// gated on it through <c>defineConstraints</c>.
    /// </summary>
    [InitializeOnLoad]
    internal static class BrtDetector
    {
        private const string Define = "WEBSLIM_BRT";

        /// <summary>
        /// Probed by type, not by path: the asset can be vendored anywhere under <c>Assets/</c>,
        /// but its assembly name is fixed by its asmdef.
        /// </summary>
        private const string BrtTypeName = "BuildReportTool.ReportGenerator, BuildReportTool";

        private const string Tag = "[WebSlim]";

        static BrtDetector()
        {
            _Sync();
        }

        private static void _Sync()
        {
            // Run inline, not from delayCall: a batchmode editor started with -quit never
            // processes a delayed callback, so a deferred detector never fires there — measured,
            // the define was simply never written. `isUpdating` is not checked either, for the
            // same reason: it is true during the startup import, which is exactly when this runs.
            //
            // The loop this could cause is broken by the write-only-on-change check below, which
            // is the real mitigation; the isCompiling re-arm only keeps the write out of the
            // middle of a compile.
            if (EditorApplication.isCompiling)
            {
                EditorApplication.delayCall += _Sync;
                return;
            }

            var group = EditorUserBuildSettings.selectedBuildTargetGroup;

            if (group == BuildTargetGroup.Unknown)
                return;

            var target = NamedBuildTarget.FromBuildTargetGroup(group);
            var present = Type.GetType(BrtTypeName) != null;

            if (_TryReadSymbols(target, group, out var symbols) == false)
                return;

            var defined = symbols.Contains(Define);

            // Write only on a real change. An unconditional write reloads the domain on every
            // load and makes the editor unusable.
            if (defined == present)
                return;

            if (present)
                symbols.Add(Define);
            else
                symbols.RemoveAll(symbol => symbol == Define);

            try
            {
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));

                // Batchmode quits without an implicit settings save; without this the define is
                // set in memory, the recompile never happens, and the adapter silently stays out.
                AssetDatabase.SaveAssets();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{Tag} Could not update {Define} for '{group}': " +
                    $"{exception.Message}. BRT reporting stays off.");
                return;
            }

            if (present)
                Debug.Log($"{Tag} Build Report Tool detected; {Define} added for {group}.");
            else
                Debug.Log($"{Tag} Build Report Tool absent; {Define} removed for {group}.");
        }

        private static bool _TryReadSymbols(NamedBuildTarget target, BuildTargetGroup group,
            out List<string> symbols)
        {
            try
            {
                symbols = PlayerSettings.GetScriptingDefineSymbols(target)
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(symbol => symbol.Trim())
                    .Where(symbol => symbol.Length > 0)
                    .ToList();

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{Tag} Could not read scripting defines for '{group}': " +
                    $"{exception.Message}. BRT reporting stays off.");
                symbols = null;
                return false;
            }
        }
    }
}
