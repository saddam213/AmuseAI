using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Services;
using Amuse.App.Views;
using Amuse.Common;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TensorStack.Common;
using TensorStack.Media.Audio;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Dialogs;
using TensorStack.WPF.Services;

namespace Amuse.App.Controls
{
    /// <summary>
    /// Interaction logic for AudioDiffusionInputControl.xaml
    /// </summary>
    public partial class AudioDiffusionInputControl : BaseControl
    {
        private const string TaskCover = "cover";
        private const string TaskCoverNoFsq = "cover-nofsq";
        private const string TaskRepaint = "repaint";
        private const string TaskLego = "lego";
        private const string TaskExtract = "extract";
        private const string TaskComplete = "complete";
        private const string TaskInitAudio = "init_audio";
        private const string TaskInpaintAudio = "inpaint_audio";
        private static readonly HashSet<string> SourceAudioTasks = [TaskCover, TaskCoverNoFsq, TaskRepaint, TaskLego, TaskExtract, TaskComplete, TaskInitAudio, TaskInpaintAudio];
        private bool _isAudioInputEnabled;
        private InputTabOption _selectedOption;
        private bool _isSpeechPipeline;
        private bool _isStrengthSupported;
        private bool _isNegativePromptSupported;
        private string[] _tasks = [];
        private string _taskDescription;
        private bool _isReferenceAudioSupported;
        private bool _isRangeSupported;
        private bool _isTrackNameSupported;
        private bool _isDurationSupported;
        private bool _isReferenceTextSupported;
        private bool _isReferenceTextRequired;
        private bool _isInstructionSupported;
        private bool _isEmotionSupported;
        private bool _isStyleSupported;
        private string _rangeText;
        private readonly PresetModel _lastUsedPreset = new PresetModel { Name = AppDefault.PresetLastUsed, IsLastUsed = true };
        private PresetModel _selectedPreset;
        private PresetModel _selectedPresetItem;
        private IPresetService _presetService;
        private bool _isPresetRefreshing;
        private bool _isPresetNaming;
        private string _presetName;

        /// <summary>
        /// Initializes a new instance of the <see cref="AudioDiffusionInputControl"/> class.
        /// </summary>
        public AudioDiffusionInputControl()
        {
            Durations = GetDurations();
            KeyScales = GetKeyScales();
            TimeSignatures = GetTimeSignatures();
            Emotions = GetEmotions();
            Styles = GetStyles();
            SeedCommand = new RelayCommand<bool>(GenerateSeed);
            AddTriggerWordCommand = new AsyncRelayCommand<string>(AddTriggerWordAsync);
            SelectRangeCommand = new AsyncRelayCommand(SelectRangeAsync, CanSelectRange);
            PresetItems = [_lastUsedPreset];
            PresetSaveCommand = new AsyncRelayCommand(BeginPresetSaveAsync, CanSavePreset);
            PresetConfirmCommand = new AsyncRelayCommand(ConfirmPresetSaveAsync, CanConfirmPresetSave);
            PresetCancelCommand = new AsyncRelayCommand(CancelPresetSaveAsync);
            PresetDeleteCommand = new AsyncRelayCommand(DeletePresetAsync, CanDeletePreset);
            InitializeComponent();
            Unloaded += OnControlUnloaded;
        }

        public static readonly DependencyProperty SourceAudioProperty = DependencyProperty.Register(nameof(SourceAudio), typeof(AudioInputStream), typeof(AudioDiffusionInputControl), new PropertyMetadata<AudioDiffusionInputControl, AudioInputStream>((c, n) => c.OnSourceAudioChanged(n)));
        public static readonly DependencyProperty PipelineProperty = DependencyProperty.Register(nameof(Pipeline), typeof(PipelineModel), typeof(AudioDiffusionInputControl), new PropertyMetadata<AudioDiffusionInputControl, PipelineModel>((c, o, n) => c.OnPipelineChanged(o, n)));
        public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(nameof(Options), typeof(GenerateInputOptions), typeof(AudioDiffusionInputControl));
        public static readonly DependencyProperty AutomationOptionsProperty = DependencyProperty.Register(nameof(AutomationOptions), typeof(AutomationOptions), typeof(AudioDiffusionInputControl));
        public static readonly DependencyProperty IsExecutingProperty = DependencyProperty.Register(nameof(IsExecuting), typeof(bool), typeof(AudioDiffusionInputControl), new PropertyMetadata<AudioDiffusionInputControl>((c) => c.OnIsExecutingChanged()));
        public static readonly DependencyProperty IsAutomatingProperty = DependencyProperty.Register(nameof(IsAutomating), typeof(bool), typeof(AudioDiffusionInputControl));
        public static readonly DependencyProperty AutomationProgressProperty = DependencyProperty.Register(nameof(AutomationProgress), typeof(ProgressInfo), typeof(AudioDiffusionInputControl));

        public View ViewType { get; set; }
        public ProcessType ProcessType { get; set; }
        public RelayCommand<bool> SeedCommand { get; }
        public AsyncRelayCommand<string> AddTriggerWordCommand { get; }
        public AsyncRelayCommand SelectRangeCommand { get; }
        public AsyncRelayCommand PresetSaveCommand { get; }
        public AsyncRelayCommand PresetConfirmCommand { get; }
        public AsyncRelayCommand PresetCancelCommand { get; }
        public AsyncRelayCommand PresetDeleteCommand { get; }
        public ObservableCollection<PresetModel> PresetItems { get; }

        /// <summary>
        /// Gets or sets the source audio of the view, the range of it a task regenerates is chosen in the crop dialog.
        /// </summary>
        public AudioInputStream SourceAudio
        {
            get { return (AudioInputStream)GetValue(SourceAudioProperty); }
            set { SetValue(SourceAudioProperty, value); }
        }

        public string RangeText
        {
            get { return _rangeText; }
            set { SetProperty(ref _rangeText, value); }
        }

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

        public bool IsAudioInputEnabled
        {
            get { return _isAudioInputEnabled; }
            set { SetProperty(ref _isAudioInputEnabled, value); }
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

        public bool IsSpeechPipeline
        {
            get { return _isSpeechPipeline; }
            set { SetProperty(ref _isSpeechPipeline, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the strength is used, audio.cpp only uses it for Stable Audio input audio.
        /// </summary>
        public bool IsStrengthSupported
        {
            get { return _isStrengthSupported; }
            set { SetProperty(ref _isStrengthSupported, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the pipeline accepts a negative prompt, it is shown while guidance is above 1.
        /// </summary>
        public bool IsNegativePromptSupported
        {
            get { return _isNegativePromptSupported; }
            set { SetProperty(ref _isNegativePromptSupported, value); }
        }

        /// <summary>
        /// Gets or sets the tasks of the pipeline this view runs: the music views split them into tasks with and without a source audio.
        /// </summary>
        public string[] Tasks
        {
            get { return _tasks; }
            set { SetProperty(ref _tasks, value); }
        }

        public string TaskDescription
        {
            get { return _taskDescription; }
            set { SetProperty(ref _taskDescription, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether a reference audio conditions the timbre and style of the music (ACE-Step).
        /// </summary>
        public bool IsReferenceAudioSupported
        {
            get { return _isReferenceAudioSupported; }
            set { SetProperty(ref _isReferenceAudioSupported, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the task regenerates a range of the source audio and needs one (ACE-Step repaint, Stable Audio inpaint audio).
        /// </summary>
        public bool IsRangeSupported
        {
            get { return _isRangeSupported; }
            set { SetProperty(ref _isRangeSupported, value); }
        }

        public bool IsTrackNameSupported
        {
            get { return _isTrackNameSupported; }
            set { SetProperty(ref _isTrackNameSupported, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the task takes a duration, the other source audio tasks keep the length of the source.
        /// </summary>
        public bool IsDurationSupported
        {
            get { return _isDurationSupported; }
            set { SetProperty(ref _isDurationSupported, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether voice cloning takes the transcript of the voice reference (Fish Audio, Higgs Audio, OmniVoice, Reverb, VoxMel), VoxCPM2 clones from the audio alone.
        /// </summary>
        public bool IsReferenceTextSupported
        {
            get { return _isReferenceTextSupported; }
            set { SetProperty(ref _isReferenceTextSupported, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether voice cloning needs the transcript of the voice reference (Fish Audio, OmniVoice, Reverb, VoxMel).
        /// </summary>
        public bool IsReferenceTextRequired
        {
            get { return _isReferenceTextRequired; }
            set { SetProperty(ref _isReferenceTextRequired, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the speech takes a voice or style instruction (OmniVoice, Qwen3 TTS).
        /// </summary>
        public bool IsInstructionSupported
        {
            get { return _isInstructionSupported; }
            set { SetProperty(ref _isInstructionSupported, value); }
        }

        public bool IsEmotionSupported
        {
            get { return _isEmotionSupported; }
            set { SetProperty(ref _isEmotionSupported, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the speech takes one of a set of speaking styles (Libra TTS), sent as the instruction.
        /// </summary>
        public bool IsStyleSupported
        {
            get { return _isStyleSupported; }
            set { SetProperty(ref _isStyleSupported, value); }
        }


        private Task OnPipelineChanged(PipelineModel oldPipeline, PipelineModel newPipeline)
        {
            if (newPipeline is null || newPipeline.DiffusionModel is null)
            {
                return Task.CompletedTask;
            }

            var oldModel = oldPipeline?.DiffusionModel;
            var oldOptions = oldModel?.DefaultOptions;
            var newModel = newPipeline?.DiffusionModel;
            var newOptions = newModel?.DefaultOptions;

            if (oldModel == newModel)
            {
                Options.LoraOptions = CreateLoraOptions(newPipeline, [.. Options.LoraOptions ?? [], .. GetActivePreset()?.Options.LoraOptions ?? []]);
                return Task.CompletedTask;
            }

            SaveLastUsed(oldPipeline);
            Tasks = GetTasks(newModel);
            var previousOptions = Options;
            Options = new GenerateInputOptions
            {
                // Keep
                Prompt = previousOptions?.Prompt,
                Prompt2 = previousOptions?.Prompt2,
                NegativePrompt = previousOptions?.NegativePrompt,
                Seed = previousOptions?.Seed ?? 0,
                LoraOptions = CreateLoraOptions(newPipeline, previousOptions?.LoraOptions),
                Strength = previousOptions?.Strength ?? newOptions.Strength,

                // Update
                Steps = newOptions.Steps,
                Steps2 = newOptions.Steps2,
                GuidanceScale = newOptions.GuidanceScale,
                GuidanceScale2 = newOptions.GuidanceScale2,
                IsVaeSlicingEnabled = newOptions.IsVaeSlicingEnabled,
                IsVaeTilingEnabled = newOptions.IsVaeTilingEnabled,

                Language = newOptions.Language,
                Task = Tasks.Contains(newOptions.Task) ? newOptions.Task : Tasks.FirstOrDefault(),

                // AceStep
                Duration = newOptions.Duration,
                Bpm = ViewType == View.AudioToMusic ? 0 : newOptions.BPM,
                Keyscale = null,
                TimeSignature = null,
                TrackName = null,
                Instruction = null,

                //Supertonic
                Speed = newOptions.Speed,
                SilenceDuration = newOptions.SilenceDuration,

                //Speech recognition
                MinLength = newOptions.MinLength,
                MaxLength = newOptions.MaxLength,
                Beams = newOptions.Beams,
                LengthPenalty = newOptions.LengthPenalty,
                NoRepeatNgramSize = newOptions.NoRepeatNgramSize,
                Temperature = newOptions.Temperature,
                TopK = newOptions.TopK,
                TopP = newOptions.TopP,
                ChunkSize = newOptions.ChunkSize,
                EarlyStopping = newOptions.EarlyStopping
            };

            var isAudioCpp = newModel.Backend == BackendType.AudioCpp;
            IsSpeechPipeline = newModel.Pipeline == PipelineType.SupertonicPipeline
                || newModel.Pipeline == PipelineType.VoxtralTTSPipeline
                || newModel.Pipeline == PipelineType.Qwen3TTSPipeline
                || newModel.Pipeline == PipelineType.ChatterboxPipeline
                || newModel.Pipeline == PipelineType.OmniVoicePipeline
                || newModel.Pipeline == PipelineType.FishAudioPipeline
                || newModel.Pipeline == PipelineType.GigaEdgeTTSPipeline
                || newModel.Pipeline == PipelineType.HiggsAudioTTSPipeline
                || newModel.Pipeline == PipelineType.LibraTTSPipeline
                || newModel.Pipeline == PipelineType.MagpieTTSPipeline
                || newModel.Pipeline == PipelineType.NeuTTSPipeline
                || newModel.Pipeline == PipelineType.ReverbTTSPipeline
                || newModel.Pipeline == PipelineType.TinyVocaPipeline
                || newModel.Pipeline == PipelineType.VoxCPMPipeline
                || newModel.Pipeline == PipelineType.VoxMelPipeline;
            IsNegativePromptSupported = newModel.Pipeline == PipelineType.StableAudioPipeline
                || newModel.Pipeline == PipelineType.MossSoundEffectPipeline;
            IsReferenceTextRequired = isAudioCpp && (newModel.Pipeline == PipelineType.FishAudioPipeline || newModel.Pipeline == PipelineType.OmniVoicePipeline || newModel.Pipeline == PipelineType.ReverbTTSPipeline || newModel.Pipeline == PipelineType.VoxMelPipeline);
            IsReferenceTextSupported = IsReferenceTextRequired || (isAudioCpp && newModel.Pipeline == PipelineType.HiggsAudioTTSPipeline);
            IsInstructionSupported = isAudioCpp && ViewType == View.TextToAudio && (newModel.Pipeline == PipelineType.OmniVoicePipeline || newModel.Pipeline == PipelineType.Qwen3TTSPipeline);
            IsEmotionSupported = isAudioCpp && ViewType == View.TextToAudio && newModel.Pipeline == PipelineType.NeuTTSPipeline;
            IsStyleSupported = isAudioCpp && ViewType == View.TextToAudio && newModel.Pipeline == PipelineType.LibraTTSPipeline;

            if (previousOptions != null)
                previousOptions.PropertyChanged -= OnOptionsPropertyChanged;

            Options.PropertyChanged += OnOptionsPropertyChanged;
            UpdateTaskSupport();
            UpdateRangeText();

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
        /// Applies a preset to the options. The prompts, the seed, the inputs and the models are not changed.
        /// </summary>
        /// <param name="preset">The preset.</param>
        public void ApplyPreset(PresetModel preset)
        {
            if (preset is null)
                return;

            ApplyOptions(preset.Options, preset.View, false);
        }


        /// <summary>
        /// Applies a history item to the options with its prompts and its seed. The options follow Last Used again, the models are not changed.
        /// </summary>
        /// <param name="history">The history item.</param>
        public void ApplyHistory(DiffusionHistory history)
        {
            if (history?.Options is null)
                return;

            SelectedPreset = null;
            ApplyOptions(history.Options, history.Source, true);
            RefreshPresets();
        }


        /// <summary>
        /// Creates a preset from the options as they are set now.
        /// </summary>
        /// <param name="name">The name of the preset.</param>
        /// <returns>The preset, null when no model is selected.</returns>
        public PresetModel CreatePreset(string name)
        {
            return PresetModel.Create(name, Pipeline, ViewType, Options, null, null);
        }


        /// <summary>
        /// Applies saved options to the options of the model that is selected. A task the view does not run keeps the task that is selected,
        /// LoRA strengths go to the adapters that are selected, and the range of the source audio stays as it is.
        /// </summary>
        /// <param name="source">The saved options.</param>
        /// <param name="sourceView">The view the options were saved in, values that belong to a view are only applied in that view.</param>
        /// <param name="includePrompt">if set to <c>true</c> the prompts and the seed are applied too.</param>
        public void ApplyOptions(GenerateInputOptions source, View sourceView, bool includePrompt)
        {
            var model = Pipeline?.DiffusionModel;
            var current = Options;
            if (source is null || model is null || current is null)
                return;

            var defaults = model.DefaultOptions;
            var options = source.DeepClone();
            options.Conversation = null;
            options.RangeStart = current.RangeStart;
            options.RangeEnd = current.RangeEnd;
            options.LoraOptions = CreateLoraOptions(Pipeline, [.. source.LoraOptions ?? [], .. current.LoraOptions ?? []]);
            if (!includePrompt)
            {
                options.Prompt = current.Prompt;
                options.Prompt2 = current.Prompt2;
                options.NegativePrompt = current.NegativePrompt;
                options.Seed = current.Seed;
                options.Instruction = current.Instruction;
                options.ReferenceText = current.ReferenceText;
                options.TrackName = current.TrackName;
            }

            if (sourceView != ViewType)
            {
                options.Strength = current.Strength;
                options.Bpm = current.Bpm;
                options.Duration = current.Duration;
            }

            if (!Tasks.Contains(options.Task))
                options.Task = current.Task;

            if (options.Steps <= 0)
                options.Steps = defaults.Steps;

            current.PropertyChanged -= OnOptionsPropertyChanged;
            Options = options;
            options.PropertyChanged += OnOptionsPropertyChanged;
            UpdateTaskSupport();
            UpdateRangeText();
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
                await OnPipelineChanged(null, Pipeline);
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

            var preset = PresetModel.Create(null, pipeline, ViewType, Options, null, null);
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
        /// Called when an option changes, the task decides which of the task inputs are shown.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="PropertyChangedEventArgs"/> instance containing the event data.</param>
        private void OnOptionsPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GenerateInputOptions.Task))
                UpdateTaskSupport();
            else if (e.PropertyName == nameof(GenerateInputOptions.HasRange))
                UpdateRangeText();
        }


        /// <summary>
        /// Called when the source audio changes, a range chosen in the previous audio does not apply to the new one.
        /// </summary>
        /// <param name="sourceAudio">The source audio.</param>
        private Task OnSourceAudioChanged(AudioInputStream sourceAudio)
        {
            ClearRange();
            return Task.CompletedTask;
        }


        /// <summary>
        /// Selects the range of the source audio the task regenerates, the current range is selected when the dialog opens.
        /// </summary>
        private async Task SelectRangeAsync()
        {
            var range = await DialogService.SelectAudioRangeAsync(SourceAudio, new CropAudioOptions
            {
                Range = Options.HasRange ? new AudioRange(Options.RangeStart, Options.RangeEnd) : default
            });
            if (range == null)
                return;

            Options.RangeStart = (float)range.Start;
            Options.RangeEnd = (float)range.End;
        }


        /// <summary>
        /// Determines whether a range can be selected, it is a range of the source audio.
        /// </summary>
        private bool CanSelectRange()
        {
            return Options != null && SourceAudio != null;
        }


        /// <summary>
        /// Clears the range.
        /// </summary>
        private void ClearRange()
        {
            if (Options == null)
                return;

            Options.RangeStart = 0;
            Options.RangeEnd = 0;
        }


        /// <summary>
        /// Updates the range text, the start and end of the range in seconds.
        /// </summary>
        private void UpdateRangeText()
        {
            RangeText = Options?.HasRange == true
                ? string.Format(AppDefault.AudioRangeFormat, Options.RangeStart, Options.RangeEnd)
                : AppDefault.AudioRangeNotSet;
        }


        /// <summary>
        /// Updates the inputs the selected task uses: the source audio range, track name, duration and strength.
        /// ACE-Step and Stable Audio take a source audio in the AudioToMusic view, the TextToMusic view generates from text with an optional ACE-Step reference audio.
        /// </summary>
        private void UpdateTaskSupport()
        {
            var model = Pipeline?.DiffusionModel;
            var task = Options?.Task;
            var isAudioCpp = model?.Backend == BackendType.AudioCpp;
            var isAceStep = isAudioCpp && model.Pipeline == PipelineType.AceStepPipeline;
            var isStableAudio = isAudioCpp && model.Pipeline == PipelineType.StableAudioPipeline;
            var isSourceAudioView = ViewType == View.AudioToMusic;
            var isAceStepEdit = isSourceAudioView && isAceStep;
            var isStableAudioEdit = isSourceAudioView && isStableAudio;

            IsReferenceAudioSupported = isAceStep;
            IsRangeSupported = (isAceStepEdit && task == TaskRepaint) || (isStableAudioEdit && task == TaskInpaintAudio);
            IsTrackNameSupported = isAceStepEdit && (task == TaskLego || task == TaskExtract || task == TaskComplete);
            IsDurationSupported = isAceStepEdit && task == TaskComplete;
            IsStrengthSupported = !isAudioCpp
                || (isStableAudioEdit && task == TaskInitAudio)
                || (isAceStepEdit && (task == TaskCover || task == TaskCoverNoFsq || task == TaskRepaint || task == TaskLego));
            TaskDescription = isSourceAudioView ? GetTaskDescription(task) : default;
        }


        /// <summary>
        /// Gets the tasks of the model for this view, the AudioToMusic view runs the tasks that take a source audio and the TextToMusic view the others.
        /// </summary>
        /// <param name="model">The model.</param>
        private string[] GetTasks(DiffusionModel model)
        {
            var tasks = model.DefaultOptions?.Tasks ?? [];
            if (ViewType == View.AudioToMusic)
                return tasks.Where(SourceAudioTasks.Contains).ToArray();
            if (ViewType == View.TextToMusic)
                return tasks.Where(x => !SourceAudioTasks.Contains(x)).ToArray();

            return tasks;
        }


        /// <summary>
        /// Gets the description of a task that takes a source audio.
        /// </summary>
        /// <param name="task">The task.</param>
        private static string GetTaskDescription(string task)
        {
            return task switch
            {
                TaskCover => AppDefault.MusicTaskCover,
                TaskCoverNoFsq => AppDefault.MusicTaskCoverNoFsq,
                TaskRepaint => AppDefault.MusicTaskRepaint,
                TaskLego => AppDefault.MusicTaskLego,
                TaskExtract => AppDefault.MusicTaskExtract,
                TaskComplete => AppDefault.MusicTaskComplete,
                TaskInitAudio => AppDefault.MusicTaskInitAudio,
                TaskInpaintAudio => AppDefault.MusicTaskInpaintAudio,
                _ => default
            };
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
        public List<ComboBoxOption> Durations { get; set; }
        public List<ComboBoxOption> KeyScales { get; set; }
        public List<ComboBoxOption> Languages { get; set; }
        public List<ComboBoxOption> TimeSignatures { get; set; }
        public List<ComboBoxOption> Emotions { get; set; }
        public List<ComboBoxOption> Styles { get; set; }


        private List<ComboBoxOption> GetDurations()
        {
            return
            [
                new ComboBoxOption { Label = AppDefault.Auto, FloatValue = 0.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationSecondsFormat, 30), FloatValue = 30.0f },
                new ComboBoxOption { Label = AppDefault.DurationOneMinute, FloatValue = 60.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 2), FloatValue = 120.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 3), FloatValue = 180.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 4), FloatValue = 240.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 5), FloatValue = 300.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 6), FloatValue = 360.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 7), FloatValue = 420.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 8), FloatValue = 480.0f },
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 9), FloatValue = 540.0f},
                new ComboBoxOption { Label = string.Format(AppDefault.DurationMinutesFormat, 10), FloatValue = 600.0f},
            ];
        }


        /// <summary>
        /// Gets the speech emotions (NeuTTS), auto leaves the emotion to the model.
        /// </summary>
        private List<ComboBoxOption> GetEmotions()
        {
            return
            [
                new ComboBoxOption { Label = AppDefault.Auto, Value = null },
                new ComboBoxOption { Label = AppDefault.EmotionNeutral, Value = "neutral" },
                new ComboBoxOption { Label = AppDefault.EmotionHappy, Value = "happy" },
                new ComboBoxOption { Label = AppDefault.EmotionSad, Value = "sad" },
                new ComboBoxOption { Label = AppDefault.EmotionAngry, Value = "angry" },
                new ComboBoxOption { Label = AppDefault.EmotionFearful, Value = "fearful" },
                new ComboBoxOption { Label = AppDefault.EmotionDisgusted, Value = "disgusted" },
                new ComboBoxOption { Label = AppDefault.EmotionSurprised, Value = "surprised" },
            ];
        }


        /// <summary>
        /// Gets the speaking styles (Libra TTS), auto leaves the style to the model.
        /// </summary>
        private List<ComboBoxOption> GetStyles()
        {
            return
            [
                new ComboBoxOption { Label = AppDefault.Auto, Value = null },
                new ComboBoxOption { Label = AppDefault.StyleWarm, Value = "warm" },
                new ComboBoxOption { Label = AppDefault.StyleCheerful, Value = "cheerful" },
                new ComboBoxOption { Label = AppDefault.StyleExcited, Value = "excited" },
                new ComboBoxOption { Label = AppDefault.StyleSad, Value = "sad" },
                new ComboBoxOption { Label = AppDefault.StyleFrightened, Value = "frightened" },
                new ComboBoxOption { Label = AppDefault.StyleCalm, Value = "calm" },
                new ComboBoxOption { Label = AppDefault.StyleSerious, Value = "serious" },
                new ComboBoxOption { Label = AppDefault.StyleWry, Value = "wry" },
                new ComboBoxOption { Label = AppDefault.StyleTender, Value = "tender" },
                new ComboBoxOption { Label = AppDefault.StyleWhispering, Value = "whispering" },
                new ComboBoxOption { Label = AppDefault.StyleDramatic, Value = "dramatic" },
                new ComboBoxOption { Label = AppDefault.StyleDocumentary, Value = "documentary" },
            ];
        }


        private List<ComboBoxOption> GetTimeSignatures()
        {
            return
            [
                new ComboBoxOption { Label = AppDefault.Auto, Value = null },
                new ComboBoxOption { Label = AppDefault.TimeSignature24, Value = "2" },
                new ComboBoxOption { Label = AppDefault.TimeSignature34, Value = "3" },
                new ComboBoxOption { Label = AppDefault.TimeSignature44, Value = "4" },
                new ComboBoxOption { Label = AppDefault.TimeSignature68, Value = "6" },
            ];
        }






        private List<ComboBoxOption> GetKeyScales()
        {
            string[] notes = ["A", "B", "C", "D", "E", "F", "G"];
            string[] accidentals = ["", "#", "b", "♯", "♭"]; //  # empty + ASCII sharp/flat + Unicode sharp/flat
            string[] modes = ["major", "minor"];
            string[] modeLabels = [AppDefault.KeyScaleMajor, AppDefault.KeyScaleMinor];

            // Generate all valid keyscales: 7 notes × 5 accidentals × 2 modes = 70 combinations
            // Examples: "C major", "F# minor", "B♭ major"
            var results = new List<ComboBoxOption> { new ComboBoxOption { Label = AppDefault.Auto, Value = null }, };
            foreach (var note in notes)
                foreach (var acc in accidentals)
                    for (int i = 0; i < modes.Length; i++)
                    {
                        var value = $"{note}{acc} {modes[i]}";
                        results.Add(new ComboBoxOption { Label = string.Format(AppDefault.KeyScaleFormat, $"{note}{acc}", modeLabels[i]), Value = value });
                    }

            return results;
        }

    }


    public class ComboBoxOption
    {
        public string Label { get; set; }
        public string Value { get; set; }
        public int IntValue { get; set; }
        public float FloatValue { get; set; }
    }

}
