using System.Text;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Localization;

namespace DestroyAMountain.UI
{
    /// <summary>Turns stat modifiers into short localized effect texts ("+10% damage", "×1.5 sell value").</summary>
    public static class StatText
    {
        public static string Key(ProgressionStat stat)
        {
            switch (stat)
            {
                case ProgressionStat.Damage: return "stat.damage";
                case ProgressionStat.SwingSpeed: return "stat.swing_speed";
                case ProgressionStat.Area: return "stat.area";
                case ProgressionStat.CritChance: return "stat.crit_chance";
                case ProgressionStat.CritMultiplier: return "stat.crit_multiplier";
                case ProgressionStat.Yield: return "stat.yield";
                case ProgressionStat.RareYield: return "stat.rare_yield";
                case ProgressionStat.CoinValue: return "stat.coin_value";
                case ProgressionStat.AutomationRate: return "stat.automation_rate";
                case ProgressionStat.MinerPrice: return "stat.miner_price";
                case ProgressionStat.ToolPrice: return "stat.tool_price";
                case ProgressionStat.OfflineEfficiency: return "stat.offline_efficiency";
                case ProgressionStat.OfflineHours: return "stat.offline_hours";
                default: return "stat.auto_sell";
            }
        }

        /// <param name="times">Levels (upgrades) - 1 for research.</param>
        public static string Describe(StatModifier m, int times, Localizer loc)
        {
            var nf = loc.Numbers;
            string name = loc.Get(Key(m.Stat));
            if (m.Stat == ProgressionStat.AutoSell) return name;
            if (m.Op == ModifierOp.Multiply)
            {
                double f = System.Math.Pow(m.Value, times);
                if (f < 1) return "-" + nf.Decimal((1 - f) * 100, 0) + "% " + name;
                return "×" + nf.Decimal(f, f < 10 ? 2 : 1).TrimEnd('0').TrimEnd(',', '.') + " " + name;
            }
            double v = m.Value * times;
            switch (m.Stat)
            {
                case ProgressionStat.Area: return "+" + nf.Decimal(v, 0) + " " + name;
                case ProgressionStat.OfflineHours: return "+" + nf.Decimal(v, 0) + "h " + name;
                case ProgressionStat.CritMultiplier: return "+" + nf.Decimal(v * 100, 0) + "% " + name;
                default: return "+" + nf.Decimal(v * 100, v * 100 < 10 && v * 100 % 1 != 0 ? 1 : 0) + "% " + name;
            }
        }

        public static string Describe(StatModifier[] effects, Localizer loc)
        {
            if (effects == null || effects.Length == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < effects.Length; i++)
            {
                if (i > 0) sb.Append(" · ");
                sb.Append(Describe(effects[i], 1, loc));
            }
            return sb.ToString();
        }
    }
}
