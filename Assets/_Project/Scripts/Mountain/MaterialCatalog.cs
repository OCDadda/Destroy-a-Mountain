using System;
using System.Collections.Generic;

namespace DestroyAMountain.Mountain
{
    /// <summary>Well-known material ids. Content may add more ids through data.</summary>
    public static class MaterialIds
    {
        public const byte Air = 0;
        public const byte Dirt = 1;
        public const byte Sand = 2;
        public const byte Stone = 3;
        public const byte Coal = 4;
        public const byte Iron = 5;
        public const byte Copper = 6;
        public const byte Silver = 7;
        public const byte Gold = 8;
        public const byte Crystal = 9;
        public const byte Diamond = 10;
        public const byte Obsidian = 11;
        public const byte Alien = 12;
        public const byte EnergyCore = 13;
    }

    /// <summary>Lookup table of material definitions indexed by voxel id.</summary>
    public sealed class MaterialCatalog
    {
        private readonly MaterialDefinitionData[] _byId = new MaterialDefinitionData[256];
        private readonly List<MaterialDefinitionData> _all = new List<MaterialDefinitionData>();

        public IReadOnlyList<MaterialDefinitionData> All => _all;

        public void Add(MaterialDefinitionData def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (def.Id == 0) throw new ArgumentException("Material id 0 is reserved for air");
            if (def.Resistance <= 0f || float.IsNaN(def.Resistance)) throw new ArgumentException("Resistance must be > 0: " + def.Key);
            if (_byId[def.Id] != null) _all.Remove(_byId[def.Id]);
            _byId[def.Id] = def;
            _all.Add(def);
        }

        public MaterialDefinitionData Get(byte id) => _byId[id];

        public bool Contains(byte id) => _byId[id] != null;

        public float ResistanceOf(byte id) => _byId[id] != null ? _byId[id].Resistance : 1f;

        /// <summary>Minimum tool tier that can damage the material (0 = any).</summary>
        public int RequiredTierOf(byte id) => _byId[id] != null ? _byId[id].RequiredToolTier : 0;

        /// <summary>Ores sorted rarest first (higher VeinThreshold first) for generation priority.</summary>
        public List<MaterialDefinitionData> OresRarestFirst()
        {
            var ores = new List<MaterialDefinitionData>();
            foreach (var m in _all) if (m.VeinThreshold < 1f) ores.Add(m);
            ores.Sort((a, b) =>
            {
                int c = b.Rarity.CompareTo(a.Rarity);
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });
            return ores;
        }

        /// <summary>
        /// Default balancing values (see BALANCING.md). The Unity layer can override every value
        /// through ScriptableObjects; these defaults keep the core usable in tests and tools.
        /// </summary>
        public static MaterialCatalog CreateDefault()
        {
            var c = new MaterialCatalog();
            // Columns: id, key, rarity, resistance, coins/unit, color (+ ore: min depth, threshold, scale, announce).
            // Required tool tiers are assigned below (see BALANCING.md).
            c.Add(M(MaterialIds.Dirt, "dirt", MaterialRarity.Common, 1f, 1, 134, 96, 62));
            c.Add(M(MaterialIds.Sand, "sand", MaterialRarity.Common, 1f, 1, 230, 205, 140));
            c.Add(M(MaterialIds.Stone, "stone", MaterialRarity.Common, 2f, 2, 128, 132, 142));
            c.Add(Ore(MaterialIds.Coal, "coal", MaterialRarity.Uncommon, 3f, 5, 44, 44, 52, 2, 0.58f, 0.16f, false));
            c.Add(Ore(MaterialIds.Iron, "iron", MaterialRarity.Uncommon, 5f, 10, 196, 150, 120, 4, 0.66f, 0.15f, false));
            c.Add(Ore(MaterialIds.Copper, "copper", MaterialRarity.Uncommon, 6f, 14, 214, 118, 60, 5, 0.69f, 0.15f, false));
            c.Add(Ore(MaterialIds.Silver, "silver", MaterialRarity.Rare, 8f, 30, 216, 222, 232, 8, 0.78f, 0.17f, true));
            c.Add(Ore(MaterialIds.Gold, "gold", MaterialRarity.Rare, 12f, 60, 250, 204, 40, 10, 0.82f, 0.17f, true));
            c.Add(Ore(MaterialIds.Crystal, "crystal", MaterialRarity.VeryRare, 20f, 150, 120, 220, 255, 14, 0.87f, 0.19f, true));
            c.Add(Ore(MaterialIds.Diamond, "diamond", MaterialRarity.Epic, 35f, 400, 90, 255, 230, 18, 0.915f, 0.21f, true));
            c.Add(Ore(MaterialIds.Obsidian, "obsidian", MaterialRarity.Epic, 50f, 300, 52, 24, 80, 24, 0.80f, 0.09f, true));
            c.Add(Ore(MaterialIds.Alien, "alien", MaterialRarity.Legendary, 100f, 2000, 120, 255, 60, 30, 0.95f, 0.23f, true));
            c.Add(Ore(MaterialIds.EnergyCore, "energy_core", MaterialRarity.Mythic, 250f, 10000, 255, 60, 200, 36, 0.975f, 0.25f, true));
            SetTier(c, MaterialIds.Stone, 1);
            SetTier(c, MaterialIds.Coal, 1);
            SetTier(c, MaterialIds.Iron, 2);
            SetTier(c, MaterialIds.Copper, 2);
            SetTier(c, MaterialIds.Silver, 3);
            SetTier(c, MaterialIds.Gold, 3);
            SetTier(c, MaterialIds.Crystal, 4);
            SetTier(c, MaterialIds.Diamond, 5);
            SetTier(c, MaterialIds.Obsidian, 5);
            SetTier(c, MaterialIds.Alien, 6);
            SetTier(c, MaterialIds.EnergyCore, 7);
            return c;
        }

        private static void SetTier(MaterialCatalog c, byte id, int tier) => c.Get(id).RequiredToolTier = tier;

        private static MaterialDefinitionData M(byte id, string key, MaterialRarity rarity, float res, long value, byte r, byte g, byte b)
        {
            return new MaterialDefinitionData
            {
                Id = id, Key = key, Rarity = rarity, Resistance = res, CoinValuePerUnit = value,
                R = r, G = g, B = b, VeinThreshold = 2f,
            };
        }

        private static MaterialDefinitionData Ore(byte id, string key, MaterialRarity rarity, float res, long value,
            byte r, byte g, byte b, int minDepth, float threshold, float scale, bool announce)
        {
            var m = M(id, key, rarity, res, value, r, g, b);
            m.MinDepth = minDepth;
            m.VeinThreshold = threshold;
            m.VeinScale = scale;
            m.AnnounceOnDiscovery = announce;
            return m;
        }
    }
}
