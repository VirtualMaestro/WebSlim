using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;
using WebSlim.BuildLevers.Tools;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using PackageSource = UnityEditor.PackageManager.PackageSource;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// L11 — UI Toolkit, held out of a player that draws its interface with uGUI only.
    /// <para>
    /// Unity links the <c>UIElements</c> engine module into every such player, because uGUI, Core RP,
    /// URP and the Input System each reach it. On the reference project (6000.6.8f1, after the L2
    /// pass) holding it out was −795,957 B of the build, −13.1 %, and four engine modules left:
    /// <c>UIElements</c>, <c>HierarchyCore</c>, <c>InputForUI</c> and <c>Properties</c>.
    /// </para>
    /// <para>
    /// Nothing is changed for good. For the length of one build the lever (1) removes the
    /// <c>versionDefines</c> entries that name the module from the package asmdefs, so the code
    /// behind them is not compiled, (2) replaces the Input System's <c>UIElements.PointerId</c>
    /// constants with their values, and (3) sets the module to <c>ForceExclude</c>, which turns
    /// any use that is left into a compiler error naming its file. <see cref="UiToolkitBuildHooks"/>
    /// trims the linker roots and puts every file back. The rewritten files are in
    /// <c>Library/PackageCache</c>; each is copied aside first.
    /// </para>
    /// <para>
    /// Opt-in, because a UI Toolkit panel in such a player draws nothing and the build succeeds.
    /// The mechanism is the one of <c>media.lightside.lean</c> (MIT).
    /// </para>
    /// </summary>
    public sealed class UiToolkitLever : IWebSlimLever
    {
        internal const string EngineModule = "UIElements";
        internal const string ManagedAssembly = "UnityEngine.UIElementsModule";
        internal const string BackupRoot = "Library/WebSlim/uitoolkit";
        internal const string AppliedKey = "WebSlim.L11.Applied";

        private const string InclusionKey = "WebSlim.L11.InclusionBefore";

        private readonly IUiToolkitHost _host;
        private readonly PackageFileBackupStore _store;

        public UiToolkitLever() : this(new EditorUiToolkitHost(), new PackageFileBackupStore(BackupRoot))
        {
        }

        internal UiToolkitLever(IUiToolkitHost host, PackageFileBackupStore store)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public string Id => "L11";

        public string Title => "UI Toolkit out";

        public int Order => 70;

        public bool IsSupported(WebSlimContext context) => context.Target == BuildTarget.WebGL;

        /// <summary>Empty: the module is engine code, not an asset. The module guard is the check.</summary>
        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context) =>
            Enumerable.Empty<DenyListEntry>();

        public LeverOutcome Apply(WebSlimContext context)
        {
            var log = context.Log;

            if (context.Settings.StripUiToolkit == false)
            {
                log.Verbose("L11: off. Set stripUiToolkit once the project is known to draw nothing " +
                    "with UI Toolkit.");
                return LeverOutcome.SkippedByConfig;
            }

            var uses = _host.FindOwnUses();

            if (uses.Count > 0)
            {
                log.Warn($"L11 skipped: the project has {uses.Count} UI Toolkit asset(s), for example " +
                    $"{string.Join("; ", uses.Take(10))}. Without the module they would draw nothing, " +
                    "with no error.");
                return LeverOutcome.SkippedByPrecondition;
            }

            if (_host.CanExcludeModule == false)
            {
                log.Warn($"L11 skipped: this editor does not let a build exclude the '{EngineModule}' " +
                    "engine module (UnityEditor.ModuleMetadata is missing, or reports the module as " +
                    "not strippable).");
                return LeverOutcome.SkippedByPrecondition;
            }

            // A build that died before its restore leaves rewritten files. Start from the originals.
            _Restore(_host, _store, log, "a previous build");

            var asmdefs = _Rewrite(_host.PackageAsmdefs(), UiToolkitRewrites.RemoveModuleVersionDefines,
                "versionDefines entry(ies)", log);
            var sources = _Rewrite(_host.InputSystemSources(), UiToolkitRewrites.ReplacePointerIdConstants,
                "PointerId constant(s)", log);

            _host.ExcludeModule();

            log.Info($"L11: UI Toolkit is held out of this build. {asmdefs} asmdef(s) and {sources} " +
                "Input System source file(s) are rewritten until the build ends. A compiler error " +
                "below that names UnityEngine.UIElements is a use of UI Toolkit in player code. " +
                "The module guard is the check that the module left.");

            return LeverOutcome.Applied;
        }

        /// <summary>
        /// Puts back every file L11 rewrote and the module's inclusion setting. Safe to call at any
        /// time, and callable with <c>-executeMethod</c> if a build left files rewritten.
        /// </summary>
        public static void Restore() => RestoreBecause("a manual call");

        internal static void RestoreBecause(string trigger) =>
            _Restore(new EditorUiToolkitHost(), new PackageFileBackupStore(BackupRoot), new WebSlimLog(), trigger);

        private delegate string Rewriter(string text, out int count);

        private int _Rewrite(IEnumerable<string> paths, Rewriter rewrite, string what, WebSlimLog log)
        {
            var files = 0;

            foreach (var path in paths)
            {
                var text = _host.Read(path);
                var rewritten = rewrite(text, out var count);

                if (count == 0)
                    continue;

                _store.Backup(path);
                _host.Write(path, rewritten);
                files++;

                log.Verbose($"L11: {count} {what} removed from '{path}' for this build.");
            }

            return files;
        }

        private static void _Restore(IUiToolkitHost host, PackageFileBackupStore store, WebSlimLog log,
            string trigger)
        {
            host.RestoreModule();

            if (store.HasPending == false)
                return;

            if (store.RestoreAll(out var restored, out var failure))
                log.Info($"L11: restored {restored} file(s), triggered by {trigger}.");
            else
                log.Error($"L11: restored {restored} file(s), triggered by {trigger}, but not all: " +
                    $"{failure}. The backups are in '{BackupRoot}'. Run " +
                    "WebSlim.BuildLevers.Levers.UiToolkitLever.Restore again, or delete " +
                    "Library/PackageCache to have the packages fetched afresh.");
        }

        /// <summary>The editor state behind <see cref="IUiToolkitHost"/>.</summary>
        private sealed class EditorUiToolkitHost : IUiToolkitHost
        {
            private static readonly string[] AssetExtensions = { ".uxml", ".uss", ".tss" };

            private static readonly MethodInfo Getter;
            private static readonly MethodInfo Setter;
            private static readonly MethodInfo Strippable;
            private static readonly Type Setting;

            // UnityEditor.ModuleIncludeSetting: Auto = 0, ForceExclude = 1, ForceInclude = 2.
            private const int Auto = 0;
            private const int ForceExclude = 1;

            static EditorUiToolkitHost()
            {
                const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

                var editor = typeof(Editor).Assembly;
                var metadata = editor.GetType("UnityEditor.ModuleMetadata", false);
                Setting = editor.GetType("UnityEditor.ModuleIncludeSetting", false);

                if (metadata == null || Setting == null || Setting.IsEnum == false)
                    return;

                Getter = metadata.GetMethod("GetModuleIncludeSettingForModule", Flags, null,
                    new[] { typeof(string) }, null);
                Setter = metadata.GetMethod("SetModuleIncludeSettingForModule", Flags, null,
                    new[] { typeof(string), Setting }, null);
                Strippable = metadata.GetMethod("IsStrippableModule", Flags, null,
                    new[] { typeof(string) }, null);
            }

            public bool CanExcludeModule =>
                Getter != null && Setter != null && Strippable != null &&
                (bool)Strippable.Invoke(null, new object[] { EngineModule });

            public IReadOnlyList<string> FindOwnUses()
            {
                var uses = Directory.EnumerateFiles("Assets", "*.*", SearchOption.AllDirectories)
                    .Where(path => AssetExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
                    .Select(path => path.Replace('\\', '/'))
                    // An editor window's own UXML never reaches a player.
                    .Where(path => path.Contains("/Editor/") == false)
                    .ToList();

                uses.AddRange(AssetDatabase.FindAssets("t:PanelSettings", new[] { "Assets" })
                    .Select(AssetDatabase.GUIDToAssetPath));

                return uses;
            }

            public IEnumerable<string> PackageAsmdefs() =>
                _RegistryPackages().SelectMany(package =>
                    Directory.GetFiles(package.resolvedPath, "*.asmdef", SearchOption.AllDirectories));

            public IEnumerable<string> InputSystemSources() =>
                _RegistryPackages()
                    .Where(package => package.name == "com.unity.inputsystem")
                    .SelectMany(package =>
                        Directory.GetFiles(package.resolvedPath, "*.cs", SearchOption.AllDirectories));

            public string Read(string path) => File.ReadAllText(path);

            public void Write(string path, string text) => File.WriteAllText(path, text);

            public void ExcludeModule()
            {
                SessionState.SetInt(InclusionKey, (int)Getter.Invoke(null, new object[] { EngineModule }));
                SessionState.SetBool(AppliedKey, true);
                _Set(ForceExclude);
            }

            public void RestoreModule()
            {
                if (SessionState.GetBool(AppliedKey, false) == false)
                    return;

                SessionState.SetBool(AppliedKey, false);

                if (Setter != null)
                    _Set(SessionState.GetInt(InclusionKey, Auto));
            }

            private static void _Set(int value) =>
                Setter.Invoke(null, new[] { EngineModule, Enum.ToObject(Setting, value) });

            // An embedded or local package is the project's own source: the lever does not rewrite
            // it, and the compiler names whatever in it still uses UI Toolkit.
            private static IEnumerable<PackageInfo> _RegistryPackages() =>
                PackageInfo.GetAllRegisteredPackages().Where(package =>
                    package.source != PackageSource.Embedded && package.source != PackageSource.Local);
        }
    }

    /// <summary>What L11 reads and writes outside itself. A seam, so the tests touch no package and no editor state.</summary>
    internal interface IUiToolkitHost
    {
        /// <summary>UI Toolkit assets of the project itself, which would stop drawing.</summary>
        IReadOnlyList<string> FindOwnUses();

        bool CanExcludeModule { get; }

        IEnumerable<string> PackageAsmdefs();

        IEnumerable<string> InputSystemSources();

        string Read(string path);

        void Write(string path, string text);

        void ExcludeModule();

        void RestoreModule();
    }
}
