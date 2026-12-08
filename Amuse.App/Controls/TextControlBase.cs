
using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.Common;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TensorStack.Common;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Services;

namespace Amuse.App.Controls
{
    public partial class TextControlBase : BaseControl
    {
        private readonly StreamingTextBuffer _streamBuffer;
        private readonly DispatcherTimer _streamUpdateTimer;
        private readonly StringBuilder _currentResultStream;
        private readonly ObservableCollection<ConversationModel> _conversation;
        private List<string> _currentResultFiles;
        private float _streamUpdateInterval = 60;
        private bool _isToolbarEnabled = true;
        private int _tokenCount;
        private int _contextSize;
        private int _maxContextSize;
        private bool _isCacheInSystemMemory;

        ///// <summary>
        /// Initializes a new instance of the <see cref="TextControlBase"/> class.
        /// </summary>
        public TextControlBase()
        {
            _streamBuffer = new StreamingTextBuffer();
            _currentResultStream = new StringBuilder();
            _conversation = new ObservableCollection<ConversationModel>();
            _streamUpdateTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(_streamUpdateInterval), DispatcherPriority.Background, OnStreamUpdate, Dispatcher);
            _streamUpdateTimer.Stop();
            Loaded += (s, e) => _streamUpdateTimer.Start();
            Unloaded += (s, e) => _streamUpdateTimer.Stop();
            ClearCommand = new AsyncRelayCommand(ClearAsync, CanClear);
            Progress = new ProgressInfo();
        }

        public static readonly DependencyProperty SettingsProperty = DependencyProperty.Register(nameof(Settings), typeof(Settings), typeof(TextControlBase));
        public static readonly DependencyProperty IsSaveEnabledProperty = DependencyProperty.Register(nameof(IsSaveEnabled), typeof(bool), typeof(TextControlBase), new PropertyMetadata(true));
        public static readonly DependencyProperty IsRemoveEnabledProperty = DependencyProperty.Register(nameof(IsRemoveEnabled), typeof(bool), typeof(TextControlBase), new PropertyMetadata(true));
        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(nameof(Progress), typeof(ProgressInfo), typeof(TextControlBase), new PropertyMetadata(new ProgressInfo()));
        public static readonly DependencyProperty IsInputEnabledProperty = DependencyProperty.Register(nameof(IsInputEnabled), typeof(bool), typeof(TextControlBase), new PropertyMetadata(true));
        public static readonly DependencyProperty IsContextMenuEnabledProperty = DependencyProperty.Register(nameof(IsContextMenuEnabled), typeof(bool), typeof(TextControlBase), new PropertyMetadata(true));
        public static readonly DependencyProperty IsMarkdownEnabledProperty = DependencyProperty.Register(nameof(IsMarkdownEnabled), typeof(bool), typeof(TextControlBase), new PropertyMetadata(true));
        public static readonly DependencyProperty IsStreamUpdateEnabledProperty = DependencyProperty.Register(nameof(IsStreamUpdateEnabled), typeof(bool), typeof(TextControlBase), new PropertyMetadata(true));
        public static readonly DependencyProperty IsThinkingVisibleProperty = DependencyProperty.Register(nameof(IsThinkingVisible), typeof(bool), typeof(TextControlBase), new PropertyMetadata(false));
        public static readonly DependencyProperty IsThinkingPanelVisibleProperty = DependencyProperty.Register(nameof(IsThinkingPanelVisible), typeof(bool), typeof(TextControlBase), new PropertyMetadata(true));
        public static readonly DependencyProperty MaxTokenLengthProperty = DependencyProperty.Register(nameof(MaxTokenLength), typeof(int), typeof(TextControlBase), new PropertyMetadata(0));
        public event EventHandler OnConversationClear;
        public AsyncRelayCommand ClearCommand { get; }
        public int Count => _conversation?.Count ?? 0;
        public ConversationModel CurrentResult { get; protected set; }

        public ObservableCollection<ConversationModel> Conversation => _conversation;

        public Settings Settings
        {
            get { return (Settings)GetValue(SettingsProperty); }
            set { SetValue(SettingsProperty, value); }
        }

        public bool IsSaveEnabled
        {
            get { return (bool)GetValue(IsSaveEnabledProperty); }
            set { SetValue(IsSaveEnabledProperty, value); }
        }

        public bool IsRemoveEnabled
        {
            get { return (bool)GetValue(IsRemoveEnabledProperty); }
            set { SetValue(IsRemoveEnabledProperty, value); }
        }

        public ProgressInfo Progress
        {
            get { return (ProgressInfo)GetValue(ProgressProperty); }
            set { SetValue(ProgressProperty, value); }
        }

        public bool IsInputEnabled
        {
            get { return (bool)GetValue(IsInputEnabledProperty); }
            set { SetValue(IsInputEnabledProperty, value); }
        }

        public bool IsContextMenuEnabled
        {
            get { return (bool)GetValue(IsContextMenuEnabledProperty); }
            set { SetValue(IsContextMenuEnabledProperty, value); }
        }

        public bool IsMarkdownEnabled
        {
            get { return (bool)GetValue(IsMarkdownEnabledProperty); }
            set { SetValue(IsMarkdownEnabledProperty, value); }
        }

        public bool IsStreamUpdateEnabled
        {
            get { return (bool)GetValue(IsStreamUpdateEnabledProperty); }
            set { SetValue(IsStreamUpdateEnabledProperty, value); }
        }

        public bool IsThinkingVisible
        {
            get { return (bool)GetValue(IsThinkingVisibleProperty); }
            set { SetValue(IsThinkingVisibleProperty, value); }
        }

        public bool IsThinkingPanelVisible
        {
            get { return (bool)GetValue(IsThinkingPanelVisibleProperty); }
            set { SetValue(IsThinkingPanelVisibleProperty, value); }
        }

        public int MaxTokenLength
        {
            get { return (int)GetValue(MaxTokenLengthProperty); }
            set { SetValue(MaxTokenLengthProperty, value); }
        }

        public bool IsToolbarEnabled
        {
            get { return _isToolbarEnabled; }
            set { SetProperty(ref _isToolbarEnabled, value); }
        }

        public int TokenCount
        {
            get { return _tokenCount; }
            set { SetProperty(ref _tokenCount, value); }
        }

        public int ContextSize => _contextSize;
        public int MaxContextSize => _maxContextSize;
        public bool IsCacheInSystemMemory => _isCacheInSystemMemory;
        public string ContextToolTip => _contextSize > 0 ? string.Format(_isCacheInSystemMemory ? AppDefault.ContextSystemMemory : AppDefault.ContextDeviceMemory, _contextSize, _maxContextSize) : null;

        public float StreamUpdateInterval
        {
            get { return _streamUpdateInterval; }
            set
            {
                if (SetProperty(ref _streamUpdateInterval, value))
                {
                    _streamUpdateTimer.Interval = TimeSpan.FromMilliseconds(_streamUpdateInterval);
                }
            }
        }


        /// <summary>
        /// Resets the control
        /// </summary>
        public virtual Task ResetAsync()
        {
            TokenCount = 0;
            _contextSize = 0;
            _maxContextSize = 0;
            _isCacheInSystemMemory = false;
            NotifyContextChanged();
            Progress.Clear();
            return Task.CompletedTask;
        }


        /// <summary>
        /// Clears the control
        /// </summary>
        public virtual async Task ClearAsync()
        {
            await ResetAsync();
        }


        /// <summary>
        /// Determines whether this instance can clear.
        /// </summary>
        /// <returns><c>true</c> if this instance can clear; otherwise, <c>false</c>.</returns>
        protected virtual bool CanClear()
        {
            return _conversation?.Count > 0 || CurrentResult != null;
        }


        /// <summary>
        /// Handles the <see cref="E:StreamUpdate" /> event.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        protected virtual async void OnStreamUpdate(object sender, EventArgs e)
        {
            NotifyPropertyChanged(nameof(TokenCount));
            NotifyContextChanged();
            Progress.Update(TokenCount, MaxTokenLength);
            if (IsStreamUpdateEnabled)
                await FlushStreamAsync();
        }


        /// <summary>
        /// Flush stream.
        /// </summary>
        protected virtual async Task FlushStreamAsync()
        {
            var buffer = _streamBuffer.Flush();
            if (string.IsNullOrEmpty(buffer))
                return;

            _currentResultStream.Append(buffer);
            await OnStreamFlushAsync(buffer);
        }


        /// <summary>
        /// Called when stream flush complete
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        protected virtual Task OnStreamFlushAsync(string buffer)
        {
            return Task.CompletedTask;
        }


        /// <summary>
        /// Adds a conversation message.
        /// </summary>
        /// <param name="role">The role.</param>
        /// <param name="content">The content.</param>
        /// <param name="imageIndex">Index of the image.</param>
        /// <param name="audioIndex">Index of the audio.</param>
        protected virtual ConversationModel AddConversationMessage(ConversationRole role, string content, Dictionary<int, string> imageIndex = default, Dictionary<int, string> audioIndex = default, Dictionary<int, string> videoIndex = default)
        {
            var isUnclosed = RegexManager.HasUnclosedFence(content);
            var messageClose = GenerateCloseTag(isUnclosed);
            var message = new ConversationModel
            {
                Role = role,
                ImageIndex = imageIndex,
                AudioIndex = audioIndex,
                VideoIndex = videoIndex,
                Content = content + messageClose
            };

            if (role == ConversationRole.System)
            {
                _conversation.RemoveAll(x => x.Role == ConversationRole.System);
                _conversation.Insert(0, message);
            }
            else if (role == ConversationRole.Assistant)
            {
                message.Thinking = MarkdownConverter.GetThinkingText(content);
                message.Content = MarkdownConverter.GetResponseText(content) + messageClose;
                _conversation.Add(message);
            }
            else
            {
                _conversation.Add(message);
            }
            return message;
        }


        /// <summary>
        /// Resets the current result.
        /// </summary>
        protected void ResetCurrentResult()
        {
            CurrentResult = null;
            _currentResultFiles = null;
            _currentResultStream.Clear();
        }


        /// <summary>
        /// Sets the current result.
        /// </summary>
        protected void SetCurrentResult(ConversationModel message)
        {
            CurrentResult = message;
            _currentResultStream.Clear();
            _currentResultStream.Append(message?.Content);
        }


        /// <summary>
        /// Updates the stream response from a token progress, which also carries the llama.cpp context.
        /// </summary>
        /// <param name="progress">The token progress.</param>
        public virtual void UpdateStreamResponse(PipelineProgress progress)
        {
            _tokenCount = progress.Value;
            _contextSize = progress.Maximum;
            _maxContextSize = progress.BatchMaximum;
            _isCacheInSystemMemory = progress.BatchValue == 1;
            _streamBuffer.Append(progress.Message);
        }


        /// <summary>
        /// Notifies the context properties changed.
        /// </summary>
        private void NotifyContextChanged()
        {
            NotifyPropertyChanged(nameof(ContextSize));
            NotifyPropertyChanged(nameof(MaxContextSize));
            NotifyPropertyChanged(nameof(IsCacheInSystemMemory));
            NotifyPropertyChanged(nameof(ContextToolTip));
        }


        /// <summary>
        /// Clears the conversation
        /// </summary>
        public virtual Task ClearConversationAsync()
        {
            ResetCurrentResult();

            Conversation.Clear();
            OnConversationClear?.Invoke(this, new EventArgs());
            return Task.CompletedTask;
        }


        /// <summary>
        /// Adds the system prompt asynchronous.
        /// </summary>
        /// <param name="prompt">The prompt.</param>
        public virtual Task AddSystemPromptAsync(string prompt)
        {
            ResetCurrentResult();

            if (string.IsNullOrEmpty(prompt))
                return Task.CompletedTask;

            AddConversationMessage(ConversationRole.System, prompt);
            return Task.CompletedTask;
        }


        /// <summary>
        /// Adds the user prompt
        /// </summary>
        /// <param name="prompt">The prompt.</param>
        /// <param name="imageIndex">Index of the image.</param>
        /// <param name="audioIndex">Index of the audio.</param>
        public virtual Task AddUserPromptAsync(string prompt, Dictionary<int, string> imageIndex = default, Dictionary<int, string> audioIndex = default, Dictionary<int, string> videoIndex = default)
        {
            ResetCurrentResult();

            AddConversationMessage(ConversationRole.User, prompt, imageIndex, audioIndex, videoIndex);
            return Task.CompletedTask;
        }


        /// <summary>
        /// Adds the assistant response
        /// </summary>
        /// <param name="response">The response.</param>
        public virtual Task AddAssistantResponseAsync(string response)
        {
            ResetCurrentResult();

            var message = AddConversationMessage(ConversationRole.Assistant, response);
            CurrentResult = message;
            return Task.CompletedTask;
        }


        /// <summary>
        /// End stream response
        /// </summary>
        public virtual async Task<string> EndStreamResponseAsync()
        {
            await Task.Delay(150);
            await FlushStreamAsync();
            var files = _currentResultFiles;
            _currentResultFiles = null;
            if (_currentResultStream.Length == 0 && files == null)
                return null;

            var response = _currentResultStream.ToString();
            var message = AddConversationMessage(ConversationRole.Assistant, response);
            message.Files = files;
            CurrentResult = message;
            _currentResultStream.Clear();
            return response;
        }


        /// <summary>
        /// Adds the files saved by tool calls to the response being streamed. The message keeps their names, the files are in the workspace, and they are shown after the response as file cards.
        /// </summary>
        /// <param name="files">The files.</param>
        /// <returns>The markdown of the previews and file cards shown after the response, empty when no file exists.</returns>
        public string AddResponseFiles(IReadOnlyList<string> files)
        {
            var names = files?
                .Where(x => MarkdownConverter.GetFileUrl(x) != null && File.Exists(x))
                .Select(Path.GetFileName)
                .ToList();
            _currentResultFiles = names.IsNullOrEmpty() ? null : names;
            return GetFilesMarkdown(_currentResultFiles);
        }


        /// <summary>
        /// Gets the markdown of the files a response saved: a row of image previews, then a row of file cards that each show a file in its folder. A file that no longer exists is left out.
        /// </summary>
        /// <param name="files">The file names, the files are in the workspace.</param>
        protected string GetFilesMarkdown(IReadOnlyList<string> files)
        {
            var directory = Settings?.DirectoryWorkspace;
            if (files.IsNullOrEmpty() || string.IsNullOrEmpty(directory))
                return string.Empty;

            var previews = new List<string>();
            var cards = new List<string>();
            foreach (var file in files)
            {
                var path = Path.Combine(directory, file);
                var fileUrl = MarkdownConverter.GetFileUrl(file);
                if (fileUrl == null || !File.Exists(path))
                    continue;

                var name = EscapeMarkdown(file);
                if (MarkdownConverter.GetResourceContentType(path).StartsWith("image/", StringComparison.Ordinal))
                    previews.Add($"![{name}]({fileUrl})");

                cards.Add($"[{name}]({fileUrl} \"{GetFileDescription(path)}\")");
            }

            if (cards.Count == 0)
                return string.Empty;

            var markdown = new StringBuilder();
            if (previews.Count > 0)
                markdown.Append("\n\n").AppendJoin(' ', previews);

            markdown.Append("\n\n").AppendJoin(' ', cards).Append('\n');
            return markdown.ToString();
        }


        /// <summary>
        /// Gets the line shown below a file name, its type and size (e.g. SVG · 2 KB).
        /// </summary>
        /// <param name="filename">The filename.</param>
        private static string GetFileDescription(string filename)
        {
            var length = new FileInfo(filename).Length;
            var size = length < 1024
                ? $"{length} B"
                : length < 1024 * 1024
                    ? $"{length / 1024d:0.#} KB"
                    : $"{length / 1024d / 1024d:0.#} MB";

            var type = new string(Path.GetExtension(filename).TrimStart('.').ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            return type.Length == 0 ? size : $"{type} · {size}";
        }


        /// <summary>
        /// Escapes text so markdown shows it as written.
        /// </summary>
        /// <param name="text">The text.</param>
        private static string EscapeMarkdown(string text)
        {
            var escaped = new StringBuilder(text.Length);
            foreach (var character in text)
            {
                if (char.IsAscii(character) && (char.IsPunctuation(character) || char.IsSymbol(character)))
                    escaped.Append('\\');

                escaped.Append(character);
            }
            return escaped.ToString();
        }


        /// <summary>
        /// Generates the close tag.
        /// </summary>
        /// <param name="isUnclosed">if set to <c>true</c> [is unclosed].</param>
        private static string GenerateCloseTag(bool isUnclosed)
        {
            const string unclosed = $"\n```\n";
            return isUnclosed ? unclosed : string.Empty;
        }
    }
}
