using Amuse.Common;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using TensorStack.Common;
using TensorStack.WPF;

namespace Amuse.App.Common
{
    public sealed record ConversationModel : BaseRecord
    {
        private ConversationRole _role;
        private string _content;
        private string _thinking;
        private Dictionary<int, string> _imageIndex;
        private Dictionary<int, string> _audioIndex;
        private Dictionary<int, string> _videoIndex;
        private List<string> _files;

        public ConversationRole Role
        {
            get { return _role; }
            set { SetProperty(ref _role, value); }
        }

        public string Content
        {
            get { return _content; }
            set { SetProperty(ref _content, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Thinking
        {
            get { return _thinking; }
            set { SetProperty(ref _thinking, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<int, string> ImageIndex
        {
            get { return _imageIndex; }
            set { SetProperty(ref _imageIndex, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<int, string> AudioIndex
        {
            get { return _audioIndex; }
            set { SetProperty(ref _audioIndex, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<int, string> VideoIndex
        {
            get { return _videoIndex; }
            set { SetProperty(ref _videoIndex, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string> Files
        {
            get { return _files; }
            set { SetProperty(ref _files, value); }
        }


        /// <summary>
        /// Gets the content as the language model is given it, with a line of the full paths of the files the message saved. The user sees those files as file cards.
        /// </summary>
        /// <param name="workspace">The workspace directory the files are in.</param>
        public string GetPromptContent(string workspace)
        {
            if (_files.IsNullOrEmpty())
                return _content;

            var paths = _files.Select(x => Path.Combine(workspace, x));
            return $"{_content}\n\nSaved files: {string.Join(", ", paths)}";
        }


        public bool Equals(ConversationModel other) => ReferenceEquals(this, other);
        public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);
    }
}
