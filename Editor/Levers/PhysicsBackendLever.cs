using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// L10 — the 3D physics backend, set to none, for a project that has no 3D physics.
    /// <para>
    /// Unity links PhysX into every player whose physics backend is PhysX, which is the default, and
    /// the engine initializes a PhysX scene at startup whether or not anything collides. Setting
    /// the backend to none lets the engine-code stripper drop PhysX. On the reference 2D project
    /// (6000.6.2f1) that was −500,653 B of the build, −7.6 %, with all three demos still playing.
    /// </para>
    /// <para>
    /// Opt-in, because its failure is silent: in a project that does use 3D physics, rigidbodies stop
    /// moving and raycasts hit nothing, and the build succeeds. The lever refuses when any scene or
    /// prefab under <c>Assets/</c> carries a 3D physics component. Script-only use, such as
    /// <c>Physics.Raycast</c> against colliders created at runtime, is not visible to that scan.
    /// </para>
    /// </summary>
    public sealed class PhysicsBackendLever : IWebSlimLever
    {
        /// <summary>The backend id Unity uses for "no physics SDK". The player logs it as the fallback backend.</summary>
        internal const long NoneBackendId = 0xDECAFBAD;

        /// <summary>PhysX, Unity's default backend.</summary>
        internal const long PhysXBackendId = 0xF2B8EA05;

        private readonly Func<IReadOnlyList<string>> _findUses;
        private readonly IPhysicsBackend _backend;

        public PhysicsBackendLever() : this(PhysicsUseScan.FindUses, new DynamicsManagerBackend())
        {
        }

        internal PhysicsBackendLever(Func<IReadOnlyList<string>> findUses, IPhysicsBackend backend)
        {
            _findUses = findUses ?? throw new ArgumentNullException(nameof(findUses));
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        public string Id => "L10";

        public string Title => "3D physics backend off";

        public int Order => 60;

        public bool IsSupported(WebSlimContext context) =>
            context.Target == BuildTarget.WebGL && context.IsDevelopmentBuild == false;

        /// <summary>Empty: PhysX is engine code, not an asset, so the guard cannot see it. Verified by wasm size.</summary>
        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context) =>
            Enumerable.Empty<DenyListEntry>();

        public LeverOutcome Apply(WebSlimContext context)
        {
            if (context.Settings.Disable3dPhysics == false)
            {
                context.Log.Verbose("L10: off. Set disable3dPhysics once the project is known to use " +
                    "no 3D physics.");
                return LeverOutcome.SkippedByConfig;
            }

            var uses = _findUses();

            if (uses.Count > 0)
            {
                var example = string.Join("; ", uses.Take(3));

                // The backend is a persisted project setting, so a component added after an earlier
                // build turned it off does not bring PhysX back. That case must be loud.
                if (_backend.Current == NoneBackendId)
                    context.Log.Error($"L10: 3D physics is used in {uses.Count} place(s), for example " +
                        $"{example}, but the physics backend is none, so none of it works in the " +
                        "player. Set Project Settings > Physics > GameObject SDK back to PhysX.");
                else
                    context.Log.Warn($"L10 skipped: 3D physics is used in {uses.Count} place(s), for " +
                        $"example {example}. Turning the backend off would stop it working with no error.");

                return LeverOutcome.SkippedByPrecondition;
            }

            var was = _backend.Current;

            if (was == NoneBackendId)
            {
                context.Log.Verbose("L10: the 3D physics backend is already none.");
                return LeverOutcome.NothingToDo;
            }

            _backend.Current = NoneBackendId;
            context.Log.Info($"L10: 3D physics backend set to none (was 0x{was:X8}). No scene or prefab " +
                "under Assets/ carries a 3D physics component.");

            return LeverOutcome.Applied;
        }
    }

    /// <summary>The physics backend setting. A seam, so the tests do not write the project's DynamicsManager.</summary>
    internal interface IPhysicsBackend
    {
        long Current { get; set; }
    }

    /// <summary><c>m_CurrentBackendId</c> in <c>ProjectSettings/DynamicsManager.asset</c>, which the Physics settings page writes.</summary>
    internal sealed class DynamicsManagerBackend : IPhysicsBackend
    {
        private const string AssetPath = "ProjectSettings/DynamicsManager.asset";
        private const string PropertyName = "m_CurrentBackendId";

        public long Current
        {
            get => _Property(out _).longValue;
            set
            {
                var property = _Property(out var settings);
                property.longValue = value;
                settings.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        private static SerializedProperty _Property(out SerializedObject settings)
        {
            settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(AssetPath).First());

            return settings.FindProperty(PropertyName) ?? throw new InvalidOperationException(
                $"'{AssetPath}' has no '{PropertyName}'. This editor stores the physics backend " +
                "somewhere else, so L10 cannot set it.");
        }
    }
}
