using NUnit.Framework;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class FontAtlasArgsTests
    {
        [Test]
        public void FourFields_Parse()
        {
            Assert.That(FontAtlasArgs.TryParse("256x256x24x2", out var args, out _), Is.True);
            Assert.That(args.Width, Is.EqualTo(256));
            Assert.That(args.Height, Is.EqualTo(256));
            Assert.That(args.PointSize, Is.EqualTo(24));
            Assert.That(args.Padding, Is.EqualTo(2));
        }

        [Test]
        public void TwoFields_AreRejected()
        {
            Assert.That(FontAtlasArgs.TryParse("256x256", out _, out var failure), Is.False);
            Assert.That(failure, Does.Contain("Expected four"));
        }

        [Test]
        public void NonNumericField_IsRejected()
        {
            Assert.That(FontAtlasArgs.TryParse("256x256xbigx2", out _, out var failure), Is.False);
            Assert.That(failure, Does.Contain("big"));
        }

        [Test]
        public void ZeroOrNegative_IsRejected()
        {
            Assert.That(FontAtlasArgs.TryParse("256x0x24x2", out _, out _), Is.False);
            Assert.That(FontAtlasArgs.TryParse("256x256x-4x2", out _, out _), Is.False);
            Assert.That(FontAtlasArgs.TryParse("256x256x24x0", out _, out _), Is.True,
                "Zero padding is a legitimate request; zero width is not.");
        }

        [Test]
        public void Empty_IsRejectedWithTheExpectedShape()
        {
            Assert.That(FontAtlasArgs.TryParse(null, out _, out var failure), Is.False);
            Assert.That(failure, Does.Contain("256x256x24x2"));
        }
    }

    public sealed class FontAtlasVerificationTests
    {
        [Test]
        public void MissingCharacters_AreDetected()
        {
            var missing = FontAtlasVerification.MissingCharacters(
                new uint[] { 0x41, 0x42, 0x43 }, new uint[] { 0x41, 0x43 });

            Assert.That(missing, Is.EqualTo(new uint[] { 0x42 }),
                "A silently shrunk subset is invisible until someone types the missing character.");
            Assert.That(FontAtlasVerification.Describe(missing), Is.EqualTo("U+0042"));
        }

        [Test]
        public void NothingMissing_IsEmpty()
        {
            Assert.That(FontAtlasVerification.MissingCharacters(
                new uint[] { 0x41 }, new uint[] { 0x41, 0x42 }), Is.Empty);
        }

        [Test]
        public void CharacterThatDidNotFit_IsAlsoMissing()
        {
            // The rebuild checks two different signals before writing anything: TryAddCharacters
            // reports what did not fit, and the table diff reports what is gone. Both have to name
            // the characters — "some characters were lost" is unactionable.
            var missing = FontAtlasVerification.MissingCharacters(
                new uint[] { 0x41, 0x42 }, new uint[] { 0x41 });

            Assert.That(missing, Is.EqualTo(new uint[] { 0x42 }));
            Assert.That(FontAtlasVerification.Describe(new uint[] { 0x42, 0x20AC }),
                Is.EqualTo("U+0042, U+20AC"));
        }

        [Test]
        public void LineHeightRatio_IsChecked()
        {
            // The measured case: 68.99 at 60 pt must become 27.597656 at 24 pt. Leaving it at 68.99
            // put the "Back" button caption below its box while the atlas dump looked perfect.
            var expected = FontAtlasVerification.ExpectedLineHeight(68.99f, 60, 24);

            Assert.That(expected, Is.EqualTo(27.596f).Within(0.01f));
            Assert.That(FontAtlasVerification.LineHeightIsScaled(68.99f, 60, 24, 27.597656f), Is.True);
            Assert.That(FontAtlasVerification.LineHeightIsScaled(68.99f, 60, 24, 68.99f), Is.False,
                "An unscaled line height is the failure that looked fine everywhere except one " +
                "button caption.");
        }
    }
}
