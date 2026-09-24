using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.Guard
{
    /// <summary>
    /// Fails the build when it links an engine module the project did not list in
    /// <c>allowedEngineModules</c>. The failure names the reasons the build gives for the module.
    /// <para>
    /// Removing a module saves little once engine code stripping and L2 are working. What a module
    /// allowlist buys is enforcement: a stray <c>Rigidbody</c>, or a package that pulls UI Toolkit
    /// in, becomes a build error the day it lands, not a size regression somebody finds later. Same
    /// severity setting as the asset guard.
    /// </para>
    /// </summary>
    public sealed class EngineModuleGuard : IPostprocessBuildWithReport
    {
        public int callbackOrder => 2001;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL)
                return;

            var context = WebSlimContext.FromEditorState(report.summary.platform,
                (report.summary.options & BuildOptions.Development) != 0);
            var allowed = context.Settings.AllowedEngineModules;

            if (context.LeversOff || allowed.Count == 0)
                return;

            var modules = EngineModules.From(report);

            if (modules.Count == 0)
            {
                context.Log.Warn("Module guard: this build has no stripping info, so " +
                    "allowedEngineModules was not checked.");
                return;
            }

            var extra = EngineModules.NotAllowed(modules.Select(module => module.Name), allowed);

            if (extra.Count == 0)
            {
                context.Log.Info($"Module guard: {modules.Count} engine modules, all on the allowlist.");
                return;
            }

            var text = "[WebSlim] Module guard: the build links engine module(s) not in " +
                "allowedEngineModules: " + string.Join("; ", modules
                    .Where(module => extra.Contains(module.Name))
                    .Select(module => $"{module.Name} ({string.Join(", ", module.Reasons.Take(4))})")) +
                ". Remove what pulls it in, or add it to the list if it is meant to ship.";

            if (context.Settings.GuardSeverity == GuardSeverity.WarnOnly)
            {
                context.Log.Error(text);
                return;
            }

            throw new BuildFailedException(text);
        }
    }
}
