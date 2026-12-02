using System.IO;
using TensorStack.Common;
using TensorStack.Media.Audio;
using TensorStack.WPF;
using TensorStack.WPF.Image;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// An input of the Prompt Studio: an image or audio the language model is given when it writes the prompt,
    /// or an image the view is given as an input of its model. Each is cropped on its own, from the media it was added as.
    /// </summary>
    public sealed class PromptReference : BaseModel
    {
        private ImageInput _image;
        private AudioInputStream _audio;
        private bool _isCropRequired;
        private bool _isCopyEnabled;
        private bool _isIgnored;
        private string _cropMessage;
        private string _info;

        /// <summary>
        /// Initializes a new instance of the <see cref="PromptReference"/> class.
        /// </summary>
        /// <param name="image">The image.</param>
        /// <param name="isModelInput">Whether the image is an input of the model of the view, otherwise it is an input of the language model.</param>
        public PromptReference(ImageInput image, bool isModelInput)
        {
            MediaType = MediaType.Image;
            SourceImage = image;
            SourceFile = image.SourceFile;
            IsModelInput = isModelInput;
            _image = image;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="PromptReference"/> class.
        /// </summary>
        /// <param name="audio">The audio, an input of the language model.</param>
        public PromptReference(AudioInputStream audio)
        {
            MediaType = MediaType.Audio;
            SourceAudio = audio;
            SourceFile = audio.SourceFile;
            _audio = audio;
        }

        public MediaType MediaType { get; }
        public bool IsModelInput { get; }
        public string SourceFile { get; }
        public string Name => string.IsNullOrEmpty(SourceFile) ? null : Path.GetFileName(SourceFile);
        public bool IsImage => MediaType == MediaType.Image;

        /// <summary>
        /// Gets the image as it was added, a crop is made from it.
        /// </summary>
        public ImageInput SourceImage { get; }

        /// <summary>
        /// Gets the audio as it was added, a crop is made from it.
        /// </summary>
        public AudioInputStream SourceAudio { get; }

        /// <summary>
        /// Gets or sets the image that is used: the image as it was added, or the crop of it.
        /// </summary>
        public ImageInput Image
        {
            get { return _image; }
            set { SetProperty(ref _image, value); }
        }

        /// <summary>
        /// Gets or sets the audio that is used: the audio as it was added, or the section of it.
        /// </summary>
        public AudioInputStream Audio
        {
            get { return _audio; }
            set { SetProperty(ref _audio, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the image is not the size it is needed at, it has to be cropped again.
        /// </summary>
        public bool IsCropRequired
        {
            get { return _isCropRequired; }
            set { SetProperty(ref _isCropRequired, value); }
        }

        public string CropMessage
        {
            get { return _cropMessage; }
            set { SetProperty(ref _cropMessage, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the image can be added to the other list of inputs.
        /// </summary>
        public bool IsCopyEnabled
        {
            get { return _isCopyEnabled; }
            set { SetProperty(ref _isCopyEnabled, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the language model does not read the input: it has more inputs of this type than it reads, the newest are read.
        /// </summary>
        public bool IsIgnored
        {
            get { return _isIgnored; }
            set { SetProperty(ref _isIgnored, value); }
        }

        /// <summary>
        /// Gets or sets the size of the image that is used, and that the input is not read when it is not.
        /// </summary>
        public string Info
        {
            get { return _info; }
            set { SetProperty(ref _info, value); }
        }
    }
}
