using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Services;
using Amuse.App.Tools;
using Amuse.Common;
using Amuse.Common.Config;
using Amuse.Common.Message;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Common.Tensor;
using TensorStack.Common.Video;
using TensorStack.LLM.Tools;
using TensorStack.Media;
using TensorStack.Media.Audio;
using TensorStack.Media.Video;
using TensorStack.WPF.Image;

namespace Amuse.App.Runtime
{
    /// <summary>
    /// One backend host process with the pipeline loaded in it, a new client is created for every process a <see cref="BackendHost"/> starts.
    /// </summary>
    public sealed class BackendClient
    {
        private PipelineClient _loadingClient;

        /// <summary>
        /// Initializes a new instance of the <see cref="BackendClient"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="logger">The logger.</param>
        public BackendClient(Settings settings, IMediaService mediaService, ILogger logger)
        {
            Logger = logger;
            Settings = settings;
            MediaService = mediaService;
        }

        public PipelineModel Pipeline { get; private set; }
        public GenerateDefaultOptions DefaultOptions { get; private set; }
        public IProgress<PipelineProgress> ProgressCallback { get; set; }
        private ILogger Logger { get; }
        private Settings Settings { get; }
        private IMediaService MediaService { get; }
        private PipelineClient PipelineClient { get; set; }
        private CancellationTokenSource CancellationTokenSource { get; set; }


        /// <summary>
        /// Load the pipeline in a new host process, a load that fails after it was cancelled or its host was stopped is reported as cancelled.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="clientConfig">The client configuration of the host.</param>
        /// <param name="createOptions">The options the host creates its environment with.</param>
        /// <param name="progressCallback">The progress callback.</param>
        public async Task LoadAsync(PipelineModel pipeline, ClientConfig clientConfig, PipelineCreateOptions createOptions, IProgress<PipelineProgress> progressCallback)
        {
            var cancellationTokenSource = new CancellationTokenSource();
            try
            {
                using (CancellationTokenSource = cancellationTokenSource)
                {
                    Pipeline = pipeline;
                    ProgressCallback = progressCallback;
                    DefaultOptions = Pipeline.GenerateModel?.DefaultOptions;
                    PipelineClient = await CreatePipelineClientAsync(clientConfig, createOptions, CancellationTokenSource.Token);
                    if (Pipeline.GenerateModel is not null)
                        Pipeline.GenerateModel.Status = ModelStatusType.Installed;
                    if (Pipeline.IsUpscaleOnly)
                        Pipeline.UpscaleModel.Status = ModelStatusType.Installed;
                    if (Pipeline.IsExtractOnly)
                        Pipeline.ExtractModel.Status = ModelStatusType.Installed;
                    Settings.ScanModels();
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException || cancellationTokenSource.IsCancellationRequested)
            {
                PipelineClient?.Dispose();
                PipelineClient = null;
                DefaultOptions = null;
                Pipeline = null;
                if (ex is OperationCanceledException)
                    throw;

                throw new OperationCanceledException(ex.Message, ex);
            }
            finally
            {
                CancellationTokenSource = null;
            }
        }


        /// <summary>
        /// Reload the pipeline
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        public async Task ReloadAsync(PipelineModel pipeline, IProgress<PipelineProgress> progressCallback)
        {
            try
            {
                using (CancellationTokenSource = new CancellationTokenSource())
                {
                    Pipeline = pipeline;
                    ProgressCallback = progressCallback;
                    var reloadOptions = new PipelineReloadOptions
                    {
                        ControlNet = ControlNetConfig(),
                        LoraAdapters = GetLoraAdapters(),
                        ProcessType = pipeline.ProcessType,
                    };

                    await PipelineClient.ReloadAsync(reloadOptions, CancellationTokenSource.Token);
                    Settings.ScanModels();
                }
            }
            catch (OperationCanceledException)
            {
                PipelineClient?.Dispose();
                PipelineClient = null;
                DefaultOptions = null;
                Pipeline = null;
                throw;
            }
            finally
            {
                CancellationTokenSource = null;
            }
        }


        /// <summary>
        /// Updates the pipeline.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <returns>Task.</returns>
        public Task UpdateAsync(PipelineModel pipeline)
        {
            Pipeline = pipeline;
            return Task.CompletedTask;
        }


        /// <summary>
        /// Cancel the running task (Load or Execute)
        /// </summary>
        public async Task CancelAsync()
        {
            try
            {
                if (PipelineClient is not null)
                    await PipelineClient.CancelAsync();
            }
            catch (Exception) { }
            finally
            {
                await CancellationTokenSource.SafeCancelAsync();
            }
        }


        /// <summary>
        /// Stop/Kill server, the host of a load that is still running is killed too.
        /// </summary>
        public async Task StopAsync()
        {
            var pipelineClient = PipelineClient ?? _loadingClient;
            try
            {
                await CancellationTokenSource.SafeCancelAsync();
                if (pipelineClient is not null)
                    await pipelineClient.KillServerAsync();
            }
            catch (Exception) { }
            finally
            {
                // Release the channels and progress loop, not just the reference
                pipelineClient?.Dispose();
                PipelineClient = null;
            }
        }


        /// <summary>
        /// Unload the pipeline
        /// </summary>
        public async Task UnloadAsync()
        {
            await CancelAsync();
            await UnloadPipelineClientAsync();
            Pipeline = null;
            DefaultOptions = null;
        }


        /// <summary>
        /// Generate image
        /// </summary>
        /// <param name="options">The options.</param>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public async Task<ImageTensor> GenerateImageAsync(GenerateInputOptions options)
        {
            try
            {
                var imageFileName = MediaService.GetTempFile(MediaType.Image);
                options.Seed = options.Seed > 0 ? options.Seed : Random.Shared.Next();
                options.NegativePrompt = options.GuidanceScale > 1f && string.IsNullOrEmpty(options.NegativePrompt) ? " " : options.NegativePrompt;
                var generateOptions = GenerateImageOptions(options, imageFileName);
                var imageTensors = await PipelineClient.GenerateImageAsync(generateOptions);
                if (imageTensors.IsNullOrEmpty())
                {
                    if (!File.Exists(imageFileName))
                        throw new Exception(AppErrors.GeneratedImageNotFound);

                    return await ImageInput.CreateAsync(imageFileName);
                }
                return imageTensors[0];
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
        }


        /// <summary>
        /// Generate video
        /// </summary>
        /// <param name="options">The options.</param>
        /// <exception cref="Exception">Generated video result not found.</exception>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public async Task<VideoInputStream> GenerateVideoAsync(GenerateInputOptions options)
        {
            try
            {
                var videoFileName = MediaService.GetTempFile(MediaType.Video);
                options.Seed = options.Seed > 0 ? options.Seed : Random.Shared.Next();
                options.NegativePrompt = options.GuidanceScale > 1f && string.IsNullOrEmpty(options.NegativePrompt) ? " " : options.NegativePrompt;
                var generateOptions = GenerateVideoOptions(options, videoFileName);
                foreach (var inputAudio in options.InputAudios)
                {
                    generateOptions.InputAudios.Add(await inputAudio.GetAsync(DefaultOptions.SampleRate, DefaultOptions.Channels));
                }

                var videoSequences = await PipelineClient.GenerateVideoAsync(generateOptions);
                if (videoSequences.IsNullOrEmpty())
                {
                    if (!File.Exists(videoFileName))
                        throw new Exception(AppErrors.GeneratedVideoNotFound);

                    return new VideoInputStream(videoFileName);
                }

                await videoSequences[0].SaveAsync(videoFileName);
                return new VideoInputStream(videoFileName);
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
        }


        /// <summary>
        /// Generate audio
        /// </summary>
        /// <param name="options">The options.</param>
        /// <exception cref="Exception">Generated video result not found.</exception>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public async Task<AudioInputStream> GenerateAudioAsync(GenerateInputOptions options)
        {
            try
            {
                var audioFileName = MediaService.GetTempFile(MediaType.Audio);
                options.Seed = options.Seed > 0 ? options.Seed : Random.Shared.Next();
                var generateOptions = GenerateAudioOptions(options, audioFileName);
                foreach (var inputAudios in options.InputAudios)
                {
                    generateOptions.InputAudios.Add(await inputAudios.GetAsync(DefaultOptions.SampleRate, DefaultOptions.Channels));
                }

                if (options.ReferenceAudio != null)
                {
                    generateOptions.InputAudios.Add(await options.ReferenceAudio.GetAsync(DefaultOptions.SampleRate, DefaultOptions.Channels));
                    generateOptions.HasReferenceAudio = true;
                }

                var audioTensors = await PipelineClient.GenerateAudioAsync(generateOptions);
                if (audioTensors.IsNullOrEmpty())
                {
                    if (!File.Exists(audioFileName))
                        throw new Exception(AppErrors.GeneratedAudioNotFound);

                    return await AudioInputStream.CreateAsync(audioFileName);
                }

                var audioInput = new AudioInput(audioTensors[0]);
                await audioInput.SaveAsync(audioFileName);
                return await AudioInputStream.CreateAsync(audioFileName);
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
        }


        /// <summary>
        /// Generate text
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="tools">The tools the model can call, empty for none.</param>
        /// <returns>A Task&lt;TextResult&gt; representing the asynchronous operation.</returns>
        /// <exception cref="System.Exception">Pipeline Closed Unexpectedly</exception>
        public async Task<TextResult> GenerateTextAsync(GenerateInputOptions options, IReadOnlyList<ToolCallBase> tools)
        {
            try
            {
                options.Seed = options.Seed > 0 ? options.Seed : Random.Shared.Next();
                var generateOptions = GenerateTextOptions(options);
                generateOptions.InputImages = GetLanguageInputImages(generateOptions.InputImages);
                foreach (var inputAudios in options.InputAudios)
                {
                    generateOptions.InputAudios.Add(await inputAudios.GetAsync(DefaultOptions.SampleRate, DefaultOptions.Channels));
                }

                using (CancellationTokenSource = new CancellationTokenSource())
                {
                    var pipelineResult = await GenerateTextLoopAsync(generateOptions, tools ?? [], CancellationTokenSource.Token);
                    return new TextResult(pipelineResult);
                }
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
            finally
            {
                CancellationTokenSource = null;
            }
        }


        /// <summary>
        /// Gets the input images within the size the language model reads.
        /// </summary>
        /// <param name="images">The input images.</param>
        /// <returns>The input images, the larger ones as scaled copies.</returns>
        private List<ImageTensor> GetLanguageInputImages(List<ImageTensor> images)
        {
            var maxPixels = (long)DefaultOptions.Width * DefaultOptions.Height;
            if (maxPixels <= 0 || images.IsNullOrEmpty())
                return images;

            var results = new List<ImageTensor>(images.Count);
            foreach (var image in images)
            {
                var pixels = (long)image.Width * image.Height;
                if (pixels <= maxPixels)
                {
                    results.Add(image);
                    continue;
                }

                var scale = Math.Sqrt((double)maxPixels / pixels);
                var width = Math.Max(16, (int)(image.Width * scale) / 16 * 16);
                var height = Math.Max(16, (int)(image.Height * scale) / 16 * 16);
                Logger.LogInformation("[BackendClient] [GenerateText] Input image resized, Size: {Width}x{Height}, Result: {ResultWidth}x{ResultHeight}", image.Width, image.Height, width, height);
                results.Add(image.ResizeImage(width, height, ResizeMode.Stretch));
            }
            return results;
        }


        /// <summary>
        /// Generate text from live audio, the audio chunks are sent to the host as it takes them and the text is returned as it is recognised.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="inputAudio">The audio chunks.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The text recognised since the last result.</returns>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public async IAsyncEnumerable<string> GenerateTextStreamAsync(GenerateInputOptions options, IAsyncEnumerable<AudioTensor> inputAudio, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            options.Seed = options.Seed > 0 ? options.Seed : Random.Shared.Next();
            var generateOptions = GenerateTextOptions(options);
            var runOptions = new PipelineRunOptions { TextOptions = generateOptions };
            using (CancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                var streamToken = CancellationTokenSource.Token;
                var inputItems = CreateStreamItemsAsync(inputAudio, streamToken);
                var resultItems = PipelineClient.RunStreamAsync(runOptions, inputItems, streamToken).GetAsyncEnumerator(streamToken);
                try
                {
                    while (true)
                    {
                        try
                        {
                            if (!await resultItems.MoveNextAsync())
                                break;
                        }
                        catch (IOException ex)
                        {
                            HandlePipelineClientError(ex);
                            throw new Exception(AppErrors.PipelineClosedUnexpectedly);
                        }

                        if (!string.IsNullOrEmpty(resultItems.Current.Text))
                            yield return resultItems.Current.Text;
                    }
                }
                finally
                {
                    await resultItems.DisposeAsync();
                }
            }
        }


        /// <summary>
        /// Generate text with tool loop, the loop of the <see cref="ToolPipeline"/> with each generation a request to the host.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="tools">The tools the user enabled.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The answer of the model, with the files the tool calls saved as its output files.</returns>
        private async Task<TextInput> GenerateTextLoopAsync(Amuse.Common.GenerateTextOptions options, IReadOnlyList<ToolCallBase> tools, CancellationToken cancellationToken)
        {
            if (tools.Count == 0)
                return (await PipelineClient.GenerateTextAsync(options)).FirstOrDefault();

            var toolPipeline = new ToolPipeline(tools, Logger)
            {
                MaxRounds = Settings.MaxToolRounds,
                ContextSize = GetContextSize()
            };
            return await toolPipeline.RunAsync(async (request, token) =>
            {
                foreach (var message in request.Messages)
                {
                    options.Conversation.Add(new ConversationMessage((ConversationRole)(int)message.Role, message.Content, default, default, message.ToolCalls));
                }

                options.Tools = request.Tools;
                var textResult = await PipelineClient.GenerateTextAsync(options);
                return textResult.FirstOrDefault();
            }, cancellationToken);
        }


        /// <summary>
        /// Upscale image
        /// </summary>
        /// <param name="inputImage">The input image.</param>
        /// <param name="options">The upscale options.</param>
        /// <exception cref="Exception">Upscaled image result not found.</exception>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public async Task<ImageTensor> UpscaleImageAsync(ImageTensor inputImage, UpscaleInputOptions options)
        {
            try
            {
                var upscaleOptions = new UpscaleImageRunOptions
                {
                    IsTileEnabled = options?.IsTileEnabled ?? false,
                    TileSize = options?.TileSize ?? 0,
                    InputImages = [inputImage]
                };

                var imageTensors = await PipelineClient.UpscaleImageAsync(upscaleOptions);
                if (imageTensors.IsNullOrEmpty())
                    throw new Exception(AppErrors.UpscaledImageNotFound);

                return imageTensors[0];
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
        }


        /// <summary>
        /// Upscale a video frame stream with an image upscaler, the frames are sent to the host as it takes them and returned as they are upscaled.
        /// </summary>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="options">The upscale options.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public IAsyncEnumerable<VideoFrame> UpscaleVideoStreamAsync(IAsyncEnumerable<VideoFrame> inputFrames, UpscaleInputOptions options, CancellationToken cancellationToken = default)
        {
            var runOptions = new PipelineRunOptions
            {
                UpscaleImageOptions = new UpscaleImageRunOptions
                {
                    IsTileEnabled = options?.IsTileEnabled ?? false,
                    TileSize = options?.TileSize ?? 0
                }
            };
            return RunVideoStreamAsync(runOptions, inputFrames, cancellationToken);
        }


        /// <summary>
        /// Extract a video frame stream, the frames are sent to the host as it takes them and returned as they are extracted.
        /// </summary>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="options">The extract options.</param>
        /// <param name="isTransparentSupported">Whether a transparent result is supported, background extractors.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public IAsyncEnumerable<VideoFrame> ExtractVideoStreamAsync(IAsyncEnumerable<VideoFrame> inputFrames, ExtractInputOptions options, bool isTransparentSupported = true, CancellationToken cancellationToken = default)
        {
            var runOptions = new PipelineRunOptions
            {
                ExtractImageOptions = CreateExtractOptions(options, isTransparentSupported)
            };
            return RunVideoStreamAsync(runOptions, inputFrames, cancellationToken);
        }


        /// <summary>
        /// Interpolates the video frames, streaming them through the host as they are read.
        /// </summary>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="multiplier">The frame multiplier.</param>
        /// <param name="frameCount">The input frame count.</param>
        /// <param name="frameRate">The input frame rate.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public IAsyncEnumerable<VideoFrame> InterpolateVideoStreamAsync(IAsyncEnumerable<VideoFrame> inputFrames, int multiplier, int frameCount, float frameRate, CancellationToken cancellationToken = default)
        {
            var runOptions = new PipelineRunOptions
            {
                InterpolateVideoOptions = new InterpolateVideoRunOptions
                {
                    Multiplier = multiplier,
                    FrameCount = frameCount,
                    FrameRate = frameRate
                }
            };
            return RunVideoStreamAsync(runOptions, inputFrames, cancellationToken);
        }


        /// <summary>
        /// Runs a video frame stream on the host.
        /// </summary>
        /// <param name="runOptions">The run options.</param>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        private async IAsyncEnumerable<VideoFrame> RunVideoStreamAsync(PipelineRunOptions runOptions, IAsyncEnumerable<VideoFrame> inputFrames, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var inputItems = CreateStreamItemsAsync(inputFrames, cancellationToken);
            var resultItems = PipelineClient.RunStreamAsync(runOptions, inputItems, cancellationToken).GetAsyncEnumerator(cancellationToken);
            try
            {
                while (true)
                {
                    try
                    {
                        if (!await resultItems.MoveNextAsync())
                            break;
                    }
                    catch (IOException ex)
                    {
                        HandlePipelineClientError(ex);
                        throw new Exception(AppErrors.PipelineClosedUnexpectedly);
                    }
                    yield return resultItems.Current.ToVideoFrame();
                }
            }
            finally
            {
                await resultItems.DisposeAsync();
            }
        }


        /// <summary>
        /// Upscale video
        /// </summary>
        /// <param name="inputVideo">The input video.</param>
        /// <param name="options">The upscale options.</param>
        /// <exception cref="Exception">Upscaled video result not found.</exception>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public async Task<VideoSequence> UpscaleVideoAsync(VideoSequence inputVideo, UpscaleInputOptions options)
        {
            try
            {
                var upscaleOptions = new UpscaleVideoRunOptions
                {
                    Seed = options?.Seed > 0 ? options.Seed : Random.Shared.Next(1, int.MaxValue),
                    WindowSize = options?.WindowSize ?? 0,
                    TemporalChunkSize = options?.TemporalChunkSize ?? 0,
                    InputVideos = [inputVideo]
                };

                var videoSequences = await PipelineClient.UpscaleVideoAsync(upscaleOptions);
                if (videoSequences.IsNullOrEmpty())
                    throw new Exception(AppErrors.UpscaledVideoNotFound);

                return videoSequences[0];
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
        }


        /// <summary>
        /// Extract image
        /// </summary>
        /// <param name="inputImage">The input image.</param>
        /// <param name="options">The extract options.</param>
        /// <param name="isTransparentSupported">Whether a transparent result is supported, background extractors.</param>
        /// <exception cref="Exception">Extracted image result not found.</exception>
        /// <exception cref="Exception">Pipeline Closed Unexpectedly</exception>
        public async Task<ImageTensor> ExtractImageAsync(ImageTensor inputImage, ExtractInputOptions options, bool isTransparentSupported = true)
        {
            try
            {
                var extractOptions = CreateExtractOptions(options, isTransparentSupported);
                extractOptions.InputImages = [inputImage];

                var imageTensors = await PipelineClient.ExtractImageAsync(extractOptions);
                if (imageTensors.IsNullOrEmpty())
                    throw new Exception(AppErrors.ExtractedImageNotFound);

                return imageTensors[0];
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
        }


        /// <summary>
        /// Creates the mask of the object at a point or in a box.
        /// </summary>
        /// <param name="inputImage">The input image.</param>
        /// <param name="x">The point or box left.</param>
        /// <param name="y">The point or box top.</param>
        /// <param name="width">The box width, 0 for a point.</param>
        /// <param name="height">The box height, 0 for a point.</param>
        public async Task<ImageTensor> SegmentImageAsync(ImageTensor inputImage, int x, int y, int width, int height)
        {
            try
            {
                var segmentOptions = new ExtractImageRunOptions
                {
                    PosX = x,
                    PosY = y,
                    Width = width,
                    Height = height,
                    InputImages = [inputImage]
                };

                var imageTensors = await PipelineClient.ExtractImageAsync(segmentOptions);
                if (imageTensors.IsNullOrEmpty())
                    throw new Exception(AppErrors.ExtractedImageNotFound);

                return imageTensors[0];
            }
            catch (IOException ex)
            {
                HandlePipelineClientError(ex);
                throw new Exception(AppErrors.PipelineClosedUnexpectedly);
            }
        }


        /// <summary>
        /// Disposes this instance.
        /// </summary>
        public void Dispose()
        {
            _loadingClient?.Dispose();
            _loadingClient = null;
            PipelineClient?.Dispose();
            PipelineClient = null;
            CancellationTokenSource = null;
            Pipeline = null;
            DefaultOptions = null;
            ProgressCallback = null;
        }


        /// <summary>
        /// Converts the video frames to stream items as the host takes them.
        /// </summary>
        /// <param name="frames">The frames.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private static async IAsyncEnumerable<PipelineStreamItem> CreateStreamItemsAsync(IAsyncEnumerable<VideoFrame> frames, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var frame in frames.WithCancellation(cancellationToken))
            {
                yield return frame.ToStreamItem();
            }
        }


        /// <summary>
        /// Converts the audio chunks to stream items as the host takes them.
        /// </summary>
        /// <param name="audioChunks">The audio chunks.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private static async IAsyncEnumerable<PipelineStreamItem> CreateStreamItemsAsync(IAsyncEnumerable<AudioTensor> audioChunks, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var index = 0;
            await foreach (var audio in audioChunks.WithCancellation(cancellationToken))
            {
                yield return new PipelineStreamItem
                {
                    Index = index++,
                    Rate = audio.SampleRate,
                    Tensors = [audio]
                };
            }
        }


        /// <summary>
        /// Create pipeline client
        /// </summary>
        /// <param name="config">The configuration.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async Task<PipelineClient> CreatePipelineClientAsync(ClientConfig config, PipelineCreateOptions createOptions, CancellationToken cancellationToken)
        {
            var progressCallback = new SyncProgress<PipelineProgress>(progress => ProgressCallback?.Report(progress));
            var pipelineClient = new PipelineClient(config, progressCallback, Logger);
            _loadingClient = pipelineClient;
            try
            {
                var loadOptions = GetPipelineLoadOptions();
                await pipelineClient.CreateAsync(createOptions, cancellationToken);
                await pipelineClient.LoadAsync(loadOptions, cancellationToken);
                return pipelineClient;
            }
            catch (Exception)
            {
                pipelineClient?.Dispose();
                throw;
            }
            finally
            {
                _loadingClient = null;
            }
        }


        /// <summary>
        /// Unload pipeline client.
        /// </summary>
        private async Task UnloadPipelineClientAsync()
        {
            try
            {
                if (PipelineClient != null)
                    await PipelineClient.UnloadAsync();
            }
            catch (Exception)
            {
            }
            finally
            {
                PipelineClient?.Dispose();
                PipelineClient = null;
            }
        }


        /// <summary>
        /// Handles the pipeline client error.
        /// </summary>
        /// <param name="exception">The exception.</param>
        private void HandlePipelineClientError(Exception exception)
        {
            try
            {
                PipelineClient?.Dispose();
            }
            catch (Exception) { }
            finally
            {
                PipelineClient = null;
                Pipeline = null;
                DefaultOptions = null;
            }
        }


        private GenerateImageOptions GenerateImageOptions(GenerateInputOptions options, string tempFileName)
        {
            return new GenerateImageOptions
            {
                Seed = options.Seed,
                Prompt = options.Prompt,
                Prompt2 = options.Prompt2,
                NegativePrompt = options.NegativePrompt,
                GuidanceScale = options.GuidanceScale,
                GuidanceScale2 = options.GuidanceScale2,
                Steps = options.Steps,
                Steps2 = options.Steps2,
                Width = options.Width,
                Height = options.Height,
                Strength = options.Strength,
                ControlNetScale = options.ControlNetStrength,
                ControlType = options.ControlType,
                TempFileName = tempFileName,
                EnableVaeSlicing = options.IsVaeSlicingEnabled,
                EnableVaeTiling = options.IsVaeTilingEnabled,
                Language = options.Language,
                Instruction = options.Instruction,
                Task = options.Task,
                MaxLength = DefaultOptions.MaxLength,
                MaxLength2 = DefaultOptions.MaxLength2,
                LatentUpscale = options.LatentUpscale,
                LatentUpscaleSteps = options.LatentUpscaleSteps,
                LatentUpscaleStrength = options.LatentUpscaleStrength,
                LatentUpscaleTileSize = options.LatentUpscaleTileSize,
                ClipSkip = options.ClipSkip,
                EnableCircularX = options.IsCircularXEnabled,
                EnableCircularY = options.IsCircularYEnabled,
                MaskGrow = options.MaskGrow,
                MaskFeather = options.MaskFeather,
                EnableMaskEdit = options.IsMaskEditEnabled,
                EnableReference = Pipeline.IsReferenceSupported,
                PosX = options.PosX,
                PosY = options.PosY,
                ImageWidth = options.ImageWidth,
                ImageHeight = options.ImageHeight,
                SamplerOptions = options.SamplerOptions?.ToClientOptions(),
                CacheOptions = CacheOptions(options),
                LoraOptions = LoraOptions(options),
                InputImages = options.InputImages,
                InputControlImages = options.InputControlImages
            };
        }


        private GenerateVideoOptions GenerateVideoOptions(GenerateInputOptions options, string tempFileName)
        {
            return new GenerateVideoOptions
            {
                Seed = options.Seed,
                Prompt = options.Prompt,
                Prompt2 = options.Prompt2,
                NegativePrompt = options.NegativePrompt,
                GuidanceScale = options.GuidanceScale,
                GuidanceScale2 = options.GuidanceScale2,
                Steps = options.Steps,
                Steps2 = options.Steps2,
                Width = options.Width,
                Height = options.Height,
                Frames = options.Frames,
                FrameRate = options.FrameRate,
                Strength = options.Strength,
                ControlNetScale = options.ControlNetStrength,
                TempFileName = tempFileName,
                FrameChunk = options.IsFrameChunkEnabled ? options.FrameChunk : 0,
                FrameChunkOverlap = options.FrameChunkOverlap,
                NoiseCondition = options.NoiseCondition,
                EnableVaeSlicing = options.IsVaeSlicingEnabled,
                EnableVaeTiling = options.IsVaeTilingEnabled,
                Duration = options.Duration,
                Language = options.Language,
                Instruction = options.Instruction,
                Task = options.Task,
                MaxLength = DefaultOptions.MaxLength,
                MaxLength2 = DefaultOptions.MaxLength2,
                SampleRate = DefaultOptions.SampleRate,
                LatentUpscale = options.LatentUpscale,
                LatentUpscaleSteps = options.LatentUpscaleSteps,
                LatentUpscaleStrength = options.LatentUpscaleStrength,
                LatentUpscaleTileSize = options.LatentUpscaleTileSize,
                ClipSkip = options.ClipSkip,
                MoeBoundary = options.MoeBoundary,
                EnableCircularX = options.IsCircularXEnabled,
                EnableCircularY = options.IsCircularYEnabled,
                SamplerOptions = options.SamplerOptions?.ToClientOptions(),
                CacheOptions = CacheOptions(options),
                LoraOptions = LoraOptions(options),
                InputImages = options.InputImages,
                InputControlImages = options.InputControlImages,
                InputVideos = options.InputVideos,
            };
        }


        private GenerateAudioOptions GenerateAudioOptions(GenerateInputOptions options, string tempFileName)
        {
            return new GenerateAudioOptions
            {
                Seed = options.Seed,
                Prompt = options.Prompt,
                Prompt2 = options.Prompt2,
                NegativePrompt = options.NegativePrompt,
                GuidanceScale = options.GuidanceScale,
                GuidanceScale2 = options.GuidanceScale2,
                Steps = options.Steps,
                Steps2 = options.Steps2,
                Strength = options.Strength,
                TempFileName = tempFileName,
                EnableVaeSlicing = options.IsVaeSlicingEnabled,
                EnableVaeTiling = options.IsVaeTilingEnabled,
                Duration = options.Duration,
                Language = options.Language,
                Instruction = options.Instruction,
                MaxLength = DefaultOptions.MaxLength,
                MaxLength2 = DefaultOptions.MaxLength2,
                Bpm = options.Bpm,
                Keyscale = options.Keyscale,
                Task = options.Task,
                TrackName = options.TrackName,
                TimeSignature = options.TimeSignature,
                Speed = options.Speed,
                SilenceDuration = options.SilenceDuration,
                SampleRate = DefaultOptions.SampleRate,
                RangeStart = options.RangeStart,
                RangeEnd = options.RangeEnd,
                ReferenceText = options.ReferenceText,
                Emotion = options.Emotion,
                LoraOptions = LoraOptions(options),
                InputVideos = options.InputVideos,
            };
        }


        private GenerateTextOptions GenerateTextOptions(GenerateInputOptions options)
        {
            return new GenerateTextOptions
            {
                Seed = options.Seed,
                Prompt = options.Prompt,
                Conversation = CreateConversation(options.Conversation),
                Language = options.Language,
                MaxLength = options.MaxLength,
                Beams = options.Beams,
                Temperature = options.Temperature,
                TopK = options.TopK,
                TopP = options.TopP,
                MinP = options.MinP,
                TypicalP = options.TypicalP,
                RepetitionPenalty = options.RepetitionPenalty,
                PresencePenalty = options.PresencePenalty,
                IsSamplingEnabled = options.IsSamplingEnabled,
                ChunkSize = options.ChunkSize,
                IsThinkingEnabled = options.IsThinkingEnabled,
                InputImages = options.InputImages,
            };
        }


        /// <summary>
        /// Creates the extract run options.
        /// </summary>
        /// <param name="options">The extract options.</param>
        /// <param name="isTransparentSupported">Whether a transparent result is supported, background extractors.</param>
        private static ExtractImageRunOptions CreateExtractOptions(ExtractInputOptions options, bool isTransparentSupported)
        {
            return new ExtractImageRunOptions
            {
                IsTileEnabled = options?.IsTileEnabled ?? false,
                TileSize = options?.TileSize ?? 0,
                TileOverlap = options?.TileOverlap ?? 0,
                IsInverted = options?.IsInverted ?? false,
                MergeInput = options?.MergeInput ?? false,
                Mode = options?.Mode ?? default,
                IsTransparentSupported = isTransparentSupported,
                Detections = options?.Detections ?? 0,
                BodyConfidence = options?.BodyConfidence ?? 0,
                JointConfidence = options?.JointConfidence ?? 0,
                ColorAlpha = options?.ColorAlpha ?? 0,
                JointRadius = options?.JointRadius ?? 0,
                BoneRadius = options?.BoneRadius ?? 0,
                BoneThickness = options?.BoneThickness ?? 0,
                IsTransparent = options?.IsTransparent ?? false,
                IsHandEnabled = options?.IsHandEnabled ?? true,
                IsFaceEnabled = options?.IsFaceEnabled ?? true
            };
        }


        /// <summary>
        /// Gets the Pipeline load options
        /// </summary>
        /// <param name="model">The extract model.</param>
        private PipelineLoadOptions GetPipelineLoadOptions()
        {
            if (Pipeline.LanguageModel != null)
                return GetPipelineLoadOptions(Pipeline.LanguageModel);
            if (Pipeline.DiffusionModel != null)
                return GetPipelineLoadOptions(Pipeline.DiffusionModel);
            if (Pipeline.IsExtractOnly)
                return GetPipelineLoadOptions(Pipeline.ExtractModel);

            return GetPipelineLoadOptions(Pipeline.UpscaleModel);
        }


        /// <summary>
        /// Creates the Pipeline load options with the selected device
        /// </summary>
        private PipelineLoadOptions CreatePipelineLoadOptions()
        {
            var device = Pipeline.Device;
            return new PipelineLoadOptions
            {
                DeviceName = device.Name,
                DeviceLuid = device.DeviceLuid,
                IsLegacyDeviceDetection = Settings.IsLegacyDeviceDetection
            };
        }


        /// <summary>
        /// Gets the load options for an extract-only pipeline.
        /// </summary>
        /// <param name="model">The extract model.</param>
        private PipelineLoadOptions GetPipelineLoadOptions(ExtractModel model)
        {
            return CreatePipelineLoadOptions() with
            {
                Pipeline = model.Pipeline,
                ProcessType = Pipeline.ProcessType,
                MemoryMode = GetMemoryMode(model.MemorySize),
                ExecutionOptions = GetExecutionOptions(),
                ExtractConfig = GetExtractConfig(model)
            };
        }


        /// <summary>
        /// Gets the extract configuration, resolving the checkpoint path.
        /// </summary>
        /// <param name="model">The extract model.</param>
        private ExtractConfig GetExtractConfig(ExtractModel model)
        {
            if (model is null)
                return null;

            return new ExtractConfig
            {
                Type = (ExtractType)model.Type,
                DeviceType = Pipeline.Device.Type,
                ModelPath = model.Checkpoint?.Resolve(Settings, Settings.DirectoryExtract, true),
                SampleSize = model.SampleSize,
                OutputNormalization = model.OutputNormalization,
                InputName = model.InputName,
                InputScale = model.InputScale,
                InputMean = model.InputMean
            };
        }


        /// <summary>
        /// Gets the load options for an upscale-only pipeline.
        /// </summary>
        /// <param name="model">The upscale model.</param>
        private PipelineLoadOptions GetPipelineLoadOptions(UpscaleModel model)
        {
            return CreatePipelineLoadOptions() with
            {
                Pipeline = model.Pipeline,
                ProcessType = Pipeline.ProcessType,
                MemoryMode = GetMemoryMode(model.MemorySize),
                ExecutionOptions = GetExecutionOptions(),
                UpscaleConfig = GetUpscaleConfig(model)
            };
        }


        /// <summary>
        /// Gets the upscale configuration, resolving the checkpoint paths.
        /// </summary>
        /// <param name="model">The upscale model.</param>
        private UpscaleConfig GetUpscaleConfig(UpscaleModel model)
        {
            if (model is null)
                return null;

            var modelPath = model.Checkpoint?.Resolve(Settings, Settings.DirectoryUpscale, true);
            var vaePath = model.Vae?.Resolve(Settings, Settings.DirectoryUpscale, true);
            return new UpscaleConfig
            {
                Pipeline = model.Pipeline,
                DeviceType = Pipeline.Device.Type,
                ModelPath = model.IsDiffusionUpscaler ? null : modelPath,
                DiffusionModelPath = model.IsDiffusionUpscaler ? modelPath : null,
                VaePath = vaePath,
                ScaleFactor = model.ScaleFactor,
                TileSize = model.DefaultOptions?.TileSize ?? 0
            };
        }


        private PipelineLoadOptions GetPipelineLoadOptions(DiffusionModel model)
        {
            return CreatePipelineLoadOptions() with
            {
                LoraAdapterPath = Path.GetFullPath(Settings.DirectoryLoraAdapter),
                Template = model.Template,
                Pipeline = model.Pipeline,
                ModelType = model.ModelType,
                ProcessType = Pipeline.ProcessType,
                MemoryMode = GetMemoryMode(model.GetMemorySize(Pipeline.CheckpointType)),
                ControlNet = ControlNetConfig(),
                LoraAdapters = GetLoraAdapters(),
                CheckpointConfig = GetCheckpoint(model.GetCheckpoint(Pipeline.CheckpointType), Settings.DirectoryDiffusion),
                ExecutionOptions = GetExecutionOptions()
            };
        }


        private PipelineLoadOptions GetPipelineLoadOptions(LanguageModel model)
        {
            return CreatePipelineLoadOptions() with
            {
                LoraAdapterPath = Path.GetFullPath(Settings.DirectoryLoraAdapter),
                Template = model.Template,
                Pipeline = model.Pipeline,
                ModelType = model.ModelType,
                ProcessType = Pipeline.ProcessType,
                MemoryMode = GetMemoryMode(model),
                LoraAdapters = GetLoraAdapters(),
                CheckpointConfig = GetCheckpoint(model.GetCheckpoint(Pipeline.CheckpointType), Settings.DirectoryLangaugeModel),
                ExecutionOptions = GetExecutionOptions()
            };
        }


        private CheckpointConfig GetCheckpoint(DiffusionCheckpointModel checkpoint, string modelDirectory)
        {
            var checkpointConfig = new CheckpointConfig
            {
                Compute = checkpoint.Compute?.Resolve(Settings, modelDirectory, true),
                Tokenizer = checkpoint.Tokenizer?.Resolve(Settings, modelDirectory, true),
                TextEncoder = checkpoint.TextEncoder?.Resolve(Settings, modelDirectory, true),
                TextEncoder2 = checkpoint.TextEncoder2?.Resolve(Settings, modelDirectory, true),
                TextEncoder3 = checkpoint.TextEncoder3?.Resolve(Settings, modelDirectory, true),
                Unet = checkpoint.Unet?.Resolve(Settings, modelDirectory, true),
                Transformer = checkpoint.Transformer?.Resolve(Settings, modelDirectory, true),
                Transformer2 = checkpoint.Transformer2?.Resolve(Settings, modelDirectory, true),
                Vae = checkpoint.Vae?.Resolve(Settings, modelDirectory, true),
                AudioVae = checkpoint.AudioVae?.Resolve(Settings, modelDirectory, true),
                Vocoder = checkpoint.Vocoder?.Resolve(Settings, modelDirectory, true),
                Connectors = checkpoint.Connectors?.Resolve(Settings, modelDirectory, true),
                LatentUpsampler = checkpoint.LatentUpsampler?.Resolve(Settings, modelDirectory, true),
                LatentUpsamplerTemporal = checkpoint.LatentUpsamplerTemporal?.Resolve(Settings, modelDirectory, true),
                ConditionEncoder = checkpoint.ConditionEncoder?.Resolve(Settings, modelDirectory, true),
                AudioTokenizer = checkpoint.AudioTokenizer?.Resolve(Settings, modelDirectory, true),
                AudioDetokenizer = checkpoint.AudioDetokenizer?.Resolve(Settings, modelDirectory, true),
            };
            return checkpointConfig;
        }


        private CheckpointConfig GetCheckpoint(LanguageCheckpointModel checkpoint, string modelDirectory)
        {
            var checkpointConfig = new CheckpointConfig
            {
                TextEncoder = checkpoint.TextModel?.Resolve(Settings, modelDirectory, true),
                TextEncoder2 = checkpoint.TextModel2?.Resolve(Settings, modelDirectory, true),
            };
            return checkpointConfig;
        }


        /// <summary>
        /// Gets the context size in tokens the conversation can grow to.
        /// </summary>
        private int GetContextSize()
        {
            var contextSize = Pipeline?.ExecutionOptions?.ContextSize ?? 0;
            if (contextSize > 0 || Pipeline?.LanguageModel is null)
                return contextSize;

            var checkpoint = Pipeline.LanguageModel.GetCheckpoint(Pipeline.CheckpointType);
            return checkpoint?.GetContextSize(Settings, Settings.DirectoryLangaugeModel) ?? 0;
        }


        /// <summary>
        /// Gets the backend memory mode of a language model, resolving Auto from its memory size.
        /// </summary>
        /// <param name="model">The language model.</param>
        private MemoryModeType GetMemoryMode(LanguageModel model)
        {
            var contextSize = LanguageMemorySize.GetInitialContextSize(Pipeline.ExecutionOptions, model.MinimumContextSize);
            var cacheType = Pipeline.ExecutionOptions?.CacheType ?? DataType.Default;
            var memorySize = model.GetCheckpoint(Pipeline.CheckpointType)?.GetMemorySize(Settings, Settings.DirectoryLangaugeModel, contextSize, cacheType);
            if (memorySize is null)
                return GetMemoryMode(model.GetMemorySize(Pipeline.CheckpointType));

            return GetMemoryMode(memorySize.ModelSize, memorySize.CacheSize);
        }


        /// <summary>
        /// Gets the backend memory mode, resolving Auto from the model memory size, the cache memory size and device memory.
        /// </summary>
        /// <param name="memorySize">The model memory size in GB.</param>
        /// <param name="cacheSize">The size in GB of a cache that Medium keeps in system memory.</param>
        private MemoryModeType GetMemoryMode(float memorySize, float cacheSize = 0)
        {
            var memoryMode = Pipeline.MemoryMode;
            if (memoryMode == MemoryMode.Auto)
                memoryMode = Extensions.ResolveMemoryMode(memorySize, cacheSize, Pipeline.Device.MemoryGB);

            return memoryMode switch
            {
                MemoryMode.Balanced => MemoryModeType.Balanced,
                MemoryMode.Low => MemoryModeType.OffloadCPU,
                MemoryMode.Medium => MemoryModeType.OffloadModel,
                MemoryMode.High => MemoryModeType.Device,
                _ => MemoryModeType.Device,
            };
        }


        private List<LoraConfig> GetLoraAdapters()
        {
            var loraAdapters = Pipeline.LoraAdapterModel;
            if (loraAdapters.IsNullOrEmpty())
                return default;

            var loraConfigs = new List<LoraConfig>();
            var modelDirectory = Settings.DirectoryLoraAdapter;
            foreach (var loraAdapter in loraAdapters)
            {
                var resolvedCheckpoint = loraAdapter.Checkpoint?.Resolve(Settings, modelDirectory);
                var loraPath = Path.GetDirectoryName(resolvedCheckpoint);
                var loraWeights = Path.GetFileName(resolvedCheckpoint);
                loraConfigs.Add(new LoraConfig
                {
                    Path = loraPath,
                    Weights = loraWeights,
                    Name = loraAdapter.Key
                });
            }
            return loraConfigs;
        }


        private ControlNetConfig ControlNetConfig()
        {
            var model = Pipeline.ControlNetModel;
            if (model is null)
                return null;

            var resolvedCheckpoint = model.Checkpoint.Resolve(Settings, Settings.DirectoryControlNet, true);
            return new ControlNetConfig
            {
                Name = model.Name,
                Path = resolvedCheckpoint,
                Invert = model.Invert,
                LayerCount = model.LayerCount,
                DisableProjections = model.DisableProjections
            };
        }


        private ExecutionOptions GetExecutionOptions()
        {
            var options = Pipeline.ExecutionOptions;
            if (options is null)
                return null;

            return new ExecutionOptions
            {
                IsPrefetchEnabled = options.IsPrefetchEnabled,
                IsSegmentedComputeEnabled = options.IsSegmentedComputeEnabled,
                MemoryReserve = options.MemoryReserve,
                GpuLayers = options.GpuLayers,
                ContextSize = options.ContextSize,
                InitialContextSize = Math.Max(options.InitialContextSize, Pipeline.LanguageModel?.MinimumContextSize ?? 0),
                ContextGrowthSize = options.ContextGrowthSize,
                Threads = options.Threads,
                IsCacheOffloadEnabled = options.IsCacheOffloadEnabled,
                IsControlNetCpuEnabled = options.IsControlNetCpuEnabled,
                IsAutoEncoderCpuEnabled = options.IsAutoEncoderCpuEnabled,
                IsTextEncoderCpuEnabled = options.IsTextEncoderCpuEnabled,
                DiffusionConvDirect = options.DiffusionConvDirect,
                ControlNetConvDirect = options.ControlNetConvDirect,
                AutoEncoderConvDirect = options.AutoEncoderConvDirect,
                TextEncoderConvDirect = options.TextEncoderConvDirect,
                DiffusionFlashAttention = options.DiffusionFlashAttention,
                ControlNetFlashAttention = options.ControlNetFlashAttention,
                AutoEncoderFlashAttention = options.AutoEncoderFlashAttention,
                TextEncoderFlashAttention = options.TextEncoderFlashAttention,
                IsSageAttentionEnabled = options.IsSageAttentionEnabled,
                WeightType = options.WeightType,
                CacheType = options.CacheType,
            };
        }


        /// <summary>
        /// Creates the conversation the model is given.
        /// </summary>
        /// <param name="conversation">The conversation.</param>
        private List<ConversationMessage> CreateConversation(ObservableCollection<ConversationModel> conversation)
        {
            if (conversation.IsNullOrEmpty())
                return default;

            return [.. conversation.Select(x => new ConversationMessage(x.Role, x.GetPromptContent(Settings.DirectoryWorkspace), x.ImageIndex.GetIndexValues(), x.AudioIndex.GetIndexValues(), default))];
        }


        /// <summary>
        /// Gets the diffusion cache options, null when caching is disabled.
        /// </summary>
        /// <param name="options">The options.</param>
        private static DiffusionCacheOptions CacheOptions(GenerateInputOptions options)
        {
            if (options.CacheMode == DiffusionCacheType.Disabled)
                return default;

            return new DiffusionCacheOptions
            {
                Mode = options.CacheMode,
                Threshold = options.CacheThreshold,
                StartPercent = options.CacheStartPercent,
                EndPercent = options.CacheEndPercent,
                WarmupSteps = options.CacheWarmupSteps
            };
        }


        private static List<LoraOptions> LoraOptions(GenerateInputOptions options)
        {
            if (options.LoraOptions.IsNullOrEmpty())
                return default;

            return [.. options.LoraOptions.Select(x => new LoraOptions
            {
                Name = x.Key,
                Strength = x.Strength
            })];
        }
    }
}
