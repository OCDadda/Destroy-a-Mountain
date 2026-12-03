using System;
using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mountain;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    /// <summary>
    /// Pacing targets checked with the headless simulator (see BALANCING.md). Slow, so tagged "Balance".
    /// Fails when a content change makes the early game too fast/slow or the Billion Mountain too short/long.
    /// </summary>
    [Category("Balance")]
    public class BalanceSimulationTests
    {
        private static MountainComposition _training, _billion;

        private static MountainComposition Training =>
            _training ?? (_training = MountainComposition.FromWorld(MountainBuilder.Build(MountainPresets.TrainingHill(), MaterialCatalog.CreateDefault())));

        private static MountainComposition Billion =>
            _billion ?? (_billion = MountainComposition.FromWorld(MountainBuilder.Build(MountainPresets.BillionMountain(), MaterialCatalog.CreateDefault())));

        private static ProgressionService NewGame(GameModeRules rules) =>
            new ProgressionService(rules, MaterialCatalog.CreateDefault(), ToolCatalog.CreateDefault());

        [Test]
        public void Classic_TrainingHill_Then_Billion()
        {
            var prog = NewGame(GameModeRules.Classic());
            var hill = ProgressionSimulator.Run(prog, Training, null, 0, "training_hill");
            TestContext.Out.WriteLine(hill.Format(purchases: true));
            var billion = ProgressionSimulator.Run(prog, Billion, null, hill.EndSeconds, "billion_mountain");
            TestContext.Out.WriteLine(billion.Format());

            // Training Hill = tutorial: a slow first minute, then a steady stream of upgrades.
            Assert.IsTrue(hill.Completed, "Training Hill must be completable");
            AssertBetween(hill.MilestoneOrInfinity("first_purchase"), 10, 90, "first purchase");
            AssertBetween(hill.MilestoneOrInfinity("tool:stone_pickaxe"), 90, 6 * 60, "stone pickaxe");
            AssertBetween(hill.MilestoneOrInfinity("tool:iron_pickaxe"), 5 * 60, 20 * 60, "iron pickaxe");
            AssertBetween(hill.MilestoneOrInfinity("first_miner"), 3 * 60, 20 * 60, "first miner");
            AssertBetween(hill.Duration, 15 * 60, 45 * 60, "Training Hill duration");
            // The sim saves up for big items (it never buys "just to buy"), so gaps are an upper bound for real players.
            Assert.Less(hill.LongestGapBetweenPurchases, 8 * 60, "Training Hill: longest wait between purchases");

            // Billion Mountain with the gear from the hill: 20-100 h for real players (the sim plays perfectly).
            Assert.IsTrue(billion.Completed, "Billion Mountain must be completable within the simulation limit");
            AssertBetween(billion.Duration, 8 * 3600, 40 * 3600, "Billion Mountain duration");
            AssertBetween(billion.MilestoneOrInfinity("tool:diamond_pickaxe"), 10 * 60, 3 * 3600, "diamond pickaxe");
            Assert.Less(billion.LongestGapBetweenPurchases, 3 * 3600, "Billion: longest wait between purchases");
        }

        [Test]
        public void Streamer_Billion_FromScratch()
        {
            var prog = NewGame(GameModeRules.Streamer());
            var billion = ProgressionSimulator.Run(prog, Billion, null, 0, "billion_mountain (streamer)");
            TestContext.Out.WriteLine(billion.Format());
            Assert.IsTrue(billion.Completed);
            // Built for lives: fast visible progress even before viewers help, but still several sessions long.
            AssertBetween(billion.Duration, 3 * 3600, 15 * 3600, "Streamer Billion duration");
            Assert.Less(billion.MilestoneOrInfinity("first_miner"), 5 * 60, "streamer: automation within minutes");
            Assert.Less(billion.LongestGapBetweenPurchases, 45 * 60, "streamer: longest wait between purchases");
        }

        private static void AssertBetween(double seconds, double min, double max, string what)
        {
            Assert.That(seconds, Is.InRange(min, max), what + " at " + NumberFormatter.Duration(seconds) +
                " (expected " + NumberFormatter.Duration(min) + " - " + NumberFormatter.Duration(max) + ")");
        }
    }
}
