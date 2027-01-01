using System;
using System.Collections;
using System.IO;
using System.Linq;
using Chameleon.Camp;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cell = Chameleon.Cage.Cage;

namespace Chameleon.EditorTools
{
    internal static class MatchChecks
    {
        private static SerializedProperty Field(Component owner, string key)
        {
            if (!owner) throw new InvalidOperationException("Missing component for " + key);
            return new SerializedObject(owner).FindProperty(key);
        }

        private static T Link<T>(Component owner, string key) where T : UnityEngine.Object
        {
            T obj = Field(owner, key).objectReferenceValue as T;
            if (!obj) throw new InvalidOperationException(owner.name + " missing " + key);
            return obj;
        }

        private static void Links(Component owner, string key, int count)
        {
            var list = Field(owner, key);
            if (list.arraySize != count || Enumerable.Range(0,count).Any(i => !list.GetArrayElementAtIndex(i).objectReferenceValue))
                throw new InvalidOperationException("Check " + owner.name + "." + key);
        }

        private static void CheckWorld(RoundDirector root, Scene scene)
        {
            var world = root.GetComponent<CampWorld>();
            var effects = root.GetComponent<WorldEffects>();
            foreach (string field in new[] { "_photoBody", "_flash", "_glove", "_sleeve", "_handNet" })
                Link<Mesh>(effects, field);
            Links(world, "_sites", 8);
            Links(world, "_fixtures", 6);
            Links(world, "_hands", 2);
            Links(world, "_lights", 2);
            Links(effects, "_bits", 10);
            Link<Material>(effects, "_paint");
            var targets = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MaskTarget>(true)).ToArray();
            if (targets.Length != 298 || targets.Select(t => t.DisplayName).Distinct().Count() != 85 ||
                targets.Select(t => t.TargetId).Distinct().Count() != targets.Length || targets.Any(t => !t.IsConfigured))
                throw new InvalidOperationException("Invalid scenery labels, materials or IDs.");
            var groups = Field(world, "_groups");
            var shuffled = new System.Collections.Generic.HashSet<MaskTarget>();
            for (int i = 0; i < groups.arraySize; i++)
            {
                var group = groups.GetArrayElementAtIndex(i);
                var items = group.FindPropertyRelative("Items");
                var normals = group.FindPropertyRelative("Normals");
                if (items.arraySize < 2 || items.arraySize != normals.arraySize)
                    throw new InvalidOperationException("Check prop slots and ground normals.");
                for (int j = 0; j < items.arraySize; j++)
                {
                    var item = items.GetArrayElementAtIndex(j).objectReferenceValue as MaskTarget;
                    if (!item || !item.TryGetComponent<Collider>(out var shape) || !shape.enabled || !shuffled.Add(item) ||
                        normals.GetArrayElementAtIndex(j).vector3Value.normalized.y < .9f)
                        throw new InvalidOperationException("Duplicate, missing or unsafe round prop.");
                    if (shape.isTrigger && (item.name.StartsWith("Prop Crate ") || item.name.StartsWith("Prop Drum ") ||
                        item.name.StartsWith("Prop Chair ") || item.name.StartsWith("Prop Cart ")))
                        throw new InvalidOperationException("Walk-through obstacle " + item.name);
                }
            }
            if (targets.Length - groups.arraySize < 250 || targets.Length > 300 || shuffled.Count < targets.Length / 4)
                throw new InvalidOperationException("Check available and shuffled prop counts.");
        }

        internal static void Validate(Scene scene)
        {
            var root = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RoundDirector>(true)).Single();
            CheckWorld(root, scene);
            var cell = root.GetComponent<Cell>();
            var client = root.GetComponent<RoundClient>();
            var audio = root.GetComponent<CampSound>();
            var config = Link<RoundConfig>(root, "_config");
            if (config.Questions.Length != 3 || config.Answers.Length != 3 || config.Codes.Length != 3 ||
                config.Codes.Distinct().Count() != 3 || config.Codes.Any(s => s.Length != 4 || !s.All(char.IsDigit)) ||
                config.Goal <= 0 || config.Reach <= 0)
                throw new InvalidOperationException("Check clue pairs and call requirements.");
            foreach (string key in new[] { "_safe", "_clue", "_van", "_phone" })
                Link<Transform>(root, key);
            var spots = Field(root, "_evidenceSpots");
            if (spots.arraySize < 4)
                throw new InvalidOperationException("Need at least four spots to move all three items each round.");
            var shelter = Link<MaskTarget>(client, "_tutorialShelter");
            var surface = shelter.GetComponent<Collider>();
            if (!shelter.IsConfigured || !shelter.enabled || !shelter.gameObject.activeInHierarchy ||
                !surface || !surface.enabled || surface.isTrigger || surface.attachedRigidbody ||
                !surface.GetComponent<MeshRenderer>() || config.TutorialClueSpot < 0 ||
                config.TutorialSafeSpot < 0 || config.TutorialClueSpot >= spots.arraySize ||
                config.TutorialSafeSpot >= spots.arraySize || config.TutorialSafeSpot == config.TutorialClueSpot ||
                config.TutorialWalkMeters <= 0 || config.TutorialRunMeters <= 0)
                throw new InvalidOperationException("Check tutorial surface, evidence spots and movement distances.");
            var markers = Enumerable.Range(0, spots.arraySize)
                .Select(i => spots.GetArrayElementAtIndex(i).objectReferenceValue as Transform).ToArray();
            if (markers.Any(t => !t)) throw new InvalidOperationException("Missing evidence spot.");
            for (int i = 0; i < markers.Length; ++i)
            for (int j = 0; j < i; ++j)
                if (Vector3.Distance(markers[i].position, markers[j].position) <= 2 * config.ReadDistance)
                    throw new InvalidOperationException($"Overlapping reading areas at {markers[i].name} and {markers[j].name}.");
            Links(cell, "_extraSeats", Chameleon.Cage.Prisoners.Capacity - 1);
            if (Field(cell, "_returns").arraySize < 32 || Field(cell, "_traps").arraySize != 7)
                throw new InvalidOperationException("Missing release sites or traps.");
            Links(audio, "_cues", Enum.GetValues(typeof(CampCue)).Length);
            Links(audio, "_steps", 4);
            foreach (string key in new[] { "_jump", "_landing", "_netSwipe", "_splash", "_twitch", "_music", "_birds", "_fire", "_water" })
                Link<AudioClip>(audio, key);
            Link<Transform>(audio, "_campfire");
            Link<Transform>(audio, "_mine");
            Link<Camera>(client, "_camera");
            if (Link<CaptureEvents>(cell, "_events") != Link<CaptureEvents>(root, "_events") ||
                Link<RoundFeed>(client, "_feed") != Link<RoundFeed>(root.GetComponent<RoundHud>(), "_feed"))
                throw new InvalidOperationException("Round event channels differ.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => Path.GetFileNameWithoutExtension(s.path)).ToArray();
            if (scenes.FirstOrDefault() != "BreathGame" || !scenes.Contains("Camp") || scenes.Contains("Minigame_SpaceWar") ||
                !scenes.Contains("Glade")) throw new InvalidOperationException("Match scenes missing in build settings.");
        }

        [MenuItem("Chameleon/Camp/Capture calmness HUD")]
        private static void CheckHud()
        {
            if (!Application.isPlaying || Application.isBatchMode)
                throw new InvalidOperationException("Use Play Mode with the Game view visible.");
            var hud = UnityEngine.Object.FindObjectsByType<CalmnessHud>(FindObjectsSortMode.None)
                .SingleOrDefault(h => h.ShouldDraw);
            if (!hud) throw new InvalidOperationException("Join as a chameleon or start solo practice.");
            hud.StartCoroutine(CheckPixels(hud));
        }

        private static IEnumerator CheckPixels(CalmnessHud hud)
        {
            yield return new WaitForEndOfFrame();
            if (!hud || Screen.width < 260 || Screen.height < 100) yield break;
            float scale = BreathStyle.HudScale(Screen.width, Screen.height, MenuPreferences.HudSize);
            var panel = CalmnessHud.Panel(Screen.width / scale);
            var track = CalmnessHud.Track(panel);
            int width = Mathf.RoundToInt(panel.width * scale), height = Mathf.RoundToInt(panel.height * scale);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                image.ReadPixels(new Rect(Mathf.Round(panel.x * scale), Screen.height - Mathf.Round(panel.yMax * scale),
                    width, height), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Logs/Camp");
                string path = $"Logs/Camp/Calmness-{hud.Percent}.png";
                File.WriteAllBytes(path, image.EncodeToPNG());
                int ink = 0;
                for (int y = Mathf.RoundToInt(height * .47f); y < height; ++y)
                for (int x = Mathf.RoundToInt(width * .12f); x < width; ++x)
                    if (image.GetPixel(x,y).grayscale < .35f) ink++;
                if (ink < 20) throw new InvalidOperationException("Missing HUD text in " + path);
                var meter = hud.GetComponent<ChameleonCalmness>();
                if (hud.Percent >= 5)
                {
                    Color pixel = image.GetPixel(Mathf.RoundToInt((track.x - panel.x + 5) * scale),
                        Mathf.RoundToInt((panel.yMax - track.center.y) * scale));
                    var expected = CalmnessHud.FillColor(meter.Calmness, meter.Config);
                    if (Mathf.Min(Difference(pixel, expected), Difference(pixel, expected.gamma),
                        Difference(pixel, expected.linear)) > .2f)
                        throw new InvalidOperationException("Unexpected track color in " + path);
                }
                Debug.Log("[Camp] Inspect text and fill in " + Path.GetFullPath(path));
            }
            finally { UnityEngine.Object.Destroy(image); }
        }

        private static float Difference(Color a, Color b) =>
            Mathf.Max(Mathf.Abs(a.r-b.r), Mathf.Abs(a.g-b.g), Mathf.Abs(a.b-b.b));
    }
}
