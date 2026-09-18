using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class WebSlimSettingsTests
    {
        [Test]
        public void DefaultInstance_FailsTheBuildAndDisablesNothing()
        {
            var settings = ScriptableObject.CreateInstance<WebSlimSettings>();

            try
            {
                Assert.That(settings.GuardSeverity, Is.EqualTo(GuardSeverity.FailBuild),
                    "A fresh install must fail the build on a lever that stopped paying. Anything " +
                    "quieter is how a silent regression ships.");
                Assert.That(settings.DisabledLeverIds, Is.Empty);
                Assert.That(settings.ExtraDenyPatterns, Is.Empty);
                Assert.That(settings.ReportDirectory, Is.EqualTo("Builds/"));
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Resolve_ReturnsTheSameInstanceEveryTime()
        {
            // Resolve() is called from build callbacks and from the shader-variant session several
            // times per build. A fresh ScriptableObject per call leaks in exactly the case this
            // package exists for: a project that has not created the settings asset yet.
            Assert.That(WebSlimSettings.Resolve(), Is.SameAs(WebSlimSettings.Resolve()));
        }

        [Test]
        public void DisabledLeverIds_MarksExactlyThatLever()
        {
            var settings = ScriptableObject.CreateInstance<WebSlimSettings>();

            try
            {
                // Through SerializedObject, the same way this project's guard tests read
                // settings-only values: a typed setter would exist only for the test.
                var serialized = new SerializedObject(settings);
                var disabled = serialized.FindProperty("disabledLeverIds");
                disabled.arraySize = 1;
                disabled.GetArrayElementAtIndex(0).stringValue = "L5";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(settings.IsDisabled("L5"), Is.True);
                Assert.That(settings.IsDisabled("L4"), Is.False,
                    "Disabling one lever must not disable its neighbours.");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
