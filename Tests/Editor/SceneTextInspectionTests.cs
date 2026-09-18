using NUnit.Framework;
using WebSlim.BuildLevers.Levers;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// The scene facts are read out of the scene text rather than by opening scenes, so the parsing
    /// is what has to be right. Feeding it the shapes Unity actually writes is cheaper and more
    /// honest than creating scenes in a test.
    /// </summary>
    public sealed class SceneTextInspectionTests
    {
        private const string DefaultScene = @"--- !u!104 &2
RenderSettings:
  m_SkyboxMaterial: {fileID: 10304, guid: 0000000000000000f000000000000000, type: 0}
  m_AmbientMode: 0
--- !u!157 &4
LightmapSettings:
  m_LightingDataAsset: {fileID: 20201, guid: 0000000000000000f000000000000000, type: 0}
--- !u!20 &963194228
Camera:
  m_ClearFlags: 2
";

        [Test]
        public void DefaultScene_HasSkyboxAndBuiltInLightingData()
        {
            var facts = SceneTextInspection.Parse("Assets/A.unity", DefaultScene);

            Assert.That(facts.Readable, Is.True);
            Assert.That(facts.HasSkybox, Is.True);
            Assert.That(facts.HasLightingData, Is.True);
            Assert.That(facts.HasBakedLightingData, Is.False,
                "The built-in lighting data points at Unity's own resources GUID. Removing it is " +
                "the whole point of the lever, so it must not read as somebody's baked lighting.");
            Assert.That(facts.HasCustomSkybox, Is.False,
                "Default-Skybox is Unity's, not the project's.");
            Assert.That(facts.RefusalReason, Is.Null,
                "A default scene is exactly what L5 is for; refusing here refuses everywhere.");
        }

        [Test]
        public void ClearedScene_HasNeither()
        {
            var facts = SceneTextInspection.Parse("Assets/A.unity", @"RenderSettings:
  m_SkyboxMaterial: {fileID: 0}
LightmapSettings:
  m_LightingDataAsset: {fileID: 0}
");

            Assert.That(facts.HasSkybox, Is.False);
            Assert.That(facts.HasLightingData, Is.False);
        }

        [Test]
        public void BakedLightingData_IsRecognisedByItsGuid()
        {
            var facts = SceneTextInspection.Parse("Assets/A.unity",
                "  m_LightingDataAsset: {fileID: 112000000, guid: abc123, type: 2}\n");

            Assert.That(facts.HasBakedLightingData, Is.True);
            Assert.That(facts.RefusalReason, Is.EqualTo("it has baked lighting data"));
        }

        [Test]
        public void ChosenSkyboxMaterial_IsRecognised()
        {
            var facts = SceneTextInspection.Parse("Assets/A.unity", @"
  m_SkyboxMaterial: {fileID: 2100000, guid: 9f8e7d6c, type: 2}
--- !u!20 &1
Camera:
  m_ClearFlags: 1
");

            Assert.That(facts.HasCustomSkybox, Is.True);
            Assert.That(facts.RefusalReason, Is.EqualTo("a camera clears to a skybox the project chose"));
        }

        [Test]
        public void SkyboxCamera_IsFoundOnlyInsideACameraBlock()
        {
            var withSkyboxCamera = SceneTextInspection.Parse("Assets/A.unity", @"--- !u!20 &1
Camera:
  m_ClearFlags: 1
");
            var withSolidColourCamera = SceneTextInspection.Parse("Assets/A.unity", @"--- !u!114 &1
MonoBehaviour:
  m_ClearFlags: 1
--- !u!20 &2
Camera:
  m_ClearFlags: 2
");

            Assert.That(withSkyboxCamera.HasSkyboxCamera, Is.True);
            Assert.That(withSolidColourCamera.HasSkyboxCamera, Is.False,
                "m_ClearFlags is not unique to Camera; matching it anywhere would refuse to run " +
                "the lever on scenes that have no skybox camera at all.");
        }

        [Test]
        public void ReflectionProbe_IsFoundByClassId()
        {
            var facts = SceneTextInspection.Parse("Assets/A.unity", "--- !u!215 &1\nReflectionProbe:\n");

            Assert.That(facts.HasReflectionProbe, Is.True);
        }

        [Test]
        public void UnreadableScene_IsNotReadable()
        {
            var facts = SceneTextInspection.Parse("Assets/A.unity", null);

            Assert.That(facts.Readable, Is.False);
            Assert.That(facts.RefusalReason, Is.EqualTo("the scene could not be inspected"));
        }
    }
}
