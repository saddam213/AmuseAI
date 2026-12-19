using Amuse.Common;
using Amuse.Common.Config;
using Amuse.Common.Message;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Common.Pipeline;
using TensorStack.FastFlowLM;
using PipelineProgress = Amuse.Common.PipelineProgress;

namespace Amuse.Host.FastFlowLM
{
    public sealed class HostServer : PipelineServer
    {
        private readonly IProgress<IRunProgress> _progressCallback;
        private PipelineCreateOptions _options;
        private PipelineLoadOptions _pipelineOptions;
        private FastFlowLMPipeline _pipeline;

        /// <summary>
        /// Initializes a new instance of the <see cref="HostServer"/> class.
        /// </summary>
        /// <param name="channelConfig">The channel configuration.</param>
        /// <param name="logger">The logger.</param>
        public HostServer(ServerConfig channelConfig, ILogger logger)
            : base(channelConfig, logger)
        {
            _progressCallback = new SyncProgress<IRunProgress>(UpdateProgress);
        }


        /// <summary>
        /// Called when the Channel is opened.
        /// </summary>
        /// <returns>Task.</returns>
        protected override Task ChannelOpenedAsync()
        {
            return Task.CompletedTask;
        }


        /// <summary>
        /// Called when the Channel is closed.
        /// </summary>
        protected override Task ChannelClosedAsync()
        {
            if (_pipeline != null)
                _pipeline.Dispose();

            return Task.CompletedTask;
        }


        /// <summary>
        /// Create Pipeline
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task CreatePipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var timestamp = Stopwatch.GetTimestamp();
                var configuration = new BackendConfig
                {
                    Name = request.CreateOptions.Environment,
                    Requirements = request.CreateOptions.Requirements,
                    Directory = request.CreateOptions.Directory
                };

                var installManager = new FastFlowLMBackend(configuration, _progressCallback, Logger);
                if (!await installManager.SetupAsync(request.CreateOptions.Status))
                    throw new Exception($"Failed to Install FastFlowLM {request.CreateOptions.HostVersion}");

                _options = request.CreateOptions;
                Logger.LogInformation("[AmuseHost] [PipelineServer] [CreatePipeline] Environment created, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await SendResponse(cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [CreatePipeline] An exception occurred creating environment.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Loads the pipeline
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task LoadPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await SendLoadingProgress("Initialize");
                _pipelineOptions = request.LoadOptions;

                var backendDirectory = Path.Combine(_options.Directory, _options.Environment);
                _pipeline ??= new FastFlowLMPipeline(backendDirectory, _progressCallback, Logger);
                await _pipeline.LoadAsync(_pipelineOptions.CreateLoadOptions(), cancellationToken);

                await SendResponse(cancellationToken);
            }
            catch (Exception ex)
            {
                _pipeline?.Unload();
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [LoadPipeline] An exception occurred loading pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Reload the pipeline
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task ReloadPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await SendLoadingProgress("Components");
                _pipelineOptions.ProcessType = request.ReloadOptions.ProcessType;
                _pipelineOptions.LoraAdapters = request.ReloadOptions.LoraAdapters;
                await SendResponse(cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [ReloadPipeline] An exception occurred reloading pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Unloads the pipeline
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task UnloadPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                _pipeline?.Unload();
                await SendResponse(cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [UnloadPipeline] An exception occurred unloading pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Runs the pipeline
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task RunPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await SendLoadingProgress(request.RunOptions.ImageOptions != null ? "Components" : "Transformer");
                using (PipelineCancellation = new CancellationTokenSource())
                {
                    ReadTensorRequest(request);

                    if (request.RunOptions.ImageOptions != null)
                    {
                        // Image
                        ThrowIfNotImagePipeline();
                        var options = request.RunOptions.ImageOptions;
                        var imageOptions = options.CreateImageOptions(_pipelineOptions, Logger);
                        if (_pipelineOptions.ProcessType == ProcessType.ImageInpaint)
                        {
                            // Inpaint and outpaint
                            var generator = new ImageEditGenerator(_pipeline, Logger);
                            var editOptions = new ImageEditOptions(_pipelineOptions.Pipeline != PipelineType.IdeogramPipeline, options.EnableMaskEdit, options.MaskGrow, options.MaskFeather, options.PosX, options.PosY, options.ImageWidth, options.ImageHeight);
                            var editResult = await generator.GenerateAsync(imageOptions, editOptions, PipelineCancellation.Token);
                            await SendTensorResponse(cancellationToken, editResult);
                        }
                        else
                        {
                            var imageResult = await _pipeline.GenerateImageAsync(imageOptions, PipelineCancellation.Token);
                            await SendTensorResponse(cancellationToken, imageResult);
                        }
                    }
                    else if (request.RunOptions.AudioOptions != null)
                    {
                        // Audio
                        if (!_pipeline.IsAudioModel)
                            throw new NotSupportedException("The loaded FastFlowLM model does not make audio.");

                        var audioResult = await _pipeline.GenerateAudioAsync(request.RunOptions.AudioOptions.CreateAudioOptions(_pipelineOptions), PipelineCancellation.Token);
                        await SendTensorResponse(cancellationToken, audioResult);
                    }
                    else if (request.RunOptions.VideoOptions != null)
                    {
                        // Video
                        if (!_pipeline.IsVideoModel)
                            throw new NotSupportedException("The loaded FastFlowLM model does not make video.");

                        var videoResult = await _pipeline.GenerateVideoAsync(request.RunOptions.VideoOptions.CreateVideoOptions(_pipelineOptions, Logger), PipelineCancellation.Token);
                        await SendTensorResponse(cancellationToken, videoResult);
                    }
                    else if (request.RunOptions.TextOptions != null)
                    {
                        // Text
                        var textResult = _pipeline.IsTranscriptionModel
                            ? await _pipeline.TranscribeAsync(request.RunOptions.TextOptions.CreateTranscribeOptions(true), PipelineCancellation.Token)
                            : await _pipeline.GenerateTextAsync(request.RunOptions.TextOptions.CreateTextOptions(), PipelineCancellation.Token);
                        await SendTensorResponse(cancellationToken, textResult);
                    }
                    else
                    {
                        throw new NotSupportedException("FastFlowLM only supports text, image, audio and video requests.");
                    }
                }
            }
            catch (OperationCanceledException ex)
            {
                Logger.LogInformation("[AmuseHost] [PipelineServer] [RunPipeline] {Message}", ex.Message);
                await SendException(ex, cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [RunPipeline] An exception occurred running pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Runs a pipeline stream, live speech recognition takes audio chunks and returns the text as it is recognised.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="input">The items streamed from the client.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override IAsyncEnumerable<PipelineStreamItem> RunPipelineStreamAsync(PipelineRequest request, IAsyncEnumerable<PipelineStreamItem> input, CancellationToken cancellationToken)
        {
            if (request.RunOptions.TextOptions != null)
                return GenerateTextStreamAsync(request.RunOptions.TextOptions, input, cancellationToken);

            throw new NotSupportedException("The stream request is not supported by FastFlowLM.");
        }


        /// <summary>
        /// Recognises the audio chunks streamed from the client, returning the text as it is recognised.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="input">The audio chunks streamed from the client.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async IAsyncEnumerable<PipelineStreamItem> GenerateTextStreamAsync(GenerateTextOptions options, IAsyncEnumerable<PipelineStreamItem> input, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (_pipeline == null || !_pipeline.IsTranscriptionModel)
                throw new Exception("Live speech recognition requires a speech recognition model to be loaded.");

            var index = 0;
            var timestamp = Stopwatch.GetTimestamp();
            var inputAudio = CreateAudioChunksAsync(input, cancellationToken);
            await foreach (var text in _pipeline.GenerateTextStreamAsync(options.CreateTranscribeOptions(false), inputAudio, cancellationToken))
            {
                yield return new PipelineStreamItem { Index = index++, Text = text };
            }
            Logger.LogInformation("[AmuseHost] [PipelineServer] [RunStream] Text stream complete, Results: {Results}, Elapsed: {Elapsed:c}", index, Stopwatch.GetElapsedTime(timestamp));
        }


        /// <summary>
        /// Throws if the loaded model is not an image model.
        /// </summary>
        private void ThrowIfNotImagePipeline()
        {
            if (_pipeline == null || !_pipeline.IsImageModel)
                throw new Exception("Generate image requires an image model to be loaded.");
        }


        /// <summary>
        /// Updates the progress.
        /// </summary>
        /// <param name="progress">The progress.</param>
        private void UpdateProgress(IRunProgress progress)
        {
            if (progress is TensorStack.Common.Pipeline.PipelineProgress pipelineProgress)
            {
                EnqueueProgress(pipelineProgress.ToProgress());
            }
        }


        /// <summary>
        /// Sends the loading progress, the app shows the localized message of the subkey.
        /// </summary>
        /// <param name="subkey">The subkey.</param>
        private async Task SendLoadingProgress(string subkey)
        {
            await QueueProgress(new PipelineProgress { Key = "Load", Subkey = subkey });
        }

    }
}
