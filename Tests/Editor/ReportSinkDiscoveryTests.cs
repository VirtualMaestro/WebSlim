using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools;
using WebSlim.BuildLevers.Reporting;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// The package ships no sink of its own beyond the core markdown; this is the seam an outside
    /// reporter plugs into, so what is tested is the wiring: sinks are found, and a sink that
    /// throws costs its own output and nothing else.
    /// <para>
    /// The two sinks below are discovered during real builds as well, because this is an editor
    /// test assembly. They are deliberately inert unless a test arms them.
    /// </para>
    /// </summary>
    public sealed class ReportSinkDiscoveryTests
    {
        [SetUp]
        public void Reset()
        {
            SpySink.Armed = false;
            SpySink.WasCalled = false;
            ThrowingSink.Armed = false;
        }

        [Test]
        public void Sinks_AreDiscoveredByTypeCache()
        {
            var found = TypeCache.GetTypesDerivedFrom<IReportSink>();

            Assert.That(found, Does.Contain(typeof(SpySink)),
                "SizeReport finds sinks with exactly this TypeCache query. If an implementation in " +
                "another assembly is not found here, it will not be found during a build either.");
        }

        [Test]
        public void ThrowingSink_DoesNotPropagate()
        {
            SpySink.Armed = true;
            ThrowingSink.Armed = true;

            // RunSinks reports the failure as an error, which the test runner would otherwise
            // treat as the test failing.
            LogAssert.ignoreFailingMessages = true;

            // A null report is fine: the sinks under test never read it, and BuildReport cannot be
            // constructed outside a real build.
            Assert.DoesNotThrow(() => SizeReport.RunSinks(null, PackedAssetIndex.From(
                Array.Empty<(string, ulong)>()), "Temp"),
                "A failing sink must never fail the build — the core markdown is already on disk " +
                "by the time sinks run.");

            LogAssert.ignoreFailingMessages = false;

            Assert.That(SpySink.WasCalled, Is.True,
                "Every sink must run even when one of them throws; one broken optional reporter " +
                "must not silently cost the others.");
        }

        private sealed class SpySink : IReportSink
        {
            public static bool Armed;
            public static bool WasCalled;

            public string Id => "webslim-test-spy";

            public void Write(UnityEditor.Build.Reporting.BuildReport report, PackedAssetIndex index,
                string outputDirectory)
            {
                if (Armed == false)
                    return;

                WasCalled = true;
            }
        }

        private sealed class ThrowingSink : IReportSink
        {
            public static bool Armed;

            public string Id => "webslim-test-thrower";

            public void Write(UnityEditor.Build.Reporting.BuildReport report, PackedAssetIndex index,
                string outputDirectory)
            {
                if (Armed == false)
                    return;

                throw new InvalidOperationException("Deliberate failure from a test sink.");
            }
        }
    }
}
