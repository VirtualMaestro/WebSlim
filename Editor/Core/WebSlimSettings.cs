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

        public IReadOnlyList<string> DisabledLeverIds => disabledLeverIds;

        public IReadOnlyList<string> ExtraDenyPatterns => extraDenyPatterns;

        public GuardSeverity GuardSeverity => guardSeverity;

        public WasmProfileSettings WasmProfile => wasmProfile ?? (wasmProfile = new WasmProfileSettings());

        public ShaderVariantSettings ShaderVariants =>
            shaderVariants ?? (shaderVariants = new ShaderVariantSettings());

        public SubmoduleStrippingProfileSettings SubmoduleStripping =>
            submoduleStripping ?? (submoduleStripping = new SubmoduleStrippingProfileSettings());

        public FontAtlasSettings FontAtlas => fontAtlas ?? (fontAtlas = new FontAtlasSettings());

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
