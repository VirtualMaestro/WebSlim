#if UNITY_WEBGL
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.WebGL;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// L1 — the wasm release profile: no exception support, size-oriented LTO, no debug symbols,
    /// IL2CPP code generation for size, High managed stripping, and optionally the wasm2023
    /// target. Measured on this test bed at -9.8 % wasm, before the last two were added.
    /// <para>
    /// It is the cheapest lever to port and the widest in reach, because it is pure player
    /// settings. It also carries the only consequence in its phase that is not about size: wasm2023
    /// raises the minimum browser version, so it is opt-in.
    /// </para>
    /// </summary>
    public sealed class WasmProfileLever : IWebSlimLever
    {
        private readonly IWasmSettingsAccess _access;

        public WasmProfileLever() : this(new PlayerSettingsWasmAccess())
        {
        }

        internal WasmProfileLever(IWasmSettingsAccess access)
        {
            _access = access ?? throw new System.ArgumentNullException(nameof(access));
        }

        public string Id => "L1";

        public string Title => "Wasm release profile";

        public int Order => 10;

        public bool IsSupported(WebSlimContext context) =>
            context.Target == BuildTarget.WebGL && context.IsDevelopmentBuild == false;

        /// <summary>
        /// Empty on purpose: L1 changes code generation, not the asset set, so the guard cannot
        /// check it and will say so. L1 is verified by wasm size instead — see the lever catalogue.
        /// </summary>
        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context) =>
            Enumerable.Empty<DenyListEntry>();

        public LeverOutcome Apply(WebSlimContext context)
        {
            var profile = context.Settings.WasmProfile;
            var log = context.Log;

            var wasExceptions = _access.ExceptionSupport;
            var wasWasm2023 = _access.Wasm2023;
            var wasSymbols = _access.DebugSymbolMode;
            var wasOptimization = _access.CodeOptimization;
            var wasCodeGeneration = _access.Il2CppCodeGeneration;
            var wasStripping = _access.ManagedStrippingLevel;

            var wantExceptions = profile.DisableExceptions
                ? WebGLExceptionSupport.None
                : wasExceptions;
            var wantWasm2023 = profile.AllowBrowserFloorRaise ? true : wasWasm2023;
            var wantCodeGeneration = profile.OptimizeCodeSize
                ? Il2CppCodeGeneration.OptimizeSize
                : wasCodeGeneration;
            var wantStripping = profile.HighManagedStripping
                ? ManagedStrippingLevel.High
                : wasStripping;

            // L2 needs the symbols for the build it is about to strip; L1 would otherwise take
            // them away between the two, and the strip pass then refuses a build that looks
            // correct in every other way.
            var wantSymbols = WebSlimSession.KeepDebugSymbols ? wasSymbols : WebGLDebugSymbolMode.Off;

            _access.ExceptionSupport = wantExceptions;
            _access.Wasm2023 = wantWasm2023;
            _access.DebugSymbolMode = wantSymbols;
            _access.CodeOptimization = WasmCodeOptimization.DiskSizeLTO;
            _access.Il2CppCodeGeneration = wantCodeGeneration;
            _access.ManagedStrippingLevel = wantStripping;
            _access.Save();

            log.Verbose("WasmProfile: " +
                $"exceptionSupport {wantExceptions} ({_Change(wasExceptions, wantExceptions)}), " +
                $"wasm2023 {wantWasm2023} ({_Change(wasWasm2023, wantWasm2023)}, " +
                $"allowBrowserFloorRaise={profile.AllowBrowserFloorRaise}), " +
                $"debugSymbols {wantSymbols} ({_Change(wasSymbols, wantSymbols)}" +
                $"{(WebSlimSession.KeepDebugSymbols ? ", kept for a submodule-stripping build" : string.Empty)}), " +
                $"codeOptimization DiskSizeLTO ({_Change(wasOptimization, WasmCodeOptimization.DiskSizeLTO)}), " +
                $"il2cppCodeGeneration {wantCodeGeneration} ({_Change(wasCodeGeneration, wantCodeGeneration)}), " +
                $"managedStripping {wantStripping} ({_Change(wasStripping, wantStripping)}).");

            if (profile.AllowBrowserFloorRaise == false)
                log.Warn("L1: wasm2023 left off; enabling it raises the browser floor to " +
                    "Chrome 91 / Firefox 89 / Safari 16.4.");

            var unchanged = wasExceptions == wantExceptions &&
                wasWasm2023 == wantWasm2023 &&
                wasSymbols == wantSymbols &&
                wasOptimization == WasmCodeOptimization.DiskSizeLTO &&
                wasCodeGeneration == wantCodeGeneration &&
                wasStripping == wantStripping;

            return unchanged ? LeverOutcome.NothingToDo : LeverOutcome.Applied;
        }

        private static string _Change<T>(T before, T after) =>
            EqualityComparer<T>.Default.Equals(before, after) ? "unchanged" : $"was {before}";
    }
}
#endif
