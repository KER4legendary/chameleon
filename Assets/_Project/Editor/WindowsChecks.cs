using System;
using System.IO;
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

        private static string[] Scenes() => EditorBuildSettings.scenes.Where(s => s.enabled)
            .Select(s => s.path).ToArray();

        // Run in a separate editor process without -quit. SessionState survives Play Mode reload.
        public static void Practice()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use Windows-Check.cmd");
            string[] scenes = Scenes();
            if (Path.GetFileNameWithoutExtension(scenes.First()) != "BreathGame")
                throw new InvalidOperationException("BreathGame must be the first enabled scene");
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
            EditorApplication.Exit(!expired && MatchSmoke.Result == 1 ? 0 : 1);
        }

        private static void Build(bool check)
        {
            string path = check ? CheckPath : "Builds/Windows/BreathGame.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = check ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = check ? new[] { "BREATHGAME_CHECK" } : Array.Empty<string>()
            });
            if (report.summary.result != BuildResult.Succeeded || !File.Exists(path))
                throw new InvalidOperationException($"Windows build failed: {report.summary.result}");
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
            Build(false);
        }
    }
}
