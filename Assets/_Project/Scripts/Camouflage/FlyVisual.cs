using Chameleon.Core;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // Reuse renderers across respawns. The wings pivot on their roots, independently of the body.
    internal sealed class FlyVisual
    {
        private readonly Transform _body, _left, _right, _tongue;

        private Transform _restingTongue;
        private Vector3 _restScale;

        internal FlyVisual(Transform parent, Mesh body, Mesh wing, Mesh tongue, Material paint)
        {
            _body = Part(parent, body, paint);
            _left = Part(_body, wing, paint);
            _right = Part(_body, wing, paint);
            _left.localScale = new Vector3(-1, 1, 1);
            _left.localPosition = _right.localPosition = Vector3.up * .066f;
            _tongue = Part(parent, tongue, paint);
            _tongue.gameObject.SetActive(false);
        }

        private static Transform Part(Transform parent, Mesh mesh, Material paint)
        {
            var obj = new GameObject(mesh.name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return obj.transform;
        }

        // The base model already has a dangling tongue. Retract it for the
        // duration of the strike, including when a catch is cut short.
        private void SetTongue(Transform bone)
        {
            if (_restingTongue == bone) return;
            if (_restingTongue) _restingTongue.localScale = _restScale;
            _restingTongue = bone;
            if (!bone) return;
            _restScale = bone.localScale;
            bone.localScale = _restScale * .01f;
        }

        internal void Hide()
        {
            SetTongue(null);
            if (_body.gameObject.activeSelf) _body.gameObject.SetActive(false);
            if (_tongue.gameObject.activeSelf) _tongue.gameObject.SetActive(false);
        }

        internal void Pose(Vector3 position, float time, PlayerCapture eater, float progress)
        {
            if (!_body.gameObject.activeSelf) _body.gameObject.SetActive(true);
            SetTongue(eater ? eater.RestingTongue : null);
            if (_tongue.gameObject.activeSelf != (bool)eater) _tongue.gameObject.SetActive(eater);
            if (eater)
            {
                Vector3 start = eater.Mouth;
                Vector3 delta = position - start;
                float length = delta.magnitude;
                if (length < .001f || length > 4f) { Hide(); return; }
                float reach = progress < .4f ? Mathf.SmoothStep(0f, 1f, progress / .4f)
                    : Mathf.SmoothStep(1f, 0f, (progress - .4f) / .6f);
                _tongue.SetPositionAndRotation(start, Quaternion.LookRotation(delta));
                _tongue.localScale = new Vector3(1, 1, Mathf.Max(.001f, reach * length));
                if (progress >= .4f) position = start + delta * reach;
            }
            float size = eater ? Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.6f, 1f, progress)) : 1f;
            _body.localScale = new Vector3(size, size, size);
            _body.SetPositionAndRotation(position, Quaternion.Euler(8f * Mathf.Sin(time*4f),
                time*93f + 32f*Mathf.Sin(time*1.6f), 9f*Mathf.Cos(time*3f)));
            float flap = 22f + 42f * Mathf.Sin(time * 73f);
            _left.localRotation = Quaternion.Euler(0, 0, -flap);
            _right.localRotation = Quaternion.Euler(0, 0, flap);
        }
    }
}
