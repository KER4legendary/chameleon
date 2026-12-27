using System.Collections.Generic;
using Chameleon.Core;
using Chameleon.Minigames;
using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camp
{
    [DefaultExecutionOrder(110), RequireComponent(typeof(RoundDirector))]
    public sealed class CampSound : MonoBehaviour
    {
        [SerializeField] private AudioClip _music, _step, _twitch;
        [SerializeField] private AudioClip[] _cues;
        private RoundDirector _match;
        private AudioSource _track, _ui;
        private readonly AudioSource[] _pool = new AudioSource[14];
        private readonly Dictionary<ulong, Rhythm> _beats = new Dictionary<ulong, Rhythm>();
        private int _next;
        private GameFrame _previous;
        private class Rhythm { public float Travel, Rustle; public int Contacts; }

        private void Awake()
        {
            _match = GetComponent<RoundDirector>();
            _track = Source(gameObject, false);
            _track.clip = _music;
            _track.loop = true;
            _track.volume = 0;
            _ui = Source(gameObject, false);
            for (int i = 0; i < _pool.Length; ++i)
            {
                var sound = new GameObject("Camp voice " + i);
                sound.transform.SetParent(transform, false);
                _pool[i] = Source(sound, true);
            }
        }

        private AudioSource Source(GameObject target, bool spatial)
        {
            var a = target.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = spatial ? 1f : 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 2;
            a.maxDistance = _match.Config.HearingRange;
            a.dopplerLevel = 0;
            return a;
        }

        private void OnEnable() { _match.Sound += Cue; _match.Closed += Stop; }
        private void OnDisable() { _match.Sound -= Cue; _match.Closed -= Stop; Stop(); }
        private void Stop()
        {
            if (_track) _track.Stop();
            if (_ui) _ui.Stop();
            foreach (var source in _pool) if (source) source.Stop();
            _previous = default;
            _beats.Clear();
        }

        internal void Play(AudioClip clip, Vector3 at, float volume)
        {
            var source = _pool[_next++ % _pool.Length];
            source.transform.position = at;
            source.pitch = .95f + .1f * Mathf.Repeat(_next * .618f, 1);
            source.clip = clip;
            source.volume = volume;
            source.Play();
        }

        private void Cue(CampCue cue, Vector3 from, int variant)
        {
            var clip = _cues[(int)cue];
            if (cue == CampCue.Explosion)
            {
                if (_match.Actors.Cell.Slot(_match.NetworkManager.LocalClientId) >= 0) _ui.PlayOneShot(clip, .6f);
            }
            else if (cue == CampCue.Siren) _ui.PlayOneShot(clip, .6f);
            else Play(clip, from, .9f);
        }

        private void Foley(ulong id, ChameleonController player, float calm, float gain = 1)
        {
            if (!_beats.TryGetValue(id, out var beat)) _beats[id] = beat = new Rhythm();
            // The stride component supplies actual contact transitions. Keep distance for unrigged probes.
            var gait = player.Stride ? player.Stride.Motion : default;
            if (!player.Stride) beat.Travel += player.Motion.PlanarSpeed * Time.deltaTime;
            bool step = player.Stride ? gait.Contacts > beat.Contacts : beat.Travel >= _match.Config.StepLength;
            beat.Contacts = gait.Contacts;
            if (step)
            {
                beat.Travel %= _match.Config.StepLength;
                float volume = (player.Motion.IsRunning ? .57f : .28f) * (1 - .6f * gait.Hidden);
                Play(_step, player.transform.position, volume * gain);
            }
            beat.Rustle += Time.deltaTime * (1 - calm);
            if (beat.Rustle >= _match.Config.TwitchInterval)
            {
                beat.Rustle = 0;
                Play(_twitch, player.transform.position, .45f * (1 - calm));
            }
        }

        private void LateUpdate()
        {
            if (!_match.IsSpawned || !_match.IsClient) return;
            if (_match.State.Phase == RoundPhase.Lobby)
            {
                if (_track.isPlaying || _beats.Count > 0) Stop();
                return;
            }
            if (!_match.Actors.Hunter) return;
            if (_match.Ended) { if (_track.isPlaying) _track.Stop(); return; }
            if (!_track.isPlaying) _track.Play();
            int seat = _match.Actors.Cell ? _match.Actors.Cell.Slot(_match.NetworkManager.LocalClientId) : -1;
            var frame = _match.Flight;
            if (seat >= 0 && frame.Joined(seat) && _previous.Joined(seat) && frame.Kind == _previous.Kind)
            {
                var pilot = frame.At(seat);
                var old = _previous.At(seat);
                bool hit = pilot.Health < old.Health;
                if (hit || pilot.Shot > old.Shot || (frame.Kind != GameKind.Space && frame.Health < _previous.Health))
                {
                    CampCue cue = hit ? CampCue.Knock :
                        frame.Kind == GameKind.Pins ? CampCue.Key :
                        frame.Kind == GameKind.Echo ? CampCue.Deposit :
                        frame.Kind == GameKind.Circuit ? CampCue.Safe :
                        frame.Kind == GameKind.Courier ? CampCue.Food : CampCue.Launch;
                    _ui.PlayOneShot(_cues[(int)cue], hit ? .35f : .2f);
                }
            }
            _previous = frame;
            var hunter = _match.Actors.Hunter;
            Foley(ulong.MaxValue, hunter.Movement, 1);
            float risk = _match.Suspicious ? 1f : 0;
            foreach (var actor in _match.Actors.Players.Values)
            {
                if (!actor || !actor.IsSpawned) continue;
                if (actor.IsFree) Foley(actor.ActorId, actor.Movement, actor.Mask.IsProp ? 1 : actor.Calm, actor.Mask.Balance?.Volume ?? 1);
                if (actor.IsBot || !actor.IsOwner) continue;
                risk = Mathf.Max(risk, actor.IsFree ? 1 - Vector3.Distance(hunter.Position, actor.Center) /
                    _match.Config.MusicRange : 1);
            }
            _track.volume = Mathf.MoveTowards(_track.volume, .05f + risk * .43f, Time.deltaTime * .35f);
        }
    }
}
