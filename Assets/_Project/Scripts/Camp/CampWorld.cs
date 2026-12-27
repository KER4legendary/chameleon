using System;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camp
{
    [Serializable]
    public sealed class PropGroup
    {
        public MaskTarget[] Items;
        public Vector3[] Normals;
        private Vector3[] _positions;
        private Quaternion[] _angles;
        private float[] _scales;
        private int[] _order;

        internal void Cache()
        {
            int n = Items.Length;
            _positions = new Vector3[n];
            _angles = new Quaternion[n];
            _scales = new float[n];
            _order = new int[n];
            for (int i = 0; i < n; ++i)
            {
                Transform t = Items[i].transform;
                _positions[i] = t.position;
                _angles[i] = t.rotation;
                _scales[i] = t.localScale.x;
            }
        }

        // Integer-only draw order, independent of UnityEngine.Random, platform and frame rate.
        public static uint Draw(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            return seed ^= seed << 5;
        }

        public static int Shuffle(ref uint seed, int[] order)
        {
            for (int i = 0; i < order.Length; ++i)
            {
                int j = (int)(Draw(ref seed) % (uint)(i + 1));
                order[i] = order[j];
                order[j] = i;
            }
            return order.Length - (int)(Draw(ref seed) & 1);
        }

        internal void Apply(ref uint seed)
        {
            int count = Shuffle(ref seed, _order);
            int omitted = seed != 0 && count < Items.Length ? (int)(Draw(ref seed) % (uint)Items.Length) : -1;
            var tint = new MaterialPropertyBlock();
            for (int i = 0; i < Items.Length; ++i)
            {
                var item = Items[i];
                var t = item.transform;
                int slot = seed == 0 ? i : _order[i];
                Quaternion rotation = seed == 0 ? _angles[i] :
                    Quaternion.FromToRotation(Vector3.up, Normals[slot]) * Quaternion.Euler(0, Draw(ref seed) % 360, 0);
                t.SetPositionAndRotation(_positions[slot], rotation);
                t.localScale = Vector3.one * _scales[i] * (seed == 0 ? 1 : .93f + Draw(ref seed) % 15 * .01f);
                item.gameObject.SetActive(slot != omitted);
                float mix = (Draw(ref seed) % 8) * .02f;
                if (!item.Paint) continue;
                tint.SetColor("_BaseColor", new Color(.86f + mix, 1, 1 - mix));
                item.Paint.SetPropertyBlock(seed == 0 ? null : tint);
            }
        }
    }

    [DisallowMultipleComponent, RequireComponent(typeof(RoundDirector))]
    public sealed class CampWorld : NetworkBehaviour
    {
        [SerializeField] private PropGroup[] _groups;
        [SerializeField] private Transform[] _fixtures, _hands, _sites;
        [SerializeField] private Light[] _lights;
        [SerializeField] private PropBook _book;
        internal readonly SurfacePalette Palette = new();
        internal readonly CampRoutes Routes = new CampRoutes();
        internal PropBook Book => _book;
        internal Transform[] Sites => _sites;
        private readonly NetworkVariable<uint> _seed = new NetworkVariable<uint>();
        private readonly NetworkVariable<int> _switches = new NetworkVariable<int>();
        private RoundDirector _match;
        private Vector3[] _rest;
        private BoxCollider _panel, _sash;
        private Vector3 _shutterScale;
        private double _nextChange;
        private static readonly string[] Names = { "шкаф", "левый ящик", "ящик", "правый ящик", "окно", "кухонный шкаф" };
        private const int Window = 4, Cupboard = 5, Lift = 6, Slide = 7, Lights = 8;

        private void Awake()
        {
            _match = GetComponent<RoundDirector>();
            foreach (var group in _groups) group.Cache();
            _panel = _fixtures[0].GetComponent<BoxCollider>();
            _sash = _fixtures[Window].GetComponent<BoxCollider>();
            _shutterScale = _fixtures[Cupboard].localScale;
            _rest = Array.ConvertAll(_fixtures, t => t.position);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                ResetWorld();
                Routes.Build();
                Palette.Prepare();
            }
            _seed.OnValueChanged += Arrange;
            _switches.OnValueChanged += Apply;
            Arrange(0, _seed.Value);
            Apply(0, _switches.Value);
        }

        public override void OnNetworkDespawn()
        {
            Routes.Clear();
            _seed.OnValueChanged -= Arrange;
            _switches.OnValueChanged -= Apply;
            Arrange(0, 0);
            Apply(0, 0);
        }

        internal void Begin()
        {
            if (IsServer) _seed.Value = (uint)UnityEngine.Random.Range(1, int.MaxValue);
        }

        internal void ResetWorld()
        {
            _nextChange = 0;
            _seed.Value = 0;
            _switches.Value = 0;
        }

        private void Arrange(uint previous, uint seed)
        {
            foreach (var group in _groups) group.Apply(ref seed);
            Physics.SyncTransforms();
        }

        private void Apply(int previous, int bits)
        {
            // The cabinet rolls into its casing. Never move a solid collider through an avatar.
            _panel.enabled = (bits & 1) == 0;
            _fixtures[0].gameObject.SetActive(_panel.enabled);
            for (int i = 1; i <= Window; ++i)
            {
                Vector3 travel = i == Window ? Vector3.forward * 1.48f : Vector3.back * .24f;
                _fixtures[i].position = _rest[i] + ((bits & (1 << i)) != 0 ? travel : Vector3.zero);
            }
            bool open = (bits & (1 << Cupboard)) != 0;
            _fixtures[Cupboard].position = _rest[Cupboard] + (open ? Vector3.up * .76f : Vector3.zero);
            _fixtures[Cupboard].localScale = Vector3.Scale(_shutterScale, new Vector3(1, open ? .11f : 1, 1));
            foreach (var light in _lights) light.enabled = (bits & (1 << Lights)) == 0;
            Physics.SyncTransforms();
        }

        private void Update()
        {
            if (!IsSpawned || _match.State.Phase == RoundPhase.Lobby) return;
            float seconds = (float)(_match.Now % 43200);
            _hands[0].rotation = Quaternion.Euler(0, 0, -.1f * seconds);
            _hands[1].rotation = Quaternion.Euler(0, 0, -seconds / 120f);
        }

        private ChameleonController Player(ulong id)
        {
            if (!IsSpawned || _match.Ended || _match.State.Phase == RoundPhase.Lobby) return null;
            if (_match.Actors.Players.TryGetValue(id, out var actor))
                return actor && actor.IsSpawned && actor.IsFree && !actor.Mask.IsProp && !actor.IsBot ? actor.Movement : null;
            var hunter = _match.Actors.Hunter;
            return hunter && hunter.IsSpawned && hunter.NetworkObject.IsPlayerObject && hunter.OwnerClientId == id
                ? hunter.Movement : null;
        }

        private int Nearby(Vector3 feet)
        {
            var deck = _sites[7].position;
            if (Vector3.Distance(feet, deck + new Vector3(-1.24f,0,-2.36f)) < .88f) return Lift;
            if (Vector3.Distance(feet, deck + new Vector3(1.36f,3,-1.47f)) < .97f) return Slide;
            if (!InRoom(feet)) return -1;
            int candidate = -1;
            float best = _match.Config.FurnitureReach;
            for (int i = 0; i < _rest.Length; ++i)
            {
                var d = feet - _rest[i];
                d.y = 0;
                if (d.magnitude >= best) continue;
                best = d.magnitude;
                candidate = i;
            }
            return candidate;
        }

        private static bool InRoom(Vector3 p) => Mathf.Abs(p.x) < 2.59f && p.z > 23.07f && p.z < 28.78f &&
            p.y > .16f && p.y < 1;

        internal string Interact(ulong id, bool use, bool lamp)
        {
            var player = Player(id);
            if (!player) return null;
            Vector3 p = player.transform.position;
            int index = Nearby(p);
            bool inside = InRoom(p);
            if (lamp && inside) UseRpc(Lights, _switches.Value);
            else if (use && index >= 0) UseRpc(index, _switches.Value);
            if (index == Lift) return "H   Подняться по верёвке";
            if (index == Slide) return "H   Канатный спуск";
            if (!inside) return null;
            if (index < 0) return "L   Свет";
            string action = (_switches.Value & (1 << index)) == 0 ? "Открыть " : "Закрыть ";
            return "H   " + action + Names[index] + "    L   Свет";
        }

        private Bounds PanelSweep(int index)
        {
            var box = index == Window ? _sash : _panel;
            var bounds = new Bounds(_rest[index] + box.center, box.size);
            if (index == Window) bounds.Encapsulate(new Bounds(bounds.center + Vector3.forward * 1.48f, box.size));
            bounds.Expand(2 * _match.Config.DoorClearance);
            return bounds;
        }

        internal bool Sweeps(Bounds capsule) =>
            PanelSweep(0).Intersects(capsule) || PanelSweep(Window).Intersects(capsule);

        private bool PanelClear(int index)
        {
            var bounds = PanelSweep(index);
            bool Blocks(CharacterController c) => c && c.enabled && bounds.Intersects(c.bounds);
            foreach (var actor in _match.Actors.Players.Values)
                if (actor && actor.IsFree && Blocks(actor.Motor)) return false;
            var hunter = _match.Actors.Hunter;
            return !hunter || !Blocks(hunter.Motor);
        }

        [Rpc(SendTo.Server)]
        private void UseRpc(int index, int expected, RpcParams rpc = default)
        {
            if (!IsServer || index < 0 || index > Lights || _match.Now < _nextChange || expected != _switches.Value) return;
            ulong id = rpc.Receive.SenderClientId;
            var player = Player(id);
            if (!player || player.Riding) return;
            Vector3 p = player.transform.position;
            if (index == Lights ? !InRoom(p) : Nearby(p) != index) return;
            if ((index == Window || (index == 0 && (expected & 1) != 0)) && !PanelClear(index)) return;
            _nextChange = _match.Now + _match.Config.FurnitureDelay;
            if (index == Lift || index == Slide)
            {
                var deck = _sites[7].position;
                bool up = index == Lift;
                var end = deck + (up ? new Vector3(-1.24f,3.04f,-1.38f) : new Vector3(1.36f,.04f,-7.72f));
                if (Physics.CheckCapsule(end + Vector3.up*.42f, end + Vector3.up*1.52f,
                    .4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
                if (_match.Actors.Players.TryGetValue(id, out var actor) && actor.Mask)
                    actor.Mask.ForceNormal();
                RideRpc(id, up, deck, end);
                return;
            }
            _switches.Value = expected ^ (1 << index);
            _match.DoorSound(p);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void RideRpc(ulong id, bool up, Vector3 deck, Vector3 end, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId ||
                (!IsServer && NetworkManager.LocalClientId != id)) return;
            var player = Player(id);
            if (player) player.StartRide(up, deck, end, _match.Config.RopeSpeed);
        }
    }
}
