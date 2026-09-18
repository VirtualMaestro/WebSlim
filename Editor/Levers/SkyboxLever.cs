using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// L5 — the built-in skybox and lighting data every scene Unity creates carries whether or not
    /// anything renders them. The largest single asset lever measured on this test bed:
    /// <c>Resources/unity_builtin_extra</c> drops out at 538,829 B uncompressed, Textures 632.4 KB
    /// to 120.2 KB.
    /// <para>
    /// The line that matters is nulling the lighting data, not the skybox material. Nulling the
    /// material alone removed 7,840 B; <c>Default-Skybox-Cubemap</c> (524,492 B) is held by the
    /// LightingData asset.
    /// </para>
    /// </summary>
    public sealed class SkyboxLever : IWebSlimLever
    {
        private readonly ISceneInspection _scenes;

        public SkyboxLever() : this(new SceneTextInspection())
        {
        }

        internal SkyboxLever(ISceneInspection scenes)
        {
            _scenes = scenes ?? throw new System.ArgumentNullException(nameof(scenes));
        }

        public string Id => "L5";

        public string Title => "Skybox and built-in lighting data";

        public int Order => 50;

        public bool IsSupported(WebSlimContext context)
        {
            if (context.Target != BuildTarget.WebGL || context.IsDevelopmentBuild)
                return false;

            var refused = false;

            foreach (var scene in _scenes.EnabledScenes())
            {
                var reason = scene.RefusalReason;

                if (reason == null)
                    continue;

                context.Log.Warn($"L5 skipped: '{scene.Path}' — {reason}. Removing the skybox " +
                    "would change what renders.");
                refused = true;
            }

            return refused == false;
        }

        /// <summary>
        /// The container the cubemap arrives in — with a budget rather than a demand for absence.
        /// <para>
        /// Measured on the reference project: 538,829 B with the lever off, 6,476 B with it on. The
        /// container does not leave the build, because an ordinary project also uses a handful of
        /// built-in assets that live in it; what leaves is the 524,492 B cubemap. Claiming absence
        /// fails every build for the wrong reason, so the claim is the budget.
        /// </para>
        /// </summary>
        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context) => new[]
        {
            new DenyListEntry("*Resources/unity_builtin_extra*", Id,
                "the built-in skybox cubemap and its lighting data are removed from every scene at build time",
                maxPackedBytes: 65536)
        };

        public LeverOutcome Apply(WebSlimContext context)
        {
            var scenes = _scenes.EnabledScenes();
            var dirty = 0;

            foreach (var scene in scenes)
            {
                context.Log.Verbose($"L5: {scene.Path} — skybox " +
                    $"{(scene.HasSkybox ? "to clear" : "already null")}, lightingData " +
                    $"{(scene.HasLightingData ? "to clear" : "already null")}.");

                if (scene.HasSkybox || scene.HasLightingData)
                    dirty++;
            }

            // The scenes are cleared by SkyboxSceneProcessor, which runs later on the temporary
            // build copy. This only decides — and says — whether there is anything to clear.
            return dirty > 0 ? LeverOutcome.Applied : LeverOutcome.NothingToDo;
        }

        /// <summary>
        /// Runs on the temporary copy of each scene before it is serialized into the player, so the
        /// reference is gone before dependencies are collected and the scene assets on disk are
        /// never touched — no revert step, nothing to keep in sync.
        /// </summary>
        internal sealed class SkyboxSceneProcessor : IProcessSceneWithReport
        {
            public int callbackOrder => 0;

            public void OnProcessScene(Scene scene, BuildReport report)
            {
                // Null for Play mode, which must keep the editor lighting the user sees.
                if (report == null)
                    return;

                // The run record rather than the settings: a scene callback and the lever must
                // agree even across a domain reload.
                var record = LeverRunRecord.Load(LeverRunRecord.DefaultPath, out _);

                if (record == null || record.Outcomes.TryGetValue("L5", out var outcome) == false ||
                    outcome != LeverOutcome.Applied)
                    return;

                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.customReflectionTexture = null;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                Lightmapping.lightingDataAsset = null;

                Debug.Log($"[WebSlim] L5: '{scene.name}' — skybox, skybox ambient and the built-in " +
                    "lighting data removed from the build copy.");
            }
        }
    }
}
