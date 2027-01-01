using UnityEngine;

namespace Chameleon.Camouflage
{
    // Reuse renderers when the player returns to the area. The wings pivot on their roots, independently of the body.
    internal sealed class FlyVisual
    {
        private readonly Transform _body, _left, _right;

        internal FlyVisual(Transform parent, Mesh body, Mesh wing, Material paint)
        {
            _body = Part(parent, body, paint);
            _left = Part(_body, wing, paint);
            _right = Part(_body, wing, paint);
            _left.localScale = new Vector3(-1, 1, 1);
            _left.localPosition = _right.localPosition = Vector3.up * .066f;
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

        internal void Hide()
        {
            if (_body.gameObject.activeSelf) _body.gameObject.SetActive(false);
        }

        internal void Pose(Vector3 position, float time)
        {
            if (!_body.gameObject.activeSelf) _body.gameObject.SetActive(true);
            _body.SetPositionAndRotation(position, Quaternion.Euler(8f * Mathf.Sin(time*4f),
                time*93f + 32f*Mathf.Sin(time*1.6f), 9f*Mathf.Cos(time*3f)));
            float flap = 22f + 42f * Mathf.Sin(time * 73f);
            _left.localRotation = Quaternion.Euler(0, 0, -flap);
            _right.localRotation = Quaternion.Euler(0, 0, flap);
        }
    }
}
