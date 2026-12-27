using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // Renderer-only pool. No behaviour, identity, collider or Rigidbody comes from the source.
    internal sealed class PropShell
    {
        private sealed class Piece
        {
            public MeshFilter Shape;
            public MeshRenderer Paint;
            public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        }
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly Transform _owner, _root;
        private readonly Renderer[] _body;
        private readonly bool[] _hidden;
        private readonly Light _light;
        private MaskTarget _source;
        private Transform _visual;
        private Vector3 _restScale;
        private Vector3 _scale, _last, _size, _feet;
        private Quaternion _rotation;
        private float _pace, _stride, _angle, _exit, _exitSeconds;
        private double _lastUse, _lastTell;
        private static readonly int Gesture = Shader.PropertyToID("_Gesture");

        internal PropShell(Transform owner, Renderer[] body)
        {
            _owner = owner;
            _body = body;
            _hidden = new bool[body.Length];
            _root = new GameObject("Disguise").transform;
            _root.SetParent(owner, false);
            var bulb = new GameObject("Pocket light");
            bulb.transform.SetParent(_root, false);
            _light = bulb.AddComponent<Light>();
            _light.color = new Color(1f, .73f, .32f);
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _root.gameObject.SetActive(false);
        }

        private void Copy(MaskTarget item, ChameleonCamouflage mask)
        {
            _source = item;
            _rotation = Quaternion.FromToRotation(item.transform.up, Vector3.up) * item.transform.rotation;
            _scale = item.CopyScale(mask.Balance, mask.Config.MaxPropSize);
            _size = Vector3.Scale(item.LocalBounds.size, _scale);
            _last = _owner.position;
            _stride = _pace = _angle = _exit = 0;
            _exitSeconds = mask.Book.ExitSeconds;
            for (int i = 0; i < item.Parts.Length; i++)
            {
                if (i == _pieces.Count)
                {
                    var child = new GameObject("Painted part");
                    child.transform.SetParent(_root, false);
                    _pieces.Add(new Piece { Shape = child.AddComponent<MeshFilter>(), Paint = child.AddComponent<MeshRenderer>() });
                }
                var piece = _pieces[i];
                var part = item.Parts[i];
                var surface = item.Renderers[i];
                piece.Paint.enabled = surface && surface.enabled && part.sharedMesh;
                if (!piece.Paint.enabled) continue;
                Transform t = piece.Shape.transform;
                t.localPosition = item.transform.InverseTransformPoint(part.transform.position) - item.LocalBounds.center;
                t.localRotation = Quaternion.Inverse(item.transform.rotation) * part.transform.rotation;
                var a = part.transform.lossyScale;
                var b = item.transform.lossyScale;
                t.localScale = new Vector3(a.x/b.x, a.y/b.y, a.z/b.z);
                piece.Shape.sharedMesh = part.sharedMesh;
                Material[] materials = surface.sharedMaterials;
                piece.Paint.sharedMaterials = materials;
                piece.Block.Clear();
                surface.GetPropertyBlock(piece.Block);
                piece.Paint.SetPropertyBlock(piece.Block);
                for (int j = 0; j < materials.Length; j++)
                {
                    var block = new MaterialPropertyBlock();
                    surface.GetPropertyBlock(block, j);
                    piece.Paint.SetPropertyBlock(block.isEmpty ? null : block, j);
                }
            }
            for (int i = item.Parts.Length; i < _pieces.Count; i++) _pieces[i].Paint.enabled = false;
            if (!_root.gameObject.activeSelf)
            {
                _visual = mask.Visual;
                _restScale = _visual.localScale;
                for (int i = 0; i < _body.Length; ++i)
                    if (_body[i]) _hidden[i] = _body[i].forceRenderingOff;
            }
            _root.gameObject.SetActive(true);
        }

        // Scale only the visual rig during the overlap. Keep the motor and camera at full size.
        private void Body(float amount)
        {
            bool hidden = amount < .025f;
            _visual.localScale = _restScale * (hidden ? 1f : amount);
            for (int i = 0; i < _body.Length; ++i)
                if (_body[i]) _body[i].forceRenderingOff = hidden || _hidden[i];
        }

        internal void Show(MaskTarget item, ChameleonCamouflage mask)
        {
            if (_source != item || _exit > 0) Copy(item, mask);
            var use = mask.Action;
            var rule = mask.Rule;
            var balance = mask.Balance;
            double now = mask.Now;
            float seconds = (float)now;
            Vector3 p = _owner.position;
            float travel = Vector3.ProjectOnPlane(p - _last, Vector3.up).magnitude;
            _last = p;
            _pace = Mathf.MoveTowards(_pace, Mathf.Clamp01(mask.Speed), Time.deltaTime * 6);
            _stride += travel * 9;
            float settle = Mathf.SmoothStep(0, 1, mask.Settle);
            Body(1f - settle);
            float gain = .08f + .92f * settle;
            float squash = .23f * Mathf.Sin(Mathf.PI * settle);
            float rock = balance.Sway * Mathf.Sin(_stride) * _pace;
            float lift = 0;
            float t = use.ReactionAt <= 0 ? 1 : Mathf.Clamp01((float)(now - use.ReactionAt) / mask.Book.ReactionSeconds);
            float pulse = Mathf.Sin(t * Mathf.PI);
            float shake = pulse * Mathf.Sin(t * 19);
            bool active = use.ActiveAt(item.TargetId, now);
            float f = active ? Mathf.Clamp01((float)(now - use.Started) / rule.Duration) : 1;
            var up = Vector3.up;
            _feet = p;
            bool floating = active && use.Active == Trick.Float;
            if (mask.Floor(out var floor) && !floating && !(active && use.Active == Trick.Hop))
            {
                up = floor.normal;
                _feet = floor.point;
            }
            Quaternion facing = _rotation;
            if (active && (use.Active == Trick.Wheel || use.Active == Trick.Roll))
            {
                _angle += travel / Mathf.Max(.12f, _size.y * .5f) * Mathf.Rad2Deg;
                facing = Quaternion.LookRotation(use.Heading) * Quaternion.AngleAxis(_angle, Vector3.right) *
                    Quaternion.Euler(0, use.Active == Trick.Wheel ? 90 : 0, 0);
            }
            if (active && use.Active == Trick.Hop) squash += .31f * Mathf.Cos(f * Mathf.PI * 2) * (1-f);
            if (active && use.Active == Trick.Scatter) mask.Effects.Burst(use.Origin, f, rule.Power);
            if (active && use.Active == Trick.Squeak) squash += .14f * Mathf.Sin(f * 14);
            if (active && use.Active == Trick.Clang) rock += 13 * Mathf.Sin(f * 29) * (1-f);
            if (balance == mask.Book.Classes[(int)PropClass.Natural]) rock += .85f*Mathf.Sin(seconds*1.83f);
            if (use.Started > 0 && _lastUse != use.Started)
            {
                _lastUse = use.Started;
                if (active) mask.Effects.Sound((int)use.Active - 1, use.Origin, .96f);
            }
            if (t < 1 && use.ReactionAt != _lastTell)
            {
                _lastTell = use.ReactionAt;
                int clip = rule.Reaction switch {
                    Tell.Bag or Tell.Bush or Tell.Straps => 9, Tell.Metal => 1,
                    Tell.Leaves => 3, Tell.Blink => 2, Tell.Toe or Tell.Chair => 10, _ => 8 };
                mask.Effects.Sound(clip, p, .39f*balance.Volume);
            }
            _light.enabled = use.LightOn || (rule.Reaction == Tell.Blink && shake > .24f);
            _light.range = Mathf.Max(1f, rule.Power);
            _light.intensity = 2.67f;
            _light.transform.localPosition = Vector3.up * item.LocalBounds.extents.y;
            if (t < 1)
            {
                switch (rule.Reaction)
                {
                    case Tell.Eyes:
                        mask.Effects.Draw(0, p + _rotation * new Vector3(0,_size.y*.65f,_size.z*.49f), _rotation, pulse);
                        break;
                    case Tell.Tail:
                        mask.Effects.Draw(1, p + _rotation * new Vector3(0,.026f,_size.z*.49f), _rotation, pulse);
                        break;
                    case Tell.Feet:
                        lift = pulse * .087f;
                        mask.Effects.Draw(2, p, _owner.rotation * Quaternion.Euler(0, shake*21, 0), pulse);
                        break;
                    case Tell.Bounce: lift = pulse * .127f; break;
                    case Tell.Tyre: case Tell.Chair: rock += 11*shake; break;
                    case Tell.Leaves: mask.Effects.Burst(p, t, .59f); break;
                    case Tell.Bag: case Tell.Bush: case Tell.Metal: squash += .074f*shake; break;
                }
            }
            var gesture = new Vector4((int)rule.Reaction, shake, pulse, _light.enabled ? 1 : 0);
            foreach (var piece in _pieces)
            {
                if (!piece.Paint.enabled) continue;
                piece.Block.SetVector(Gesture, gesture);
                piece.Paint.SetPropertyBlock(piece.Block);
            }
            Vector3 scale = Vector3.Scale(_scale, new Vector3(1+.36f*squash, 1-squash, 1+.36f*squash)) * gain;
            _root.localScale = scale;
            _root.SetPositionAndRotation(_feet + up*(_size.y*.5f*gain*(1-squash) + lift),
                Quaternion.FromToRotation(Vector3.up, up) * facing * Quaternion.Euler(0,0,rock));
        }

        internal bool Leaving()
        {
            if (!_source || !_root.gameObject.activeSelf) return false;
            _light.enabled = false;
            _exit += Time.deltaTime / _exitSeconds;
            if (_exit >= 1) return false;
            float gain = Mathf.SmoothStep(1, .08f, _exit);
            Body(Mathf.SmoothStep(0, 1, _exit));
            _root.localScale = _scale * gain;
            _root.position = _owner.position + Vector3.up * (_size.y*.5f*gain);
            return true;
        }

        internal void Hide()
        {
            if (!_root || !_root.gameObject.activeSelf) return;
            _root.gameObject.SetActive(false);
            if (_visual) Body(1);
            _source = null;
        }
    }
}
