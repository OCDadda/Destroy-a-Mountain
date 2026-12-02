using System;

namespace DestroyAMountain.Mountain
{
    public enum MaterialRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        VeryRare = 3,
        Epic = 4,
        Legendary = 5,
        Mythic = 6,
    }

    /// <summary>
    /// Engine-agnostic material description. The Unity layer authors these through
    /// <c>MaterialDefinition</c> ScriptableObjects and converts them to this type.
    /// </summary>
    [Serializable]
    public sealed class MaterialDefinitionData
    {
        /// <summary>Voxel id (1..255). 0 is reserved for air.</summary>
        public byte Id;
        /// <summary>Stable identifier, also the localization key suffix ("material.&lt;key&gt;").</summary>
        public string Key;
        public MaterialRarity Rarity;
        /// <summary>Damage points needed to remove one unit (relative resistance, 1 = dirt).</summary>
        public float Resistance = 1f;
        /// <summary>Mountain Coins earned per unit mined (used from Phase 2).</summary>
        public long CoinValuePerUnit = 1;
        /// <summary>Base color (sRGB 0-255) used for the stylized color atlas.</summary>
        public byte R, G, B;
        /// <summary>Minimum depth below the surface (voxels) for this material to spawn as an ore vein.</summary>
        public int MinDepth;
        /// <summary>3D noise threshold in [-1, 1]; higher = rarer veins. Ignored for layer materials.</summary>
        public float VeinThreshold = 2f;
        /// <summary>Noise frequency of the vein pattern (smaller = bigger veins).</summary>
        public float VeinScale = 0.15f;
        /// <summary>Minimum tool tier required to damage this material (0 = any). Used from Phase 2.</summary>
        public int RequiredToolTier;
        /// <summary>Whether discovering it should raise a "rare find" notification.</summary>
        public bool AnnounceOnDiscovery;

        public string LocalizationKey => "material." + Key;

        public MaterialDefinitionData Clone() => (MaterialDefinitionData)MemberwiseClone();
    }
}
