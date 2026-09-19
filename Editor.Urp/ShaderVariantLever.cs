using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;
using WebSlim.BuildLevers.Tools;

namespace WebSlim.BuildLevers.Urp
{
    /// <summary>
    /// L4 — clears every shader variant of the configured shaders, by default the URP 2D light and
    /// shadow set. Those shaders are referenced by the 2D renderer's resource container, so URP
    /// compiles all of their variants into every build even when the project contains no
    /// <c>Light2D</c> and no <c>ShadowCaster2D</c>: 229,376 B for <c>Light2D.shader</c> alone on
    /// URP 17.6.
    /// <para>
    /// Clearing the variant list leaves the shader objects in place, so the container stays valid
    /// and nothing null-dereferences. That is also the danger: on a project that does have a light,
    /// the lights simply stop rendering, with no error. The lever therefore refuses to run until
    /// the host project has the generated precondition test and has acknowledged what it guards.
    /// </para>
    /// </summary>
    public sealed class ShaderVariantLever : IWebSlimLever
    {
        public string Id => "L4";

        public string Title => "Shader variant stripping";

        public int Order => 40;

        public bool IsSupported(WebSlimContext context)
        {
            if (context.Target != BuildTarget.WebGL || context.IsDevelopmentBuild)
                return false;

            var settings = context.Settings.ShaderVariants;

            if (File.Exists(settings.PreconditionTestPath) == false)
            {
                // Error, not warning: a silently skipped L4 is indistinguishable from a working one
                // by build size alone on a project that has no 2D lights anyway.
                context.Log.Error($"L4 refused: '{settings.PreconditionTestPath}' does not exist. " +
                    "Run Tools/WebSlim/Generate Precondition Tests first — clearing these variants " +
                    "is only safe while the project has no Light2D or ShadowCaster2D, and that has " +
                    "to be a test, not an assumption.");
                return false;
            }

            // The file existing is not the same as the test running, and this lever used to treat
            // them as the same thing. A precondition test outside every test assembly compiles,
            // never runs, and leaves L4 clearing variants on the strength of a file nobody executes.
            if (TestAssemblyProbe.IsCoveredByTestAssembly(settings.PreconditionTestPath,
                out var refusal) == false)
            {
                context.Log.Error($"L4 refused: the precondition test exists but never runs. {refusal}");

                return false;
            }

            if (settings.PreconditionAcknowledged == false)
            {
                context.Log.Error("L4 refused: shaderVariants.preconditionAcknowledged is false. " +
                    "Read what the generated precondition test guards, then set it.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Empty: a cleared variant list is not an absent asset, so the guard cannot see it. L4's
        /// effect is recorded as variant counts in the run record instead, and compared against the
        /// Shaders category between builds.
        /// </summary>
        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context) =>
            Enumerable.Empty<DenyListEntry>();

        public LeverOutcome Apply(WebSlimContext context)
        {
            ShaderVariantSession.Reset();

            context.Log.Verbose("L4: clearing variants of " +
                $"{string.Join(", ", context.Settings.ShaderVariants.ShaderNames)}.");

            // The stripper runs later, while Unity compiles shaders. Applied here means "armed";
            // ShaderVariantVerdict downgrades it after the build if nothing was cleared.
            return LeverOutcome.Applied;
        }

        /// <summary>
        /// A plain <see cref="IPreprocessShaders"/> and deliberately <b>not</b> an
        /// <c>IShaderVariantStripper</c>: Core's <c>ShaderPreprocessor.CanRemoveVariant</c> combines
        /// every registered stripper with <c>All(...)</c>, so a variant is dropped only when URP's
        /// own <c>ShaderScriptableStripper</c> votes to drop it too — and it keeps the 2D light
        /// variants. A stripper registered through that interface cannot remove anything URP wants
        /// to keep; the first attempt removed zero. Do not re-litigate this (DEC-004).
        /// </summary>
        internal sealed class VariantStripper : IPreprocessShaders
        {
            /// <summary>Before URP's own stripper, which then has an empty list to look at.</summary>
            public int callbackOrder => -1000;

            public void OnProcessShader(Shader shader, ShaderSnippetData snippet,
                IList<ShaderCompilerData> data)
            {
                if (data.Count == 0 || ShaderVariantSession.Active == false ||
                    ShaderVariantSession.IsConfigured(shader.name) == false)
                    return;

                Debug.Log($"[WebSlim] L4: {shader.name} ({snippet.passName}) — cleared " +
                    $"{data.Count} variants.");
                ShaderVariantSession.RecordCleared(shader.name, data.Count);
                data.Clear();
            }
        }
    }
}
