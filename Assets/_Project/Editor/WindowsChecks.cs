using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using Chameleon.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace Chameleon.EditorTools
{
    public static class WindowsChecks
    {
        private const string Deadline = "BreathGame.Practice.Deadline";
        private const string CheckPath = "Builds/Check/BreathGame.exe";
        private const string ReleasePath = "Builds/Windows/BreathGame.exe";
        private const string ArchivePath = "Builds/BreathGame-Windows-x64.zip";

        private static string[] Scenes()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var names = scenes.Select(s => Path.GetFileNameWithoutExtension(s)).ToArray();
            if (names.FirstOrDefault() != "BreathGame")
                throw new InvalidOperationException("BreathGame must be the first enabled scene");
            foreach (var scene in new[] { "Camp", "Minigame_SpaceWar" })
                if (!names.Contains(scene))
                    throw new InvalidOperationException("Missing enabled scene: " + scene);
            return scenes;
        }

        // Run in a separate editor process without -quit. SessionState survives Play Mode reload.
        public static void Practice()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use Windows-Check.cmd");
            string[] scenes = Scenes();
            EditorSceneManager.OpenScene(scenes.Single(s => Path.GetFileNameWithoutExtension(s) == "Camp"));
            CampSceneTools.Validate();
            EditorSceneManager.OpenScene(scenes[0]);
            SessionState.SetFloat(Deadline, (float)EditorApplication.timeSinceStartup + 150);
            Watch();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            if (!Application.isBatchMode || SessionState.GetFloat(Deadline, 0) <= 0) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            bool expired = EditorApplication.timeSinceStartup > SessionState.GetFloat(Deadline, 0);
            if (!expired && (!EditorApplication.isPlaying || MatchSmoke.Result == 0)) return;
            SessionState.EraseFloat(Deadline);
            EditorApplication.update -= Tick;
            if (expired) Debug.LogError("BreathGame practice timed out");
            if (expired || MatchSmoke.Result != 1) { EditorApplication.Exit(1); return; }
            try { Week1InputCheck.VerifyActions(); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }

        private static void Build(bool check)
        {
            string path = check ? CheckPath : ReleasePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = check ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = check ? new[] { "BREATHGAME_CHECK" } : Array.Empty<string>()
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Windows build failed: {report.summary.result}");
            var folder = Path.GetDirectoryName(path);
            foreach (string file in new[] { path, Path.Combine(folder, "UnityPlayer.dll") })
                if (!File.Exists(file) || new FileInfo(file).Length == 0)
                    throw new InvalidOperationException("Missing or empty player file: " + file);
            var data = Path.Combine(folder, "BreathGame_Data");
            if (!Directory.Exists(data) || !Directory.EnumerateFiles(data).Any())
                throw new InvalidOperationException("Missing player data: " + data);
        }

        // Unity also writes debugging and backup folders beside the EXE. Leave those out.
        private static IEnumerable<string> PlayerFiles(string folder)
        {
            yield return Path.GetFullPath(ReleasePath);
            string crashHandler = Path.Combine(folder, "UnityCrashHandler64.exe");
            if (File.Exists(crashHandler)) yield return crashHandler;
            foreach (string file in Directory.EnumerateFiles(folder, "*.dll"))
                yield return file;
            foreach (string name in new[] { "BreathGame_Data", "MonoBleedingEdge", "D3D12" })
            {
                string path = Path.Combine(folder, name);
                if (!Directory.Exists(path)) continue;
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    yield return file;
            }
        }

        public static void BuildRelease()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use Windows-Release.cmd");
            Build(false);
            string folder = Path.GetDirectoryName(Path.GetFullPath(ReleasePath));
            string temporary = ArchivePath + ".tmp";
            try
            {
                using (var stream = File.Create(temporary))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (string file in PlayerFiles(folder))
                    {
                        string name = file.Substring(folder.Length + 1).Replace('\\', '/');
                        using var input = File.OpenRead(file);
                        using var output = zip.CreateEntry(name).Open();
                        input.CopyTo(output);
                    }
                }
                if (File.Exists(ArchivePath)) File.Replace(temporary, ArchivePath, null);
                else File.Move(temporary, ArchivePath);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            Debug.Log("[BreathGame] Windows release ready: " + ArchivePath);
        }

        private static Process Start(string role, string log) => Process.Start(new ProcessStartInfo
        {
            FileName = Path.GetFullPath(CheckPath),
            Arguments = $"-screen-fullscreen 0 -screen-width 1024 -screen-height 720 -breathCheck {role} -logFile \"{log}\"",
            UseShellExecute = false
        });

        private static bool Logged(string path, string marker)
        {
            if (!File.Exists(path)) return false;
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd().Contains("[MatchSmoke] " + marker);
            }
            catch (IOException) { return false; } // Player may still be opening its log.
        }

        private static void Verify(Process player, string log)
        {
            if (!player.WaitForExit(120000) || player.ExitCode != 0 || !Logged(log, "PASS"))
                throw new InvalidOperationException("Player check failed. See " + log);
        }

        public static void BuildAndCheck()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use Windows-Check.cmd");
            Build(true);
            var logs = Directory.CreateDirectory(Path.Combine("Logs", "Match", DateTime.Now.ToString("yyyyMMdd-HHmmss")));
            string hostLog = Path.Combine(logs.FullName, "Host.log");
            string guestLog = Path.Combine(logs.FullName, "Guest.log");
            Debug.Log("Local check logs in " + logs.FullName);
            using (var host = Start("host", hostLog))
            {
                var until = DateTime.UtcNow.AddSeconds(60);
                while (!Logged(hostLog, "LISTENING"))
                {
                    if (host.HasExited || DateTime.UtcNow >= until)
                        throw new InvalidOperationException("Host did not start. See " + hostLog);
                    Thread.Sleep(200);
                }
                using (var guest = Start("guest", guestLog)) Verify(guest, guestLog);
                Verify(host, hostLog);
            }
            BuildRelease();
        }
    }
}
