using System.Text;
using NUnit.Framework;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class EngineModulesTests
    {
        [Test]
        public void EmptyAllowlist_AllowsEverything()
        {
            Assert.That(EngineModules.NotAllowed(new[] { "Core", "Physics" }, new string[0]), Is.Empty);
        }

        [Test]
        public void Allowlist_ReportsOnlyTheModulesMissingFromIt()
        {
            var extra = EngineModules.NotAllowed(new[] { "Core", "UIElements", "Physics" },
                new[] { "Core", "Physics" });

            Assert.That(extra, Is.EqualTo(new[] { "UIElements" }));
        }

        [Test]
        public void Section_ListsEveryModuleWithItsReasons()
        {
            var text = new StringBuilder();

            EngineModules.Append(text, new[]
            {
                new EngineModules.Module("IMGUI", new[] { "Required by UIElements Module" }),
                new EngineModules.Module("UIElements", new[] { "PanelRenderer", "UIRenderer" })
            });

            var markdown = text.ToString();
            Assert.That(markdown, Does.Contain("## Engine modules — 2 included"));
            Assert.That(markdown, Does.Contain("| `IMGUI` | Required by UIElements Module |"));
            Assert.That(markdown, Does.Contain("| `UIElements` | PanelRenderer; UIRenderer |"));
        }
    }
}
