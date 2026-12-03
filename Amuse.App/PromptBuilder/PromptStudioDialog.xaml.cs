using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.App.Services;
using Amuse.App.Views;
using Amuse.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;
using TensorStack.Common;
using TensorStack.Media.Audio;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Dialogs;
using TensorStack.WPF.Image;
using TensorStack.WPF.Resources;
using TensorStack.WPF.Services;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// The Prompt Studio: has a language model enhance a prompt, write variations of it, make one up or describe reference images,
    /// places the elements of a structured prompt in boxes and brings back the prompts of the history.
    /// Every tab has a prompt of its own, shown at the bottom of the dialog: the prompt of the tab that is open is the prompt the view is given when the dialog is saved.
    /// The language model and the device it runs on are chosen at the top of the dialog, for every tab that has it write.
    /// </summary>
    public sealed partial class PromptStudioDialog : DialogControl
    {
        private const int HistoryLimit = 300;
        private const int EnhanceMaxLength = 512;
        private const int VariationMaxLength = 256;
        private const int LayoutMaxLength = 1200;
        private readonly ILogger _logger;
        private readonly IPromptService _promptService;
        private readonly BackendHost _diffusionHost;
        private readonly IHistoryService _historyService;
        private readonly NavigationService _navigationService;
        private readonly IProgress<PipelineProgress> _progressCallback;
        private readonly StringBuilder _preview = new StringBuilder();
        private PromptStudioArgs _args;
        private PromptProfile _profile;
        private PromptProfile _modelProfile;
        private List<PromptProfile> _profiles = [];
        private List<PromptMode> _modes = [];
        private List<string> _artStyles = [];
        private IReadOnlyList<LanguageModel> _languageModels = [];
        private IReadOnlyList<DeviceModel> _devices = [];
        private string _prompt;
        private string _promptInfo;
        private bool _isPromptLong;
        private PromptStudioTab _selectedTab;
        private PromptMode _selectedMode;
        private string _selectedArtStyle;
        private LanguageModel _selectedLanguageModel;
        private DeviceModel _selectedDevice;
        private int _imageMaxCount;
        private PromptCandidate _selectedEnhanceResult;
        private bool _isLanguageBusy;
        private string _languagePreview;
        private PromptLayoutItem _selectedLayoutItem;
        private string _layoutCaption;
        private string _layoutBackground;
        private string _layoutAesthetics;
        private string _layoutLighting;
        private string _layoutMedium;
        private string _layoutStyleDetail;
        private string _layoutPalette;
        private double _layoutAspectRatio = 1;
        private string _layoutSize;
        private string _layoutPrompt;
        private string _historyPrompt;
        private string _layoutCanvasRelation;
        private string[] _layoutCanvasColors;
        private int _initialWidth;
        private int _initialHeight;
        private bool _isLayoutVisited;
        private PromptStructure _selectedStructure;
        private ListCollectionView _historyPrompts;
        private string _historyFilter;
        private PromptCandidate _selectedHistoryPrompt;
        private int _width;
        private int _height;
        private List<SizeOption> _resolutions = [];
        private SizeOption _selectedResolution;
        private bool _isUpdating;
        private int _modelImageMaxCount;
        private int _audioMaxCount;
        private string _languageReferenceInfo;
        private string _modelReferenceInfo;
        private string _saveMessage;
        private bool _isClosed;

        /// <summary>
        /// Initializes a new instance of the <see cref="PromptStudioDialog"/> class.
        /// </summary>
        /// <param name="promptService">The prompt service.</param>
        /// <param name="stableDiffusionCppService">The StableDiffusion.cpp service, the language model is not loaded while the diffusion model is busy.</param>
        /// <param name="historyService">The history service.</param>
        /// <param name="navigationService">The navigation service.</param>
        /// <param name="logger">The logger.</param>
        public PromptStudioDialog(IPromptService promptService, IStableDiffusionCppService stableDiffusionCppService, IHistoryService historyService, NavigationService navigationService, ILogger<PromptStudioDialog> logger)
        {
            _logger = logger;
            _promptService = promptService;
            _diffusionHost = stableDiffusionCppService.Generate;
            _historyService = historyService;
            _navigationService = navigationService;
            _progressCallback = new ProgressCallback(OnProgress);
            EnhanceResults = new ObservableCollection<PromptCandidate>();
            LanguageReferences = new ObservableCollection<PromptReference>();
            ModelReferences = new ObservableCollection<PromptReference>();
            LayoutItems = new ObservableCollection<PromptLayoutItem>();
            LayoutItems.CollectionChanged += LayoutItems_CollectionChanged;
            LanguageProgress = new ProgressInfo();
            VariationCounts = [2, 3, 4, 6, 8];
            LayoutItemTypes = Enum.GetValues<PromptLayoutItemType>();
            LayoutStructures = [PromptStructure.Moss, PromptStructure.Ideogram, PromptStructure.Ming, PromptStructure.Flux3Klein];
            LayoutMediums = ["photograph", "illustration", "painting", "3d_render", "graphic_design"];
            SaveCommand = new AsyncRelayCommand(SaveAsync, CanExecuteSave);
            CancelCommand = new AsyncRelayCommand(CancelAsync);
            CopyCommand = new AsyncRelayCommand(CopyAsync, HasPrompt);
            ResetCommand = new AsyncRelayCommand(ResetAsync, () => !_isLanguageBusy);
            AddLanguageImageCommand = new AsyncRelayCommand(() => AddInputAsync(MediaType.Image, false, false), () => CanAddImage(false));
            CaptureLanguageImageCommand = new AsyncRelayCommand(() => AddInputAsync(MediaType.Image, false, true), () => CanAddImage(false));
            AddLanguageAudioCommand = new AsyncRelayCommand(() => AddInputAsync(MediaType.Audio, false, false), CanAddAudio);
            CaptureLanguageAudioCommand = new AsyncRelayCommand(() => AddInputAsync(MediaType.Audio, false, true), CanAddAudio);
            ClearLanguageReferencesCommand = new AsyncRelayCommand(() => ClearReferencesAsync(false), () => LanguageReferences.Count > 0 && !_isLanguageBusy);
            AddModelImageCommand = new AsyncRelayCommand(() => AddInputAsync(MediaType.Image, true, false), () => CanAddImage(true));
            CaptureModelImageCommand = new AsyncRelayCommand(() => AddInputAsync(MediaType.Image, true, true), () => CanAddImage(true));
            ClearModelReferencesCommand = new AsyncRelayCommand(() => ClearReferencesAsync(true), () => ModelReferences.Count > 0 && !_isLanguageBusy);
            CropReferenceCommand = new AsyncRelayCommand<PromptReference>(CropReferenceAsync);
            CopyReferenceCommand = new AsyncRelayCommand<PromptReference>(CopyReferenceAsync);
            RemoveReferenceCommand = new AsyncRelayCommand<PromptReference>(RemoveReferenceAsync);
            EnhanceCommand = new AsyncRelayCommand(() => EnhanceAsync(1), CanExecuteEnhance);
            VariationsCommand = new AsyncRelayCommand(() => EnhanceAsync(VariationCount), CanExecuteEnhance);
            RandomCommand = new AsyncRelayCommand(RandomAsync, CanExecuteLanguage);
            ClearResultsCommand = new AsyncRelayCommand(ClearResultsAsync, CanExecuteClearResults);
            CancelLanguageCommand = new AsyncRelayCommand(CancelLanguageAsync, () => _isLanguageBusy);
            GetModelCommand = new AsyncRelayCommand(GetModelAsync);
            GenerateLayoutCommand = new AsyncRelayCommand(GenerateLayoutAsync, CanExecuteLayout);
            AddLayoutItemCommand = new AsyncRelayCommand(AddLayoutItemAsync);
            RemoveLayoutItemCommand = new AsyncRelayCommand(RemoveLayoutItemAsync, () => _selectedLayoutItem is not null);
            ClearLayoutCommand = new AsyncRelayCommand(ClearLayoutAsync, () => LayoutItems.Count > 0);
            InitializeComponent();
        }

        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand CancelCommand { get; }
        public AsyncRelayCommand CopyCommand { get; }
        public AsyncRelayCommand ResetCommand { get; }
        public AsyncRelayCommand AddLanguageImageCommand { get; }
        public AsyncRelayCommand CaptureLanguageImageCommand { get; }
        public AsyncRelayCommand AddLanguageAudioCommand { get; }
        public AsyncRelayCommand CaptureLanguageAudioCommand { get; }
        public AsyncRelayCommand ClearLanguageReferencesCommand { get; }
        public AsyncRelayCommand AddModelImageCommand { get; }
        public AsyncRelayCommand CaptureModelImageCommand { get; }
        public AsyncRelayCommand ClearModelReferencesCommand { get; }
        public AsyncRelayCommand<PromptReference> CropReferenceCommand { get; }
        public AsyncRelayCommand<PromptReference> CopyReferenceCommand { get; }
        public AsyncRelayCommand<PromptReference> RemoveReferenceCommand { get; }
        public AsyncRelayCommand EnhanceCommand { get; }
        public AsyncRelayCommand VariationsCommand { get; }
        public AsyncRelayCommand RandomCommand { get; }
        public AsyncRelayCommand ClearResultsCommand { get; }
        public AsyncRelayCommand CancelLanguageCommand { get; }
        public AsyncRelayCommand GetModelCommand { get; }
        public AsyncRelayCommand GenerateLayoutCommand { get; }
        public AsyncRelayCommand AddLayoutItemCommand { get; }
        public AsyncRelayCommand RemoveLayoutItemCommand { get; }
        public AsyncRelayCommand ClearLayoutCommand { get; }
        public ObservableCollection<PromptCandidate> EnhanceResults { get; }
        public ObservableCollection<PromptReference> LanguageReferences { get; }
        public ObservableCollection<PromptReference> ModelReferences { get; }
        public ObservableCollection<PromptLayoutItem> LayoutItems { get; }
        public ProgressInfo LanguageProgress { get; }
        public int[] VariationCounts { get; }
        public PromptLayoutItemType[] LayoutItemTypes { get; }
        public PromptStructure[] LayoutStructures { get; }
        public string[] LayoutMediums { get; }

        /// <summary>
        /// Gets the prompt the view is given, set when the dialog is saved.
        /// </summary>
        public string ResultPrompt { get; private set; }

        /// <summary>
        /// Gets the reference images the view is given, the ones that are set as an input of the model, set when the dialog is saved.
        /// They replace the input images of the view.
        /// </summary>
        public List<ImageInput> ResultImages { get; private set; }

        /// <summary>
        /// Gets the width the view generates at, set when the dialog is saved.
        /// </summary>
        public int ResultWidth { get; private set; }

        /// <summary>
        /// Gets the height the view generates at, set when the dialog is saved.
        /// </summary>
        public int ResultHeight { get; private set; }

        /// <summary>
        /// Gets or sets the prompt of the tab that is open, it is the prompt the view is given when the dialog is saved. Every tab has a prompt of its own:
        /// the one that is enhanced, the structured prompt the layout writes, which is not edited by hand, and the one that is chosen from the history.
        /// </summary>
        public string Prompt
        {
            get
            {
                return _selectedTab switch
                {
                    PromptStudioTab.Layout => _layoutPrompt ?? string.Empty,
                    PromptStudioTab.History => _historyPrompt ?? string.Empty,
                    _ => _prompt ?? string.Empty
                };
            }
            set
            {
                if (_selectedTab != PromptStudioTab.Layout)
                    SetPrompt(_selectedTab, value);
            }
        }

        public bool IsPromptReadOnly => _selectedTab == PromptStudioTab.Layout;

        public string PromptInfo
        {
            get { return _promptInfo; }
            private set { SetProperty(ref _promptInfo, value); }
        }

        /// <summary>
        /// Gets a value indicating whether the prompt has more words than the model it is written for reads.
        /// </summary>
        public bool IsPromptLong
        {
            get { return _isPromptLong; }
            private set { SetProperty(ref _isPromptLong, value); }
        }

        /// <summary>
        /// Gets the profiles prompts can be written for, every family of diffusion models has one.
        /// </summary>
        public List<PromptProfile> Profiles
        {
            get { return _profiles; }
            private set { SetProperty(ref _profiles, value); }
        }

        /// <summary>
        /// Gets or sets the profile prompts are written for: the profile of the diffusion model of the view, until another is chosen to try its prompts.
        /// A profile with a structured prompt of its own selects that structure.
        /// </summary>
        public PromptProfile SelectedProfile
        {
            get { return _profile; }
            set
            {
                if (value is null || !SetProperty(ref _profile, value))
                    return;

                UpdatePromptInfo();
                if (value.Structure != PromptStructure.None)
                    _ = ChangeStructureAsync(value.Structure, false);
            }
        }

        public PromptStudioTab SelectedTab
        {
            get { return _selectedTab; }
            set
            {
                if (SetProperty(ref _selectedTab, value))
                    OnTabChanged();
            }
        }

        public List<PromptMode> Modes
        {
            get { return _modes; }
            private set { SetProperty(ref _modes, value); }
        }

        public PromptMode SelectedMode
        {
            get { return _selectedMode; }
            set
            {
                if (SetProperty(ref _selectedMode, value) && value is not null)
                    _promptService.State.Mode = value.Key;
            }
        }

        /// <summary>
        /// Gets the art styles a prompt can be written in, the first is any style.
        /// </summary>
        public List<string> ArtStyles
        {
            get { return _artStyles; }
            private set { SetProperty(ref _artStyles, value); }
        }

        public string SelectedArtStyle
        {
            get { return _selectedArtStyle; }
            set
            {
                if (SetProperty(ref _selectedArtStyle, value) && value is not null)
                    _promptService.State.ArtStyle = GetArtStyle();
            }
        }

        public IReadOnlyList<LanguageModel> LanguageModels
        {
            get { return _languageModels; }
            private set
            {
                SetProperty(ref _languageModels, value);
                NotifyPropertyChanged(nameof(HasLanguageModels));
            }
        }

        public bool HasLanguageModels => _languageModels.Count > 0;

        public LanguageModel SelectedLanguageModel
        {
            get { return _selectedLanguageModel; }
            set
            {
                if (!SetProperty(ref _selectedLanguageModel, value) || value is null)
                    return;

                _promptService.State.LanguageModelId = value.Id;
                _audioMaxCount = _promptService.GetAudioMaxCount(value);
                ImageMaxCount = _promptService.GetImageMaxCount(value);
                Devices = _promptService.GetDevices(value);
                SelectDevice();
            }
        }

        public IReadOnlyList<DeviceModel> Devices
        {
            get { return _devices; }
            private set { SetProperty(ref _devices, value); }
        }

        /// <summary>
        /// Gets or sets the device the language model runs on, a device that is chosen here is remembered.
        /// </summary>
        public DeviceModel SelectedDevice
        {
            get { return _selectedDevice; }
            set
            {
                if (SetProperty(ref _selectedDevice, value) && value is not null)
                    _promptService.State.LanguageDeviceId = value.Id;
            }
        }

        /// <summary>
        /// Gets the number of reference images the language model reads, zero for a model that reads text only.
        /// </summary>
        public int ImageMaxCount
        {
            get { return _imageMaxCount; }
            private set
            {
                SetProperty(ref _imageMaxCount, value);
                NotifyPropertyChanged(nameof(IsImageSupported));
                UpdateReferences();
            }
        }

        public bool IsImageSupported => _imageMaxCount > 0;

        /// <summary>
        /// Gets a value indicating whether the view has input images, the studio then has a list of the inputs of its model.
        /// </summary>
        public bool IsModelInputSupported => _modelImageMaxCount > 0;

        /// <summary>
        /// Gets how many images and audio the language model is given, with the most of each.
        /// </summary>
        public string LanguageReferenceInfo
        {
            get { return _languageReferenceInfo; }
            private set { SetProperty(ref _languageReferenceInfo, value); }
        }

        /// <summary>
        /// Gets why the prompt cannot be used, null when it can: an image the view is given is not the size the view generates at.
        /// </summary>
        public string SaveMessage
        {
            get { return _saveMessage; }
            private set { SetProperty(ref _saveMessage, value); }
        }

        /// <summary>
        /// Gets how many images the view is given, with the most it takes.
        /// </summary>
        public string ModelReferenceInfo
        {
            get { return _modelReferenceInfo; }
            private set { SetProperty(ref _modelReferenceInfo, value); }
        }

        public bool IsUnloadEnabled
        {
            get { return _promptService.State.IsUnloadEnabled; }
            set
            {
                _promptService.State.IsUnloadEnabled = value;
                NotifyPropertyChanged();
            }
        }

        public int VariationCount
        {
            get { return _promptService.State.VariationCount; }
            set
            {
                _promptService.State.VariationCount = value;
                NotifyPropertyChanged();
            }
        }

        public PromptCandidate SelectedEnhanceResult
        {
            get { return _selectedEnhanceResult; }
            set
            {
                if (SetProperty(ref _selectedEnhanceResult, value) && value is not null)
                    SetPrompt(PromptStudioTab.Enhance, value.Prompt);
            }
        }

        /// <summary>
        /// Gets a value indicating whether the language model is loading or writing, its options are locked while set.
        /// </summary>
        public bool IsLanguageBusy
        {
            get { return _isLanguageBusy; }
            private set { SetProperty(ref _isLanguageBusy, value); }
        }

        /// <summary>
        /// Gets the reply of the language model as it is written.
        /// </summary>
        public string LanguagePreview
        {
            get { return _languagePreview; }
            private set { SetProperty(ref _languagePreview, value); }
        }

        /// <summary>
        /// Gets or sets the structured prompt the layout is written as: the one of the template that is selected, until another is chosen here.
        /// A layout is not converted: changing the structure of a layout that has content asks first and clears it. Only a structure that is chosen here is remembered.
        /// </summary>
        public PromptStructure SelectedStructure
        {
            get { return _selectedStructure; }
            set { _ = ChangeStructureAsync(value, true); }
        }

        /// <summary>
        /// Gets a value indicating whether the structured prompt describes the lighting and the look of the image on their own.
        /// </summary>
        public bool IsLayoutStyleSupported => _selectedStructure is PromptStructure.Ideogram or PromptStructure.Ming;

        /// <summary>
        /// Gets a value indicating whether the structured prompt describes the background on its own.
        /// </summary>
        public bool IsLayoutBackgroundSupported => _selectedStructure == PromptStructure.Ideogram;

        public PromptLayoutItem SelectedLayoutItem
        {
            get { return _selectedLayoutItem; }
            set { SetProperty(ref _selectedLayoutItem, value); }
        }

        public string LayoutCaption
        {
            get { return _layoutCaption; }
            set
            {
                if (SetProperty(ref _layoutCaption, value))
                    UpdateLayoutPrompt();
            }
        }

        public string LayoutBackground
        {
            get { return _layoutBackground; }
            set
            {
                if (SetProperty(ref _layoutBackground, value))
                    UpdateLayoutPrompt();
            }
        }

        public string LayoutAesthetics
        {
            get { return _layoutAesthetics; }
            set
            {
                if (SetProperty(ref _layoutAesthetics, value))
                    UpdateLayoutPrompt();
            }
        }

        public string LayoutLighting
        {
            get { return _layoutLighting; }
            set
            {
                if (SetProperty(ref _layoutLighting, value))
                    UpdateLayoutPrompt();
            }
        }

        /// <summary>
        /// Gets or sets the medium of the image: a photograph is described by its photography, any other medium by its art style.
        /// </summary>
        public string LayoutMedium
        {
            get { return _layoutMedium; }
            set
            {
                if (SetProperty(ref _layoutMedium, value))
                    UpdateLayoutPrompt();
            }
        }

        /// <summary>
        /// Gets or sets the photography of a photograph, or the art style of any other medium.
        /// </summary>
        public string LayoutStyleDetail
        {
            get { return _layoutStyleDetail; }
            set
            {
                if (SetProperty(ref _layoutStyleDetail, value))
                    UpdateLayoutPrompt();
            }
        }

        /// <summary>
        /// Gets or sets the colors of the image as hexadecimal codes, separated by commas or spaces.
        /// </summary>
        public string LayoutPalette
        {
            get { return _layoutPalette; }
            set
            {
                if (SetProperty(ref _layoutPalette, value))
                    UpdateLayoutPrompt();
            }
        }

        public double LayoutAspectRatio
        {
            get { return _layoutAspectRatio; }
            private set { SetProperty(ref _layoutAspectRatio, value); }
        }

        public string LayoutSize
        {
            get { return _layoutSize; }
            private set { SetProperty(ref _layoutSize, value); }
        }

        /// <summary>
        /// Gets the sizes the diffusion model of the view generates at, and the size of the view when it is not one of them.
        /// </summary>
        public List<SizeOption> Resolutions
        {
            get { return _resolutions; }
            private set
            {
                SetProperty(ref _resolutions, value);
                NotifyPropertyChanged(nameof(HasResolutions));
            }
        }

        public bool HasResolutions => _resolutions.Count > 1;

        /// <summary>
        /// Gets or sets the size the view generates at, the layout is drawn and written for it.
        /// </summary>
        public SizeOption SelectedResolution
        {
            get { return _selectedResolution; }
            set
            {
                if (!SetProperty(ref _selectedResolution, value) || value is null)
                    return;

                SetSize(value.Width, value.Height);
                UpdateLayoutPrompt();
            }
        }

        public ListCollectionView HistoryPrompts
        {
            get { return _historyPrompts; }
            private set { SetProperty(ref _historyPrompts, value); }
        }

        public string HistoryFilter
        {
            get { return _historyFilter; }
            set
            {
                if (SetProperty(ref _historyFilter, value))
                    _historyPrompts?.Refresh();
            }
        }

        public PromptCandidate SelectedHistoryPrompt
        {
            get { return _selectedHistoryPrompt; }
            set
            {
                if (SetProperty(ref _selectedHistoryPrompt, value) && value is not null)
                    SetPrompt(PromptStudioTab.History, value.Prompt);
            }
        }


        /// <summary>
        /// Shows the dialog for the prompt of a view. A structured prompt opens in the layout, any other prompt where the language model enhances it.
        /// </summary>
        /// <param name="args">The prompt of the view, the pipeline it is written for and the size it generates at.</param>
        /// <returns><c>true</c> when the prompt is used, <c>false</c> when the dialog was canceled.</returns>
        public Task<bool> ShowDialogAsync(PromptStudioArgs args)
        {
            _args = args;
            Title = AppDefault.PromptStudio;
            _modelProfile = _promptService.GetProfile(args.Pipeline);
            _profile = _modelProfile;
            Profiles = _promptService.Data.Profiles.Contains(_modelProfile) ? _promptService.Data.Profiles : [_modelProfile, .. _promptService.Data.Profiles];
            NotifyPropertyChanged(nameof(SelectedProfile));

            // Language Model
            LanguageModels = _promptService.GetLanguageModels();
            SelectedLanguageModel = _languageModels.FirstOrDefault(x => x == _promptService.LoadedLanguageModel)
                ?? _languageModels.FirstOrDefault(x => x.Id == _promptService.State.LanguageModelId)
                ?? _languageModels.FirstOrDefault();

            // Enhance
            Modes = _promptService.Data.Modes;
            SelectedMode = _modes.FirstOrDefault(x => x.Key == _promptService.State.Mode) ?? _modes.FirstOrDefault();
            ArtStyles = [AppDefault.PromptStudioArtStyleAny, .. _promptService.Data.ArtStyles];
            _selectedArtStyle = _artStyles.Skip(1).FirstOrDefault(x => x == _promptService.State.ArtStyle) ?? _artStyles[0];
            NotifyPropertyChanged(nameof(SelectedArtStyle));

            // Prompt
            SetSize(args.Width > 0 ? args.Width : 1024, args.Height > 0 ? args.Height : 1024);
            Resolutions = GetResolutions();
            _selectedResolution = _resolutions.FirstOrDefault(x => x.Width == _width && x.Height == _height);
            NotifyPropertyChanged(nameof(SelectedResolution));
            _initialWidth = _width;
            _initialHeight = _height;

            // Reference Images
            _modelImageMaxCount = Math.Max(0, args.ImageInputMaxCount);
            NotifyPropertyChanged(nameof(IsModelInputSupported));
            foreach (var image in args.Images ?? [])
            {
                ModelReferences.Add(new PromptReference(image, true));
                if (LanguageReferences.Count < _imageMaxCount)
                    LanguageReferences.Add(new PromptReference(image, false));
            }

            UpdateReferences();

            // Tab
            var prompt = args.Prompt?.Trim() ?? string.Empty;
            var isStructured = PromptLayout.TryParse(prompt, _width, _height, out var layout);
            _selectedStructure = GetStructure(isStructured ? layout : null);
            _prompt = isStructured ? layout.Caption?.Trim() ?? string.Empty : prompt;
            if (isStructured)
            {
                SetLayout(layout, false);
                _layoutPrompt = prompt;
            }

            _selectedTab = isStructured ? PromptStudioTab.Layout : PromptStudioTab.Enhance;
            NotifyPropertyChanged(nameof(SelectedStructure));
            NotifyPropertyChanged(nameof(IsLayoutBackgroundSupported));
            NotifyPropertyChanged(nameof(IsLayoutStyleSupported));
            NotifyPropertyChanged(nameof(SelectedTab));
            OnTabChanged();
            return base.ShowDialogAsync();
        }


        /// <summary>
        /// Saves the dialog, the view is given the prompt, the reference images and the size: they replace what the view has.
        /// </summary>
        protected override async Task SaveAsync()
        {
            ResultPrompt = Prompt.Trim();
            ResultImages = ModelReferences.Select(x => x.Image).Take(_modelImageMaxCount).ToList();
            ResultWidth = _width;
            ResultHeight = _height;
            await base.SaveAsync();
        }


        /// <summary>
        /// Determines whether the dialog can be saved: there is a prompt, the language model is not writing one
        /// and every image the view is given is the size the view generates at.
        /// </summary>
        protected override bool CanExecuteSave()
        {
            return HasPrompt() && !_isLanguageBusy && !ModelReferences.Take(_modelImageMaxCount).Any(x => x.IsCropRequired);
        }


        /// <summary>
        /// Dims the window behind the dialog again when the dialog is active again, a dialog that closed over this one cleared it.
        /// </summary>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _ = Dispatcher.InvokeAsync(ShowOverlay, DispatcherPriority.ApplicationIdle);
        }


        /// <summary>
        /// Cancels the language model, saves what the studio remembers and unloads the language model when the dialog has closed.
        /// </summary>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            base.OnClosed(e);
            _ = CloseStudioAsync();
        }


        /// <summary>
        /// Saves what the studio remembers and releases the language model, a model that is still writing is canceled and released when it has stopped.
        /// </summary>
        private async Task CloseStudioAsync()
        {
            try
            {
                await _promptService.SaveStateAsync();
                if (_isLanguageBusy)
                    await _promptService.CancelAsync();
                else
                    await _promptService.ReleaseAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [Close] An exception occurred closing the prompt studio.");
            }
        }


        /// <summary>
        /// Sets the size the view generates at, the canvas of the layout has its shape.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        private void SetSize(int width, int height)
        {
            _width = width;
            _height = height;
            LayoutAspectRatio = (double)_width / _height;
            LayoutSize = $"{_width} x {_height}";
            UpdateReferences();
        }


        /// <summary>
        /// Gets the sizes that can be chosen: the sizes of the diffusion model of the view, with the size of the view first when it is not one of them.
        /// </summary>
        private List<SizeOption> GetResolutions()
        {
            List<SizeOption> resolutions = [.. _args.Pipeline?.DiffusionModel?.Resolutions ?? []];
            if (resolutions.All(x => x.Width != _width || x.Height != _height))
                resolutions.Insert(0, new SizeOption { Width = _width, Height = _height });

            return resolutions;
        }


        /// <summary>
        /// Determines whether the tab that is open has a prompt.
        /// </summary>
        private bool HasPrompt()
        {
            return !string.IsNullOrWhiteSpace(Prompt);
        }


        /// <summary>
        /// Determines whether there is a prompt to enhance.
        /// </summary>
        private bool HasEnhancePrompt()
        {
            return !string.IsNullOrWhiteSpace(_prompt);
        }


        /// <summary>
        /// Sets the prompt of a tab, the prompt that is shown follows when it is the tab that is open.
        /// </summary>
        /// <param name="tab">The tab.</param>
        /// <param name="prompt">The prompt.</param>
        private void SetPrompt(PromptStudioTab tab, string prompt)
        {
            var current = tab switch
            {
                PromptStudioTab.Layout => _layoutPrompt,
                PromptStudioTab.History => _historyPrompt,
                _ => _prompt
            };
            if (string.Equals(current, prompt, StringComparison.Ordinal))
                return;

            if (tab == PromptStudioTab.Layout)
                _layoutPrompt = prompt;
            else if (tab == PromptStudioTab.History)
                _historyPrompt = prompt;
            else
                _prompt = prompt;

            UpdateSelection();
            if (tab != _selectedTab)
                return;

            NotifyPropertyChanged(nameof(Prompt));
            UpdatePromptInfo();
        }


        /// <summary>
        /// Copies the prompt to the clipboard.
        /// </summary>
        private async Task CopyAsync()
        {
            try
            {
                await ClipboardManager.SetTextAsync(Prompt);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [Copy] An exception occurred copying the prompt.");
                await ShowErrorAsync(AppErrors.PromptStudioTitle, ex.Message);
            }
        }


        /// <summary>
        /// Resets the options prompts are written with to their defaults: the template of the diffusion model of the view and its structure,
        /// or the structure that was chosen before for a model that has none, the size the view had, the first mode and any art style.
        /// The language model and its device are kept. A layout that has content is only cleared for another structure when that is confirmed.
        /// </summary>
        private async Task ResetAsync()
        {
            if (SetProperty(ref _profile, _modelProfile, nameof(SelectedProfile)))
                UpdatePromptInfo();

            SelectedMode = _modes.FirstOrDefault();
            SelectedArtStyle = _artStyles[0];
            VariationCount = new PromptStudioState().VariationCount;
            SelectedResolution = _resolutions.FirstOrDefault(x => x.Width == _initialWidth && x.Height == _initialHeight) ?? _selectedResolution;
            await ChangeStructureAsync(GetStructure(null), false);
        }


        /// <summary>
        /// Called when the selected tab changes: the prompt of the tab is shown, and the tab is filled the first time it is opened.
        /// A layout that describes nothing takes the prompt that is enhanced as its description, the first time its tab is opened only.
        /// </summary>
        private void OnTabChanged()
        {
            if (_args is null)
                return;

            if (_selectedTab == PromptStudioTab.Layout && !_isLayoutVisited)
            {
                _isLayoutVisited = true;
                if (!HasLayout() && HasEnhancePrompt())
                    LayoutCaption = _prompt.Trim();
            }
            else if (_selectedTab == PromptStudioTab.History && _historyPrompts is null)
                LoadHistory();

            NotifyPropertyChanged(nameof(Prompt));
            NotifyPropertyChanged(nameof(IsPromptReadOnly));
            UpdatePromptInfo();
        }


        /// <summary>
        /// Updates the word count of the prompt, and whether it is longer than the model it is written for reads.
        /// The words of a structured prompt are the words of its description, its boxes and keys are not counted.
        /// </summary>
        private void UpdatePromptInfo()
        {
            var isStructured = PromptLayout.TryParse(Prompt, _width, _height, out var layout);
            var words = PromptText.CountWords(isStructured ? layout.Caption : Prompt);
            var maxWords = _profile?.MaxWords ?? 0;
            IsPromptLong = maxWords > 0 && words > maxWords;
            PromptInfo = IsPromptLong
                ? string.Format(AppDefault.PromptStudioWordsLimit, words, maxWords)
                : string.Format(AppDefault.PromptStudioWords, words);
        }


        /// <summary>
        /// Clears the selection of a list when its prompt is no longer the prompt, so the same prompt can be selected again to bring it back.
        /// </summary>
        private void UpdateSelection()
        {
            if (_selectedEnhanceResult is not null && !PromptText.IsSame(_selectedEnhanceResult.Prompt, _prompt))
                SelectedEnhanceResult = null;
            if (_selectedHistoryPrompt is not null && !PromptText.IsSame(_selectedHistoryPrompt.Prompt, _historyPrompt))
                SelectedHistoryPrompt = null;
        }


        /// <summary>
        /// Selects the device the language model runs on: the device a model that is already loaded is on,
        /// otherwise the device that was chosen before, otherwise the device of the diffusion model.
        /// </summary>
        private void SelectDevice()
        {
            var loadedDevice = _selectedLanguageModel == _promptService.LoadedLanguageModel ? _promptService.LoadedLanguageDevice : null;
            var deviceId = _promptService.State.LanguageDeviceId;
            _selectedDevice = _devices.FirstOrDefault(x => x == loadedDevice)
                ?? _devices.FirstOrDefault(x => x.Id == deviceId)
                ?? _devices.FirstOrDefault(x => x == _args?.Pipeline?.Device)
                ?? _devices.FirstOrDefault();
            NotifyPropertyChanged(nameof(SelectedDevice));
        }


        /// <summary>
        /// Gets the art style that is selected, null for any style.
        /// </summary>
        private string GetArtStyle()
        {
            return _artStyles.IndexOf(_selectedArtStyle) > 0 ? _selectedArtStyle : null;
        }


        /// <summary>
        /// Gets what a prompt is written from and how it is written, for the instruction of the language model.
        /// </summary>
        /// <param name="artStyle">The art style, null for any style.</param>
        /// <param name="count">The number of prompts.</param>
        /// <param name="hasPrompt">Whether the prompt is written from a prompt.</param>
        /// <param name="hasImages">Whether the prompt is written from reference images.</param>
        private PromptInstructionOptions GetInstructionOptions(string artStyle, int count, bool hasPrompt, bool hasImages)
        {
            return new PromptInstructionOptions
            {
                Mode = _selectedMode,
                ArtStyle = artStyle,
                Profile = _profile,
                Count = count,
                HasPrompt = hasPrompt,
                HasImages = hasImages,
                Task = _args.View.ToString(),
                Duration = _args.Duration
            };
        }


        /// <summary>
        /// Gets the most tokens the language model writes prompts with: a prompt skill sets the length of its prompts, they are longer than ordinary ones.
        /// </summary>
        /// <param name="count">The number of prompts.</param>
        private int GetMaxLength(int count)
        {
            var profile = _profile;
            if (profile is not null && profile.MaxLength > 0)
                return profile.MaxLength;

            return count > 1 ? VariationMaxLength * count : EnhanceMaxLength;
        }


        /// <summary>
        /// Gets the prompts of a reply of the language model. The prompt of a prompt skill has several lines, which are kept.
        /// </summary>
        /// <param name="response">The reply.</param>
        /// <param name="count">The number of prompts that were asked for.</param>
        private List<string> GetPrompts(string response, int count)
        {
            List<string> prompts = _profile?.HasSkills == true ? [PromptText.CleanBlock(response)]
                : count > 1 ? PromptText.GetList(response, count)
                : [PromptText.Clean(response)];
            prompts.RemoveAll(string.IsNullOrWhiteSpace);
            return prompts;
        }


        /// <summary>
        /// Gets the prompt that is enhanced, as text.
        /// </summary>
        private string GetPromptText()
        {
            return _prompt?.Trim() ?? string.Empty;
        }


        #region Inputs

        /// <summary>
        /// Gets the images the language model reads, the newest when there are more than it reads.
        /// </summary>
        private List<ImageInput> GetImages()
        {
            return LanguageReferences.Where(x => x.IsImage).Select(x => x.Image).TakeLast(_imageMaxCount).ToList();
        }


        /// <summary>
        /// Gets the audio the language model listens to, the newest when there is more than it takes.
        /// </summary>
        private List<AudioInputStream> GetAudios()
        {
            return LanguageReferences.Where(x => !x.IsImage).Select(x => x.Audio).TakeLast(_audioMaxCount).ToList();
        }


        /// <summary>
        /// Gets the size the images of a list are needed at: the size the view generates at for the inputs of its model, when the view needs them at that size.
        /// A language model reads an image of any shape, so its inputs are cropped to any area: an image that is larger than the model reads is scaled down when it is sent.
        /// </summary>
        /// <param name="isModelInput">Whether the list is the inputs of the model of the view.</param>
        /// <returns>The size, null when the images can be any size.</returns>
        private CropSize GetCropSize(bool isModelInput)
        {
            return isModelInput && _args?.IsImageCropRequired == true ? new CropSize { Width = _width, Height = _height } : null;
        }


        /// <summary>
        /// Determines whether a list of inputs has room for another image.
        /// </summary>
        /// <param name="isModelInput">Whether the list is the inputs of the model of the view.</param>
        private bool CanAddImage(bool isModelInput)
        {
            if (_isLanguageBusy)
                return false;

            return isModelInput
                ? ModelReferences.Count < _modelImageMaxCount
                : LanguageReferences.Count(x => x.IsImage) < _imageMaxCount;
        }


        /// <summary>
        /// Determines whether the language model has room for more audio.
        /// </summary>
        private bool CanAddAudio()
        {
            return !_isLanguageBusy && LanguageReferences.Count(x => !x.IsImage) < _audioMaxCount;
        }


        /// <summary>
        /// Adds an image to a list of inputs. An image the user adds that is not the size the list needs is cropped in the crop dialog first,
        /// it is not added when the crop is canceled.
        /// </summary>
        /// <param name="image">The image.</param>
        /// <param name="isModelInput">Whether the list is the inputs of the model of the view.</param>
        /// <param name="isCropPrompted">Whether the crop dialog is shown for an image of another size, otherwise the image is added and highlighted.</param>
        /// <returns><c>true</c> when the image was added: the list has room, does not have the image yet and its crop was not canceled.</returns>
        private async Task<bool> AddImageAsync(ImageInput image, bool isModelInput, bool isCropPrompted)
        {
            var references = isModelInput ? ModelReferences : LanguageReferences;
            if (image is null || !CanAddImage(isModelInput) || references.Any(x => x.IsImage && IsSameSource(x.SourceImage, image)))
                return false;

            var reference = new PromptReference(image, isModelInput);
            var cropSize = GetCropSize(isModelInput);
            if (isCropPrompted && cropSize is not null && (image.Width != cropSize.Width || image.Height != cropSize.Height))
            {
                var cropImage = await DialogService.CropImageAsync(image, new CropImageOptions { Width = cropSize.Width, Height = cropSize.Height });
                ShowOverlay();
                if (cropImage is null)
                    return false;

                reference.Image = cropImage;
            }

            references.Add(reference);
            UpdateReferences();
            return true;
        }


        /// <summary>
        /// Determines whether two images are the same input: the same image, or images of the same file.
        /// </summary>
        /// <param name="image">The image.</param>
        /// <param name="other">The other image.</param>
        private static bool IsSameSource(ImageInput image, ImageInput other)
        {
            return ReferenceEquals(image, other)
                || (!string.IsNullOrEmpty(image.SourceFile) && string.Equals(image.SourceFile, other.SourceFile, StringComparison.OrdinalIgnoreCase));
        }


        /// <summary>
        /// Adds an image or audio file to a list of inputs, audio is an input of the language model only.
        /// </summary>
        /// <param name="filename">The image or audio file.</param>
        /// <param name="isModelInput">Whether the list is the inputs of the model of the view.</param>
        private async Task AddFileAsync(string filename, bool isModelInput)
        {
            try
            {
                var isAdded = false;
                if (TensorStack.WPF.Common.ImageFileExtensions.Contains(Path.GetExtension(filename), StringComparer.OrdinalIgnoreCase))
                {
                    isAdded = await AddImageAsync(await ImageInput.CreateAsync(filename), isModelInput, true);
                }
                else if (!isModelInput && CanAddAudio() && !LanguageReferences.Any(x => string.Equals(x.SourceFile, filename, StringComparison.OrdinalIgnoreCase)))
                {
                    LanguageReferences.Add(new PromptReference(await AudioInputStream.CreateAsync(filename)));
                    UpdateReferences();
                    isAdded = true;
                }

                if (isAdded)
                    _logger.LogInformation("[PromptStudio] [AddFile] Input added, File: {File}, ModelInput: {ModelInput}, LanguageInputs: {LanguageInputs}, ModelInputs: {ModelInputs}", filename, isModelInput, LanguageReferences.Count, ModelReferences.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [AddFile] An exception occurred adding the input, File: {File}", filename);
                await ShowErrorAsync(AppErrors.PromptStudioTitle, ex.Message);
            }
        }


        /// <summary>
        /// Asks for an image or audio file, or captures one from a camera or a microphone, and adds it to a list of inputs.
        /// Audio is recorded in the format the language model uses.
        /// </summary>
        /// <param name="mediaType">The media: an image or audio.</param>
        /// <param name="isModelInput">Whether the list is the inputs of the model of the view.</param>
        /// <param name="isCapture">Whether the media is captured, otherwise a file is chosen.</param>
        private async Task AddInputAsync(MediaType mediaType, bool isModelInput, bool isCapture)
        {
            try
            {
                var filename = await GetInputFileAsync(mediaType, isCapture);
                ShowOverlay();
                if (!string.IsNullOrEmpty(filename))
                    await AddFileAsync(filename, isModelInput);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [AddInput] An exception occurred choosing the input, MediaType: {MediaType}, Capture: {Capture}", mediaType, isCapture);
                await ShowErrorAsync(AppErrors.PromptStudioTitle, ex.Message);
            }
        }


        /// <summary>
        /// Asks for an image or audio file, or captures one from a camera or a microphone. Audio is recorded in the format the language model uses.
        /// </summary>
        /// <param name="mediaType">The media: an image or audio.</param>
        /// <param name="isCapture">Whether the media is captured, otherwise a file is chosen.</param>
        /// <returns>The file, null when none was chosen.</returns>
        private async Task<string> GetInputFileAsync(MediaType mediaType, bool isCapture)
        {
            if (isCapture)
            {
                var captureOptions = new CaptureOptions();
                var languageOptions = _selectedLanguageModel?.DefaultOptions;
                if (languageOptions?.SampleRate > 0)
                    captureOptions = captureOptions with { SampleRate = languageOptions.SampleRate };
                if (languageOptions?.Channels > 0)
                    captureOptions = captureOptions with { Channels = languageOptions.Channels };

                return await DialogService.CaptureFileAsync(mediaType, captureOptions);
            }

            if (mediaType == MediaType.Image)
                return await DialogService.OpenFileAsync(AppDefault.ImportImage, filter: TensorStack.WPF.Common.ImageFileFilter);

            return await DialogService.OpenFileAsync(AppDefault.ImportAudio, filter: TensorStack.WPF.Common.AudioFileFilter);
        }


        /// <summary>
        /// Crops an input in the crop dialog: an image to the size its list needs, or to any area when the list takes any size, and audio to a section of it.
        /// The crop is made from the media as it was added, so it can be made again.
        /// </summary>
        /// <param name="reference">The input.</param>
        private async Task CropReferenceAsync(PromptReference reference)
        {
            try
            {
                if (reference.IsImage)
                {
                    var cropSize = GetCropSize(reference.IsModelInput);
                    var cropOptions = cropSize is null ? new CropImageOptions() : new CropImageOptions { Width = cropSize.Width, Height = cropSize.Height };
                    var cropImage = await DialogService.CropImageAsync(reference.SourceImage, cropOptions);
                    ShowOverlay();
                    if (cropImage is null)
                        return;

                    reference.Image = cropImage;
                }
                else
                {
                    var cropAudio = await DialogService.CropAudioAsync(reference.SourceAudio);
                    ShowOverlay();
                    if (cropAudio is null)
                        return;

                    reference.Audio = cropAudio;
                }

                UpdateReferences();
                _logger.LogInformation("[PromptStudio] [CropReference] Input cropped, File: {File}, ModelInput: {ModelInput}", reference.SourceFile, reference.IsModelInput);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [CropReference] An exception occurred cropping the input, File: {File}", reference.SourceFile);
                await ShowErrorAsync(AppErrors.PromptStudioTitle, ex.Message);
            }
        }


        /// <summary>
        /// Adds the image of an input to the other list of inputs, as it was added: it is cropped for that list on its own.
        /// </summary>
        /// <param name="reference">The input.</param>
        private async Task CopyReferenceAsync(PromptReference reference)
        {
            try
            {
                await AddImageAsync(reference.SourceImage, !reference.IsModelInput, true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [CopyReference] An exception occurred adding the input to the other list, File: {File}", reference.SourceFile);
                await ShowErrorAsync(AppErrors.PromptStudioTitle, ex.Message);
            }
        }


        /// <summary>
        /// Removes an input from its list.
        /// </summary>
        /// <param name="reference">The input.</param>
        private Task RemoveReferenceAsync(PromptReference reference)
        {
            var references = reference.IsModelInput ? ModelReferences : LanguageReferences;
            references.Remove(reference);
            UpdateReferences();
            return Task.CompletedTask;
        }


        /// <summary>
        /// Removes every input of a list.
        /// </summary>
        /// <param name="isModelInput">Whether the list is the inputs of the model of the view.</param>
        private Task ClearReferencesAsync(bool isModelInput)
        {
            var references = isModelInput ? ModelReferences : LanguageReferences;
            references.Clear();
            UpdateReferences();
            return Task.CompletedTask;
        }


        /// <summary>
        /// Updates the inputs: an image that is not the size its list needs is highlighted until it is cropped again, an input the language model
        /// does not read because it has more than its limit is marked, and each list says how many inputs it has and how many it takes.
        /// </summary>
        private void UpdateReferences()
        {
            var languageImages = LanguageReferences.Where(x => x.IsImage).ToList();
            var languageAudios = LanguageReferences.Where(x => !x.IsImage).ToList();
            var usedReferences = languageImages.TakeLast(_imageMaxCount).Concat(languageAudios.TakeLast(_audioMaxCount)).ToList();
            foreach (var reference in LanguageReferences.Concat(ModelReferences))
            {
                var cropSize = reference.IsImage ? GetCropSize(reference.IsModelInput) : null;
                var size = reference.IsImage ? $"{reference.Image.Width} x {reference.Image.Height}" : null;
                reference.IsIgnored = !reference.IsModelInput && !usedReferences.Contains(reference);
                reference.IsCropRequired = cropSize is not null && (reference.Image.Width != cropSize.Width || reference.Image.Height != cropSize.Height);
                reference.CropMessage = reference.IsCropRequired ? string.Format(Default.CropRequired, $"{cropSize.Width} x {cropSize.Height}") : null;
                reference.Info = reference.IsIgnored ? string.Join("  |  ", new[] { size, AppDefault.PromptStudioInputIgnored }.Where(x => x is not null)) : size;
                reference.IsCopyEnabled = reference.IsImage && IsCopyEnabled(reference, languageImages);
            }

            var info = new List<string>();
            if (_imageMaxCount > 0)
                info.Add($"{Default.Image} {languageImages.Count}/{_imageMaxCount}");
            if (_audioMaxCount > 0)
                info.Add($"{Default.Audio} {languageAudios.Count}/{_audioMaxCount}");

            LanguageReferenceInfo = string.Join("  |  ", info);
            ModelReferenceInfo = $"{ModelReferences.Count}/{_modelImageMaxCount}";
            SaveMessage = ModelReferences.Take(_modelImageMaxCount).Any(x => x.IsCropRequired) ? AppDefault.PromptStudioCropRequired : null;
        }


        /// <summary>
        /// Determines whether the image of an input can be added to the other list of inputs: that list has room and does not have the image yet.
        /// </summary>
        /// <param name="reference">The input.</param>
        /// <param name="languageImages">The images the language model is given.</param>
        private bool IsCopyEnabled(PromptReference reference, List<PromptReference> languageImages)
        {
            var references = reference.IsModelInput ? languageImages : [.. ModelReferences];
            var maxCount = reference.IsModelInput ? _imageMaxCount : _modelImageMaxCount;
            return references.Count < maxCount && !references.Any(x => IsSameSource(x.SourceImage, reference.SourceImage));
        }


        /// <summary>
        /// Handles the Drop event of the inputs of the language model, the image and audio files that are dropped are added.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        private async void LanguageReferences_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            await AddDropAsync(e, false);
        }


        /// <summary>
        /// Handles the Drop event of the inputs of the model of the view, the image files that are dropped are added.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        private async void ModelReferences_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            await AddDropAsync(e, true);
        }


        /// <summary>
        /// Adds the files of a drop to a list of inputs.
        /// </summary>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        /// <param name="isModelInput">Whether the list is the inputs of the model of the view.</param>
        private async Task AddDropAsync(DragEventArgs e, bool isModelInput)
        {
            if (_isLanguageBusy || e.Data.GetData(DataFormats.FileDrop) is not string[] filenames)
                return;

            string[] extensions = isModelInput
                ? TensorStack.WPF.Common.ImageFileExtensions
                : [.. TensorStack.WPF.Common.ImageFileExtensions, .. TensorStack.WPF.Common.AudioFileExtensions];
            foreach (var filename in filenames.Where(x => File.Exists(x) && extensions.Contains(Path.GetExtension(x), StringComparer.OrdinalIgnoreCase)))
                await AddFileAsync(filename, isModelInput);
        }


        /// <summary>
        /// The size the images of a list of inputs are needed at.
        /// </summary>
        private sealed record CropSize
        {
            public int Width { get; init; }
            public int Height { get; init; }
        }

        #endregion

        #region Enhance

        /// <summary>
        /// Has the language model enhance the prompt or write variations of it, with the reference images. Without a prompt it describes the images as one.
        /// The results are added to the list and the first is selected.
        /// </summary>
        /// <param name="count">The number of variations, one to enhance the prompt.</param>
        private async Task EnhanceAsync(int count)
        {
            var timestamp = Stopwatch.GetTimestamp();
            var prompt = GetPromptText();
            var images = GetImages();
            var audios = GetAudios();
            _logger.LogInformation("[PromptStudio] [Enhance] Enhancing prompt, Count: {Count}, Mode: {Mode}, ArtStyle: {ArtStyle}, Images: {Images}, Model: {Model}", count, _selectedMode?.Key, GetArtStyle(), images.Count, _selectedLanguageModel?.Name);
            if (!await BeginLanguageAsync())
                return;

            try
            {
                // Original
                if (prompt.Length > 0 && EnhanceResults.All(x => !PromptText.IsSame(x.Prompt, prompt)))
                    EnhanceResults.Add(new PromptCandidate { Label = AppDefault.Original, Prompt = prompt });

                // Language Model, the long prompts of a prompt skill are written one at a time: a reply does not have the room for several
                var artStyle = GetArtStyle();
                var isEdit = _args.View == View.ImageEdit && prompt.Length > 0;
                var label = isEdit ? artStyle ?? AppDefault.PromptStudioEnhance
                    : artStyle is null ? _selectedMode?.Name : $"{_selectedMode?.Name} · {artStyle}";
                var request = prompt.Length > 0 ? prompt : _promptService.GetDescribeRequest();
                var isSequence = count > 1 && _profile?.HasSkills == true;
                var replyCount = isSequence ? 1 : count;
                var options = GetInstructionOptions(artStyle, replyCount, prompt.Length > 0, images.Count > 0) with { IsVariation = isSequence, HasAudio = audios.Count > 0 };
                var instruction = _promptService.GetEnhanceInstruction(options);
                var candidates = new List<PromptCandidate>();
                var previousPrompts = new List<string>();
                for (var i = 0; i < (isSequence ? count : 1); i++)
                {
                    _preview.Clear();
                    LanguagePreview = null;
                    var response = await GenerateAsync(instruction, isSequence ? _promptService.GetVariationRequest(request, previousPrompts) : request, images, audios, GetMaxLength(replyCount), 0.8f);

                    // Result, shown as soon as it is written
                    foreach (var result in GetPrompts(response, replyCount))
                    {
                        previousPrompts.Add(result);
                        var candidate = new PromptCandidate { Label = label, Prompt = result };
                        candidates.Add(candidate);
                        EnhanceResults.Add(candidate);
                        if (candidates.Count == 1)
                            SelectedEnhanceResult = candidate;
                    }
                }

                if (candidates.Count == 0)
                    throw new Exception(AppErrors.PromptEnhanceEmpty);

                _logger.LogInformation("[PromptStudio] [Enhance] Enhancing prompt complete, Results: {Results}, Elapsed: {Elapsed:c}", candidates.Count, Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[PromptStudio] [Enhance] Enhancing prompt cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [Enhance] An exception occurred enhancing the prompt, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await ShowErrorAsync(AppErrors.PromptEnhanceTitle, ex.Message);
            }
            finally
            {
                await EndLanguageAsync();
            }
        }


        /// <summary>
        /// Has the language model make a prompt up, it is added to the list and selected. The prompt is written in the selected art style,
        /// or in a random one when the mode leaves the style open, and is asked to be different from the prompts it made up before.
        /// </summary>
        private async Task RandomAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            var artStyle = GetArtStyle() ?? (_selectedMode?.IsStyleOpen == true ? _promptService.GetRandomArtStyle(Random.Shared) : null);
            _logger.LogInformation("[PromptStudio] [Random] Writing random prompt, Mode: {Mode}, ArtStyle: {ArtStyle}, Model: {Model}", _selectedMode?.Key, artStyle, _selectedLanguageModel?.Name);
            if (!await BeginLanguageAsync())
                return;

            try
            {
                // Language Model
                var previousPrompts = EnhanceResults.Where(x => x.IsRandom).Select(x => x.Prompt).ToList();
                var instruction = _promptService.GetRandomInstruction(GetInstructionOptions(null, 1, false, false));
                var request = _promptService.GetRandomRequest(artStyle, previousPrompts);
                var response = await GenerateAsync(instruction, request, [], [], GetMaxLength(1), 1f);

                // Result
                var results = GetPrompts(response, 1);
                if (results.Count == 0)
                    throw new Exception(AppErrors.PromptEnhanceEmpty);

                var candidate = new PromptCandidate { Label = $"{Default.Random} · {artStyle ?? _selectedMode?.Name}", Prompt = results[0], IsRandom = true };
                EnhanceResults.Add(candidate);
                SelectedEnhanceResult = candidate;
                _logger.LogInformation("[PromptStudio] [Random] Writing random prompt complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[PromptStudio] [Random] Writing random prompt cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [Random] An exception occurred writing the random prompt, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await ShowErrorAsync(AppErrors.PromptEnhanceTitle, ex.Message);
            }
            finally
            {
                await EndLanguageAsync();
            }
        }


        /// <summary>
        /// Clears the list of prompts, the prompt itself is kept.
        /// </summary>
        private Task ClearResultsAsync()
        {
            SelectedEnhanceResult = null;
            EnhanceResults.Clear();
            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the list of prompts can be cleared, it has prompts and the language model is not adding to it.
        /// </summary>
        private bool CanExecuteClearResults()
        {
            return EnhanceResults.Count > 0 && !_isLanguageBusy;
        }


        /// <summary>
        /// Determines whether the language model can be used, there is a model and a device and the model is not busy.
        /// </summary>
        private bool CanExecuteLanguage()
        {
            return !_isLanguageBusy && _selectedLanguageModel is not null && _selectedDevice is not null;
        }


        /// <summary>
        /// Determines whether the prompt can be enhanced, the language model needs a prompt or a reference image to write from.
        /// </summary>
        private bool CanExecuteEnhance()
        {
            return CanExecuteLanguage() && (HasEnhancePrompt() || HasImages());
        }


        /// <summary>
        /// Determines whether there is a reference image the language model reads.
        /// </summary>
        private bool HasImages()
        {
            return _imageMaxCount > 0 && LanguageReferences.Any(x => x.IsImage);
        }


        /// <summary>
        /// Cancels the load of the language model or the reply it is writing.
        /// </summary>
        private async Task CancelLanguageAsync()
        {
            _logger.LogInformation("[PromptStudio] [Cancel] Cancelling the language model...");
            await _promptService.CancelAsync();
        }


        /// <summary>
        /// Closes the dialog and opens the models view, where a language model is installed.
        /// </summary>
        private async Task GetModelAsync()
        {
            await base.CancelAsync();
            await _navigationService.NavigateAsync((int)View.Models, new ModelViewOpenArgs(_args.View, ModelCategoryType.LLM));
        }


        /// <summary>
        /// Has the language model write a reply to a prompt.
        /// </summary>
        /// <param name="instruction">The instruction.</param>
        /// <param name="prompt">The prompt.</param>
        /// <param name="images">The images the model reads with the prompt.</param>
        /// <param name="audios">The audio the model listens to with the prompt.</param>
        /// <param name="maxLength">The most tokens the reply is written with.</param>
        /// <param name="temperature">The temperature the reply is sampled at.</param>
        private Task<string> GenerateAsync(string instruction, string prompt, List<ImageInput> images, List<AudioInputStream> audios, int maxLength, float temperature)
        {
            return _promptService.GenerateAsync(new PromptLanguageRequest
            {
                Model = _selectedLanguageModel,
                Device = _selectedDevice,
                Instruction = instruction,
                Prompt = prompt,
                Images = images,
                Audios = audios,
                MaxLength = maxLength,
                Temperature = temperature
            }, _progressCallback);
        }


        /// <summary>
        /// Starts using the language model, it is not loaded while the diffusion model is loading or generating.
        /// </summary>
        /// <returns><c>true</c> when the language model can be used.</returns>
        private async Task<bool> BeginLanguageAsync()
        {
            if (_diffusionHost.IsExecuting || _diffusionHost.IsLoading)
            {
                _logger.LogInformation("[PromptStudio] [BeginLanguage] The diffusion model is loading or generating, language model not used");
                await DialogService.ShowMessageAsync(AppDefault.ModelBusyTitle, AppDefault.ModelBusyMessage, MessageDialogType.Ok, MessageBoxIconType.Info, MessageBoxStyleType.Info);
                ShowOverlay();
                return false;
            }

            _preview.Clear();
            LanguagePreview = null;
            IsLanguageBusy = true;
            LanguageProgress.Indeterminate(string.Format(AppDefault.PromptStudioLoading, _selectedLanguageModel.Name));
            return true;
        }


        /// <summary>
        /// Stops using the language model, it is released when the dialog was closed while it was writing.
        /// </summary>
        private async Task EndLanguageAsync()
        {
            IsLanguageBusy = false;
            LanguagePreview = null;
            LanguageProgress.Clear();
            ShowOverlay();
            if (!_isClosed)
                return;

            try
            {
                await _promptService.ReleaseAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [EndLanguage] An exception occurred releasing the language model.");
            }
        }


        /// <summary>
        /// Called when progress is received from the language model: the load of the model, and the tokens of the reply as they are written.
        /// </summary>
        /// <param name="progress">The progress.</param>
        private void OnProgress(PipelineProgress progress)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(() => OnProgress(progress), DispatcherPriority.Background);
                return;
            }

            if (!_isLanguageBusy || _isClosed)
                return;

            if (progress.Key == "Generate" && progress.Subkey == "Token")
            {
                _preview.Append(progress.Message);
                LanguagePreview = _preview.ToString();
                LanguageProgress.Indeterminate(string.Format(AppDefault.PromptStudioWriting, progress.Value));
                return;
            }

            var message = progress.Key == "Generate" ? string.Format(AppDefault.PromptStudioWriting, 0) : Globalization.GetProgressMessage(progress);
            if (!string.IsNullOrEmpty(message))
                LanguageProgress.Indeterminate(message);
        }


        /// <summary>
        /// Shows an error, and dims the window again when the error has closed.
        /// </summary>
        /// <param name="title">The title.</param>
        /// <param name="message">The message.</param>
        private async Task ShowErrorAsync(string title, string message)
        {
            await DialogService.ShowErrorAsync(title, message);
            ShowOverlay();
        }


        /// <summary>
        /// Dims the window behind the dialog again, a dialog that closes over this one clears it.
        /// </summary>
        private void ShowOverlay()
        {
            if (!_isClosed && IsVisible && OwnerWindow is not null)
                OwnerWindow.IsDialogVisible = true;
        }

        #endregion

        #region Layout

        /// <summary>
        /// Gets the structured prompt the layout opens with: the one the diffusion model of the view understands,
        /// otherwise the one that was chosen before. A structured prompt the dialog is opened with keeps the structure it is written as.
        /// </summary>
        /// <param name="layout">The structured prompt the dialog was opened with, null when the prompt is not one.</param>
        private PromptStructure GetStructure(PromptLayout layout)
        {
            if (layout is not null && layout.Structure != PromptStructure.None)
                return layout.Structure;
            if (_profile.Structure != PromptStructure.None)
                return _profile.Structure;

            var structure = _promptService.State.Structure;
            return structure == PromptStructure.None ? PromptStructure.Moss : structure;
        }


        /// <summary>
        /// Changes the structured prompt the layout is written as. The layout of one structure is not written as another: a layout that has content
        /// is cleared, after the user has confirmed it. The structure stays as it is when they do not. The question is asked once the selection
        /// that changed the structure has been made, so the selection can be put back.
        /// </summary>
        /// <param name="structure">The structured prompt.</param>
        /// <param name="isRemembered">Whether the structure was chosen by the user, it is then remembered for the models that have none of their own.</param>
        private async Task ChangeStructureAsync(PromptStructure structure, bool isRemembered)
        {
            try
            {
                if (_selectedStructure == structure)
                {
                    if (isRemembered)
                        _promptService.State.Structure = structure;

                    return;
                }

                if (HasLayoutContent())
                {
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
                    var isConfirmed = await DialogService.ShowMessageAsync(AppDefault.PromptStudioStructure, AppDefault.PromptStudioStructureChange, MessageDialogType.YesNo, MessageBoxIconType.Question, MessageBoxStyleType.Info);
                    ShowOverlay();
                    if (!isConfirmed)
                    {
                        StructureComboBox.GetBindingExpression(Selector.SelectedItemProperty)?.UpdateTarget();
                        return;
                    }

                    ClearLayout();
                }

                if (isRemembered)
                    _promptService.State.Structure = structure;

                _selectedStructure = structure;
                NotifyPropertyChanged(nameof(SelectedStructure));
                NotifyPropertyChanged(nameof(IsLayoutBackgroundSupported));
                NotifyPropertyChanged(nameof(IsLayoutStyleSupported));
                UpdateLayoutPrompt();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [ChangeStructure] An exception occurred changing the structure, Structure: {Structure}", structure);
            }
        }


        /// <summary>
        /// Determines whether the layout has content: a description, a background, a style or an element.
        /// </summary>
        private bool HasLayout()
        {
            return LayoutItems.Count > 0 || !string.IsNullOrWhiteSpace(_layoutCaption) || !string.IsNullOrWhiteSpace(_layoutBackground) || !GetLayoutStyle().IsEmpty;
        }


        /// <summary>
        /// Determines whether the layout has content the user would lose: an element, a background, a style,
        /// or a description that is not just the prompt that is enhanced.
        /// </summary>
        private bool HasLayoutContent()
        {
            return LayoutItems.Count > 0 || !string.IsNullOrWhiteSpace(_layoutBackground) || !GetLayoutStyle().IsEmpty
                || (!string.IsNullOrWhiteSpace(_layoutCaption) && !string.Equals(_layoutCaption.Trim(), _prompt?.Trim(), StringComparison.Ordinal));
        }


        /// <summary>
        /// Clears the layout: its description, background, style and elements, and with them the structured prompt.
        /// </summary>
        private void ClearLayout()
        {
            _isUpdating = true;
            try
            {
                RemoveLayoutItems();
                SelectedLayoutItem = null;
                LayoutCaption = string.Empty;
                LayoutBackground = string.Empty;
                LayoutAesthetics = null;
                LayoutLighting = null;
                LayoutMedium = null;
                LayoutStyleDetail = null;
                LayoutPalette = null;
                _layoutCanvasRelation = null;
                _layoutCanvasColors = null;
            }
            finally
            {
                _isUpdating = false;
            }
            UpdateLayoutPrompt();
        }


        /// <summary>
        /// Gets the style of the layout, with what the canvas of a structured prompt that was read says of itself.
        /// </summary>
        private PromptLayoutStyle GetLayoutStyle()
        {
            return new PromptLayoutStyle
            {
                Aesthetics = _layoutAesthetics,
                Lighting = _layoutLighting,
                Medium = _layoutMedium,
                Detail = _layoutStyleDetail,
                Palette = _layoutPalette,
                CanvasRelation = _layoutCanvasRelation,
                CanvasColors = _layoutCanvasColors
            };
        }


        /// <summary>
        /// Handles the BoxDrawn event of the canvas, the box is added as an element and selected.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="BoundingBoxEventArgs"/> instance containing the event data.</param>
        private void LayoutCanvas_BoxDrawn(object sender, BoundingBoxEventArgs e)
        {
            AddLayoutItem(e.Bounds);
        }


        /// <summary>
        /// Adds an element with a box in the middle of the canvas, each a little further down so the boxes do not hide each other.
        /// </summary>
        private Task AddLayoutItemAsync()
        {
            var offset = LayoutItems.Count % 5 * 0.04;
            AddLayoutItem(new Rect(0.3 + offset, 0.3 + offset, 0.3, 0.3));
            return Task.CompletedTask;
        }


        /// <summary>
        /// Adds an element with a box and selects it, its description is ready to be typed.
        /// </summary>
        /// <param name="bounds">The bounds of the box as fractions of the canvas.</param>
        private void AddLayoutItem(Rect bounds)
        {
            var item = new PromptLayoutItem();
            item.SetBounds(bounds);
            LayoutItems.Add(item);
            SelectedLayoutItem = item;
            _ = Dispatcher.InvokeAsync(() => LayoutItemCaptionTextBox.Focus(), DispatcherPriority.Input);
        }


        /// <summary>
        /// Handles the CollectionChanged event of the elements, the changes of the new elements are followed.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="NotifyCollectionChangedEventArgs"/> instance containing the event data.</param>
        private void LayoutItems_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems is not null)
            {
                foreach (PromptLayoutItem item in e.OldItems)
                    item.PropertyChanged -= LayoutItem_PropertyChanged;
            }
            if (e.NewItems is not null)
            {
                foreach (PromptLayoutItem item in e.NewItems)
                    item.PropertyChanged += LayoutItem_PropertyChanged;
            }
            UpdateLayoutPrompt();
        }


        /// <summary>
        /// Handles the PropertyChanged event of an element, the structured prompt is written again when the element changes.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="PropertyChangedEventArgs"/> instance containing the event data.</param>
        private void LayoutItem_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(PromptLayoutItem.Label) or nameof(PromptLayoutItem.Brush) or nameof(PromptLayoutItem.Index) or nameof(PromptLayoutItem.IsText))
                return;

            UpdateLayoutPrompt();
        }


        /// <summary>
        /// Sets the layout to a structured prompt. The structured prompt the dialog is opened with replaces the layout.
        /// One the language model planned replaces the elements, the description when it has one and the background when it has one
        /// and the structure writes a background: it has no style, the style is kept.
        /// </summary>
        /// <param name="layout">The structured prompt.</param>
        /// <param name="isPlanned">Whether the language model planned the structured prompt, the layout is then written again.</param>
        private void SetLayout(PromptLayout layout, bool isPlanned)
        {
            _isUpdating = true;
            try
            {
                if (!isPlanned || !string.IsNullOrWhiteSpace(layout.Caption))
                    LayoutCaption = layout.Caption?.Trim() ?? string.Empty;
                if (!isPlanned || (IsLayoutBackgroundSupported && !string.IsNullOrWhiteSpace(layout.Background)))
                    LayoutBackground = layout.Background?.Trim() ?? string.Empty;
                if (!isPlanned)
                {
                    LayoutAesthetics = layout.Style?.Aesthetics;
                    LayoutLighting = layout.Style?.Lighting;
                    LayoutMedium = layout.Style?.Medium;
                    LayoutStyleDetail = layout.Style?.Detail;
                    LayoutPalette = layout.Style?.Palette;
                    _layoutCanvasRelation = layout.Style?.CanvasRelation;
                    _layoutCanvasColors = layout.Style?.CanvasColors;
                }

                RemoveLayoutItems();
                foreach (var item in layout.Items)
                    LayoutItems.Add(item);

                SelectedLayoutItem = LayoutItems.FirstOrDefault();
            }
            finally
            {
                _isUpdating = false;
            }

            if (isPlanned)
                UpdateLayoutPrompt();
        }


        /// <summary>
        /// Writes the structured prompt of the layout, the elements are numbered in their order. A layout that describes nothing has no prompt.
        /// </summary>
        private void UpdateLayoutPrompt()
        {
            if (_isUpdating)
                return;

            for (var i = 0; i < LayoutItems.Count; i++)
                LayoutItems[i].Index = i + 1;

            var style = GetLayoutStyle();
            var isEmpty = LayoutItems.All(x => x.IsEmpty) && string.IsNullOrWhiteSpace(_layoutCaption) && string.IsNullOrWhiteSpace(_layoutBackground) && style.IsEmpty;
            SetPrompt(PromptStudioTab.Layout, isEmpty ? string.Empty : PromptLayout.Compile(_selectedStructure, _layoutCaption, _layoutBackground, style, LayoutItems, _width, _height));
        }


        /// <summary>
        /// Removes every element, one at a time so its changes are no longer followed.
        /// </summary>
        private void RemoveLayoutItems()
        {
            for (var i = LayoutItems.Count - 1; i >= 0; i--)
                LayoutItems.RemoveAt(i);
        }


        /// <summary>
        /// Removes the selected element.
        /// </summary>
        private Task RemoveLayoutItemAsync()
        {
            var index = LayoutItems.IndexOf(_selectedLayoutItem);
            if (index < 0)
                return Task.CompletedTask;

            LayoutItems.RemoveAt(index);
            SelectedLayoutItem = LayoutItems.Count == 0 ? null : LayoutItems[Math.Min(index, LayoutItems.Count - 1)];
            return Task.CompletedTask;
        }


        /// <summary>
        /// Removes every element.
        /// </summary>
        private Task ClearLayoutAsync()
        {
            _isUpdating = true;
            try
            {
                RemoveLayoutItems();
                SelectedLayoutItem = null;
            }
            finally
            {
                _isUpdating = false;
            }
            UpdateLayoutPrompt();
            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the layout can be planned, the language model needs a description or a prompt to plan from.
        /// </summary>
        private bool CanExecuteLayout()
        {
            return CanExecuteLanguage() && (HasEnhancePrompt() || !string.IsNullOrWhiteSpace(_layoutCaption));
        }


        /// <summary>
        /// Has the language model plan the layout of the description: the elements of the image and the boxes they are placed in.
        /// </summary>
        private async Task GenerateLayoutAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            var prompt = string.IsNullOrWhiteSpace(_layoutCaption) ? GetPromptText() : _layoutCaption.Trim();
            _logger.LogInformation("[PromptStudio] [GenerateLayout] Planning layout, Structure: {Structure}, Size: {Width}x{Height}, Model: {Model}", _selectedStructure, _width, _height, _selectedLanguageModel?.Name);
            if (!await BeginLanguageAsync())
                return;

            try
            {
                // Language Model
                var response = await GenerateAsync(_promptService.GetLayoutInstruction(_width, _height), prompt, [], [], LayoutMaxLength, 0.5f);

                // Result
                if (!PromptLayout.TryParse(PromptText.Strip(response), _width, _height, out var layout) || layout.Items.Count == 0)
                    throw new Exception(AppErrors.PromptLayoutEmpty);

                SetLayout(layout, true);
                _logger.LogInformation("[PromptStudio] [GenerateLayout] Planning layout complete, Elements: {Elements}, Elapsed: {Elapsed:c}", layout.Items.Count, Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[PromptStudio] [GenerateLayout] Planning layout cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PromptStudio] [GenerateLayout] An exception occurred planning the layout, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await ShowErrorAsync(AppErrors.PromptLayoutTitle, ex.Message);
            }
            finally
            {
                await EndLanguageAsync();
            }
        }

        #endregion

        #region History

        /// <summary>
        /// Loads the prompts of the images and videos in the history, the newest first and every prompt once.
        /// </summary>
        private void LoadHistory()
        {
            var prompts = _historyService.HistoryCollection
                .OfType<DiffusionHistory>()
                .Where(x => (x.MediaType == MediaType.Image || x.MediaType == MediaType.Video) && !string.IsNullOrWhiteSpace(x.Options?.Prompt))
                .OrderByDescending(x => x.Timestamp)
                .Select(x => new PromptCandidate { Label = x.Model, Prompt = x.Options.Prompt.Trim() })
                .DistinctBy(x => x.Prompt)
                .Take(HistoryLimit)
                .ToList();

            HistoryPrompts = new ListCollectionView(prompts)
            {
                Filter = x => string.IsNullOrWhiteSpace(_historyFilter)
                    || (x is PromptCandidate candidate && candidate.Prompt.Contains(_historyFilter.Trim(), StringComparison.CurrentCultureIgnoreCase))
            };
        }

        #endregion


        /// <summary>
        /// Passes the progress of the language model to the dialog as it is reported, on the thread it is reported on.
        /// </summary>
        private sealed class ProgressCallback : IProgress<PipelineProgress>
        {
            private readonly Action<PipelineProgress> _callback;

            /// <summary>
            /// Initializes a new instance of the <see cref="ProgressCallback"/> class.
            /// </summary>
            /// <param name="callback">The callback.</param>
            public ProgressCallback(Action<PipelineProgress> callback)
            {
                _callback = callback;
            }


            /// <summary>
            /// Reports the progress.
            /// </summary>
            /// <param name="value">The progress.</param>
            public void Report(PipelineProgress value)
            {
                _callback(value);
            }
        }
    }
}
