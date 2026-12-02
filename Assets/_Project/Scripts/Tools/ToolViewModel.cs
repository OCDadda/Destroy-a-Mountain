using DestroyAMountain.Gameplay;
using UnityEngine;

namespace DestroyAMountain.Tools
{
    /// <summary>
    /// Placeholder first-person tool model built from primitives (handle + head) with a procedural
    /// swing animation. Phase 4 replaces the primitives with real models; the swing API stays.
    /// </summary>
    public sealed class ToolViewModel : MonoBehaviour
    {
        private Transform _pivot;
        private Material _headMat;
        private Material _handleMat;
        private float _swingT = 1f;
        private float _swingDuration = 0.25f;
        private float _bob;

        public void Build(Transform cameraTransform, Material litTemplate)
        {
            transform.SetParent(cameraTransform, false);
            transform.localPosition = new Vector3(0.42f, -0.38f, 0.65f);
            transform.localRotation = Quaternion.identity;

            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(transform, false);

            _handleMat = litTemplate != null ? new Material(litTemplate) { mainTexture = null, color = new Color(0.45f, 0.30f, 0.16f) } : null;
            _headMat = litTemplate != null ? new Material(litTemplate) { mainTexture = null } : null;

            var handle = Part(PrimitiveType.Cube, _handleMat, new Vector3(0f, 0.18f, 0f), new Vector3(0.05f, 0.62f, 0.05f));
            handle.name = "Handle";
            var head = Part(PrimitiveType.Cube, _headMat, new Vector3(0f, 0.47f, 0f), new Vector3(0.46f, 0.07f, 0.09f));
            head.name = "Head";
            _pivot.localRotation = Quaternion.Euler(10f, -15f, 25f);
        }

        private GameObject Part(PrimitiveType type, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_pivot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mat != null) r.sharedMaterial = mat;
            return go;
        }

        public void SetTool(ToolDefinitionData tool)
        {
            if (_headMat != null) _headMat.color = new Color32(tool.R, tool.G, tool.B, 255);
            _swingDuration = Mathf.Clamp(0.9f / Mathf.Max(0.5f, tool.HitsPerSecond), 0.08f, 0.5f);
        }

        public void Swing() => _swingT = 0f;

        public void SetVisible(bool visible)
        {
            if (_pivot != null && _pivot.gameObject.activeSelf != visible) _pivot.gameObject.SetActive(visible);
        }

        private void Update()
        {
            if (_pivot == null) return;
            _swingT = Mathf.Min(1f, _swingT + Time.deltaTime / _swingDuration);
            // Fast strike down, slower recovery.
            float strike = _swingT < 0.35f ? Mathf.SmoothStep(0f, 1f, _swingT / 0.35f) : Mathf.SmoothStep(1f, 0f, (_swingT - 0.35f) / 0.65f);
            _bob += Time.deltaTime;
            float idle = Mathf.Sin(_bob * 1.7f) * 1.2f;
            _pivot.localRotation = Quaternion.Euler(10f + strike * 75f + idle, -15f + strike * 10f, 25f - strike * 15f);
        }
    }
}
