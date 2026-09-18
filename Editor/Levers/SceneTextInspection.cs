using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// Reads the enabled build scenes as text.
    /// <para>
    /// Deliberately not by opening them: opening a scene to decide whether a lever may run would
    /// disturb whatever the user has open, and doing it during a build is worse. A scene file is
    /// YAML when the project serializes assets as text, and everything L5 needs is a handful of
    /// fields in it.
    /// </para>
    /// <para>
    /// When the project serializes scenes as binary there is nothing to read, so every scene comes
    /// back <c>Readable = false</c> and the lever refuses instead of guessing.
    /// </para>
    /// </summary>
    internal sealed class SceneTextInspection : ISceneInspection
    {
        private const string CameraClassId = "--- !u!20 ";
        private const string ReflectionProbeClassId = "--- !u!215 ";
        private const string DocumentSeparator = "--- !u!";

        /// <summary>
        /// Unity's own resource GUIDs. A reference carrying one of these is something every new
        /// scene gets for free, not something a person chose.
        /// </summary>
        private static readonly string[] BuiltInGuids =
        {
            "0000000000000000f000000000000000",
            "0000000000000000e000000000000000"
        };

        public IReadOnlyList<SceneFacts> EnabledScenes()
        {
            var readable = EditorSettings.serializationMode != SerializationMode.ForceBinary;
            var facts = new List<SceneFacts>();

            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled == false)
                    continue;

                facts.Add(readable
                    ? Parse(scene.path, _TryRead(scene.path))
                    : new SceneFacts(scene.path, false, false, false, false, false, false));
            }

            return facts;
        }

        private static string _TryRead(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Internal for the tests, which feed it scene text rather than scene files.</summary>
        internal static SceneFacts Parse(string path, string text)
        {
            if (string.IsNullOrEmpty(text))
                return new SceneFacts(path, false, false, false, false, false, false);

            var skybox = _Reference(text, "m_SkyboxMaterial:");
            var lighting = _Reference(text, "m_LightingDataAsset:");

            return new SceneFacts(path, true,
                hasSkybox: skybox.present,
                hasLightingData: lighting.present,
                // A project asset means somebody baked lighting. Unity's built-in lighting data,
                // which every new scene carries, points at the built-in resources GUID — removing
                // that is the whole point of the lever, so it must not read as baked lighting.
                hasBakedLightingData: lighting.present && lighting.isProjectAsset,
                hasSkyboxCamera: _HasSkyboxCamera(text),
                hasReflectionProbe: text.Contains(ReflectionProbeClassId),
                hasCustomSkybox: skybox.present && skybox.isProjectAsset);
        }

        private static (bool present, bool isProjectAsset) _Reference(string text, string field)
        {
            var at = text.IndexOf(field, StringComparison.Ordinal);

            if (at < 0)
                return (false, false);

            var end = text.IndexOf('\n', at);
            var line = end < 0 ? text.Substring(at) : text.Substring(at, end - at);

            // "{fileID: 0}" is the null reference every other value is measured against.
            if (line.Contains("fileID: 0}"))
                return (false, false);

            if (line.Contains("guid:") == false)
                return (true, false);

            foreach (var builtIn in BuiltInGuids)
            {
                if (line.Contains(builtIn))
                    return (true, false);
            }

            return (true, true);
        }

        /// <summary>
        /// <c>m_ClearFlags: 1</c> is Skybox, and it is only meaningful inside a Camera document —
        /// the field name is reused elsewhere, so the search is scoped to the camera's own block.
        /// </summary>
        private static bool _HasSkyboxCamera(string text)
        {
            var at = text.IndexOf(CameraClassId, StringComparison.Ordinal);

            while (at >= 0)
            {
                var next = text.IndexOf(DocumentSeparator, at + CameraClassId.Length,
                    StringComparison.Ordinal);
                var block = next < 0 ? text.Substring(at) : text.Substring(at, next - at);

                if (block.Contains("m_ClearFlags: 1"))
                    return true;

                at = next < 0 ? -1 : text.IndexOf(CameraClassId, next, StringComparison.Ordinal);
            }

            return false;
        }
    }
}
