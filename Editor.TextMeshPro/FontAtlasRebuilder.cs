using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.TextMeshPro
{
    /// <summary>
    /// L6 — regenerates a subset SDF font atlas in place, at a smaller resolution. Worth 197 KB
    /// uncompressed and 54 KB on the wire on the reference project, and entirely version-independent:
    /// Unity will never make it redundant.
    /// <para>
    /// It is a tool, never a build lever. It rewrites a project asset, and no build callback may do
    /// that. The asset keeps its path and GUID because TMP Settings and the host project's guard
    /// tests point at it.
    /// </para>
    /// <para>
    /// The step order below is load-bearing and each step says why. Getting it wrong does not throw:
    /// it segfaults the editor with exit 139, no exception and no log line.
    /// </para>
    /// <para>
    /// Nothing reaches disk until the result has been verified. The rebuild happens on the loaded
    /// object; a copy of the asset file is taken first, and every failure path puts it back. Without
    /// that, asking for an atlas that is too small destroys the font and reports it afterwards —
    /// which is what this tool did until it was measured.
    /// </para>
    /// </summary>
    public static class FontAtlasRebuilder
    {
        [MenuItem("Tools/WebSlim/Rebuild Font Atlas")]
        public static void Rebuild()
        {
            var log = new WebSlimLog();
            var settings = WebSlimSettings.Resolve().FontAtlas;

            var request = Environment.GetEnvironmentVariable(FontAtlasArgs.EnvironmentVariable);

            if (FontAtlasArgs.TryParse(request, out var args, out var failure) == false)
            {
                log.Error($"L6: {failure}");
                return;
            }

            if (string.IsNullOrWhiteSpace(settings.FontAssetPath) ||
                string.IsNullOrWhiteSpace(settings.SourceFontPath))
            {
                log.Error("L6: fontAtlas.fontAssetPath and fontAtlas.sourceFontPath must both be " +
                    "set in WebSlimSettings before the atlas can be rebuilt.");
                return;
            }

            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(settings.FontAssetPath);
            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(settings.SourceFontPath);

            if (asset == null || sourceFont == null)
            {
                log.Error($"L6: '{settings.FontAssetPath}' is not a TMP_FontAsset, or " +
                    $"'{settings.SourceFontPath}' is not a font.");
                return;
            }

            _Rebuild(asset, sourceFont, args, settings.FontAssetPath, settings.SourceFontPath, log);
        }

        private static void _Rebuild(TMP_FontAsset asset, Font sourceFont, FontAtlasArgs args,
            string fontAssetPath, string sourceFontPath, WebSlimLog log)
        {
            // Step 0: the character list is needed to re-add exactly what was there, and again
            // afterwards to prove nothing was dropped. The file copy is what makes every failure
            // below recoverable — the asset is mutated in memory and only written by SaveAssets at
            // the very end, so putting the file back and reimporting undoes all of it.
            var before = asset.characterTable.Select(character => character.unicode).ToArray();
            var lineHeightBefore = asset.faceInfo.lineHeight;
            var pointSizeBefore = asset.faceInfo.pointSize;

            if (_TryBackUp(fontAssetPath, log, out var backup) == false)
                return;

            log.Verbose($"L6: {asset.atlasWidth}x{asset.atlasHeight}, padding {asset.atlasPadding}, " +
                $"pointSize {pointSizeBefore}, {before.Length} characters -> {args}.");

            var serialized = new SerializedObject(asset);
            serialized.FindProperty("m_SourceFontFile").objectReferenceValue = sourceFont;
            serialized.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Dynamic;

            // Step 1: the atlas dimensions go in BEFORE the clear. ClearFontAssetData allocates the
            // atlas texture at the size stored on the asset; changing the size afterwards makes the
            // packer and the texture disagree, which crashes the editor rather than throwing.
            serialized.FindProperty("m_AtlasWidth").intValue = args.Width;
            serialized.FindProperty("m_AtlasHeight").intValue = args.Height;
            serialized.FindProperty("m_AtlasPadding").intValue = args.Padding;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            asset.ClearFontAssetData(true);

            // Step 2: the face metrics go in AFTER the clear, which restores m_FaceInfo from the
            // asset and would put the sampling size back. The whole struct is replaced with what
            // the font engine reports for the new size — and by reflection, because a
            // SerializedObject write to m_FaceInfo.m_PointSize does not stick: it is back to its old
            // value by the time LoadFontFace reads it. That version looks correct and silently is
            // not, leaving lineHeight in the old units beside glyph metrics in the new ones.
            if (FontEngine.LoadFontFace(sourceFont, args.PointSize) != FontEngineError.Success)
            {
                // The clear above has already happened, so this cannot be a plain return: the asset
                // would sit there emptied, in Dynamic mode, with the source font attached — which
                // drags the whole TTF into the next build.
                log.Error($"L6: could not load '{sourceFontPath}' at {args.PointSize} pt.");
                _Restore(fontAssetPath, backup, log);
                return;
            }

            typeof(TMP_FontAsset)
                .GetField("m_FaceInfo", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(asset, FontEngine.GetFaceInfo());

            asset.TryAddCharacters(before, out var didNotFit);

            // Step 3: back to Static, and the source font reference nulled again — leaving it set
            // pulls the whole TTF into the build alongside the atlas.
            serialized.Update();
            serialized.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Static;
            serialized.FindProperty("m_SourceFontFile").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Step 4: the atlas material keeps the old texture size and SDF spread otherwise. The
            // shader reads _GradientScale (padding + 1) and _TextureWidth/_TextureHeight, and stale
            // values there render the text at the wrong weight.
            var material = asset.material;
            material.SetFloat(ShaderUtilities.ID_GradientScale, args.Padding + 1);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, args.Width);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, args.Height);
            ShaderUtilities.UpdateShaderRatios(material);

            asset.ReadFontAssetDefinition();

            // The dump is written before the verification, so a failed run still leaves something
            // to look at.
            _DumpPng(asset, log);

            if (_Verify(asset, before, didNotFit, lineHeightBefore, pointSizeBefore, args, log) == false)
            {
                _Restore(fontAssetPath, backup, log);
                return;
            }

            // Only now does anything reach disk.
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            log.Info($"L6: '{fontAssetPath}' rebuilt at {args}, all {before.Length} characters kept.");
        }

        /// <summary>False when the result must not be written. Every reason is logged as an error.</summary>
        private static bool _Verify(TMP_FontAsset asset, uint[] before, uint[] didNotFit,
            float lineHeightBefore, float pointSizeBefore, FontAtlasArgs args, WebSlimLog log)
        {
            var after = asset.characterTable.Select(character => character.unicode).ToArray();
            var missing = FontAtlasVerification.MissingCharacters(before, after);
            var atlas = asset.atlasTextures.FirstOrDefault();

            // No null propagation on a UnityEngine.Object: it bypasses Unity's overloaded ==, so a
            // destroyed texture would read as alive.
            var atlasDescription = atlas != null
                ? $"{atlas.width}x{atlas.height} {atlas.format}"
                : "(no atlas texture)";

            log.Verbose($"L6: {asset.atlasTextures.Length} atlas texture(s), {atlasDescription}, " +
                $"{after.Length} of {before.Length} characters kept, lineHeight {asset.faceInfo.lineHeight}.");

            var ok = true;

            if (didNotFit != null && didNotFit.Length > 0)
            {
                log.Error($"L6: {didNotFit.Length} character(s) did not fit at {args}: " +
                    $"{FontAtlasVerification.Describe(didNotFit)}.");
                ok = false;
            }

            if (missing.Count > 0)
            {
                log.Error($"L6: {missing.Count} character(s) would be lost at {args}: " +
                    $"{FontAtlasVerification.Describe(missing)}. Rebuild at a larger atlas or a " +
                    "smaller point size; a silently shrunk subset is invisible until someone types " +
                    "one of these.");
                ok = false;
            }

            if (FontAtlasVerification.LineHeightIsScaled(lineHeightBefore, pointSizeBefore,
                    args.PointSize, asset.faceInfo.lineHeight) == false)
            {
                log.Error($"L6: lineHeight is {asset.faceInfo.lineHeight}, expected " +
                    $"{FontAtlasVerification.ExpectedLineHeight(lineHeightBefore, pointSizeBefore, args.PointSize)} " +
                    $"for {pointSizeBefore} pt -> {args.PointSize} pt. Metrics and glyphs are in " +
                    "different units; labels will sit off their baseline.");
                ok = false;
            }

            return ok;
        }

        private static bool _TryBackUp(string path, WebSlimLog log, out byte[] backup)
        {
            try
            {
                backup = File.ReadAllBytes(path);
                return true;
            }
            catch (Exception exception)
            {
                // Without a copy there is no way back, and the rebuild is destructive, so it does
                // not start at all.
                log.Error($"L6: could not read '{path}' to back it up: {exception.Message}. " +
                    "Refusing to rebuild — the asset would not be recoverable if the result were wrong.");
                backup = null;
                return false;
            }
        }

        /// <summary>
        /// Puts the file back and proves it stayed back.
        /// <para>
        /// Writing the bytes and reimporting is not enough on its own. The rebuild leaves the
        /// loaded objects dirty, and Unity writes a dirty object back over the file when the editor
        /// saves or quits — measured: a restored 188,403 B asset reappeared as the 21,481 B
        /// rebuild, after this method had already logged that nothing was written. So the dirty
        /// state is dropped first, a save is forced while it can still be observed, and the bytes
        /// are compared before anything is claimed.
        /// </para>
        /// </summary>
        private static void _Restore(string path, byte[] backup, WebSlimLog log)
        {
            try
            {
                _ClearDirty(path);
                File.WriteAllBytes(path, backup);
                AssetDatabase.ImportAsset(path,
                    ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

                // The reimport reloads the objects; anything still dirty is flushed now, where the
                // comparison below can see it, rather than silently at quit.
                _ClearDirty(path);
                AssetDatabase.SaveAssets();

                if (File.ReadAllBytes(path).SequenceEqual(backup))
                {
                    log.Info($"L6: '{path}' left untouched — the rebuild was discarded before " +
                        "anything was written.");
                    return;
                }

                log.Error($"L6: '{path}' could not be put back — the file on disk differs from the " +
                    "copy taken before the rebuild. Restore it from version control.");
            }
            catch (Exception exception)
            {
                log.Error($"L6: could not restore '{path}': {exception.Message}. The asset is now " +
                    "in a broken state — restore it from version control.");
            }
        }

        private static void _ClearDirty(string path)
        {
            foreach (var loaded in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                // No null propagation on a UnityEngine.Object.
                if (loaded != null)
                    EditorUtility.ClearDirty(loaded);
            }
        }

        private static void _DumpPng(TMP_FontAsset asset, WebSlimLog log)
        {
            var path = Environment.GetEnvironmentVariable(FontAtlasArgs.PngEnvironmentVariable);
            var atlas = asset.atlasTextures.FirstOrDefault();

            if (string.IsNullOrEmpty(path) || atlas == null)
                return;

            try
            {
                // The atlas is a single-channel Alpha8 texture; its raw bytes are copied into an
                // RGB24 texture so the PNG opens in an ordinary image viewer.
                var raw = atlas.GetRawTextureData<byte>();
                var rgb = new byte[raw.Length * 3];

                for (var i = 0; i < raw.Length; i++)
                    rgb[i * 3] = rgb[i * 3 + 1] = rgb[i * 3 + 2] = raw[i];

                var readable = new Texture2D(atlas.width, atlas.height, TextureFormat.RGB24, false);
                readable.LoadRawTextureData(rgb);
                readable.Apply();
                File.WriteAllBytes(path, readable.EncodeToPNG());

                log.Info($"L6: atlas written to '{path}'.");
            }
            catch (Exception exception)
            {
                log.Warn($"L6: could not write the atlas PNG to '{path}': {exception.Message}.");
            }
        }
    }
}
