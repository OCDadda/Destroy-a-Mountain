using System;
using System.Collections.Generic;
using DestroyAMountain.Mountain;

namespace DestroyAMountain.Gameplay
{
    public enum PurchaseResult
    {
        Ok = 0,
        NotEnoughCoins = 1,
        Locked = 2,
        MaxLevel = 3,
        AlreadyOwned = 4,
        Unknown = 5,
    }

    /// <summary>
    /// Economy and progression of one save: coins, inventory, owned tools, workshop upgrades, research and
    /// miners, plus the derived <see cref="Stats"/>. Pure C#: no Unity, no mountain mutation. Mined units come in
    /// through <see cref="Collect"/> (the runtime forwards <c>MountainState.Changed</c>), and the runtime asks
    /// this service for damage, area, automation rate and prices.
    /// </summary>
    public sealed class ProgressionService
    {
        private readonly HashSet<string> _ownedTools = new HashSet<string>();
        private readonly Dictionary<string, int> _upgradeLevels = new Dictionary<string, int>();
        private readonly HashSet<string> _tech = new HashSet<string>();
        private readonly Dictionary<string, int> _miners = new Dictionary<string, int>();

        public GameModeRules Rules { get; }
        public MaterialCatalog Materials { get; }
        public IReadOnlyList<ToolDefinitionData> Tools { get; }
        public IReadOnlyList<UpgradeDefinitionData> Upgrades { get; }
        public IReadOnlyList<TechNodeData> Tech { get; }
        public IReadOnlyList<MinerDefinitionData> Miners { get; }
        public Inventory Inventory { get; } = new Inventory();
        public StatBlock Stats { get; } = new StatBlock();

        public double Coins { get; private set; }
        public double TotalCoinsEarned { get; private set; }
        public double TotalResourcesCollected { get; private set; }
        public int HighestOwnedTier { get; private set; }
        public int TotalMiners { get; private set; }

        /// <summary>Raised after a purchase, a load or a reset (not on every coin change; UIs poll <see cref="Coins"/>).</summary>
        public event Action Changed;
        /// <summary>Raised when a tool is bought (UI notifications, auto-equip).</summary>
        public event Action<ToolDefinitionData> ToolBought;

        public ProgressionService(GameModeRules rules, MaterialCatalog materials, IReadOnlyList<ToolDefinitionData> tools,
            IReadOnlyList<UpgradeDefinitionData> upgrades = null, IReadOnlyList<TechNodeData> tech = null,
            IReadOnlyList<MinerDefinitionData> miners = null)
        {
            Rules = rules ?? GameModeRules.Classic();
            Materials = materials ?? throw new ArgumentNullException(nameof(materials));
            if (tools == null || tools.Count == 0) throw new ArgumentException("At least one tool is required", nameof(tools));
            Tools = tools;
            Upgrades = upgrades ?? ProgressionCatalog.DefaultUpgrades();
            Tech = tech ?? ProgressionCatalog.DefaultTech();
            Miners = miners ?? ProgressionCatalog.DefaultMiners();
            ResetToStart();
        }

        /// <summary>New game: starting coins, first tool only, nothing researched.</summary>
        public void ResetToStart()
        {
            Coins = Math.Max(0, Rules.StartingCoins);
            TotalCoinsEarned = 0;
            TotalResourcesCollected = 0;
            Inventory.Clear();
            _ownedTools.Clear();
            _upgradeLevels.Clear();
            _tech.Clear();
            _miners.Clear();
            _ownedTools.Add(Tools[0].Id);
            Recompute();
        }

        /// <summary>Rebuilds <see cref="Stats"/> and cached totals from owned things.</summary>
        public void Recompute()
        {
            Stats.Clear();
            foreach (var u in Upgrades) Stats.Apply(u.Effect, UpgradeLevel(u.Id));
            foreach (var t in Tech)
            {
                if (!_tech.Contains(t.Id) || t.Effects == null) continue;
                foreach (var e in t.Effects) Stats.Apply(e);
            }
            if (Rules.AutoSellFromStart) Stats.Apply(StatModifier.Add(ProgressionStat.AutoSell, 1));
            Stats.Apply(StatModifier.Mul(ProgressionStat.CoinValue, Rules.CoinMultiplier));
            Stats.Apply(StatModifier.Mul(ProgressionStat.AutomationRate, Rules.AutomationMultiplier));

            HighestOwnedTier = 0;
            foreach (var t in Tools) if (_ownedTools.Contains(t.Id)) HighestOwnedTier = Math.Max(HighestOwnedTier, t.Tier);
            TotalMiners = 0;
            foreach (var kv in _miners) TotalMiners += kv.Value;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ income

        public bool AutoSell => Stats[ProgressionStat.AutoSell] > 0;

        /// <summary>Resources gained per unit of the material (yield, luck and source multiplier).</summary>
        public double YieldOf(byte material, MiningSource source)
        {
            var def = Materials.Get(material);
            double reward = Rules.RewardFor(source);
            if (def == null || reward <= 0) return 0;
            double y = Stats[ProgressionStat.Yield] * reward;
            if (def.Rarity >= MaterialRarity.Uncommon) y *= Stats[ProgressionStat.RareYield];
            return y;
        }

        /// <summary>Coins for one resource of the material when sold.</summary>
        public double SellValueOf(byte material)
        {
            var def = Materials.Get(material);
            return def == null ? 0 : def.CoinValuePerUnit * Stats[ProgressionStat.CoinValue];
        }

        /// <summary>
        /// Credits units removed from the mountain. Returns the resources gained (already sold when auto-sell is on).
        /// </summary>
        public double Collect(byte material, long units, MiningSource source) => Collect(material, (double)units, source);

        /// <summary>Fractional variant (balancing simulator).</summary>
        public double Collect(byte material, double units, MiningSource source)
        {
            if (!(units > 0) || material == 0) return 0;
            double amount = units * YieldOf(material, source);
            if (!(amount > 0)) return 0;
            TotalResourcesCollected += amount;
            if (AutoSell) AddCoins(amount * SellValueOf(material));
            else Inventory.Add(material, amount);
            return amount;
        }

        public double InventoryValue
        {
            get
            {
                double v = 0;
                foreach (var m in Materials.All) v += Inventory.Get(m.Id) * SellValueOf(m.Id);
                return v;
            }
        }

        public double SellMaterial(byte material)
        {
            double coins = Inventory.TakeAll(material) * SellValueOf(material);
            AddCoins(coins);
            return coins;
        }

        public double SellAll()
        {
            double coins = 0;
            foreach (var m in Materials.All) coins += Inventory.TakeAll(m.Id) * SellValueOf(m.Id);
            AddCoins(coins);
            return coins;
        }

        /// <param name="countsAsIncome">False for bonuses sized from the income itself (viewer income bonus), so they
        /// do not inflate the income meter and compound.</param>
        public void AddCoins(double amount, bool countsAsIncome = true)
        {
            if (!(amount > 0) || double.IsInfinity(amount)) return;
            Coins += amount;
            if (countsAsIncome) TotalCoinsEarned += amount;
        }

        private bool TrySpend(double price)
        {
            if (double.IsNaN(price) || price < 0 || Coins < price) return false;
            Coins -= price;
            return true;
        }

        // ------------------------------------------------------------------ tools

        public bool OwnsTool(string id) => id != null && _ownedTools.Contains(id);

        public ToolDefinitionData FindTool(string id)
        {
            foreach (var t in Tools) if (t.Id == id) return t;
            return null;
        }

        public double ToolPrice(ToolDefinitionData tool) =>
            tool == null ? double.PositiveInfinity : tool.Price * Rules.PriceMultiplier * Stats[ProgressionStat.ToolPrice];

        /// <summary>Tools are bought in order: the next tier needs the previous one.</summary>
        public bool IsToolUnlockable(ToolDefinitionData tool) => tool != null && tool.Tier <= HighestOwnedTier + 1;

        public PurchaseResult BuyTool(string id)
        {
            var tool = FindTool(id);
            if (tool == null) return PurchaseResult.Unknown;
            if (OwnsTool(id)) return PurchaseResult.AlreadyOwned;
            if (!IsToolUnlockable(tool)) return PurchaseResult.Locked;
            if (!TrySpend(ToolPrice(tool))) return PurchaseResult.NotEnoughCoins;
            _ownedTools.Add(id);
            Recompute();
            ToolBought?.Invoke(tool);
            return PurchaseResult.Ok;
        }

        /// <summary>Developer/test helper: owns every tool (never called by game code in release builds).</summary>
        public void GrantAllTools()
        {
            foreach (var t in Tools) _ownedTools.Add(t.Id);
            Recompute();
        }

        /// <summary>Lowest-tier tool able to damage the material (for "needs X" hints), or null.</summary>
        public ToolDefinitionData FirstToolAbleToMine(byte material)
        {
            int req = Materials.RequiredTierOf(material);
            ToolDefinitionData best = null;
            foreach (var t in Tools)
                if (t.Tier >= req && (best == null || t.Tier < best.Tier)) best = t;
            return best;
        }

        /// <summary>Cheapest tool not yet owned (the next one in the shop), or null.</summary>
        public ToolDefinitionData NextTool
        {
            get
            {
                ToolDefinitionData best = null;
                foreach (var t in Tools)
                    if (!OwnsTool(t.Id) && (best == null || t.Tier < best.Tier)) best = t;
                return best;
            }
        }

        public ToolDefinitionData BestOwnedTool
        {
            get
            {
                ToolDefinitionData best = null;
                foreach (var t in Tools)
                    if (OwnsTool(t.Id) && (best == null || t.Tier > best.Tier)) best = t;
                return best;
            }
        }

        /// <summary>
        /// Temporary multiplier on tool damage (Streamer Mode viewer boosts/sabotage). 1 = none. Not saved.
        /// </summary>
        public double ToolDamageBoost { get; set; } = 1;
        /// <summary>Temporary multiplier on automation (0 = miners frozen by viewers). 1 = none. Not saved.</summary>
        public double AutomationBoost { get; set; } = 1;

        public bool CanMine(ToolDefinitionData tool, byte material) =>
            tool != null && Materials.RequiredTierOf(material) <= tool.Tier;

        /// <summary>Damage of one hit (Swing) or per second (Continuous), before crits.</summary>
        public double ToolDamage(ToolDefinitionData tool)
        {
            double d = tool.Damage * Stats[ProgressionStat.Damage] * Math.Max(0, ToolDamageBoost);
            // Continuous tools have no swings: swing speed upgrades add damage per second instead.
            return tool.Mode == ToolUseMode.Continuous ? d * Stats[ProgressionStat.SwingSpeed] : d;
        }

        public double ToolHitsPerSecond(ToolDefinitionData tool) => tool.HitsPerSecond * Stats[ProgressionStat.SwingSpeed];

        public int ToolSpillRadius(ToolDefinitionData tool) => Math.Min(8, tool.SpillRadius + (int)Math.Floor(Stats[ProgressionStat.Area]));

        public double CritChance => Stats[ProgressionStat.CritChance];
        public double CritMultiplier => Math.Max(1, Stats[ProgressionStat.CritMultiplier]);
        public double ExpectedCritFactor => 1 + CritChance * (CritMultiplier - 1);

        /// <summary>Average damage per second including crits (HUD and balancing).</summary>
        public double ToolDps(ToolDefinitionData tool)
        {
            double perSecond = tool.Mode == ToolUseMode.Continuous ? ToolDamage(tool) : ToolDamage(tool) * ToolHitsPerSecond(tool);
            return perSecond * ExpectedCritFactor;
        }

        /// <summary>Damage of one hit with a crit roll in [0,1).</summary>
        public double RollHitDamage(ToolDefinitionData tool, double baseDamage, double roll01, out bool critical)
        {
            critical = roll01 < CritChance;
            return critical ? baseDamage * CritMultiplier : baseDamage;
        }

        // ------------------------------------------------------------------ upgrades

        public int UpgradeLevel(string id) => id != null && _upgradeLevels.TryGetValue(id, out int l) ? l : 0;

        public UpgradeDefinitionData FindUpgrade(string id)
        {
            foreach (var u in Upgrades) if (u.Id == id) return u;
            return null;
        }

        public bool IsUpgradeVisible(UpgradeDefinitionData u) =>
            u != null && HighestOwnedTier >= u.RequiredToolTier && (!u.RequiresAutomation || TotalMiners > 0);

        public double UpgradePrice(UpgradeDefinitionData u) =>
            u == null ? double.PositiveInfinity : u.CostOfLevel(UpgradeLevel(u.Id)) * Rules.PriceMultiplier;

        public PurchaseResult BuyUpgrade(string id)
        {
            var u = FindUpgrade(id);
            if (u == null) return PurchaseResult.Unknown;
            if (!IsUpgradeVisible(u)) return PurchaseResult.Locked;
            int level = UpgradeLevel(id);
            if (level >= u.MaxLevel) return PurchaseResult.MaxLevel;
            if (!TrySpend(UpgradePrice(u))) return PurchaseResult.NotEnoughCoins;
            _upgradeLevels[id] = level + 1;
            Recompute();
            return PurchaseResult.Ok;
        }

        // ------------------------------------------------------------------ research

        public bool HasTech(string id) => id != null && _tech.Contains(id);

        public TechNodeData FindTech(string id)
        {
            foreach (var t in Tech) if (t.Id == id) return t;
            return null;
        }

        public bool PrerequisitesMet(TechNodeData node)
        {
            if (node == null) return false;
            if (node.Requires != null)
                foreach (var r in node.Requires) if (!_tech.Contains(r)) return false;
            return true;
        }

        public double TechPrice(TechNodeData node) => node == null ? double.PositiveInfinity : node.Cost * Rules.PriceMultiplier;

        public PurchaseResult BuyTech(string id)
        {
            var node = FindTech(id);
            if (node == null) return PurchaseResult.Unknown;
            if (_tech.Contains(id)) return PurchaseResult.AlreadyOwned;
            if (!PrerequisitesMet(node)) return PurchaseResult.Locked;
            if (!TrySpend(TechPrice(node))) return PurchaseResult.NotEnoughCoins;
            _tech.Add(id);
            Recompute();
            return PurchaseResult.Ok;
        }

        // ------------------------------------------------------------------ automation

        public int MinerCount(string id) => id != null && _miners.TryGetValue(id, out int n) ? n : 0;

        public MinerDefinitionData FindMiner(string id)
        {
            foreach (var m in Miners) if (m.Id == id) return m;
            return null;
        }

        public bool IsMinerVisible(MinerDefinitionData m) => m != null && HighestOwnedTier >= m.RequiredToolTier;

        public double MinerPrice(MinerDefinitionData m) =>
            m == null ? double.PositiveInfinity : m.CostOfNext(MinerCount(m.Id)) * Rules.PriceMultiplier * Stats[ProgressionStat.MinerPrice];

        public PurchaseResult BuyMiner(string id)
        {
            var m = FindMiner(id);
            if (m == null) return PurchaseResult.Unknown;
            if (!IsMinerVisible(m)) return PurchaseResult.Locked;
            if (!TrySpend(MinerPrice(m))) return PurchaseResult.NotEnoughCoins;
            _miners[id] = MinerCount(id) + 1;
            Recompute();
            return PurchaseResult.Ok;
        }

        /// <summary>Total automation damage per second (all miners, upgrades, research and mode).</summary>
        public double AutomationDps
        {
            get
            {
                double dps = 0;
                foreach (var m in Miners) dps += MinerCount(m.Id) * m.DamagePerSecond;
                return dps * Stats[ProgressionStat.AutomationRate] * Math.Max(0, AutomationBoost);
            }
        }

        /// <summary>Seconds of automation credited for time spent offline (capped and scaled by research).</summary>
        public double OfflineSeconds(double elapsedSeconds)
        {
            if (!(elapsedSeconds > 0)) return 0;
            double cap = Stats[ProgressionStat.OfflineHours] * 3600.0;
            return Math.Min(elapsedSeconds, cap) * Stats[ProgressionStat.OfflineEfficiency];
        }

        // ------------------------------------------------------------------ persistence

        public ProgressionSaveData Export()
        {
            var d = new ProgressionSaveData
            {
                Coins = Coins,
                TotalCoinsEarned = TotalCoinsEarned,
                TotalResourcesCollected = TotalResourcesCollected,
            };
            foreach (var t in Tools) if (_ownedTools.Contains(t.Id)) d.OwnedTools.Add(t.Id);
            foreach (var kv in _upgradeLevels) if (kv.Value > 0) d.Upgrades[kv.Key] = kv.Value;
            foreach (var t in Tech) if (_tech.Contains(t.Id)) d.Tech.Add(t.Id);
            foreach (var kv in _miners) if (kv.Value > 0) d.Miners[kv.Key] = kv.Value;
            foreach (var m in Materials.All)
            {
                double a = Inventory.Get(m.Id);
                if (a > 0) d.Inventory[m.Key] = a;
            }
            return d;
        }

        /// <summary>Loads a saved progression. Unknown ids (content removed in an update) are ignored.</summary>
        public void Import(ProgressionSaveData d)
        {
            ResetToStart();
            if (d == null) return;
            Coins = Sanitize(d.Coins);
            TotalCoinsEarned = Sanitize(d.TotalCoinsEarned);
            TotalResourcesCollected = Sanitize(d.TotalResourcesCollected);
            if (d.OwnedTools != null) foreach (var id in d.OwnedTools) if (FindTool(id) != null) _ownedTools.Add(id);
            if (d.Upgrades != null)
                foreach (var kv in d.Upgrades)
                {
                    var u = FindUpgrade(kv.Key);
                    if (u != null) _upgradeLevels[kv.Key] = Math.Max(0, Math.Min(u.MaxLevel, kv.Value));
                }
            if (d.Tech != null) foreach (var id in d.Tech) if (FindTech(id) != null) _tech.Add(id);
            if (d.Miners != null) foreach (var kv in d.Miners) if (FindMiner(kv.Key) != null && kv.Value > 0) _miners[kv.Key] = kv.Value;
            if (d.Inventory != null)
                foreach (var kv in d.Inventory)
                    foreach (var m in Materials.All)
                        if (m.Key == kv.Key) Inventory.Set(m.Id, Sanitize(kv.Value));
            Recompute();
        }

        private static double Sanitize(double v) => double.IsNaN(v) || double.IsInfinity(v) || v < 0 ? 0 : v;
    }

    /// <summary>Serializable progression state (part of the save file from format v2).</summary>
    [Serializable]
    public sealed class ProgressionSaveData
    {
        public double Coins;
        public double TotalCoinsEarned;
        public double TotalResourcesCollected;
        public List<string> OwnedTools = new List<string>();
        public Dictionary<string, int> Upgrades = new Dictionary<string, int>();
        public List<string> Tech = new List<string>();
        public Dictionary<string, int> Miners = new Dictionary<string, int>();
        /// <summary>Resources by material key (keys survive id renumbering).</summary>
        public Dictionary<string, double> Inventory = new Dictionary<string, double>();
    }
}
