using System;
using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mountain;

namespace DestroyAMountain.Streamer
{
    /// <summary>
    /// The real implementation of <see cref="IStreamerActionContext"/> over the mountain and the progression. Pure C#
    /// (testable): Unity-only effects (camera shake, HUD text, where the player looks) come in as callbacks.
    /// Every mountain edit goes through <see cref="MountainEditService"/> (budgeted scheduler) with
    /// <see cref="MiningSource.External"/>, so viewer destruction pays the streamer only in modes that allow it.
    /// </summary>
    public sealed class StreamerWorldContext : IStreamerActionContext
    {
        private readonly MountainWorld _world;
        private readonly MountainEditService _edits;
        private readonly ProgressionService _progression;
        private readonly Func<double> _clock;

        public BuffTracker Buffs { get; } = new BuffTracker();
        /// <summary>Coins earned per second right now (HUD meter); used by INCOME_BONUS.</summary>
        public Func<double> CoinRate;
        /// <summary>Voxel the player is looking at, if any (EXPLOSION aims there).</summary>
        public Func<Int3?> FocusPoint;
        public Action<float> Shake;
        /// <summary>Receives a localization key and its arguments (numbers as long, names as string).</summary>
        public Action<string, object[]> Announcer;

        public StreamerWorldContext(MountainWorld world, MountainEditService edits, ProgressionService progression, Func<double> clock)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _progression = progression ?? throw new ArgumentNullException(nameof(progression));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            // Warm the sphere caches of the action radii now, so the first explosion/laser/avalanche during a live
            // does not pay for building them.
            DestroyAMountain.Voxels.SphereOffsets.Get(10);
            DestroyAMountain.Voxels.SphereOffsets.Get(18);
            DestroyAMountain.Voxels.SphereOffsets.Get(40);
        }

        public long InitialUnits => _world.State.InitialUnits;
        public double Now => _clock();

        /// <summary>Applies the active buffs to the progression. Call every frame.</summary>
        public void Tick()
        {
            double now = Now;
            _progression.ToolDamageBoost = Buffs.Multiplier(BuffKind.ToolDamage, now);
            _progression.AutomationBoost = Buffs.Multiplier(BuffKind.Automation, now);
        }

        /// <summary>Removes every viewer buff (emergency button / leaving Streamer Mode).</summary>
        public void ClearBuffs()
        {
            Buffs.Clear();
            _progression.ToolDamageBoost = 1;
            _progression.AutomationBoost = 1;
        }

        public long DestroyBlocks(long units, int radius)
        {
            units = Math.Min(units, _world.State.RemainingUnits);
            if (units <= 0) return 0;
            return _edits.RemoveAnywhere(units, MiningSource.External, radius) != null ? units : 0;
        }

        public long DestroyNearPlayer(long units, int radius)
        {
            units = Math.Min(units, _world.State.RemainingUnits);
            if (units <= 0) return 0;
            var p = FocusPoint?.Invoke();
            if (p.HasValue) return _edits.RemoveAround(p.Value, units, MiningSource.External, radius) != null ? units : 0;
            return _edits.RemoveAnywhere(units, MiningSource.External, radius) != null ? units : 0;
        }

        public long Avalanche(long units, int piles)
        {
            units = Math.Min(units, _world.State.RemainingUnits);
            if (units <= 0) return 0;
            piles = Math.Max(1, Math.Min(12, piles));
            if (units < piles * 100L) piles = 1;
            long each = units / piles, queued = 0;
            for (int i = 0; i < piles; i++)
            {
                long u = i == piles - 1 ? units - each * (piles - 1) : each;
                if (_edits.RemoveAnywhere(u, MiningSource.External, 18) != null) queued += u;
            }
            return queued;
        }

        public long AddBlocks(long units) => units > 0 && _edits.AddUnits(units, MiningSource.External) != null ? units : 0;

        public long RestoreFraction(double fraction)
        {
            var s = _world.State;
            long missing = s.InitialUnits - s.RemainingUnits;
            if (missing <= 0) return 0;
            var op = _edits.RestoreFraction(fraction, MiningSource.External);
            return op == null ? 0 : Math.Min(missing, SafeMath.MulFactor(s.InitialUnits, Math.Min(1.0, fraction)));
        }

        public bool ResetMountain() => _edits.ResetMountain(MiningSource.External) != null;

        public bool AddBuff(BuffKind kind, double multiplier, double seconds)
        {
            bool ok = Buffs.Add(kind, multiplier, seconds, Now);
            if (ok) Tick();
            return ok;
        }

        public double GrantIncome(double seconds)
        {
            double rate = CoinRate?.Invoke() ?? 0;
            if (!(rate > 0) || !(seconds > 0)) return 0;
            double coins = rate * seconds;
            _progression.AddCoins(coins, countsAsIncome: false);
            return coins;
        }

        public void ShakeCamera(float intensity) => Shake?.Invoke(intensity);

        public void Announce(string localizationKey, params object[] args) => Announcer?.Invoke(localizationKey, args);
    }
}
