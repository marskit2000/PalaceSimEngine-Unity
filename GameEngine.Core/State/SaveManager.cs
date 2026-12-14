using System;
using System.IO;
using GameEngine.Core.Time;
using Newtonsoft.Json;

namespace GameEngine.Core.State
{
    /// <summary>
    /// Handles JSON serialization and persistence for PlayerState using Newtonsoft.Json.
    /// Defaults to compact JSON (Formatting.None) for smaller payloads and lower GC overhead in Unity,
    /// with atomic temp-file writes to prevent save corruption on mobile platforms.
    /// </summary>
    public sealed class SaveManager
    {
        private readonly JsonSerializerSettings _compactSettings;
        private readonly JsonSerializerSettings _indentedSettings;
        private readonly bool _defaultPrettyPrint;

        public SaveManager(bool defaultPrettyPrint = false)
        {
            _defaultPrettyPrint = defaultPrettyPrint;

            _compactSettings = new JsonSerializerSettings
            {
                Formatting = Formatting.None,
                NullValueHandling = NullValueHandling.Include,
                ObjectCreationHandling = ObjectCreationHandling.Replace
            };

            _indentedSettings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Include,
                ObjectCreationHandling = ObjectCreationHandling.Replace
            };
        }

        public string Serialize(PlayerState state, ITimeProvider timeProvider = null)
        {
            return Serialize(state, timeProvider, _defaultPrettyPrint);
        }

        public string Serialize(PlayerState state, ITimeProvider timeProvider, bool prettyPrint)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (timeProvider != null)
            {
                state.LastSavedUnixTimestamp = timeProvider.GetCurrentUnixTimeSeconds();
            }

            JsonSerializerSettings settings = prettyPrint ? _indentedSettings : _compactSettings;
            return JsonConvert.SerializeObject(state, settings);
        }

        public PlayerState Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Save JSON cannot be null or empty.", nameof(json));
            }

            PlayerState state = JsonConvert.DeserializeObject<PlayerState>(json, _compactSettings);
            if (state == null)
            {
                throw new InvalidDataException("Failed to deserialize PlayerState from JSON.");
            }

            NormalizeAfterLoad(state);
            return state;
        }

        public void SaveToFile(PlayerState state, string filePath, ITimeProvider timeProvider = null)
        {
            SaveToFile(state, filePath, timeProvider, _defaultPrettyPrint);
        }

        /// <summary>
        /// Writes PlayerState atomically via a temporary sibling file so abrupt process termination
        /// (common on iOS/Android) cannot leave behind a truncated or corrupted save file.
        /// </summary>
        public void SaveToFile(PlayerState state, string filePath, ITimeProvider timeProvider, bool prettyPrint)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentNullException(nameof(filePath));
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = Serialize(state, timeProvider, prettyPrint);
            string tempPath = filePath + ".tmp";

            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(filePath))
            {
                string backupPath = filePath + ".bak";
                try
                {
                    File.Replace(tempPath, filePath, backupPath);
                    if (File.Exists(backupPath))
                    {
                        File.Delete(backupPath);
                    }
                }
                catch (PlatformNotSupportedException)
                {
                    File.Delete(filePath);
                    File.Move(tempPath, filePath);
                }
            }
            else
            {
                File.Move(tempPath, filePath);
            }
        }

        public PlayerState LoadFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("Save file not found.", filePath);
            }

            string json = File.ReadAllText(filePath);
            return Deserialize(json);
        }

        private static void NormalizeAfterLoad(PlayerState state)
        {
            if (state.Retainers == null) state.Retainers = new System.Collections.Generic.Dictionary<string, RetainerState>(StringComparer.OrdinalIgnoreCase);
            if (state.Consorts == null) state.Consorts = new System.Collections.Generic.Dictionary<string, ConsortState>(StringComparer.OrdinalIgnoreCase);
            if (state.Heirs == null) state.Heirs = new System.Collections.Generic.List<HeirState>();
            if (state.PermanentHeirBonuses == null) state.PermanentHeirBonuses = new Attributes();
            if (state.LevyCharges == null) state.LevyCharges = new System.Collections.Generic.Dictionary<LevyType, ResourceChargeState>();
            if (state.VisitStamina == null) state.VisitStamina = new ResourceChargeState();
            if (state.SummonEnergy == null) state.SummonEnergy = new ResourceChargeState();
            if (state.AcademySlots == null) state.AcademySlots = new System.Collections.Generic.List<AcademySlotState>();
            if (state.Inventory == null) state.Inventory = new System.Collections.Generic.Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (state.GachaStates == null) state.GachaStates = new System.Collections.Generic.Dictionary<string, GachaBannerState>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
