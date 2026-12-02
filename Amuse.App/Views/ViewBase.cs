using Amuse.App.Common;
using Amuse.App.Controls;
using Amuse.App.Resources;
using Amuse.App.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TensorStack.Media.Audio;
using TensorStack.Media.Video;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Image;
using TensorStack.WPF.Services;

namespace Amuse.App.Views
{
    public abstract class ViewBase : ViewControl
    {
        private bool _isViewBusy;

        /// <summary>
        /// Initializes a new instance of the <see cref="ViewBase"/> class.
        /// </summary>
        public ViewBase(Settings settings, NavigationService navigationService, IModelDownloadService downloadService, IModelAccessService modelAccessService, IHistoryService historyService, ILogger logger)
            : base(navigationService)
        {
            Logger = logger;
            Settings = settings;
            HistoryService = historyService;
            DownloadService = downloadService;
            ModelAccessService = modelAccessService;
            Progress = new ProgressInfo();
            ViewName = View.ToString();
            CancelCommand = new AsyncRelayCommand(CancelAsync, CanCancel);
        }

        /// <summary>
        /// Gets the view.
        /// </summary>
        public abstract View View { get; }

        /// <summary>
        /// Gets the identifier.
        /// </summary>
        public override int Id => (int)View;

        /// <summary>
        /// Gets the name of the view.
        /// </summary>
        public string ViewName { get; }

        /// <summary>
        /// Gets the logger.
        /// </summary>
        public ILogger Logger { get; }

        /// <summary>
        /// Gets the settings.
        /// </summary>
        public Settings Settings { get; }

        /// <summary>
        /// Gets the progress.
        /// </summary>
        public ProgressInfo Progress { get; }

        /// <summary>
        /// Gets the history service.
        /// </summary>
        public IHistoryService HistoryService { get; }

        /// <summary>
        /// Gets the download service.
        /// </summary>
        public IModelDownloadService DownloadService { get; }

        /// <summary>
        /// Gets the model access service, asked before a pipeline's models load.
        /// </summary>
        public IModelAccessService ModelAccessService { get; }

        /// <summary>
        /// Gets or sets the cancel command.
        /// </summary>
        public AsyncRelayCommand CancelCommand { get; set; }

        /// <summary>
        /// Gets or sets the cancellation token source.
        /// </summary>
        public CancellationTokenSource CancellationTokenSource { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether this view busy.
        /// </summary>
        /// <value><c>true</c> if this i view busy; otherwise, <c>false</c>.</value>
        public bool IsViewBusy
        {
            get { return _isViewBusy; }
            set { SetProperty(ref _isViewBusy, value); }
        }


        /// <summary>
        /// On View Open
        /// </summary>
        /// <param name="args">The arguments.</param>
        public override Task OpenAsync(OpenViewArgs args = null)
        {
            if (args is ModelOpenArgs modelOpenArgs)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => SelectModel(modelOpenArgs.Model));

            return base.OpenAsync(args);
        }


        /// <summary>
        /// Selects the model in the view's model control, if the view has one.
        /// </summary>
        /// <param name="model">The model.</param>
        private void SelectModel(IGenerateModel model)
        {
            var modelControl = FindName("ModelControl");
            if (modelControl is DiffusionModelControl diffusionModelControl && model is DiffusionModel diffusionModel)
                diffusionModelControl.SelectModel(diffusionModel);
            else if (modelControl is LanguageModelControl languageModelControl && model is LanguageModel languageModel)
                languageModelControl.SelectModel(languageModel);
        }


        /// <summary>
        /// Requests access to load the models of the pipeline, asking what to do with any loaded model it conflicts with.
        /// </summary>
        /// <param name="pipeline">The pipeline to load.</param>
        /// <exception cref="OperationCanceledException">The load was canceled.</exception>
        protected async Task RequestModelAccessAsync(PipelineModel pipeline)
        {
            if (!await ModelAccessService.RequestAccessAsync(pipeline))
                throw new OperationCanceledException();
        }


        /// <summary>
        /// Cancel as an asynchronous operation.
        /// </summary>
        protected virtual async Task CancelAsync()
        {
            if (CancellationTokenSource != null && !CancellationTokenSource.IsCancellationRequested)
                await CancellationTokenSource.CancelAsync();
        }


        /// <summary>
        /// Determines whether this process can cancel.
        /// </summary>
        protected virtual bool CanCancel()
        {
            return CancellationTokenSource != null && !CancellationTokenSource.IsCancellationRequested;
        }


        /// <summary>
        /// Gets the file that is dragged over the options of the view, the control named InputControl, null when it is anything else or is elsewhere.
        /// </summary>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        /// <returns>The file, or null.</returns>
        protected string GetDraggedHistoryFile(DragEventArgs e)
        {
            if (FindName("InputControl") is not FrameworkElement inputControl)
                return null;

            var position = e.GetPosition(inputControl);
            if (position.X < 0 || position.Y < 0 || position.X > inputControl.ActualWidth || position.Y > inputControl.ActualHeight)
                return null;

            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length != 1)
                return null;

            return files[0];
        }


        /// <summary>
        /// Restores the inputs of a history item into the view, the inputs whose file no longer exists are shown to the user in one message.
        /// </summary>
        /// <param name="inputs">The inputs of the history item, or null.</param>
        protected async Task RestoreHistoryInputsAsync(HistoryInput[] inputs)
        {
            var missingInputs = await LoadHistoryInputsAsync(inputs ?? []);
            Logger.LogInformation("[{View}] [RestoreHistory] History inputs restored, Inputs: {Inputs}, Missing: {Missing}", ViewName, inputs?.Length ?? 0, missingInputs.Count);
            if (missingInputs.Count > 0)
                await DialogService.ShowMessageAsync(AppDefault.HistoryRestoreTitle, string.Format(AppDefault.HistoryInputsMissingMessage, string.Join(Environment.NewLine, missingInputs)));
        }


        /// <summary>
        /// Loads the inputs of a history item into the inputs of the view they were in, an input is found by the name of its property.
        /// A view that keeps its inputs somewhere else loads them there.
        /// </summary>
        /// <param name="inputs">The inputs of the history item.</param>
        /// <returns>The files of the inputs that no longer exist.</returns>
        protected virtual async Task<List<string>> LoadHistoryInputsAsync(HistoryInput[] inputs)
        {
            var missingInputs = new List<string>();
            foreach (var input in inputs)
            {
                var property = GetType().GetProperty(input.Slot);
                if (property is null || !property.CanWrite)
                    continue;

                if (!File.Exists(input.Path))
                {
                    missingInputs.Add(input.Path);
                    continue;
                }

                if (property.PropertyType == typeof(ImageInput))
                    property.SetValue(this, new ImageInput(input.Path));
                else if (property.PropertyType == typeof(VideoInputStream))
                    property.SetValue(this, await VideoInputStream.CreateAsync(input.Path));
                else if (property.PropertyType == typeof(AudioInputStream))
                    property.SetValue(this, await AudioInputStream.CreateAsync(input.Path));
            }
            return missingInputs;
        }


        /// <summary>
        /// Determines whether a history item was made with a language model, an item without model ids is told by the view it was made in.
        /// </summary>
        /// <param name="history">The history item.</param>
        protected static bool IsLanguageHistory(DiffusionHistory history)
        {
            if (history.Models is not null)
                return history.Models.LanguageModelId > 0;

            return history.Source == View.TextInstruct || history.Source == View.TextConverse || history.Source == View.ImageToText;
        }
    }
}
