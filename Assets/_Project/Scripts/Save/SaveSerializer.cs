using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DestroyAMountain.Save
{
    /// <summary>
    /// File format:
    /// <code>
    /// DAMSAVE &lt;sha256-of-json-hex&gt;\n
    /// { ...json... }
    /// </code>
    /// The checksum line detects truncated/corrupted files so the loader can fall back to the backup.
    /// </summary>
    public static class SaveSerializer
    {
        public const string Magic = "DAMSAVE";

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Include,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            TypeNameHandling = TypeNameHandling.None, // never deserialize arbitrary types
        };

        public static string Serialize(GameSaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            data.FormatVersion = GameSaveData.CurrentFormatVersion;
            string json = JsonConvert.SerializeObject(data, Settings);
            return Magic + " " + Sha256Hex(json) + "\n" + json;
        }

        /// <summary>Parses, verifies and migrates a save. Throws <see cref="InvalidDataException"/> on corruption.</summary>
        public static GameSaveData Deserialize(string content, SaveMigrator migrator = null)
        {
            if (string.IsNullOrEmpty(content)) throw new InvalidDataException("Empty save file");
            int nl = content.IndexOf('\n');
            if (nl < 0 || !content.StartsWith(Magic + " ", StringComparison.Ordinal)) throw new InvalidDataException("Missing save header");
            string expected = content.Substring(Magic.Length + 1, nl - Magic.Length - 1).Trim();
            string json = content.Substring(nl + 1);
            if (!string.Equals(expected, Sha256Hex(json), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Save checksum mismatch (file corrupted)");

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException e)
            {
                throw new InvalidDataException("Save JSON is invalid", e);
            }

            (migrator ?? SaveMigrator.Default).Migrate(root);
            var data = root.ToObject<GameSaveData>(JsonSerializer.Create(Settings));
            if (data == null) throw new InvalidDataException("Save JSON is empty");
            return data;
        }

        public static string Sha256Hex(string text)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
