using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// Finds 3D physics components in the project's scenes and prefabs by reading them as text, the
    /// way <see cref="SceneTextInspection"/> does. Every scene and prefab under <c>Assets/</c> is
    /// scanned, not only the build scenes, because a scene that Addressables loads is not a build
    /// scene and would be missed.
    /// </summary>
    internal static class PhysicsUseScan
    {
        /// <summary>Unity's class ids for the 3D physics components, as they appear in a YAML document header.</summary>
        private static readonly (int ClassId, string Name)[] Components =
        {
            (54, "Rigidbody"), (64, "MeshCollider"), (65, "BoxCollider"), (135, "SphereCollider"),
            (136, "CapsuleCollider"), (143, "CharacterController"), (146, "WheelCollider"),
            (154, "TerrainCollider"), (59, "HingeJoint"), (138, "FixedJoint"), (145, "SpringJoint"),
            (144, "CharacterJoint"), (153, "ConfigurableJoint"), (75, "ConstantForce"),
            (183, "Cloth"), (171, "ArticulationBody")
        };

        /// <summary>"path: Component" for every use found, or a single entry when the project cannot be read as text.</summary>
        public static IReadOnlyList<string> FindUses()
        {
            if (EditorSettings.serializationMode == SerializationMode.ForceBinary)
                return new[] { "assets are serialized as binary, so they cannot be scanned" };

            var files = Directory.EnumerateFiles("Assets", "*.unity", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles("Assets", "*.prefab", SearchOption.AllDirectories));

            return files
                .SelectMany(path => Parse(path, File.ReadAllText(path)))
                .ToList();
        }

        /// <summary>Internal for the tests, which feed it text rather than files.</summary>
        internal static IEnumerable<string> Parse(string path, string text)
        {
            foreach (var (classId, name) in Components)
            {
                if (text.IndexOf($"--- !u!{classId} &", StringComparison.Ordinal) >= 0)
                    yield return $"{path.Replace('\\', '/')}: {name}";
            }
        }
    }
}
