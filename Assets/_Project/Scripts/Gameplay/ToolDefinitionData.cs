using System;
using System.Collections.Generic;

namespace DestroyAMountain.Gameplay
{
    public enum ToolUseMode
    {
        /// <summary>Discrete swings (pickaxes, hammers): damage per hit at HitsPerSecond.</summary>
        Swing = 0,
        /// <summary>Continuous (drills, jackhammers): damage per second applied every frame.</summary>
        Continuous = 1,
        /// <summary>Activated ability with cooldown (laser, black hole).</summary>
        Ability = 2,
    }

    /// <summary>Engine-agnostic tool stats. Authored as ToolDefinition ScriptableObjects in Unity.</summary>
    [Serializable]
    public sealed class ToolDefinitionData
    {
        public string Id;
        public string NameKey;
        public int Tier;
        public ToolUseMode Mode = ToolUseMode.Swing;
        /// <summary>Damage points per hit (Swing) or per second (Continuous). 1 damage removes 1 unit of dirt.</summary>
        public double Damage = 1;
        public float HitsPerSecond = 2.5f;
        /// <summary>Reach in voxels.</summary>
        public float Reach = 5f;
        /// <summary>Radius (voxels) over which surplus damage spills to neighbours.</summary>
        public int SpillRadius = 1;
        public long Price;
        public float CooldownSeconds;
        /// <summary>Head color (sRGB 0-255) of the procedural placeholder model.</summary>
        public byte R = 150, G = 110, B = 70;

        /// <summary>Theoretical damage per second for HUD and balancing.</summary>
        public double DamagePerSecond => Mode == ToolUseMode.Continuous ? Damage : Damage * HitsPerSecond;
    }

    /// <summary>Default tool progression (see BALANCING.md). Values are starting points, not final balance.</summary>
    public static class ToolCatalog
    {
        public static List<ToolDefinitionData> CreateDefault()
        {
            return new List<ToolDefinitionData>
            {
                Pick("wooden_pickaxe", 1, 1, 0, 1, 160, 110, 60),
                Pick("stone_pickaxe", 2, 4, 400, 1, 130, 130, 140),
                Pick("iron_pickaxe", 3, 15, 6_000, 2, 200, 200, 210),
                Pick("steel_pickaxe", 4, 60, 90_000, 2, 120, 150, 190),
                Pick("diamond_pickaxe", 5, 250, 10_000_000, 3, 90, 255, 230),
                new ToolDefinitionData
                {
                    Id = "industrial_hammer", NameKey = "tool.industrial_hammer", Tier = 6, Damage = 800, HitsPerSecond = 1.2f,
                    Reach = 6f, SpillRadius = 4, Price = 150_000_000, R = 230, G = 160, B = 40,
                },
                new ToolDefinitionData
                {
                    Id = "jackhammer", NameKey = "tool.jackhammer", Tier = 7, Mode = ToolUseMode.Continuous, Damage = 2_000,
                    Reach = 4f, SpillRadius = 3, Price = 3_000_000_000, R = 240, G = 200, B = 30,
                },
            };
        }

        private static ToolDefinitionData Pick(string id, int tier, double damage, long price, int spill, byte r, byte g, byte b) =>
            new ToolDefinitionData
            {
                Id = id, NameKey = "tool." + id, Tier = tier, Damage = damage, HitsPerSecond = 2.5f + tier * 0.25f,
                Reach = 5f, SpillRadius = spill, Price = price, R = r, G = g, B = b,
            };
    }
}
