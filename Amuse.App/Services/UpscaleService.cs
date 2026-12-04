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
    public sealed class UpscaleService : ServiceBase, IUpscaleService
    {
        private readonly ILogger _logger;
        private readonly IMediaService _mediaService;
        private readonly IMemoryService _memoryService;
        private readonly BackendHost _host;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private PipelineModel _currentPipeline;
        private CancellationTokenSource _cancellationTokenSource;
        private int _loadedTileSize;
        private bool _isLoadedUntiled;
        private bool _isLoadDeferred;
        private bool _isLoaded;
        private bool _isLoading;
        private bool _isExecuting;
        private UpscaleInputOptions _defaultOptions;

        /// <summary>
        /// Initializes a new instance of the <see cref="UpscaleService"/> class.
        /// </summary>
        /// <param name="stableDiffusionCppService">The StableDiffusion.cpp service, its Upscale host runs the upscaler.</param>
        /// <param name="memoryService">The memory service, the upscaler's memory mode leaves room for the models loaded on its device.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="logger">The logger.</param>
        public UpscaleService(IStableDiffusionCppService stableDiffusionCppService, IMemoryService memoryService, IMediaService mediaService, ILogger<UpscaleService> logger)
        {
            _logger = logger;
            _mediaService = mediaService;
            _memoryService = memoryService;
            _host = stableDiffusionCppService.Upscale;
        }

        /// <summary>
        /// Gets the model.
        /// </summary>
        public PipelineModel Pipeline => _currentPipeline;

        /// <summary>
        /// Gets the default options.
        /// </summary>
        public UpscaleInputOptions DefaultOptions => _defaultOptions;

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
        /// Load the upscale pipeline into its backend host.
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
                    var defaultOptions = pipeline.UpscaleModel.DefaultOptions;
                    if (IsLoadTileSize(pipeline.UpscaleModel) && !defaultOptions.IsTileEnabled)
                    {
                        await DeferLoadAsync(pipeline);
                        _logger.LogInformation("[UpscaleService] [Load] Upscale model load deferred until the input size is known, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                        return;
                    }

                    // Load
                    var tileSize = defaultOptions?.IsTileEnabled == true ? defaultOptions.TileSize : 0;
                    await LoadHostAsync(pipeline, tileSize, false, _cancellationTokenSource.Token);
                    _logger.LogInformation("[UpscaleService] [Load] Upscale model loaded, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[UpscaleService] [Load] Loading upscale model cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[UpscaleService] [Load] An exception occurred loading upscale model, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                throw;
            }
            finally
            {
                IsLoading = false;
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Execute the upscaler on an image.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public async Task<ImageTensor> ExecuteAsync(UpscaleImageRequest request, IProgress<RunProgress> progressCallback)
        {
            await _operationLock.WaitAsync();
            try
            {
                IsExecuting = true;
                using (_cancellationTokenSource = new CancellationTokenSource())
                {
                    var cancellationToken = _cancellationTokenSource.Token;
                    var model = GetLoadedModel();
                    if (model.IsVideoUpscaler)
                        throw new NotSupportedException(string.Format(AppErrors.UpscaleVideoOnly, model.Name));

                    // Tile size
                    await EnsureTileSizeAsync(request.Options, request.Image.Width, request.Image.Height, cancellationToken);

                    // Upscale
                    return await _host.UpscaleImageAsync(request.Image, request.Options, CreateHostProgress(progressCallback));
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[UpscaleService] [Execute] Image upscale cancelled.");
                throw;
            }
            catch (Exception ex) when (!_host.IsLoaded)
            {
                _logger.LogError(ex, "[UpscaleService] [Execute] Upscale failed, the upscale host was stopped.");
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
        /// Execute the upscaler on a video.
        /// </summary>
        /// <param name="request">The options.</param>
        /// <param name="progressCallback">The progress callback.</param>
        /// <returns>A Task&lt;VideoInputStream&gt; representing the asynchronous operation.</returns>
        public async Task<VideoInputStream> ExecuteAsync(UpscaleVideoRequest request, IProgress<RunProgress> progressCallback)
        {
            await _operationLock.WaitAsync();
            try
            {
                IsExecuting = true;
                var videoFileName = _mediaService.GetTempFile(MediaType.Video);
                using (_cancellationTokenSource = new CancellationTokenSource())
                {
                    var cancellationToken = _cancellationTokenSource.Token;
                    var model = GetLoadedModel();
                    if (model.IsVideoUpscaler)
                    {
                        // Video upscaler, the whole video in one pass
                        var videoSequence = await request.VideoStream.GetSequenceAsync(includeAudio: true, cancellationToken: cancellationToken);
                        var resultVideo = await _host.UpscaleVideoAsync(videoSequence, request.Options, CreateHostProgress(progressCallback));
                        await resultVideo.SaveAsync(videoFileName, cancellationToken);
                        return new VideoInputStream(videoFileName);
                    }

                    // Tile size
                    await EnsureTileSizeAsync(request.Options, request.VideoStream.Width, request.VideoStream.Height, cancellationToken);

                    // Image upscaler, the frames are streamed through the host
                    var inputFrames = request.VideoStream.GetAsync(cancellationToken: cancellationToken);
                    var upscaledFrames = _host.UpscaleVideoStreamAsync(inputFrames, request.Options, null, cancellationToken);
                    var resultFrames = ReportProgressAsync(upscaledFrames, request.VideoStream.FrameCount, progressCallback, cancellationToken);
                    var audioSourceFile = request.VideoStream.HasAudio ? request.VideoStream.SourceFile : null;
                    await resultFrames.SaveAsync(videoFileName, audioSourceFile: audioSourceFile, cancellationToken: cancellationToken);
                    return await VideoInputStream.CreateAsync(videoFileName);
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[UpscaleService] [Execute] Video upscale cancelled.");
                throw;
            }
            catch (Exception ex) when (!_host.IsLoaded)
            {
                _logger.LogError(ex, "[UpscaleService] [Execute] Upscale failed, the upscale host was stopped.");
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
        /// Loads the upscale model into the upscale host
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="tileSize">The tile size, StableDiffusionCpp sets it when the model loads.</param>
        /// <param name="isUntiled">Whether the tile size is a single tile covering the input, tiling disabled.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async Task LoadHostAsync(PipelineModel pipeline, int tileSize, bool isUntiled, CancellationToken cancellationToken)
        {
            // Pipeline
            IsLoaded = false;
            _isLoadDeferred = false;
            _currentPipeline = pipeline;

            // Tile size is a load option for StableDiffusionCpp image upscalers
            var model = pipeline.UpscaleModel;
            var loadModel = model;
            if (IsLoadTileSize(model))
            {
                loadModel = model.DeepClone(model.Id);
                loadModel.DefaultOptions.TileSize = tileSize;
            }

            // Load, upscalers use the backend defaults rather than the view's execution options
            var memoryMode = _memoryService.ResolveMemoryMode(model.MemorySize, pipeline.Device, _host);
            _logger.LogInformation("[UpscaleService] [Load] Loading upscale model {Name}, Backend: {Backend}, MemoryMode: {MemoryMode}, TileSize: {TileSize}...", model.Name, model.Backend, memoryMode, tileSize);
            var upscalePipeline = new PipelineModel
            {
                Device = pipeline.Device,
                UpscaleModel = loadModel,
                ViewType = pipeline.ViewType,
                MemoryMode = memoryMode
            };
            try
            {
                await _host.LoadAsync(pipeline.ViewType, upscalePipeline, null);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (Exception)
            {
                await UnloadHostAsync();
                throw;
            }

            // Result
            _defaultOptions = model.DefaultOptions;
            _loadedTileSize = tileSize;
            _isLoadedUntiled = isUntiled;
            IsLoaded = true;
        }


        /// <summary>
        /// Selects a StableDiffusionCpp image upscaler without starting its host, the untiled tile size
        /// is the input size, so the first execute loads it once at that size.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        private async Task DeferLoadAsync(PipelineModel pipeline)
        {
            // Unload
            await UnloadHostAsync();

            // Result, an untiled zero tile size is reloaded by the first execute
            _currentPipeline = pipeline;
            _defaultOptions = pipeline.UpscaleModel.DefaultOptions;
            _loadedTileSize = 0;
            _isLoadedUntiled = true;
            _isLoadDeferred = true;
            IsLoaded = true;
        }


        /// <summary>
        /// Reloads a StableDiffusionCpp image upscaler when the requested tile size cannot use the loaded one.
        /// </summary>
        /// <param name="options">The upscale options.</param>
        /// <param name="width">The input width.</param>
        /// <param name="height">The input height.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async Task EnsureTileSizeAsync(UpscaleInputOptions options, int width, int height, CancellationToken cancellationToken)
        {
            var pipeline = _currentPipeline;
            if (options is null || !IsLoadTileSize(pipeline.UpscaleModel))
                return;

            int tileSize;
            bool isUntiled;
            if (options.IsTileEnabled)
            {
                // Tiling enabled, the requested tile size
                tileSize = Math.Max(0, options.TileSize);
                isUntiled = false;
                if (!_isLoadedUntiled && tileSize == _loadedTileSize)
                    return;
            }
            else
            {
                // Tiling disabled, a single tile covering the input, a loaded tile at least as large is reused
                var inputSize = Math.Max(width, height);
                if (_isLoadedUntiled && _loadedTileSize >= inputSize)
                    return;

                tileSize = _isLoadedUntiled ? Math.Max(inputSize, _loadedTileSize) : inputSize;
                isUntiled = true;
            }

            var timestamp = Stopwatch.GetTimestamp();
            _logger.LogInformation("[UpscaleService] [Execute] Tile size changed from {OldTileSize} to {TileSize}, reloading upscale model...", _loadedTileSize, tileSize);
            await LoadHostAsync(pipeline, tileSize, isUntiled, cancellationToken);
            _logger.LogInformation("[UpscaleService] [Execute] Upscale model reloaded, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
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
        /// Gets the loaded upscale model.
        /// </summary>
        /// <exception cref="InvalidOperationException">No upscale model is loaded</exception>
        private UpscaleModel GetLoadedModel()
        {
            if (!_isLoaded || (!_host.IsLoaded && !_isLoadDeferred) || _currentPipeline?.UpscaleModel is null)
                throw new InvalidOperationException(AppErrors.UpscaleModelNotLoaded);

            return _currentPipeline.UpscaleModel;
        }


        /// <summary>
        /// Determines whether the tile size is set when the model loads, StableDiffusionCpp image upscalers.
        /// </summary>
        /// <param name="model">The model.</param>
        private static bool IsLoadTileSize(UpscaleModel model)
        {
            return model is not null
                && model.DefaultOptions is not null
                && model.Backend == BackendType.StableDiffusionCpp
                && !model.IsDiffusionUpscaler;
        }


        /// <summary>
        /// Unloads the upscale host and clears the loaded model.
        /// </summary>
        private async Task UnloadHostAsync()
        {
            try
            {
                await _host.UnloadAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[UpscaleService] [Unload] An exception occurred unloading upscale model.");
            }
            finally
            {
                ClearState();
            }
        }


        /// <summary>
        /// Clears the loaded model, the host process is stopped or was never started.
        /// </summary>
        private void ClearState()
        {
            _currentPipeline = null;
            _defaultOptions = null;
            _loadedTileSize = 0;
            _isLoadedUntiled = false;
            _isLoadDeferred = false;
            IsLoaded = false;
        }
    }


    public interface IUpscaleService
    {
        PipelineModel Pipeline { get; }
        UpscaleInputOptions DefaultOptions { get; }
        bool IsLoaded { get; }
        bool IsLoading { get; }
        bool IsExecuting { get; }
        bool CanCancel { get; }
        Task LoadAsync(PipelineModel pipeline);
        Task UnloadAsync();
        Task CancelAsync();
        Task<ImageTensor> ExecuteAsync(UpscaleImageRequest options, IProgress<RunProgress> progressCallback);
        Task<VideoInputStream> ExecuteAsync(UpscaleVideoRequest options, IProgress<RunProgress> progressCallback);
    }


    public record UpscaleImageRequest
    {
        public ImageTensor Image { get; set; }
        public UpscaleInputOptions Options { get; set; }
    }


    public record UpscaleVideoRequest
    {
        public VideoInputStream VideoStream { get; set; }
        public UpscaleInputOptions Options { get; set; }
    }

}
