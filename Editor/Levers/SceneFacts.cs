namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// What L5 needs to know about one scene before it agrees to remove its lighting. Gathered
    /// without opening the scene, so deciding never disturbs the editor the user is sitting in.
    /// </summary>
    internal readonly struct SceneFacts
    {
        public SceneFacts(string path, bool readable, bool hasSkybox, bool hasLightingData,
            bool hasBakedLightingData, bool hasSkyboxCamera, bool hasReflectionProbe,
            bool hasCustomSkybox = false)
        {
            Path = path;
            Readable = readable;
            HasSkybox = hasSkybox;
            HasLightingData = hasLightingData;
            HasBakedLightingData = hasBakedLightingData;
            HasSkyboxCamera = hasSkyboxCamera;
            HasReflectionProbe = hasReflectionProbe;
            HasCustomSkybox = hasCustomSkybox;
        }

        public string Path { get; }

        /// <summary>False when the scene could not be inspected. The lever then refuses rather than guesses.</summary>
        public bool Readable { get; }

        public bool HasSkybox { get; }

        /// <summary>Any lighting data reference, including the built-in one every new scene carries.</summary>
        public bool HasLightingData { get; }

        /// <summary>A lighting data reference to a real project asset — that is baked lighting someone made.</summary>
        public bool HasBakedLightingData { get; }

        public bool HasSkyboxCamera { get; }

        public bool HasReflectionProbe { get; }

        /// <summary>
        /// A skybox material somebody chose, rather than the built-in <c>Default-Skybox</c> every
        /// new scene carries. This is the line between "the project renders a sky" and "nobody ever
        /// looked at this field".
        /// </summary>
        public bool HasCustomSkybox { get; }

        /// <summary>The reason L5 must not run here, or null when it may.</summary>
        public string RefusalReason
        {
            get
            {
                if (Readable == false)
                    return "the scene could not be inspected";

                // A skybox-clearing camera alone is not evidence: every scene Unity creates has
                // one, pointed at the built-in Default-Skybox nobody chose, and removing that is
                // exactly what this lever is for. A skybox material the project actually assigned
                // is evidence, and then the lever must not touch it.
                if (HasSkyboxCamera && HasCustomSkybox)
                    return "a camera clears to a skybox the project chose";

                if (HasReflectionProbe)
                    return "it contains a reflection probe";

                if (HasBakedLightingData)
                    return "it has baked lighting data";

                return null;
            }
        }
    }
}
