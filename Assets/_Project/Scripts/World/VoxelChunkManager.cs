using System.Collections.Generic;
using System.Diagnostics;
using DestroyAMountain.Mountain;
using DestroyAMountain.Voxels;
using UnityEngine;

namespace DestroyAMountain.World
{
    /// <summary>
    /// Keeps chunk meshes in sync with voxel data:
    ///  - initial build in priority order (nearest to the player first), bounded by a per-frame time budget;
    ///  - afterwards only dirty chunks are re-meshed (localized updates);
    ///  - colliders exist only within <see cref="colliderRadius"/> of the player.
    /// One GameObject per non-empty chunk (a few hundred for the Billion Mountain), never per voxel.
    /// </summary>
    public sealed class VoxelChunkManager : MonoBehaviour
    {
        [Tooltip("Milliseconds per frame spent meshing during normal play.")]
        public float frameBudgetMs = 4f;
        [Tooltip("Milliseconds per frame spent meshing while the loading screen is visible.")]
        public float loadingBudgetMs = 30f;
        public float colliderRadius = 72f;

        private readonly GreedyMesher _mesher = new GreedyMesher();
        private readonly VoxelMeshData _meshData = new VoxelMeshData();
        private readonly Dictionary<int, VoxelChunkView> _views = new Dictionary<int, VoxelChunkView>();
        private readonly Stack<VoxelChunkView> _pool = new Stack<VoxelChunkView>();
        private readonly List<VoxelChunk> _initialQueue = new List<VoxelChunk>();
        private int _initialCursor;
        private MountainWorld _world;
        private Material _material;
        private Transform _focus;
        private float _nextColliderCheck;

        public bool IsInitialBuildComplete => _world != null && _initialCursor >= _initialQueue.Count;
        public float InitialProgress => _initialQueue.Count == 0 ? 1f : (float)_initialCursor / _initialQueue.Count;
        public int ViewCount => _views.Count;
        public int PendingDirty => _world == null ? 0 : _world.Voxels.DirtyCount;
        public bool Loading { get; set; }

        public void Initialize(MountainWorld world, Material material, Transform focus, Vector3 focusHint)
        {
            _world = world;
            _material = material;
            _focus = focus;
            _mesher.AtlasWidth = MaterialAtlas.Width;

            _initialQueue.Clear();
            _initialQueue.AddRange(world.Voxels.Chunks());
            _initialQueue.Sort((a, b) => DistanceSq(a, focusHint).CompareTo(DistanceSq(b, focusHint)));
            _initialCursor = 0;
            // Initial build covers everything; discard dirty marks produced by save loading.
            while (world.Voxels.TryDequeueDirty(out _)) { }
        }

        private static float DistanceSq(VoxelChunk c, Vector3 p)
        {
            var o = c.Origin;
            float h = VoxelChunk.Size * 0.5f;
            var center = new Vector3(o.X + h, o.Y + h, o.Z + h);
            return (center - p).sqrMagnitude;
        }

        private void Update()
        {
            if (_world == null) return;
            var sw = Stopwatch.StartNew();
            double budget = Loading ? loadingBudgetMs : frameBudgetMs;

            // Dirty chunks first: gameplay feedback must never wait behind the initial build.
            while (sw.Elapsed.TotalMilliseconds < budget && _world.Voxels.TryDequeueDirty(out var dirty))
                Rebuild(dirty);

            while (sw.Elapsed.TotalMilliseconds < budget && _initialCursor < _initialQueue.Count)
                Rebuild(_initialQueue[_initialCursor++]);

            if (Time.unscaledTime >= _nextColliderCheck)
            {
                _nextColliderCheck = Time.unscaledTime + 0.25f;
                UpdateColliders();
            }
        }

        /// <summary>Synchronously rebuilds everything (used after loading a save in place).</summary>
        public void RebuildAllNow()
        {
            if (_world == null) return;
            while (_world.Voxels.TryDequeueDirty(out var c)) Rebuild(c);
        }

        private void Rebuild(VoxelChunk chunk)
        {
            int slot = _world.Voxels.ChunkSlot(chunk.Coord.X, chunk.Coord.Y, chunk.Coord.Z);
            _mesher.Build(_world.Voxels, chunk, _meshData);
            _views.TryGetValue(slot, out var view);

            if (_meshData.QuadCount == 0)
            {
                if (view != null)
                {
                    view.SetColliderWanted(false);
                    view.gameObject.SetActive(false);
                    _views.Remove(slot);
                    _pool.Push(view);
                }
                return;
            }

            if (view == null)
            {
                view = _pool.Count > 0 ? _pool.Pop() : CreateView();
                view.gameObject.SetActive(true);
                view.Bind(chunk);
                _views[slot] = view;
            }
            view.Upload(_meshData);
            if (_focus != null) view.SetColliderWanted(IsNear(chunk, _focus.position));
        }

        private VoxelChunkView CreateView()
        {
            var go = new GameObject("Chunk", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.isStatic = false;
            var view = go.AddComponent<VoxelChunkView>();
            view.Initialize(_material);
            return view;
        }

        private bool IsNear(VoxelChunk chunk, Vector3 p) => DistanceSq(chunk, p) <= (colliderRadius + VoxelChunk.Size) * (colliderRadius + VoxelChunk.Size);

        private void UpdateColliders()
        {
            if (_focus == null) return;
            var p = _focus.position;
            foreach (var kv in _views) kv.Value.SetColliderWanted(IsNear(kv.Value.Chunk, p));
        }

        public void SetFocus(Transform focus) => _focus = focus;
    }
}
