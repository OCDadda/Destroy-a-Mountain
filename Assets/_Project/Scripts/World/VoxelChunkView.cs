using DestroyAMountain.Voxels;
using UnityEngine;
using UnityEngine.Rendering;

namespace DestroyAMountain.World
{
    /// <summary>Renderer for one chunk. Pooled by <see cref="VoxelChunkManager"/>.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VoxelChunkView : MonoBehaviour
    {
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        private const MeshUpdateFlags Flags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontRecalculateBounds;

        private Mesh _mesh;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private MeshCollider _collider;
        private bool _colliderWanted;
        private bool _colliderStale;

        public VoxelChunk Chunk { get; private set; }
        public int QuadCount { get; private set; }

        public void Initialize(Material material)
        {
            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = ShadowCastingMode.On;
            _renderer.receiveShadows = true;
            _mesh = new Mesh { name = "VoxelChunk" };
            _mesh.MarkDynamic();
            _filter.sharedMesh = _mesh;
        }

        public void Bind(VoxelChunk chunk)
        {
            Chunk = chunk;
            var o = chunk.Origin;
            transform.localPosition = new Vector3(o.X, o.Y, o.Z);
            name = "Chunk " + chunk.Coord;
        }

        public void Upload(VoxelMeshData data)
        {
            int vc = data.Vertices.Count;
            int ic = data.Indices.Count;
            QuadCount = data.QuadCount;
            _mesh.Clear();
            _mesh.SetVertexBufferParams(vc, Layout);
            _mesh.SetVertexBufferData(data.Vertices, 0, 0, vc, 0, Flags);
            _mesh.SetIndexBufferParams(ic, IndexFormat.UInt32);
            _mesh.SetIndexBufferData(data.Indices, 0, 0, ic, Flags);
            _mesh.subMeshCount = 1;
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, ic, MeshTopology.Triangles), Flags);
            const float s = VoxelChunk.Size;
            _mesh.bounds = new Bounds(new Vector3(s * 0.5f, s * 0.5f, s * 0.5f), new Vector3(s, s, s));
            _colliderStale = true;
            if (_colliderWanted) RefreshCollider();
        }

        /// <summary>Colliders are only kept near the player (cooking is the expensive part of a rebuild).</summary>
        public void SetColliderWanted(bool wanted)
        {
            if (_colliderWanted == wanted) return;
            _colliderWanted = wanted;
            if (wanted) RefreshCollider();
            else if (_collider != null) _collider.enabled = false;
        }

        private void RefreshCollider()
        {
            if (_collider == null) _collider = gameObject.AddComponent<MeshCollider>();
            if (_colliderStale || !_collider.enabled)
            {
                _collider.sharedMesh = null;
                _collider.sharedMesh = QuadCount > 0 ? _mesh : null;
                _colliderStale = false;
            }
            _collider.enabled = QuadCount > 0;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
