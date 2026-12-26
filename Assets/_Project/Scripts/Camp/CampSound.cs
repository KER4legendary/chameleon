using System.Collections.Generic;
using Chameleon.Core;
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
        private float _previousShot;
        private class Rhythm
        {
            public float Distance, Rustle;
            public int Contacts;
        }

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
            _beats.Clear();
            _previousShot = 0;
        }

        private void Play(AudioClip clip, Vector3 at, float volume, float flatRange = 0)
        {
            var source = _pool[_next++ % _pool.Length];
            // Footstep gain already accounts for avatar distance, independent of orbit zoom.
            source.minDistance = 1;
            source.maxDistance = flatRange > 0 ? flatRange + 1 : _match.Config.HearingRange;
            source.minDistance = flatRange > 0 ? flatRange : 2;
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

        private void Foley(ulong id, ChameleonController player, float calm, ChameleonController listener)
        {
            var motion = player.Motion;
            var gait = player.Stride ? player.Stride.Motion : default;
            if (!_beats.TryGetValue(id, out var beat))
                _beats[id] = beat = new Rhythm { Distance = motion.GroundTravel };
            bool step = player.Stride ? gait.Contacts > beat.Contacts :
                motion.GroundTravel - beat.Distance >= _match.Config.StepLength;
            beat.Contacts = gait.Contacts;
            if (step && !motion.Airborne)
            {
                beat.Distance = motion.GroundTravel;
                int index = _match.FileIndex(id);
                bool courier = index >= 0 && _match.Scores[index].Pocket > 0 &&
                    _match.State.Phase == RoundPhase.CaseBuilding && _match.NearGate(player.transform.position);
                float distance = Vector3.Distance(listener.transform.position, player.transform.position);
                float volume = _match.Config.StepVolume(distance, motion.IsRunning, courier, gait.Hidden, player == listener);
                if (volume > 0 && player == listener) _ui.PlayOneShot(_step, volume);
                else if (volume > 0) Play(_step, player.transform.position, volume, distance + listener.Config.MaxDistance +
                    listener.Config.PivotHeight);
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
            float shot = seat >= 0 ? _match.Flight.At(seat).Shot : 0;
            if (shot > _previousShot) _ui.PlayOneShot(_cues[(int)CampCue.Launch], .14f);
            _previousShot = shot;
            var hunter = _match.Actors.Hunter;
            var listener = hunter.Movement;
            if (_match.Actors.Players.TryGetValue(_match.NetworkManager.LocalClientId, out var local) && local)
                listener = local.Movement;
            Foley(ulong.MaxValue, hunter.Movement, 1, listener);
            float risk = _match.Suspicious ? 1f : 0;
            foreach (var actor in _match.Actors.Players.Values)
            {
                if (!actor || !actor.IsSpawned) continue;
                if (actor.IsFree) Foley(actor.OwnerClientId, actor.Movement, actor.Calm, listener);
                else if (_beats.TryGetValue(actor.OwnerClientId, out var beat) && actor.Movement.Stride)
                    beat.Contacts = actor.Movement.Stride.Motion.Contacts;
                if (!actor.IsOwner) continue;
                risk = Mathf.Max(risk, actor.IsFree ? 1 - Vector3.Distance(hunter.Position, actor.Center) /
                    _match.Config.MusicRange : 1);
            }
            _track.volume = Mathf.MoveTowards(_track.volume, .05f + risk * .43f, Time.deltaTime * .35f);
        }
    }
}
