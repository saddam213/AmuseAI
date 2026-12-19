using Amuse.App.Common;
using Amuse.App.Dialogs;
using Amuse.App.Services;
using Amuse.App.Views;
using Amuse.Common;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using TensorStack.Common;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Services;

namespace Amuse.App.Controls
{
    /// <summary>
    /// Interaction logic for DiffusionModelControl.xaml
    /// </summary>
    public partial class DiffusionModelControl : BaseControl
    {
        private ListCollectionView _deviceCollectionView;
        private ListCollectionView _modelCollectionView;
        private ListCollectionView _controlNetCollectionView;
        private ListCollectionView _extractCollectionView;
        private ListCollectionView _loraCollectionView;
        private ListCollectionView _upscaleCollectionView;

        private ProcessType _processType;
        private DeviceModel _selectedDevice;
        private DiffusionModel _selectedModel;
        private ControlNetModel _selectedControlNet;
        private ExtractModel _selectedExtractor;
        private UpscaleModel _selectedUpscaler;
        private MemoryProfileModel _selectedMemoryMode;
        private ExecutionOptionsModel _selectedExecutionOptions;

        private bool _isControlNetSupported;
        private bool _isControlNetEnabled;
        private bool _isUpscalerSupported;
        private bool _isUpscalerEnabled;
        private bool _isLoraSupported;
        private bool _isLoraEnabled;
        private bool _isExtractorSupported;
        private bool _isExtractorEnabled;
        private bool _isLoraAvailable = true;

        private DeviceModel _currentDevice;
        private DiffusionModel _currentModel;
        private ControlNetModel _currentControlNet;
        private ExtractModel _currentExtractor;
        private LoraAdapterModel[] _currentLora;
        private UpscaleModel _currentUpscaler;
        private MemoryMode _currentMemoryMode;
        private ExecutionOptionsModel _currentExecutionOptions;
        private DiffusionCheckpointModel _selectedCheckpoint;
        private List<DiffusionCheckpointModel> _checkpointCollection;
        private DataType? _currentCheckpointType;

        private bool _currentControlNetEnabled;
        private bool _currentUpscalerEnabled;
        private bool _currentLoraEnabled;
        private bool _currentExtractorEnabled;


        /// <summary>
        /// Initializes a new instance of the <see cref="DiffusionModelControl"/> class.
        /// </summary>
        public DiffusionModelControl()
        {
            MemoryModes =
            [
                new MemoryProfileModel{ MemoryMode = MemoryMode.Auto },
                new MemoryProfileModel{ MemoryMode = MemoryMode.Balanced },
                new MemoryProfileModel{ MemoryMode = MemoryMode.Low },
                new MemoryProfileModel{ MemoryMode = MemoryMode.Medium },
                new MemoryProfileModel{ MemoryMode = MemoryMode.High }
            ];
            LoadCommand = new AsyncRelayCommand(LoadAsync, CanLoad);
            UnloadCommand = new AsyncRelayCommand(UnloadAsync, CanUnload);
            InstallCommand = new AsyncRelayCommand<string>(OnInstall);
            DownloadCommand = new AsyncRelayCommand<string>(OnDownload);
            SettingsCommand = new AsyncRelayCommand<string>(OnSettings);
            ExecutionOptionsCommand = new AsyncRelayCommand(ExecutionOptionsAsync, CanExecutionOptions);
            LoraAdapters = new ObservableCollection<LoraAdapterModel>();
            LoraAdapters.CollectionChanged += (s, e) => ValidateSelection();
            InitializeComponent();
        }

        public static readonly DependencyProperty SettingsProperty = DependencyProperty.Register(nameof(Settings), typeof(Settings), typeof(DiffusionModelControl), new PropertyMetadata<DiffusionModelControl>((c) => c.OnSettingsChanged()));
        public static readonly DependencyProperty IsPipelineLoadedProperty = DependencyProperty.Register(nameof(IsPipelineLoaded), typeof(bool), typeof(DiffusionModelControl), new PropertyMetadata<DiffusionModelControl>((c) => c.OnIsPipelineLoadedChanged()));
        public static readonly DependencyProperty IsSelectionValidProperty = DependencyProperty.Register(nameof(IsSelectionValid), typeof(bool), typeof(DiffusionModelControl));
        public static readonly DependencyProperty DownloadServiceProperty = DependencyProperty.Register(nameof(DownloadService), typeof(IModelDownloadService), typeof(DiffusionModelControl));
        public static readonly DependencyProperty NavigationServiceProperty = DependencyProperty.Register(nameof(NavigationService), typeof(NavigationService), typeof(DiffusionModelControl));

        public event EventHandler<PipelineModel> SelectionChanged;
        public View ViewType { get; set; }
        public AsyncRelayCommand LoadCommand { get; }
        public AsyncRelayCommand UnloadCommand { get; }
        public AsyncRelayCommand<string> InstallCommand { get; }
        public AsyncRelayCommand<string> DownloadCommand { get; }
        public AsyncRelayCommand<string> SettingsCommand { get; }
        public AsyncRelayCommand ExecutionOptionsCommand { get; }
        public MemoryProfileModel[] MemoryModes { get; }
        public ObservableCollection<LoraAdapterModel> LoraAdapters { get; set; }

        public Settings Settings
        {
            get { return (Settings)GetValue(SettingsProperty); }
            set { SetValue(SettingsProperty, value); }
        }

        public bool IsPipelineLoaded
        {
            get { return (bool)GetValue(IsPipelineLoadedProperty); }
            set { SetValue(IsPipelineLoadedProperty, value); }
        }

        public bool IsSelectionValid
        {
            get { return (bool)GetValue(IsSelectionValidProperty); }
            set { SetValue(IsSelectionValidProperty, value); }
        }

        public IModelDownloadService DownloadService
        {
            get { return (IModelDownloadService)GetValue(DownloadServiceProperty); }
            set { SetValue(DownloadServiceProperty, value); }
        }

        public NavigationService NavigationService
        {
            get { return (NavigationService)GetValue(NavigationServiceProperty); }
            set { SetValue(NavigationServiceProperty, value); }
        }

        public ProcessType ProcessType
        {
            get { return _processType; }
            set { SetProperty(ref _processType, value); }
        }

        public DeviceModel SelectedDevice
        {
            get { return _selectedDevice; }
            set { SetProperty(ref _selectedDevice, value); ValidateSelection(); }
        }

        public DiffusionModel SelectedModel
        {
            get { return _selectedModel; }
            set { SetProperty(ref _selectedModel, value); NotifyPropertyChanged(nameof(IsControlNetAvailable)); ValidateSelection(); }
        }

        public ControlNetModel SelectedControlNet
        {
            get { return _selectedControlNet; }
            set { SetProperty(ref _selectedControlNet, value); ValidateSelection(); }
        }

        public ExtractModel SelectedExtractor
        {
            get { return _selectedExtractor; }
            set { SetProperty(ref _selectedExtractor, value); ValidateSelection(); }
        }

        public UpscaleModel SelectedUpscaler
        {
            get { return _selectedUpscaler; }
            set { SetProperty(ref _selectedUpscaler, value); ValidateSelection(); }
        }

        public MemoryProfileModel SelectedMemoryMode
        {
            get { return _selectedMemoryMode; }
            set { SetProperty(ref _selectedMemoryMode, value); ValidateSelection(); }
        }

        public List<DiffusionCheckpointModel> CheckpointCollection
        {
            get { return _checkpointCollection; }
            set { SetProperty(ref _checkpointCollection, value); }
        }

        public DiffusionCheckpointModel SelectedCheckpoint
        {
            get { return _selectedCheckpoint; }
            set
            {
                SetProperty(ref _selectedCheckpoint, value);
                RefreshMemoryProfile();
                ValidateSelection();
            }
        }

        public ExecutionOptionsModel SelectedExecutionOptions
        {
            get { return _selectedExecutionOptions; }
            set { SetProperty(ref _selectedExecutionOptions, value); ValidateSelection(); }
        }

        public ListCollectionView DeviceCollectionView
        {
            get { return _deviceCollectionView; }
            set { SetProperty(ref _deviceCollectionView, value); }
        }

        public ListCollectionView ModelCollectionView
        {
            get { return _modelCollectionView; }
            set { SetProperty(ref _modelCollectionView, value); }
        }

        public ListCollectionView ControlNetCollectionView
        {
            get { return _controlNetCollectionView; }
            set { SetProperty(ref _controlNetCollectionView, value); }
        }

        public ListCollectionView ExtractCollectionView
        {
            get { return _extractCollectionView; }
            set { SetProperty(ref _extractCollectionView, value); }
        }

        public ListCollectionView LoraCollectionView
        {
            get { return _loraCollectionView; }
            set { SetProperty(ref _loraCollectionView, value); }
        }

        public ListCollectionView UpscaleCollectionView
        {
            get { return _upscaleCollectionView; }
            set { SetProperty(ref _upscaleCollectionView, value); }
        }

        public bool IsControlNetSupported
        {
            get { return _isControlNetSupported; }
            set { SetProperty(ref _isControlNetSupported, value); NotifyPropertyChanged(nameof(IsControlNetAvailable)); }
        }

        public bool IsControlNetAvailable
        {
            get { return _isControlNetSupported && _selectedModel?.ProcessTypes.Contains(ProcessType.ImageControlNet) == true; }
        }

        public bool IsControlNetEnabled
        {
            get { return _isControlNetEnabled; }
            set { SetProperty(ref _isControlNetEnabled, value); ValidateSelection(); }
        }

        public bool IsExtractorSupported
        {
            get { return _isExtractorSupported; }
            set { SetProperty(ref _isExtractorSupported, value); }
        }

        public bool IsExtractorEnabled
        {
            get { return _isExtractorEnabled; }
            set { SetProperty(ref _isExtractorEnabled, value); ValidateSelection(); }
        }

        public bool IsUpscalerSupported
        {
            get { return _isUpscalerSupported; }
            set { SetProperty(ref _isUpscalerSupported, value); }
        }

        public bool IsUpscalerEnabled
        {
            get { return _isUpscalerEnabled; }
            set { SetProperty(ref _isUpscalerEnabled, value); ValidateSelection(); }
        }

        public bool IsLoraSupported
        {
            get { return _isLoraSupported; }
            set { SetProperty(ref _isLoraSupported, value); }
        }

        public bool IsLoraEnabled
        {
            get { return _isLoraEnabled; }
            set { SetProperty(ref _isLoraEnabled, value); SetDefaultLora(); ValidateSelection(); }
        }

        public bool IsLoraAvailable
        {
            get { return _isLoraAvailable; }
            set { SetProperty(ref _isLoraAvailable, value); }
        }


        /// <summary>
        /// Loads the selection.
        /// </summary>
        private async Task LoadAsync()
        {
            await LoadSelectionAsync();
        }


        /// <summary>
        /// Loads the selection: prepares the models, which can ask the user to download them, and raises the selection as the pipeline to load.
        /// </summary>
        /// <returns><c>true</c> if the selection was raised, <c>false</c> if the user cancelled.</returns>
        public async Task<bool> LoadSelectionAsync()
        {
            var isReady = await DownloadService.PrepareLoadAsync(_selectedModel, _selectedCheckpoint?.Type, GetPipelineModels());
            RefreshCheckpointSelection();
            if (!isReady)
                return false;

            _currentDevice = SelectedDevice;
            _currentModel = SelectedModel;
            _currentCheckpointType = _currentModel.Checkpoint?.Type;
            _currentControlNet = SelectedControlNet;
            _currentExtractor = SelectedExtractor;
            _currentLora = _isLoraEnabled ? [.. LoraAdapters] : default;
            _currentUpscaler = SelectedUpscaler;
            _currentMemoryMode = SelectedMemoryMode.MemoryMode;
            _currentExecutionOptions = SelectedExecutionOptions;

            _currentControlNetEnabled = _isControlNetEnabled;
            _currentExtractorEnabled = _isExtractorEnabled;
            _currentUpscalerEnabled = _isUpscalerEnabled;
            _currentLoraEnabled = _isLoraEnabled;

            var pipeline = new PipelineModel
            {
                Device = _currentDevice,
                DiffusionModel = _currentModel,
                CheckpointType = _currentCheckpointType,
                ControlNetModel = _isControlNetEnabled ? _currentControlNet : default,
                ExtractModel = _currentExtractorEnabled ? _currentExtractor : default,
                UpscaleModel = _currentUpscalerEnabled ? _currentUpscaler : default,
                LoraAdapterModel = _currentLoraEnabled ? _currentLora : default,
                MemoryMode = _currentMemoryMode,
                ExecutionOptions = _currentExecutionOptions,
                ProcessType = GetProcessType(),
                ViewType = ViewType
            };

            SelectionChanged?.Invoke(this, pipeline);
            ValidateSelection();
            return true;
        }


        private bool CanLoad()
        {
            return _selectedDevice != null && _selectedModel != null && !IsSelectionValid;
        }


        private Task UnloadAsync()
        {
            _currentModel = default;
            _currentCheckpointType = default;

            IsSelectionValid = false;
            LoraAdapters.Clear();

            IsExtractorEnabled = false;
            IsLoraEnabled = false;
            IsUpscalerEnabled = false;

            _currentControlNet = default;
            _currentExtractor = default;
            _currentLora = default;
            _currentUpscaler = default;

            _currentControlNetEnabled = false;
            _currentExtractorEnabled = false;
            _currentLoraEnabled = false;
            _currentUpscalerEnabled = false;
            _currentExecutionOptions = default;

            var pipeline = new PipelineModel
            {
                Device = _selectedDevice,
                MemoryMode = _selectedMemoryMode.MemoryMode,
                ProcessType = _processType,
                ViewType = ViewType
            };

            SelectionChanged?.Invoke(this, pipeline);
            Model_SelectionChanged(default, default);

            ValidateSelection();
            return Task.CompletedTask;
        }


        private bool CanUnload()
        {
            return _currentModel is not null
                || _currentControlNet is not null
                || _currentExtractor is not null
                || _currentLora is not null
                || _currentUpscaler is not null;
        }


        private async Task ExecutionOptionsAsync()
        {
            var dialog = DialogService.GetDialog<ExecutionOptionsDialog>();
            if (await dialog.ShowDialogAsync(_selectedModel.Backend, _selectedExecutionOptions))
            {
                SelectedExecutionOptions = dialog.ExecutionOptions;
            }
        }


        private bool CanExecutionOptions()
        {
            return _selectedModel != null;
        }


        private Task OnIsPipelineLoadedChanged()
        {
            ValidateSelection();
            return Task.CompletedTask;
        }


        private void ValidateSelection()
        {
            var isLoraValid = !IsLoraEnabled || LoraCollectionView?.IsEmpty == false;
            var isExtractValid = !IsExtractorEnabled || ExtractCollectionView?.IsEmpty == false;
            var isUpscaleValid = !IsUpscalerEnabled || UpscaleCollectionView?.IsEmpty == false;
            var isControlNetValid = !IsControlNetEnabled || ControlNetCollectionView?.IsEmpty == false;
            var isModelValid = ModelCollectionView?.IsEmpty == false;
            var isCurrentValid = !HasCurrentChanged();
            IsSelectionValid = isCurrentValid && isLoraValid && isExtractValid && isUpscaleValid && isControlNetValid && isModelValid && IsPipelineLoaded;
            LoadCommand.RaiseCanExecuteChanged();
        }


        private bool HasCurrentChanged()
        {
            return _currentDevice != SelectedDevice
                || _currentModel != SelectedModel
                || _currentCheckpointType != SelectedCheckpoint?.Type
                || _currentControlNet != SelectedControlNet
                || _currentControlNetEnabled != _isControlNetEnabled
                || _currentExtractor != SelectedExtractor
                || _currentExtractorEnabled != _isExtractorEnabled
                || _currentLoraEnabled != _isLoraEnabled
                || HasLoraChanged()
                || _currentUpscaler != SelectedUpscaler
                || _currentUpscalerEnabled != _isUpscalerEnabled
                || _currentMemoryMode != SelectedMemoryMode?.MemoryMode
                || _currentExecutionOptions != SelectedExecutionOptions;
        }


        private Task OnSettingsChanged()
        {
            // Devices
            DeviceCollectionView = new ListCollectionView(Settings.Devices);
            DeviceCollectionView.Filter = (obj) =>
            {
                if (obj is not DeviceModel device)
                    return false;

                if (!Settings.Vendors.Contains(device.Vendor))
                    return false;

                return device.Type == DeviceType.GPU || Settings.DiffusionModels.Any(x => IsViewModel(x) && Settings.IsCompatible(x, device));
            };

            // Base Models
            ModelCollectionView = new ListCollectionView(Settings.DiffusionModels);
            ModelCollectionView.IsLiveSorting = true;
            ModelCollectionView.IsLiveFiltering = true;
            ModelCollectionView.SortDescriptions.Add(new SortDescription(nameof(DiffusionModel.Status), ListSortDirection.Descending));
            ModelCollectionView.SortDescriptions.Add(new SortDescription(nameof(DiffusionModel.Name), ListSortDirection.Ascending));
            ModelCollectionView.Filter = (obj) =>
            {
                if (obj is not DiffusionModel viewModel)
                    return false;

                if (Settings.IsInstalledModelsOnly && viewModel.Status == ModelStatusType.Available)
                    return false;

                if (!Settings.IsCompatible(viewModel, _selectedDevice))
                    return false;

                return IsViewModel(viewModel);
            };

            // Lora Models
            LoraCollectionView = new ListCollectionView(Settings.LoraAdapterModels);
            LoraCollectionView.IsLiveSorting = true;
            LoraCollectionView.IsLiveFiltering = true;
            LoraCollectionView.SortDescriptions.Add(new SortDescription(nameof(LoraAdapterModel.Status), ListSortDirection.Descending));
            LoraCollectionView.SortDescriptions.Add(new SortDescription(nameof(LoraAdapterModel.Name), ListSortDirection.Ascending));
            LoraCollectionView.Filter = (obj) =>
            {
                if (obj is not LoraAdapterModel viewModel)
                    return false;

                if (Settings.IsInstalledModelsOnly && viewModel.Status == ModelStatusType.Available)
                    return false;

                if (_selectedModel is null)
                    return false;

                if (_selectedModel.Pipeline != viewModel.Pipeline || !_selectedModel.Backend.IsLoraSupported())
                    return false;

                if (!viewModel.ViewFilter.IsNullOrEmpty() && !viewModel.ViewFilter.Contains(ViewType))
                    return false;

                return true;
            };

            // ControlNet Models
            ControlNetCollectionView = new ListCollectionView(Settings.ControlNetModels);
            ControlNetCollectionView.IsLiveSorting = true;
            ControlNetCollectionView.IsLiveFiltering = true;
            ControlNetCollectionView.SortDescriptions.Add(new SortDescription(nameof(ControlNetModel.Status), ListSortDirection.Descending));
            ControlNetCollectionView.SortDescriptions.Add(new SortDescription(nameof(ControlNetModel.Name), ListSortDirection.Ascending));
            ControlNetCollectionView.Filter = (obj) =>
            {
                if (obj is not ControlNetModel viewModel)
                    return false;

                if (Settings.IsInstalledModelsOnly && viewModel.Status == ModelStatusType.Available)
                    return false;

                if (_selectedModel is null)
                    return false;

                if (_selectedModel.Pipeline != viewModel.Pipeline)
                {
                    // LatentConsistency share same controlnets as StableDiffusion
                    if (!(_selectedModel.Pipeline == PipelineType.LatentConsistencyPipeline && viewModel.Pipeline == PipelineType.StableDiffusionPipeline))
                        return false;
                }

                if (!viewModel.ViewFilter.IsNullOrEmpty() && !viewModel.ViewFilter.Contains(ViewType))
                    return false;

                return true;
            };

            // Extractor Models
            ExtractCollectionView = new ListCollectionView(Settings.ExtractModels);
            ExtractCollectionView.IsLiveSorting = true;
            ExtractCollectionView.IsLiveFiltering = true;
            ExtractCollectionView.SortDescriptions.Add(new SortDescription(nameof(ExtractModel.Status), ListSortDirection.Descending));
            ExtractCollectionView.SortDescriptions.Add(new SortDescription(nameof(ExtractModel.Name), ListSortDirection.Ascending));
            ExtractCollectionView.Filter = (obj) =>
            {
                if (obj is not ExtractModel viewModel)
                    return false;

                if (Settings.IsInstalledModelsOnly && viewModel.Status == ModelStatusType.Available)
                    return false;

                if (_selectedModel is null)
                    return false;

                if (viewModel.Type == ExtractorType.Segment)
                    return false;

                if (!viewModel.ViewFilter.IsNullOrEmpty() && !viewModel.ViewFilter.Contains(ViewType))
                    return false;

                return true;
            };

            //Upscale models
            UpscaleCollectionView = new ListCollectionView(Settings.UpscaleModels);
            UpscaleCollectionView.IsLiveSorting = true;
            UpscaleCollectionView.IsLiveFiltering = true;
            UpscaleCollectionView.SortDescriptions.Add(new SortDescription(nameof(UpscaleModel.Status), ListSortDirection.Descending));
            UpscaleCollectionView.SortDescriptions.Add(new SortDescription(nameof(UpscaleModel.Name), ListSortDirection.Ascending));
            UpscaleCollectionView.Filter = (obj) =>
            {
                if (obj is not UpscaleModel viewModel)
                    return false;

                if (Settings.IsInstalledModelsOnly && viewModel.Status == ModelStatusType.Available)
                    return false;

                if (_selectedModel is null)
                    return false;

                if (!viewModel.ViewFilter.IsNullOrEmpty() && !viewModel.ViewFilter.Contains(ViewType))
                    return false;

                return true;
            };

            SelectedDevice = Settings.GetDefaultDevice();
            Device_SelectionChanged(default, default);

            Settings.PropertyChanged += (s, p) =>
            {
                if (p.PropertyName == nameof(Settings.Vendors))
                {
                    DeviceCollectionView.Refresh();
                    SelectedDevice = Settings.GetDefaultDevice();
                }
                else if (p.PropertyName == nameof(Settings.IsInstalledModelsOnly))
                {
                    Device_SelectionChanged(default, default);
                    Model_SelectionChanged(default, default);
                }
            };

            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the model is listed in the view, it has the process type and the view passes its view filter.
        /// </summary>
        /// <param name="model">The model.</param>
        private bool IsViewModel(DiffusionModel model)
        {
            if (!model.ProcessTypes.Contains(_processType))
                return false;

            return model.ViewFilter.IsNullOrEmpty() || model.ViewFilter.Contains(ViewType);
        }


        private void Device_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (IsLoraEnabled && !IsLoraSupported)
                IsLoraEnabled = false;

            if (ModelCollectionView is not null)
            {
                ModelCollectionView.Refresh();
                SelectedModel = ModelCollectionView.Cast<DiffusionModel>().FirstOrDefault(x => x == _currentModel)
                             ?? ModelCollectionView.Cast<DiffusionModel>().FirstOrDefault(x => x.IsDefault && x.Status == ModelStatusType.Installed && x.ProcessTypes.Contains(_processType))
                             ?? ModelCollectionView.Cast<DiffusionModel>().FirstOrDefault(x => x.Status == ModelStatusType.Installed)
                             ?? ModelCollectionView.Cast<DiffusionModel>().FirstOrDefault(x => x.IsDefault && x.ProcessTypes.Contains(_processType))
                             ?? ModelCollectionView.Cast<DiffusionModel>().FirstOrDefault();
            }

            if (ExtractCollectionView is not null)
            {
                ExtractCollectionView.Refresh();
                SelectedExtractor = ExtractCollectionView.Cast<ExtractModel>().FirstOrDefault(x => x == _currentExtractor)
                                 ?? ExtractCollectionView.Cast<ExtractModel>().FirstOrDefault();
            }

            if (UpscaleCollectionView is not null)
            {
                UpscaleCollectionView.Refresh();
                SelectedUpscaler = UpscaleCollectionView.Cast<UpscaleModel>().FirstOrDefault(x => x == _currentUpscaler)
                                ?? UpscaleCollectionView.Cast<UpscaleModel>().FirstOrDefault();
            }

            RefreshMemoryProfile();
        }


        private void Model_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (LoraCollectionView is not null)
            {
                SetDefaultLora();
            }

            if (IsControlNetEnabled && !IsControlNetAvailable)
                IsControlNetEnabled = false;

            if (ControlNetCollectionView is not null)
            {
                ControlNetCollectionView.Refresh();
                SelectedControlNet = ControlNetCollectionView.Cast<ControlNetModel>().FirstOrDefault(x => x == _currentControlNet)
                                  ?? ControlNetCollectionView.Cast<ControlNetModel>().FirstOrDefault();
            }

            RefreshCheckpointSelection();
            RefreshMemoryProfile();
            if (_selectedModel is null)
                return;

            IsLoraSupported = IsLoraAvailable && _selectedModel.Backend.IsLoraSupported();
            SelectedMemoryMode = _selectedModel.UserMemoryMode is null
                ? MemoryModes.FirstOrDefault(x => x.MemoryMode == MemoryMode.Auto)
                : MemoryModes.FirstOrDefault(x => x.MemoryMode == _selectedModel.UserMemoryMode.Value);
            SelectedExecutionOptions = _selectedModel.UserExecutionOptions ?? new ExecutionOptionsModel();
        }


        private void SetDefaultLora()
        {
            LoraAdapters.Clear();
            LoraCollectionView.Refresh();
            var filteredLora = LoraCollectionView.Cast<LoraAdapterModel>();
            if (!_currentLora.IsNullOrEmpty() && _currentLora.Any(x => filteredLora.Contains(x)))
            {
                foreach (var lora in _currentLora)
                {
                    LoraAdapters.Add(lora);
                }
            }
            else
            {
                var defaultLora = filteredLora.FirstOrDefault();
                if (defaultLora is not null)
                    LoraAdapters.Add(defaultLora);
            }
        }


        private void Memory_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            RefreshMemoryProfile();
        }


        /// <summary>
        /// Refreshes the checkpoint sets and the selected set from the selected model.
        /// </summary>
        private void RefreshCheckpointSelection()
        {
            CheckpointCollection = _selectedModel?.Checkpoints;
            SelectedCheckpoint = _selectedModel?.Checkpoint;
        }


        /// <summary>
        /// Refreshes the backend descriptions and the mode Auto resolves to for the selected model and device.
        /// </summary>
        private void RefreshMemoryProfile()
        {
            foreach (var memoryMode in MemoryModes)
                memoryMode.Description = memoryMode.MemoryMode.GetDescription(_selectedModel?.Backend);

            if (_selectedDevice is null || _selectedModel is null)
                return;

            MemoryModes[0].DetectedMode = Extensions.ResolveMemoryMode(_selectedCheckpoint?.MemorySize ?? _selectedModel.MemorySize, _selectedDevice.MemoryGB);
        }


        public bool HasLoraChanged()
        {
            if (!_isLoraSupported || !_isLoraEnabled)
                return false;

            return _currentLora.HasChanged(LoraAdapters);
        }


        public void SetPipeline(PipelineModel pipeline)
        {
            RefreshSelection();
            if (pipeline == null)
                return;

            if (!ModelCollectionView.Contains(pipeline.DiffusionModel))
                return;

            SelectedDevice = pipeline.Device;
            SelectedModel = pipeline.DiffusionModel;
            RefreshCheckpointSelection();

            SelectedMemoryMode = MemoryModes.FirstOrDefault(x => x.MemoryMode == pipeline.MemoryMode);
            SelectedExecutionOptions = _selectedModel?.UserExecutionOptions ?? new ExecutionOptionsModel();

            if (IsUpscalerSupported)
            {
                IsUpscalerEnabled = pipeline.UpscaleModel is not null;
                if (pipeline.UpscaleModel is not null)
                    SelectedUpscaler = pipeline.UpscaleModel;
            }

            if (IsExtractorSupported)
            {
                IsExtractorEnabled = pipeline.ExtractModel is not null;
                if (pipeline.ExtractModel is not null)
                    SelectedExtractor = pipeline.ExtractModel;
            }

            if (IsControlNetSupported)
            {
                IsControlNetEnabled = pipeline.ControlNetModel is not null;
                if (pipeline.ControlNetModel is not null)
                    SelectedControlNet = pipeline.ControlNetModel;
            }

            if (IsLoraSupported)
            {
                IsLoraEnabled = !pipeline.LoraAdapterModel.IsNullOrEmpty();
                if (IsLoraEnabled)
                {
                    LoraAdapters.Clear();
                    foreach (var loraAdapter in pipeline.LoraAdapterModel)
                    {
                        LoraAdapters.Add(loraAdapter);
                    }
                }
            }

            ValidateSelection();
        }


        /// <summary>
        /// Selects a model with its ControlNet, extractor, upscaler and LoRA adapters, the ones that are not given or not available are switched off.
        /// Nothing is loaded, the selection is loaded with the load command.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <param name="controlNet">The ControlNet model, or null.</param>
        /// <param name="extractor">The extract model, or null.</param>
        /// <param name="upscaler">The upscale model, or null.</param>
        /// <param name="loraAdapters">The LoRA adapters, or null.</param>
        /// <returns><c>true</c> if the model was selected, <c>false</c> if it is not available for the current view and device.</returns>
        public bool SelectModels(DiffusionModel model, ControlNetModel controlNet, ExtractModel extractor, UpscaleModel upscaler, LoraAdapterModel[] loraAdapters)
        {
            RefreshSelection();
            if (model is null || ModelCollectionView is null || !ModelCollectionView.Contains(model))
                return false;

            SelectedModel = model;
            RefreshCheckpointSelection();
            if (IsUpscalerSupported)
            {
                IsUpscalerEnabled = upscaler is not null && UpscaleCollectionView?.Contains(upscaler) == true;
                if (IsUpscalerEnabled)
                    SelectedUpscaler = upscaler;
            }

            if (IsExtractorSupported)
            {
                IsExtractorEnabled = extractor is not null && ExtractCollectionView?.Contains(extractor) == true;
                if (IsExtractorEnabled)
                    SelectedExtractor = extractor;
            }

            if (IsControlNetSupported)
            {
                IsControlNetEnabled = controlNet is not null && ControlNetCollectionView?.Contains(controlNet) == true;
                if (IsControlNetEnabled)
                    SelectedControlNet = controlNet;
            }

            if (IsLoraSupported)
            {
                var availableAdapters = loraAdapters?.Where(x => LoraCollectionView?.Contains(x) == true).ToArray() ?? [];
                IsLoraEnabled = availableAdapters.Length > 0;
                if (IsLoraEnabled)
                {
                    LoraAdapters.Clear();
                    foreach (var loraAdapter in availableAdapters)
                    {
                        LoraAdapters.Add(loraAdapter);
                    }
                }
            }

            ValidateSelection();
            return true;
        }


        /// <summary>
        /// Selects the model if it is available for the current view and device.
        /// </summary>
        /// <param name="model">The model.</param>
        public void SelectModel(DiffusionModel model)
        {
            RefreshSelection();
            if (model == null || !ModelCollectionView.Contains(model))
                return;

            SelectedModel = model;
            ValidateSelection();
        }


        private void RefreshSelection()
        {
            if (ModelCollectionView != null)
            {
                ModelCollectionView.Refresh();
                LoraCollectionView?.Refresh();
                if (!ModelCollectionView.IsEmpty && _selectedModel == null)
                    ModelCollectionView.MoveCurrentToFirst();

                RefreshCheckpointSelection();
            }

            if (ControlNetCollectionView != null)
            {
                ControlNetCollectionView.Refresh();
                if (!ControlNetCollectionView.IsEmpty && _selectedControlNet == null && _isControlNetEnabled)
                    ControlNetCollectionView.MoveCurrentToFirst();
            }

            if (ExtractCollectionView != null)
            {
                ExtractCollectionView.Refresh();
                if (!ExtractCollectionView.IsEmpty && _selectedExtractor == null && _isExtractorEnabled)
                    ExtractCollectionView.MoveCurrentToFirst();
            }

            if (UpscaleCollectionView != null)
            {
                UpscaleCollectionView.Refresh();
                if (!UpscaleCollectionView.IsEmpty && _selectedUpscaler == null && _isUpscalerEnabled)
                    UpscaleCollectionView.MoveCurrentToFirst();
            }
        }


        /// <summary>
        /// Gets the enabled models the pipeline needs besides the diffusion model.
        /// </summary>
        private List<IDownloadModel> GetPipelineModels()
        {
            var models = new List<IDownloadModel>();
            if (_isLoraEnabled && !LoraAdapters.IsNullOrEmpty())
                models.AddRange(LoraAdapters);

            if (_isControlNetEnabled && _selectedControlNet != null)
                models.Add(_selectedControlNet);

            if (_isExtractorEnabled && _selectedExtractor != null)
                models.Add(_selectedExtractor);

            if (_isUpscalerEnabled && _selectedUpscaler != null)
                models.Add(_selectedUpscaler);

            return models;
        }


        private ProcessType GetProcessType()
        {
            if (_isControlNetSupported && _isControlNetEnabled)
            {
                if (_selectedModel.ProcessTypes.Contains(ProcessType.ImageControlNet))
                    return ProcessType.ImageControlNet;

            }
            return _processType;
        }


        private async Task OnInstall(string sender)
        {
            if (sender.Equals("Diffusion"))
            {
                var mediaType = _processType switch
                {
                    ProcessType.TextToVideo or ProcessType.ImageToVideo or ProcessType.VideoToVideo or ProcessType.MediaToVideo => MediaType.Video,
                    ProcessType.TextToAudio or ProcessType.AudioToText => MediaType.Audio,
                    _ => MediaType.Image
                };
                var dialog = DialogService.GetDialog<DiffusionModelWizardDialog>();
                if (await dialog.AddAsync(mediaType, _processType))
                {
                    SelectedModel = dialog.SelectedTemplate;
                }
            }
            else if (sender.Equals("ControlNet"))
            {
                var dialog = DialogService.GetDialog<ControlNetModelWizardDialog>();
                if (await dialog.AddAsync(_selectedModel.Pipeline))
                {
                    SelectedControlNet = dialog.ControlNetModel;
                }
            }
            else if (sender.Equals("LoraAdapter"))
            {
                var dialog = DialogService.GetDialog<LoraModelWizardDialog>();
                if (await dialog.AddAsync(_selectedModel.Pipeline))
                {
                    LoraCollectionView?.Refresh();
                }
            }
            else if (sender.Equals("Extract"))
            {
                var dialog = DialogService.GetDialog<ExtractModelWizardDialog>();
                if (await dialog.AddAsync())
                {
                    SelectedExtractor = dialog.ExtractModel;
                }
            }
            else if (sender.Equals("Upscale"))
            {
                var dialog = DialogService.GetDialog<UpscaleModelWizardDialog>();
                if (await dialog.AddAsync())
                {
                    SelectedUpscaler = dialog.UpscaleModel;
                }
            }
        }


        private async Task OnDownload(string sender)
        {
            if (sender.Equals("Diffusion"))
            {
                await NavigationService.NavigateAsync((int)View.Models, new ModelViewOpenArgs(ViewType, ModelCategoryType.Diffusion));
            }
            else if (sender.Equals("ControlNet"))
            {
                await NavigationService.NavigateAsync((int)View.Models, new ModelViewOpenArgs(ViewType, ModelCategoryType.ControlNet, _selectedModel.Pipeline));
            }
            else if (sender.Equals("LoraAdapter"))
            {
                await NavigationService.NavigateAsync((int)View.Models, new ModelViewOpenArgs(ViewType, ModelCategoryType.LoraAdapter, _selectedModel.Pipeline));
            }
            else if (sender.Equals("Extract"))
            {
                await NavigationService.NavigateAsync((int)View.Models, new ModelViewOpenArgs(ViewType, ModelCategoryType.Extract));
            }
            else if (sender.Equals("Upscale"))
            {
                await NavigationService.NavigateAsync((int)View.Models, new ModelViewOpenArgs(ViewType, ModelCategoryType.Upscale));
            }
        }


        private async Task OnSettings(string sender)
        {
            if (sender.Equals("Diffusion"))
            {
                var settingsView = ViewManager.GetViewCategory(ViewType) switch
                {
                    ViewCategory.Video => View.SettingsVideo,
                    ViewCategory.Audio => View.SettingsAudio,
                    _ => View.SettingsImage
                };
                await NavigationService.NavigateAsync((int)settingsView);
            }
            else if (sender.Equals("ControlNet"))
            {
                await NavigationService.NavigateAsync((int)View.SettingsControlNet);
            }
            else if (sender.Equals("LoraAdapter"))
            {
                await NavigationService.NavigateAsync((int)View.SettingsLoraAdapter);
            }
            else if (sender.Equals("Extract"))
            {
                await NavigationService.NavigateAsync((int)View.SettingsExtract);
            }
            else if (sender.Equals("Upscale"))
            {
                await NavigationService.NavigateAsync((int)View.SettingsUpscale);
            }
        }
    }
}
