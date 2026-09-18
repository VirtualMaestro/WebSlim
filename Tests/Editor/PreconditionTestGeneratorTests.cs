using System.IO;
using NUnit.Framework;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class PreconditionTestGeneratorTests
    {
        private string _directory;

        [SetUp]
        public void CreateDirectory() =>
            _directory = Path.Combine(Path.GetTempPath(), "webslim-precondition-tests");

        [TearDown]
        public void Cleanup()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        [Test]
        public void GeneratedTest_ScansForBothGuids()
        {
            var path = Path.Combine(_directory, "WebSlimPreconditionTests.cs");

            PreconditionTestGenerator.Write(path);

            var source = File.ReadAllText(path);

            Assert.That(source, Does.Contain(PreconditionTestGenerator.Light2DGuid));
            Assert.That(source, Does.Contain(PreconditionTestGenerator.ShadowCaster2DGuid));
            Assert.That(source, Does.Not.Contain("UnityEngine.Rendering.Universal"),
                "The scan is by GUID on purpose: a host test assembly that referenced URP would " +
                "couple its test setup to the render pipeline.");
        }

        [Test]
        public void GeneratedTest_SaysToDisableTheLeverNotTheTest()
        {
            var source = PreconditionTestGenerator.Source();

            Assert.That(source, Does.Contain("DISABLE L4"),
                "Without that instruction the obvious fix for a failing test is to delete it, " +
                "which is exactly the change that ships lights that do not render.");
        }
    }
}
