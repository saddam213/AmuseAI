using Amuse.App.Common;
using Amuse.App.PromptBuilder;
using Amuse.App.Resources;
using Amuse.App.Services;
using Amuse.App.Views;
using Amuse.Common;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Dialogs;
using TensorStack.WPF.Services;

namespace Amuse.App.Controls
{
    /// <summary>
    /// Interaction logic for DiffusionInputControl.xaml
    /// </summary>
    public partial class DiffusionInputControl : BaseControl
    {
        private bool _isResolutionEnabled = true;
        private SizeOption _selectedResolution;
        private bool _isImageInputEnabled;
        private bool _isControlNetEnabled;
        private bool _isModelOptionsVisible;
        private bool _isSteps2Enabled;
        private bool _isGuidance2Enabled;
        private SamplerInputOptions[] _samplers;
        private SchedulerType[] _schedulers;
        private bool _isImageControlNetSupported;
        private bool _isImageToImageControlNetSupported;
        private bool _isMaskEditSupported;
        private int _imageSourceCount = 4;
        private InputTabOption _selectedOption;
        private readonly PresetModel _lastUsedPreset = new PresetModel { Name = AppDefault.PresetLastUsed, IsLastUsed = true };
        private PresetModel _selectedPreset;
        private PresetModel _selectedPresetItem;
        private IPresetService _presetService;
        private bool _isPresetRefreshing;
        private bool _isPresetNaming;
        private string _presetName;

        public DiffusionInputControl()
        {
            LatentTileSizes = [16, 32, 64, 96, 128, 160, 192, 224, 256];
            SeedCommand = new RelayCommand<bool>(GenerateSeed);
            AddTriggerWordCommand = new AsyncRelayCommand<string>(AddTriggerWordAsync);
            PresetItems = [_lastUsedPreset];
            PresetSaveCommand = new AsyncRelayCommand(BeginPresetSaveAsync, CanSavePreset);
            PresetConfirmCommand = new AsyncRelayCommand(ConfirmPresetSaveAsync, CanConfirmPresetSave);
            PresetCancelCommand = new AsyncRelayCommand(CancelPresetSaveAsync);
            PresetDeleteCommand = new AsyncRelayCommand(DeletePresetAsync, CanDeletePreset);
            PromptStudioCommand = new AsyncRelayCommand(OpenPromptStudioAsync);
            InitializeComponent();
            Unloaded += OnControlUnloaded;
        }

        public static readonly DependencyProperty PipelineProperty = DependencyProperty.Register(nameof(Pipeline), typeof(PipelineModel), typeof(DiffusionInputControl), new PropertyMetadata<DiffusionInputControl, PipelineModel>((c, o, n) => c.OnPipelineChanged(o, n)));
        public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(nameof(Options), typeof(GenerateInputOptions), typeof(DiffusionInputControl));
        public static readonly DependencyProperty UpscaleOptionsProperty = DependencyProperty.Register(nameof(UpscaleOptions), typeof(UpscaleInputOptions), typeof(DiffusionInputControl));
        public static readonly DependencyProperty ExtractOptionsProperty = DependencyProperty.Register(nameof(ExtractOptions), typeof(ExtractInputOptions), typeof(DiffusionInputControl));
        public static readonly DependencyProperty AutomationOptionsProperty = DependencyProperty.Register(nameof(AutomationOptions), typeof(AutomationOptions), typeof(DiffusionInputControl));
        public static readonly DependencyProperty IsExecutingProperty = DependencyProperty.Register(nameof(IsExecuting), typeof(bool), typeof(DiffusionInputControl), new PropertyMetadata<DiffusionInputControl>((c) => c.OnIsExecutingChanged()));
        public static readonly DependencyProperty IsAutomatingProperty = DependencyProperty.Register(nameof(IsAutomating), typeof(bool), typeof(DiffusionInputControl));
        public static readonly DependencyProperty AutomationProgressProperty = DependencyProperty.Register(nameof(AutomationProgress), typeof(ProgressInfo), typeof(DiffusionInputControl));

        public View ViewType { get; set; }
        public ProcessType ProcessType { get; set; }
        public RelayCommand<bool> SeedCommand { get; }
        public AsyncRelayCommand PresetSaveCommand { get; }
        public AsyncRelayCommand PresetConfirmCommand { get; }
        public AsyncRelayCommand PresetCancelCommand { get; }
        public AsyncRelayCommand PresetDeleteCommand { get; }
        public ObservableCollection<PresetModel> PresetItems { get; }
        public AsyncRelayCommand<string> AddTriggerWordCommand { get; }
        public AsyncRelayCommand PromptStudioCommand { get; }
        public List<int> LatentTileSizes { get; }

        /// <summary>
        /// Gets a value indicating whether the Prompt Studio is offered, in the views whose prompt describes the whole image or video, or an edit of it.
        /// </summary>
        public bool IsPromptStudioEnabled => ProcessType is ProcessType.TextToImage or ProcessType.ImageToImage or ProcessType.ImageEdit or ProcessType.TextToVideo or ProcessType.ImageToVideo or ProcessType.MediaToVideo;

        public PipelineModel Pipeline
        {
            get { return (PipelineModel)GetValue(PipelineProperty); }
            set { SetValue(PipelineProperty, value); }
        }

        public GenerateInputOptions Options
        {
            get { return (GenerateInputOptions)GetValue(OptionsProperty); }
            set { SetValue(OptionsProperty, value); }
        }

        public UpscaleInputOptions UpscaleOptions
        {
            get { return (UpscaleInputOptions)GetValue(UpscaleOptionsProperty); }
            set { SetValue(UpscaleOptionsProperty, value); }
        }

        public ExtractInputOptions ExtractOptions
        {
            get { return (ExtractInputOptions)GetValue(ExtractOptionsProperty); }
            set { SetValue(ExtractOptionsProperty, value); }
        }

        public AutomationOptions AutomationOptions
        {
            get { return (AutomationOptions)GetValue(AutomationOptionsProperty); }
            set { SetValue(AutomationOptionsProperty, value); }
        }

        public ProgressInfo AutomationProgress
        {
            get { return (ProgressInfo)GetValue(AutomationProgressProperty); }
            set { SetValue(AutomationProgressProperty, value); }
        }

        public bool IsExecuting
        {
            get { return (bool)GetValue(IsExecutingProperty); }
            set { SetValue(IsExecutingProperty, value); }
        }

        public bool IsAutomating
        {
            get { return (bool)GetValue(IsAutomatingProperty); }
            set { SetValue(IsAutomatingProperty, value); }
        }

        public bool IsImageInputEnabled
        {
            get { return _isImageInputEnabled; }
            set { SetProperty(ref _isImageInputEnabled, value); }
        }

        public bool IsControlNetEnabled
        {
            get { return _isControlNetEnabled; }
            set { SetProperty(ref _isControlNetEnabled, value); }
        }

        public bool IsResolutionEnabled
        {
            get { return _isResolutionEnabled; }
            set
            {
                SetProperty(ref _isResolutionEnabled, value);
                if (_isResolutionEnabled)
                {
                    SelectedResolution = Pipeline?.DiffusionModel.Resolutions.FirstOrDefault(x => x.IsDefault);
                }
            }
        }

        public SizeOption SelectedResolution
        {
            get { return _selectedResolution; }
            set
            {
                SetProperty(ref _selectedResolution, value);
                if (_selectedResolution != null && Options != null)
                {
                    Options.Width = _selectedResolution.Width;
                    Options.Height = _selectedResolution.Height;
                }
            }
        }

        public bool IsModelOptionsVisible
        {
            get { return _isModelOptionsVisible; }
            set { SetProperty(ref _isModelOptionsVisible, value); }
        }

        public bool IsSteps2Enabled
        {
            get { return _isSteps2Enabled; }
            set { SetProperty(ref _isSteps2Enabled, value); }
        }

        public bool IsGuidance2Enabled
        {
            get { return _isGuidance2Enabled; }
            set { SetProperty(ref _isGuidance2Enabled, value); }
        }

        public SamplerInputOptions[] Samplers
        {
            get { return _samplers; }
            set { SetProperty(ref _samplers, value); }
        }

        public SchedulerType[] Schedulers
        {
            get { return _schedulers; }
            set { SetProperty(ref _schedulers, value); }
        }

        public bool IsImageControlNetSupported
        {
            get { return _isImageControlNetSupported; }
            set { SetProperty(ref _isImageControlNetSupported, value); }
        }

        public bool IsImageToImageControlNetSupported
        {
            get { return _isImageToImageControlNetSupported; }
            set { SetProperty(ref _isImageToImageControlNetSupported, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the model can edit what is under the mask.
        /// </summary>
        public bool IsMaskEditSupported
        {
            get { return _isMaskEditSupported; }
            set { SetProperty(ref _isMaskEditSupported, value); }
        }

        /// <summary>
        /// Gets or sets the number of image sources to choose from, the fifth is the list of a model that takes more than four images.
        /// </summary>
        public int ImageSourceCount
        {
            get { return _imageSourceCount; }
            set { SetProperty(ref _imageSourceCount, value); }
        }

        public InputTabOption SelectedOption
        {
            get { return _selectedOption; }
            set { SetProperty(ref _selectedOption, value); }
        }

        public PresetModel SelectedPreset
        {
            get { return _selectedPreset; }
            set { SetProperty(ref _selectedPreset, value); }
        }

        public PresetModel SelectedPresetItem
        {
            get { return _selectedPresetItem; }
            set
            {
                if (SetProperty(ref _selectedPresetItem, value) && !_isPresetRefreshing && value is not null)
                    OnPresetSelected(value);
            }
        }

        public bool IsPresetNaming
        {
            get { return _isPresetNaming; }
            set { SetProperty(ref _isPresetNaming, value); }
        }

        public string PresetName
        {
            get { return _presetName; }
            set { SetProperty(ref _presetName, value); }
        }

        private IPresetService PresetService
        {
            get
            {
                if (_presetService is null)
                {
                    _presetService = App.GetService<IPresetService>();
                    if (_presetService is not null)
                        _presetService.Presets.CollectionChanged += OnPresetsChanged;
                }
                return _presetService;
            }
        }


        private Task OnPipelineChanged(PipelineModel oldPipeline, PipelineModel newPipeline)
        {
            if (newPipeline is null || newPipeline.DiffusionModel is null)
            {
                IsModelOptionsVisible = false;
                return Task.CompletedTask;
            }

            var oldModel = oldPipeline?.DiffusionModel;
            var oldOptions = oldModel?.DefaultOptions;
            var newModel = newPipeline?.DiffusionModel;
            var newOptions = newModel?.DefaultOptions;

            if (oldModel == newModel)
            {
                var activePreset = GetActivePreset();
                Options.LoraOptions = CreateLoraOptions(newPipeline, MergeLoraOptions(Options.LoraOptions, activePreset?.Options.LoraOptions));
                if (oldPipeline?.ControlNetModel != newPipeline.ControlNetModel)
                    Options.ControlType = newPipeline.ControlNetModel?.ControlType ?? ControlNetType.None;

                if (oldPipeline?.UpscaleModel != newPipeline.UpscaleModel || oldPipeline?.ExtractModel != newPipeline.ExtractModel)
                    ApplyModelOptions(activePreset);

                return Task.CompletedTask;
            }

            SaveLastUsed(oldPipeline);

            // UI Flags
            IsSteps2Enabled = newOptions.Steps2 > 0;
            IsGuidance2Enabled = newOptions.GuidanceScale2 > 0;
            IsModelOptionsVisible = newPipeline.UpscaleModel is not null || newPipeline.ExtractModel is not null;
            IsImageControlNetSupported = newPipeline.DiffusionModel.ProcessTypes.Contains(ProcessType.ImageControlNet);
            IsImageToImageControlNetSupported = newPipeline.DiffusionModel.ProcessTypes.Contains(ProcessType.ImageToImageControlNet);
            IsMaskEditSupported = ViewType == View.ImageInpaint && newPipeline.IsReferenceSupported;
            ImageSourceCount = ViewType == View.ImageEdit && newOptions.InputImageMaxCount > 0 ? Math.Min(newOptions.InputImageMaxCount, 5) : 4;

            var previousOptions = Options;
            Options = new GenerateInputOptions
            {
                // Keep
                Prompt = previousOptions?.Prompt,
                NegativePrompt = previousOptions?.NegativePrompt,
                Seed = previousOptions?.Seed ?? 0,
                LoraOptions = CreateLoraOptions(newPipeline, previousOptions?.LoraOptions),
                Strength = GetDefaultStrength(newPipeline, previousOptions),
                ControlNetStrength = IsImageControlNetSupported ? (previousOptions?.ControlNetStrength ?? 0.7f) : 1f,
                ControlType = newPipeline.ControlNetModel?.ControlType ?? ControlNetType.None,
                IsSource2Enabled = ProcessType == ProcessType.ImageToVideo ? (previousOptions?.IsSource2Enabled ?? false) && newOptions.IsFirstFrameLastFrameEnabled : ImageSourceCount > 1 && (previousOptions?.IsSource2Enabled ?? false),
                IsSource3Enabled = ImageSourceCount > 2 && (previousOptions?.IsSource3Enabled ?? false),
                IsSource4Enabled = ImageSourceCount > 3 && (previousOptions?.IsSource4Enabled ?? false),
                IsSourceListEnabled = ImageSourceCount > 4 && (previousOptions?.IsSourceListEnabled ?? false),
                MaskGrow = previousOptions?.MaskGrow ?? GetDefaultMaskGrow(),
                MaskFeather = previousOptions?.MaskFeather ?? GenerateInputOptions.DefaultMaskFeather,
                IsMaskEditEnabled = previousOptions?.IsMaskEditEnabled ?? false,

                // Update
                Steps = newOptions.Steps,
                Steps2 = newOptions.Steps2,
                GuidanceScale = newOptions.GuidanceScale,
                GuidanceScale2 = newOptions.GuidanceScale2,
                Frames = newOptions.Frames,
                FrameRate = newOptions.FrameRate,
                FrameChunk = newOptions.FrameChunk,
                FrameChunkOverlap = newOptions.FrameChunkOverlap,
                NoiseCondition = newOptions.NoiseCondition,
                IsVaeTilingEnabled = newOptions.IsVaeTilingEnabled,
                IsVaeSlicingEnabled = newOptions.IsVaeSlicingEnabled,
                ClipSkip = newOptions.ClipSkip,
                MoeBoundary = newOptions.MoeBoundary,

                LatentUpscale = LatentUpscale.None,
                LatentUpscaleSteps = newOptions.LatentUpscaleSteps,
                LatentUpscaleTileSize = newOptions.LatentUpscaleTileSize,
                LatentUpscaleStrength = newOptions.LatentUpscaleStrength,
            };

            //Resolution
            SelectedResolution = newModel?.Resolutions.FirstOrDefault(x => x.Width == _selectedResolution?.Width && x.Height == _selectedResolution?.Height)
                              ?? newModel?.Resolutions.OrderByDescending(x => x.IsDefault).FirstOrDefault();

            //Samplers
            Samplers = newOptions.Samplers.Copy();
            Schedulers = newOptions.Schedulers ?? Enum.GetValues<SchedulerType>();
            Options.SamplerOptions = Samplers.FirstOrDefault(x => x.Sampler == newOptions.Sampler);

            // Automation
            AutomationOptions = new AutomationOptions
            {
                ViewType = ViewType
            };

            if (_selectedPreset?.PipelineType != newModel.Pipeline)
                SelectedPreset = null;

            IsPresetNaming = false;
            RefreshPresets();
            ApplyPreset(GetActivePreset());
            return Task.CompletedTask;
        }


        /// <summary>
        /// Gets the strength the options start with, lower for an outpaint without a reference.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="previousOptions">The previous options.</param>
        private float GetDefaultStrength(PipelineModel pipeline, GenerateInputOptions previousOptions)
        {
            if (ProcessType == ProcessType.ImageToImage && !IsImageControlNetSupported)
                return previousOptions?.Strength ?? 0.7f;

            if (ViewType == View.ImageOutpaint && !pipeline.IsReferenceSupported)
                return 0.8f;

            return 1f;
        }


        /// <summary>
        /// Gets the default mask grow of the view.
        /// </summary>
        private int GetDefaultMaskGrow()
        {
            return ViewType == View.ImageInpaint ? GenerateInputOptions.DefaultMaskGrow : 8;
        }


        /// <summary>
        /// Fills the preset list with Last Used and the presets of the pipeline of the model, and selects the preset the options follow.
        /// A preset that was replaced is followed by its name, a preset that was deleted falls back to Last Used.
        /// </summary>
        private void RefreshPresets()
        {
            var model = Pipeline?.DiffusionModel;
            _isPresetRefreshing = true;
            try
            {
                PresetItems.Clear();
                PresetItems.Add(_lastUsedPreset);
                if (model is not null && PresetService is not null)
                {
                    foreach (var preset in PresetService.GetPresets(model.Pipeline))
                    {
                        PresetItems.Add(preset);
                    }
                }

                if (_selectedPreset is not null)
                    SelectedPreset = PresetItems.FirstOrDefault(x => ReferenceEquals(x, _selectedPreset))
                                  ?? PresetItems.FirstOrDefault(x => !x.IsLastUsed && string.Equals(x.Name, _selectedPreset.Name, StringComparison.CurrentCultureIgnoreCase));

                SelectedPresetItem = _selectedPreset ?? _lastUsedPreset;
            }
            finally
            {
                _isPresetRefreshing = false;
            }
        }


        /// <summary>
        /// Called when a preset is selected in the list. A named preset is applied, Last Used brings back the setup that was last used with the model.
        /// </summary>
        /// <param name="preset">The preset that was selected.</param>
        private void OnPresetSelected(PresetModel preset)
        {
            if (preset.IsLastUsed)
            {
                SelectedPreset = null;
                ApplyPreset(GetActivePreset());
                return;
            }

            SaveLastUsed(Pipeline);
            SelectedPreset = preset;
            ApplyPreset(preset);
        }


        /// <summary>
        /// Called when the presets of the user change, in this view or in another.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="NotifyCollectionChangedEventArgs"/> instance containing the event data.</param>
        private void OnPresetsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            RefreshPresets();
        }


        /// <summary>
        /// Shows the name box so the options can be saved as a preset, it starts with the name of the preset that is selected.
        /// </summary>
        private Task BeginPresetSaveAsync()
        {
            PresetName = _selectedPreset?.Name ?? string.Empty;
            IsPresetNaming = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                PresetNameTextBox.Focus();
                PresetNameTextBox.SelectAll();
            });
            return Task.CompletedTask;
        }


        /// <summary>
        /// Saves the options as a preset with the name in the name box and selects it, a preset of the pipeline with that name is replaced.
        /// </summary>
        private async Task ConfirmPresetSaveAsync()
        {
            try
            {
                var preset = CreatePreset(PresetName.Trim());
                if (preset is null)
                    return;

                SelectedPreset = await PresetService.SaveAsync(preset);
                IsPresetNaming = false;
                RefreshPresets();
            }
            catch (Exception ex)
            {
                await DialogService.ShowErrorAsync(AppErrors.PresetSaveTitle, ex.Message);
            }
        }


        /// <summary>
        /// Hides the name box without saving.
        /// </summary>
        private Task CancelPresetSaveAsync()
        {
            IsPresetNaming = false;
            return Task.CompletedTask;
        }


        /// <summary>
        /// Deletes the preset that is selected, or resets Last Used when no preset is selected, once the user agrees.
        /// </summary>
        private async Task DeletePresetAsync()
        {
            if (_selectedPreset is null)
            {
                await ResetLastUsedAsync();
                return;
            }

            try
            {
                var preset = _selectedPreset;
                var message = string.Format(AppDefault.PresetDeleteMessage, preset.Name);
                if (!await DialogService.ShowMessageAsync(AppDefault.PresetDeleteTitle, message, MessageDialogType.YesNo, MessageBoxIconType.Question, MessageBoxStyleType.Info))
                    return;

                SelectedPreset = null;
                await PresetService.DeleteAsync(preset);
                RefreshPresets();
            }
            catch (Exception ex)
            {
                await DialogService.ShowErrorAsync(AppErrors.PresetDeleteTitle, ex.Message);
            }
        }


        /// <summary>
        /// Resets Last Used of the model in this view to the defaults of the model once the user agrees, the prompts, the seed and the LoRAs are kept.
        /// </summary>
        private async Task ResetLastUsedAsync()
        {
            try
            {
                var model = Pipeline.DiffusionModel;
                var message = string.Format(AppDefault.PresetResetMessage, model.Name);
                if (!await DialogService.ShowMessageAsync(AppDefault.PresetResetTitle, message, MessageDialogType.YesNo, MessageBoxIconType.Warning, MessageBoxStyleType.Warning))
                    return;

                await PresetService.DeleteLastUsedAsync(model.Pipeline, model.Id, ViewType);
                Options.MaskGrow = GetDefaultMaskGrow();
                Options.MaskFeather = GenerateInputOptions.DefaultMaskFeather;
                await OnPipelineChanged(null, Pipeline);
                IsResolutionEnabled = true;
            }
            catch (Exception ex)
            {
                await DialogService.ShowErrorAsync(AppErrors.PresetResetTitle, ex.Message);
            }
        }


        /// <summary>
        /// Determines whether the options can be saved as a preset: a model is selected.
        /// </summary>
        private bool CanSavePreset()
        {
            return Pipeline?.DiffusionModel is not null && Options is not null;
        }


        /// <summary>
        /// Determines whether the name in the name box can be used: it is not empty and is not the name of Last Used.
        /// </summary>
        private bool CanConfirmPresetSave()
        {
            var name = _presetName?.Trim();
            return CanSavePreset() && !string.IsNullOrEmpty(name) && !string.Equals(name, _lastUsedPreset.Name, StringComparison.CurrentCultureIgnoreCase);
        }


        /// <summary>
        /// Determines whether the preset can be deleted or Last Used reset: a model is selected.
        /// </summary>
        private bool CanDeletePreset()
        {
            return CanSavePreset();
        }


        /// <summary>
        /// Applies a preset to the options: the generate options, and the upscale and extract options when the pipeline has a model they were saved for.
        /// The prompts, the seed and the models are not changed, and Last Used leaves the inputs of the view as they are.
        /// </summary>
        /// <param name="preset">The preset.</param>
        public void ApplyPreset(PresetModel preset)
        {
            if (preset is null)
                return;

            ApplyOptions(preset.Options, preset.View, false, !preset.IsLastUsed);
            ApplyModelOptions(preset);
        }


        /// <summary>
        /// Applies a history item to the options: its generate options with the prompts and the seed, and its upscale and extract options
        /// when the pipeline has the model they were set for. The options follow Last Used again, the models are not changed.
        /// </summary>
        /// <param name="history">The history item.</param>
        public void ApplyHistory(DiffusionHistory history)
        {
            if (history?.Options is null)
                return;

            SelectedPreset = null;
            ApplyOptions(history.Options, history.Source, true, true);
            RefreshPresets();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                if (history.UpscaleOptions is not null && Pipeline?.UpscaleModel?.Name == history.UpscaleModel)
                    UpscaleOptions?.CopyFrom(history.UpscaleOptions);

                if (history.ExtractOptions is not null && Pipeline?.ExtractModel?.Name == history.ExtractModel)
                    ExtractOptions?.CopyFrom(history.ExtractOptions);
            });
        }


        /// <summary>
        /// Creates a preset from the options as they are set now.
        /// </summary>
        /// <param name="name">The name of the preset.</param>
        /// <returns>The preset, null when no model is selected.</returns>
        public PresetModel CreatePreset(string name)
        {
            return PresetModel.Create(name, Pipeline, ViewType, Options, UpscaleOptions, ExtractOptions);
        }


        /// <summary>
        /// Applies saved options to the options of the model that is selected. Values the model does not use keep its defaults,
        /// the sampler and the resolution are matched to the ones the model has, and LoRA strengths go to the adapters that are selected.
        /// </summary>
        /// <param name="source">The saved options.</param>
        /// <param name="sourceView">The view the options were saved in, values that belong to a view are only applied in that view.</param>
        /// <param name="includePrompt">if set to <c>true</c> the prompts and the seed are applied too.</param>
        /// <param name="includeInputs">if set to <c>true</c> the inputs that were selected are applied too.</param>
        public void ApplyOptions(GenerateInputOptions source, View sourceView, bool includePrompt, bool includeInputs)
        {
            var model = Pipeline?.DiffusionModel;
            var current = Options;
            if (source is null || model is null || current is null)
                return;

            var defaults = model.DefaultOptions;
            var options = source.DeepClone();
            options.Conversation = null;
            options.ControlType = current.ControlType;
            options.LoraOptions = CreateLoraOptions(Pipeline, MergeLoraOptions(source.LoraOptions, current.LoraOptions));
            if (!includePrompt)
            {
                options.Prompt = current.Prompt;
                options.Prompt2 = current.Prompt2;
                options.NegativePrompt = current.NegativePrompt;
                options.Seed = current.Seed;
            }

            if (sourceView != ViewType)
            {
                options.Strength = current.Strength;
                options.ControlNetStrength = current.ControlNetStrength;
                options.MaskGrow = current.MaskGrow;
                options.MaskFeather = current.MaskFeather;
                options.IsMaskEditEnabled = current.IsMaskEditEnabled;
            }

            if (sourceView != ViewType || !includeInputs)
            {
                options.IsSource1Enabled = current.IsSource1Enabled;
                options.IsSource2Enabled = current.IsSource2Enabled;
                options.IsSource3Enabled = current.IsSource3Enabled;
                options.IsSource4Enabled = current.IsSource4Enabled;
                options.IsSourceListEnabled = current.IsSourceListEnabled;
            }

            options.IsSource2Enabled = options.IsSource2Enabled && ImageSourceCount > 1;
            options.IsSource3Enabled = options.IsSource3Enabled && ImageSourceCount > 2;
            options.IsSource4Enabled = options.IsSource4Enabled && ImageSourceCount > 3;
            options.IsSourceListEnabled = options.IsSourceListEnabled && ImageSourceCount > 4;

            if (!IsSteps2Enabled)
                options.Steps2 = defaults.Steps2;

            if (!IsGuidance2Enabled)
                options.GuidanceScale2 = defaults.GuidanceScale2;

            if (options.Steps <= 0)
                options.Steps = defaults.Steps;

            if (defaults.Frames <= 0)
            {
                options.Frames = defaults.Frames;
                options.FrameRate = defaults.FrameRate;
                options.FrameChunk = defaults.FrameChunk;
                options.FrameChunkOverlap = defaults.FrameChunkOverlap;
                options.IsFrameChunkEnabled = false;
            }
            else
            {
                if (options.Frames <= 0)
                    options.Frames = defaults.Frames;

                if (defaults.MaxFrames > 0)
                    options.Frames = Math.Min(options.Frames, defaults.MaxFrames);

                if (!defaults.IsFrameRateEnabled || options.FrameRate <= 0)
                    options.FrameRate = defaults.FrameRate;
            }

            var sampler = options.SamplerOptions is null ? null : Samplers?.FirstOrDefault(x => x.Sampler == options.SamplerOptions.Sampler);
            if (sampler is null)
                options.SamplerOptions = current.SamplerOptions;
            else
                Samplers = Samplers.Select(x => ReferenceEquals(x, sampler) ? options.SamplerOptions : x).ToArray();

            var resolution = model.Resolutions.FirstOrDefault(x => x.Width == options.Width && x.Height == options.Height);
            var isCustomResolution = resolution is null && options.Width > 0 && options.Height > 0;
            Options = options;
            if (isCustomResolution)
            {
                IsResolutionEnabled = false;
            }
            else
            {
                if (!_isResolutionEnabled)
                    IsResolutionEnabled = true;

                SelectedResolution = resolution ?? _selectedResolution ?? model.Resolutions.OrderByDescending(x => x.IsDefault).FirstOrDefault();
            }
        }


        /// <summary>
        /// Applies the upscale and extract options of a preset once the controls of those options have followed the pipeline.
        /// Options that were saved for a model of another pipeline are not applied.
        /// </summary>
        /// <param name="preset">The preset.</param>
        private void ApplyModelOptions(PresetModel preset)
        {
            if (preset is null || (preset.UpscaleOptions is null && preset.ExtractOptions is null))
                return;

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                if (preset.UpscaleOptions is not null && Pipeline?.UpscaleModel?.Pipeline == preset.UpscalePipelineType)
                    UpscaleOptions?.CopyFrom(preset.UpscaleOptions);

                if (preset.ExtractOptions is not null && Pipeline?.ExtractModel?.Pipeline == preset.ExtractPipelineType)
                    ExtractOptions?.CopyFrom(preset.ExtractOptions);
            });
        }


        /// <summary>
        /// Gets the preset the options follow: the preset that is selected, or else the setup that was last used with the model in this view.
        /// </summary>
        /// <returns>The preset, or null.</returns>
        private PresetModel GetActivePreset()
        {
            if (_selectedPreset is not null)
                return _selectedPreset;

            var model = Pipeline?.DiffusionModel;
            if (model is null)
                return null;

            return PresetService?.GetLastUsed(model.Pipeline, model.Id, ViewType);
        }


        /// <summary>
        /// Saves the options as the setup that was last used with the model of a pipeline in this view, unless a preset is selected.
        /// </summary>
        /// <param name="pipeline">The pipeline the options are set for.</param>
        private void SaveLastUsed(PipelineModel pipeline)
        {
            if (_selectedPreset is not null || IsAutomating || pipeline?.DiffusionModel is null || PresetService is null)
                return;

            var preset = PresetModel.Create(null, pipeline, ViewType, Options, UpscaleOptions, ExtractOptions);
            if (preset is null)
                return;

            _ = PresetService.SaveLastUsedAsync(preset with { ModelId = pipeline.DiffusionModel.Id });
        }


        /// <summary>
        /// Called when a generation starts or ends, the setup a generation starts with is the one that was last used.
        /// </summary>
        private Task OnIsExecutingChanged()
        {
            if (IsExecuting)
                SaveLastUsed(Pipeline);

            return Task.CompletedTask;
        }


        /// <summary>
        /// Called when the control is unloaded, the view it is in was closed.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="RoutedEventArgs"/> instance containing the event data.</param>
        private void OnControlUnloaded(object sender, RoutedEventArgs e)
        {
            SaveLastUsed(Pipeline);
        }


        /// <summary>
        /// Joins two lists of LoRA options, an adapter that is in both keeps the strength of the first.
        /// </summary>
        /// <param name="first">The options that come first.</param>
        /// <param name="second">The options that fill in the adapters the first does not have.</param>
        private static List<LoraOptionModel> MergeLoraOptions(List<LoraOptionModel> first, List<LoraOptionModel> second)
        {
            return [.. first ?? [], .. second ?? []];
        }


        /// <summary>
        /// Creates the LoRA options for the pipeline, keeping the strength of adapters that are still selected.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="previousOptions">The previous LoRA options.</param>
        private static List<LoraOptionModel> CreateLoraOptions(PipelineModel pipeline, List<LoraOptionModel> previousOptions)
        {
            return pipeline.LoraAdapterModel?
                .Select(x => new LoraOptionModel
                {
                    Name = x.Name,
                    Key = x.Key,
                    Strength = previousOptions?.FirstOrDefault(p => p.Key == x.Key)?.Strength ?? 1f
                })
                .ToList();
        }


        private void GenerateSeed(bool random)
        {
            Options.Seed = random ? 0 : Random.Shared.Next();
        }


        private Task AddTriggerWordAsync(string triggerWord)
        {
            if (string.IsNullOrEmpty(Options.Prompt))
            {
                Options.Prompt = triggerWord;
            }
            else
            {
                Options.Prompt += $", {triggerWord}";
            }
            return Task.CompletedTask;
        }


        /// <summary>
        /// Opens the Prompt Studio for the prompt and uses the prompt it is saved with, the prompt it replaces comes back with undo.
        /// The input images and the size of the view are what it opens with, and the view is given the reference images and the size it is saved with.
        /// </summary>
        private async Task OpenPromptStudioAsync()
        {
            try
            {
                var imageSource = DataContext as IPromptImageSource;
                var dialog = DialogService.GetDialog<PromptStudioDialog>();
                var isSaved = await dialog.ShowDialogAsync(new PromptStudioArgs
                {
                    Images = imageSource?.GetPromptImages() ?? [],
                    ImageInputMaxCount = imageSource?.GetPromptImageMaxCount() ?? 0,
                    IsImageCropRequired = imageSource?.IsPromptImageCropRequired ?? false,
                    View = ViewType,
                    Prompt = Options.Prompt,
                    Pipeline = Pipeline,
                    Width = Options.Width,
                    Height = Options.Height,
                    Duration = Options.FrameRate > 0 && Options.Frames > 1 ? Options.Frames / Options.FrameRate : 0
                });
                if (!isSaved)
                    return;

                PromptTextBox.ReplaceText(dialog.ResultPrompt);
                imageSource?.SetPromptImages(dialog.ResultImages);
                SetResolution(dialog.ResultWidth, dialog.ResultHeight);
            }
            catch (Exception ex)
            {
                await DialogService.ShowErrorAsync(AppErrors.PromptStudioTitle, ex.Message);
            }
        }


        /// <summary>
        /// Sets the size the view generates at to one of the sizes of the model.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        private void SetResolution(int width, int height)
        {
            if (Options is null || (Options.Width == width && Options.Height == height))
                return;

            var resolution = Pipeline?.DiffusionModel?.Resolutions.FirstOrDefault(x => x.Width == width && x.Height == height);
            if (resolution is null)
                return;

            if (!_isResolutionEnabled)
                IsResolutionEnabled = true;

            SelectedResolution = resolution;
        }
    }
}
