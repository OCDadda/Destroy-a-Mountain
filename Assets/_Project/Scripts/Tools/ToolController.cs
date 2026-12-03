using DestroyAMountain.Bootstrap;
using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mining;
using DestroyAMountain.Mountain;
using DestroyAMountain.Player;
using DestroyAMountain.Voxels;
using DestroyAMountain.World;
using UnityEngine;

namespace DestroyAMountain.Tools
{
    /// <summary>
    /// Uses the equipped tool: targets voxels with an exact voxel raycast, applies damage through
    /// <see cref="DestructionService"/> (the only path that changes the counter) and triggers feedback.
    /// </summary>
    public sealed class ToolController : MonoBehaviour
    {
        private GameSession _session;
        private GameInput _input;
        private CameraDirector _cameras;
        private TargetHighlighter _highlighter;
        private ImpactEffects _effects;
        private ToolViewModel _viewModel;
        private float _cooldown;

        public bool HasTarget { get; private set; }
        public Int3 Target { get; private set; }
        public byte TargetMaterial { get; private set; }
        public int TargetRemaining { get; private set; }
        public int TargetCapacity { get; private set; }

        /// <summary>Temporary damage multiplier on top of progression (events, abilities). 1 = none.</summary>
        public double DamageMultiplier { get; set; } = 1.0;
        /// <summary>True when the target needs a better tool.</summary>
        public bool TargetTooHard { get; private set; }
        public bool LastHitCritical { get; private set; }

        public void Initialize(GameSession session, GameInput input, CameraDirector cameras, TargetHighlighter highlighter,
            ImpactEffects effects, ToolViewModel viewModel)
        {
            _session = session;
            _input = input;
            _cameras = cameras;
            _highlighter = highlighter;
            _effects = effects;
            _viewModel = viewModel;
            _session.Bus.Subscribe<ToolChangedEvent>(OnToolChanged);
            OnToolChanged(new ToolChangedEvent(session.CurrentTool));
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Bus.Unsubscribe<ToolChangedEvent>(OnToolChanged);
        }

        private void OnToolChanged(ToolChangedEvent e)
        {
            if (_viewModel != null) _viewModel.SetTool(e.Tool);
            _cooldown = 0f;
        }

        private void Update()
        {
            if (_session == null) return;

            int slot = _input.SlotPressed();
            if (slot >= 0) _session.SelectTool(slot);
            if (_input.NextToolPressed) _session.CycleTool(1);
            if (_input.PrevToolPressed) _session.CycleTool(-1);

            bool active = _cameras.Mode == CameraMode.FirstPerson && Cursor.lockState == CursorLockMode.Locked;
            if (_viewModel != null) _viewModel.SetVisible(_cameras.Mode == CameraMode.FirstPerson);
            _cooldown -= Time.deltaTime;

            var tool = _session.CurrentTool;
            VoxelRayHit hit = default;
            HasTarget = active && Acquire(tool, out hit);
            if (!HasTarget)
            {
                _highlighter.Hide();
                return;
            }

            Target = hit.Voxel;
            var progression = _session.Progression;
            TargetTooHard = !progression.CanMine(tool, TargetMaterial);
            _highlighter.Show(new Vector3(hit.Voxel.X, hit.Voxel.Y, hit.Voxel.Z),
                TargetCapacity > 0 ? (float)TargetRemaining / TargetCapacity : 1f, TargetTooHard);

            if (!_input.FireHeld) return;

            double damage;
            bool critical = false;
            if (tool.Mode == ToolUseMode.Continuous)
            {
                // Continuous tools use the average crit bonus: a crit roll every frame would only add noise.
                damage = progression.ToolDamage(tool) * progression.ExpectedCritFactor * Time.deltaTime;
                if (_cooldown <= 0f)
                {
                    _cooldown = 0.08f;
                    if (_viewModel != null) _viewModel.Swing();
                }
            }
            else
            {
                if (_cooldown > 0f) return;
                _cooldown = 1f / Mathf.Max(0.1f, (float)progression.ToolHitsPerSecond(tool));
                damage = progression.RollHitDamage(tool, progression.ToolDamage(tool), Random.value, out critical);
                if (_viewModel != null) _viewModel.Swing();
            }

            LastHitCritical = critical;
            Strike(tool, hit, damage * DamageMultiplier, critical);
        }

        private bool Acquire(ToolDefinitionData tool, out VoxelRayHit hit)
        {
            var cam = _cameras.Camera.transform;
            var o = cam.position;
            var d = cam.forward;
            if (!VoxelRaycast.Cast(_session.World.Voxels, o.x, o.y, o.z, d.x, d.y, d.z, tool.Reach, out hit)) return false;
            if (!_session.World.Voxels.TryLocate(hit.Voxel.X, hit.Voxel.Y, hit.Voxel.Z, out var chunk, out int idx)) return false;
            TargetMaterial = chunk.CurrentMaterial(idx);
            TargetRemaining = chunk.RemainingAt(idx);
            TargetCapacity = chunk.Capacity(idx);
            return true;
        }

        private void Strike(ToolDefinitionData tool, VoxelRayHit hit, double damage, bool critical)
        {
            _session.Destruction.SpillRadius = _session.Progression.ToolSpillRadius(tool);
            _session.Destruction.ToolTier = tool.Tier;
            var result = _session.Destruction.Hit(hit.Voxel, damage, MiningSource.Player);
            if (!result.HitSolid) return;
            if (result.TooHard)
            {
                _session.ReportTooHard(result.Material);
                var c = _cameras.Camera.transform;
                _effects.Hit(c.position + c.forward * hit.Distance, -c.forward, new Color(0.6f, 0.6f, 0.6f), false);
                return;
            }

            _session.AddStat("hits", 1);
            if (result.VoxelDestroyed) _session.AddStat("voxels_destroyed", 1);

            var cam = _cameras.Camera.transform;
            Vector3 point = cam.position + cam.forward * hit.Distance;
            var n = new Vector3(hit.Normal.X, hit.Normal.Y, hit.Normal.Z);
            if (n == Vector3.zero) n = -cam.forward;
            _effects.Hit(point, n, MaterialAtlas.ColorOf(_session.World.Materials, result.Material), result.VoxelDestroyed);
            if (critical) _cameras.Shake(0.08f);
            if (result.VoxelDestroyed)
            {
                _cameras.Shake(0.12f);
                if (_session.TryAnnounceRare(result.Material)) _cameras.Shake(0.25f);
            }
        }
    }
}
