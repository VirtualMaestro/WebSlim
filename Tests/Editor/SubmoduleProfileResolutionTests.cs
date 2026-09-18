using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Levers;

namespace WebSlim.BuildLevers.Tests
{
    public sealed class SubmoduleProfileResolutionTests
    {
        private const string Version = "6000.6.1f1";

        private WebSlimSettings _settings;

        [SetUp]
        public void CreateSettings() => _settings = ScriptableObject.CreateInstance<WebSlimSettings>();

        [TearDown]
        public void DestroySettings() => UnityEngine.Object.DestroyImmediate(_settings);

        [Test]
        public void EnvVar_WinsOverVersionedPath()
        {
            var exists = _Exists("custom.json", "docs/submodule_report-6000.6.1f1.json");

            Assert.That(SubmoduleProfileResolver.TryResolve("custom.json", _Options(), Version,
                exists, out var path, out _), Is.True);
            Assert.That(path, Is.EqualTo("custom.json"));
        }

        [Test]
        public void VersionedPath_IsPreferredOverLegacy()
        {
            var exists = _Exists("docs/submodule_report-6000.6.1f1.json", "Builds/profiling-report.json");

            Assert.That(SubmoduleProfileResolver.TryResolve(null, _Options(), Version, exists,
                out var path, out _), Is.True);
            Assert.That(path, Is.EqualTo("docs/submodule_report-6000.6.1f1.json"));
        }

        [Test]
        public void ShortVersionedPath_IsUsedWhenTheFullOneIsAbsent()
        {
            // The profiles on disk are named per minor release — submodule_report-6000.6.json —
            // because that is the granularity at which Unity reshapes the submodule taxonomy.
            var exists = _Exists("docs/submodule_report-6000.6.json", "Builds/profiling-report.json");

            Assert.That(SubmoduleProfileResolver.TryResolve(null, _Options(), Version, exists,
                out var path, out _), Is.True);
            Assert.That(path, Is.EqualTo("docs/submodule_report-6000.6.json"));
        }

        [Test]
        public void MissingProfile_ProducesNamedRefusal()
        {
            Assert.That(SubmoduleProfileResolver.TryResolve(null, _Options(), Version,
                _ => false, out _, out var refusal), Is.False);

            Assert.That(refusal, Does.Contain(Version));
            Assert.That(refusal, Does.Contain("docs/submodule_report-6000.6.1f1.json"));
            Assert.That(refusal, Does.Contain("must not be replayed"));
        }

        [Test]
        public void ProfileFromAnotherEditorVersion_IsRejected()
        {
            Assert.That(SubmoduleProfileResolver.VersionMismatch("docs/submodule_report-6000.3.json",
                Version), Is.EqualTo("6000.3"),
                "Replaying a 6.3 profile on 6.6 strips the wrong things and says nothing: the " +
                "taxonomy itself changed across that upgrade.");
            Assert.That(SubmoduleProfileResolver.VersionMismatch("docs/submodule_report-6000.6.json",
                Version), Is.Null);
            Assert.That(SubmoduleProfileResolver.VersionMismatch("Builds/profiling-report.json",
                Version), Is.Null, "A file that declares no version cannot be checked this way.");
        }

        [Test]
        public void ProfileWithNoVersionInItsName_CannotBeChecked()
        {
            // A documented gap, asserted so it stays documented: the cross-version tripwire reads
            // the version out of the filename, so a profile named anything else slips past it. The
            // lever warns when it is handed one.
            Assert.That(SubmoduleProfileResolver.VersionInFileName("Builds/profiling-report.json"),
                Is.Null);
            Assert.That(SubmoduleProfileResolver.VersionInFileName("docs/submodule_report-6000.6.json"),
                Is.EqualTo("6000.6"));
        }

        [Test]
        public void ProfileWithNoOverlap_IsRejected()
        {
            var profile = SubmoduleProfile.Parse(
                "{\"submodules\":{\"UIElementsButton\":true,\"UIElementsSlider\":false}}");

            Assert.That(profile, Is.Not.Null);
            Assert.That(profile.OverlapsWith(new[] { "Animation", "Box2D", "UIToolkit" }), Is.False);
            Assert.That(profile.OverlapsWith(new[] { "UIElementsButton" }), Is.True);
        }

        [Test]
        public void Profile_ReadsUsedAndUnused()
        {
            var profile = SubmoduleProfile.Parse(
                "{\"calledFunctions\":[1,2],\"submodules\":{\"A\":true,\"B\":false,\"C\":false}}");

            Assert.That(profile.UsedCount, Is.EqualTo(1));
            Assert.That(profile.Unused, Is.EqualTo(new[] { "B", "C" }));
        }

        [Test]
        public void NonProfileJson_ParsesToNull()
        {
            Assert.That(SubmoduleProfile.Parse("{\"something\":1}"), Is.Null);
            Assert.That(SubmoduleProfile.Parse(string.Empty), Is.Null);
        }

        private SubmoduleStrippingProfileSettings _Options() => _settings.SubmoduleStripping;

        private static Func<string, bool> _Exists(params string[] present)
        {
            var set = new HashSet<string>(present, StringComparer.Ordinal);
            return path => set.Contains(path);
        }
    }
}
