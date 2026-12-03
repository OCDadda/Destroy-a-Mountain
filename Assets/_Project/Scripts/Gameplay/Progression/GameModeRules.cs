using System;
using DestroyAMountain.Mountain;

namespace DestroyAMountain.Gameplay
{
    /// <summary>
    /// Economy rules of a game mode. Classic is the reference balance; Streamer is tuned for long lives where
    /// the chat does a lot of the work: everything viewers destroy pays the streamer, selling is automatic and
    /// income is higher, so the stream always has visible progress. Values are data, tuned by the balancing
    /// simulator (see BALANCING.md).
    /// </summary>
    [Serializable]
    public sealed class GameModeRules
    {
        public const string ClassicId = "classic";
        public const string StreamerId = "streamer";

        public string Id = ClassicId;
        public string NameKey = "mode.classic";
        /// <summary>Multiplier on coins from every sale.</summary>
        public double CoinMultiplier = 1;
        /// <summary>Multiplier on all prices (tools, upgrades, research, miners).</summary>
        public double PriceMultiplier = 1;
        /// <summary>Multiplier on automation damage.</summary>
        public double AutomationMultiplier = 1;
        /// <summary>Resources are sold as they are mined from the very start.</summary>
        public bool AutoSellFromStart;
        /// <summary>Coins at the start of a new game.</summary>
        public double StartingCoins;
        /// <summary>
        /// Reward multiplier per <see cref="MiningSource"/> (index = (int)source). 0 = that source gives nothing.
        /// Debug never rewards.
        /// </summary>
        public double[] SourceRewards = { 1, 1, 0, 0, 0 };
        /// <summary>Whether "add blocks" may grow the mountain above its initial size by default.</summary>
        public bool AllowGrowthByDefault;
        /// <summary>Achievements and leaderboards count in this mode.</summary>
        public bool CountsAchievements = true;

        public double RewardFor(MiningSource source)
        {
            if (source == MiningSource.Debug) return 0;
            int i = (int)source;
            return SourceRewards != null && i >= 0 && i < SourceRewards.Length ? Math.Max(0, SourceRewards[i]) : 0;
        }

        public static GameModeRules Classic() => new GameModeRules();

        public static GameModeRules Streamer() => new GameModeRules
        {
            Id = StreamerId,
            NameKey = "mode.streamer",
            CoinMultiplier = 3,
            PriceMultiplier = 1,
            AutomationMultiplier = 2,
            AutoSellFromStart = true,
            StartingCoins = 500,
            // Player, automation, viewers (external), scripted events.
            SourceRewards = new double[] { 1, 1, 1, 1, 0 },
            AllowGrowthByDefault = true,
            CountsAchievements = false,
        };

        public static GameModeRules ForId(string id) =>
            string.Equals(id, StreamerId, StringComparison.OrdinalIgnoreCase) ? Streamer() : Classic();
    }
}
