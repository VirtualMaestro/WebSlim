using System;
using System.IO;
using System.Linq;
using System.Text;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// L9: recompresses a Web build's Brotli files with a larger window.
    /// <para>
    /// Unity runs its bundled <c>brotli</c> at the encoder's default window, 22 bits (4 MB). A
    /// stripped wasm is ~18 MB uncompressed, so repeats further back than 4 MB are invisible to it.
    /// Window 24 (16 MB) is the largest standard window, and both browsers and Unity's JavaScript
    /// fallback decoder read it. On 6000.6.2f1 it took the reference wasm from 4,812,241 to
    /// 4,704,498 B. Never go past 24: the "large window" extension is not decodable by browsers.
    /// </para>
    /// <para>
    /// A file is replaced only after its recompressed form has been decompressed again and matched
    /// byte for byte, and only if it got smaller. The player reads the same bytes either way; only
    /// the transport encoding changes.
    /// </para>
    /// </summary>
    public static class BrotliRecompressor
    {
        public const string LeverId = "L9";

        /// <summary>The encoder default, which is what Unity ships. A window this size or below means "off".</summary>
        public const int UnityWindow = 22;

        public const int MaxWindow = 24;

        internal const string UnityMarker = "UnityWeb Compressed Content (brotli)";

        public static string BrotliPath => ExternalProcess.WebBuildTool("Brotli", ExternalProcess.HostFolder, "brotli");

        /// <summary>
        /// Recompresses every Brotli file directly under <paramref name="buildFolder"/>/Build and
        /// returns the bytes saved. A file that fails keeps its original bytes, and the reason is
        /// logged.
        /// </summary>
        public static long Recompress(string buildFolder, int window, WebSlimLog log)
        {
            if (window <= UnityWindow)
            {
                log.Verbose($"{LeverId}: Brotli window {window} is not above Unity's {UnityWindow}; nothing to do.");
                return 0;
            }

            window = Math.Min(window, MaxWindow);

            if (File.Exists(BrotliPath) == false)
            {
                log.Warn($"{LeverId}: '{BrotliPath}' not found, so the build keeps Unity's compression.");
                return 0;
            }

            var directory = Path.Combine(buildFolder, "Build");

            if (Directory.Exists(directory) == false)
                return 0;

            long before = 0;
            long after = 0;

            foreach (var file in Directory.GetFiles(directory).Where(IsBrotliFile))
            {
                before += new FileInfo(file).Length;
                after += _RecompressFile(file, window, log);
            }

            if (before == 0)
            {
                log.Verbose($"{LeverId}: no Brotli files in '{directory}'.");
                return 0;
            }

            log.Info($"{LeverId}: Brotli window {window}: {before:N0} to {after:N0} B ({after - before:N0} B).");

            return before - after;
        }

        /// <summary>A <c>.br</c> file, or a <c>.unityweb</c> file carrying Unity's Brotli marker. A <c>.unityweb</c> without it is gzip.</summary>
        public static bool IsBrotliFile(string path)
        {
            if (path.EndsWith(".br", StringComparison.OrdinalIgnoreCase))
                return true;

            if (path.EndsWith(".unityweb", StringComparison.OrdinalIgnoreCase) == false)
                return false;

            return HasUnityMarker(path);
        }

        /// <summary>
        /// Unity's loader tells a Brotli <c>.unityweb</c> from a gzip one by this comment, stored as a
        /// metadata block at the start of the stream. It has to survive a recompression.
        /// </summary>
        public static bool HasUnityMarker(string path)
        {
            var head = new byte[128];
            int read;

            using (var stream = File.OpenRead(path))
                read = stream.Read(head, 0, head.Length);

            return Encoding.ASCII.GetString(head, 0, read).Contains(UnityMarker);
        }

        public static bool Decompress(string source, string destination, WebSlimLog log) =>
            ExternalProcess.Run(BrotliPath,
                $"--force --decompress --input \"{source}\" --output \"{destination}\"", log, LeverId);

        public static bool Compress(string source, string destination, int window, bool unityMarker,
            WebSlimLog log)
        {
            var marker = unityMarker ? $" --comment \"{UnityMarker}\"" : "";

            return ExternalProcess.Run(BrotliPath,
                $"--force --quality 11 --window {window}{marker} --input \"{source}\" --output \"{destination}\"",
                log, LeverId);
        }

        public static bool SameBytes(string left, string right) =>
            new FileInfo(left).Length == new FileInfo(right).Length &&
            File.ReadAllBytes(left).AsSpan().SequenceEqual(File.ReadAllBytes(right));

        /// <summary>Returns the size the file has afterwards, recompressed or not.</summary>
        private static long _RecompressFile(string file, int window, WebSlimLog log)
        {
            var original = new FileInfo(file).Length;
            var raw = file + ".webslim-raw";
            var packed = file + ".webslim-packed";
            var check = file + ".webslim-check";

            try
            {
                if (Decompress(file, raw, log) == false)
                    return original;

                if (Compress(raw, packed, window, HasUnityMarker(file), log) == false)
                    return original;

                if (Decompress(packed, check, log) == false)
                    return original;

                if (SameBytes(raw, check) == false)
                {
                    log.Error($"{LeverId}: '{file}' did not survive a round trip at window {window}; kept the original.");
                    return original;
                }

                var recompressed = new FileInfo(packed).Length;

                if (recompressed >= original)
                {
                    log.Verbose($"{LeverId}: '{Path.GetFileName(file)}' {original:N0} B is not smaller at window {window}; kept.");
                    return original;
                }

                File.Copy(packed, file, true);
                log.Verbose($"{LeverId}: '{Path.GetFileName(file)}' {original:N0} to {recompressed:N0} B.");

                return recompressed;
            }
            finally
            {
                File.Delete(raw);
                File.Delete(packed);
                File.Delete(check);
            }
        }
    }
}
