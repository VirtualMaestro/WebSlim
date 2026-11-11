using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WebSlim.BuildLevers.Urp
{
    /// <summary>
    /// Removes URP / SRP Core resource containers that have no built-in stripper and therefore ship
    /// in every player build. Each type below is discovered by Core's
    /// <c>RenderPipelineGraphicsSettingsStripper</c> through <c>TypeCache</c> when the GlobalSettings
    /// asset is serialized for the player; returning <c>true</c> from <c>CanRemoveSettings</c> drops
    /// the container and everything it references.
    /// <para>
    /// Only containers whose consumers null-check are targeted. <c>UniversalRenderPipelineRuntimeTextures</c>
    /// is deliberately absent — see <see cref="UrpResourceLever.UnsafeContainers"/>, which a test pins.
    /// </para>
    /// </summary>
    internal sealed class XrResourcesStripper
        : IRenderPipelineGraphicsSettingsStripper<UniversalRenderPipelineRuntimeXRResources>
    {
        public bool active => UrpStripSession.Active;

        /// <summary>
        /// Read through <c>GraphicsSettings.TryGetRenderPipelineSettings</c> in
        /// <c>UniversalRenderer</c> and <c>Renderer2DRendergraph</c>; three XR shaders that never
        /// run on Web.
        /// </summary>
        public bool CanRemoveSettings(UniversalRenderPipelineRuntimeXRResources settings)
        {
            UrpStripSession.RecordStripped(nameof(UniversalRenderPipelineRuntimeXRResources));
            return true;
        }
    }

    // No stripper for UniversalRenderPipelineDebugShaders: URP 17.6, the package's floor, removes
    // that container from a release build itself (single-lever pair, 6000.6.2f1, 2026-09-23).

    internal sealed class VrsResourcesStripper
        : IRenderPipelineGraphicsSettingsStripper<VrsRenderPipelineRuntimeResources>
    {
        public bool active => UrpStripSession.Active;

        /// <summary>
        /// <c>Vrs.InitializeResources</c> only touches it when compute shaders are supported and
        /// the device is not OpenGL, i.e. never on WebGL2 — but it then calls
        /// <c>GetRenderPipelineSettings</c> unguarded, so it is kept whenever WebGPU is a target.
        /// </summary>
        public bool CanRemoveSettings(VrsRenderPipelineRuntimeResources settings)
        {
            if (UrpResourceLever.CanStripVrs(UrpResourceLever.TargetsWebGpu) == false)
                return false;

            UrpStripSession.RecordStripped(nameof(VrsRenderPipelineRuntimeResources));
            return true;
        }
    }
}
