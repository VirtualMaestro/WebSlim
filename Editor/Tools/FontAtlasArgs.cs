using System;
using System.Globalization;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// The font atlas rebuild request, as <c>WxHxPointSizexPadding</c> — e.g. <c>256x256x24x2</c>.
    /// </summary>
    public readonly struct FontAtlasArgs
    {
        public const string EnvironmentVariable = "WEBSLIM_FONT_ATLAS";

        public const string PngEnvironmentVariable = "WEBSLIM_FONT_PNG";

        public FontAtlasArgs(int width, int height, int pointSize, int padding)
        {
            Width = width;
            Height = height;
            PointSize = pointSize;
            Padding = padding;
        }

        public int Width { get; }
        public int Height { get; }
        public int PointSize { get; }
        public int Padding { get; }

        /// <summary>False with a reason; the caller prints it and refuses rather than guessing a size.</summary>
        public static bool TryParse(string text, out FontAtlasArgs args, out string failure)
        {
            args = default;
            failure = null;

            if (string.IsNullOrWhiteSpace(text))
            {
                failure = $"{EnvironmentVariable} is empty. Expected <width>x<height>x<pointSize>x<padding>, e.g. 256x256x24x2.";
                return false;
            }

            var parts = text.Split('x');

            if (parts.Length != 4)
            {
                failure = $"'{text}' has {parts.Length} field(s). Expected four: <width>x<height>x<pointSize>x<padding>, e.g. 256x256x24x2.";
                return false;
            }

            var values = new int[4];

            for (var i = 0; i < 4; i++)
            {
                if (int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture,
                        out values[i]) == false)
                {
                    failure = $"'{parts[i]}' in '{text}' is not a number.";
                    return false;
                }

                // Padding may be zero; the other three may not.
                if (values[i] < 0 || (values[i] == 0 && i < 3))
                {
                    failure = $"'{parts[i]}' in '{text}' must be positive.";
                    return false;
                }
            }

            args = new FontAtlasArgs(values[0], values[1], values[2], values[3]);
            return true;
        }

        public override string ToString() =>
            $"{Width}x{Height}, pointSize {PointSize}, padding {Padding}";
    }
}
