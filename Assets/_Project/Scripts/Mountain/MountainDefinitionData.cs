using System;

namespace DestroyAMountain.Mountain
{
    /// <summary>
    /// Describes one mountain. New mountains are added as data (ScriptableObject in Unity),
    /// never by changing the generator or the state code.
    /// </summary>
    [Serializable]
    public sealed class MountainDefinitionData
    {
        public string Id = "training_hill";
        public string NameKey = "mountain.training_hill";
        /// <summary>Total material units. The visual voxels are calibrated so their capacities sum to exactly this.</summary>
        public long TotalUnits = 100_000;
        public ulong Seed = 1337;
        /// <summary>Voxel grid size. Visual resolution, independent from TotalUnits.</summary>
        public int Width = 96;
        public int Height = 48;
        public int Depth = 96;
        /// <summary>Peak height as a fraction of Height.</summary>
        public float PeakHeightFraction = 0.9f;
        /// <summary>Footprint radius as a fraction of half the width.</summary>
        public float BaseRadiusFraction = 0.95f;
        /// <summary>Profile exponent: &gt;1 makes steeper peaks, &lt;1 rounder hills.</summary>
        public float ProfileExponent = 1.4f;
        /// <summary>Surface noise strength in [0, 1].</summary>
        public float Roughness = 0.35f;
        /// <summary>Below this height fraction the surface layer is sand instead of dirt.</summary>
        public float SandLevelFraction = 0.08f;
        /// <summary>Whether ore veins are generated.</summary>
        public bool GenerateOres = true;
        /// <summary>
        /// Empty voxel layers kept above the original grid so the mountain can grow beyond its initial size
        /// (streamer "add blocks" events). Does not change generation, so saves stay compatible.
        /// </summary>
        public int GrowthHeadroom = 32;
        /// <summary>Optional biome id for future content (Frozen, Volcano...).</summary>
        public string BiomeId = "temperate";

        public MountainDefinitionData Clone() => (MountainDefinitionData)MemberwiseClone();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Mountain id is required");
            if (TotalUnits <= 0) throw new ArgumentOutOfRangeException(nameof(TotalUnits));
            if (Width < 8 || Depth < 8 || Height < 8) throw new ArgumentOutOfRangeException(nameof(Width), "Mountain grid too small");
            if (Width > 2048 || Depth > 2048 || Height > 1024) throw new ArgumentOutOfRangeException(nameof(Width), "Mountain grid too large");
            if (GrowthHeadroom < 0 || Height + GrowthHeadroom > 1024) throw new ArgumentOutOfRangeException(nameof(GrowthHeadroom));
            if (PeakHeightFraction <= 0f || PeakHeightFraction > 1f) throw new ArgumentOutOfRangeException(nameof(PeakHeightFraction));
        }
    }

    /// <summary>Built-in mountain presets. The two MVP mountains are defined here; others are future content.</summary>
    public static class MountainPresets
    {
        public static MountainDefinitionData TrainingHill() => new MountainDefinitionData
        {
            Id = "training_hill",
            NameKey = "mountain.training_hill",
            TotalUnits = 100_000,
            Seed = 20261202,
            Width = 96,
            Height = 40,
            Depth = 96,
            PeakHeightFraction = 0.85f,
            BaseRadiusFraction = 0.9f,
            ProfileExponent = 1.25f,
            Roughness = 0.3f,
            SandLevelFraction = 0.1f,
        };

        /// <summary>
        /// The Billion Mountain: ~4 million visual voxels, each holding a few hundred units.
        /// 1,000,000,000 units are represented exactly (see MountainBuilder capacity distribution).
        /// </summary>
        public static MountainDefinitionData BillionMountain() => new MountainDefinitionData
        {
            Id = "billion_mountain",
            NameKey = "mountain.billion_mountain",
            TotalUnits = 1_000_000_000,
            Seed = 1_000_000_007,
            Width = 320,
            Height = 192,
            Depth = 320,
            PeakHeightFraction = 0.95f,
            BaseRadiusFraction = 0.95f,
            ProfileExponent = 1.6f,
            Roughness = 0.4f,
            SandLevelFraction = 0.05f,
        };
    }
}
