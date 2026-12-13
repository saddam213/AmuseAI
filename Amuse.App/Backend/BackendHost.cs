using Amuse.App.Common;
using Amuse.App.Dialogs;
using Amuse.App.Resources;
using Amuse.App.Services;
using Amuse.App.Tools;
using Amuse.App.Views;
using Amuse.Common;
using Amuse.Common.Config;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Common.Tensor;
using TensorStack.Common.Video;
using TensorStack.Media.Audio;
using TensorStack.Media.Video;
using TensorStack.WPF.Image;
using TensorStack.WPF.Services;

namespace Amuse.App.Runtime
{
    /// <summary>
    /// One role of a backend, it runs at most one host process with one model loaded
    /// </summary>
    public sealed class BackendHost : ServiceBase
    {
        private readonly ILogger _logger;
        private readonly Settings _settings;
        private readonly IMediaService _mediaService;
        private readonly IEnvironmentService _environmentService;
        private readonly IPreviewService _previewService;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _loadLock = new SemaphoreSlim(1, 1);
        private BackendClient _client;
        private CancellationTokenSource _loadCancellation;
        private PipelineModel _pipeline;
        private bool _isLoaded;
        private bool _isLoading;
        private bool _isExecuting;
        private bool _isCanceling;

        /// <summary>
        /// Initializes a new instance of the <see cref="BackendHost"/> class.
        /// </summary>
        /// <param name="ownerType">The owner type, how the access requests tell this host apart from the others.</param>
        /// <param name="backend">The backend.</param>
        /// <param name="serverType">The host executable.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="environmentService">The environment service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="previewService">The preview service, null when the host has no diffusion previews.</param>
        /// <param name="logger">The logger.</param>
        public BackendHost(ModelOwnerType ownerType, BackendType backend, ServerType serverType, Settings settings, IEnvironmentService environmentService, IMediaService mediaService, IPreviewService previewService, ILogger logger)
        {
            OwnerType = ownerType;
            Backend = backend;
            ServerType = serverType;
            _logger = logger;
            _settings = settings;
            _mediaService = mediaService;
            _environmentService = environmentService;
            _previewService = previewService;
        }

        public ModelOwnerType OwnerType { get; }
        public BackendType Backend { get; }
        public ServerType ServerType { get; }
        public GenerateDefaultOptions DefaultOptions => _client?.DefaultOptions;

        public PipelineModel Pipeline
        {
            get { return _pipeline; }
            private set { SetProperty(ref _pipeline, value); }
        }

        public bool IsLoaded
        {
            get { return _isLoaded; }
            private set { SetProperty(ref _isLoaded, value); }
        }

        public bool IsLoading
        {
            get { return _isLoading; }
            private set { SetProperty(ref _isLoading, value); NotifyPropertyChanged(nameof(CanCancel)); }
        }

        public bool IsExecuting
        {
            get { return _isExecuting; }
            private set { SetProperty(ref _isExecuting, value); NotifyPropertyChanged(nameof(CanCancel)); }
        }

        public bool IsCanceling
        {
            get { return _isCanceling; }
            private set { SetProperty(ref _isCanceling, value); NotifyPropertyChanged(nameof(CanCancel)); }
        }

        public bool CanCancel => _isLoading || _isExecuting;


        /// <summary>
        /// Loads the pipeline.
        /// </summary>
        /// <param name="view">The view that loads the pipeline.</param>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public async Task LoadAsync(View view, PipelineModel pipeline, IProgress<PipelineProgress> progressCallback)
        {
            await _loadLock.WaitAsync();
            try
            {
                await LoadPipelineAsync(view, pipeline, progressCallback);
            }
            finally
            {
                _loadLock.Release();
            }
        }


        /// <summary>
        /// Loads the pipeline.
        /// </summary>
        /// <param name="view">The view that loads the pipeline.</param>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="progressCallback">The progress callback.</param>
        private async Task LoadPipelineAsync(View view, PipelineModel pipeline, IProgress<PipelineProgress> progressCallback)
        {
            CancellationToken cancellationToken;
            await _operationLock.WaitAsync();
            try
            {
                if (_isLoaded && _client is not null && !_pipeline.IsLoadRequired(pipeline))
                {
                    await ReuseAsync(pipeline, progressCallback);
                    return;
                }

                IsLoaded = false;
                IsLoading = true;
                IsCanceling = false;
                await StopClientAsync();
                Pipeline = pipeline;
                _loadCancellation?.Dispose();
                _loadCancellation = new CancellationTokenSource();
                cancellationToken = _loadCancellation.Token;
            }
            finally
            {
                _operationLock.Release();
            }

            var timestamp = Stopwatch.GetTimestamp();
            try
            {
                var startInfo = await CreateStartInfoAsync(pipeline) ?? throw new OperationCanceledException();
                await _operationLock.WaitAsync();
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    _client = new BackendClient(_settings, _mediaService, _logger);
                    await _client.LoadAsync(pipeline, startInfo.ClientConfig, startInfo.CreateOptions, progressCallback);
                    await LoadPreviewAsync(pipeline);
                    IsLoaded = true;
                    _logger.LogInformation("[BackendHost] [Load] {Owner} host loaded, View: {View}, InstanceId: {InstanceId}, Elapsed: {Elapsed:c}", OwnerType, view, startInfo.ClientConfig.InstanceId, Stopwatch.GetElapsedTime(timestamp));
                }
                finally
                {
                    _operationLock.Release();
                }
            }
            catch (Exception)
            {
                await UnloadPreviewAsync();
                DisposeClient();
                Pipeline = null;
                throw;
            }
            finally
            {
                IsLoading = false;
                IsCanceling = false;
            }
        }


        /// <summary>
        /// Unloads the pipeline and stops the host process
        /// </summary>
        public async Task UnloadAsync()
        {
            await CancelAsync();
            await _operationLock.WaitAsync();
            try
            {
                await StopClientAsync();
                Pipeline = null;
                IsLoaded = false;
                IsLoading = false;
                IsExecuting = false;
                IsCanceling = false;
            }
            finally
            {
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Cancels the running load or execute.
        /// </summary>
        public async Task CancelAsync()
        {
            try
            {
                IsCanceling = true;
                await _loadCancellation.SafeCancelAsync();
                var client = _client;
                if (client is not null)
                    await client.CancelAsync();
            }
            catch (Exception)
            {
                // Process may already have ended
            }
        }


        /// <summary>
        /// Kills the host process, a load that is running stays loading until it has unwound, so another load cannot start over it.
        /// </summary>
        public async Task StopAsync()
        {
            try
            {
                await _loadCancellation.SafeCancelAsync();
                await UnloadPreviewAsync();
                var client = _client;
                if (client is not null)
                    await client.StopAsync();
            }
            catch (Exception)
            {
                // Process may already have ended
            }
            finally
            {
                IsLoaded = false;
                IsExecuting = false;
                IsCanceling = false;
                DisposeClient();
            }
        }


        /// <summary>
        /// Generates an image.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public Task<ImageTensor> GenerateImageAsync(GenerateInputOptions options, IProgress<PipelineProgress> progressCallback)
        {
            return ExecuteAsync(client => client.GenerateImageAsync(options), progressCallback);
        }


        /// <summary>
        /// Generates a video.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public Task<VideoInputStream> GenerateVideoAsync(GenerateInputOptions options, IProgress<PipelineProgress> progressCallback)
        {
            return ExecuteAsync(client => client.GenerateVideoAsync(options), progressCallback);
        }


        /// <summary>
        /// Generates audio.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public Task<AudioInputStream> GenerateAudioAsync(GenerateInputOptions options, IProgress<PipelineProgress> progressCallback)
        {
            return ExecuteAsync(client => client.GenerateAudioAsync(options), progressCallback);
        }


        /// <summary>
        /// Generates text.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="tools">The tools the model can call, empty for none.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public Task<TextResult> GenerateTextAsync(GenerateInputOptions options, IReadOnlyList<ToolCallBase> tools, IProgress<PipelineProgress> progressCallback)
        {
            return ExecuteAsync(client => client.GenerateTextAsync(options, tools), progressCallback);
        }


        /// <summary>
        /// Generates text from live audio, the text is returned as it is recognised.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="inputAudio">The audio chunks.</param>
        /// <param name="progressCallback">The progress callback.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public IAsyncEnumerable<string> GenerateTextStreamAsync(GenerateInputOptions options, IAsyncEnumerable<AudioTensor> inputAudio, IProgress<PipelineProgress> progressCallback, CancellationToken cancellationToken = default)
        {
            return StreamAsync(client => client.GenerateTextStreamAsync(options, inputAudio, cancellationToken), progressCallback, cancellationToken);
        }


        /// <summary>
        /// Upscales an image.
        /// </summary>
        /// <param name="inputImage">The input image.</param>
        /// <param name="options">The upscale options.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public Task<ImageTensor> UpscaleImageAsync(ImageTensor inputImage, UpscaleInputOptions options, IProgress<PipelineProgress> progressCallback)
        {
            return ExecuteAsync(client => client.UpscaleImageAsync(inputImage, options), progressCallback);
        }


        /// <summary>
        /// Upscales a whole video in one pass, video upscalers.
        /// </summary>
        /// <param name="inputVideo">The input video.</param>
        /// <param name="options">The upscale options.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public Task<VideoSequence> UpscaleVideoAsync(VideoSequence inputVideo, UpscaleInputOptions options, IProgress<PipelineProgress> progressCallback)
        {
            return ExecuteAsync(client => client.UpscaleVideoAsync(inputVideo, options), progressCallback);
        }


        /// <summary>
        /// Upscales a video frame stream with an image upscaler, the frames are returned as they are upscaled.
        /// </summary>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="options">The upscale options.</param>
        /// <param name="progressCallback">The progress callback.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public IAsyncEnumerable<VideoFrame> UpscaleVideoStreamAsync(IAsyncEnumerable<VideoFrame> inputFrames, UpscaleInputOptions options, IProgress<PipelineProgress> progressCallback, CancellationToken cancellationToken = default)
        {
            return StreamAsync(client => client.UpscaleVideoStreamAsync(inputFrames, options, cancellationToken), progressCallback, cancellationToken);
        }


        /// <summary>
        /// Extracts an image.
        /// </summary>
        /// <param name="inputImage">The input image.</param>
        /// <param name="options">The extract options.</param>
        /// <param name="isTransparentSupported">Whether a transparent result is supported, background extractors.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public Task<ImageTensor> ExtractImageAsync(ImageTensor inputImage, ExtractInputOptions options, bool isTransparentSupported, IProgress<PipelineProgress> progressCallback)
        {
            return ExecuteAsync(client => client.ExtractImageAsync(inputImage, options, isTransparentSupported), progressCallback);
        }


        /// <summary>
        /// Creates the mask of the object at a point or in a box.
        /// </summary>
        /// <param name="inputImage">The input image.</param>
        /// <param name="x">The point or box left.</param>
        /// <param name="y">The point or box top.</param>
        /// <param name="width">The box width, 0 for a point.</param>
        /// <param name="height">The box height, 0 for a point.</param>
        public Task<ImageTensor> SegmentImageAsync(ImageTensor inputImage, int x, int y, int width, int height)
        {
            return ExecuteAsync(client => client.SegmentImageAsync(inputImage, x, y, width, height), null);
        }


        /// <summary>
        /// Extracts a video frame stream, the frames are returned as they are extracted.
        /// </summary>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="options">The extract options.</param>
        /// <param name="isTransparentSupported">Whether a transparent result is supported, background extractors.</param>
        /// <param name="progressCallback">The progress callback.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public IAsyncEnumerable<VideoFrame> ExtractVideoStreamAsync(IAsyncEnumerable<VideoFrame> inputFrames, ExtractInputOptions options, bool isTransparentSupported, IProgress<PipelineProgress> progressCallback, CancellationToken cancellationToken = default)
        {
            return StreamAsync(client => client.ExtractVideoStreamAsync(inputFrames, options, isTransparentSupported, cancellationToken), progressCallback, cancellationToken);
        }


        /// <summary>
        /// Interpolates a video frame stream, the frames are returned as they are interpolated.
        /// </summary>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="multiplier">The frame multiplier.</param>
        /// <param name="frameCount">The input frame count.</param>
        /// <param name="frameRate">The input frame rate.</param>
        /// <param name="progressCallback">The progress callback.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public IAsyncEnumerable<VideoFrame> InterpolateVideoStreamAsync(IAsyncEnumerable<VideoFrame> inputFrames, int multiplier, int frameCount, float frameRate, IProgress<PipelineProgress> progressCallback, CancellationToken cancellationToken = default)
        {
            return StreamAsync(client => client.InterpolateVideoStreamAsync(inputFrames, multiplier, frameCount, frameRate, cancellationToken), progressCallback, cancellationToken);
        }


        /// <summary>
        /// Generates the preview image of a diffusion step, null when the host has no previews.
        /// </summary>
        /// <param name="progress">The progress.</param>
        public async Task<ImageInput> GeneratePreviewAsync(PipelineProgress progress)
        {
            if (_previewService is null || progress.Tensors.IsNullOrEmpty())
                return default;

            return await _previewService.GenerateAsync(progress.Tensors[0]);
        }


        /// <summary>
        /// Reuses the running process for the same model, a reload sends the changed options, an update only takes the new pipeline.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="progressCallback">The progress callback.</param>
        private async Task ReuseAsync(PipelineModel pipeline, IProgress<PipelineProgress> progressCallback)
        {
            if (!_pipeline.IsReloadRequired(pipeline))
            {
                await _client.UpdateAsync(pipeline);
                Pipeline = pipeline;
                return;
            }

            IsLoaded = false;
            IsLoading = true;
            IsCanceling = false;
            try
            {
                Pipeline = pipeline;
                await _client.ReloadAsync(pipeline, progressCallback);
                IsLoaded = true;
            }
            catch (Exception)
            {
                await UnloadPreviewAsync();
                DisposeClient();
                Pipeline = null;
                throw;
            }
            finally
            {
                IsLoading = false;
                IsCanceling = false;
            }
        }


        /// <summary>
        /// Runs an operation on the host process, the process is stopped when the operation fails other than by a cancel.
        /// </summary>
        /// <typeparam name="T">The result type.</typeparam>
        /// <param name="operation">The operation.</param>
        /// <param name="progressCallback">The progress callback.</param>
        private async Task<T> ExecuteAsync<T>(Func<BackendClient, Task<T>> operation, IProgress<PipelineProgress> progressCallback)
        {
            await _operationLock.WaitAsync();
            try
            {
                IsExecuting = true;
                IsCanceling = false;
                var client = _client ?? throw new InvalidOperationException(AppErrors.PipelineClosedUnexpectedly);
                client.ProgressCallback = progressCallback;
                return await operation(client);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                await StopAsync();
                throw;
            }
            finally
            {
                IsExecuting = false;
                IsCanceling = false;
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Runs a stream on the host process, the host is held for the whole stream, it is stopped when the stream fails other than by a cancel.
        /// </summary>
        /// <typeparam name="T">The item type.</typeparam>
        /// <param name="operation">The stream operation.</param>
        /// <param name="progressCallback">The progress callback.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async IAsyncEnumerable<T> StreamAsync<T>(Func<BackendClient, IAsyncEnumerable<T>> operation, IProgress<PipelineProgress> progressCallback, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                IsExecuting = true;
                IsCanceling = false;
                var client = _client ?? throw new InvalidOperationException(AppErrors.PipelineClosedUnexpectedly);
                client.ProgressCallback = progressCallback;
                var results = operation(client).GetAsyncEnumerator(cancellationToken);
                try
                {
                    while (true)
                    {
                        try
                        {
                            if (!await results.MoveNextAsync())
                                break;
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception)
                        {
                            await StopAsync();
                            throw;
                        }
                        yield return results.Current;
                    }
                }
                finally
                {
                    await results.DisposeAsync();
                }
            }
            finally
            {
                IsExecuting = false;
                IsCanceling = false;
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Gets the environment and the host configuration for the pipeline, the environment dialog installs or updates it when required.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <returns>The start info, null when the install or update was cancelled.</returns>
        private async Task<StartInfo> CreateStartInfoAsync(PipelineModel pipeline)
        {
            var environment = _environmentService.GetEnvironment(pipeline.Device, Backend, pipeline.PipelineType);
            if (!(environment.Status == BackendStatus.Create || environment.Status == BackendStatus.Load) || !_environmentService.Exists(environment))
            {
                var environmentDialog = DialogService.GetDialog<EnvironmentDialog>();
                if (environment.Status == BackendStatus.Update)
                {
                    if (!await environmentDialog.UpdateAsync(environment, pipeline))
                        return null;
                }
                else
                {
                    if (!await environmentDialog.CreateAsync(environment, true, pipeline))
                        return null;

                    environment = environmentDialog.Environment;
                }
            }

            var createOptions = _environmentService.CreatePipelineOptions(environment);
            if (Backend == BackendType.AudioCpp)
            {
                createOptions.Variables["TMP"] = _settings.DirectoryTemp;
                createOptions.Variables["TEMP"] = _settings.DirectoryTemp;
            }

            var clientConfig = new ClientConfig
            {
                ServerPath = App.DirectoryServer,
                ServerType = ServerType,
                InstanceId = ServerConfig.CreateInstanceId(OwnerType.ToString()),
                IsDebugMode = _settings.IsServerDebugEnabled,
                ServerVariables = createOptions.Variables
            };
            return new StartInfo(clientConfig, createOptions);
        }


        /// <summary>
        /// Unloads the pipeline from the host process and stops it.
        /// </summary>
        private async Task StopClientAsync()
        {
            await UnloadPreviewAsync();
            var client = _client;
            if (client is null)
                return;

            try
            {
                await client.UnloadAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[BackendHost] [Unload] An exception occurred unloading the {Owner} host.", OwnerType);
            }
            finally
            {
                DisposeClient();
            }
        }


        /// <summary>
        /// Loads the preview model for the pipeline.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        private async Task LoadPreviewAsync(PipelineModel pipeline)
        {
            if (_previewService is null)
                return;

            await _previewService.LoadAsync(pipeline);
        }


        /// <summary>
        /// Unloads the preview model.
        /// </summary>
        private async Task UnloadPreviewAsync()
        {
            if (_previewService is null)
                return;

            await _previewService.UnloadAsync();
        }


        /// <summary>
        /// Disposes the client of the host process.
        /// </summary>
        private void DisposeClient()
        {
            _client?.Dispose();
            _client = null;
        }


        /// <summary>
        /// The environment configuration a host process starts with.
        /// </summary>
        /// <param name="ClientConfig">The client configuration.</param>
        /// <param name="CreateOptions">The options the host creates its environment with.</param>
        private sealed record StartInfo(ClientConfig ClientConfig, PipelineCreateOptions CreateOptions);
    }
}
