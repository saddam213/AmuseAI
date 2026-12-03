using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Common.Pipeline;
using TensorStack.Common.Tensor;
using TensorStack.Common.Video;
using TensorStack.Media;
using TensorStack.Media.Video;

namespace Amuse.App.Services
{
    public sealed class ExtractService : ServiceBase, IExtractService
    {
        private readonly ILogger _logger;
        private readonly IMediaService _mediaService;
        private readonly IMemoryService _memoryService;
        private readonly BackendHost _host;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private PipelineModel _currentPipeline;
        private CancellationTokenSource _cancellationTokenSource;
        private bool _isLoaded;
        private bool _isLoading;
        private bool _isExecuting;
        private ExtractInputOptions _defaultOptions;

        /// <summary>
        /// Initializes a new instance of the <see cref="ExtractService"/> class.
        /// </summary>
        /// <param name="visionCppService">The Vision.cpp service, its Extract host runs the extractor.</param>
        /// <param name="memoryService">The memory service, the extractor's memory mode leaves room for the models loaded on its device.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="logger">The logger.</param>
        public ExtractService(IVisionCppService visionCppService, IMemoryService memoryService, IMediaService mediaService, ILogger<ExtractService> logger)
        {
            _logger = logger;
            _mediaService = mediaService;
            _memoryService = memoryService;
            _host = visionCppService.Extract;
        }

        /// <summary>
        /// Gets the pipeline.
        /// </summary>
        public PipelineModel Pipeline => _currentPipeline;

        /// <summary>
        /// Gets the default options.
        /// </summary>
        public ExtractInputOptions DefaultOptions => _defaultOptions;

        /// <summary>
        /// Gets a value indicating whether this instance is loaded.
        /// </summary>
        public bool IsLoaded
        {
            get { return _isLoaded; }
            private set { SetProperty(ref _isLoaded, value); }
        }

        /// <summary>
        /// Gets a value indicating whether this instance is loading.
        /// </summary>
        public bool IsLoading
        {
            get { return _isLoading; }
            private set { SetProperty(ref _isLoading, value); NotifyPropertyChanged(nameof(CanCancel)); }
        }

        /// <summary>
        /// Gets a value indicating whether this instance is executing.
        /// </summary>
        public bool IsExecuting
        {
            get { return _isExecuting; }
            private set { SetProperty(ref _isExecuting, value); NotifyPropertyChanged(nameof(CanCancel)); }
        }

        /// <summary>
        /// Gets a value indicating whether this instance can cancel.
        /// </summary>
        public bool CanCancel => _isLoading || _isExecuting;


        /// <summary>
        /// Load the extract pipeline into its backend host.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        public async Task LoadAsync(PipelineModel pipeline)
        {
            var timestamp = Stopwatch.GetTimestamp();
            await _operationLock.WaitAsync();
            try
            {
                IsLoaded = false;
                IsLoading = true;
                using (_cancellationTokenSource = new CancellationTokenSource())
                {
                    await LoadHostAsync(pipeline, _cancellationTokenSource.Token);
                    _logger.LogInformation("[ExtractService] [Load] Extract model loaded, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[ExtractService] [Load] Loading extract model cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ExtractService] [Load] An exception occurred loading extract model, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                throw;
            }
            finally
            {
                IsLoading = false;
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Execute the extractor on an image.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public async Task<ImageTensor> ExecuteAsync(ExtractImageRequest request, IProgress<RunProgress> progressCallback)
        {
            await _operationLock.WaitAsync();
            try
            {
                IsExecuting = true;
                using (_cancellationTokenSource = new CancellationTokenSource())
                {
                    // Extract
                    EnsureLoaded();
                    return await _host.ExtractImageAsync(request.Image, request.Options, true, CreateHostProgress(progressCallback));
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[ExtractService] [Execute] Image extract cancelled.");
                throw;
            }
            catch (Exception ex) when (!_host.IsLoaded)
            {
                _logger.LogError(ex, "[ExtractService] [Execute] Extract failed, the extract host was stopped.");
                ClearState();
                throw;
            }
            finally
            {
                IsExecuting = false;
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Execute the extractor on a video, the frames are streamed through the host.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public async Task<VideoInputStream> ExecuteAsync(ExtractVideoRequest request, IProgress<RunProgress> progressCallback)
        {
            await _operationLock.WaitAsync();
            try
            {
                IsExecuting = true;
                var videoFileName = _mediaService.GetTempFile(MediaType.Video);
                using (_cancellationTokenSource = new CancellationTokenSource())
                {
                    var cancellationToken = _cancellationTokenSource.Token;
                    var model = EnsureLoaded();

                    // Video frames have no alpha channel
                    var isTransparentSupported = model.Type != ExtractorType.Background;

                    // Extract, the frames are streamed through the host
                    var inputFrames = request.VideoStream.GetAsync(cancellationToken: cancellationToken);
                    var extractedFrames = _host.ExtractVideoStreamAsync(inputFrames, request.Options, isTransparentSupported, null, cancellationToken);
                    var resultFrames = ReportProgressAsync(extractedFrames, request.VideoStream.FrameCount, progressCallback, cancellationToken);
                    var audioSourceFile = request.VideoStream.HasAudio ? request.VideoStream.SourceFile : null;
                    await resultFrames.SaveAsync(videoFileName, audioSourceFile: audioSourceFile, cancellationToken: cancellationToken);
                    return await VideoInputStream.CreateAsync(videoFileName);
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[ExtractService] [Execute] Video extract cancelled.");
                throw;
            }
            catch (Exception ex) when (!_host.IsLoaded)
            {
                _logger.LogError(ex, "[ExtractService] [Execute] Extract failed, the extract host was stopped.");
                ClearState();
                throw;
            }
            finally
            {
                IsExecuting = false;
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Cancel the running task (Load or Execute)
        /// </summary>
        public async Task CancelAsync()
        {
            await _cancellationTokenSource.SafeCancelAsync();
            await _host.CancelAsync();
        }


        /// <summary>
        /// Unload the pipeline
        /// </summary>
        public async Task UnloadAsync()
        {
            // Interrupt a running load or execute, then wait for it to finish
            await CancelAsync();
            await _operationLock.WaitAsync();
            try
            {
                await UnloadHostAsync();
                IsLoaded = false;
                IsLoading = false;
                IsExecuting = false;
            }
            finally
            {
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Loads the extract model into the extract host
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async Task LoadHostAsync(PipelineModel pipeline, CancellationToken cancellationToken)
        {
            // Pipeline
            IsLoaded = false;
            _currentPipeline = pipeline;

            // Load, an extract-only pipeline, the host ignores the view's generate models
            var model = pipeline.ExtractModel;
            var memoryMode = _memoryService.ResolveMemoryMode(model.MemorySize, pipeline.Device, _host);
            _logger.LogInformation("[ExtractService] [Load] Loading extract model {Name}, Backend: {Backend}, Type: {Type}, MemoryMode: {MemoryMode}...", model.Name, model.Backend, model.Type, memoryMode);
            var extractPipeline = new PipelineModel
            {
                Device = pipeline.Device,
                ExtractModel = model,
                ViewType = pipeline.ViewType,
                MemoryMode = memoryMode
            };
            try
            {
                await _host.LoadAsync(pipeline.ViewType, extractPipeline, null);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (Exception)
            {
                await UnloadHostAsync();
                throw;
            }

            // Result
            _defaultOptions = model.DefaultOptions;
            IsLoaded = true;
        }


        /// <summary>
        /// Reports the progress of a frame stream as each frame is returned.
        /// </summary>
        /// <param name="frames">The frames.</param>
        /// <param name="frameCount">The frame count.</param>
        /// <param name="progressCallback">The progress callback.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private static async IAsyncEnumerable<VideoFrame> ReportProgressAsync(IAsyncEnumerable<VideoFrame> frames, int frameCount, IProgress<RunProgress> progressCallback, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var frame in frames.WithCancellation(cancellationToken))
            {
                progressCallback?.Report(new RunProgress(frame.Index, frameCount));
                yield return frame;
            }
        }


        /// <summary>
        /// Creates the host progress of an execute, the host step progress is reported to the execute progress callback.
        /// </summary>
        /// <param name="progressCallback">The execute progress callback.</param>
        private static IProgress<Amuse.Common.PipelineProgress> CreateHostProgress(IProgress<RunProgress> progressCallback)
        {
            if (progressCallback is null)
                return null;

            return new SyncProgress<Amuse.Common.PipelineProgress>(progress =>
            {
                if (progress.Maximum > 0)
                    progressCallback.Report(new RunProgress(progress.Value, progress.Maximum));
            });
        }


        /// <summary>
        /// Gets the loaded extract model.
        /// </summary>
        /// <exception cref="InvalidOperationException">No extract model is loaded</exception>
        private ExtractModel EnsureLoaded()
        {
            if (!_isLoaded || !_host.IsLoaded || _currentPipeline?.ExtractModel is null)
                throw new InvalidOperationException(AppErrors.ExtractModelNotLoaded);

            return _currentPipeline.ExtractModel;
        }


        /// <summary>
        /// Unloads the extract host and clears the loaded model.
        /// </summary>
        private async Task UnloadHostAsync()
        {
            try
            {
                await _host.UnloadAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ExtractService] [Unload] An exception occurred unloading extract model.");
            }
            finally
            {
                ClearState();
            }
        }


        /// <summary>
        /// Clears the loaded model, the host process is stopped.
        /// </summary>
        private void ClearState()
        {
            _currentPipeline = null;
            _defaultOptions = null;
            IsLoaded = false;
        }
    }


    public interface IExtractService
    {
        PipelineModel Pipeline { get; }
        ExtractInputOptions DefaultOptions { get; }
        bool IsLoaded { get; }
        bool IsLoading { get; }
        bool IsExecuting { get; }
        bool CanCancel { get; }
        Task LoadAsync(PipelineModel pipeline);
        Task UnloadAsync();
        Task CancelAsync();
        Task<ImageTensor> ExecuteAsync(ExtractImageRequest options, IProgress<RunProgress> progressCallback);
        Task<VideoInputStream> ExecuteAsync(ExtractVideoRequest options, IProgress<RunProgress> progressCallback);
    }


    public record ExtractImageRequest
    {
        public ImageTensor Image { get; init; }
        public ExtractInputOptions Options { get; init; }
    }


    public record ExtractVideoRequest
    {
        public VideoInputStream VideoStream { get; init; }
        public ExtractInputOptions Options { get; init; }
    }

}
