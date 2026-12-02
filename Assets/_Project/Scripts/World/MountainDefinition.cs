using DestroyAMountain.Mountain;
using UnityEngine;

namespace DestroyAMountain.World
{
    /// <summary>Designer-facing mountain asset. New mountains are new assets, not new code.</summary>
    [CreateAssetMenu(menuName = "Destroy a Mountain/Mountain Definition", fileName = "Mountain_")]
    public sealed class MountainDefinition : ScriptableObject
    {
        public MountainDefinitionData data = new MountainDefinitionData();
    }
}
