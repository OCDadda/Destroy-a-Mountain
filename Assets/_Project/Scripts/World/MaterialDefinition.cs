using DestroyAMountain.Mountain;
using UnityEngine;

namespace DestroyAMountain.World
{
    /// <summary>Designer-facing asset wrapping <see cref="MaterialDefinitionData"/>.</summary>
    [CreateAssetMenu(menuName = "Destroy a Mountain/Material Definition", fileName = "Material_")]
    public sealed class MaterialDefinition : ScriptableObject
    {
        public MaterialDefinitionData data = new MaterialDefinitionData();
        [Tooltip("Optional color for the top face (e.g. grass on dirt). Alpha 0 = derive from base color.")]
        public Color32 topColor = new Color32(0, 0, 0, 0);
    }
}
