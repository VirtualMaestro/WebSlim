using NUnit.Framework;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class DenyListEntryTests
    {
        [Test]
        public void ExactPattern_MatchesOnlyThatPath()
        {
            var entry = new DenyListEntry("Assets/Art/atlas.png", "L5", "gone");

            Assert.That(entry.Matches("Assets/Art/atlas.png"), Is.True);
            Assert.That(entry.Matches("Assets/Art/atlas.png.meta"), Is.False,
                "An exact pattern must not match a longer path, or one entry silently denies a " +
                "whole family of assets.");
        }

        [Test]
        public void LeadingWildcard_MatchesSuffix()
        {
            var entry = new DenyListEntry("*/Light2D.shader", "L4", "gone");

            Assert.That(entry.Matches("Packages/com.unity.render-pipelines.universal/Shaders/2D/Light2D.shader"),
                Is.True);
            Assert.That(entry.Matches("Packages/.../Light2D.shader.meta"), Is.False);
        }

        [Test]
        public void TrailingWildcard_MatchesPrefix()
        {
            var entry = new DenyListEntry("Packages/com.unity.render-pipelines.core/Runtime/Debugging/Prefabs/*",
                "L7", "gone");

            Assert.That(entry.Matches(
                "Packages/com.unity.render-pipelines.core/Runtime/Debugging/Prefabs/DebugUICanvas.prefab"),
                Is.True);
            Assert.That(entry.Matches("Packages/com.unity.render-pipelines.core/Runtime/Other/X.prefab"),
                Is.False);
        }

        [Test]
        public void WildcardOnBothSides_MatchesSubstring()
        {
            var entry = new DenyListEntry("*Default-Skybox*", "L5", "gone");

            Assert.That(entry.Matches("Assets/Scenes/Resources/Default-Skybox-Cubemap.asset"), Is.True);
            Assert.That(entry.Matches("Assets/Scenes/Resources/Other.asset"), Is.False);
        }

        [Test]
        public void RegexMetacharacters_AreMatchedLiterally()
        {
            // Matching is string operations, not a regex, precisely so a pattern like this cannot
            // throw in the middle of a build.
            var entry = new DenyListEntry("Shaders/2D/Light2D.shader", "L4", "gone");

            Assert.That(entry.Matches("Shaders/2D/Light2D.shader"), Is.True);
            Assert.That(entry.Matches("ShadersX2DXLight2DXshader"), Is.False,
                "A '.' in a pattern must be a literal dot, not a regex wildcard.");
        }

        [Test]
        public void CasingDifference_StillMatches()
        {
            var entry = new DenyListEntry("*default-skybox-cubemap*", "L5", "gone");

            Assert.That(entry.Matches("Assets/Resources/Default-Skybox-Cubemap.asset"), Is.True,
                "Patterns are hand-written and paths come from Unity; a casing slip must not turn " +
                "into a lever that is silently never checked.");
        }
    }
}
