using System.Collections.Generic;
using DestroyAMountain.Mountain;
using UnityEngine;

namespace DestroyAMountain.World
{
    /// <summary>
    /// Collection of material assets. When empty, the built-in defaults from
    /// <see cref="MaterialCatalog.CreateDefault"/> are used, so the game always runs.
    /// </summary>
    [CreateAssetMenu(menuName = "Destroy a Mountain/Material Database", fileName = "MaterialDatabase")]
    public sealed class MaterialDatabase : ScriptableObject
    {
        /// <summary>
        /// Version of the built-in balance the data assets were generated from. Bump when default materials or tools
        /// change (prices, tiers...). Assets older than this are ignored at runtime (code defaults are used) until the
        /// setup wizard refreshes them, so a stale project never plays with outdated balance.
        /// 1 = Phase 1, 2 = Phase 2 economy (tool prices, material tiers).
        /// </summary>
        public const int CurrentDefaultsVersion = 2;

        [Tooltip("Balance version these assets were generated from (managed by the setup wizard).")]
        public int defaultsVersion = 1;
        public List<MaterialDefinition> materials = new List<MaterialDefinition>();

        public bool IsUpToDate => defaultsVersion >= CurrentDefaultsVersion;

        public MaterialCatalog BuildCatalog()
        {
            var catalog = MaterialCatalog.CreateDefault();
            foreach (var m in materials)
            {
                if (m != null && m.data != null && m.data.Id != 0) catalog.Add(m.data.Clone());
            }
            return catalog;
        }

        public bool TryGetTopColor(byte id, out Color32 color)
        {
            foreach (var m in materials)
            {
                if (m != null && m.data != null && m.data.Id == id && m.topColor.a > 0)
                {
                    color = m.topColor;
                    return true;
                }
            }
            color = default;
            return false;
        }
    }
}
