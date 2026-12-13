using Amuse.Common;
using Amuse.Common.Config;
using Amuse.Common.Message;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Common.Pipeline;
using TensorStack.Common.Tensor;
using TensorStack.Common.Video;
using TensorStack.VisionCpp;
using TensorStack.VisionCpp.Common;
using TensorStack.VisionCpp.Pipelines;
using PipelineProgress = Amuse.Common.PipelineProgress;

namespace Amuse.Host.VisionCpp
{
    /// <summary>
    /// Host server for the Vision.cpp backend (extractors and frame interpolation on vision.cpp and ncnn).
    /// </summary>
    public sealed class HostServer : PipelineServer
    {
        private readonly IProgress<IRunProgress> _progressCallback;
        private readonly IProgress<RunProgress> _progressRelayRunCallback;
        private PipelineCreateOptions _options;
        private PipelineLoadOptions _pipelineOptions;
        private VisionCppBackend _backend;
        private IPipeline _pipeline;

        /// <summary>
        /// Initializes a new instance of the <see cref="HostServer"/> class.
        /// </summary>
        /// <param name="channelConfig">The channel configuration.</param>
        /// <param name="logger">The logger.</param>
        public HostServer(ServerConfig channelConfig, ILogger logger)
            : base(channelConfig, logger)
        {
            _progressCallback = new SyncProgress<IRunProgress>(UpdateProgress);
            _progressRelayRunCallback = new SyncProgress<RunProgress>(UpdateProgress);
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
            _pipeline?.Dispose();
            return Task.CompletedTask;
        }


        /// <summary>
        /// Creates the environment, installing the native libraries if required.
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

                _backend = new VisionCppBackend(configuration, _progressCallback, Logger);
                if (!await _backend.SetupAsync(request.CreateOptions.Status))
                    throw new Exception($"Failed to Install Vision.cpp {request.CreateOptions.HostVersion}");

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
        /// Loads the extract or interpolation pipeline.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task LoadPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await SendLoadingProgress("Initialize");
                var timestamp = Stopwatch.GetTimestamp();
                _pipelineOptions = request.LoadOptions;
                if (_backend is null || !await _backend.LoadAsync())
                    throw new Exception("The Vision.cpp environment is not installed.");

                _backend.SetVulkanDevice(HostDeviceSelector.FindIndex(_backend.BackendInfo?.Devices, _pipelineOptions));
                _pipeline?.Dispose();
                _pipeline = CreatePipeline(_pipelineOptions.ExtractConfig);
                await _pipeline.LoadAsync(cancellationToken);
                Logger.LogInformation("[AmuseHost] [PipelineServer] [LoadPipeline] Pipeline loaded, Type: {Type}, Model: {Model}, Elapsed: {Elapsed:c}", _pipelineOptions.ExtractConfig.Type, _pipelineOptions.ExtractConfig.ModelPath, Stopwatch.GetElapsedTime(timestamp));
                await SendResponse(cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [LoadPipeline] An exception occurred loading pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Reloads the pipeline, nothing is reloaded for Vision.cpp pipelines.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task ReloadPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                _pipelineOptions.ProcessType = request.ReloadOptions.ProcessType;
                await SendResponse(cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [ReloadPipeline] An exception occurred reloading pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Unloads the pipeline.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task UnloadPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                if (_pipeline is not null)
                    await _pipeline.UnloadAsync(cancellationToken);

                await SendResponse(cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [UnloadPipeline] An exception occurred unloading pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Runs an image extract request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task RunPipelineAsync(PipelineRequest request, CancellationToken cancellationToken)
        {
            try
            {
                ReadTensorRequest(request);
                if (request.RunOptions.ExtractImageOptions == null)
                    throw new NotSupportedException("The run request is not supported by Vision.cpp.");

                using (PipelineCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    var resultTensor = await ExtractImageAsync(request.RunOptions.ExtractImageOptions, PipelineCancellation.Token);
                    await SendTensorResponse(cancellationToken, resultTensor);
                }
            }
            catch (OperationCanceledException ex)
            {
                Logger.LogError("[AmuseHost] [PipelineServer] [RunPipeline] {Message}", ex.Message);
                await SendException(ex, cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[AmuseHost] [PipelineServer] [RunPipeline] An exception occurred running pipeline.");
                await SendException(ex, cancellationToken);
            }
        }


        /// <summary>
        /// Runs the pipeline as a stream, items are processed as they arrive from the client.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="input">The items streamed from the client.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override IAsyncEnumerable<PipelineStreamItem> RunPipelineStreamAsync(PipelineRequest request, IAsyncEnumerable<PipelineStreamItem> input, CancellationToken cancellationToken)
        {
            if (request.RunOptions.InterpolateVideoOptions != null)
                return InterpolateVideoAsync(request.RunOptions.InterpolateVideoOptions, input, cancellationToken);
            if (request.RunOptions.ExtractImageOptions != null)
                return ExtractStreamAsync(request.RunOptions.ExtractImageOptions, input, cancellationToken);

            throw new NotSupportedException("The stream request is not supported by Vision.cpp.");
        }


        /// <summary>
        /// Creates the pipeline for the extract type.
        /// </summary>
        /// <param name="extractConfig">The extract configuration.</param>
        /// <returns>The pipeline for the extract type.</returns>
        private IPipeline CreatePipeline(ExtractConfig extractConfig)
        {
            if (extractConfig == null)
                throw new Exception("Vision.cpp pipelines require an extract configuration.");
            if (string.IsNullOrEmpty(extractConfig.ModelPath))
                throw new Exception("Vision.cpp pipelines require a model file.");

            var deviceIndex = GetDeviceIndex(extractConfig);
            if (extractConfig.Type == ExtractType.Interpolation)
            {
                return InterpolationPipeline.Create(new InterpolationConfig
                {
                    Path = extractConfig.ModelPath,
                    DeviceIndex = deviceIndex
                });
            }

            if (extractConfig.Type == ExtractType.Pose)
            {
                return PosePipeline.Create(new PoseConfig
                {
                    Path = extractConfig.ModelPath,
                    DeviceIndex = deviceIndex
                });
            }

            if (extractConfig.Type == ExtractType.Segment)
            {
                return SegmentPipeline.Create(new ExtractorConfig
                {
                    Runtime = VisionCppRuntime.VisionCpp,
                    Family = VisionCppModelFamily.SegmentAnything,
                    Path = extractConfig.ModelPath,
                    DeviceIndex = deviceIndex
                });
            }

            var extractorConfig = CreateExtractorConfig(extractConfig, deviceIndex);
            return extractConfig.Type == ExtractType.Background
                ? BackgroundPipeline.Create(extractorConfig)
                : ExtractorPipeline.Create(extractorConfig);
        }


        /// <summary>
        /// Creates the extractor configuration, the runtime is selected by the model file type.
        /// </summary>
        /// <param name="extractConfig">The extract configuration.</param>
        /// <param name="deviceIndex">Index of the device.</param>
        /// <returns>ExtractorConfig.</returns>
        private static ExtractorConfig CreateExtractorConfig(ExtractConfig extractConfig, int deviceIndex)
        {
            var extension = Path.GetExtension(extractConfig.ModelPath).ToLowerInvariant();
            if (extension == ".gguf")
            {
                return new ExtractorConfig
                {
                    Runtime = VisionCppRuntime.VisionCpp,
                    Family = extractConfig.Type == ExtractType.Background ? VisionCppModelFamily.BiRefNet : VisionCppModelFamily.DepthAnything,
                    Path = extractConfig.ModelPath,
                    DeviceIndex = deviceIndex,
                    OutputNormalization = extractConfig.OutputNormalization
                };
            }

            if (extension == ".json")
            {
                var cannyOptions = JsonSerializer.Deserialize<CannyOptions>(File.ReadAllText(extractConfig.ModelPath));
                return new ExtractorConfig
                {
                    Runtime = VisionCppRuntime.OpenCV,
                    CannyLowThreshold = cannyOptions.LowThreshold,
                    CannyHighThreshold = cannyOptions.HighThreshold
                };
            }

            return new ExtractorConfig
            {
                Runtime = VisionCppRuntime.Ncnn,
                Path = extractConfig.ModelPath,
                DeviceIndex = deviceIndex,
                SampleSize = extractConfig.SampleSize,
                InputName = string.IsNullOrEmpty(extractConfig.InputName) ? "in0" : extractConfig.InputName,
                InputScale = extractConfig.InputScale,
                InputMean = extractConfig.InputMean,
                OutputNormalization = extractConfig.OutputNormalization
            };
        }


        /// <summary>
        /// Gets the Vulkan device index for the load request, matched against the GPUs ncnn lists, -1 for CPU.
        /// </summary>
        /// <param name="extractConfig">The extract configuration.</param>
        /// <returns>System.Int32.</returns>
        private int GetDeviceIndex(ExtractConfig extractConfig)
        {
            if (extractConfig.DeviceType == DeviceType.CPU)
                return -1;

            var devices = _backend.BackendInfo?.Devices ?? [];
            var deviceIndex = HostDeviceSelector.SelectIndex(devices, _pipelineOptions, false, Logger);
            if (deviceIndex < 0 || deviceIndex >= devices.Length)
                throw new Exception($"Vulkan device {_pipelineOptions.DeviceName} was not found, {devices.Length} devices available.");

            return deviceIndex;
        }


        /// <summary>
        /// Interpolates the video frames streamed from the client, returning the frames as they are produced.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="input">The frames streamed from the client.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async IAsyncEnumerable<PipelineStreamItem> InterpolateVideoAsync(InterpolateVideoRunOptions options, IAsyncEnumerable<PipelineStreamItem> input, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (_pipeline is not InterpolationPipeline interpolationPipeline)
                throw new Exception("Interpolation requires an interpolation pipeline to be loaded.");

            var interpolationOptions = new InterpolationStreamOptions
            {
                Multiplier = options.Multiplier,
                FrameCount = options.FrameCount,
                FrameRate = options.FrameRate,
                Stream = ReadVideoFramesAsync(input, cancellationToken)
            };

            await foreach (var frame in interpolationPipeline.RunAsync(interpolationOptions, _progressRelayRunCallback, cancellationToken))
            {
                yield return frame.ToStreamItem();
            }
        }


        /// <summary>
        /// Extracts the video frames streamed from the client, returning each frame as it is extracted.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="input">The frames streamed from the client.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private IAsyncEnumerable<PipelineStreamItem> ExtractStreamAsync(ExtractImageRunOptions options, IAsyncEnumerable<PipelineStreamItem> input, CancellationToken cancellationToken)
        {
            var inputFrames = ReadVideoFramesAsync(input, cancellationToken);
            var resultFrames = _pipeline switch
            {
                ExtractorPipeline extractorPipeline => extractorPipeline.RunAsync(new ExtractorStreamOptions
                {
                    Stream = inputFrames,
                    IsInverted = options.IsInverted,
                    IsTileEnabled = options.IsTileEnabled,
                    MaxTileSize = options.TileSize,
                    TileOverlap = options.TileOverlap,
                    MergeInput = options.MergeInput
                }, _progressRelayRunCallback, cancellationToken),
                PosePipeline posePipeline => posePipeline.RunAsync(new PoseStreamOptions
                {
                    Stream = inputFrames,
                    Detections = options.Detections,
                    BodyConfidence = options.BodyConfidence,
                    JointConfidence = options.JointConfidence,
                    ColorAlpha = options.ColorAlpha,
                    JointRadius = options.JointRadius,
                    BoneRadius = options.BoneRadius,
                    BoneThickness = options.BoneThickness,
                    IsTransparent = options.IsTransparent,
                    IsHandEnabled = options.IsHandEnabled,
                    IsFaceEnabled = options.IsFaceEnabled
                }, _progressRelayRunCallback, cancellationToken),
                BackgroundPipeline backgroundPipeline => ExtractBackgroundStreamAsync(backgroundPipeline, options, inputFrames, cancellationToken),
                _ => throw new Exception("Extract requires an extract pipeline to be loaded.")
            };
            return CreateStreamItemsAsync(resultFrames, cancellationToken);
        }


        /// <summary>
        /// Extracts the background of each video frame, the background pipeline has no stream run so the frames are processed one at a time.
        /// </summary>
        /// <param name="backgroundPipeline">The background pipeline.</param>
        /// <param name="options">The options.</param>
        /// <param name="inputFrames">The input frames.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private async IAsyncEnumerable<VideoFrame> ExtractBackgroundStreamAsync(BackgroundPipeline backgroundPipeline, ExtractImageRunOptions options, IAsyncEnumerable<VideoFrame> inputFrames, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var frame in inputFrames.WithCancellation(cancellationToken))
            {
                var backgroundOptions = new BackgroundImageOptions
                {
                    Image = frame.Frame,
                    Mode = (TensorStack.VisionCpp.BackgroundMode)options.Mode,
                    IsTransparentSupported = options.IsTransparentSupported
                };
                var resultImage = await backgroundPipeline.RunAsync(backgroundOptions, _progressRelayRunCallback, cancellationToken);
                yield return new VideoFrame(frame.Index, resultImage, frame.SourceFrameRate);
            }
        }


        /// <summary>
        /// Converts the video frames to stream items.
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
        /// Reads the stream items as video frames.
        /// </summary>
        /// <param name="input">The items streamed from the client.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private static async IAsyncEnumerable<VideoFrame> ReadVideoFramesAsync(IAsyncEnumerable<PipelineStreamItem> input, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var item in input.WithCancellation(cancellationToken))
            {
                yield return item.ToVideoFrame();
            }
        }


        /// <summary>
        /// Extracts the image.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The extracted image.</returns>
        private async Task<ImageTensor> ExtractImageAsync(ExtractImageRunOptions options, CancellationToken cancellationToken)
        {
            var inputImage = options.InputImages.FirstOrDefault() ?? throw new Exception("No input image to extract.");
            return _pipeline switch
            {
                ExtractorPipeline extractorPipeline => await extractorPipeline.RunAsync(new ExtractorImageOptions
                {
                    Image = inputImage,
                    IsInverted = options.IsInverted,
                    IsTileEnabled = options.IsTileEnabled,
                    MaxTileSize = options.TileSize,
                    TileOverlap = options.TileOverlap,
                    MergeInput = options.MergeInput
                }, _progressRelayRunCallback, cancellationToken),
                BackgroundPipeline backgroundPipeline => await backgroundPipeline.RunAsync(new BackgroundImageOptions
                {
                    Image = inputImage,
                    Mode = (TensorStack.VisionCpp.BackgroundMode)options.Mode,
                    IsTransparentSupported = options.IsTransparentSupported
                }, _progressRelayRunCallback, cancellationToken),
                PosePipeline posePipeline => await posePipeline.RunAsync(new PoseImageOptions
                {
                    Image = inputImage,
                    Detections = options.Detections,
                    BodyConfidence = options.BodyConfidence,
                    JointConfidence = options.JointConfidence,
                    ColorAlpha = options.ColorAlpha,
                    JointRadius = options.JointRadius,
                    BoneRadius = options.BoneRadius,
                    BoneThickness = options.BoneThickness,
                    IsTransparent = options.IsTransparent,
                    IsHandEnabled = options.IsHandEnabled,
                    IsFaceEnabled = options.IsFaceEnabled
                }, _progressRelayRunCallback, cancellationToken),
                SegmentPipeline segmentPipeline => await segmentPipeline.RunAsync(new SegmentImageOptions
                {
                    Image = inputImage,
                    PosX = options.PosX,
                    PosY = options.PosY,
                    Width = options.Width,
                    Height = options.Height
                }, _progressRelayRunCallback, cancellationToken),
                _ => throw new Exception("Extract requires an extract pipeline to be loaded.")
            };
        }


        /// <summary>
        /// Relays environment setup progress to the client.
        /// </summary>
        /// <param name="progress">The progress.</param>
        private void UpdateProgress(IRunProgress progress)
        {
            if (progress is TensorStack.Common.Pipeline.PipelineProgress pipelineProgress)
                EnqueueProgress(pipelineProgress.ToProgress());
        }


        /// <summary>
        /// Relays run progress to the client.
        /// </summary>
        /// <param name="progress">The progress.</param>
        private void UpdateProgress(RunProgress progress)
        {
            EnqueueProgress(new PipelineProgress
            {
                Key = "Generate",
                Subkey = "Step",
                Value = progress.Value,
                Maximum = progress.Maximum,
                Message = progress.Message,
                Elapsed = (float)progress.Elapsed.TotalMilliseconds
            });
        }


        /// <summary>
        /// Sends the loading progress, the app shows the localized message of the subkey.
        /// </summary>
        /// <param name="subkey">The subkey.</param>
        private async Task SendLoadingProgress(string subkey)
        {
            await QueueProgress(new PipelineProgress { Key = "Load", Subkey = subkey });
        }


        /// <summary>
        /// The Canny edge detector thresholds read from the model file.
        /// </summary>
        private sealed record CannyOptions
        {
            public int LowThreshold { get; init; } = 100;
            public int HighThreshold { get; init; } = 200;
        }
    }
}
