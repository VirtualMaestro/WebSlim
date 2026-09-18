using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// Runs the levers and writes the run record the guard reads back after the build.
    /// <para>
    /// <c>callbackOrder</c> is -2000, ahead of any shader-preprocessing lever (which sits at
    /// -1000), so the record exists before the first shader callback runs.
    /// </para>
    /// </summary>
    public sealed class LeverBuildProcessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => -2000;

        public void OnPreprocessBuild(BuildReport report)
        {
            var context = WebSlimContext.FromEditorState(report.summary.platform,
                (report.summary.options & BuildOptions.Development) != 0);

            var record = LeverRunner.Run(context);
            record.Save(LeverRunRecord.DefaultPath);
        }
    }
}
