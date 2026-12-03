using System;

namespace DestroyAMountain.Gameplay
{
    /// <summary>Every number that upgrades, research and game modes can change.</summary>
    public enum ProgressionStat
    {
        /// <summary>Multiplier on tool damage.</summary>
        Damage = 0,
        /// <summary>Multiplier on swings per second (continuous tools: extra damage).</summary>
        SwingSpeed = 1,
        /// <summary>Extra spill radius in voxels (area of each hit).</summary>
        Area = 2,
        /// <summary>Chance [0,1] that a hit is critical.</summary>
        CritChance = 3,
        /// <summary>Damage multiplier of a critical hit.</summary>
        CritMultiplier = 4,
        /// <summary>Resources gained per unit mined (all materials).</summary>
        Yield = 5,
        /// <summary>Extra resource multiplier for uncommon-or-rarer materials ("luck").</summary>
        RareYield = 6,
        /// <summary>Multiplier on coins per unit sold.</summary>
        CoinValue = 7,
        /// <summary>Multiplier on automation damage per second.</summary>
        AutomationRate = 8,
        /// <summary>Multiplier on miner prices (&lt; 1 = discount).</summary>
        MinerPrice = 9,
        /// <summary>Multiplier on tool prices (&lt; 1 = discount).</summary>
        ToolPrice = 10,
        /// <summary>Fraction [0,1] of automation that keeps working while the game is closed.</summary>
        OfflineEfficiency = 11,
        /// <summary>Maximum hours of offline progress.</summary>
        OfflineHours = 12,
        /// <summary>&gt; 0 sells resources automatically as they are mined.</summary>
        AutoSell = 13,
    }

    public enum ModifierOp
    {
        Add = 0,
        Multiply = 1,
    }

    /// <summary>One change to one stat. Upgrades apply it once per level (Add: value × level, Multiply: value ^ level).</summary>
    [Serializable]
    public struct StatModifier
    {
        public ProgressionStat Stat;
        public ModifierOp Op;
        public double Value;

        public StatModifier(ProgressionStat stat, ModifierOp op, double value)
        {
            Stat = stat;
            Op = op;
            Value = value;
        }

        public static StatModifier Add(ProgressionStat stat, double value) => new StatModifier(stat, ModifierOp.Add, value);
        public static StatModifier Mul(ProgressionStat stat, double value) => new StatModifier(stat, ModifierOp.Multiply, value);
    }

    /// <summary>
    /// Final stat values: <c>(base + Σ add) × Π multiply</c>. Rebuilt from scratch whenever something is bought,
    /// so there is no drift and loading a save always reproduces the same numbers.
    /// </summary>
    public sealed class StatBlock
    {
        public static readonly int Count = Enum.GetValues(typeof(ProgressionStat)).Length;

        private readonly double[] _add = new double[Count];
        private readonly double[] _mul = new double[Count];

        public StatBlock() => Clear();

        public static double BaseValue(ProgressionStat stat)
        {
            switch (stat)
            {
                case ProgressionStat.Area:
                case ProgressionStat.CritChance:
                case ProgressionStat.OfflineEfficiency:
                case ProgressionStat.OfflineHours:
                case ProgressionStat.AutoSell:
                    return 0;
                case ProgressionStat.CritMultiplier:
                    return 2;
                default:
                    return 1;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                _add[i] = 0;
                _mul[i] = 1;
            }
        }

        public void Apply(StatModifier m, int times = 1)
        {
            if (times <= 0) return;
            int i = (int)m.Stat;
            if (m.Op == ModifierOp.Add) _add[i] += m.Value * times;
            else _mul[i] *= Math.Pow(m.Value, times);
        }

        public double Get(ProgressionStat stat)
        {
            int i = (int)stat;
            double v = (BaseValue(stat) + _add[i]) * _mul[i];
            switch (stat)
            {
                case ProgressionStat.CritChance:
                case ProgressionStat.OfflineEfficiency:
                    return Math.Max(0, Math.Min(1, v));
                default:
                    return Math.Max(0, v);
            }
        }

        public double this[ProgressionStat stat] => Get(stat);
    }
}
