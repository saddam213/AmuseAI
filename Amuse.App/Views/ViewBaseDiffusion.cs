using Amuse.App.Common;
using Amuse.App.Controls;
using Amuse.App.Dialogs;
using Amuse.App.Resources;
using Amuse.App.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using TensorStack.Common;
using TensorStack.Common.Pipeline;
using TensorStack.Common.Tensor;
using TensorStack.Media.Audio;
using TensorStack.Media.Video;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Image;
using TensorStack.WPF.Services;
using PipelineProgress = Amuse.Common.PipelineProgress;

namespace Amuse.App.Views
{
    public abstract class ViewBaseDiffusion : ViewBase
    {
        private bool _isPipelineLoaded;
        private PipelineModel _currentPipeline;
        private ImageInput _resultImage;
        private ImageInput _compareImage;
        private ImageInput _previewImage;
        private VideoInputStream _resultVideo;
        private VideoInputStream _compareVideo;
        private AudioInputStream _resultAudio;
        private TextResult _resultText;
        private GenerateInputOptions _options;
        private ExtractInputOptions _extractOptions;
        private UpscaleInputOptions _upscaleOptions;
        private AutomationOptions _automationOptions;
        private bool _isAutomating;
        private bool _isPipelineBusy;
        private DiffusionHistory _pendingHistory;
        private readonly ModelOwnerType _ownerType;

        /// <summary>
        /// Initializes a new instance of the <see cref="ViewBaseDiffusion"/> class.
        /// </summary>
        /// <param name="generateService">The service that runs the view's pipelines, the diffusion service, or the audio service for an audio view.</param>
        public ViewBaseDiffusion(Settings settings, NavigationService navigationService, IModelDownloadService downloadService, IModelAccessService modelAccessService, IGenerateService generateService, ILanguageService languageService, IExtractService extractService, IUpscaleService upscaleService, IHistoryService historyService, ILogger logger)
            : base(settings, navigationService, downloadService, modelAccessService, historyService, logger)
        {
            _ownerType = generateService is IAudioService ? ModelOwnerType.Audio : ModelOwnerType.Diffusion;
            GenerateService = generateService;
            LanguageService = languageService;
            ExtractService = extractService;
            UpscaleService = upscaleService;
            Statistics = new StatisticsModel(Dispatcher);
            ProgressCallback = new Progress<RunProgress>(OnProgress);
            ExecuteCommand = new AsyncRelayCommand(() => ExecutePipelineAsync(ExecuteAsync), CanExecute);
            ExecuteAutomationCommand = new AsyncRelayCommand(() => ExecutePipelineAsync(ExecuteAutomationAsync), CanExecuteAutomation);
            StopCommand = new AsyncRelayCommand(GenerateService.StopAsync);
            PipelineProgressCallback = new Progress<PipelineProgress>(OnProgress);
            AutomationProgress = new ProgressInfo();
            AllowDrop = true;
            Background = Brushes.Transparent;
            PreviewDragOver += OnHistoryDragOver;
            PreviewDrop += OnHistoryDrop;
        }

        /// <summary>
        /// Gets the service that runs the view's pipelines, the diffusion service, or the audio service for an audio view,
        /// it runs in its own host so an audio model stays loaded next to the diffusion model.
        /// </summary>
        public IGenerateService GenerateService { get; }

        /// <summary>
        /// Gets the language service, its language model can stay loaded next to the diffusion model.
        /// </summary>
        public ILanguageService LanguageService { get; }

        /// <summary>
        /// Gets the extract service.
        /// </summary>
        public IExtractService ExtractService { get; }

        /// <summary>
        /// Gets the upscale service.
        /// </summary>
        public IUpscaleService UpscaleService { get; }

        /// <summary>
        /// Gets the statistics.
        /// </summary>
        public StatisticsModel Statistics { get; }

        /// <summary>
        /// Gets or sets the execute command.
        /// </summary>
        public AsyncRelayCommand ExecuteCommand { get; set; }

        /// <summary>
        /// Gets or sets the execute automation command.
        public AsyncRelayCommand ExecuteAutomationCommand { get; set; }

        /// <summary>
        /// Gets or sets the stop command.
        /// </summary>
        public AsyncRelayCommand StopCommand { get; set; }

        /// <summary>
        /// Gets the progress callback.
        /// </summary>
        public IProgress<RunProgress> ProgressCallback { get; }

        /// <summary>
        /// Gets the pipeline progress callback.
        /// </summary>
        protected IProgress<PipelineProgress> PipelineProgressCallback { get; }

        /// <summary>
        /// Gets or sets the automation progress.
        /// </summary>
        public ProgressInfo AutomationProgress { get; }

        /// <summary>
        /// Gets or sets a value indicating whether this instance is pipeline loaded.
        /// </summary>
        public bool IsPipelineLoaded
        {
            get { return _isPipelineLoaded; }
            set { SetProperty(ref _isPipelineLoaded, value); }
        }

        /// <summary>
        /// Gets or sets the current pipeline.
        /// </summary>
        public PipelineModel CurrentPipeline
        {
            get { return _currentPipeline; }
            set { SetProperty(ref _currentPipeline, value); }
        }

        /// <summary>
        /// Gets or sets the result image.
        /// </summary>
        public ImageInput ResultImage
        {
            get { return _resultImage; }
            set { SetProperty(ref _resultImage, value); }
        }

        /// <summary>
        /// Gets or sets the compare image.
        /// </summary>
        public ImageInput CompareImage
        {
            get { return _compareImage; }
            set { SetProperty(ref _compareImage, value); }
        }

        /// <summary>
        /// Gets or sets the preview image.
        /// </summary>
        public ImageInput PreviewImage
        {
            get { return _previewImage; }
            set { SetProperty(ref _previewImage, value); }
        }

        /// <summary>
        /// Gets or sets the result video.
        /// </summary>
        public VideoInputStream ResultVideo
        {
            get { return _resultVideo; }
            set { SetProperty(ref _resultVideo, value); }
        }

        /// <summary>
        /// Gets or sets the compare video.
        /// </summary>
        public VideoInputStream CompareVideo
        {
            get { return _compareVideo; }
            set { SetProperty(ref _compareVideo, value); }
        }

        /// <summary>
        /// Gets or sets the result audio.
        /// </summary>
        public AudioInputStream ResultAudio
        {
            get { return _resultAudio; }
            set { SetProperty(ref _resultAudio, value); }
        }

        /// <summary>
        /// Gets or sets the result text.
        /// </summary>
        public TextResult ResultText
        {
            get { return _resultText; }
            set { SetProperty(ref _resultText, value); }
        }


        /// <summary>
        /// Gets or sets the options.
        /// </summary>
        public GenerateInputOptions Options
        {
            get { return _options; }
            set { SetProperty(ref _options, value); }
        }

        /// <summary>
        /// Gets or sets the extract options.
        /// </summary>
        public ExtractInputOptions ExtractOptions
        {
            get { return _extractOptions; }
            set { SetProperty(ref _extractOptions, value); }
        }

        /// <summary>
        /// Gets or sets the upscale options.
        /// </summary>
        public UpscaleInputOptions UpscaleOptions
        {
            get { return _upscaleOptions; }
            set { SetProperty(ref _upscaleOptions, value); }
        }

        /// <summary>
        /// Gets or sets the automation options.
        /// </summary>
        public AutomationOptions AutomationOptions
        {
            get { return _automationOptions; }
            set { SetProperty(ref _automationOptions, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether this instance is automating.
        /// </summary>
        public bool IsAutomating
        {
            get { return _isAutomating; }
            set { SetProperty(ref _isAutomating, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the view is loading, executing or automating, the model controls are locked while set.
        /// </summary>
        public bool IsPipelineBusy
        {
            get { return _isPipelineBusy; }
            set { SetProperty(ref _isPipelineBusy, value); }
        }


        /// <summary>
        /// Executes the operation with the model controls locked for every stage, not only while a service is executing.
        /// </summary>
        /// <param name="operation">The operation.</param>
        protected async Task ExecutePipelineAsync(Func<Task> operation)
        {
            try
            {
                IsPipelineBusy = true;
                await operation();
            }
            finally
            {
                IsPipelineBusy = false;
            }
        }


        /// <summary>
        /// Executes the pipeline.
        /// </summary>
        protected abstract Task ExecuteAsync();


        /// <summary>
        /// Executes the pipeline automation.
        /// </summary>
        /// <returns>Task.</returns>
        protected abstract Task ExecuteAutomationAsync();


        /// <summary>
        ///  On View Open
        /// </summary>
        /// <param name="args">The arguments.</param>
        public override Task OpenAsync(OpenViewArgs args = null)
        {
            IsPipelineLoaded = IsCurrentPipelineLoaded();
            Logger.LogInformation("[{View}] [Open] View opened, IsPipelineLoaded: {IsPipelineLoaded}", ViewName, IsPipelineLoaded);
            return base.OpenAsync(args);
        }


        /// <summary>
        /// Determines whether every model of the current pipeline is the one loaded.
        /// </summary>
        private bool IsCurrentPipelineLoaded()
        {
            return GenerateService.IsLoaded && GenerateService.Pipeline == CurrentPipeline
                && (CurrentPipeline.ExtractModel is null || IsExtractModelLoaded())
                && (CurrentPipeline.UpscaleModel is null || IsUpscaleModelLoaded());
        }


        /// <summary>
        /// Loads the extract, diffusion and upscale models of the current pipeline, a model that is already loaded is kept.
        /// </summary>
        private async Task LoadPipelineModelsAsync()
        {
            await LoadExtractModelAsync();
            await LoadDiffusionModelAsync();
            await LoadUpscaleModelAsync();
        }


        /// <summary>
        /// Load pipeline
        /// </summary>
        protected virtual async Task<bool> LoadPipelineAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[{View}] [LoadPipeline] Loading pipeline...", ViewName);

            try
            {
                await RequestModelAccessAsync(CurrentPipeline);
                await LoadPipelineModelsAsync();
                if (!IsCurrentPipelineLoaded())
                {
                    Logger.LogInformation("[{View}] [LoadPipeline] An environment install unloaded part of the pipeline, reloading...", ViewName);
                    await LoadPipelineModelsAsync();
                }

                await Settings.SetDefaultsAsync(CurrentPipeline);

                Logger.LogInformation("[{View}] [LoadPipeline] Pipeline successfully loaded, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                return true;
            }
            catch (OperationCanceledException)
            {
                Logger.LogInformation("[{View}] [LoadPipeline] Loading canceled, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                return false;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[{View}] [LoadPipeline] An exception occurred loading pipeline, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.LoadPipelineTitle, ex.Message);
                return false;
            }
        }


        /// <summary>
        /// Unload pipeline, with the extractor and upscaler the view's kind of pipeline loaded, an audio view has none and leaves the diffusion pipeline's alone.
        /// </summary>
        protected virtual async Task<bool> UnloadPipelineAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[{View}] [UnloadPipeline] Unloading pipeline...", ViewName);

            try
            {
                if (ModelAccessService.GetExtractOwner() == _ownerType)
                {
                    await ExtractService.UnloadAsync();
                    Logger.LogInformation("[{View}] [UnloadPipeline] Unloaded extract model.", ViewName);
                }

                if (GenerateService.IsLoaded)
                {
                    await GenerateService.UnloadAsync();
                    Logger.LogInformation("[{View}] [UnloadPipeline] Unloaded diffusion model.", ViewName);
                }

                if (ModelAccessService.GetUpscaleOwner() == _ownerType)
                {
                    await UpscaleService.UnloadAsync();
                    Logger.LogInformation("[{View}] [UnloadPipeline] Unloaded upscale model.", ViewName);
                }

                Logger.LogInformation("[{View}] [UnloadPipeline] Pipeline unloaded successfully, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[{View}] [UnloadPipeline] An exception occurred unloading pipeline, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.UnloadPipelineTitle, ex.Message);
                return false;
            }
        }


        /// <summary>
        /// Determines whether this process can execute.
        /// </summary>
        protected virtual bool CanExecute()
        {
            if (_ownerType != ModelOwnerType.Diffusion)
                return !GenerateService.IsExecuting;

            return !GenerateService.IsExecuting
                && !UpscaleService.IsExecuting
                && !ExtractService.IsExecuting;
        }


        /// <summary>
        /// Determines whether this process can execute automations.
        /// </summary>
        protected virtual bool CanExecuteAutomation()
        {
            return CanExecute() && AutomationOptions?.IsValid() == true;
        }


        /// <summary>
        /// Cancels the LoadPipeline or Execute processes.
        /// </summary>
        protected override async Task CancelAsync()
        {
            Progress.Indeterminate($"{AppDefault.CancellingGeneration}...");
            await base.CancelAsync();

            var timestamp = Stopwatch.GetTimestamp();
            if (_ownerType == ModelOwnerType.Diffusion && IsUpscaleOwner() && UpscaleService.CanCancel)
            {
                Logger.LogInformation("[{View}] [Cancel] Canceling upscale process...", ViewName);
                await UpscaleService.CancelAsync();
                Logger.LogInformation("[{View}] [Cancel] Upscale process canceled, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            }

            if (_ownerType == ModelOwnerType.Diffusion && IsExtractOwner() && ExtractService.CanCancel)
            {
                Logger.LogInformation("[{View}] [Cancel] Canceling extract process...", ViewName);
                await ExtractService.CancelAsync();
                Logger.LogInformation("[{View}] [Cancel] Extract process canceled, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            }

            if (GenerateService.CanCancel)
            {
                Logger.LogInformation("[{View}] [Cancel] Canceling diffusion process...", ViewName);
                await GenerateService.CancelAsync();
                Logger.LogInformation("[{View}] [Cancel] Diffusion process canceled, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            }
        }


        /// <summary>
        /// Determines whether this process can cancel.
        /// </summary>
        protected override bool CanCancel()
        {
            if (_ownerType != ModelOwnerType.Diffusion)
                return base.CanCancel() || GenerateService.CanCancel;

            return base.CanCancel()
                || GenerateService.CanCancel
                || (IsUpscaleOwner() && UpscaleService.CanCancel)
                || (IsExtractOwner() && ExtractService.CanCancel);
        }


        /// <summary>
        /// Determines whether the diffusion views own the loaded extract model, an extract or interpolate view can have loaded it.
        /// </summary>
        private bool IsExtractOwner()
        {
            return ModelAccessService.GetExtractOwner() == _ownerType;
        }


        /// <summary>
        /// Determines whether the diffusion views own the loaded upscale model, an upscale view can have loaded it.
        /// </summary>
        private bool IsUpscaleOwner()
        {
            return ModelAccessService.GetUpscaleOwner() == _ownerType;
        }


        /// <summary>
        /// Load the Diffusion model
        /// </summary>
        private async Task<bool> LoadDiffusionModelAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            if (CurrentPipeline.DiffusionModel is not null)
            {
                if (GenerateService.IsLoaded)
                {
                    if (GenerateService.Pipeline.IsLoadRequired(CurrentPipeline))
                    {
                        Logger.LogInformation("[{View}] [LoadDiffusionModel] Loading diffusion model {Name}...", ViewName, CurrentPipeline.DiffusionModel.Name);
                        await GenerateService.LoadAsync(CurrentPipeline, PipelineProgressCallback);
                    }
                    else if (GenerateService.Pipeline.IsReloadRequired(CurrentPipeline))
                    {
                        Logger.LogInformation("[{View}] [LoadDiffusionModel] Reloading diffusion model {Name}...", ViewName, CurrentPipeline.DiffusionModel.Name);
                        await GenerateService.ReloadAsync(CurrentPipeline, PipelineProgressCallback);
                    }
                    else
                    {
                        await GenerateService.UpdateAsync(CurrentPipeline);
                    }
                    return true;
                }

                Logger.LogInformation("[{View}] [LoadDiffusionModel] Loading diffusion model {Name}...", ViewName, CurrentPipeline.DiffusionModel.Name);
                await GenerateService.LoadAsync(CurrentPipeline, PipelineProgressCallback);
                Logger.LogInformation("[{View}] [LoadDiffusionModel] Successfully loaded diffusion model, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                return true;
            }

            await GenerateService.UnloadAsync();
            Logger.LogInformation("[{View}] [LoadDiffusionModel] Unloaded diffusion model.", ViewName);
            return false;
        }


        /// <summary>
        /// Execute image diffusion
        /// </summary>
        /// <param name="options">The options.</param>
        protected async Task<ImageTensor> ExecuteImageDiffusionAsync(GenerateInputOptions options)
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[{View}] [ExecuteImageDiffusion] Executing diffusion...", ViewName);

            var resultTensor = await GenerateService.GenerateImageAsync(options);

            Logger.LogInformation("[{View}] [ExecuteImageDiffusion] Diffusion complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return resultTensor;
        }


        /// <summary>
        /// Execute Audio diffusion
        /// </summary>
        /// <param name="options">The options.</param>
        protected async Task<AudioInputStream> ExecuteAudioDiffusionAsync(GenerateInputOptions options)
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[{View}] [ExecuteAudioDiffusion] Executing diffusion...", ViewName);

            var resultTensor = await GenerateService.GenerateAudioAsync(options);

            Logger.LogInformation("[{View}] [ExecuteAudioDiffusion] Diffusion complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return resultTensor;
        }


        /// <summary>
        /// Execute video diffusion
        /// </summary>
        /// <param name="options">The options.</param>
        protected async Task<VideoInputStream> ExecuteVideoDiffusionAsync(GenerateInputOptions options)
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[{View}] [ExecuteVideoDiffusion] Executing diffusion...", ViewName);

            var resultTensor = await GenerateService.GenerateVideoAsync(options);

            Logger.LogInformation("[{View}] [ExecuteVideoDiffusion] Diffusion complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return resultTensor;
        }


        /// <summary>
        /// Execute text diffusion
        /// </summary>
        /// <param name="options">The options.</param>
        protected async Task<TextResult> ExecuteTextDiffusionAsync(GenerateInputOptions options)
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[{View}] [ExecuteTextDiffusion] Executing diffusion...", ViewName);

            var textResult = await GenerateService.GenerateTextAsync(options);

            Logger.LogInformation("[{View}] [ExecuteTextDiffusion] Diffusion complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return textResult;
        }


        /// <summary>
        /// Load extract model
        /// </summary>
        private async Task<bool> LoadExtractModelAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            if (CurrentPipeline.ExtractModel is not null)
            {
                if (!IsExtractModelLoaded())
                {
                    Logger.LogInformation("[{View}] [LoadExtractModel] Loading extract model {Name}...", ViewName, CurrentPipeline.ExtractModel.Name);
                    await ExtractService.LoadAsync(CurrentPipeline);
                }

                Logger.LogInformation("[{View}] [LoadExtractModel] Successfully loaded extract model, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                return true;
            }

            if (ModelAccessService.GetExtractOwner() == _ownerType)
                await ExtractService.UnloadAsync();

            Logger.LogInformation("[{View}] [LoadExtractModel] Unloaded extract model.", ViewName);
            return false;
        }


        /// <summary>
        /// Determines whether the selected extract model is the one loaded.
        /// </summary>
        private bool IsExtractModelLoaded()
        {
            return ModelAccessService.IsExtractModelLoaded(CurrentPipeline);
        }


        /// <summary>
        /// Execute image extract
        /// </summary>
        /// <param name="imageInput">The image input.</param>
        protected async Task<ImageInput> ExecuteImageExtractAsync(ImageInput imageInput)
        {
            if (!IsExtractModelLoaded())
                return imageInput;

            var timestamp = Stopwatch.GetTimestamp();
            Progress.Indeterminate($"{AppDefault.ExtractingImage}...");
            Logger.LogInformation("[{View}] [ExecuteImageExtract] Executing extract...", ViewName);

            var extractedImage = await ExtractService.ExecuteAsync(new ExtractImageRequest
            {
                Image = imageInput,
                Options = ExtractOptions
            }, ProgressCallback);

            Logger.LogInformation("[{View}] [ExecuteImageExtract] Extract complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return await extractedImage.ToImageInputAsync();
        }


        /// <summary>
        /// Execute video extract
        /// </summary>
        /// <param name="videoInput">The video input.</param>
        protected async Task<VideoInputStream> ExecuteVideoExtractAsync(VideoInputStream videoInput)
        {
            if (!IsExtractModelLoaded())
                return videoInput;

            var timestamp = Stopwatch.GetTimestamp();
            Progress.Indeterminate($"{AppDefault.ExtractingVideo}...");
            Logger.LogInformation("[{View}] [ExecuteVideoExtract] Executing extract...", ViewName);

            videoInput = await ExtractService.ExecuteAsync(new ExtractVideoRequest
            {
                VideoStream = videoInput,
                Options = ExtractOptions
            }, ProgressCallback);

            Logger.LogInformation("[{View}] [ExecuteVideoExtract] Extract complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return videoInput;
        }


        /// <summary>
        /// Load upscale model
        /// </summary>
        private async Task<bool> LoadUpscaleModelAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            if (CurrentPipeline.UpscaleModel is not null)
            {
                if (!IsUpscaleModelLoaded())
                {
                    Logger.LogInformation("[{View}] [LoadUpscaleModel] Loading upscale model {Name}...", ViewName, CurrentPipeline.UpscaleModel.Name);
                    await UpscaleService.LoadAsync(CurrentPipeline);
                }

                Logger.LogInformation("[{View}] [LoadUpscaleModel] Successfully loaded upscale model, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
                return true;
            }

            if (ModelAccessService.GetUpscaleOwner() == _ownerType)
                await UpscaleService.UnloadAsync();

            Logger.LogInformation("[{View}] [LoadUpscaleModel] Unloaded upscale model.", ViewName);
            return false;
        }


        /// <summary>
        /// Determines whether the selected upscale model is the one loaded, on the selected device.
        /// </summary>
        private bool IsUpscaleModelLoaded()
        {
            return ModelAccessService.IsUpscaleModelLoaded(CurrentPipeline);
        }

        /// <summary>
        /// Execute image upscale
        /// </summary>
        /// <param name="imageInput">The image input.</param>
        protected async Task<ImageTensor> ExecuteImageUpscaleAsync(ImageTensor imageInput)
        {
            if (!IsUpscaleModelLoaded())
                return imageInput;

            var timestamp = Stopwatch.GetTimestamp();
            Progress.Indeterminate($"{AppDefault.UpscalingImage}...");
            Logger.LogInformation("[{View}] [ExecuteImageUpscale] Executing upscale...", ViewName);

            var upscaledImage = await UpscaleService.ExecuteAsync(new UpscaleImageRequest
            {
                Image = imageInput,
                Options = UpscaleOptions
            }, ProgressCallback);

            // Result
            IsPipelineLoaded = IsCurrentPipelineLoaded();
            Logger.LogInformation("[{View}] [ExecuteImageUpscale] Upscale complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return upscaledImage;
        }


        /// <summary>
        /// Execute video upscale
        /// </summary>
        /// <param name="videoInput">The video input.</param>
        /// <param name="isResultKeptOnError">Whether to keep the result without upscaling when the upscale fails, otherwise the error is thrown.</param>
        protected async Task<VideoInputStream> ExecuteVideoUpscaleAsync(VideoInputStream videoInput, bool isResultKeptOnError = true)
        {
            if (!IsUpscaleModelLoaded())
                return videoInput;

            var timestamp = Stopwatch.GetTimestamp();
            Progress.Indeterminate($"{AppDefault.UpscalingVideo}...");
            Logger.LogInformation("[{View}] [ExecuteVideoUpscale] Executing upscale...", ViewName);

            var upscaledVideo = await UpscaleService.ExecuteAsync(new UpscaleVideoRequest
            {
                VideoStream = videoInput,
                Options = UpscaleOptions
            }, ProgressCallback);

            // Result
            IsPipelineLoaded = IsCurrentPipelineLoaded();
            Logger.LogInformation("[{View}] [ExecuteVideoUpscale] Upscale complete, Elapsed: {Elapsed:c}", ViewName, Stopwatch.GetElapsedTime(timestamp));
            return upscaledVideo;
        }


        /// <summary>
        /// Called when the selected Pipeline changes
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="pipeline">The pipeline.</param>
        protected async void SelectedPipelineChanged(object sender, PipelineModel pipeline)
        {
            try
            {
                IsPipelineBusy = true;
                IsPipelineLoaded = false;
                CurrentPipeline = pipeline;
                Logger.LogInformation("[{View}] [SelectedPipelineChanged] A new pipeline has been created.", ViewName);
                if (pipeline?.DiffusionModel == null)
                {
                    await UnloadPipelineAsync();
                }
                else
                {
                    Progress.Indeterminate(string.Format(AppDefault.InitializingBackendEnvironment, CurrentPipeline.DiffusionModel.Backend));
                    if (!await LoadPipelineAsync())
                        return;// Canceled/Failed to load pipeline

                    IsPipelineLoaded = true;
                    await ApplyPendingHistoryAsync();
                }
            }
            finally
            {
                _pendingHistory = null;
                IsPipelineBusy = false;
                Progress.Clear();
                Statistics.Clear();
            }
        }


        /// <summary>
        /// Called when progress is received from a C# pipeline
        /// </summary>
        /// <param name="progress">The progress.</param>
        protected virtual void OnProgress(RunProgress progress)
        {
            if (progress.Maximum > 1)
                Progress.Update(progress.Value, progress.Maximum, $"{AppDefault.Tile} {progress.Value}/{progress.Maximum}");
            else
                Progress.Indeterminate($"{AppDefault.RenderingImage}...");

            Logger.LogDebug("[{View}] [OnProgress] Step: {Value}/{Max}, Elapsed: {Elapsed:c}", ViewName, progress.Value, progress.Maximum, progress.Elapsed);
        }


        /// <summary>
        /// Called when progress is received from a pipeline
        /// </summary>
        /// <param name="progress">The progress.</param>
        protected virtual async void OnProgress(PipelineProgress progress)
        {
            if (CurrentPipeline is null)
                return;

            if (progress.Key == "Load")
            {
                UpdateProgress(progress, Globalization.GetProgressMessage(progress));
            }
            else if (progress.Key == "Generate")
            {
                var message = Globalization.GetProgressMessage(progress);
                if (progress.Subkey == "Step")
                {
                    Statistics.UpdateStep(progress);
                    Progress.Update(progress.Value, progress.Maximum, message);
                    var previewImage = await GenerateService.GeneratePreviewAsync(progress);
                    if (previewImage != null && GenerateService.IsExecuting)
                        PreviewImage = previewImage;

                    Logger.LogDebug("[{View}] [OnProgress] Step: {Value}/{Maximum}, it/s: {IterationsPerSecond:N2}, s/it: {SecondsPerIteration:N2}", ViewName, progress.Value, progress.Maximum, progress.IterationsPerSecond, progress.SecondsPerIteration);
                }
                else
                {
                    UpdateProgress(progress, message);
                    Logger.LogDebug("[{View}] [OnProgress] Step: {Subkey}, it/s: {IterationsPerSecond:N2}, s/it: {SecondsPerIteration:N2}", ViewName, progress.Subkey, progress.IterationsPerSecond, progress.SecondsPerIteration);
                }
            }
        }


        /// <summary>
        /// Updates the progress bar, indeterminate when the progress has no maximum.
        /// </summary>
        /// <param name="progress">The progress.</param>
        /// <param name="message">The message.</param>
        private void UpdateProgress(PipelineProgress progress, string message)
        {
            if (progress.Maximum > 0)
                Progress.Update(progress.Value, progress.Maximum, message);
            else
                Progress.Indeterminate(message);
        }


        /// <summary>
        /// Handles the <see cref="E:MediaImport" /> event.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="args">The <see cref="MediaImportEventArgs"/> instance containing the event data.</param>
        protected async void OnMediaImport(object sender, MediaImportEventArgs args)
        {
            if (IsAutomating)
                return;

            await HistoryService.AddAsync(args);
        }


        /// <summary>
        /// Restores a history item into the view: its models, its options with the prompts and the seed, and the inputs whose files still exist.
        /// When other models are loaded the user chooses between replacing them and keeping them with the settings of the item.
        /// </summary>
        /// <param name="history">The history item.</param>
        public async Task RestoreHistoryAsync(DiffusionHistory history)
        {
            Logger.LogInformation("[{View}] [RestoreHistory] Restoring history item, Id: {Id}, Model: {Model}, Source: {Source}", ViewName, history.Id, history.Model, history.Source);
            try
            {
                _pendingHistory = null;
                var modelControl = FindName("ModelControl") as DiffusionModelControl;
                var models = GetHistoryModels(history);
                var isLoaded = IsPipelineLoaded && CurrentPipeline?.DiffusionModel is not null;
                if (isLoaded && IsHistoryModelsLoaded(models))
                {
                    await ApplyHistoryAsync(history);
                    return;
                }

                if (models.Model is not null && isLoaded)
                {
                    var result = await DialogService.GetDialog<HistoryRestoreDialog>().ShowDialogAsync(history.Model, CurrentPipeline.DiffusionModel.Name);
                    if (result == HistoryRestoreResult.Cancel)
                        return;

                    if (result == HistoryRestoreResult.JustSettings)
                    {
                        await ApplyHistoryAsync(history);
                        return;
                    }
                }

                if (modelControl is null || !modelControl.SelectModels(models.Model, models.ControlNet, models.Extractor, models.Upscaler, models.LoraAdapters))
                {
                    await DialogService.ShowMessageAsync(AppDefault.HistoryRestoreTitle, string.Format(AppDefault.HistoryModelMissingMessage, history.Model));
                    if (isLoaded)
                        await ApplyHistoryAsync(history);

                    return;
                }

                if (!modelControl.LoadCommand.CanExecute(null))
                {
                    if (isLoaded)
                        await ApplyHistoryAsync(history);

                    return;
                }

                _pendingHistory = history;
                if (!await modelControl.LoadSelectionAsync())
                    _pendingHistory = null;
            }
            catch (Exception ex)
            {
                _pendingHistory = null;
                Logger.LogError(ex, "[{View}] [RestoreHistory] An exception occurred restoring a history item.", ViewName);
                await DialogService.ShowErrorAsync(AppErrors.HistoryRestoreTitle, ex.Message);
            }
        }


        /// <summary>
        /// Applies a history item to the options of the pipeline that is loaded and loads its inputs.
        /// A view that takes its text in a text input of its own, the property named SourceText, gets the prompt of the item there.
        /// </summary>
        /// <param name="history">The history item.</param>
        private async Task ApplyHistoryAsync(DiffusionHistory history)
        {
            var inputControl = FindName("InputControl");
            if (inputControl is DiffusionInputControl diffusionInputControl)
                diffusionInputControl.ApplyHistory(history);
            else if (inputControl is AudioDiffusionInputControl audioInputControl)
                audioInputControl.ApplyHistory(history);
            else
                return;

            var sourceText = GetType().GetProperty("SourceText");
            if (sourceText?.PropertyType == typeof(TextInput) && sourceText.CanWrite && !string.IsNullOrEmpty(history.Options.Prompt))
                sourceText.SetValue(this, new TextInput(history.Options.Prompt));

            Logger.LogInformation("[{View}] [RestoreHistory] History item applied, Id: {Id}", ViewName, history.Id);
            await RestoreHistoryInputsAsync(history.Inputs);
        }


        /// <summary>
        /// Applies the history item that was waiting for its models to load, once the pipeline it selected is the one that loaded.
        /// </summary>
        private async Task ApplyPendingHistoryAsync()
        {
            var history = _pendingHistory;
            _pendingHistory = null;
            if (history is null || !IsHistoryModelsLoaded(GetHistoryModels(history)))
                return;

            try
            {
                await ApplyHistoryAsync(history);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[{View}] [RestoreHistory] An exception occurred applying a history item.", ViewName);
                await DialogService.ShowErrorAsync(AppErrors.HistoryRestoreTitle, ex.Message);
            }
        }


        /// <summary>
        /// Gets the models a history item was made with from the models that are installed, by id, or by name for an item that has no ids.
        /// </summary>
        /// <param name="history">The history item.</param>
        /// <returns>The models, a model that is no longer installed is null.</returns>
        private HistoryModelSet GetHistoryModels(DiffusionHistory history)
        {
            var ids = history.Models;
            var loraAdapters = ids?.LoraModelIds is not null
                ? Settings.LoraAdapterModels.Where(x => ids.LoraModelIds.Contains(x.Id)).ToArray()
                : Settings.LoraAdapterModels.Where(x => history.LoraModels?.Contains(x.Name) == true).ToArray();
            return new HistoryModelSet
            {
                Model = Settings.DiffusionModels.FirstOrDefault(x => ids?.DiffusionModelId > 0 && x.Id == ids.DiffusionModelId)
                     ?? Settings.DiffusionModels.FirstOrDefault(x => ids is null && x.Name == history.Model),
                ControlNet = Settings.ControlNetModels.FirstOrDefault(x => ids?.ControlNetModelId > 0 && x.Id == ids.ControlNetModelId)
                          ?? Settings.ControlNetModels.FirstOrDefault(x => ids is null && history.ControlNetModel is not null && x.Name == history.ControlNetModel),
                Extractor = Settings.ExtractModels.FirstOrDefault(x => ids?.ExtractModelId > 0 && x.Id == ids.ExtractModelId)
                         ?? Settings.ExtractModels.FirstOrDefault(x => ids is null && history.ExtractModel is not null && x.Name == history.ExtractModel),
                Upscaler = Settings.UpscaleModels.FirstOrDefault(x => ids?.UpscaleModelId > 0 && x.Id == ids.UpscaleModelId)
                        ?? Settings.UpscaleModels.FirstOrDefault(x => ids is null && history.UpscaleModel is not null && x.Name == history.UpscaleModel),
                LoraAdapters = loraAdapters
            };
        }


        /// <summary>
        /// Determines whether the pipeline that is loaded has the models of a history item.
        /// </summary>
        /// <param name="models">The models of the history item.</param>
        private bool IsHistoryModelsLoaded(HistoryModelSet models)
        {
            var pipeline = CurrentPipeline;
            if (models.Model is null || pipeline is null)
                return false;

            var loadedAdapters = pipeline.LoraAdapterModel ?? [];
            return pipeline.DiffusionModel == models.Model
                && pipeline.ControlNetModel == models.ControlNet
                && pipeline.ExtractModel == models.Extractor
                && pipeline.UpscaleModel == models.Upscaler
                && loadedAdapters.Length == models.LoraAdapters.Length
                && loadedAdapters.All(x => models.LoraAdapters.Contains(x));
        }


        /// <summary>
        /// Gets the history item that is dragged over the options of the view, null for anything else or while the view is busy.
        /// </summary>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        private DiffusionHistory GetDraggedHistory(DragEventArgs e)
        {
            if (IsAutomating || IsPipelineBusy || GenerateService.IsExecuting)
                return null;

            var inputControl = FindName("InputControl");
            if (inputControl is not DiffusionInputControl && inputControl is not AudioDiffusionInputControl)
                return null;

            var file = GetDraggedHistoryFile(e);
            if (file is null)
                return null;

            return HistoryService.HistoryCollection
                .OfType<DiffusionHistory>()
                .FirstOrDefault(x => x.Options is not null && !IsLanguageHistory(x) && string.Equals(x.MediaPath, file, StringComparison.OrdinalIgnoreCase));
        }


        /// <summary>
        /// Called when something is dragged over the view, a history item over the options can be dropped.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        private void OnHistoryDragOver(object sender, DragEventArgs e)
        {
            if (GetDraggedHistory(e) is null)
                return;

            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }


        /// <summary>
        /// Called when something is dropped on the view, a history item dropped on the options is restored once the drag has ended.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        private void OnHistoryDrop(object sender, DragEventArgs e)
        {
            var history = GetDraggedHistory(e);
            if (history is null)
                return;

            e.Handled = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => RestoreHistoryAsync(history));
        }


        /// <summary>
        /// The models of a history item that are installed.
        /// </summary>
        private sealed record HistoryModelSet
        {
            public DiffusionModel Model { get; init; }
            public ControlNetModel ControlNet { get; init; }
            public ExtractModel Extractor { get; init; }
            public UpscaleModel Upscaler { get; init; }
            public LoraAdapterModel[] LoraAdapters { get; init; }
        }
    }
}
