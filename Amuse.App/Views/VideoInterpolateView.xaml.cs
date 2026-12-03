using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.App.Services;
using Amuse.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Common.Pipeline;
using TensorStack.Media;
using TensorStack.Media.Video;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Resources;
using TensorStack.WPF.Services;
using PipelineProgress = Amuse.Common.PipelineProgress;

namespace Amuse.App.Views
{
    /// <summary>
    /// Interaction logic for VideoInterpolateView.xaml
    /// </summary>
    public partial class VideoInterpolateView : ViewBaseModel
    {
        private readonly IMediaService _mediaService;
        private VideoInputStream _sourceVideo;
        private VideoInputStream _resultVideo;
        private VideoInputStream _compareVideo;
        private InterpolateInputOptions _options;

        /// <summary>
        /// Initializes a new instance of the <see cref="VideoInterpolateView"/> class.
        /// </summary>
        public VideoInterpolateView(Settings settings, NavigationService navigationService, IModelDownloadService downloadService, IModelAccessService modelAccessService, IHistoryService historyService, IVisionCppService visionCppService, IMediaService mediaService, ILogger<VideoInterpolateView> logger)
            : base(settings, navigationService, downloadService, modelAccessService, historyService, logger)
        {
            _mediaService = mediaService;
            Host = visionCppService.GetHost(View.VideoInterpolate);
            InitializeComponent();
        }

        /// <summary>
        /// Gets the view.
        /// </summary>
        public override View View => View.VideoInterpolate;

        /// <summary>
        /// Gets the host the interpolation model runs in.
        /// </summary>
        public BackendHost Host { get; }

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
        /// Gets or sets the source video.
        /// </summary>
        public VideoInputStream SourceVideo
        {
            get { return _sourceVideo; }
            set { SetProperty(ref _sourceVideo, value); }
        }

        /// <summary>
        /// Gets or sets the options.
        /// </summary>
        public InterpolateInputOptions Options
        {
            get { return _options; }
            set { SetProperty(ref _options, value); }
        }


        /// <summary>
        /// On view opened
        /// </summary>
        /// <param name="args">The arguments.</param>
        public override Task OpenAsync(OpenViewArgs args = null)
        {
            ModelControl.SetPipeline(Host.Pipeline);
            IsPipelineLoaded = Host.IsLoaded && Host.Pipeline?.ExtractModel == CurrentPipeline?.ExtractModel;
            return base.OpenAsync(args);
        }


        /// <summary>
        /// On View Close
        /// </summary>
        public override async Task CloseAsync()
        {
            await ResultControl.StopAsync();
            await InputVideoControl.StopAsync();
            await base.CloseAsync();
        }


        /// <summary>
        /// Load pipeline
        /// </summary>
        protected override async Task<bool> LoadPipelineAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[VideoInterpolate] [LoadPipeline] Loading pipeline...");

            try
            {
                Progress.Indeterminate($"{AppDefault.LoadingPipeline}...");

                await RequestModelAccessAsync(CurrentPipeline);

                await Host.LoadAsync(View, CurrentPipeline, null);

                Logger.LogInformation("[VideoInterpolate] [LoadPipeline] Pipeline successfully loaded, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                return true;
            }
            catch (OperationCanceledException)
            {
                Logger.LogInformation("[VideoInterpolate] [LoadPipeline] Loading canceled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                return false;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[VideoInterpolate] [LoadPipeline] An exception occurred loading pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.LoadPipelineTitle, ex.Message);
                return false;
            }
            finally
            {
                Progress.Clear();
            }
        }


        /// <summary>
        /// Unload pipeline
        /// </summary>
        protected override async Task<bool> UnloadPipelineAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[VideoInterpolate] [UnloadPipeline] Unloading pipeline...");

            try
            {
                await Host.UnloadAsync();
                Logger.LogInformation("[VideoInterpolate] [UnloadPipeline] Pipeline unloaded successfully, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[VideoInterpolate] [UnloadPipeline] An exception occurred unloading pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.UnloadPipelineTitle, ex.Message);
                return false;
            }
        }


        /// <summary>
        /// Execute the pipeline.
        /// </summary>
        protected override async Task ExecuteAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[VideoInterpolate] [Execute] Executing pipeline...");

            try
            {
                await ResultControl.ClearAsync();
                Progress.Clear();
                Statistics.Clear();
                ResultVideo = default;
                CompareVideo = default;
                Statistics.Start();
                CancellationTokenSource = new CancellationTokenSource();

                // Interpolation
                var resultVideo = await InterpolateAsync(_sourceVideo, _options.Multiplier, CancellationTokenSource.Token);

                Statistics.Stop();

                // Result
                ResultVideo = await HistoryService.AddAsync(resultVideo, new InterpolateHistory
                {
                    Multiplier = _options.Multiplier,
                    Source = View.VideoInterpolate,
                    Inputs = HistoryInput.CreateList(HistoryInput.Create(nameof(SourceVideo), _sourceVideo)),
                    FrameRate = resultVideo.FrameRate,
                    OriginalFrameRate = _sourceVideo.FrameRate
                });
                CompareVideo = _sourceVideo;

                Logger.LogInformation("[VideoInterpolate] [Execute] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[VideoInterpolate] [Execute] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[VideoInterpolate] [Execute] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.ExecutePipelineTitle, ex.Message);
            }
            finally
            {
                Progress.Clear();
                CancellationTokenSource?.Dispose();
                CancellationTokenSource = null;
            }
        }


        /// <summary>
        /// Executes the pipeline automation.
        /// </summary>
        protected override async Task ExecuteAutomationAsync()
        {
            IsAutomating = true;
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[VideoInterpolate] [ExecuteAutomation] Executing pipeline...");

            try
            {
                await ResultControl.ClearAsync();
                Progress.Clear();
                AutomationProgress.Clear();
                Statistics.Clear();
                ResultVideo = default;
                CompareVideo = default;
                Statistics.Start();
                CancellationTokenSource = new CancellationTokenSource();

                AutomationProgress.Indeterminate(AppDefault.AutomationStarted);
                var cancellationToken = CancellationTokenSource.Token;
                await foreach (var automationJob in AutomationManager.CreateJobsAsync(AutomationOptions, Options, MediaType.Video, MediaType.Video))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Source
                    SourceVideo = automationJob.VideoStreams[0];
                    var options = automationJob.InterpolateOptions;

                    // Interpolate
                    var resultVideo = await InterpolateAsync(_sourceVideo, options.Multiplier, cancellationToken);

                    // Result
                    ResultVideo = !AutomationOptions.IsHistoryEnabled
                        ? resultVideo
                        : await HistoryService.AddAsync(resultVideo, new InterpolateHistory
                        {
                            Multiplier = options.Multiplier,
                            Source = View.VideoInterpolate,
                            Inputs = HistoryInput.CreateList(HistoryInput.Create(nameof(SourceVideo), _sourceVideo)),
                            FrameRate = resultVideo.FrameRate,
                            OriginalFrameRate = _sourceVideo.FrameRate
                        });

                    CompareVideo = _sourceVideo;

                    // Output
                    await automationJob.SaveAsync(ResultVideo);
                    AutomationProgress.Update(automationJob.Id, automationJob.Count, $"{AppDefault.Automation}: {automationJob.Id}/{automationJob.Count}");
                }

                Statistics.Stop();
                Logger.LogInformation("[VideoInterpolate] [ExecuteAutomation] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[VideoInterpolate] [ExecuteAutomation] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[VideoInterpolate] [ExecuteAutomation] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.ExecuteAutomationTitle, ex.Message);
            }
            finally
            {
                Progress.Clear();
                AutomationProgress.Clear();
                IsAutomating = false;
                CancellationTokenSource?.Dispose();
                CancellationTokenSource = null;
            }
        }


        /// <summary>
        /// Interpolates a video on the host, the frames are streamed through the host as they are read and saved to a temp video.
        /// </summary>
        /// <param name="sourceVideo">The source video.</param>
        /// <param name="multiplier">The frame multiplier.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async Task<VideoInputStream> InterpolateAsync(VideoInputStream sourceVideo, int multiplier, CancellationToken cancellationToken)
        {
            var videoFileName = _mediaService.GetTempFile(MediaType.Video);
            var hostProgress = new SyncProgress<PipelineProgress>(progress =>
            {
                if (progress.Maximum > 0)
                    ProgressCallback.Report(new RunProgress(progress.Value, progress.Maximum));
            });
            var inputFrames = sourceVideo.GetAsync(cancellationToken: cancellationToken);
            var interpolatedFrames = Host.InterpolateVideoStreamAsync(inputFrames, multiplier, sourceVideo.FrameCount, sourceVideo.FrameRate, hostProgress, cancellationToken);
            await interpolatedFrames.SaveAsync(videoFileName, audioSourceFile: sourceVideo.SourceFile, cancellationToken: cancellationToken);
            return await VideoInputStream.CreateAsync(videoFileName);
        }


        /// <summary>
        /// Determines whether this instance can execute.
        /// </summary>
        protected override bool CanExecute()
        {
            return _sourceVideo is not null && Host.IsLoaded && !Host.IsExecuting;
        }


        /// <summary>
        /// Determines whether this process can execute automations.
        /// </summary>
        protected override bool CanExecuteAutomation()
        {
            return Host.IsLoaded && !Host.IsExecuting && AutomationOptions?.IsValid() == true;
        }


        /// <summary>
        /// Cancel the process.
        /// </summary>
        protected override async Task CancelAsync()
        {
            await base.CancelAsync();
            if (Host.IsLoading)
                CurrentPipeline = null;

            await Host.CancelAsync();
        }


        /// <summary>
        /// Determines whether this instance can cancel.
        /// </summary>
        protected override bool CanCancel()
        {
            return base.CanCancel() || Host.CanCancel;
        }


        /// <summary>
        /// Called when interpolation model changed.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="pipeline">The pipeline.</param>
        protected async void SelectedInterpolationChanged(object sender, PipelineModel pipeline)
        {
            IsPipelineLoaded = false;
            CurrentPipeline = pipeline;
            if (pipeline == null)
            {
                await UnloadPipelineAsync();
            }
            else
            {
                IsPipelineLoaded = await LoadPipelineAsync();
            }
        }


        /// <summary>
        /// Called when progress is received from a C# pipeline
        /// </summary>
        /// <param name="progress">The progress.</param>
        protected override void OnProgress(RunProgress progress)
        {
            if (progress.Maximum > 1)
                Progress.Update(progress.Value, progress.Maximum, $"{Default.Frame} {progress.Value}/{progress.Maximum}");
            else
                Progress.Indeterminate($"{AppDefault.RenderingVideo}...");

            Logger.LogDebug("[{View}] [OnProgress] Step: {Value}/{Max}, Elapsed: {Elapsed:c}", ViewName, progress.Value, progress.Maximum, progress.Elapsed);
        }
    }
}