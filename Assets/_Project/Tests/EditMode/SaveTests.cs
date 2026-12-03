using System.IO;
using DestroyAMountain.Mountain;
using DestroyAMountain.Save;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class SaveTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "dam_save_tests_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static MountainWorld DamagedWorld()
        {
            var w = TestMountains.BuildSmall();
            var edits = new MountainEditService(w, new VoxelOperationScheduler(), 3);
            edits.RemoveAnywhere(123_456, MiningSource.Player);
            edits.Scheduler.Flush();
            edits.RestoreAnywhere(1_111, MiningSource.External);
            edits.Scheduler.Flush();
            new DestructionService(w).Hit(new DestroyAMountain.Core.Int3(10, w.Voxels.SurfaceHeight(10, 32), 32), 1, MiningSource.Player);
            return w;
        }

        [Test]
        public void SnapshotRoundTripRestoresExactState()
        {
            var w = DamagedWorld();
            var snap = MountainSnapshotCodec.Capture(w);
            Assert.Greater(snap.Chunks.Count, 0);

            var fresh = TestMountains.BuildSmall();
            MountainSnapshotCodec.Apply(fresh, snap);
            Assert.AreEqual(w.State.RemainingUnits, fresh.State.RemainingUnits);
            Assert.AreEqual(w.State.TotalDestroyed, fresh.State.TotalDestroyed);
            Assert.AreEqual(w.State.TotalRestored, fresh.State.TotalRestored);
            foreach (var c in w.Voxels.Chunks())
            {
                var f = fresh.Voxels.GetChunk(c.Coord.X, c.Coord.Y, c.Coord.Z);
                Assert.AreEqual(c.RemainingUnits, f.RemainingUnits);
                Assert.AreEqual(c.DestroyedCount, f.DestroyedCount);
            }
            TestMountains.AssertConsistent(fresh);
        }

        [Test]
        public void SnapshotForAnotherMountainIsRejected()
        {
            var snap = MountainSnapshotCodec.Capture(DamagedWorld());
            var other = MountainBuilder.Build(MountainPresets.TrainingHill(), MaterialCatalog.CreateDefault());
            Assert.Throws<InvalidDataException>(() => MountainSnapshotCodec.Apply(other, snap));
        }

        [Test]
        public void TamperedCountersAreRejected()
        {
            var snap = MountainSnapshotCodec.Capture(DamagedWorld());
            snap.RemainingUnits += 1000;
            Assert.Throws<InvalidDataException>(() => MountainSnapshotCodec.Apply(TestMountains.BuildSmall(), snap));
        }

        [Test]
        public void SerializerRoundTripAndChecksum()
        {
            var data = new GameSaveData { Mountain = MountainSnapshotCodec.Capture(DamagedWorld()), PlayTimeSeconds = 12.5 };
            data.Stats["hits"] = 99;
            string text = SaveSerializer.Serialize(data);
            var back = SaveSerializer.Deserialize(text);
            Assert.AreEqual(12.5, back.PlayTimeSeconds);
            Assert.AreEqual(99, back.Stats["hits"]);
            Assert.AreEqual(data.Mountain.RemainingUnits, back.Mountain.RemainingUnits);

            string corrupted = text.Replace("\"PlayTimeSeconds\": 12.5", "\"PlayTimeSeconds\": 99.5");
            Assert.AreNotEqual(text, corrupted);
            Assert.Throws<InvalidDataException>(() => SaveSerializer.Deserialize(corrupted));
            Assert.Throws<InvalidDataException>(() => SaveSerializer.Deserialize(text.Substring(0, text.Length / 2)));
        }

        [Test]
        public void StoreKeepsBackupAndRecoversFromCorruption()
        {
            var store = new SaveFileStore(_dir);
            store.Save(0, new GameSaveData { PlayTimeSeconds = 1 });
            store.Save(0, new GameSaveData { PlayTimeSeconds = 2 });
            Assert.AreEqual(2, store.Load(0).Data.PlayTimeSeconds);
            Assert.IsTrue(File.Exists(store.PathFor(0) + ".bak"));

            File.WriteAllText(store.PathFor(0), "garbage");
            var r = store.Load(0);
            Assert.AreEqual(SaveLoadStatus.RecoveredFromBackup, r.Status);
            Assert.AreEqual(1, r.Data.PlayTimeSeconds);

            File.WriteAllText(store.PathFor(0) + ".bak", "garbage");
            Assert.AreEqual(SaveLoadStatus.Corrupted, store.Load(0).Status);
            Assert.AreEqual(SaveLoadStatus.NotFound, store.Load(5).Status);
        }

        [Test]
        public void EachModeHasItsOwnSlotBank()
        {
            var store = new SaveFileStore(_dir);
            int streamer = SaveFileStore.ModeSlotOffset; // Streamer mode, slot 0
            store.Save(0, new GameSaveData { PlayTimeSeconds = 1 });
            store.Save(streamer, new GameSaveData { PlayTimeSeconds = 7 });
            Assert.AreEqual(1, store.Load(0).Data.PlayTimeSeconds);
            Assert.AreEqual(7, store.Load(streamer).Data.PlayTimeSeconds);
            CollectionAssert.AreEquivalent(new[] { 0, streamer }, store.ExistingSlots());
            Assert.Throws<System.ArgumentOutOfRangeException>(() => store.PathFor(SaveFileStore.MaxSlots));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => store.PathFor(-1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => store.PathFor(SaveFileStore.ModeSlotOffset * SaveFileStore.MaxModes));
        }

        [Test]
        public void MigratorUpgradesOldFormats()
        {
            int current = GameSaveData.CurrentFormatVersion;
            var migrator = new SaveMigrator(targetVersion: current + 1)
                .Register(current, root => root["GameMode"] = "migrated");
            var data = new GameSaveData { GameMode = "classic" };
            string text = SaveSerializer.Serialize(data); // writes the current format
            var back = SaveSerializer.Deserialize(text, migrator);
            Assert.AreEqual("migrated", back.GameMode);
            Assert.AreEqual(current + 1, back.FormatVersion);
        }

        [Test]
        public void V1Save_MigratesToV2_WithEmptyProgression()
        {
            // A Phase 1 save as written by 0.1.0 (no Progression block).
            var json = "{\"FormatVersion\": 1, \"GameMode\": \"classic\", \"PlayTimeSeconds\": 42.0, " +
                       "\"Player\": {\"ToolId\": \"iron_pickaxe\", \"HasPosition\": false}, \"Stats\": {\"hits\": 3}}";
            var text = SaveSerializer.Magic + " " + SaveSerializer.Sha256Hex(json) + "\n" + json;
            var data = SaveSerializer.Deserialize(text);
            Assert.AreEqual(GameSaveData.CurrentFormatVersion, data.FormatVersion);
            Assert.AreEqual(42.0, data.PlayTimeSeconds);
            Assert.IsNotNull(data.Progression);
            Assert.AreEqual(0, data.Progression.Coins);
            CollectionAssert.AreEqual(new[] { "iron_pickaxe" }, data.Progression.OwnedTools);

            var prog = new DestroyAMountain.Gameplay.ProgressionService(DestroyAMountain.Gameplay.GameModeRules.Classic(),
                DestroyAMountain.Mountain.MaterialCatalog.CreateDefault(), DestroyAMountain.Gameplay.ToolCatalog.CreateDefault());
            prog.Import(data.Progression);
            Assert.IsTrue(prog.OwnsTool("iron_pickaxe"));
            Assert.IsTrue(prog.OwnsTool("wooden_pickaxe"));
        }

        [Test]
        public void ProgressionSurvivesSaveRoundTrip()
        {
            var prog = new DestroyAMountain.Gameplay.ProgressionService(DestroyAMountain.Gameplay.GameModeRules.Streamer(),
                DestroyAMountain.Mountain.MaterialCatalog.CreateDefault(), DestroyAMountain.Gameplay.ToolCatalog.CreateDefault());
            prog.AddCoins(1e7);
            prog.BuyTool("stone_pickaxe");
            prog.BuyMiner("drone");
            prog.BuyUpgrade("sharpening");
            var data = new GameSaveData { GameMode = "streamer", Progression = prog.Export() };
            var back = SaveSerializer.Deserialize(SaveSerializer.Serialize(data));
            var prog2 = new DestroyAMountain.Gameplay.ProgressionService(DestroyAMountain.Gameplay.GameModeRules.Streamer(),
                DestroyAMountain.Mountain.MaterialCatalog.CreateDefault(), DestroyAMountain.Gameplay.ToolCatalog.CreateDefault());
            prog2.Import(back.Progression);
            Assert.AreEqual(prog.Coins, prog2.Coins, 1e-6);
            Assert.AreEqual(1, prog2.MinerCount("drone"));
            Assert.AreEqual(1, prog2.UpgradeLevel("sharpening"));
            Assert.IsTrue(prog2.OwnsTool("stone_pickaxe"));
        }

        [Test]
        public void NewerFormatIsRejected()
        {
            var json = "{\"FormatVersion\": 99}";
            var text = SaveSerializer.Magic + " " + SaveSerializer.Sha256Hex(json) + "\n" + json;
            Assert.Throws<InvalidDataException>(() => SaveSerializer.Deserialize(text));
        }
    }
}
