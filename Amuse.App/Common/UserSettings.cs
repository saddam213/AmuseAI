using Amuse.App.Presets;
using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Amuse.App.Common
{
    /// <summary>
    /// What the user creates in the application, kept in UserSettings.json apart from Settings.json so a settings update never replaces it.
    /// </summary>
    public sealed class UserSettings
    {
        public const string FileName = "UserSettings.json";
        public const int CurrentVersion = 1;
        private readonly SemaphoreSlim _saveLock = new SemaphoreSlim(1, 1);
        private readonly List<JsonElement> _unreadablePresets = [];
        private string _filePath;

        public int Version { get; set; } = CurrentVersion;
        public List<PresetModel> Presets { get; set; } = [];

        [JsonIgnore]
        public string FilePath => _filePath;


        /// <summary>
        /// Loads the user settings of a data directory, a directory without the file starts empty.
        /// A preset that can't be read, such as one saved by a newer version, is kept as it is and written back when the settings are saved.
        /// A file that can't be read at all is kept as UserSettings.json.bak and is not overwritten with an empty one.
        /// </summary>
        /// <param name="directory">The data directory.</param>
        /// <returns>The user settings.</returns>
        public static UserSettings Load(string directory)
        {
            var filePath = Path.Combine(directory, FileName);
            var userSettings = default(UserSettings);
            if (File.Exists(filePath))
            {
                userSettings = ReadFile(filePath);
                if (userSettings is null)
                    File.Copy(filePath, filePath + ".bak", true);
            }

            userSettings ??= new UserSettings();
            userSettings._filePath = filePath;
            return userSettings;
        }


        /// <summary>
        /// Saves the user settings, one save at a time.
        /// </summary>
        public async Task SaveAsync()
        {
            if (string.IsNullOrEmpty(_filePath))
                throw new InvalidOperationException("The user settings have no file.");

            var snapshot = new UserSettings
            {
                Version = Version,
                Presets = [.. Presets]
            };
            var unreadablePresets = _unreadablePresets.ToArray();

            await _saveLock.WaitAsync();
            try
            {
                var document = JsonSerializer.SerializeToNode(snapshot, Json.DefaultOptions);
                var presets = document[nameof(Presets)].AsArray();
                foreach (var unreadablePreset in unreadablePresets)
                {
                    presets.Add(JsonNode.Parse(unreadablePreset.GetRawText()));
                }
                await Json.SaveAsync(_filePath, document);
            }
            finally
            {
                _saveLock.Release();
            }
        }


        /// <summary>
        /// Reads a user settings file one preset at a time.
        /// </summary>
        /// <param name="filePath">The file path.</param>
        /// <returns>The user settings, null when the file is not a user settings file.</returns>
        private static UserSettings ReadFile(string filePath)
        {
            try
            {
                using (var stream = File.OpenRead(filePath))
                using (var document = JsonDocument.Parse(stream))
                {
                    var root = document.RootElement;
                    if (root.ValueKind != JsonValueKind.Object)
                        return null;

                    var userSettings = new UserSettings();
                    if (root.TryGetProperty(nameof(Version), out var version) && version.TryGetInt32(out var versionNumber))
                        userSettings.Version = versionNumber;

                    if (root.TryGetProperty(nameof(Presets), out var presets) && presets.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var element in presets.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object))
                        {
                            if (!TryReadPreset(element, out var preset))
                                userSettings._unreadablePresets.Add(element.Clone());
                            else if (preset?.Options is not null)
                                userSettings.Presets.Add(preset);
                        }
                    }
                    return userSettings;
                }
            }
            catch (Exception ex)
            {
                Log.Logger.Error("[UserSettings] [Load] The user settings could not be read, File: {FilePath}, Error: {Error}", filePath, ex.Message);
                return null;
            }
        }


        /// <summary>
        /// Reads a preset.
        /// </summary>
        /// <param name="element">The JSON of the preset.</param>
        /// <param name="preset">The preset.</param>
        /// <returns><c>true</c> if the preset was read, <c>false</c> if this version can't read it.</returns>
        private static bool TryReadPreset(JsonElement element, out PresetModel preset)
        {
            try
            {
                preset = element.Deserialize<PresetModel>(Json.DefaultOptions);
                return true;
            }
            catch (JsonException ex)
            {
                Log.Logger.Warning("[UserSettings] [Load] A preset could not be read and is kept as it is, Error: {Error}", ex.Message);
                preset = null;
                return false;
            }
        }
    }
}
