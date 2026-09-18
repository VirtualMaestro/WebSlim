#if UNITY_WEBGL
using UnityEditor;
using UnityEditor.WebGL;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// The four player settings L1 owns, behind a seam. The lever is tested against a fake rather
    /// than against real <c>PlayerSettings</c>: a test that leaves <c>debugSymbolMode = Embedded</c>
    /// behind silently adds ~2.2 MB to the next build in the same session.
    /// </summary>
    internal interface IWasmSettingsAccess
    {
        WebGLExceptionSupport ExceptionSupport { get; set; }
        bool Wasm2023 { get; set; }
        WebGLDebugSymbolMode DebugSymbolMode { get; set; }
        WasmCodeOptimization CodeOptimization { get; set; }
        void Save();
    }
}
#endif
