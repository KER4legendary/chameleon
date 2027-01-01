using System;
using System.Collections.Generic;
using System.Linq;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Players;
using Chameleon.Poacher;
using Chameleon.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Cell = Chameleon.Cage.Cage;

namespace Chameleon.EditorTools
{
    internal static class Week2Checks
    {
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static UnityEngine.Object Reference(Component owner, string key)
        {
            if (!owner) throw new InvalidOperationException("Missing component for " + key);
            var value = new SerializedObject(owner).FindProperty(key)?.objectReferenceValue;
            if (!value) throw new InvalidOperationException($"{owner.name} needs {key}.");
            return value;
        }

        private static void CheckGrip(Scene scene, PoacherConfig config)
        {
            var art = All<Camp.WorldEffects>(scene).Single();
            var hand = art.Glove.vertices;
            var sleeve = art.Sleeve.vertices;
            var net = art.HandNet.vertices;
            float tangent = Mathf.Tan(config.FirstPersonFov * .5f * Mathf.Deg2Rad);
            foreach (float aspect in new[] { 4f/3, 16f/9, 21f/9, 32f/9 })
            for (int action = 0; action < 3; action++)
            for (int i = 0; i <= 52; i++)
            {
                var swing = SwingPose.Sample(i * .02f, config.Swing);
                var grip = HunterView.Grip(swing, aspect, action == 1 ? 1 : 0, action == 2 ? 1 : 0,
                    i % 2 == 0 ? .063f : -.075f);
                void Project(Vector3[] vertices, Pose pose, Vector3 scale)
                {
                    foreach (var vertex in vertices)
                    {
                        Vector3 point = pose.position + pose.rotation * Vector3.Scale(vertex, scale);
                        float margin = .08f * tangent * point.z;
                        if (point.z < HunterView.MinimumDepth || (swing.Hit == 0 &&
                            Mathf.Abs(point.x) < margin && Mathf.Abs(point.y) < margin))
                            throw new InvalidOperationException($"Check hunter grip at aspect {aspect}, frame {i}.");
                    }
                }
                var left = new Pose(grip.position + grip.rotation * Vector3.forward * HunterView.GripSpacing, grip.rotation);
                HunterView.Sleeve(grip.position, grip.rotation, 1, out var rightArm, out var rightScale);
                HunterView.Sleeve(left.position, grip.rotation, -1, out var leftArm, out var leftScale);
                Project(sleeve, leftArm, leftScale);
                Project(sleeve, rightArm, rightScale);
                Project(hand, left, Vector3.one);
                Project(net, grip, Vector3.one);
            }
        }

        internal static void Validate(Scene scene, GameObject player, GameObject hunter)
        {
            var cell = All<Cell>(scene).Single();
            var hunterLogic = hunter.GetComponent<PoacherController>();
            var channel = Reference(cell, "_events");
            var config = Reference(hunterLogic, "_config") as PoacherConfig;
            if (!config || !config.Swing || !config.Cage || config.Cage != Reference(cell, "_config") ||
                config.Swing != Reference(hunter.GetComponent<NetSwing>(), "_config") ||
                config != hunter.GetComponent<ChameleonController>().Config ||
                (Vector3.Distance(cell.transform.position, new Vector3(7.5f, 0, 22)) > .1f) ||
                !cell.GetComponent<NetworkObject>() || !cell.Seat || !Reference(cell, "_door") ||
                !hunterLogic.CarryAnchor || !hunter.GetComponent<ChameleonWobble>() ||
                Reference(hunterLogic, "_events") != channel || Reference(All<CaptureHud>(scene).Single(), "_events") != channel)
                throw new InvalidOperationException("Broken capture channel, anchors, poacher or cage config.");

            var humanoid = hunter.GetComponent<PoacherHumanoid>();
            if (!humanoid) throw new InvalidOperationException("Hunter needs a Humanoid mapping.");
            var avatar = humanoid.BuildAvatar();
            try
            {
                if (!avatar || !avatar.isHuman || !avatar.isValid)
                    throw new InvalidOperationException("Invalid hunter Humanoid.");
            }
            finally
            {
                if (avatar) UnityEngine.Object.DestroyImmediate(avatar);
            }

            foreach (var actor in new[] { player, hunter })
            {
                var stride = actor.GetComponent<CharacterStride>();
                var visual = Reference(stride, "_visual") as Transform;
                if (!visual || visual.parent != actor.transform || visual.GetComponentInChildren<CharacterController>())
                    throw new InvalidOperationException("Visual transfer must not move colliders on " + actor.name);
                foreach (string key in new[] { "_head", "_chest", "_elbowL", "_elbowR",
                    "_thighL", "_thighR", "_shinL", "_shinR", "_armL", "_armR", "_footL", "_footR" })
                    if (!((Transform)Reference(stride, key)).IsChildOf(visual))
                        throw new InvalidOperationException("Unbound joint " + key + " on " + actor.name);
                if (!((Transform)Reference(stride, "_elbowL")).Find("arm_L_hand") ||
                    !((Transform)Reference(stride, "_elbowR")).Find("arm_R_hand"))
                    throw new InvalidOperationException("Missing hand anchors on " + actor.name);
                var sole = new SerializedObject(stride).FindProperty("_sole").vector3Value;
                if (sole.x <= 0 || sole.y <= 0 || sole.z <= 0)
                    throw new InvalidOperationException("Missing foot dimensions on " + actor.name);
                var capture = actor.GetComponent<PlayerCapture>();
                if (!capture || !actor.GetComponent<WaterSlow>() || Reference(capture, "_events") != channel ||
                    Reference(capture, "_config") != config)
                    throw new InvalidOperationException("Check capture and water components on " + actor.name);
            }

            CheckGrip(scene, config);
            var masks = All<MaskTarget>(scene);
            var near = masks.Where(m => Vector2.Distance(new Vector2(m.transform.position.x, m.transform.position.z),
                new Vector2(0, 20)) <= 12).ToArray();
            var furnishings = near.Where(m => m.transform.parent && m.transform.parent.name == "Cabin").ToArray();
            if (near.Length < 6 || !near.Any(m => m.name.StartsWith("cover_barrel_")) ||
                !near.Any(m => m.name.StartsWith("cover_bush_")) || All<WaterZone>(scene).Length != 1)
                throw new InvalidOperationException("Camp needs the bush, barrel, cabin surfaces and brook.");
            if (furnishings.Length != 4 || furnishings.Any(m => !m.IsConfigured || !m.GetComponent<BoxCollider>())
                || furnishings.Select(m => m.SkinMaterial).Distinct().Count() != 4)
                throw new InvalidOperationException("Check the blanket, stove, stool and trunk camouflage materials.");
            var transforms = All<Transform>(scene);
            if (!Application.isPlaying)
            {
                Physics.SyncTransforms();
                var rug = transforms.Single(t => t.name == "Woven trail rug");
                var start = rug.position + player.GetComponent<CharacterController>().center;
                var aim = player.GetComponent<CamouflageAim>().Config;
                foreach (var target in furnishings)
                {
                    var surface = target.GetComponent<BoxCollider>();
                    var ray = (surface.bounds.center - start).normalized;
                    if (!scene.GetPhysicsScene().Raycast(start, ray, out var hit, aim.AimDistance,
                        aim.AimMask, QueryTriggerInteraction.Ignore) || hit.collider != surface)
                        throw new InvalidOperationException("Cannot reach " + target.name + " from the rug.");
                }
            }
            if (transforms.Single(t => t.name == "Patrol").childCount != 21 ||
                transforms.Single(t => t.name == "Passages").childCount != 5)
                throw new InvalidOperationException("Check patrol or crossing markers.");
        }

        [MenuItem("Chameleon/Camp/Check live capture")]
        public static void CheckLive()
        {
            if (!Application.isPlaying || !NetworkManager.Singleton || !NetworkManager.Singleton.IsConnectedClient)
                throw new InvalidOperationException("Run Camp and join or host a game first.");
            var players = UnityEngine.Object.FindObjectsByType<PlayerCapture>(FindObjectsSortMode.None)
                .Where(p => p.IsSpawned && p.NetworkObject.IsPlayerObject).ToArray();
            var selected = players.SingleOrDefault(p => p.Role == PlayerRole.Poacher);
            if (!selected) throw new InvalidOperationException("Start a multiplayer round first.");
            var hunter = selected.GetComponent<PoacherController>();
            var cell = UnityEngine.Object.FindObjectsByType<Cell>(FindObjectsSortMode.None).Single(c => c.IsSpawned);
            if (!hunter || !selected.IsFree)
                throw new InvalidOperationException("Missing or invalid hunter.");

            var roster = cell.GetComponent<LobbySync>().State;
            if (roster.Phase != LobbyPhase.Playing || selected.OwnerClientId != roster.Hunter ||
                players.Length != roster.Count || players.Any(p => roster.Index(p.OwnerClientId) < 0) ||
                players.Select(p => p.OwnerClientId).Distinct().Count() != players.Length)
                throw new InvalidOperationException("Players or hunter do not match the lobby roster.");

            ulong carried = LobbyState.Nobody;
            int caged = 0;
            if (UnityEngine.Object.FindObjectsByType<PlayerCapture>(FindObjectsSortMode.None)
                .Any(p => p.IsSpawned && !p.NetworkObject.IsPlayerObject))
                throw new InvalidOperationException("Unexpected non-player avatar in multiplayer.");
            foreach (var actor in players.Where(p => p != selected))
            {
                var mask = actor.GetComponent<ChameleonCamouflage>();
                if (actor.Role != PlayerRole.Chameleon ||
                    actor.GetComponent<CharacterController>().enabled != (actor.IsFree && mask && !mask.Immobilized))
                    throw new InvalidOperationException($"Role or motor mismatch for {actor.ActorId}.");
                if (!mask || mask.TargetId != 0 || (actor.BlocksMask && mask.State != CamoState.Normal))
                    throw new InvalidOperationException($"Mask mismatch for {actor.ActorId}.");
                if (actor.IsFree) continue;
                bool inCell = actor.State == PlayerCaptureState.Caged;
                var anchor = inCell ? cell.Anchor(actor.ActorId) : hunter.CarryAnchor;
                if ((inCell ? cell.Slot(actor.ActorId) < 0 : carried != LobbyState.Nobody) || Vector3.Distance(actor.transform.position, anchor.position) > .05f)
                    throw new InvalidOperationException($"Bad anchor or duplicate occupant for {actor.ActorId}.");
                if (inCell) ++caged;
                else carried = actor.ActorId;
            }

            var camera = UnityEngine.Object.FindObjectsByType<ChameleonOrbitCamera>(FindObjectsSortMode.None).Single();
            if (carried != hunter.CarriedClientId || caged != cell.Count ||
                camera.Target != players.Single(p => p.IsOwner).GetComponent<ChameleonController>())
                throw new InvalidOperationException("Mismatched occupant, carried player or local camera.");
            Debug.Log($"[Camp] {players.Length} players, carried ID {carried}, caged count {caged}. Camera and masks OK.");
        }

        [MenuItem("Chameleon/Camp/Check walkable routes")]
        public static void CheckRoutes()
        {
            if (Application.isPlaying || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open only Camp in Edit Mode.");
            CampSceneTools.Validate();
            var scene = SceneManager.GetActiveScene();
            var roots = All<Transform>(scene);
            var sources = new List<NavMeshBuildSource>();
            var bounds = new Bounds(Vector3.zero, new Vector3(104, 46, 104));
            UnityEngine.AI.NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders,
                0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(source => source.component is Collider c && c.isTrigger);
            if (NavMesh.GetSettingsCount() == 0) throw new InvalidOperationException("Missing NavMesh agent.");
            // Rotate the temporary navigation source only. Never edit the authored door.
            var hinge = roots.Single(t => t.name == "Cabin Door");
            for (int i = 0; i < sources.Count; ++i)
            {
                var source = sources[i];
                if (!source.component || source.component.transform != hinge) continue;
                source.transform = Matrix4x4.TRS(hinge.position, Quaternion.Euler(0, -90, 0), Vector3.one) *
                    Matrix4x4.Translate(-hinge.position) * source.transform;
                sources[i] = source;
            }
            var manager = All<NetworkManager>(scene).Single();
            var director = All<Camp.CampDirector>(scene).Single();
            var hunter = (NetworkObject)Reference(director, "_poacherPrefab");
            CheckRoleRoutes(scene, roots, sources, bounds, manager.NetworkConfig.PlayerPrefab.GetComponent<CharacterController>());
            CheckRoleRoutes(scene, roots, sources, bounds, hunter.GetComponent<CharacterController>());
        }

        private static void CheckRoleRoutes(Scene scene, Transform[] roots, List<NavMeshBuildSource> sources, Bounds bounds,
            CharacterController motor)
        {
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = motor.radius;
            settings.agentHeight = motor.height;
            settings.agentClimb = motor.stepOffset;
            settings.agentSlope = motor.slopeLimit;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .08f;
            var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (!data) throw new InvalidOperationException("Could not build the temporary NavMesh.");
            var instance = NavMesh.AddNavMeshData(data);
            try
            {
                if (!instance.valid) throw new InvalidOperationException("Invalid NavMesh.");
                var camp = Sample(new Vector3(0, 0, 20));
                CheckPath(Sample(roots.Single(t => t.name == "Woven trail rug").position, .4f), camp, "Open cabin");
                foreach (Transform spawn in roots.Single(t => t.name == "Spawns"))
                    CheckPath(Sample(spawn.position), camp, spawn.name);
                CheckPath(Sample(new Vector3(7, 0, 19.35f)), camp, "Cage south");
                CheckPath(Sample(new Vector3(10.2f, 0, 22)), camp, "Cage east");
                CheckPath(Sample(new Vector3(7.5f, 0, 25)), camp, "Cage north");
                CheckPath(Sample(new Vector3(4.6f, 0, 22)), camp, "Cage west");
                foreach (Transform spot in roots.Single(t => t.name == "Evidence spots"))
                    CheckPath(Sample(spot.position - spot.forward * 1.5f, .5f), camp, spot.name);
                // Sample both sides close to the rail. A path across the passes alone can miss trapped players.
                var physics = scene.GetPhysicsScene();
                foreach (var rail in roots.Where(t => t.name.StartsWith("Ravine_")))
                foreach (int side in new[] { -1, 1 })
                {
                    var probe = rail.position + rail.forward * side + Vector3.up * bounds.extents.y;
                    if (!physics.Raycast(probe, Vector3.down, out var hit, bounds.size.y,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        throw new InvalidOperationException("Missing bank at " + rail.name);
                    CheckPath(Sample(hit.point, .5f), camp, rail.name);
                }
                foreach (Transform marker in roots.Single(t => t.name == "Passages"))
                {
                    Vector3 delta = marker.forward * 3f;
                    Vector3 a = Sample(marker.position - delta), b = Sample(marker.position + delta);
                    float length = CheckPath(a, b, marker.name);
                    if (length > 9) throw new InvalidOperationException("Detour at " + marker.name);
                }
                var landmarks = roots.Single(t => t.name == "Landmarks");
                foreach (Transform site in landmarks)
                {
                    if (site.name == "Ramp") continue;
                    Vector3 approach = site.position;
                    if (site.name == "Lookout") approach += Vector3.back * 6.7f;
                    CheckPath(Sample(approach), camp, site.name);
                }
                var mine = landmarks.Find("Mine").position;
                if (CheckPath(Sample(mine + Vector3.back * 5, 1.5f),
                    Sample(mine + Vector3.forward * 5, 1.5f), "Mine tunnel") > 13)
                    throw new InvalidOperationException("Mine passage is blocked.");
                Vector3 deck = landmarks.Find("Lookout").position;
                if (CheckPath(Sample(deck + Vector3.back * 6.7f),
                    Sample(deck + new Vector3(0,3,-1)), "Lookout ramp") > 9)
                    throw new InvalidOperationException("Check the treehouse stairs.");
                var trail = roots.Single(t => t.name == "PondTrail").Cast<Transform>().ToArray();
                float trailLength = 0;
                for (int i = 1; i < trail.Length; ++i)
                    trailLength += CheckPath(Sample(trail[i-1].position), Sample(trail[i].position), trail[i].name);
                Debug.Log($"[Camp] Pond trail length {trailLength:0.0} m.");
                Debug.Log($"[Camp] {motor.name} NavMesh connected the starts, cage, evidence spots, bridge, fords, ravine banks and passes.");
            }
            finally
            {
                if (instance.valid) instance.Remove();
                UnityEngine.Object.DestroyImmediate(data);
            }
        }

        private static Vector3 Sample(Vector3 p, float radius = 1.25f)
        {
            if (NavMesh.SamplePosition(p, out var hit, radius, NavMesh.AllAreas)) return hit.position;
            throw new InvalidOperationException("No walkable ground near " + p);
        }

        private static float CheckPath(Vector3 a, Vector3 b, string name)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                throw new InvalidOperationException("Unreachable marker " + name);
            Vector3[] corners = path.corners;
            float length = 0;
            for (int i = 1; i < corners.Length; ++i) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }
    }
}
