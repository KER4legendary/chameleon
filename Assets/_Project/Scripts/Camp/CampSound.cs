using System.Collections.Generic;
using Chameleon.Core;
using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camp
{
    [DefaultExecutionOrder(110), RequireComponent(typeof(RoundDirector))]
    public sealed class CampSound : MonoBehaviour
    {
        [SerializeField] private AudioClip _music, _twitch, _jump, _landing, _splash, _netSwipe;
        [SerializeField] private AudioClip[] _steps, _cues;
        [SerializeField] private AudioClip _birds, _fire, _water;
        [SerializeField] private Transform _campfire, _mine;
        private AudioSource _forest, _crackle, _drips;
        private RoundDirector _match;
        private AudioSource _track, _ui;
        private readonly AudioSource[] _pool = new AudioSource[14];
        private readonly Dictionary<ulong, Rhythm> _beats = new Dictionary<ulong, Rhythm>();
        private int _next;
        private bool _swinging;
        private class Rhythm
        {
            public float Travel, Rustle;
            public int Contacts, NextStep;
            public VerticalPhase Vertical;
        }

        private void Awake()
        {
            _match = GetComponent<RoundDirector>();
            _track = Source(gameObject, false);
            _track.clip = _music;
            _track.loop = true;
            _track.volume = 0;
            _ui = Source(gameObject, false);
            var cfg = _match.Config;
            _forest = Loop(gameObject, _birds, cfg.BirdsVolume, 0);
            _crackle = Loop(_campfire.gameObject, _fire, cfg.FireVolume, cfg.FireRange);
            _drips = Loop(_mine.gameObject, _water, cfg.DropsVolume, cfg.DropsRange);
            for (int i = 0; i < _pool.Length; ++i)
            {
                var sound = new GameObject("Camp voice " + i);
                sound.transform.SetParent(transform, false);
                _pool[i] = Source(sound, true);
            }
        }

        private AudioSource Loop(GameObject target, AudioClip clip, float volume, float range)
        {
            var loop = Source(target, range > 0);
            loop.clip = clip;
            loop.volume = volume;
            loop.loop = true;
            if (range > 0) loop.maxDistance = range;
            return loop;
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
        private void StopLoops()
        {
            if (_track) { _track.Stop(); _track.volume = 0; }
            if (_forest) _forest.Stop();
            if (_crackle) _crackle.Stop();
            if (_drips) _drips.Stop();
        }

        private void Stop()
        {
            StopLoops();
            if (_ui) _ui.Stop();
            foreach (var source in _pool) if (source) source.Stop();
            _beats.Clear();
            _swinging = false;
        }

        private void Play(AudioClip clip, Vector3 at, float volume, float pitch = 1)
        {
            var source = _pool[_next++ % _pool.Length];
            source.transform.position = at;
            source.pitch = pitch * (.95f + .1f * Mathf.Repeat(_next * .618f, 1));
            source.clip = clip;
            source.volume = volume;
            source.Play();
        }

        private void Cue(CampCue cue, Vector3 from, int variant)
        {
            var clip = _cues[(int)cue];
            if (cue == CampCue.Siren) _ui.PlayOneShot(clip, .6f);
            else Play(clip, from, .9f);
        }

        private void Foley(ulong id, ChameleonController player, float calm)
        {
            var motion = player.Motion;
            var gait = player.Stride ? player.Stride.Motion : default;
            if (!_beats.TryGetValue(id, out var beat))
                _beats[id] = beat = new Rhythm { Contacts = gait.Contacts, Vertical = motion.Vertical };
            Vector3 feet = player.transform.position;
            float pitch = player.Hunter ? .81f : 1.12f;
            bool grounded = motion.Vertical == VerticalPhase.Grounded;
            bool landed = grounded && (beat.Vertical == VerticalPhase.Rising || beat.Vertical == VerticalPhase.Falling);
            if (motion.Vertical == VerticalPhase.Rising && beat.Vertical != motion.Vertical)
                Play(_jump, feet, .52f, pitch);
            if (landed)
                Play(WaterZone.Submerged(feet) ? _splash : _landing, feet, .62f, pitch);
            beat.Vertical = motion.Vertical;

            // The stride component supplies actual contact transitions. Keep distance for unrigged probes.
            if (!player.Stride && grounded) beat.Travel += motion.PlanarSpeed * Time.deltaTime;
            bool step = player.Stride ? gait.Contacts > beat.Contacts : beat.Travel >= _match.Config.StepLength;
            beat.Contacts = gait.Contacts;
            if (landed) beat.Travel = 0;
            if (step && grounded && !landed && gait.Landing <= 0)
            {
                beat.Travel %= _match.Config.StepLength;
                var clip = WaterZone.Submerged(feet) ? _splash : _steps[beat.NextStep++ % _steps.Length];
                float volume = (motion.IsRunning ? .5f : .29f) * (1 - .6f * gait.Hidden);
                Play(clip, feet, volume, pitch * (motion.IsRunning ? 1.09f : 1));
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
                if (_track.isPlaying || _ui.isPlaying || _beats.Count > 0) Stop();
                return;
            }
            if (!_match.Actors.Hunter) return;
            if (_match.Ended) { if (_track.isPlaying) StopLoops(); return; }
            if (!_track.isPlaying)
            {
                _track.Play();
                _forest.Play();
                _crackle.Play();
                _drips.Play();
            }
            var hunter = _match.Actors.Hunter;
            Foley(ulong.MaxValue, hunter.Movement, 1);
            // Hit rises on the forward stroke of the replicated swing, including misses.
            bool swinging = hunter.SwingPose.Hit > 0;
            if (swinging && !_swinging) Play(_netSwipe, hunter.Position, .68f);
            _swinging = swinging;
            float risk = 0;
            foreach (var actor in _match.Actors.Players.Values)
            {
                if (!actor || !actor.IsSpawned) continue;
                if (actor.IsFree && !actor.Mask.Immobilized) Foley(actor.ActorId, actor.Movement, actor.Calm);
                else _beats.Remove(actor.ActorId);
                if (!actor.IsOwner) continue;
                risk = Mathf.Max(risk, actor.IsFree ? 1 - Vector3.Distance(hunter.Position, actor.Center) /
                    _match.Config.MusicRange : 1);
            }
            float target = Mathf.Lerp(.19f, .28f, risk) * MenuPreferences.MusicVolume * .01f;
            _track.volume = Mathf.MoveTowards(_track.volume, target, Time.deltaTime * .35f);
        }
    }
}
