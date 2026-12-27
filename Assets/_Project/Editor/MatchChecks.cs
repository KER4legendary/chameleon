using System;
using System.Collections;
using System.IO;
using System.Linq;
using Chameleon.Camp;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Minigames;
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
            Links(world, "_sites", 8);
            Links(world, "_fixtures", 6);
            Links(world, "_hands", 2);
            Links(world, "_lights", 2);
            Links(effects, "_bits", 10);
            Links(effects, "_sounds", 19);
            Link<Material>(effects, "_paint");
            var book = Link<PropBook>(world, "_book");
            var targets = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MaskTarget>(true)).ToArray();
            if (book.Classes.Length != Enum.GetValues(typeof(PropClass)).Length ||
                book.Classes.Any(c => c.Minimum <= 0 || c.Maximum < c.Minimum || c.Speed <= 0 || c.Moving <= 0 || c.Resting <= 0) ||
                book.Rules.Any(r => (uint)r.Category >= book.Classes.Length || !Enum.IsDefined(typeof(Tell), r.Reaction) ||
                    !Enum.IsDefined(typeof(Trick), r.Ability) || (r.Ability != Trick.None &&
                    (string.IsNullOrEmpty(r.Hint) || r.Cooldown <= 0 || r.Duration <= 0))) ||
                book.Rules.Select(r => r.Ability).Distinct().Count() != Enum.GetValues(typeof(Trick)).Length)
                throw new InvalidOperationException("Invalid prop balance or ability.");
            foreach (var target in targets)
            {
                int index = Field(target, "_rule").intValue;
                if ((uint)index >= book.Rules.Length || book.Rules[index].Name != target.DisplayName)
                    throw new InvalidOperationException("PropBook label mismatch at " + target.name);
            }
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
                    if (!item || !item.GetComponent<Collider>().isTrigger || !shuffled.Add(item) ||
                        normals.GetArrayElementAtIndex(j).vector3Value.normalized.y < .9f)
                        throw new InvalidOperationException("Duplicate, solid or unsafe round prop.");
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
            if (!config.Boss || config.Questions.Length != 3 || config.Answers.Length != 3 || config.Codes.Length != 3 ||
                config.Codes.Distinct().Count() != 3 || config.Codes.Any(s => s.Length != 4 || !s.All(char.IsDigit)) ||
                config.ArrestSeconds >= config.BaitSeconds || config.Boss.InputTimeout <= config.Boss.InputInterval)
                throw new InvalidOperationException("Check boss, clue pairs, arrest or pilot timing.");
            foreach (string key in new[] { "_safe", "_clue", "_fridge", "_van", "_mail", "_zone", "_lure" })
                Link<Transform>(root, key);
            var spots = Field(root, "_evidenceSpots");
            if (spots.arraySize < 3)
                throw new InvalidOperationException("Need at least three spots to move both items each round.");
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
            Links(root, "_food", 3);
            Links(audio, "_cues", Enum.GetValues(typeof(CampCue)).Length);
            foreach (string key in new[] { "_step", "_twitch", "_music" }) Link<AudioClip>(audio, key);
            Link<FlightFeed>(client, "_flight");
            Link<Mesh>(client, "_recorder");
            Link<Material>(client, "_paint");
            Link<Camera>(client, "_camera");
            if (Link<CaptureEvents>(cell, "_events") != Link<CaptureEvents>(root, "_events") ||
                Link<RoundFeed>(client, "_feed") != Link<RoundFeed>(root.GetComponent<RoundHud>(), "_feed"))
                throw new InvalidOperationException("Round event channels differ.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => Path.GetFileNameWithoutExtension(s.path)).ToArray();
            if (scenes.FirstOrDefault() != "BreathGame" || !scenes.Contains("Camp") || !scenes.Contains(Field(client, "_flightScene").stringValue) ||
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
            var image = new Texture2D(206, 50, TextureFormat.RGB24, false);
            try
            {
                image.ReadPixels(new Rect(Screen.width-222, Screen.height-66, 206, 50), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Logs/Camp");
                string path = $"Logs/Camp/Calmness-{hud.Percent}.png";
                File.WriteAllBytes(path, image.EncodeToPNG());
                int light = 0;
                for (int y=18; y<45; ++y)
                for (int x=9; x<198; ++x)
                    if (image.GetPixel(x,y).grayscale > .68f) light++;
                if (light < 20) throw new InvalidOperationException("Missing HUD text in " + path);
                var meter = hud.GetComponent<ChameleonCalmness>();
                if (hud.Percent >= 5)
                {
                    Color pixel = image.GetPixel(13, 11);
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
