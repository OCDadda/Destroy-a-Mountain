using System.Collections.Generic;
using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mountain;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class ProgressionTests
    {
        private static ProgressionService NewGame(GameModeRules rules = null) =>
            new ProgressionService(rules ?? GameModeRules.Classic(), MaterialCatalog.CreateDefault(), ToolCatalog.CreateDefault());

        [Test]
        public void NewGame_StartsWithFirstToolOnly()
        {
            var p = NewGame();
            Assert.AreEqual(0, p.Coins);
            Assert.IsTrue(p.OwnsTool("wooden_pickaxe"));
            Assert.IsFalse(p.OwnsTool("stone_pickaxe"));
            Assert.AreEqual(1, p.HighestOwnedTier);
            Assert.IsFalse(p.AutoSell);
        }

        [Test]
        public void Collect_GoesToInventory_ThenSells()
        {
            var p = NewGame();
            p.Collect(MaterialIds.Stone, 10, MiningSource.Player);
            Assert.AreEqual(10, p.Inventory.Get(MaterialIds.Stone), 1e-9);
            Assert.AreEqual(0, p.Coins);
            Assert.AreEqual(20, p.InventoryValue, 1e-9); // stone = 2 coins
            Assert.AreEqual(20, p.SellAll(), 1e-9);
            Assert.AreEqual(20, p.Coins, 1e-9);
            Assert.IsTrue(p.Inventory.IsEmpty);
        }

        [Test]
        public void Collect_IgnoresDebugAndViewerSourcesInClassic()
        {
            var p = NewGame();
            p.Collect(MaterialIds.Dirt, 100, MiningSource.Debug);
            p.Collect(MaterialIds.Dirt, 100, MiningSource.External);
            Assert.IsTrue(p.Inventory.IsEmpty);
            p.Collect(MaterialIds.Dirt, 100, MiningSource.Automation);
            Assert.AreEqual(100, p.Inventory.Get(MaterialIds.Dirt), 1e-9);
        }

        [Test]
        public void StreamerMode_ViewersPay_AndSellsAutomatically()
        {
            var p = NewGame(GameModeRules.Streamer());
            Assert.IsTrue(p.AutoSell);
            double start = p.Coins;
            p.Collect(MaterialIds.Dirt, 100, MiningSource.External);
            Assert.IsTrue(p.Inventory.IsEmpty);
            Assert.AreEqual(start + 100 * GameModeRules.Streamer().CoinMultiplier, p.Coins, 1e-6);
            p.Collect(MaterialIds.Dirt, 100, MiningSource.Debug);
            Assert.AreEqual(start + 300, p.Coins, 1e-6, "debug never pays");
        }

        [Test]
        public void Tools_AreBoughtInOrder_AndCostCoins()
        {
            var p = NewGame();
            Assert.AreEqual(PurchaseResult.NotEnoughCoins, p.BuyTool("stone_pickaxe"));
            p.AddCoins(1_000_000);
            Assert.AreEqual(PurchaseResult.Locked, p.BuyTool("steel_pickaxe"), "can't skip tiers");
            double before = p.Coins;
            Assert.AreEqual(PurchaseResult.Ok, p.BuyTool("stone_pickaxe"));
            Assert.AreEqual(before - p.ToolPrice(p.FindTool("stone_pickaxe")), p.Coins, 1e-6);
            Assert.AreEqual(PurchaseResult.AlreadyOwned, p.BuyTool("stone_pickaxe"));
            Assert.AreEqual(2, p.HighestOwnedTier);
            Assert.AreEqual("iron_pickaxe", p.NextTool.Id);
        }

        [Test]
        public void Upgrades_ScaleStats_AndPrices()
        {
            var p = NewGame();
            var sharp = p.FindUpgrade("sharpening");
            double price0 = p.UpgradePrice(sharp);
            p.AddCoins(1e9);
            Assert.AreEqual(PurchaseResult.Ok, p.BuyUpgrade("sharpening"));
            Assert.AreEqual(PurchaseResult.Ok, p.BuyUpgrade("sharpening"));
            Assert.AreEqual(2, p.UpgradeLevel("sharpening"));
            Assert.AreEqual(1 + 2 * sharp.Effect.Value, p.Stats[ProgressionStat.Damage], 1e-9);
            Assert.AreEqual(price0 * sharp.CostGrowth * sharp.CostGrowth, p.UpgradePrice(sharp), 1e-6);
            var tool = p.FindTool("wooden_pickaxe");
            Assert.AreEqual(tool.Damage * (1 + 2 * sharp.Effect.Value), p.ToolDamage(tool), 1e-9);
        }

        [Test]
        public void Upgrades_RespectMaxLevelAndGates()
        {
            var p = NewGame();
            p.AddCoins(1e30);
            Assert.AreEqual(PurchaseResult.Locked, p.BuyUpgrade("critical"), "critical needs a tier-2 tool");
            Assert.AreEqual(PurchaseResult.Locked, p.BuyUpgrade("overclock"), "overclock needs a miner");
            var grip = p.FindUpgrade("grip");
            for (int i = 0; i < grip.MaxLevel; i++) Assert.AreEqual(PurchaseResult.Ok, p.BuyUpgrade("grip"));
            Assert.AreEqual(PurchaseResult.MaxLevel, p.BuyUpgrade("grip"));
        }

        [Test]
        public void Tech_NeedsPrerequisites()
        {
            var p = NewGame();
            p.AddCoins(1e30);
            Assert.AreEqual(PurchaseResult.Locked, p.BuyTech("reinforced_alloys"));
            Assert.AreEqual(PurchaseResult.Ok, p.BuyTech("mining_technique"));
            Assert.AreEqual(PurchaseResult.Ok, p.BuyTech("reinforced_alloys"));
            Assert.AreEqual(PurchaseResult.AlreadyOwned, p.BuyTech("mining_technique"));
            Assert.AreEqual(1.5 * 1.5, p.Stats[ProgressionStat.Damage], 1e-9);
        }

        [Test]
        public void ConveyorBelt_EnablesAutoSell()
        {
            var p = NewGame();
            p.AddCoins(1e6);
            p.Collect(MaterialIds.Dirt, 5, MiningSource.Player);
            Assert.AreEqual(PurchaseResult.Ok, p.BuyTech("conveyor_belt"));
            Assert.IsTrue(p.AutoSell);
            double before = p.Coins;
            p.Collect(MaterialIds.Dirt, 10, MiningSource.Player);
            Assert.AreEqual(before + 10, p.Coins, 1e-9);
            Assert.AreEqual(5, p.Inventory.Get(MaterialIds.Dirt), 1e-9, "old stock stays until sold");
        }

        [Test]
        public void Miners_AddAutomation_WithGrowingPrice()
        {
            var p = NewGame();
            p.AddCoins(1e9);
            var drone = p.FindMiner("drone");
            double first = p.MinerPrice(drone);
            Assert.AreEqual(PurchaseResult.Ok, p.BuyMiner("drone"));
            Assert.AreEqual(PurchaseResult.Ok, p.BuyMiner("drone"));
            Assert.AreEqual(2 * drone.DamagePerSecond, p.AutomationDps, 1e-9);
            Assert.AreEqual(first * drone.CostGrowth * drone.CostGrowth, p.MinerPrice(drone), 1e-6);
            Assert.AreEqual(PurchaseResult.Locked, p.BuyMiner("excavator"));
            Assert.AreEqual(PurchaseResult.Ok, p.BuyUpgrade("overclock"), "overclock unlocks with the first miner");
        }

        [Test]
        public void Luck_OnlyBoostsRareMaterials()
        {
            var p = NewGame();
            p.AddCoins(1e9);
            p.BuyTool("stone_pickaxe");
            p.BuyUpgrade("luck");
            Assert.AreEqual(1, p.YieldOf(MaterialIds.Stone, MiningSource.Player), 1e-9);
            Assert.AreEqual(1.05, p.YieldOf(MaterialIds.Gold, MiningSource.Player), 1e-9);
        }

        [Test]
        public void Crit_ExpectedFactorAndRoll()
        {
            var p = NewGame();
            p.AddCoins(1e12);
            p.BuyTool("stone_pickaxe");
            for (int i = 0; i < 5; i++) p.BuyUpgrade("critical");
            Assert.AreEqual(0.10, p.CritChance, 1e-9);
            Assert.AreEqual(1 + 0.10 * (2 - 1), p.ExpectedCritFactor, 1e-9);
            var tool = p.FindTool("stone_pickaxe");
            Assert.AreEqual(8, p.RollHitDamage(tool, 4, 0.05, out bool crit), 1e-9);
            Assert.IsTrue(crit);
            Assert.AreEqual(4, p.RollHitDamage(tool, 4, 0.5, out crit), 1e-9);
            Assert.IsFalse(crit);
        }

        [Test]
        public void Offline_NeedsResearch_AndIsCapped()
        {
            var p = NewGame();
            Assert.AreEqual(0, p.OfflineSeconds(3600));
            p.AddCoins(1e9);
            p.BuyTech("logistics");
            p.BuyTech("night_shift");
            Assert.AreEqual(1800, p.OfflineSeconds(3600), 1e-6);
            Assert.AreEqual(8 * 3600 * 0.5, p.OfflineSeconds(100 * 3600), 1e-6);
        }

        [Test]
        public void ExportImport_RoundTrips()
        {
            var p = NewGame();
            p.AddCoins(5e6);
            p.BuyTool("stone_pickaxe");
            p.BuyUpgrade("sharpening");
            p.BuyTech("mining_technique");
            p.BuyMiner("drone");
            p.Collect(MaterialIds.Gold, 7, MiningSource.Player);

            var data = p.Export();
            var q = NewGame();
            q.Import(data);
            Assert.AreEqual(p.Coins, q.Coins, 1e-6);
            Assert.IsTrue(q.OwnsTool("stone_pickaxe"));
            Assert.AreEqual(1, q.UpgradeLevel("sharpening"));
            Assert.IsTrue(q.HasTech("mining_technique"));
            Assert.AreEqual(1, q.MinerCount("drone"));
            Assert.AreEqual(p.Inventory.Get(MaterialIds.Gold), q.Inventory.Get(MaterialIds.Gold), 1e-9);
            Assert.AreEqual(p.Stats[ProgressionStat.Damage], q.Stats[ProgressionStat.Damage], 1e-12);
        }

        [Test]
        public void Import_IgnoresUnknownAndInvalidData()
        {
            var data = new ProgressionSaveData { Coins = double.NaN };
            data.OwnedTools.Add("laser_of_doom");
            data.Upgrades["sharpening"] = 10_000;
            data.Upgrades["removed_upgrade"] = 3;
            data.Miners["drone"] = -5;
            data.Inventory["unobtainium"] = 50;
            var p = NewGame();
            p.Import(data);
            Assert.AreEqual(0, p.Coins);
            Assert.IsFalse(p.OwnsTool("laser_of_doom"));
            Assert.AreEqual(p.FindUpgrade("sharpening").MaxLevel, p.UpgradeLevel("sharpening"));
            Assert.AreEqual(0, p.MinerCount("drone"));
            Assert.IsTrue(p.OwnsTool("wooden_pickaxe"));
        }
    }

    public class TierAndAutomationTests
    {
        [Test]
        public void Destruction_RefusesMaterialsAboveToolTier()
        {
            var w = TestMountains.BuildSmall();
            var p = FindMaterial(w, MaterialIds.Iron);
            Assert.IsTrue(p.HasValue, "test mountain needs iron");
            var d = new DestructionService(w) { ToolTier = 1, SpillRadius = 0 };
            long before = w.State.RemainingUnits;
            var r = d.Hit(p.Value, 1000, MiningSource.Player);
            Assert.IsTrue(r.TooHard);
            Assert.AreEqual(0, r.UnitsRemoved);
            Assert.AreEqual(before, w.State.RemainingUnits);
            d.ToolTier = 2;
            r = d.Hit(p.Value, 1000, MiningSource.Player);
            Assert.IsFalse(r.TooHard);
            Assert.Greater(r.UnitsRemoved, 0);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void Changed_ReportsMaterial()
        {
            var w = TestMountains.BuildSmall();
            var p = FindMaterial(w, MaterialIds.Stone).Value;
            byte seen = 0;
            w.State.Changed += c => seen = c.Material;
            new DestructionService(w).Hit(p, 2, MiningSource.Player);
            Assert.AreEqual(MaterialIds.Stone, seen);
        }

        [Test]
        public void AutomationDriver_RemovesAboutTheExpectedUnits_AndCreditsProgression()
        {
            var w = TestMountains.BuildSmall();
            var scheduler = new VoxelOperationScheduler();
            var edits = new MountainEditService(w, scheduler, 7);
            var comp = MountainComposition.FromWorld(w, withLayers: false);
            var prog = new ProgressionService(GameModeRules.Classic(), w.Materials, ToolCatalog.CreateDefault());
            w.State.Changed += c => { if (c.Delta < 0) prog.Collect(c.Material, -c.Delta, c.Source); };
            var driver = new AutomationDriver(w, edits, comp.AverageResistance, 1);

            double dps = 100;
            for (int i = 0; i < 600; i++) // 10 s at 60 fps
            {
                driver.Tick(1.0 / 60, dps);
                scheduler.Tick(25_000);
            }
            scheduler.Flush();
            double expected = driver.UnitsPerSecond(dps) * 10;
            long removed = w.State.DestroyedBy(MiningSource.Automation);
            Assert.That(removed, Is.InRange(expected * 0.9, expected * 1.01));
            Assert.Greater(prog.InventoryValue, 0);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void Composition_MatchesMountainUnits()
        {
            var w = TestMountains.BuildSmall();
            var comp = MountainComposition.FromWorld(w);
            Assert.AreEqual(w.State.InitialUnits, comp.TotalUnits, 0.5);
            double layers = 0;
            foreach (var l in comp.Layers) layers += l.Total;
            Assert.AreEqual(comp.TotalUnits, layers, 0.5);
            Assert.Greater(comp.AverageResistance, 1);
            Assert.Greater(comp.Layers[0].Units[MaterialIds.Dirt] + comp.Layers[0].Units[MaterialIds.Sand], comp.Layers[0].Units[MaterialIds.Stone],
                "surface is mostly dirt/sand");
        }

        private static Int3? FindMaterial(MountainWorld w, byte material)
        {
            foreach (var c in w.Voxels.Chunks())
            {
                var o = c.Origin;
                for (int i = 0; i < Voxels.VoxelChunk.Volume; i++)
                    if (c.Materials[i] == material && c.IsSolid(i))
                        return new Int3(o.X + Voxels.VoxelChunk.IndexX(i), o.Y + Voxels.VoxelChunk.IndexY(i), o.Z + Voxels.VoxelChunk.IndexZ(i));
            }
            return null;
        }
    }
}
