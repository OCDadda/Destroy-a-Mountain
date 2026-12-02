using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DestroyAMountain.Save
{
    /// <summary>
    /// Upgrades raw save JSON one version at a time (v1 -&gt; v2 -&gt; ...). Each step is a small pure
    /// function over the JSON tree, so old saves keep loading after the data model evolves.
    /// Version 1 is the first public format, so no steps are registered yet.
    /// </summary>
    public sealed class SaveMigrator
    {
        public static readonly SaveMigrator Default = new SaveMigrator();

        private readonly Dictionary<int, Action<JObject>> _steps = new Dictionary<int, Action<JObject>>();

        public int TargetVersion { get; }

        public SaveMigrator(int targetVersion = GameSaveData.CurrentFormatVersion)
        {
            TargetVersion = targetVersion;
        }

        /// <summary>Registers the migration from <paramref name="fromVersion"/> to fromVersion + 1.</summary>
        public SaveMigrator Register(int fromVersion, Action<JObject> step)
        {
            _steps[fromVersion] = step ?? throw new ArgumentNullException(nameof(step));
            return this;
        }

        public void Migrate(JObject root)
        {
            int version = root.Value<int?>("FormatVersion") ?? 0;
            if (version > TargetVersion)
                throw new InvalidDataException("Save was created by a newer version of the game (format " + version + ")");
            while (version < TargetVersion)
            {
                if (!_steps.TryGetValue(version, out var step))
                    throw new InvalidDataException("No migration path from save format " + version);
                step(root);
                version++;
                root["FormatVersion"] = version;
            }
        }
    }
}
