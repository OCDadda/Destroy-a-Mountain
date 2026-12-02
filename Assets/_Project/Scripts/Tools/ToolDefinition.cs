using DestroyAMountain.Gameplay;
using UnityEngine;

namespace DestroyAMountain.Tools
{
    /// <summary>Designer-facing tool asset wrapping <see cref="ToolDefinitionData"/>.</summary>
    [CreateAssetMenu(menuName = "Destroy a Mountain/Tool Definition", fileName = "Tool_")]
    public sealed class ToolDefinition : ScriptableObject
    {
        public ToolDefinitionData data = new ToolDefinitionData();
    }
}
