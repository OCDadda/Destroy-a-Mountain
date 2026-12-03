using System;
using System.Collections.Generic;

namespace DestroyAMountain.Gameplay
{
    /// <summary>A workshop upgrade bought level by level. Applies to every tool.</summary>
    [Serializable]
    public sealed class UpgradeDefinitionData
    {
        public string Id;
        public string NameKey;
        /// <summary>Optional flavor text key; the shop always shows the generated effect text.</summary>
        public string DescriptionKey;
        /// <summary>Modifier applied once per level.</summary>
        public StatModifier Effect;
        public double BaseCost;
        /// <summary>Price of level n = BaseCost × CostGrowth^n.</summary>
        public double CostGrowth = 1.5;
        public int MaxLevel = 50;
        /// <summary>Hidden until the player owns a tool of at least this tier.</summary>
        public int RequiredToolTier;
        /// <summary>Hidden until the player owns at least one miner.</summary>
        public bool RequiresAutomation;

        public double CostOfLevel(int currentLevel) => BaseCost * Math.Pow(CostGrowth, currentLevel);
    }

    public enum TechCategory
    {
        Mining = 0,
        Economy = 1,
        Automation = 2,
        Exploration = 3,
        Engineering = 4,
    }

    /// <summary>One-time research with prerequisites.</summary>
    [Serializable]
    public sealed class TechNodeData
    {
        public string Id;
        public string NameKey;
        public string DescriptionKey;
        public TechCategory Category;
        public double Cost;
        public string[] Requires = Array.Empty<string>();
        public StatModifier[] Effects = Array.Empty<StatModifier>();
    }

    /// <summary>
    /// An automatic miner. Miners are aggregated numbers (count × damage per second), never GameObjects per
    /// unit: the runtime turns their damage into budgeted <c>RemoveUnitsOperation</c>s.
    /// </summary>
    [Serializable]
    public sealed class MinerDefinitionData
    {
        public string Id;
        public string NameKey;
        /// <summary>Damage per second of one miner (1 damage removes 1 unit of dirt).</summary>
        public double DamagePerSecond;
        public double BaseCost;
        public double CostGrowth = 1.15;
        /// <summary>Hidden until the player owns a tool of at least this tier.</summary>
        public int RequiredToolTier;

        public double CostOfNext(int owned) => BaseCost * Math.Pow(CostGrowth, owned);
    }

    /// <summary>Default upgrades, research and miners. Starting points tuned with <see cref="ProgressionSimulator"/>.</summary>
    public static class ProgressionCatalog
    {
        public static List<UpgradeDefinitionData> DefaultUpgrades() => new List<UpgradeDefinitionData>
        {
            Up("sharpening", StatModifier.Add(ProgressionStat.Damage, 0.10), 30, 1.6, 50),
            Up("grip", StatModifier.Add(ProgressionStat.SwingSpeed, 0.05), 120, 1.9, 15),
            Up("trading", StatModifier.Add(ProgressionStat.CoinValue, 0.05), 200, 1.6, 40),
            Up("critical", StatModifier.Add(ProgressionStat.CritChance, 0.02), 1_500, 1.7, 25, tier: 2),
            Up("luck", StatModifier.Add(ProgressionStat.RareYield, 0.05), 2_500, 1.65, 40, tier: 2),
            Up("shockwave", StatModifier.Add(ProgressionStat.Area, 1), 25_000, 14, 4, tier: 3),
            Up("overclock", StatModifier.Add(ProgressionStat.AutomationRate, 0.05), 3_000, 1.6, 60, automation: true),
        };

        public static List<TechNodeData> DefaultTech() => new List<TechNodeData>
        {
            // Mining
            Tech("mining_technique", TechCategory.Mining, 1_500, new string[0], StatModifier.Mul(ProgressionStat.Damage, 1.5)),
            Tech("reinforced_alloys", TechCategory.Mining, 2_000_000, new[] { "mining_technique" }, StatModifier.Mul(ProgressionStat.Damage, 1.5)),
            Tech("weak_points", TechCategory.Mining, 50_000_000, new[] { "reinforced_alloys" }, StatModifier.Add(ProgressionStat.CritMultiplier, 1)),
            Tech("advanced_metallurgy", TechCategory.Mining, 5_000_000_000, new[] { "weak_points" }, StatModifier.Mul(ProgressionStat.Damage, 1.5)),
            Tech("molecular_edge", TechCategory.Mining, 500_000_000_000, new[] { "advanced_metallurgy" }, StatModifier.Mul(ProgressionStat.Damage, 2)),
            // Economy
            Tech("conveyor_belt", TechCategory.Economy, 600, new string[0], StatModifier.Add(ProgressionStat.AutoSell, 1)),
            Tech("mining_contracts", TechCategory.Economy, 60_000, new[] { "conveyor_belt" }, StatModifier.Mul(ProgressionStat.CoinValue, 1.25)),
            Tech("ore_exchange", TechCategory.Economy, 500_000_000, new[] { "mining_contracts" }, StatModifier.Mul(ProgressionStat.CoinValue, 1.5)),
            Tech("global_market", TechCategory.Economy, 200_000_000_000, new[] { "ore_exchange" }, StatModifier.Mul(ProgressionStat.CoinValue, 2)),
            // Automation
            Tech("logistics", TechCategory.Automation, 30_000, new string[0], StatModifier.Mul(ProgressionStat.AutomationRate, 1.5)),
            Tech("night_shift", TechCategory.Automation, 150_000, new[] { "logistics" },
                StatModifier.Add(ProgressionStat.OfflineEfficiency, 0.5), StatModifier.Add(ProgressionStat.OfflineHours, 8)),
            Tech("assembly_line", TechCategory.Automation, 100_000_000, new[] { "logistics" }, StatModifier.Mul(ProgressionStat.MinerPrice, 0.75)),
            Tech("smart_drills", TechCategory.Automation, 3_000_000_000, new[] { "assembly_line" }, StatModifier.Mul(ProgressionStat.AutomationRate, 2)),
            Tech("autonomous_fleet", TechCategory.Automation, 300_000_000_000, new[] { "smart_drills" }, StatModifier.Mul(ProgressionStat.AutomationRate, 2)),
            // Exploration
            Tech("prospector_instinct", TechCategory.Exploration, 15_000, new string[0], StatModifier.Add(ProgressionStat.RareYield, 0.5)),
            Tech("geology", TechCategory.Exploration, 15_000_000, new[] { "prospector_instinct" }, StatModifier.Mul(ProgressionStat.Yield, 1.25)),
            Tech("deep_scanner", TechCategory.Exploration, 10_000_000_000, new[] { "geology" }, StatModifier.Add(ProgressionStat.RareYield, 1)),
            // Engineering
            Tech("ergonomic_handle", TechCategory.Engineering, 4_000, new string[0], StatModifier.Mul(ProgressionStat.SwingSpeed, 1.15)),
            Tech("supplier_discount", TechCategory.Engineering, 500_000, new[] { "ergonomic_handle" }, StatModifier.Mul(ProgressionStat.ToolPrice, 0.8)),
            Tech("seismic_charges", TechCategory.Engineering, 200_000_000, new[] { "supplier_discount" }, StatModifier.Add(ProgressionStat.Area, 1)),
            Tech("hydraulics", TechCategory.Engineering, 20_000_000_000, new[] { "seismic_charges" }, StatModifier.Mul(ProgressionStat.SwingSpeed, 1.25)),
        };

        public static List<MinerDefinitionData> DefaultMiners() => new List<MinerDefinitionData>
        {
            Miner("drone", 0.5, 250, 1),
            Miner("mine_cart", 3, 10_000, 2),
            Miner("drill_rig", 18, 400_000, 3),
            Miner("excavator", 110, 16_000_000, 4),
            Miner("tunnel_borer", 650, 640_000_000, 5),
            Miner("mining_mech", 4_000, 12_000_000_000, 6),
            Miner("orbital_drill", 24_000, 1_000_000_000_000, 7),
            Miner("nanite_swarm", 150_000, 40_000_000_000_000, 7),
        };

        private static UpgradeDefinitionData Up(string id, StatModifier effect, double baseCost, double growth, int maxLevel,
            int tier = 0, bool automation = false) =>
            new UpgradeDefinitionData
            {
                Id = id, NameKey = "upgrade." + id, Effect = effect,
                BaseCost = baseCost, CostGrowth = growth, MaxLevel = maxLevel, RequiredToolTier = tier, RequiresAutomation = automation,
            };

        private static TechNodeData Tech(string id, TechCategory category, double cost, string[] requires, params StatModifier[] effects) =>
            new TechNodeData
            {
                Id = id, NameKey = "tech." + id, Category = category, Cost = cost,
                Requires = requires, Effects = effects,
            };

        private static MinerDefinitionData Miner(string id, double dps, double cost, int tier) =>
            new MinerDefinitionData { Id = id, NameKey = "miner." + id, DamagePerSecond = dps, BaseCost = cost, RequiredToolTier = tier };
    }
}
