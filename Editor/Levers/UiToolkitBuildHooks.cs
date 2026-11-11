using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// The parts of L11 that are not a pre-build step: the linker roots, and the restore.
    /// <para>
    /// <b>Linker roots.</b> The editor writes the types the build's content instances into
    /// <c>TypesInScenes.xml</c> and <c>SerializedTypes.xml</c>, and UnityLinker keeps them. A UI
    /// Toolkit asset in the content, such as the <c>PanelSettings</c> of the runtime Rendering
    /// Debugger that URP's global settings reference, roots the whole managed module that way.
    /// <c>GenerateAdditionalLinkXmlFile</c> is the one public point between those files being
    /// written and being read.
    /// </para>
    /// <para>
    /// <b>Restore.</b> A failed build never reaches its postprocess callback, and rewritten
    /// package files that outlive the build stop the next editor start from compiling. So the
    /// restore has four triggers, all of them the same idempotent call: the postprocess callback,
    /// the editor quitting (which covers a failed batchmode build, in the same process), the next
    /// editor load, and <see cref="UiToolkitLever.Restore"/> by hand.
    /// </para>
    /// </summary>
    internal sealed class UiToolkitBuildHooks : IUnityLinkerProcessor, IPostprocessBuildWithReport
    {
        private const string LinkerInputs = "Library/Bee/artifacts/UnityLinkerInputs";

        private static readonly string[] RootFiles = { "TypesInScenes.xml", "SerializedTypes.xml" };

        // After L9 at 1000, before the guards at 2000 and 2001: a guard that fails the build must
        // not leave the files rewritten.
        public int callbackOrder => 1500;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            if (SessionState.GetBool(UiToolkitLever.AppliedKey, false) == false)
                return null;

            var log = new WebSlimLog();

#pragma warning disable CS0618 // inputDirectory is where 2022.3 writes the files; kept for the same reason the reference keeps it
            _Trim(data.inputDirectory, log);
#pragma warning restore CS0618
            _Trim(LinkerInputs, log);

            return null;
        }

        public void OnPostprocessBuild(BuildReport report) => UiToolkitLever.RestoreBecause("the end of the build");

        [InitializeOnLoadMethod]
        private static void _OnLoad()
        {
            // An Asset Import Worker loads this domain too, in the middle of a build, and it is not
            // building anything. Measured on 6000.6.8f1: without this line a worker put the files
            // back before the player was compiled, and the build failed on the Input System.
            if (AssetDatabase.IsAssetImportWorkerProcess())
                return;

            EditorApplication.quitting += _OnQuitting;

            if (BuildPipeline.isBuildingPlayer == false)
                UiToolkitLever.RestoreBecause("an editor load");
        }

        private static void _OnQuitting() => UiToolkitLever.RestoreBecause("the editor quitting");

        private static void _Trim(string directory, WebSlimLog log)
        {
            if (string.IsNullOrEmpty(directory))
                return;

            foreach (var name in RootFiles)
            {
                var path = Path.Combine(directory, name);

                if (File.Exists(path) == false)
                    continue;

                var trimmed = UiToolkitRewrites.RemoveAssemblyFromLinkXml(File.ReadAllText(path),
                    UiToolkitLever.ManagedAssembly, out var removed);

                if (removed == 0)
                    continue;

                File.WriteAllText(path, trimmed);
                log.Info($"L11: removed {removed} linker root(s) for {UiToolkitLever.ManagedAssembly} " +
                    $"from '{path}'.");
            }
        }
    }
}
