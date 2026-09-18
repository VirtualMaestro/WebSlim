using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Urp
{
    /// <summary>
    /// L3 — the URP resource containers that ship in every player build because nothing strips
    /// them. The lever owns the three strippers in <c>UrpResourceStrippers.cs</c>; Core discovers
    /// those itself, so this type decides whether they are active and reports what they did.
    /// <para>
    /// L3 is also the only lever in the catalogue whose worth on URP 17.6 is an open question: the
    /// container layout moved under it in that release. <see cref="UrpStrippingVerdict"/> answers it
    /// from what the strippers actually removed, rather than leaving it to belief.
    /// </para>
    /// </summary>
    public sealed class UrpResourceLever : IWebSlimLever
    {
        /// <summary>
        /// Containers that must never be stripped, with the reason. A test pins this set: a future
        /// contributor who adds a stripper for one of these fails a test instead of shipping a
        /// player that null-dereferences every frame.
        /// <para>
        /// <c>UniversalRenderPipelineRuntimeTextures</c> — <c>UniversalRenderPipeline.SetupPerFrameShaderConstants</c>
        /// dereferences <c>bayerMatrixTex</c> on it every frame with no null check.
        /// </para>
        /// </summary>
        public static readonly IReadOnlyCollection<string> UnsafeContainers = new[]
        {
            nameof(UniversalRenderPipelineRuntimeTextures)
        };

        public static bool TargetsWebGpu =>
            PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL).Contains(GraphicsDeviceType.WebGPU);

        public string Id => "L3";

        public string Title => "URP resource containers";

        public int Order => 30;

        public bool IsSupported(WebSlimContext context)
        {
            var stripUnusedVariants =
                GraphicsSettings.TryGetRenderPipelineSettings<URPShaderStrippingSetting>(out var stripping) == false ||
                stripping.stripUnusedVariants;

            return IsSupported(context.Target, context.IsDevelopmentBuild, stripUnusedVariants,
                context.Log);
        }

        /// <summary>The decision, separated from reading project settings so a test can state them.</summary>
        internal static bool IsSupported(BuildTarget target, bool isDevelopmentBuild,
            bool stripUnusedVariants, WebSlimLog log)
        {
            if (target != BuildTarget.WebGL || isDevelopmentBuild)
                return false;

            // Turning URP's own stripping off makes every asset-level stripper early-return,
            // including ours, so the lever would report Applied and do nothing (RISK-006).
            if (stripUnusedVariants == false)
            {
                log.Warn("L3 skipped: URP's 'Strip Unused Variants' is off, which makes every URP " +
                    "asset-level stripper early-return. Turn it on in Project Settings > Graphics > " +
                    "URP before expecting L3 to do anything.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// <c>Vrs.InitializeResources</c> calls <c>GetRenderPipelineSettings</c> unguarded once
        /// compute is available, so the VRS container may only be removed when WebGPU is not a
        /// target.
        /// </summary>
        internal static bool CanStripVrs(bool targetsWebGpu) => targetsWebGpu == false;

        /// <summary>
        /// Gathered from the container assets themselves at build time rather than hard-coded: the
        /// contents of these containers moved between URP 17.3 and 17.6, and a hard-coded list
        /// would have gone stale silently — which is the exact failure this package exists to stop.
        /// </summary>
        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context)
        {
            foreach (var path in _ReferencedAssetPaths<UniversalRenderPipelineRuntimeXRResources>()
                .Concat(_ReferencedAssetPaths<UniversalRenderPipelineDebugShaders>())
                .Concat(TargetsWebGpu
                    ? Enumerable.Empty<string>()
                    : _ReferencedAssetPaths<VrsRenderPipelineRuntimeResources>())
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                yield return new DenyListEntry(path, Id,
                    "referenced only by a URP resource container this lever removes");
            }
        }

        public LeverOutcome Apply(WebSlimContext context)
        {
            UrpStripSession.Reset();

            context.Log.Verbose($"L3: {nameof(UniversalRenderPipelineRuntimeXRResources)} — will be " +
                "removed (XR shaders never run on Web).");
            context.Log.Verbose($"L3: {nameof(UniversalRenderPipelineDebugShaders)} — will be " +
                "removed (consumers use TryGet, and isAvailableInPlayerBuild is Editor-evaluated).");
            context.Log.Verbose($"L3: {nameof(VrsRenderPipelineRuntimeResources)} — " +
                (TargetsWebGpu
                    ? "kept (WebGPU is a target and Vrs.InitializeResources dereferences it)."
                    : "will be removed (never initialised on WebGL2)."));
            context.Log.Verbose($"L3: {nameof(UniversalRenderPipelineRuntimeTextures)} — kept " +
                "(SetupPerFrameShaderConstants dereferences bayerMatrixTex every frame).");

            // The strippers run later, while Core serializes the global settings. Applied here
            // means "the strippers are armed"; UrpStrippingVerdict downgrades this to NothingToDo
            // after the build if they removed nothing.
            return LeverOutcome.Applied;
        }

        /// <summary>
        /// Every project asset a container references, by reflection over its serialized fields.
        /// The containers are not <c>UnityEngine.Object</c>s — they live inside the global settings
        /// asset — so <c>SerializedObject</c> cannot walk them.
        /// </summary>
        private static IEnumerable<string> _ReferencedAssetPaths<T>()
            where T : class, IRenderPipelineGraphicsSettings
        {
            if (GraphicsSettings.TryGetRenderPipelineSettings<T>(out var container) == false ||
                container == null)
                yield break;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (var field in container.GetType().GetFields(flags))
            {
                var value = field.GetValue(container);

                foreach (var path in _PathsOf(value))
                    yield return path;
            }
        }

        private static IEnumerable<string> _PathsOf(object value)
        {
            switch (value)
            {
                case null:
                    yield break;

                case UnityEngine.Object unityObject:
                    var path = AssetDatabase.GetAssetPath(unityObject);

                    if (string.IsNullOrEmpty(path) == false)
                        yield return path;

                    yield break;

                case System.Collections.IEnumerable sequence when value is string == false:
                    foreach (var item in sequence)
                    foreach (var nested in _PathsOf(item))
                        yield return nested;

                    yield break;
            }
        }
    }
}
