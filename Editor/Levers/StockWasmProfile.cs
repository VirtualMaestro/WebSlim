#if UNITY_WEBGL
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.WebGL;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// Puts the Web player settings back to Unity's defaults, for a zero-point build.
    /// <para>
    /// <c>WEBSLIM_LEVERS_OFF=1</c> makes <c>LeverRunner</c> skip every lever — including L1, which
    /// is what applies the release profile. Skipping it does not <i>undo</i> it: the settings L1
    /// wrote on the previous build are still there, and the "levers off" build would quietly carry
    /// the largest code-side lever. A matched pair measured that way is worthless.
    /// </para>
    /// <para>
    /// So the zero point is explicit: run this once before a levers-off build. It is deliberately
    /// not wired into the off switch, because writing project settings as a side effect of a build
    /// flag is how a measurement gets attributed to the wrong thing.
    /// </para>
    /// </summary>
    public static class StockWasmProfile
    {
        [MenuItem("Tools/WebSlim/Write Stock Web Player Settings")]
        public static void Apply()
        {
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.wasm2023 = false;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;

            // Unity's own documentation warns this flag "can adversely affect generated code size"
            // when the stripping tool is not used, so a zero point must not carry it.
            PlayerSettings.WebGL.enableSubmoduleStrippingCompatibility = false;

            UserBuildSettings.codeOptimization = WasmCodeOptimization.RuntimeSpeed;

            // Unity's defaults for a new IL2CPP project: 'Optimize for runtime speed', and Minimal
            // stripping, which has been the IL2CPP default since 2021.2.
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL,
                Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL,
                ManagedStrippingLevel.Minimal);

            // A new project links PhysX. L10 is what takes it out.
            var physics = new DynamicsManagerBackend();
            physics.Current = PhysicsBackendLever.PhysXBackendId;
            AssetDatabase.SaveAssets();

            new WebSlimLog().Info("Stock Web player settings written: exceptionSupport " +
                $"{PlayerSettings.WebGL.exceptionSupport}, wasm2023 {PlayerSettings.WebGL.wasm2023}, " +
                $"debugSymbols {PlayerSettings.WebGL.debugSymbolMode}, submoduleStrippingCompatibility " +
                $"{PlayerSettings.WebGL.enableSubmoduleStrippingCompatibility}, codeOptimization " +
                $"{UserBuildSettings.codeOptimization}, il2cppCodeGeneration " +
                $"{PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.WebGL)}, managedStripping " +
                $"{PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL)}, physics backend " +
                $"0x{physics.Current:X8}. This is the zero " +
                "point a levers-on build is measured against.");
        }
    }
}
#endif
