namespace DestroyAMountain.Mountain
{
    /// <summary>Who caused a change of material. Keeps statistics and achievements honest.</summary>
    public enum MiningSource
    {
        Player = 0,
        Automation = 1,
        External = 2,
        Debug = 3,
        Event = 4,
    }

    public static class MiningSourceInfo
    {
        public const int Count = 5;
    }
}
