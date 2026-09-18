using System;
using UnityEngine;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>Per-project configuration for L6, the font atlas rebuild tool.</summary>
    [Serializable]
    public sealed class FontAtlasSettings
    {
        [Tooltip("The TMP_FontAsset to rebuild in place, keeping its path and GUID.")]
        [SerializeField] private string fontAssetPath = string.Empty;

        [Tooltip("The TTF the atlas is generated from. It is pointed at during the rebuild and " +
            "nulled again afterwards, or the source font ships alongside the atlas.")]
        [SerializeField] private string sourceFontPath = string.Empty;

        public string FontAssetPath => fontAssetPath;

        public string SourceFontPath => sourceFontPath;
    }
}
