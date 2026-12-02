using Amuse.App.Resources;
using System.Threading.Tasks;
using TensorStack.WPF;
using TensorStack.WPF.Controls;

namespace Amuse.App.Dialogs
{
    /// <summary>
    /// Asks what to do with a history item that was made with other models than the ones that are loaded:
    /// load the pipeline of the item, or keep the loaded models and apply the settings of the item only.
    /// </summary>
    public sealed partial class HistoryRestoreDialog : DialogControl
    {
        private string _messageBody;
        private HistoryRestoreResult _result;

        /// <summary>
        /// Initializes a new instance of the <see cref="HistoryRestoreDialog"/> class.
        /// </summary>
        public HistoryRestoreDialog()
        {
            LoadPipelineCommand = new AsyncRelayCommand(LoadPipelineAsync);
            JustSettingsCommand = new AsyncRelayCommand(JustSettingsAsync);
            CancelCommand = new AsyncRelayCommand(CancelAsync);
            InitializeComponent();
        }

        public AsyncRelayCommand LoadPipelineCommand { get; }
        public AsyncRelayCommand JustSettingsCommand { get; }
        public AsyncRelayCommand CancelCommand { get; }

        public string MessageBody
        {
            get { return _messageBody; }
            set { SetProperty(ref _messageBody, value); }
        }


        /// <summary>
        /// Shows the dialog for a history item.
        /// </summary>
        /// <param name="historyModel">The name of the model the history item was made with.</param>
        /// <param name="loadedModel">The name of the model that is loaded.</param>
        /// <returns>What the user chose, cancel when the dialog was closed.</returns>
        public async Task<HistoryRestoreResult> ShowDialogAsync(string historyModel, string loadedModel)
        {
            _result = HistoryRestoreResult.Cancel;
            Title = AppDefault.HistoryRestoreTitle;
            MessageBody = string.Format(AppDefault.HistoryRestoreBody, historyModel, loadedModel);
            await base.ShowDialogAsync();
            return _result;
        }


        /// <summary>
        /// Closes the dialog with the load pipeline result.
        /// </summary>
        private Task LoadPipelineAsync()
        {
            _result = HistoryRestoreResult.LoadPipeline;
            return base.SaveAsync();
        }


        /// <summary>
        /// Closes the dialog with the just settings result.
        /// </summary>
        private Task JustSettingsAsync()
        {
            _result = HistoryRestoreResult.JustSettings;
            return base.SaveAsync();
        }
    }


    public enum HistoryRestoreResult
    {
        Cancel = 0,
        JustSettings = 1,
        LoadPipeline = 2
    }
}
