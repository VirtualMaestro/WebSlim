using System.Linq;
using NUnit.Framework;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// <c>PackedAssetInfo</c> is not publicly constructible, so the roll-up is exercised through
    /// the entry-sequence seam rather than through a real <c>BuildReport</c>. A real build is
    /// Task 13's job, not a unit test's.
    /// </summary>
    public sealed class PackedAssetIndexTests
    {
        [Test]
        public void TwoEntriesForOneSourceAsset_AreSummed()
        {
            var index = PackedAssetIndex.From(new[]
            {
                ("Assets/Art/atlas.png", 100UL),
                ("Assets/Art/atlas.png", 25UL)
            });

            Assert.That(index.BySourceAsset["Assets/Art/atlas.png"], Is.EqualTo(125L),
                "An asset packed into more than one file must be reported once, with its bytes " +
                "summed — otherwise a lever's saving is split across rows and looks smaller than " +
                "it is.");
        }

        [Test]
        public void EntriesWithNoSourceAsset_AreCountedAsUnattributed()
        {
            var index = PackedAssetIndex.From(new[]
            {
                ("Assets/Art/atlas.png", 100UL),
                (null, 40UL),
                (string.Empty, 10UL)
            });

            Assert.That(index.BySourceAsset.Count, Is.EqualTo(1),
                "Generated content has no source asset path and cannot be named by a lever, so it " +
                "must not appear as a keyed entry.");
            Assert.That(index.TotalPackedBytes, Is.EqualTo(100L),
                "TotalPackedBytes is the attributed total.");
            Assert.That(index.UnattributedBytes, Is.EqualTo(50L),
                "Unattributed bytes must still be reported, or the report total is quietly short.");
        }

        [Test]
        public void Largest_ReturnsBiggestFirst()
        {
            var index = PackedAssetIndex.From(new[]
            {
                ("a.png", 10UL),
                ("b.png", 300UL),
                ("c.png", 200UL)
            });

            var largest = index.Largest(2).Select(entry => entry.Key).ToArray();

            Assert.That(largest, Is.EqualTo(new[] { "b.png", "c.png" }),
                "Largest(n) must return the n biggest source assets in descending order; it is " +
                "what the report's top table and any manual triage read.");
        }
    }
}
