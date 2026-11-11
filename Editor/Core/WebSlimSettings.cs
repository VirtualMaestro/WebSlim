using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// Per-project configuration. A fresh install needs none of it: when the asset is absent an
    /// in-memory default is used, with every lever enabled, no extra deny patterns and a guard that
    /// fails the build.
    /// <para>
    /// Settings are read-only during a build — <c>LeverRunner</c> snapshots them into the context
    /// once, so a lever cannot change the rules it is judged by.
    /// </para>
    /// </summary>
    public sealed class WebSlimSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Settings/WebSlimSettings.asset";

        private static WebSlimSettings _defaults;

        [Tooltip("Catalogue ids of levers that must not run in this project, e.g. L5.")]
        [SerializeField] private List<string> disabledLeverIds = new List<string>();

        [Tooltip("Extra source-asset patterns the guard denies, owned by 'user'. " +
            "A leading and/or trailing * is the only wildcard.")]
        [SerializeField] private List<string> extraDenyPatterns = new List<string>();

        [Tooltip("What the guard does when a denied asset is still in the player.")]
        [SerializeField] private GuardSeverity guardSeverity = GuardSeverity.FailBuild;

        [Tooltip("Where the size report and the guard report are written.")]
        [SerializeField] private string reportDirectory = "Builds/";

        [Tooltip("Settings for L1, the wasm release profile.")]
        [SerializeField] private WasmProfileSettings wasmProfile = new WasmProfileSettings();

        [Tooltip("Settings for L4, shader-variant stripping.")]
        [SerializeField] private ShaderVariantSettings shaderVariants = new ShaderVariantSettings();

        [Tooltip("Settings for L2, submodule stripping.")]
        [SerializeField] private SubmoduleStrippingProfileSettings submoduleStripping =
            new SubmoduleStrippingProfileSettings();

        [Tooltip("Settings for L6, the font atlas rebuild tool.")]
        [SerializeField] private FontAtlasSettings fontAtlas = new FontAtlasSettings();

        [Tooltip("L9: the Brotli window, in bits, the build's compressed files are rewritten with. " +
            "Unity uses 22; 24 is the largest standard window and what the measurement used. " +
            "22 or less leaves Unity's compression alone.")]
        [Range(22, 24)]
        [SerializeField] private int brotliWindow = 24;

        [Tooltip("L10: set the 3D physics backend to none, so PhysX leaves the player. Off by " +
            "default: a project that uses 3D physics would build fine and have none at runtime. The " +
            "lever still refuses if any scene or prefab carries a 3D physics component.")]
        [SerializeField] private bool disable3dPhysics;

        [Tooltip("L11: keep UI Toolkit out of the player. Off by default: any UI Toolkit panel and " +
            "the runtime Rendering Debugger stop working. For the length of the build the lever " +
            "rewrites package files under Library/PackageCache and puts them back when it ends. It " +
            "refuses if Assets/ holds a UXML, USS or PanelSettings asset.")]
        [SerializeField] private bool stripUiToolkit;

        [Tooltip("Engine modules this project expects in its player, e.g. Core, UI, Physics2D. A build " +
            "that links a module not on the list is a guard violation, with the reasons the build " +
            "gives for it. Empty: no check, the size report still lists every module and why.")]
        [SerializeField] private List<string> allowedEngineModules = new List<string>();

        public IReadOnlyList<string> DisabledLeverIds => disabledLeverIds;

        public IReadOnlyList<string> ExtraDenyPatterns => extraDenyPatterns;

        public GuardSeverity GuardSeverity => guardSeverity;

        public WasmProfileSettings WasmProfile => wasmProfile ?? (wasmProfile = new WasmProfileSettings());

        public ShaderVariantSettings ShaderVariants =>
            shaderVariants ?? (shaderVariants = new ShaderVariantSettings());

        public SubmoduleStrippingProfileSettings SubmoduleStripping =>
            submoduleStripping ?? (submoduleStripping = new SubmoduleStrippingProfileSettings());

        public FontAtlasSettings FontAtlas => fontAtlas ?? (fontAtlas = new FontAtlasSettings());

        public int BrotliWindow => brotliWindow;

        public bool Disable3dPhysics => disable3dPhysics;

        public bool StripUiToolkit => stripUiToolkit;

        public IReadOnlyList<string> AllowedEngineModules => allowedEngineModules;

        public string ReportDirectory =>
            string.IsNullOrWhiteSpace(reportDirectory) ? "Builds/" : reportDirectory;

        /// <summary>
        /// The project's asset when it exists, otherwise a default instance.
        /// <para>
        /// The default is created once and kept. This is called from build callbacks and from the
        /// shader-variant session, several times per build — and a fresh <c>ScriptableObject</c>
        /// each time leaks in exactly the case the package exists for, a project with no settings
        /// asset yet.
        /// </para>
        /// </summary>
        public static WebSlimSettings Resolve()
        {
            var asset = AssetDatabase.LoadAssetAtPath<WebSlimSettings>(AssetPath);

            if (asset != null)
                return asset;

            return Defaults();
        }

        /// <summary>
        /// The fallback instance, created once. Internal rather than inlined into
        /// <see cref="Resolve"/> so a test can exercise it in a project that does have the asset —
        /// otherwise the branch this guards is never reached and its test passes for the wrong
        /// reason.
        /// </summary>
        internal static WebSlimSettings Defaults()
        {
            if (_defaults == null)
            {
                _defaults = CreateInstance<WebSlimSettings>();
                _defaults.hideFlags = HideFlags.HideAndDontSave;
            }

            return _defaults;
        }

        public bool IsDisabled(string leverId) => disabledLeverIds.Contains(leverId);

        [MenuItem("Tools/WebSlim/Create Settings Asset")]
        public static void CreateSettingsAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<WebSlimSettings>(AssetPath) != null)
            {
                Debug.LogWarning($"[WebSlim] '{AssetPath}' already exists.");
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<WebSlimSettings>(AssetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath) ?? "Assets");
            AssetDatabase.CreateAsset(CreateInstance<WebSlimSettings>(), AssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WebSlim] Created '{AssetPath}'.");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<WebSlimSettings>(AssetPath);
        }

        /// <summary>One line naming everything that decides this build. Today's L7 failure would have been in it.</summary>
        public string Describe() =>
            $"settings: {(AssetDatabase.LoadAssetAtPath<WebSlimSettings>(AssetPath) != null ? AssetPath : "defaults (no asset)")}, " +
            $"disabled levers [{string.Join(", ", disabledLeverIds)}], " +
            $"{extraDenyPatterns.Count} extra deny pattern(s), " +
            $"guard {guardSeverity}, reports in '{ReportDirectory}'";
    }
}
