using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Chameleon.EditorTools
{
    public static class WindowsBeta
    {
        private const string Exe = "Chameleon.exe";
        private const string Data = "Chameleon_Data";
        private const string Package = "Chameleon-beta-test-win-x64.zip";

        [MenuItem("Chameleon/Build/Windows x64 (beta test)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new BuildFailedException("Exit Play Mode and wait for any active build to finish.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new BuildFailedException("Install Windows Build Support for this version of Unity.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.FirstOrDefault() != "Assets/_Project/Scenes/BreathGame.unity" ||
                !scenes.Contains("Assets/_Project/Scenes/Camp.unity") ||
                !scenes.Contains("Assets/_Project/Scenes/Minigame_SpaceWar.unity") ||
                scenes.Any(path => !File.Exists(path)))
                throw new BuildFailedException("Check the startup scene and enabled scenes in Build Settings.");

            // Never mix the player with leftovers from an older build or publish a partial ZIP.
            string root = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds");
            string folder = Path.Combine(root, "Win64-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(folder, Exe),
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.StrictMode
            });
            if (report == null || report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new BuildFailedException("Windows x64 build failed. See the Unity log.");

            string archive = Path.Combine(root, Package);
            Pack(folder, archive);
            Debug.Log("[Chameleon] Windows x64 beta ready at " + archive);
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(archive);
        }

        internal static void Pack(string folder, string archive)
        {
            CheckWindows64(Path.Combine(folder, Exe));
            CheckWindows64(Path.Combine(folder, "UnityPlayer.dll"));
            string temp = archive + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                WriteArchive(folder, temp);
                if (File.Exists(archive)) File.Replace(temp, archive, null);
                else File.Move(temp, archive);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static void WriteArchive(string folder, string temp)
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    string path = file.Substring(folder.Length + 1).Replace('\\', '/');
                    if (path.IndexOf("DoNotShip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.IndexOf("DontShipItWithYourGame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) continue;
                    zip.CreateEntryFromFile(file, path, CompressionLevel.Optimal);
                }
            }

            using (var zip = ZipFile.OpenRead(temp))
            {
                bool Has(string path) => zip.GetEntry(path)?.Length > 0;
                bool mono = Has(Data + "/Managed/Assembly-CSharp.dll") &&
                    Has("MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll");
                bool il2cpp = Has("GameAssembly.dll") && Has(Data + "/il2cpp_data/Metadata/global-metadata.dat");
                if (!Has(Exe) || !Has("UnityPlayer.dll") || !Has(Data + "/boot.config") ||
                    (!Has(Data + "/globalgamemanagers") && !Has(Data + "/data.unity3d")) || !(mono || il2cpp))
                    throw new BuildFailedException("Incomplete Unity player. Check the build output in " + folder);
            }
        }

        private static void CheckWindows64(string path)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            if (reader.BaseStream.Length >= 64 && reader.ReadUInt16() == 0x5a4d)
            {
                reader.BaseStream.Position = 0x3c;
                uint pe = reader.ReadUInt32();
                if (pe <= reader.BaseStream.Length - 6)
                {
                    reader.BaseStream.Position = pe;
                    if (reader.ReadUInt32() == 0x4550 && reader.ReadUInt16() == 0x8664) return;
                }
            }
            throw new BuildFailedException("Expected a Windows x64 binary at " + path);
        }
    }
}
