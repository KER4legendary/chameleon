using UnityEngine;

namespace Chameleon.Camouflage
{
    // One visual child per player. Never copy a target's scripts, mask ID, physics or networking.
    internal sealed class PropShell
    {
        private readonly Transform _owner, _root;
        private readonly MeshFilter _shape;
        private readonly MeshRenderer _paint;
        private readonly Renderer[] _body;
        private readonly bool[] _hidden;
        private MaskTarget _source;
        private Vector3 _foot, _scale;
        private Quaternion _rotation;

        internal PropShell(Transform owner, Renderer[] body)
        {
            _owner = owner;
            _body = body;
            _hidden = new bool[body.Length];
            var obj = new GameObject("Disguise");
            _root = obj.transform;
            _root.SetParent(owner, false);
            _shape = obj.AddComponent<MeshFilter>();
            _paint = obj.AddComponent<MeshRenderer>();
            obj.SetActive(false);
        }

        internal void Show(MaskTarget target, float maxSize, float settle)
        {
            if (_source != target)
            {
                _source = target;
                _shape.sharedMesh = target.Shape.sharedMesh;
                _paint.sharedMaterials = target.Paint.sharedMaterials;
                _rotation = target.transform.rotation;
                var bounds = _shape.sharedMesh.bounds;
                var extent = Vector3.Scale(bounds.size, target.transform.lossyScale);
                float longest = Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z));
                _scale = target.transform.lossyScale * Mathf.Min(1f, maxSize / Mathf.Max(.001f, longest));
                _foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
            if (!_root.gameObject.activeSelf)
            {
                for (int i = 0; i < _body.Length; ++i)
                {
                    if (!_body[i]) continue;
                    _hidden[i] = _body[i].forceRenderingOff;
                    _body[i].forceRenderingOff = true;
                }
                _root.gameObject.SetActive(true);
            }
            float pulse = (1f - settle) * Mathf.Cos(settle * Mathf.PI * 1.5f);
            var scale = Vector3.Scale(_scale, new Vector3(1f + .12f*pulse, 1f - .28f*pulse, 1f + .12f*pulse));
            _root.localScale = scale;
            _root.SetPositionAndRotation(_owner.position - _rotation * Vector3.Scale(_foot, scale), _rotation);
        }

        internal void Hide()
        {
            if (!_root || !_root.gameObject.activeSelf) return;
            _root.gameObject.SetActive(false);
            for (int i = 0; i < _body.Length; ++i)
                if (_body[i]) _body[i].forceRenderingOff = _hidden[i];
            _source = null;
        }
    }
}
