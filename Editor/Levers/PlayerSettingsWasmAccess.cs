#if UNITY_WEBGL
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.WebGL;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// The real settings. Written to the global player settings on purpose — a build profile
    /// carrying serialized overrides silently shipped a 33 MB wasm on this project once already.
    /// </summary>
    internal sealed class PlayerSettingsWasmAccess : IWasmSettingsAccess
    {
        public WebGLExceptionSupport ExceptionSupport
        {
            get => PlayerSettings.WebGL.exceptionSupport;
            set => PlayerSettings.WebGL.exceptionSupport = value;
        }

        public bool Wasm2023
        {
            get => PlayerSettings.WebGL.wasm2023;
            set => PlayerSettings.WebGL.wasm2023 = value;
        }

        public WebGLDebugSymbolMode DebugSymbolMode
        {
            get => PlayerSettings.WebGL.debugSymbolMode;
            set => PlayerSettings.WebGL.debugSymbolMode = value;
        }

        /// <summary>
        /// Lives in <c>Library/EditorUserBuildSettings.asset</c>, which is per-machine and not
        /// committed, so it is written every build rather than trusted.
        /// </summary>
        public WasmCodeOptimization CodeOptimization
        {
            get => UserBuildSettings.codeOptimization;
            set => UserBuildSettings.codeOptimization = value;
        }

        public Il2CppCodeGeneration Il2CppCodeGeneration
        {
            get => PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.WebGL);
            set => PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, value);
        }

        public ManagedStrippingLevel ManagedStrippingLevel
        {
            get => PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL);
            set => PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, value);
        }

        public void Save() => AssetDatabase.SaveAssets();
    }
}
#endif
