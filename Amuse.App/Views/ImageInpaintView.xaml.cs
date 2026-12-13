using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.App.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Image;
using TensorStack.WPF.Services;

namespace Amuse.App.Views
{
    /// <summary>
    /// Interaction logic for ImageInpaintView.xaml
    /// </summary>
    public partial class ImageInpaintView : ViewBaseDiffusion
    {
        private readonly ISegmentService _segmentService;
        private ImageInput _sourceImage;
        private ImageInput _sourceImageMask;

        public ImageInpaintView(Settings settings, NavigationService navigationService, IModelDownloadService downloadService, IModelAccessService modelAccessService, IStableDiffusionCppService stableDiffusionCppService, IExtractService extractService, IUpscaleService upscaleService, IHistoryService historyService, ISegmentService segmentService, ILogger<ImageInpaintView> logger)
            : base(settings, navigationService, downloadService, modelAccessService, stableDiffusionCppService.GetHost(View.ImageInpaint), extractService, upscaleService, historyService, logger)
        {
            _segmentService = segmentService;
            InitializeComponent();
            ImageEditControl.SegmentFunc = SegmentAsync;
        }

        public override View View => View.ImageInpaint;

        /// <summary>
        /// Gets or sets the source image.
        /// </summary>
        public ImageInput SourceImage
        {
            get { return _sourceImage; }
            set { SetProperty(ref _sourceImage, value); }
        }

        /// <summary>
        /// Gets or sets the source image mask.
        /// </summary>
        public ImageInput SourceImageMask
        {
            get { return _sourceImageMask; }
            set { SetProperty(ref _sourceImageMask, value); }
        }


        /// <summary>
        /// On View Open
        /// </summary>
        public override async Task OpenAsync(OpenViewArgs args = null)
        {
            await base.OpenAsync(args);
            if (!IsPipelineLoaded)
                ModelControl.SetPipeline(Host.Pipeline);
        }


        /// <summary>
        /// Creates the mask of the object clicked or boxed on the input image.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The object mask, <c>null</c> when it failed.</returns>
        private async Task<ImageInput> SegmentAsync(SegmentRequest request)
        {
            var timestamp = Stopwatch.GetTimestamp();
            try
            {
                if (_segmentService.GetModel() is null)
                {
                    await DialogService.ShowErrorAsync(AppErrors.SegmentObjectTitle, AppErrors.SegmentModelNotInstalled);
                    return null;
                }

                var mask = await _segmentService.SegmentAsync(View, CurrentPipeline?.Device, request.Image, request.X, request.Y, request.Width, request.Height);
                Logger.LogInformation("[ImageInpaint] [Segment] Object selected, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                return new ImageInput(mask);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[ImageInpaint] [Segment] An exception occurred selecting object, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.SegmentObjectTitle, ex.Message);
                return null;
            }
        }


        /// <summary>
        /// Execute the pipeline.
        /// </summary>
        protected override async Task ExecuteAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[ImageInpaint] [Execute] Executing pipeline...");

            try
            {
                Progress.Clear();
                Statistics.Clear();
                ResultImage = default;
                CompareImage = default;
                Statistics.Start();

                var inputImage = ImageEditControl.GetImage();
                var inputMask = MaskBlend.Grow(ImageEditControl.GetImageMask(), Options.MaskGrow);
                var options = Options with { };
                options.InputImages = [inputImage, inputMask];
                var resultTensor = await ExecuteImageDiffusionAsync(options);
                resultTensor = MaskBlend.Composite(inputImage, resultTensor, inputMask, options.MaskFeather);
                resultTensor = await ExecuteImageUpscaleAsync(resultTensor);

                Statistics.Stop();
                ResultImage = await resultTensor.ToImageInputAsync();
                CompareImage = inputImage;
                await SaveHistoryAsync(options);
                Logger.LogInformation("[ImageInpaint] [Execute] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[ImageInpaint] [Execute] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[ImageInpaint] [Execute] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.ExecutePipelineTitle, ex.Message);
            }
            finally
            {
                Progress.Clear();
                PreviewImage = default;
            }
        }


        /// <summary>
        /// Executes the pipeline automation, the image and mask are taken once when it starts.
        /// </summary>
        protected override async Task ExecuteAutomationAsync()
        {
            IsAutomating = true;
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[ImageInpaint] [ExecuteAutomation] Executing pipeline...");

            try
            {
                Progress.Clear();
                AutomationProgress.Clear();
                Statistics.Clear();
                ResultImage = default;
                CompareImage = default;
                Statistics.Start();
                CancellationTokenSource = new CancellationTokenSource();

                AutomationProgress.Indeterminate(AppDefault.AutomationStarted);
                var cancellationToken = CancellationTokenSource.Token;
                var inputImage = ImageEditControl.GetImage();
                var inputMask = MaskBlend.Grow(ImageEditControl.GetImageMask(), Options.MaskGrow);
                await foreach (var automationJob in AutomationManager.CreateJobsAsync(AutomationOptions, Options, MediaType.Image, MediaType.Image))
                {
                    PreviewImage = default;
                    cancellationToken.ThrowIfCancellationRequested();

                    var options = automationJob.GenerateOptions with
                    {
                        InputImages = [inputImage, inputMask]
                    };
                    var resultTensor = await ExecuteImageDiffusionAsync(options);
                    resultTensor = MaskBlend.Composite(inputImage, resultTensor, inputMask, options.MaskFeather);
                    resultTensor = await ExecuteImageUpscaleAsync(resultTensor);

                    ResultImage = await resultTensor.ToImageInputAsync();
                    CompareImage = inputImage;
                    if (AutomationOptions.IsHistoryEnabled)
                        await SaveHistoryAsync(options);

                    await automationJob.SaveAsync(ResultImage);
                    AutomationProgress.Update(automationJob.Id, automationJob.Count, $"{AppDefault.Automation}: {automationJob.Id}/{automationJob.Count}");
                }

                Statistics.Stop();
                Logger.LogInformation("[ImageInpaint] [ExecuteAutomation] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[ImageInpaint] [ExecuteAutomation] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[ImageInpaint] [ExecuteAutomation] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.ExecuteAutomationTitle, ex.Message);
            }
            finally
            {
                Progress.Clear();
                AutomationProgress.Clear();
                IsAutomating = false;
                CancellationTokenSource?.Dispose();
                CancellationTokenSource = null;
                PreviewImage = default;
            }
        }


        /// <summary>
        /// Determines whether this instance can execute, an image at the crop size and a mask are needed.
        /// </summary>
        protected override bool CanExecute()
        {
            return base.CanExecute()
                && ImageEditControl.HasSourceImage
                && !ImageEditControl.IsCropRequired
                && ImageEditControl.IsMaskModified;
        }


        /// <summary>
        /// Save history
        /// </summary>
        /// <param name="options">The options.</param>
        private async Task SaveHistoryAsync(GenerateInputOptions options)
        {
            Logger.LogInformation("[ImageInpaint] [SaveHistory] Saving history...");
            await HistoryService.AddAsync(ResultImage, new DiffusionHistory
            {
                Options = options,
                Model = CurrentPipeline.DiffusionModel.Name,
                Models = HistoryModels.Create(CurrentPipeline),
                Inputs = HistoryInput.CreateList(HistoryInput.Create(nameof(SourceImage), _sourceImage), HistoryInput.Create(nameof(SourceImageMask), _sourceImageMask)),
                LoraModels = CurrentPipeline.LoraAdapterModel?.Select(x => x.Name).ToArray(),
                UpscaleModel = CurrentPipeline?.UpscaleModel?.Name,
                UpscaleOptions = CurrentPipeline?.UpscaleModel is not null ? UpscaleOptions : null,
                Source = View.ImageInpaint,
            });
            Logger.LogInformation("[ImageInpaint] [SaveHistory] History saved.");
        }
    }
}