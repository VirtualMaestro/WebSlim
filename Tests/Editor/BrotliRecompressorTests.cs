using System;
using System.IO;
using NUnit.Framework;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// L9 against the editor's own <c>brotli</c>. The payload is one random block written twice,
    /// 4.3 MB apart: Unity's window (22 bits, 4 MB) cannot reach back to the first copy and window 24
    /// can. So the test checks that the recompression is a real saving, and not only that it ran.
    /// </summary>
    public sealed class BrotliRecompressorTests
    {
        private const int BlockBytes = 4_300_000;

        private string _folder;
        private string _build;

        [SetUp]
        public void CreateBuildFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "webslim-brotli-" + Guid.NewGuid().ToString("N"));
            _build = Path.Combine(_folder, "Build");
            Directory.CreateDirectory(_build);
        }

        [TearDown]
        public void DeleteBuildFolder() => Directory.Delete(_folder, true);

        [Test]
        public void Recompress_Window24_ShrinksTheFileAndKeepsItsBytesAndMarker()
        {
            _RequireBrotli();
            var raw = _Payload();
            var file = _CompressedFile("WebGL.wasm.unityweb", raw, unityMarker: true);
            var before = new FileInfo(file).Length;

            var saved = BrotliRecompressor.Recompress(_folder, 24, new WebSlimLog());

            var after = new FileInfo(file).Length;
            Assert.That(saved, Is.EqualTo(before - after));
            Assert.That(after, Is.LessThan(before * 6 / 10), "window 24 should see the second copy");
            Assert.That(BrotliRecompressor.HasUnityMarker(file), Is.True, "the loader needs the marker");
            Assert.That(_Decompressed(file), Is.EqualTo(raw));
        }

        [Test]
        public void Recompress_AtUnityWindow_LeavesTheBuildAlone()
        {
            var file = Path.Combine(_build, "WebGL.data.br");
            File.WriteAllBytes(file, new byte[] { 1, 2, 3 });

            var saved = BrotliRecompressor.Recompress(_folder, BrotliRecompressor.UnityWindow, new WebSlimLog());

            Assert.That(saved, Is.Zero);
            Assert.That(File.ReadAllBytes(file), Is.EqualTo(new byte[] { 1, 2, 3 }));
        }

        [Test]
        public void IsBrotliFile_TellsUnityBrotliFromGzip()
        {
            var brotli = Path.Combine(_build, "a.unityweb");
            var gzip = Path.Combine(_build, "b.unityweb");
            File.WriteAllText(brotli, "xx" + BrotliRecompressor.UnityMarker);
            File.WriteAllBytes(gzip, new byte[] { 0x1f, 0x8b, 8, 0 });

            Assert.That(BrotliRecompressor.IsBrotliFile(brotli), Is.True);
            Assert.That(BrotliRecompressor.IsBrotliFile(gzip), Is.False);
            Assert.That(BrotliRecompressor.IsBrotliFile("WebGL.wasm.br"), Is.True);
            Assert.That(BrotliRecompressor.IsBrotliFile("WebGL.wasm"), Is.False);
        }

        private static void _RequireBrotli()
        {
            if (File.Exists(BrotliRecompressor.BrotliPath) == false)
                Assert.Ignore($"'{BrotliRecompressor.BrotliPath}' is missing: the Web module is not installed.");
        }

        private static byte[] _Payload()
        {
            var block = new byte[BlockBytes];
            new Random(7).NextBytes(block);

            var payload = new byte[BlockBytes * 2];
            Buffer.BlockCopy(block, 0, payload, 0, BlockBytes);
            Buffer.BlockCopy(block, 0, payload, BlockBytes, BlockBytes);

            return payload;
        }

        private string _CompressedFile(string name, byte[] raw, bool unityMarker)
        {
            var source = Path.Combine(_folder, "raw.bin");
            var file = Path.Combine(_build, name);
            File.WriteAllBytes(source, raw);

            Assert.That(BrotliRecompressor.Compress(source, file, BrotliRecompressor.UnityWindow, unityMarker,
                new WebSlimLog()), Is.True);

            return file;
        }

        private byte[] _Decompressed(string file)
        {
            var output = Path.Combine(_folder, "check.bin");
            Assert.That(BrotliRecompressor.Decompress(file, output, new WebSlimLog()), Is.True);

            return File.ReadAllBytes(output);
        }
    }
}
