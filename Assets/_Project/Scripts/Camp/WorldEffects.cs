using Chameleon.Core;
using Chameleon.Camouflage;
using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camp
{
    // One shared set of meshes and one existing spatial voice pool for the whole map.
    [DefaultExecutionOrder(100), RequireComponent(typeof(CampWorld), typeof(CampSound))]
    public sealed class WorldEffects : MonoBehaviour
    {
        [SerializeField] private Mesh[] _bits;
        [SerializeField] private Mesh _photoBody, _flash, _glove, _handNet;
        internal Mesh Glove => _glove;
        internal Mesh HandNet => _handNet;
        internal Material Paint => _paint;
        [SerializeField] private Material _paint;
        [SerializeField] private AudioClip[] _sounds;
        private RoundDirector _match;
        private CampSound _audio;
        private Camera _camera;
        private double _nextSound;
        private int _site;
        // CharacterStride submits one burst per photographer before this component's LateUpdate.
        private readonly Vector4[] _bursts = new Vector4[LobbyState.Capacity - 1];
        private readonly Light[] _bulbs = new Light[LobbyState.Capacity - 1];
        private int _burstCount, _lit;
        private static readonly int Bursts = Shader.PropertyToID("_PhotoBursts");
        private static readonly int BurstCount = Shader.PropertyToID("_PhotoCount");
        private static readonly int Falloff = Shader.PropertyToID("_PhotoFalloff");

        private void Awake()
        {
            _match = GetComponent<RoundDirector>();
            _audio = GetComponent<CampSound>();
            _camera = Camera.main;
        }

        internal void DrawCamera(Vector3 grip, Quaternion rotation, float raised, float flash)
        {
            float scale = Mathf.SmoothStep(0, 1, raised * 1.4f);
            float kick = 4 * flash * (1 - flash);
            rotation *= Quaternion.Euler(-14 * kick, 0, 7 * kick - 12 * (1 - raised));
            Vector3 position = grip + rotation * Vector3.forward * (.139f * scale);
            DrawEye(_photoBody, position, rotation, scale);
            if (flash <= 0) return;
            Vector3 bulb = position + rotation * new Vector3(0, .316f, .105f);
            var cfg = _match.Config;
            var facing = _camera ? _camera.transform.rotation : rotation;
            DrawEye(_flash, bulb, facing * Quaternion.Euler(0, 0, 24 * (1 - flash)), cfg.FlashSize * flash);
            if (_burstCount < _bursts.Length)
                _bursts[_burstCount++] = new Vector4(bulb.x, bulb.y, bulb.z, cfg.FlashIntensity * flash);
        }

        private void OnDisable()
        {
            _burstCount = 0;
            UpdateFlashes();
        }

        internal void DrawEye(Mesh mesh, Vector3 position, Quaternion rotation, float scale)
        {
            if (!mesh || scale < .001f || _camera && (_camera.transform.position-position).sqrMagnitude > 32*32) return;
            var draw = new RenderParams(_paint) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off };
            Graphics.RenderMesh(draw, mesh, 0, Matrix4x4.TRS(position, rotation, Vector3.one * scale));
        }

        internal void Draw(int bit, Vector3 pos, Quaternion rot, float size)
        {
            if (size <= .001f || (_camera && (_camera.transform.position - pos).sqrMagnitude > 32*32)) return;
            var draw = new RenderParams(_paint) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off };
            Graphics.RenderMesh(draw, _bits[bit], 0, Matrix4x4.TRS(pos, rot, Vector3.one * size));
        }

        internal void Sound(int index, Vector3 p, float volume) => _audio.Play(_sounds[index], p, volume);

        private void Wake(ChameleonController player, float time)
        {
            if (!player) return;
            var motion = player.Motion;
            if (motion.Vertical != VerticalPhase.Grounded || motion.PlanarSpeed < .16f) return;
            Vector3 p = player.transform.position;
            if (!WaterZone.Submerged(p) && !(WaterZone.Pond(p, out float surface) &&
                Mathf.Abs(p.y - surface) < .035f)) return;
            p.y = -.288f;
            float t = Mathf.Repeat(time * 2.4f, 1);
            Draw(4, p - player.transform.forward * (.39f*t), Quaternion.identity, .23f + .91f*t);
            for (int i = -1; i <= 1; i += 2)
                Draw(5, p + player.transform.right * (i * .27f*t) + Vector3.up*(t*(1-t)*.645f), Quaternion.identity, .64f*(1-t));
        }

        private void UpdateFlashes()
        {
            // The terrain and morph shaders use the array. URP Lit meshes need real point lights.
            Shader.SetGlobalFloat(BurstCount, _burstCount);
            for (int i = _burstCount; i < _lit; ++i)
                if (_bulbs[i]) _bulbs[i].enabled = false;
            _lit = _burstCount;
            if (_burstCount > 0)
            {
                float range = _match.Config.FlashRange;
                Shader.SetGlobalFloat(Falloff, 1 / (range * range));
                Shader.SetGlobalVectorArray(Bursts, _bursts);
                for (int i = 0; i < _burstCount; ++i)
                {
                    if (!_bulbs[i])
                    {
                        var bulb = new GameObject("Camera flash");
                        bulb.transform.SetParent(transform, false);
                        var lamp = _bulbs[i] = bulb.AddComponent<Light>();
                        lamp.type = LightType.Point;
                        lamp.color = new Color(.88f, .96f, 1f);
                        lamp.shadows = LightShadows.None;
                    }
                    _bulbs[i].transform.position = _bursts[i];
                    _bulbs[i].range = range;
                    _bulbs[i].intensity = _bursts[i].w;
                    _bulbs[i].enabled = true;
                }
                _burstCount = 0;
            }
        }

        private void LateUpdate()
        {
            if (_burstCount > 0 || _lit > 0) UpdateFlashes();
            if (!_match.IsSpawned || _match.Ended || _match.State.Phase == RoundPhase.Lobby) return;
            var hunter = _match.Actors.Hunter;
            var sites = _match.World.Sites;
            float time = (float)_match.Now;
            if (hunter) Wake(hunter.Movement, time);
            foreach (var actor in _match.Actors.Players.Values)
                if (actor && actor.IsFree && !actor.Mask.Immobilized) Wake(actor.Movement, time);
            if (_match.Now >= _nextSound)
            {
                _nextSound = _match.Now + .93;
                _site = (_site + 3) % sites.Length;
                Sound(11 + _site, sites[_site].position + Vector3.up, .24f);
            }
            Vector3 fire = new Vector3(0, 0, 18);
            for (int i = 0; i < 9; i++)
            {
                float phase = time * 1.13f + i * 2.37f;
                float t = Mathf.Repeat(phase, 1);
                Vector3 side = new Vector3(Mathf.Sin(phase), 0, Mathf.Cos(i * 3.76f));
                Draw(7, fire + side * (.52f + .26f*t) + Vector3.up*(.71f + 1.74f*t), Quaternion.identity, .25f*(1-t));
                Draw(5, fire + side*.24f + Vector3.up*(1.73f+.038f*t), Quaternion.identity, .39f*(1-t));
                Draw(6, fire + side*.124f + Vector3.up*(1.78f + t*.91f), Quaternion.identity, .45f*Mathf.Sin(t*Mathf.PI));
                Draw(6, fire + side*.46f + new Vector3(.69f*t, .74f+2.55f*t,0), Quaternion.identity, .92f*Mathf.Sin(t*Mathf.PI));
                Draw(9, sites[6].position + side*1.77f + Vector3.up*(.18f+t), Quaternion.identity, .32f*(1-t));
                Draw(8, sites[3].position + side*1.29f + Vector3.up*(.23f+t*.42f), Quaternion.identity, .31f*(1-t));
                float fall = Mathf.Repeat(.095f*time + .37f*i, 1);
                Vector3 tree = i%2 == 0 ? sites[7].position : new Vector3(-30, 0, 33);
                if (fall < .39f)
                    Draw(3, tree + side*2.7f + Vector3.up*(5-12.5f*fall),
                        Quaternion.Euler(phase*119, i*41, phase*89), .79f);
            }
        }
    }
}
