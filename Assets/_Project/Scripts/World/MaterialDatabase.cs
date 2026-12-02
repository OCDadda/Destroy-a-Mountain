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
        public List<MaterialDefinition> materials = new List<MaterialDefinition>();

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
