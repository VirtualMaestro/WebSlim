using System.IO;
using NUnit.Framework;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// The package's most valuable content is not its code — it is the record of which levers pay,
    /// what they cost and how each one fails silently. A lever with no catalogue entry is the same
    /// failure this package exists to prevent, one level up: it works until it does not, and nobody
    /// can tell.
    /// </summary>
    public sealed class CatalogueTests
    {
        private const string ReadmePath = "Packages/com.virtualmaestro.webslim/README.md";

        [Test]
        public void EveryLeverId_AppearsInReadme()
        {
            Assert.That(File.Exists(ReadmePath), Is.True, $"'{ReadmePath}' is missing.");

            var readme = File.ReadAllText(ReadmePath);

            foreach (var lever in LeverRunner.Discover())
            {
                Assert.That(readme, Does.Contain(lever.Id),
                    $"Lever '{lever.Id}' ({lever.Title}) has no entry in the catalogue. Add one " +
                    "naming what it removes, the measured worth with the editor version it was " +
                    "measured on, the precondition, and how it fails silently.");
            }
        }

        [Test]
        public void EveryLeverTitle_AppearsInReadme()
        {
            var readme = File.ReadAllText(ReadmePath);

            foreach (var lever in LeverRunner.Discover())
            {
                Assert.That(readme.ToLowerInvariant(), Does.Contain(lever.Title.ToLowerInvariant()),
                    $"Lever '{lever.Id}' is mentioned in the catalogue but its title " +
                    $"('{lever.Title}') is not, so the entry may be about something else.");
            }
        }
    }
}
