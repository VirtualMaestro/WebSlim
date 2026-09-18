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

    internal sealed class DebugShadersStripper
        : IRenderPipelineGraphicsSettingsStripper<UniversalRenderPipelineDebugShaders>
    {
        public bool active => UrpStripSession.Active;

        /// <summary>
        /// Its <c>isAvailableInPlayerBuild</c> is <c>#if DEVELOPMENT_BUILD || UNITY_EDITOR</c>,
        /// which is evaluated in the Editor and is therefore always true; consumers
        /// (<c>DebugHandler</c>, <c>UniversalRenderer</c>) use <c>TryGet</c>.
        /// </summary>
        public bool CanRemoveSettings(UniversalRenderPipelineDebugShaders settings)
        {
            UrpStripSession.RecordStripped(nameof(UniversalRenderPipelineDebugShaders));
            return true;
        }
    }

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
