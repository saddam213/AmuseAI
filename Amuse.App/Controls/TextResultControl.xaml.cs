using System.Threading.Tasks;
using System.Windows.Input;
using TensorStack.Common;
using TensorStack.WPF;
using TensorStack.WPF.Controls;

namespace Amuse.App.Controls
{
    /// <summary>
    /// Interaction logic for TextResultControl.xaml
    /// </summary>
    public partial class TextResultControl : TextControlBase
    {
        private TextInput _result;

        ///// <summary>
        /// Initializes a new instance of the <see cref="TextResultControl"/> class.
        /// </summary>
        public TextResultControl()
        {
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => _result is not null);
            CopyCommand = new AsyncRelayCommand<bool>(CopyAsync, (x) => _result is not null);
            InitializeComponent();
        }

        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand<bool> CopyCommand { get; }


        /// <summary>
        /// Sets the result, the response can then be saved and copied.
        /// </summary>
        /// <param name="result">The result.</param>
        public void SetResult(TextInput result)
        {
            _result = result;
        }


        /// <summary>
        /// Resets the control
        /// </summary>
        public override async Task ResetAsync()
        {
            await base.ResetAsync();
            await ClearConversationAsync();
            _result = null;
        }


        /// <summary>
        /// Clears thes control
        /// </summary>
        public override async Task ClearAsync()
        {
            await base.ClearAsync();
            await ResultControl.CloseAsync();
        }


        /// <summary>
        /// Clear conversation
        /// </summary>
        public override async Task ClearConversationAsync()
        {
            await base.ClearConversationAsync();
            await ResultControl.ClearAsync();
        }


        /// <summary>
        /// Add assistant response
        /// </summary>
        /// <param name="response">The response.</param>
        public override async Task AddAssistantResponseAsync(string response)
        {
            await base.AddAssistantResponseAsync(response);
            await ResultControl.AppendTextAsync(CurrentResult.Content);
        }


        /// <summary>
        /// End the stream response 
        /// </summary>
        public override async Task<string> EndStreamResponseAsync()
        {
            var response = await base.EndStreamResponseAsync();
            if (response == null)
                return response;

            await ResultControl.AppendTextAsync(GetFilesMarkdown(CurrentResult.Files) + "\n");
            return response;
        }


        /// <summary>
        /// On stream flush
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        protected override async Task OnStreamFlushAsync(string buffer)
        {
            await base.OnStreamFlushAsync(buffer);
            await ResultControl.AppendStreamAsync(buffer);
        }


        /// <summary>
        /// Invoked when an unhandled <see cref="E:System.Windows.Input.Mouse.MouseEnter" /> attached event is raised on this element. Implement this method to add class handling for this event.
        /// </summary>
        /// <param name="e">The <see cref="T:System.Windows.Input.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseEnter(MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            if (!IsKeyboardFocusWithin)
                Focus();
        }


        /// <summary>
        /// Copies the Response Text
        /// </summary>
        private async Task CopyAsync(bool formatted)
        {
            await ResultControl.CopyResponseAsync(formatted);
        }


        /// <summary>
        /// Save the Response Text to file
        /// </summary>
        /// <returns>A Task representing the asynchronous operation.</returns>
        private async Task SaveAsync()
        {
            await ResultControl.SaveAsync(false);
        }
    }
}
