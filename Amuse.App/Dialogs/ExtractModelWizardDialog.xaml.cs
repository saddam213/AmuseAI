// Copyright (c) Adam Clark. All rights reserved.
// Licensed under the Apache 2.0 License.
using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TensorStack.WPF;
using TensorStack.WPF.Controls;

namespace Amuse.App.Dialogs
{
    /// <summary>
    /// Interaction logic for ExtractModelWizardDialog.xaml
    /// </summary>
    public partial class ExtractModelWizardDialog : DialogControl
    {
        private readonly IModelDownloadService _downloadService;
        private ExtractModel _selectedTemplate;
        private string _selectedName;
        private string _suggestedName;
        private ExtractModel _extractModel;

        /// <summary>
        /// Initializes a new instance of the <see cref="ExtractModelWizardDialog"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="downloadService">The model download service.</param>
        public ExtractModelWizardDialog(Settings settings, IModelDownloadService downloadService)
        {
            Settings = settings;
            _downloadService = downloadService;
            TemplateOptions = new ObservableCollection<ExtractModel>();
            Errors = new ObservableCollection<string>();
            CheckpointTypes = [CheckpointType.LocalFolder, CheckpointType.OnlineFolder];
            Checkpoint = new CheckpointComponent { Name = "Extract", Type = CheckpointType.LocalFolder };
            Checkpoint.PropertyChanged += Checkpoint_PropertyChanged;
            CancelCommand = new AsyncRelayCommand(CancelAsync);
            SaveCommand = new AsyncRelayCommand(SaveAsync, CanExecuteSave);
            InitializeComponent();
        }

        public Settings Settings { get; }
        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand CancelCommand { get; }
        public ObservableCollection<string> Errors { get; }
        public ObservableCollection<ExtractModel> TemplateOptions { get; }
        public CheckpointType[] CheckpointTypes { get; }
        public CheckpointComponent Checkpoint { get; }

        public ExtractModel ExtractModel
        {
            get { return _extractModel; }
            private set { SetProperty(ref _extractModel, value); }
        }

        public ExtractModel SelectedTemplate
        {
            get { return _selectedTemplate; }
            set { SetProperty(ref _selectedTemplate, value); }
        }

        public string SelectedName
        {
            get { return _selectedName; }
            set { SetProperty(ref _selectedName, value); }
        }


        /// <summary>
        /// Shows the wizard with the built-in extractors to take the settings from, selecting the first one.
        /// </summary>
        public Task<bool> AddAsync()
        {
            TemplateOptions.Clear();
            foreach (var template in Settings.ExtractModels.Where(x => x.Id <= Utils.FixedIdRange))
                TemplateOptions.Add(template);

            SelectedTemplate = TemplateOptions.FirstOrDefault();
            return base.ShowDialogAsync();
        }


        /// <summary>
        /// Adds the extractor from the selected source and name, the other settings come from the selected built-in extractor.
        /// </summary>
        protected override async Task SaveAsync()
        {
            var model = _selectedTemplate.DeepClone(Settings.ExtractModels.NextId());
            model.Name = _selectedName.Trim();
            model.Status = Checkpoint.Type == CheckpointType.OnlineFolder ? ModelStatusType.Available : ModelStatusType.Unknown;
            model.Checkpoint = CreateCheckpoint();
            model.Link = null;
            model.Metadata = null;
            ExtractModel = model;

            Settings.ExtractModels.Add(ExtractModel);
            ExtractModel.Initialize(Settings);
            await Settings.SaveAsync();
            await _downloadService.PromptDownloadAsync(ExtractModel);
            await base.SaveAsync();
        }


        /// <summary>
        /// Determines whether the extractor can be saved, listing the validation errors.
        /// </summary>
        protected override bool CanExecuteSave()
        {
            Errors.Clear();
            foreach (var inputError in GetValidationErrors())
                Errors.Add(inputError);

            return Errors.Count == 0 && base.CanExecuteSave();
        }


        /// <summary>
        /// Cancels the dialog.
        /// </summary>
        protected override Task CancelAsync()
        {
            return base.CancelAsync();
        }


        /// <summary>
        /// Handles a change of the source, a new source type starts with an empty path and no main file, and the name is filled from the source.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="PropertyChangedEventArgs"/> instance containing the event data.</param>
        private void Checkpoint_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(CheckpointComponent.Type))
            {
                Checkpoint.MainFile = null;
                Checkpoint.Path = null;
            }
            else if (e.PropertyName == nameof(CheckpointComponent.Path) || e.PropertyName == nameof(CheckpointComponent.DownloadFiles))
            {
                SuggestName(GetSourceName());
            }
        }


        /// <summary>
        /// Gets the download links of the source, each as its direct download link.
        /// </summary>
        private string[] GetDownloadLinks()
        {
            return [.. (Checkpoint.DownloadFiles ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(DownloadLink.GetDownloadLink)];
        }


        /// <summary>
        /// Creates the checkpoint of the source, a download goes in the folder entered, or a folder named after the extractor so its files are kept apart.
        /// </summary>
        private CheckpointComponent CreateCheckpoint()
        {
            if (Checkpoint.Type == CheckpointType.LocalFolder)
            {
                return new CheckpointComponent
                {
                    Name = "Extract",
                    Type = CheckpointType.LocalFolder,
                    Path = Checkpoint.Path,
                    MainFile = Checkpoint.MainFile
                };
            }

            return new CheckpointComponent
            {
                Name = "Extract",
                Type = CheckpointType.OnlineFolder,
                Folder = string.IsNullOrWhiteSpace(Checkpoint.Folder) ? DownloadLink.GetFolderName(_selectedName) : Checkpoint.Folder.Trim(),
                Path = string.IsNullOrWhiteSpace(Checkpoint.Path) ? null : DownloadLink.GetFolderName(Checkpoint.Path),
                MainFile = Checkpoint.MainFile,
                DownloadFiles = GetDownloadLinks()
            };
        }


        /// <summary>
        /// Gets the name the source suggests, the name of the local folder or of the folder the download links point into.
        /// </summary>
        private string GetSourceName()
        {
            if (Checkpoint.Type == CheckpointType.OnlineFolder)
                return GetLinkFolderName(GetDownloadLinks().FirstOrDefault());

            return Path.GetFileName(Checkpoint.Path?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }


        /// <summary>
        /// Gets the name of the folder a download link points into.
        /// </summary>
        /// <param name="link">The download link.</param>
        private static string GetLinkFolderName(string link)
        {
            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri))
                return null;

            return Path.GetFileName(Path.GetDirectoryName(Uri.UnescapeDataString(uri.AbsolutePath)));
        }


        /// <summary>
        /// Fills the name from the source, unless the user has typed a name of their own.
        /// </summary>
        /// <param name="name">The name.</param>
        private void SuggestName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return;

            if (!string.IsNullOrEmpty(_selectedName) && _selectedName != _suggestedName)
                return;

            _suggestedName = name;
            SelectedName = _suggestedName;
        }


        /// <summary>
        /// Gets the validation errors of the current input.
        /// </summary>
        private IEnumerable<string> GetValidationErrors()
        {
            if (_selectedTemplate is null)
                yield return AppErrors.ValidationTypeEmpty;

            if (string.IsNullOrWhiteSpace(_selectedName))
                yield return AppErrors.ValidationModelNameEmpty;
            else if (Settings.ExtractModels.Any(x => x.Name.Equals(_selectedName.Trim(), StringComparison.OrdinalIgnoreCase)))
                yield return string.Format(AppErrors.ValidationModelNameExists, _selectedName.Trim());

            if (Checkpoint.Type == CheckpointType.OnlineFolder)
            {
                var downloadLinks = GetDownloadLinks();
                if (downloadLinks.Length == 0)
                    yield return AppErrors.ValidationDownloadLinkEmpty;
                else if (downloadLinks.Any(x => string.IsNullOrEmpty(DownloadLink.GetLocalFileName(x))))
                    yield return AppErrors.CheckpointNoDownloadFiles;
            }
            else if (string.IsNullOrEmpty(Checkpoint.Path))
            {
                yield return AppErrors.ValidationModelFolderNameEmpty;
            }
            else if (!Directory.Exists(Checkpoint.Path))
            {
                yield return AppErrors.ValidationModelFolderNotFound;
            }

            if (string.IsNullOrEmpty(Checkpoint.MainFile))
                yield return AppErrors.ValidationMainFileEmpty;
        }
    }
}
