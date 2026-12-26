#if UNITY_EDITOR || BREATHGAME_CHECK
using System;
using System.Collections;
using Chameleon.Camouflage;
using Chameleon.Players;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace Chameleon.Core
{
    // Opt-in check only. No test hooks in a normal player, no changes to saved
    // preferences or scenes. Each process controls only its own player.
    public sealed class MatchSmoke : MonoBehaviour
    {
        public static int Result { get; private set; }
        private IEnumerator _steps;
        private float _deadline;
        private string _stage;
        private bool _error;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            Result = 0;
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-breathCheck");
            if (i < 0 || i + 1 >= args.Length) return;
            string role = args[i + 1];
            if (Application.isEditor && role != "practice") return;
            var runner = new GameObject("BreathGame local check").AddComponent<MatchSmoke>();
            DontDestroyOnLoad(runner.gameObject);
            Application.logMessageReceived += runner.OnLog;
            runner.Stage("BreathGame");
            if (SceneManager.GetActiveScene().name != "BreathGame")
                Debug.LogError("[MatchSmoke] Expected BreathGame as the first scene");
            runner._steps = runner.Run(role);
        }

        private void Stage(string stage)
        {
            _stage = stage;
            _deadline = Time.realtimeSinceStartup + 45f;
            Debug.Log("[MatchSmoke] " + stage);
        }

        private void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) _error = true;
        }

        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void Update()
        {
            if (Result != 0) return;
            try
            {
                if (_error) throw new InvalidOperationException("Unity reported an error");
                if (Time.realtimeSinceStartup > _deadline) throw new TimeoutException(_stage);
                if (_steps.MoveNext()) return;
                Result = 1;
                Debug.Log("[MatchSmoke] PASS");
            }
            catch (Exception e)
            {
                Result = -1;
                (_steps as IDisposable)?.Dispose();
                Debug.LogError("[MatchSmoke] FAIL at " + _stage + " — " + e);
            }
            if (!Application.isEditor) Application.Quit(Result == 1 ? 0 : 1);
        }

        private static void Place(PlayerCapture actor, Vector3 position)
        {
            if (!actor.IsOwner) throw new InvalidOperationException("Not the local player");
            actor.Motor.enabled = false;
            actor.transform.position = position;
            actor.Motor.enabled = true;
            Physics.SyncTransforms();
        }

        private IEnumerator Run(string role)
        {
            bool practice = role == "practice", host = role == "host";
            if (!practice && !host && role != "guest") throw new ArgumentException(role);
            while (SceneManager.GetActiveScene().name != "Camp" || !NetworkManager.Singleton) yield return null;
            var manager = NetworkManager.Singleton;
            var ui = manager.GetComponent<GameNetworkUI>();
            var room = FindFirstObjectByType<LobbySync>();
            var match = room.GetComponent<RoundDirector>();
            var camera = Camera.main.GetComponent<ChameleonOrbitCamera>();
            var transport = manager.GetComponent<UnityTransport>();
            if (!Application.isBatchMode)
            {
                Stage("Camp menu");
                while (!ui.ShowMap || !Camera.main.orthographic) yield return null;
                float fade = Time.realtimeSinceStartup + 1f;
                while (Time.realtimeSinceStartup < fade) yield return null;
            }
            Stage(role + " loopback");
            if (!practice) match.Config.Duration = 13f; // Isolated check players only, no asset write.
            if (practice || host)
            {
                room.Prepare(!practice);
                transport.SetConnectionData("127.0.0.1", practice ? (ushort)0 : DirectAddress.DefaultPort, "127.0.0.1");
                if (!manager.StartHost()) throw new InvalidOperationException("StartHost failed");
            }
            else
            {
                transport.SetConnectionData("127.0.0.1", DirectAddress.DefaultPort);
                if (!manager.StartClient()) throw new InvalidOperationException("StartClient failed");
            }
            if (!practice)
            {
                if (host)
                {
                    while (room.State.Count == 0) yield return null;
                    ui.Room.Send(LobbyCommand.RandomMode);
                    Debug.Log("[MatchSmoke] LISTENING");
                }
                while (room.State.Count != 2 || room.State.Mode != HunterMode.Random) yield return null;
                if (!host) ui.Room.Send(LobbyCommand.Ready);
                else
                {
                    while (!room.State.CanStart) yield return null;
                    ui.Room.Send(LobbyCommand.Start);
                }
                while (room.State.Phase != LobbyPhase.Countdown) yield return null;
            }
            Stage("first spawn");
            while (match.State.Phase != RoundPhase.Scouting || !camera.Target ||
                !match.Actors.Hunter || match.Actors.Players.Count != 1) yield return null;
            ulong firstHunter = room.State.Hunter;
            if (!practice && match.Actors.Hunter.OwnerClientId != firstHunter)
                throw new InvalidOperationException("Wrong hunter");
            PlayerCapture actor = null;
            foreach (var member in match.Actors.Players.Values) actor = member;
            if (!actor || !camera.Target.IsOwner)
                throw new InvalidOperationException("Initial player state");
            while (actor.Mask.SecondsLeft != 5f) yield return null;
            Debug.Log($"[MatchSmoke] Owner {manager.LocalClientId}, hunter {firstHunter}, charge 5");
            var barrel = GameObject.Find("cover_barrel_01").GetComponent<MaskTarget>();
            var hinge = GameObject.Find("Cabin Door").transform;
            var body = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            Stage("barrel and body");
            if (actor.IsOwner)
            {
                Place(actor, barrel.transform.position + new Vector3(0, .1f, -1.5f));
                float settle = match.Config.FlyStrikeSeconds + Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup < settle) yield return null;
                actor.Mask.TryMorphTo(barrel);
            }
            else
            {
                Place(match.Actors.Hunter.GetComponent<PlayerCapture>(), new Vector3(0, .36f, 22.35f));
            }
            while (actor.Mask.TargetId != barrel.TargetId || !body.forceRenderingOff) yield return null;
            var shell = actor.transform.Find("Disguise").GetComponent<MeshFilter>();
            if (shell.sharedMesh != barrel.Shape.sharedMesh ||
                shell.GetComponent<MeshRenderer>().sharedMaterial != barrel.Paint.sharedMaterial)
                throw new InvalidOperationException("Wrong shape or material");
            if (actor.IsOwner)
            {
                while (actor.Mask.SecondsLeft > 3.5f) yield return null;
                actor.Mask.CancelMask();
            }
            while (actor.Mask.IsProp || body.forceRenderingOff) yield return null;
            if (actor.Mask.SecondsLeft <= 0 || actor.Mask.SecondsLeft >= 5)
                throw new InvalidOperationException("Partial charge lost");
            Stage("fly recharge");
            const int fly = 18;
            if (actor.IsOwner)
            {
                var point = match.Flies.Position(fly, match.Now);
                Place(actor, new Vector3(point.x, .15f, point.z - .85f));
                double wait = match.Now + match.Config.FlyStrikeSeconds * 2;
                while (match.Now < wait) yield return null;
                if (actor.Mask.Charge.Gained != 0) throw new InvalidOperationException("Automatic catch");
                var pivot = actor.transform.position + Vector3.up * actor.Movement.Config.PivotHeight;
                var forward = (match.Flies.Position(fly, match.Now) - pivot).normalized;
                if (match.Flies.Preview(actor, forward, out int index, out _) != Response.FlyReady || index != fly)
                    throw new InvalidOperationException("Fly not targetable");
                actor.Send(RoundCommand.Strike, fly, forward);
                actor.Send(RoundCommand.Strike, fly, forward);
            }
            while (Mathf.Abs(actor.Mask.Charge.Gained - 1f) > .001f) yield return null;
            if (practice)
            {
                Stage("deplete charge and restore rig");
                Place(actor, barrel.transform.position + new Vector3(0, .1f, -1.5f));
                yield return null;
                while (!actor.Motor.isGrounded || actor.Movement.Motion.Airborne) yield return null;
                actor.Mask.TryMorphTo(barrel);
                while (!actor.Mask.IsProp || !body.forceRenderingOff) yield return null;
                while (actor.Mask.SecondsLeft > 0 || body.forceRenderingOff || shell.gameObject.activeSelf)
                    yield return null;
                if (!actor.GetComponent<ChameleonRig>().IsValid() || !body.enabled || actor.Mask.TargetId != 0)
                    throw new InvalidOperationException("Body or rig was not restored");
#if UNITY_EDITOR
                Stage("ground jump, second press in flight and landing");
                var keyboard = InputSystem.AddDevice<Keyboard>();
                int jumps = 0;
                void CountJump(Vector3 _) => jumps++;
                actor.Movement.Jumped += CountJump;
                var background = InputSystem.settings.backgroundBehavior;
                var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
                try
                {
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    actor.Mask.TryMorphTo(barrel);
                    if (actor.Mask.IsProp) throw new InvalidOperationException("Empty mask reactivated");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    while (jumps == 0) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    if (!actor.Movement.Motion.Airborne) throw new InvalidOperationException("Jump did not leave ground");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    while (actor.Movement.Motion.Airborne) yield return null;
                    if (jumps != 1 || !actor.Motor.isGrounded)
                        throw new InvalidOperationException("Double jump or failed landing");
                }
                finally
                {
                    actor.Movement.Jumped -= CountJump;
                    InputSystem.RemoveDevice(keyboard);
                    InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                    InputSystem.settings.backgroundBehavior = background;
                }
#endif
                Stage("practice shutdown");
                manager.Shutdown();
                while (manager.IsListening || manager.ShutdownInProgress || camera.Target) yield return null;
                yield break;
            }
            Stage("shared door and departure");
            if (!actor.IsOwner) match.Door.Interact(manager.LocalClientId, true);
            while (Quaternion.Angle(hinge.localRotation, Quaternion.Euler(0, -90, 0)) > .1f) yield return null;
            while (!match.Ended) yield return null;
            if (match.State.Result != RoundResult.Departure) throw new InvalidOperationException("Wrong result");
            Stage("rematch");
            if (host)
            {
                double until = match.Now + 1;
                while (!ui.Room.CanRematch || match.Now < until) yield return null;
                ui.Room.Send(LobbyCommand.Rematch);
            }
            while (room.State.Phase != LobbyPhase.Waiting || match.State.Phase != RoundPhase.Lobby ||
                camera.Target || match.Scores.Count != 0) yield return null;
            if (host)
            {
                var resetSpot = match.Flies.Position(fly, match.Now);
                if (!match.Flies.Nearest(resetSpot, out var resetFly) || Vector3.Distance(resetSpot, resetFly) > .01f)
                    throw new InvalidOperationException("Fly missing on return to lobby");
                ui.Room.Send(LobbyCommand.VolunteerMode);
            }
            while (room.State.Mode != HunterMode.Volunteer) yield return null;
            if (manager.LocalClientId != firstHunter) ui.Room.Send(LobbyCommand.Volunteer);
            if (!host) ui.Room.Send(LobbyCommand.Ready);
            else
            {
                while (room.State.Candidate == LobbyState.Nobody || !room.State.CanStart) yield return null;
                ui.Room.Send(LobbyCommand.Start);
            }
            while (match.State.Phase != RoundPhase.Scouting || !camera.Target ||
                !match.Actors.Hunter || match.Actors.Players.Count != 1) yield return null;
            Debug.Log($"[MatchSmoke] Second hunter {room.State.Hunter}");
            var spot = match.Flies.Position(fly, match.Now);
            if (firstHunter == room.State.Hunter || match.Actors.Hunter.OwnerClientId != room.State.Hunter ||
                match.State.Total != 0 || match.Actors.Cell.Count != 0 || match.Flight.Crew != 0 ||
                Quaternion.Angle(hinge.localRotation, Quaternion.identity) > .1f ||
                !match.Flies.Nearest(spot, out var fresh) || Vector3.Distance(fresh, spot) > .01f)
                throw new InvalidOperationException("Round reset failed");
            foreach (var member in match.Actors.Players.Values)
                if (member.Mask.SecondsLeft != 5 || member.Mask.TargetId != 0 || !member.IsFree)
                    throw new InvalidOperationException("Player reset failed");
            // Let the guest observe the second spawn before the host leaves.
            if (host)
            {
                float until = Time.realtimeSinceStartup + 2;
                while (Time.realtimeSinceStartup < until) yield return null;
            }
        }
    }
}
#endif
