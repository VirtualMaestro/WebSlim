using System.Collections.Generic;
using System.Linq;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// The two checks a font atlas rebuild has to pass, kept apart from the rebuild itself so they
    /// can be tested without a font asset.
    /// <para>
    /// Both exist because of failures that looked fine. Sizing does not follow from glyph count —
    /// 256²@20pt lost 57 characters, 512×256@28pt lost 27, 512×256@22pt lost 21, and 256²@24pt fit
    /// all 109 — and a silently shrunk subset is invisible until someone types the missing
    /// character. Writing only the point size once left <c>m_LineHeight</c> at 68.99 (60 pt units)
    /// beside glyph metrics in 24 pt units: the atlas dump looked perfect and most labels were
    /// fine, but the "Back" button caption sat below its box.
    /// </para>
    /// </summary>
    public static class FontAtlasVerification
    {
        /// <summary>Characters that were in the asset before and are not in it now.</summary>
        public static IReadOnlyList<uint> MissingCharacters(IEnumerable<uint> before, IEnumerable<uint> after)
        {
            var kept = new HashSet<uint>(after ?? Enumerable.Empty<uint>());

            return (before ?? Enumerable.Empty<uint>())
                .Where(unicode => kept.Contains(unicode) == false)
                .Distinct()
                .OrderBy(unicode => unicode)
                .ToArray();
        }

        public static string Describe(IEnumerable<uint> unicodes) =>
            string.Join(", ", unicodes.Select(unicode => "U+" + unicode.ToString("X4")));

        /// <summary>
        /// The line height the new point size implies. Metrics must scale with the point size, or
        /// the glyphs and the layout end up in different units.
        /// </summary>
        public static float ExpectedLineHeight(float lineHeightBefore, float pointSizeBefore,
            int pointSizeAfter) =>
            pointSizeBefore <= 0 ? lineHeightBefore : lineHeightBefore * pointSizeAfter / pointSizeBefore;

        public static bool LineHeightIsScaled(float lineHeightBefore, float pointSizeBefore,
            int pointSizeAfter, float lineHeightAfter, float tolerance = 0.01f) =>
            System.Math.Abs(ExpectedLineHeight(lineHeightBefore, pointSizeBefore, pointSizeAfter) -
                lineHeightAfter) <= tolerance;
    }
}
