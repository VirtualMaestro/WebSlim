using NUnit.Framework;
using WebSlim.BuildLevers.Levers;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class UiToolkitRewritesTests
    {
        private const string ModuleEntry =
            "{ \"name\": \"com.unity.modules.uielements\", \"expression\": \"1.0.0\", \"define\": \"PACKAGE_UITOOLKIT\" }";

        private const string OtherEntry =
            "{ \"name\": \"com.unity.modules.physics\", \"expression\": \"1.0.0\", \"define\": \"PACKAGE_PHYSICS\" }";

        [TestCase(ModuleEntry)]
        [TestCase(OtherEntry + ",\n        " + ModuleEntry)]
        [TestCase(ModuleEntry + ",\n        " + OtherEntry)]
        [TestCase(OtherEntry + ", " + ModuleEntry + ", " + OtherEntry)]
        public void VersionDefines_ModuleEntryLeaves_AndTheJsonStaysValid(string entries)
        {
            var asmdef = "{ \"name\": \"UnityEngine.UI\", \"versionDefines\": [ " + entries + " ] }";

            var result = UiToolkitRewrites.RemoveModuleVersionDefines(asmdef, out var removed);

            Assert.That(removed, Is.EqualTo(1), "Exactly one entry names the UI Toolkit module.");
            Assert.That(result, Does.Not.Contain("uielements"),
                "The entry is still there, so its define is still set and the code behind it compiles.");
            Assert.That(result, Does.Not.Match(@",\s*\]").And.Not.Match(@"\[\s*,").And.Not.Match(@",\s*,"),
                "A comma was left behind, so Unity will fail to parse the asmdef: " + result);
            Assert.That(result.Contains("physics"), Is.EqualTo(entries.Contains("physics")),
                "An entry for another module was removed with it.");
        }

        [Test]
        public void VersionDefines_SecondPassChangesNothing()
        {
            var asmdef = "{ \"versionDefines\": [ " + OtherEntry + ", " + ModuleEntry + " ] }";
            var once = UiToolkitRewrites.RemoveModuleVersionDefines(asmdef, out _);

            var twice = UiToolkitRewrites.RemoveModuleVersionDefines(once, out var removed);

            Assert.That(removed, Is.Zero, "The rewrite is not idempotent: a build after a failed restore would damage the file.");
            Assert.That(twice, Is.EqualTo(once));
        }

        [Test]
        public void VersionDefines_EditorOnlyAsmdef_IsLeftAlone()
        {
            var asmdef = "{ \"includePlatforms\": [ \"Editor\" ], \"versionDefines\": [ " + ModuleEntry + " ] }";

            var result = UiToolkitRewrites.RemoveModuleVersionDefines(asmdef, out var removed);

            Assert.That(removed, Is.Zero, "An editor-only assembly never reaches the player; rewriting it only costs an editor recompile.");
            Assert.That(result, Is.EqualTo(asmdef));
        }

        // The seven lines of com.unity.inputsystem 1.20.1 that name UI Toolkit in player code.
        [TestCase("if (touchId < UIElements.PointerId.touchPointerCount)", "if (touchId < 20)")]
        [TestCase("return UIElements.PointerId.touchPointerIdBase + i;", "return 1 + i;")]
        [TestCase("return UIElements.PointerId.penPointerIdBase;", "return 21;")]
        [TestCase("return UIElements.PointerId.mousePointerId;", "return 0;")]
        [TestCase("var n = UnityEngine.UIElements.PointerId.penPointerCount;", "var n = 2;")]
        public void PointerId_ConstantBecomesItsValue(string line, string expected)
        {
            var result = UiToolkitRewrites.ReplacePointerIdConstants(line, out var replaced);

            Assert.That(replaced, Is.EqualTo(1));
            Assert.That(result, Is.EqualTo(expected),
                "The value must be the one UnityEngine.UIElements.PointerId declares, or uGUI pointer ids shift.");
        }

        [Test]
        public void PointerId_OtherUsesOfUiToolkit_AreLeftForTheCompiler()
        {
            const string Source = "using UnityEngine.UIElements;\nvar id = UIElements.PointerId.invalidPointerId;";

            var result = UiToolkitRewrites.ReplacePointerIdConstants(Source, out var replaced);

            Assert.That(replaced, Is.Zero, "Only the five known constants are replaced; anything else must fail the compile and be seen.");
            Assert.That(result, Is.EqualTo(Source));
        }

        [Test]
        public void LinkXml_OnlyTheNamedAssemblyLeaves()
        {
            const string Xml =
                "<linker>" +
                "<assembly fullname=\"UnityEngine.UIElementsModule\"><type fullname=\"UnityEngine.UIElements.PanelSettings\" preserve=\"nothing\"/></assembly>" +
                "<assembly fullname=\"UnityEngine.UI\"><type fullname=\"UnityEngine.UI.Image\" preserve=\"nothing\"/></assembly>" +
                "<assembly fullname=\"UnityEngine.UIElementsModule\"/>" +
                "</linker>";

            var result = UiToolkitRewrites.RemoveAssemblyFromLinkXml(Xml, "UnityEngine.UIElementsModule", out var removed);

            Assert.That(removed, Is.EqualTo(2));
            Assert.That(result, Does.Not.Contain("UIElementsModule").And.Not.Contain("PanelSettings"),
                "A root for the module is left, so the linker keeps the whole managed module.");
            Assert.That(result, Does.Contain("UnityEngine.UI.Image"), "A root of another assembly was removed with it.");
        }

        [TestCase("<linker><assembly fullname=\"UnityEngine.UI\"/></linker>")]
        [TestCase("not xml at all")]
        [TestCase("")]
        public void LinkXml_NothingToRemove_ReturnsTheInputUntouched(string xml)
        {
            var result = UiToolkitRewrites.RemoveAssemblyFromLinkXml(xml, "UnityEngine.UIElementsModule", out var removed);

            Assert.That(removed, Is.Zero);
            Assert.That(result, Is.SameAs(xml), "An untouched file must not be rewritten: the caller writes only when something was removed.");
        }
    }
}
