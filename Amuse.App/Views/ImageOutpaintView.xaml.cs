using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.App.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TensorStack.Common;
using TensorStack.Common.Tensor;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Image;
using TensorStack.WPF.Services;

namespace Amuse.App.Views
{
    /// <summary>
    /// Interaction logic for ImageOutpaintView.xaml
    /// </summary>
    public partial class ImageOutpaintView : ViewBaseDiffusion
    {
        private ImageInput _sourceImage;
        private string _anchorName = "Center";
        private double _expandScale = 1;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImageOutpaintView"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="navigationService">The navigation service.</param>
        /// <param name="downloadService">The download service.</param>
        /// <param name="modelAccessService">The model access service.</param>
        /// <param name="stableDiffusionCppService">The StableDiffusion.cpp service.</param>
        /// <param name="extractService">The extract service.</param>
        /// <param name="upscaleService">The upscale service.</param>
        /// <param name="historyService">The history service.</param>
        /// <param name="logger">The logger.</param>
        public ImageOutpaintView(Settings settings, NavigationService navigationService, IModelDownloadService downloadService, IModelAccessService modelAccessService, IStableDiffusionCppService stableDiffusionCppService, IExtractService extractService, IUpscaleService upscaleService, IHistoryService historyService, ILogger<ImageOutpaintView> logger)
            : base(settings, navigationService, downloadService, modelAccessService, stableDiffusionCppService.GetHost(View.ImageOutpaint), extractService, upscaleService, historyService, logger)
        {
            ExpandCommand = new RelayCommand<string>(Expand, CanPlace);
            AspectCommand = new RelayCommand<string>(SetAspect, CanPlace);
            InitializeComponent();
            ImageEditControl.CanvasSizeChanged += ImageEditControl_CanvasSizeChanged;
        }

        public override View View => View.ImageOutpaint;
        public RelayCommand<string> ExpandCommand { get; }
        public RelayCommand<string> AspectCommand { get; }
        public IReadOnlyList<string> AnchorNames { get; } = ["TopLeft", "Top", "TopRight", "Left", "Center", "Right", "BottomLeft", "Bottom", "BottomRight"];

        public ImageInput SourceImage
        {
            get { return _sourceImage; }
            set
            {
                SetProperty(ref _sourceImage, value);
                ApplyPlacement();
            }
        }

        public string AnchorName
        {
            get { return _anchorName; }
            set
            {
                SetProperty(ref _anchorName, value ?? "Center");
                ApplyPlacement();
            }
        }


        /// <summary>
        /// On View Open
        /// </summary>
        /// <param name="args">The open arguments.</param>
        public override async Task OpenAsync(OpenViewArgs args = null)
        {
            await base.OpenAsync(args);
            if (!IsPipelineLoaded)
                ModelControl.SetPipeline(Host.Pipeline);
        }


        /// <summary>
        /// Execute the pipeline.
        /// </summary>
        protected override async Task ExecuteAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[ImageOutpaint] [Execute] Executing pipeline...");

            try
            {
                Progress.Clear();
                Statistics.Clear();
                ResultImage = default;
                CompareImage = default;
                Statistics.Start();

                var outpaintInput = CreateOutpaintInput();
                var options = Options with { };
                options.InputImages = [outpaintInput.Image, outpaintInput.Mask];
                var resultTensor = await ExecuteImageDiffusionAsync(options);
                resultTensor = MaskBlend.Composite(outpaintInput.Image, resultTensor, outpaintInput.Mask, options.MaskFeather);
                resultTensor = await ExecuteImageUpscaleAsync(resultTensor);

                Statistics.Stop();
                ResultImage = await resultTensor.ToImageInputAsync();
                CompareImage = outpaintInput.Image;
                await SaveHistoryAsync(options);
                Logger.LogInformation("[ImageOutpaint] [Execute] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[ImageOutpaint] [Execute] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[ImageOutpaint] [Execute] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.ExecutePipelineTitle, ex.Message);
            }
            finally
            {
                Progress.Clear();
                PreviewImage = default;
            }
        }


        /// <summary>
        /// Executes the pipeline automation.
        /// </summary>
        protected override async Task ExecuteAutomationAsync()
        {
            IsAutomating = true;
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation("[ImageOutpaint] [ExecuteAutomation] Executing pipeline...");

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
                var outpaintInput = CreateOutpaintInput();
                await foreach (var automationJob in AutomationManager.CreateJobsAsync(AutomationOptions, Options, MediaType.Image, MediaType.Image))
                {
                    PreviewImage = default;
                    cancellationToken.ThrowIfCancellationRequested();

                    var options = automationJob.GenerateOptions with
                    {
                        InputImages = [outpaintInput.Image, outpaintInput.Mask]
                    };
                    var resultTensor = await ExecuteImageDiffusionAsync(options);
                    resultTensor = MaskBlend.Composite(outpaintInput.Image, resultTensor, outpaintInput.Mask, options.MaskFeather);
                    resultTensor = await ExecuteImageUpscaleAsync(resultTensor);

                    ResultImage = await resultTensor.ToImageInputAsync();
                    CompareImage = outpaintInput.Image;
                    if (AutomationOptions.IsHistoryEnabled)
                        await SaveHistoryAsync(options);

                    await automationJob.SaveAsync(ResultImage);
                    AutomationProgress.Update(automationJob.Id, automationJob.Count, $"{AppDefault.Automation}: {automationJob.Id}/{automationJob.Count}");
                }

                Statistics.Stop();
                Logger.LogInformation("[ImageOutpaint] [ExecuteAutomation] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[ImageOutpaint] [ExecuteAutomation] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[ImageOutpaint] [ExecuteAutomation] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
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
        /// Determines whether this instance can execute.
        /// </summary>
        protected override bool CanExecute()
        {
            return Host.IsLoaded
                && !Host.IsExecuting
                && ImageEditControl.HasImage
                && HasOutpaintArea();
        }


        /// <summary>
        /// Makes room around the image, the percent is how much larger the canvas is than the image.
        /// </summary>
        /// <param name="percent">The percent, 0 fits the image to the canvas.</param>
        private void Expand(string percent)
        {
            _expandScale = 100.0 / (100.0 + double.Parse(percent, CultureInfo.InvariantCulture));
            ApplyPlacement();
        }


        /// <summary>
        /// Switches to the model resolution closest to a shape, the image keeps its placement.
        /// </summary>
        /// <param name="aspect">The shape, such as 16:9.</param>
        private void SetAspect(string aspect)
        {
            var parts = aspect.Split(':');
            var target = double.Parse(parts[0], CultureInfo.InvariantCulture) / double.Parse(parts[1], CultureInfo.InvariantCulture);
            var resolution = CurrentPipeline?.DiffusionModel?.Resolutions?
                .OrderBy(x => Math.Abs(Math.Log(x.Width / (double)x.Height / target)))
                .ThenByDescending(x => x.Width * x.Height)
                .FirstOrDefault();
            if (resolution is null)
                return;

            InputControl.SelectedResolution = resolution;
            ApplyPlacement();
        }


        /// <summary>
        /// Determines whether the image can be placed, a model and an image are needed.
        /// </summary>
        /// <param name="parameter">The command parameter.</param>
        private bool CanPlace(string parameter)
        {
            return IsPipelineLoaded && ImageEditControl.HasSourceImage;
        }


        /// <summary>
        /// Places the image at the expand size and anchor.
        /// </summary>
        private void ApplyPlacement()
        {
            var alignment = GetAlignment(_anchorName);
            ImageEditControl.SetImagePlacement(_expandScale, alignment.X, alignment.Y);
        }


        /// <summary>
        /// Keeps the placement when the canvas size changes with the resolution.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void ImageEditControl_CanvasSizeChanged(object sender, EventArgs e)
        {
            ApplyPlacement();
        }


        /// <summary>
        /// Gets the alignment of an anchor, 0 to 1 from the left and from the top.
        /// </summary>
        /// <param name="anchorName">The anchor name.</param>
        private static Alignment GetAlignment(string anchorName)
        {
            return anchorName switch
            {
                "TopLeft" => new Alignment(0, 0),
                "Top" => new Alignment(0.5, 0),
                "TopRight" => new Alignment(1, 0),
                "Left" => new Alignment(0, 0.5),
                "Right" => new Alignment(1, 0.5),
                "BottomLeft" => new Alignment(0, 1),
                "Bottom" => new Alignment(0.5, 1),
                "BottomRight" => new Alignment(1, 1),
                _ => new Alignment(0.5, 0.5)
            };
        }


        /// <summary>
        /// Determines whether the image leaves part of the canvas empty to fill.
        /// </summary>
        private bool HasOutpaintArea()
        {
            var bounds = ImageEditControl.GetImageBounds();
            if (bounds.IsEmpty || Options is null)
                return false;

            return bounds.Left >= 1 || bounds.Top >= 1 || bounds.Right <= Options.Width - 1 || bounds.Bottom <= Options.Height - 1;
        }


        /// <summary>
        /// Creates the image on its canvas and the mask of the empty canvas around it.
        /// </summary>
        private OutpaintInput CreateOutpaintInput()
        {
            var width = Options.Width;
            var height = Options.Height;
            var bounds = ImageEditControl.GetImageBounds();
            var image = CreateCanvasImage(ImageEditControl.Source.Image, bounds, width, height, ImageEditControl.CanvasColor);
            var mask = CreateOutpaintMask(bounds, width, height);
            return new OutpaintInput(new ImageInput(image), MaskBlend.Grow(new ImageInput(mask), Options.MaskGrow));
        }


        /// <summary>
        /// Draws the image on a canvas filled with the canvas colour.
        /// </summary>
        /// <param name="image">The image.</param>
        /// <param name="bounds">Where the image is drawn, in canvas pixels.</param>
        /// <param name="width">The canvas width.</param>
        /// <param name="height">The canvas height.</param>
        /// <param name="fillColor">The colour of the empty canvas.</param>
        private static BitmapSource CreateCanvasImage(BitmapSource image, Rect bounds, int width, int height, Color fillColor)
        {
            var drawingVisual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(drawingVisual, BitmapScalingMode.Fant);
            using (var drawingContext = drawingVisual.RenderOpen())
            {
                drawingContext.DrawRectangle(new SolidColorBrush(fillColor), null, new Rect(0, 0, width, height));
                drawingContext.DrawImage(image, bounds);
            }
            return RenderVisual(drawingVisual, width, height);
        }


        /// <summary>
        /// Creates the mask of the empty canvas, reaching a little into the image along the edges that border it.
        /// </summary>
        /// <param name="bounds">Where the image is drawn, in canvas pixels.</param>
        /// <param name="width">The canvas width.</param>
        /// <param name="height">The canvas height.</param>
        private static BitmapSource CreateOutpaintMask(Rect bounds, int width, int height)
        {
            var overlap = Math.Max(8, Math.Min(width, height) / 64);
            var left = bounds.Left >= 1 ? Math.Round(bounds.Left) + overlap : 0;
            var top = bounds.Top >= 1 ? Math.Round(bounds.Top) + overlap : 0;
            var right = bounds.Right <= width - 1 ? Math.Round(bounds.Right) - overlap : width;
            var bottom = bounds.Bottom <= height - 1 ? Math.Round(bounds.Bottom) - overlap : height;
            var drawingVisual = new DrawingVisual();
            RenderOptions.SetEdgeMode(drawingVisual, EdgeMode.Aliased);
            using (var drawingContext = drawingVisual.RenderOpen())
            {
                drawingContext.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
                if (right > left && bottom > top)
                    drawingContext.DrawRectangle(Brushes.Black, null, new Rect(left, top, right - left, bottom - top));
            }
            return RenderVisual(drawingVisual, width, height);
        }


        /// <summary>
        /// Renders a visual to a bitmap.
        /// </summary>
        /// <param name="drawingVisual">The visual.</param>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        private static BitmapSource RenderVisual(DrawingVisual drawingVisual, int width, int height)
        {
            var renderBitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            renderBitmap.Render(drawingVisual);
            renderBitmap.Freeze();
            return renderBitmap;
        }


        /// <summary>
        /// Save history
        /// </summary>
        /// <param name="options">The options.</param>
        private async Task<ImageInput> SaveHistoryAsync(GenerateInputOptions options)
        {
            Logger.LogInformation("[ImageOutpaint] [SaveHistory] Saving history...");
            var result = await HistoryService.AddAsync(ResultImage, new DiffusionHistory
            {
                Options = options,
                Model = CurrentPipeline.DiffusionModel.Name,
                Models = HistoryModels.Create(CurrentPipeline),
                Inputs = HistoryInput.CreateList(HistoryInput.Create(nameof(SourceImage), ImageEditControl.Source)),
                LoraModels = CurrentPipeline.LoraAdapterModel?.Select(x => x.Name).ToArray(),
                UpscaleModel = CurrentPipeline?.UpscaleModel?.Name,
                UpscaleOptions = CurrentPipeline?.UpscaleModel is not null ? UpscaleOptions : null,
                Source = View.ImageOutpaint,
            });
            Logger.LogInformation("[ImageOutpaint] [SaveHistory] History saved.");
            return result;
        }


        /// <summary>
        /// The image on its canvas and the mask of the area to fill.
        /// </summary>
        private sealed record OutpaintInput(ImageInput Image, ImageTensor Mask);


        /// <summary>
        /// The position of the image in the free space, 0 to 1 from the left and from the top.
        /// </summary>
        private sealed record Alignment(double X, double Y);
    }
}
