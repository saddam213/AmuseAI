using Amuse.App.Common;
using Amuse.App.PromptBuilder;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.App.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using TensorStack.Common;
using TensorStack.Common.Tensor;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Image;
using TensorStack.WPF.Services;

namespace Amuse.App.Views
{
    /// <summary>
    /// Interaction logic for ImageEditView.xaml
    /// </summary>
    public partial class ImageEditView : ViewBaseDiffusion, IPromptImageSource
    {
        private const int GridImageCount = 4;

        private ImageInput _sourceImage1;
        private ImageInput _sourceImage2;
        private ImageInput _sourceImage3;
        private ImageInput _sourceImage4;

        public ImageEditView(Settings settings, NavigationService navigationService, IModelDownloadService downloadService, IModelAccessService modelAccessService, IStableDiffusionCppService stableDiffusionCppService, IExtractService extractService, IUpscaleService upscaleService, IHistoryService historyService, ILogger<ImageEditView> logger)
            : base(settings, navigationService, downloadService, modelAccessService, stableDiffusionCppService.GetHost(View.ImageEdit), extractService, upscaleService, historyService, logger)
        {
            InitializeComponent();
            SetBinding(IsSourceListEnabledProperty, new Binding($"{nameof(Options)}.{nameof(GenerateInputOptions.IsSourceListEnabled)}") { Source = this, Mode = BindingMode.OneWay });
        }

        public static readonly DependencyProperty IsSourceListEnabledProperty = DependencyProperty.Register(nameof(IsSourceListEnabled), typeof(bool), typeof(ImageEditView), new PropertyMetadata<ImageEditView>((c) => c.OnSourceListChanged()));

        public override View View => View.ImageEdit;

        /// <summary>
        /// Gets a value indicating whether the source images are in the reference list, for more images than the grid has.
        /// </summary>
        public bool IsSourceListEnabled
        {
            get { return (bool)GetValue(IsSourceListEnabledProperty); }
        }

        /// <summary>
        /// Gets or sets the source image1.
        /// </summary>
        public ImageInput SourceImage1
        {
            get { return _sourceImage1; }
            set { SetProperty(ref _sourceImage1, value); }
        }

        /// <summary>
        /// Gets or sets the source image2.
        /// </summary>
        public ImageInput SourceImage2
        {
            get { return _sourceImage2; }
            set { SetProperty(ref _sourceImage2, value); }
        }

        /// <summary>
        /// Gets or sets the source image3.
        /// </summary>
        public ImageInput SourceImage3
        {
            get { return _sourceImage3; }
            set { SetProperty(ref _sourceImage3, value); }
        }

        /// <summary>
        /// Gets or sets the source image4.
        /// </summary>
        public ImageInput SourceImage4
        {
            get { return _sourceImage4; }
            set { SetProperty(ref _sourceImage4, value); }
        }


        /// <summary>
        /// Gets a value indicating whether the view needs its input images at the size it generates at.
        /// </summary>
        public bool IsPromptImageCropRequired => false;

        /// <summary>
        /// Gets the number of input images the view has with the model that is loaded.
        /// </summary>
        public int GetPromptImageMaxCount()
        {
            if (IsSourceListEnabled)
                return ReferenceControl.ImageMaxCount;

            return Options is null ? 0 : PromptImageSlots.GetMaxCount(GetPromptImageSlots());
        }


        /// <summary>
        /// Gets the image inputs of the view: their images and whether they are switched on.
        /// </summary>
        private PromptImageSlot[] GetPromptImageSlots()
        {
            return
            [
                new PromptImageSlot { Image = _sourceImage1, IsEnabled = Options.IsSource1Enabled },
                new PromptImageSlot { Image = _sourceImage2, IsEnabled = Options.IsSource2Enabled },
                new PromptImageSlot { Image = _sourceImage3, IsEnabled = Options.IsSource3Enabled },
                new PromptImageSlot { Image = _sourceImage4, IsEnabled = Options.IsSource4Enabled }
            ];
        }


        /// <summary>
        /// Gets the input images of the view, they are the reference images of the Prompt Studio.
        /// </summary>
        public List<ImageInput> GetPromptImages()
        {
            if (IsSourceListEnabled)
                return ReferenceControl.GetImageReferences();

            return Options is null ? [] : PromptImageSlots.GetImages(GetPromptImageSlots());
        }


        /// <summary>
        /// Sets the input images of the view to the reference images of the Prompt Studio, the inputs that are given an image are the ones that are used.
        /// </summary>
        /// <param name="images">The reference images, in order.</param>
        public void SetPromptImages(List<ImageInput> images)
        {
            if (Options is null)
                return;

            if (IsSourceListEnabled)
            {
                ReferenceControl.SetImageReferences(images);
                return;
            }

            var slots = PromptImageSlots.Assign(images, GetPromptImageSlots());
            SourceImage1 = slots[0].Image;
            SourceImage2 = slots[1].Image;
            SourceImage3 = slots[2].Image;
            SourceImage4 = slots[3].Image;
            Options.IsSource1Enabled = slots[0].IsEnabled;
            Options.IsSource2Enabled = slots[1].IsEnabled;
            Options.IsSource3Enabled = slots[2].IsEnabled;
            Options.IsSource4Enabled = slots[3].IsEnabled;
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
        /// Loads the inputs of a history item, into the reference list when the item was made with it.
        /// </summary>
        /// <param name="inputs">The inputs of the history item.</param>
        /// <returns>The files of the inputs that no longer exist.</returns>
        protected override Task<List<string>> LoadHistoryInputsAsync(HistoryInput[] inputs)
        {
            if (IsSourceListEnabled && inputs.Any(x => x.Slot == nameof(SourceImage1)))
                return ReferenceControl.SetReferencesAsync(inputs);

            return base.LoadHistoryInputsAsync(inputs);
        }


        /// <summary>
        /// Moves the source images to the reference list or back to the grid, images the grid has no place for stay in the list.
        /// </summary>
        private Task OnSourceListChanged()
        {
            if (IsSourceListEnabled)
            {
                var images = new List<ImageInput>();
                images.AddIfNotNull(_sourceImage1);
                images.AddIfNotNull(_sourceImage2);
                images.AddIfNotNull(_sourceImage3);
                images.AddIfNotNull(_sourceImage4);
                ReferenceControl.SetLeadingImages(images, GridImageCount);
                return Task.CompletedTask;
            }

            var references = ReferenceControl.ReferenceCollection.Select(x => x.Image).ToArray();
            SourceImage1 = references.ElementAtOrDefault(0);
            SourceImage2 = references.ElementAtOrDefault(1);
            SourceImage3 = references.ElementAtOrDefault(2);
            SourceImage4 = references.ElementAtOrDefault(3);
            return Task.CompletedTask;
        }


        /// <summary>
        /// Execute thge pipeline.
        /// </summary>
        protected override async Task ExecuteAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation($"[ImageEdit] [Execute] Executing pipeline...");

            try
            {
                var previousImage = ResultImage;
                Progress.Clear();
                Statistics.Clear();
                ResultImage = default;
                CompareImage = default;
                Statistics.Start();

                // Options
                var options = Options with { InputImages = GetInputTensors() };

                // Execute
                var resultTensor = await ExecuteImageDiffusionAsync(options);

                // Upscale
                resultTensor = await ExecuteImageUpscaleAsync(resultTensor);

                // Result
                Statistics.Stop();
                ResultImage = await resultTensor.ToImageInputAsync();
                CompareImage = GetCompareImage();

                // History
                await SaveHistoryAsync(options);
                Logger.LogInformation("[ImageEdit] [Execute] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[ImageEdit] [Execute] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[ImageEdit] [Execute] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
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
        /// <returns>A Task representing the asynchronous operation.</returns>
        protected override async Task ExecuteAutomationAsync()
        {
            IsAutomating = true;
            var timestamp = Stopwatch.GetTimestamp();
            Logger.LogInformation($"[ImageEdit] [ExecuteAutomation] Executing pipeline...");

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
                await foreach (var automationJob in AutomationManager.CreateJobsAsync(AutomationOptions, Options, MediaType.Image, MediaType.Image))
                {
                    PreviewImage = default;
                    cancellationToken.ThrowIfCancellationRequested();

                    // Source
                    if (!automationJob.InputImages.IsNullOrEmpty())
                        SetSourceImage(automationJob.InputImages[0]);

                    // Options
                    var options = automationJob.GenerateOptions with { InputImages = GetInputTensors() };

                    // Execute
                    var resultTensor = await ExecuteImageDiffusionAsync(options);

                    // Upscale
                    resultTensor = await ExecuteImageUpscaleAsync(resultTensor);

                    // Result
                    ResultImage = await resultTensor.ToImageInputAsync();
                    CompareImage = GetCompareImage();

                    // History
                    if (AutomationOptions.IsHistoryEnabled)
                    {
                        await SaveHistoryAsync(options);
                    }

                    await automationJob.SaveAsync(ResultImage);
                    AutomationProgress.Update(automationJob.Id, automationJob.Count, $"{AppDefault.Automation}: {automationJob.Id}/{automationJob.Count}");
                }

                Statistics.Stop();
                Logger.LogInformation("[ImageEdit] [ExecuteAutomation] Executing pipeline complete, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (OperationCanceledException)
            {
                Statistics.Clear();
                Logger.LogInformation("[ImageEdit] [ExecuteAutomation] Executing pipeline cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
            }
            catch (Exception ex)
            {
                Statistics.Clear();
                IsPipelineLoaded = Host.IsLoaded;
                Logger.LogError(ex, "[ImageEdit] [ExecuteAutomation] An exception occurred executing pipeline, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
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
        /// Gets the input tensors.
        /// </summary>
        private List<ImageTensor> GetInputTensors()
        {
            if (IsSourceListEnabled)
                return [.. ReferenceControl.GetImageReferences()];

            var inputImages = new List<ImageTensor>();
            if (Options.IsSource1Enabled)
                inputImages.AddIfNotNull(_sourceImage1);
            if (Options.IsSource2Enabled)
                inputImages.AddIfNotNull(_sourceImage2);
            if (Options.IsSource3Enabled)
                inputImages.AddIfNotNull(_sourceImage3);
            if (Options.IsSource4Enabled)
                inputImages.AddIfNotNull(_sourceImage4);

            return inputImages;
        }


        /// <summary>
        /// Sets the first source image, in the grid or the reference list.
        /// </summary>
        /// <param name="image">The image.</param>
        private void SetSourceImage(ImageInput image)
        {
            if (IsSourceListEnabled)
                ReferenceControl.SetImageReferences([image, .. ReferenceControl.GetImageReferences().Skip(1)]);
            else
                SourceImage1 = image;
        }


        /// <summary>
        /// Gets the first source image, the result is compared with it.
        /// </summary>
        private ImageInput GetCompareImage()
        {
            return IsSourceListEnabled ? ReferenceControl.GetImageReferences().FirstOrDefault() : _sourceImage1;
        }


        /// <summary>
        /// Gets the source images and the files they were loaded from, for a history item.
        /// </summary>
        private HistoryInput[] GetHistoryInputs()
        {
            if (IsSourceListEnabled)
                return HistoryInput.CreateList([.. ReferenceControl.GetImageReferences().Select((x, i) => HistoryInput.Create($"SourceImage{i + 1}", x))]);

            return HistoryInput.CreateList(HistoryInput.Create(nameof(SourceImage1), _sourceImage1), HistoryInput.Create(nameof(SourceImage2), _sourceImage2), HistoryInput.Create(nameof(SourceImage3), _sourceImage3), HistoryInput.Create(nameof(SourceImage4), _sourceImage4));
        }


        /// <summary>
        /// Save history
        /// </summary>
        /// <param name="options">The options.</param>
        private async Task<ImageInput> SaveHistoryAsync(GenerateInputOptions options)
        {
            Logger.LogInformation($"[ImageEdit] [SaveHistory] Saving history...");
            var result = await HistoryService.AddAsync(ResultImage, new DiffusionHistory
            {
                Options = options,
                Model = CurrentPipeline.DiffusionModel.Name,
                Models = HistoryModels.Create(CurrentPipeline),
                Inputs = GetHistoryInputs(),
                LoraModels = CurrentPipeline.LoraAdapterModel?.Select(x => x.Name).ToArray(),
                UpscaleModel = CurrentPipeline?.UpscaleModel?.Name,
                UpscaleOptions = CurrentPipeline?.UpscaleModel is not null ? UpscaleOptions : null,
                Source = View.ImageEdit,
            });
            Logger.LogInformation($"[ImageEdit] [SaveHistory] History saved.");
            return result;
        }
    }
}