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
        public void MigratorUpgradesOldFormats()
        {
            var migrator = new SaveMigrator(targetVersion: 2)
                .Register(1, root => root["GameMode"] = "migrated");
            var data = new GameSaveData { GameMode = "classic" };
            string text = SaveSerializer.Serialize(data); // writes format 1
            var back = SaveSerializer.Deserialize(text, migrator);
            Assert.AreEqual("migrated", back.GameMode);
            Assert.AreEqual(2, back.FormatVersion);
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
