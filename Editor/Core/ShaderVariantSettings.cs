using System;
using System.Collections.Generic;
using UnityEngine;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// Per-project configuration for L4, shader-variant stripping.
    /// <para>
    /// The mechanism is four lines; the danger is entirely in the precondition. Clearing the variant
    /// list of <c>Hidden/Light2D</c> is free on a project with no <c>Light2D</c> in it and
    /// catastrophic on one that has a light: the shader object stays, so nothing null-dereferences,
    /// and the lights simply stop rendering with no error. Hence the acknowledgement flag.
    /// </para>
    /// </summary>
    [Serializable]
    public sealed class ShaderVariantSettings
    {
        /// <summary>
        /// The measured 2D set. <c>Sprite-Lit-Default</c> and <c>Mesh2D-Lit-Default</c> are
        /// deliberately absent: they are the default sprite materials of the 2D renderer, and
        /// clearing their variants stops ordinary sprites from rendering. A test pins this.
        /// </summary>
        public static readonly IReadOnlyList<string> DefaultShaderNames = new[]
        {
            "Hidden/Light2D",
            "Hidden/ShadowProjected2D",
            "Hidden/Shadow2DShadowGeometry",
            "Hidden/Shadow2DShadowSprite",
            "Hidden/Shadow2DUnshadowGeometry",
            "Hidden/Shadow2DUnshadowSprite"
        };

        [Tooltip("Shaders whose variants are cleared. Matched against Shader.name.")]
        [SerializeField] private List<string> shaderNames = new List<string>(DefaultShaderNames);

        [Tooltip("Set only after generating the precondition test and reading what it guards. " +
            "Until then L4 refuses to run.")]
        [SerializeField] private bool preconditionAcknowledged;

        [Tooltip("Where Tools/WebSlim/Generate Precondition Tests writes the host project's test.")]
        [SerializeField] private string preconditionTestPath = "Assets/Tests/EditMode/WebSlimPreconditionTests.cs";

        public IReadOnlyList<string> ShaderNames =>
            shaderNames != null && shaderNames.Count > 0 ? shaderNames : DefaultShaderNames;

        public bool PreconditionAcknowledged => preconditionAcknowledged;

        public string PreconditionTestPath => string.IsNullOrWhiteSpace(preconditionTestPath)
            ? "Assets/Tests/EditMode/WebSlimPreconditionTests.cs"
            : preconditionTestPath;
    }
}
