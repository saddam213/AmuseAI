using Amuse.App.Common;
using Amuse.App.Views;
using Amuse.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace Amuse.App.Services
{
    /// <summary>
    /// The presets of the user: the named presets of each pipeline
    /// </summary>
    public sealed class PresetService : IPresetService
    {
        private readonly UserSettings _userSettings;
        private readonly ILogger<PresetService> _logger;
        private readonly ObservableCollection<PresetModel> _presets;

        /// <summary>
        /// Initializes a new instance of the <see cref="PresetService"/> class.
        /// </summary>
        /// <param name="userSettings">The user settings.</param>
        /// <param name="logger">The logger.</param>
        public PresetService(UserSettings userSettings, ILogger<PresetService> logger)
        {
            _userSettings = userSettings;
            _logger = logger;
            _presets = [.. _userSettings.Presets.Where(x => !x.IsLastUsed).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)];
        }

        /// <summary>
        /// Gets the named presets of every pipeline.
        /// </summary>
        public ObservableCollection<PresetModel> Presets => _presets;


        /// <summary>
        /// Gets the named presets of a pipeline.
        /// </summary>
        /// <param name="pipelineType">The pipeline.</param>
        /// <returns>The presets, ordered by name.</returns>
        public IReadOnlyList<PresetModel> GetPresets(PipelineType pipelineType)
        {
            return _presets.Where(x => x.PipelineType == pipelineType).ToList();
        }


        /// <summary>
        /// Gets a named preset of a pipeline.
        /// </summary>
        /// <param name="pipelineType">The pipeline.</param>
        /// <param name="name">The name of the preset.</param>
        /// <returns>The preset, or null.</returns>
        public PresetModel GetPreset(PipelineType pipelineType, string name)
        {
            return _presets.FirstOrDefault(x => x.PipelineType == pipelineType && string.Equals(x.Name, name?.Trim(), StringComparison.CurrentCultureIgnoreCase));
        }


        /// <summary>
        /// Gets the setup that was last used with a model in a view.
        /// </summary>
        /// <param name="pipelineType">The pipeline of the model.</param>
        /// <param name="modelId">The model.</param>
        /// <param name="view">The view.</param>
        /// <returns>The setup, or null.</returns>
        public PresetModel GetLastUsed(PipelineType pipelineType, int modelId, View view)
        {
            return _userSettings.Presets.FirstOrDefault(x => IsLastUsed(x, pipelineType, modelId, view));
        }


        /// <summary>
        /// Saves a named preset, a preset of the same pipeline with the same name is replaced.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <returns>The preset that was saved.</returns>
        public async Task<PresetModel> SaveAsync(PresetModel preset)
        {
            ArgumentNullException.ThrowIfNull(preset);
            if (string.IsNullOrWhiteSpace(preset.Name))
                throw new ArgumentException("A preset needs a name.", nameof(preset));

            var saved = preset with { Name = preset.Name.Trim(), IsLastUsed = false, ModelId = 0 };
            var existing = GetPreset(saved.PipelineType, saved.Name);
            _userSettings.Presets.Add(saved);
            if (existing is not null)
            {
                _userSettings.Presets.Remove(existing);
                _presets[_presets.IndexOf(existing)] = saved;
            }
            else
            {
                _presets.Insert(GetInsertIndex(saved.Name), saved);
            }
            await _userSettings.SaveAsync();
            _logger.LogInformation("[PresetService] [Save] Preset saved, Name: {Name}, Pipeline: {Pipeline}", saved.Name, saved.PipelineType);
            return saved;
        }


        /// <summary>
        /// Renames a named preset.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <param name="name">The new name.</param>
        /// <returns>The renamed preset.</returns>
        public async Task<PresetModel> RenameAsync(PresetModel preset, string name)
        {
            ArgumentNullException.ThrowIfNull(preset);
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A preset needs a name.", nameof(name));

            _userSettings.Presets.Remove(preset);
            _presets.Remove(preset);
            return await SaveAsync(preset with { Name = name });
        }


        /// <summary>
        /// Deletes a named preset.
        /// </summary>
        /// <param name="preset">The preset.</param>
        public async Task DeleteAsync(PresetModel preset)
        {
            if (preset is null || !_userSettings.Presets.Remove(preset))
                return;

            _presets.Remove(preset);
            await _userSettings.SaveAsync();
            _logger.LogInformation("[PresetService] [Delete] Preset deleted, Name: {Name}, Pipeline: {Pipeline}", preset.Name, preset.PipelineType);
        }


        /// <summary>
        /// Saves the setup that was last used with a model in a view, replacing the one saved before.
        /// </summary>
        /// <param name="preset">The setup, with its model.</param>
        public async Task SaveLastUsedAsync(PresetModel preset)
        {
            if (preset is null || preset.ModelId == 0)
                return;

            var saved = preset with { Name = null, IsLastUsed = true };
            _userSettings.Presets.RemoveAll(x => IsLastUsed(x, saved.PipelineType, saved.ModelId, saved.View));
            _userSettings.Presets.Add(saved);
            await _userSettings.SaveAsync();
        }


        /// <summary>
        /// Deletes the setup that was last used with a model in a view.
        /// </summary>
        /// <param name="pipelineType">The pipeline of the model.</param>
        /// <param name="modelId">The model.</param>
        /// <param name="view">The view.</param>
        public async Task DeleteLastUsedAsync(PipelineType pipelineType, int modelId, View view)
        {
            if (_userSettings.Presets.RemoveAll(x => IsLastUsed(x, pipelineType, modelId, view)) == 0)
                return;

            await _userSettings.SaveAsync();
            _logger.LogInformation("[PresetService] [DeleteLastUsed] Last Used deleted, Pipeline: {Pipeline}, Model: {ModelId}, View: {View}", pipelineType, modelId, view);
        }


        /// <summary>
        /// Determines whether a preset is the setup that was last used with a model in a view.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <param name="pipelineType">The pipeline of the model.</param>
        /// <param name="modelId">The model.</param>
        /// <param name="view">The view.</param>
        private static bool IsLastUsed(PresetModel preset, PipelineType pipelineType, int modelId, View view)
        {
            return preset.IsLastUsed && preset.PipelineType == pipelineType && preset.ModelId == modelId && preset.View == view;
        }


        /// <summary>
        /// Gets the index a preset is inserted at to keep the presets ordered by name.
        /// </summary>
        /// <param name="name">The name of the preset.</param>
        private int GetInsertIndex(string name)
        {
            var index = 0;
            while (index < _presets.Count && StringComparer.CurrentCultureIgnoreCase.Compare(_presets[index].Name, name) < 0)
            {
                index++;
            }
            return index;
        }
    }


    public interface IPresetService
    {
        ObservableCollection<PresetModel> Presets { get; }

        IReadOnlyList<PresetModel> GetPresets(PipelineType pipelineType);
        PresetModel GetPreset(PipelineType pipelineType, string name);
        PresetModel GetLastUsed(PipelineType pipelineType, int modelId, View view);

        Task<PresetModel> SaveAsync(PresetModel preset);
        Task<PresetModel> RenameAsync(PresetModel preset, string name);
        Task DeleteAsync(PresetModel preset);
        Task SaveLastUsedAsync(PresetModel preset);
        Task DeleteLastUsedAsync(PipelineType pipelineType, int modelId, View view);
    }
}
