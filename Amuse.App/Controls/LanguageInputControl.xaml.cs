using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Services;
using Amuse.App.Views;
using Amuse.Common;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TensorStack.Common;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Dialogs;
using TensorStack.WPF.Services;

namespace Amuse.App.Controls
{
    /// <summary>
    /// Interaction logic for LanguageInputControl.xaml
    /// </summary>
    public partial class LanguageInputControl : BaseControl
    {
        private InputTabOption _selectedOption;
        private readonly PresetModel _lastUsedPreset = new PresetModel { Name = AppDefault.PresetLastUsed, IsLastUsed = true };
        private PresetModel _selectedPreset;
        private PresetModel _selectedPresetItem;
        private IPresetService _presetService;
        private bool _isPresetRefreshing;
        private bool _isPresetNaming;
        private string _presetName;

        public LanguageInputControl()
        {
            SeedCommand = new RelayCommand<bool>(GenerateSeed);
            ToolCalls = new ObservableCollection<ToolCallModel>();
            ToolEnableCommand = new AsyncRelayCommand<bool>(ToolEnableAsync);
            PresetItems = [_lastUsedPreset];
            PresetSaveCommand = new AsyncRelayCommand(BeginPresetSaveAsync, CanSavePreset);
            PresetConfirmCommand = new AsyncRelayCommand(ConfirmPresetSaveAsync, CanConfirmPresetSave);
            PresetCancelCommand = new AsyncRelayCommand(CancelPresetSaveAsync);
            PresetDeleteCommand = new AsyncRelayCommand(DeletePresetAsync, CanDeletePreset);
            InitializeComponent();
            Unloaded += OnControlUnloaded;
        }

        public static readonly DependencyProperty PipelineProperty = DependencyProperty.Register(nameof(Pipeline), typeof(PipelineModel), typeof(LanguageInputControl), new PropertyMetadata<LanguageInputControl, PipelineModel>((c, o, n) => c.OnPipelineChanged(o, n)));
        public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(nameof(Options), typeof(GenerateInputOptions), typeof(LanguageInputControl));
        public static readonly DependencyProperty AutomationOptionsProperty = DependencyProperty.Register(nameof(AutomationOptions), typeof(AutomationOptions), typeof(LanguageInputControl));
        public static readonly DependencyProperty IsExecutingProperty = DependencyProperty.Register(nameof(IsExecuting), typeof(bool), typeof(LanguageInputControl), new PropertyMetadata<LanguageInputControl>((c) => c.OnIsExecutingChanged()));
        public static readonly DependencyProperty IsAutomatingProperty = DependencyProperty.Register(nameof(IsAutomating), typeof(bool), typeof(LanguageInputControl));
        public static readonly DependencyProperty AutomationProgressProperty = DependencyProperty.Register(nameof(AutomationProgress), typeof(ProgressInfo), typeof(LanguageInputControl));
        public static readonly DependencyProperty IsInputEnabledProperty = DependencyProperty.Register(nameof(IsInputEnabled), typeof(bool), typeof(LanguageInputControl), new PropertyMetadata(true));
        public static readonly DependencyProperty IsControlBusyProperty = DependencyProperty.Register(nameof(IsControlBusy), typeof(bool), typeof(LanguageInputControl), new PropertyMetadata(false));
        public static readonly DependencyProperty ToolServiceProperty = DependencyProperty.Register(nameof(ToolService), typeof(IToolService), typeof(LanguageInputControl));

        public View ViewType { get; set; }
        public ProcessType ProcessType { get; set; }
        public RelayCommand<bool> SeedCommand { get; }
        public AsyncRelayCommand PresetSaveCommand { get; }
        public AsyncRelayCommand PresetConfirmCommand { get; }
        public AsyncRelayCommand PresetCancelCommand { get; }
        public AsyncRelayCommand PresetDeleteCommand { get; }
        public ObservableCollection<PresetModel> PresetItems { get; }
        public AsyncRelayCommand<bool> ToolEnableCommand { get; }
        public ObservableCollection<ToolCallModel> ToolCalls { get; }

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

        public IToolService ToolService
        {
            get { return (ToolService)GetValue(ToolServiceProperty); }
            set { SetValue(ToolServiceProperty, value); }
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

        public bool IsInputEnabled
        {
            get { return (bool)GetValue(IsInputEnabledProperty); }
            set { SetValue(IsInputEnabledProperty, value); }
        }

        public bool IsControlBusy
        {
            get { return (bool)GetValue(IsControlBusyProperty); }
            set { SetValue(IsControlBusyProperty, value); }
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

        private bool _isPromptEnabled;
        private bool _isInputImagesEnabled;

        public bool IsPromptEnabled
        {
            get { return _isPromptEnabled; }
            set { SetProperty(ref _isPromptEnabled, value); }
        }

        public bool IsInputImagesEnabled
        {
            get { return _isInputImagesEnabled; }
            set { SetProperty(ref _isInputImagesEnabled, value); }
        }


        public string DefaultPrompt { get; set; }

        private Task OnPipelineChanged(PipelineModel oldPipeline, PipelineModel newPipeline)
        {
            if (newPipeline is null || newPipeline.LanguageModel is null)
            {
                return Task.CompletedTask;
            }

            var oldModel = oldPipeline?.LanguageModel;
            var oldOptions = oldModel?.DefaultOptions;
            var newModel = newPipeline?.LanguageModel;
            var newOptions = newModel?.DefaultOptions;

            // llama.cpp stops at the context size, so the default length is clamped to it
            var maxLength = newOptions.MaxLength;
            var contextSize = newPipeline.ExecutionOptions?.ContextSize ?? 0;
            if (contextSize > 0)
                maxLength = Math.Min(maxLength, contextSize);

            SaveLastUsed(oldPipeline);

            var previousOptions = Options;
            Options = new GenerateInputOptions
            {
                // Keep
                Seed = previousOptions?.Seed ?? 0,
                Prompt = previousOptions?.Prompt ?? DefaultPrompt,
                IsThinkingEnabled = ViewType != View.ImageToText && (previousOptions?.IsThinkingEnabled ?? newOptions?.IsThinkingEnabled ?? false),
                IsToolCallsEnabled = ViewType != View.ImageToText,
                SelectedTools = previousOptions?.SelectedTools,
                IsSource2Enabled = previousOptions?.IsSource2Enabled ?? false,
                IsSource3Enabled = previousOptions?.IsSource3Enabled ?? false,
                IsSource4Enabled = previousOptions?.IsSource4Enabled ?? false,

                MaxLength = maxLength,
                IsSamplingEnabled = newOptions.IsSamplingEnabled,
                Temperature = newOptions.Temperature,
                TopK = newOptions.TopK,
                TopP = newOptions.TopP,
                MinP = newOptions.MinP,
                TypicalP = newOptions.TypicalP,
                RepetitionPenalty = newOptions.RepetitionPenalty,
                PresencePenalty = newOptions.PresencePenalty,
            };

            // Automation
            var automationType = AutomationOptions.GetSupportedTypes(ViewType);
            AutomationOptions = new AutomationOptions
            {
                ViewType = ViewType,
                Type = automationType.FirstOrDefault(),
                OutputPrefix = string.Empty,
                OutputPostFixSeed = false
            };

            // Context
            ContextControlElement.TextMaxCount = 10000;
            ContextControlElement.ImageMaxCount = newOptions.InputImageMaxCount;
            ContextControlElement.AudioMaxCount = newOptions.InputAudioMaxCount;
            ContextControlElement.VideoMaxCount = newOptions.InputVideoMaxCount;
            ContextControlElement.CaptureSampleRate = newOptions.SampleRate;
            ContextControlElement.CaptureChannels = newOptions.Channels;

            // ToolCalls
            PopulateToolCalls();

            if (_selectedPreset?.PipelineType != newModel.Pipeline)
                SelectedPreset = null;

            IsPresetNaming = false;
            RefreshPresets();
            ApplyPreset(GetActivePreset());
            return Task.CompletedTask;
        }


        /// <summary>
        /// Fills the preset list with Last Used and the presets of the pipeline of the model, and selects the preset the options follow.
        /// A preset that was replaced is followed by its name, a preset that was deleted falls back to Last Used.
        /// </summary>
        private void RefreshPresets()
        {
            var model = Pipeline?.LanguageModel;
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
        /// Resets Last Used of the model in this view to the defaults of the model once the user agrees, the prompt, the seed and the tools are kept.
        /// </summary>
        private async Task ResetLastUsedAsync()
        {
            try
            {
                var model = Pipeline.LanguageModel;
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
            return Pipeline?.LanguageModel is not null && Options is not null;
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
        /// Applies a preset to the options. The prompts, the seed and the model are not changed, and Last Used leaves the inputs of the view as they are.
        /// </summary>
        /// <param name="preset">The preset.</param>
        public void ApplyPreset(PresetModel preset)
        {
            if (preset is null)
                return;

            ApplyOptions(preset.Options, false, !preset.IsLastUsed);
        }


        /// <summary>
        /// Applies a history item to the options with its prompts and its seed. The options follow Last Used again, the model is not changed.
        /// </summary>
        /// <param name="history">The history item.</param>
        public void ApplyHistory(DiffusionHistory history)
        {
            if (history?.Options is null)
                return;

            SelectedPreset = null;
            ApplyOptions(history.Options, true, true);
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
        /// Applies saved options to the options of the model that is selected. The conversation stays as it is, the tools are selected as saved
        /// when the saved options have them, and the length is kept within the context size of the model.
        /// </summary>
        /// <param name="source">The saved options.</param>
        /// <param name="includePrompt">if set to <c>true</c> the prompts and the seed are applied too.</param>
        /// <param name="includeInputs">if set to <c>true</c> the inputs that were selected are applied too.</param>
        public void ApplyOptions(GenerateInputOptions source, bool includePrompt, bool includeInputs)
        {
            var model = Pipeline?.LanguageModel;
            var current = Options;
            if (source is null || model is null || current is null)
                return;

            var options = source.DeepClone();
            options.Conversation = current.Conversation;
            options.SelectedTools ??= current.SelectedTools;
            if (!includePrompt)
            {
                options.Prompt = current.Prompt;
                options.Prompt2 = current.Prompt2;
                options.Seed = current.Seed;
            }

            if (!includeInputs)
            {
                options.IsSource1Enabled = current.IsSource1Enabled;
                options.IsSource2Enabled = current.IsSource2Enabled;
                options.IsSource3Enabled = current.IsSource3Enabled;
                options.IsSource4Enabled = current.IsSource4Enabled;
            }

            if (ViewType == View.ImageToText)
            {
                options.IsThinkingEnabled = false;
                options.IsToolCallsEnabled = false;
            }

            if (options.MaxLength <= 0)
                options.MaxLength = current.MaxLength;

            var contextSize = Pipeline.ExecutionOptions?.ContextSize ?? 0;
            if (contextSize > 0)
                options.MaxLength = Math.Min(options.MaxLength, contextSize);

            Options = options;
            if (options.SelectedTools is not null)
            {
                foreach (var toolCall in ToolCalls)
                {
                    toolCall.IsEnabled = toolCall.ToolNames.Any(options.SelectedTools.Contains);
                }
            }
            ToolEnableAsync(true);
        }


        /// <summary>
        /// Gets the preset the options follow: the preset that is selected, or else the setup that was last used with the model in this view.
        /// </summary>
        /// <returns>The preset, or null.</returns>
        private PresetModel GetActivePreset()
        {
            if (_selectedPreset is not null)
                return _selectedPreset;

            var model = Pipeline?.LanguageModel;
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
            if (_selectedPreset is not null || IsAutomating || pipeline?.LanguageModel is null || PresetService is null)
                return;

            var preset = PresetModel.Create(null, pipeline, ViewType, Options, null, null);
            if (preset is null)
                return;

            _ = PresetService.SaveLastUsedAsync(preset with { ModelId = pipeline.LanguageModel.Id });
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


        private void GenerateSeed(bool random)
        {
            Options.Seed = random ? 0 : Random.Shared.Next();
        }


        public void EndConversation()
        {
            ContextControlElement.ReleaseContext();
        }


        public PromptInputs GetPromptInputs(string prompt)
        {
            return ContextControlElement.GetPromptInputs(prompt);
        }


        public PromptInputs GetPromptInputs(string prompt, Collection<ConversationModel> conversation)
        {
            return ContextControlElement.GetPromptInputs(prompt, conversation);
        }


        public async Task CreateContextAsync(Collection<ConversationModel> conversation)
        {
            await ContextControlElement.CreateFromConversation(conversation);
        }


        private void PopulateToolCalls()
        {
            if (ToolCalls.IsNullOrEmpty())
            {
                foreach (var tool in ToolService.ToolDefinitions.OrderBy(x => x.DisplayOrder))
                {
                    ToolCalls.Add(new ToolCallModel(tool));
                }
                ToolService.ToolsChanged += OnToolsChanged;
            }
            PopulateServerToolCalls();
            ToolEnableAsync(true);
        }


        /// <summary>
        /// Replaces the MCP server toggles with the servers that are connected now, a server that is still connected keeps its toggle state
        /// and a server that connects is on when its tools are selected in the options.
        /// </summary>
        private void PopulateServerToolCalls()
        {
            var selectedTools = Options?.SelectedTools ?? [];
            var enabledServers = ToolCalls
                .Where(x => x.IsServer && x.IsEnabled)
                .Select(x => x.Name)
                .ToHashSet();
            foreach (var serverToolCall in ToolCalls.Where(x => x.IsServer).ToArray())
            {
                ToolCalls.Remove(serverToolCall);
            }

            foreach (var server in ToolService.McpServers.Where(x => x.IsConnected && x.Tools.Count > 0))
            {
                var isEnabled = enabledServers.Contains(server.Config.Name) || server.Tools.Any(x => selectedTools.Contains(x.Name));
                ToolCalls.Add(new ToolCallModel(server) { IsEnabled = isEnabled });
            }
        }


        /// <summary>
        /// Called when the tools of the MCP servers change, the event can be raised from any thread.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void OnToolsChanged(object sender, EventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (Options is null)
                    return;

                PopulateServerToolCalls();
                ToolEnableAsync(true);
            });
        }


        /// <summary>
        /// Selects the tools of the toggles that are on in the options, also while tool calls are off so the choice is kept with the options.
        /// The tools of an MCP server that is not connected stay selected, Image to Text has no tools.
        /// </summary>
        private Task ToolEnableAsync(bool _)
        {
            if (Options is null)
                return Task.CompletedTask;

            if (ViewType == View.ImageToText)
            {
                Options.SelectedTools = null;
                return Task.CompletedTask;
            }

            var toggleTools = ToolCalls.SelectMany(x => x.ToolNames).ToHashSet();
            var disconnectedTools = Options.SelectedTools?.Where(x => !toggleTools.Contains(x)) ?? [];
            Options.SelectedTools = [.. ToolCalls.Where(x => x.IsEnabled).SelectMany(x => x.ToolNames).Concat(disconnectedTools)];
            return Task.CompletedTask;
        }
    }
}
