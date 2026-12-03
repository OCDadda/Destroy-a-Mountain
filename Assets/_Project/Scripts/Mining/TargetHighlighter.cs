using UnityEngine;

namespace DestroyAMountain.Mining
{
    /// <summary>
    /// Wireframe box around the targeted voxel. Its color shows the voxel's remaining units,
    /// so partial damage on high-capacity voxels (Billion Mountain: ~380 units each) is always visible.
    /// </summary>
    public sealed class TargetHighlighter : MonoBehaviour
    {
        private static readonly Vector3[] Path =
        {
            new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 0),
            new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1),
            new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1), new Vector3(0, 1, 1),
            new Vector3(0, 1, 0),
        };

        private LineRenderer _line;

        public void Build(Material lineMaterial)
        {
            _line = gameObject.AddComponent<LineRenderer>();
            _line.useWorldSpace = false;
            _line.positionCount = Path.Length;
            const float pad = 0.01f;
            for (int i = 0; i < Path.Length; i++)
                _line.SetPosition(i, Path[i] * (1f + 2f * pad) - Vector3.one * pad);
            _line.widthMultiplier = 0.025f;
            _line.numCornerVertices = 0;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            if (lineMaterial != null) _line.sharedMaterial = lineMaterial;
            gameObject.SetActive(false);
        }

        /// <param name="blocked">Target needs a better tool: drawn dark grey so it reads as "can't mine this yet".</param>
        public void Show(Vector3 voxelOrigin, float remainingFraction, bool blocked = false)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            transform.position = voxelOrigin;
            var c = blocked
                ? new Color(0.25f, 0.25f, 0.28f)
                : Color.Lerp(new Color(1f, 0.25f, 0.15f), Color.white, Mathf.Clamp01(remainingFraction));
            _line.startColor = c;
            _line.endColor = c;
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
