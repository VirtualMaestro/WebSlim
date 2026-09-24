using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// Runs L9 after every Web build.
    /// <para>
    /// A build made for submodule stripping is skipped: the strip pass rewrites the wasm with Unity's
    /// window afterwards, so it runs L9 itself once it is done. <c>callbackOrder</c> 1000 puts this
    /// after the stripping tool's own callbacks (0 and 1) and before the guard (2000), which reads
    /// the build report and not the files.
    /// </para>
    /// </summary>
    public sealed class BrotliRecompressProcessor : IPostprocessBuildWithReport
    {
        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL)
                return;

            var context = WebSlimContext.FromEditorState(report.summary.platform,
                (report.summary.options & BuildOptions.Development) != 0);

            if (context.LeversOff || context.Settings.IsDisabled(BrotliRecompressor.LeverId))
            {
                context.Log.Verbose($"{BrotliRecompressor.LeverId}: off for this build.");
                return;
            }

            if (WebSlimSession.KeepDebugSymbols)
            {
                context.Log.Verbose($"{BrotliRecompressor.LeverId}: skipped for a build that will be " +
                    "stripped; the strip pass runs it.");
                return;
            }

            BrotliRecompressor.Recompress(report.summary.outputPath, context.Settings.BrotliWindow,
                context.Log);
        }
    }
}
