using System.Linq;
using TensorStack.Common;
using TensorStack.Common.Audio;
using TensorStack.Common.Image;
using TensorStack.Common.Video;

namespace Amuse.App.Common
{
    /// <summary>
    /// An input of a history item and the file it was loaded from, so the input can be loaded again while that file exists.
    /// </summary>
    public sealed record HistoryInput
    {
        public string Slot { get; init; }
        public MediaType MediaType { get; init; }
        public string Path { get; init; }


        /// <summary>
        /// Creates the input of an image, null when the image was not loaded from a file.
        /// </summary>
        /// <param name="slot">The name of the input the image is in.</param>
        /// <param name="image">The image.</param>
        /// <returns>The input, or null.</returns>
        public static HistoryInput Create(string slot, ImageInputBase image)
        {
            return Create(slot, MediaType.Image, image?.SourceFile);
        }


        /// <summary>
        /// Creates the input of a video, null when the video was not loaded from a file.
        /// </summary>
        /// <param name="slot">The name of the input the video is in.</param>
        /// <param name="video">The video.</param>
        /// <returns>The input, or null.</returns>
        public static HistoryInput Create(string slot, VideoInputStreamBase video)
        {
            return Create(slot, MediaType.Video, video?.SourceFile);
        }


        /// <summary>
        /// Creates the input of an audio, null when the audio was not loaded from a file.
        /// </summary>
        /// <param name="slot">The name of the input the audio is in.</param>
        /// <param name="audio">The audio.</param>
        /// <returns>The input, or null.</returns>
        public static HistoryInput Create(string slot, AudioInputStreamBase audio)
        {
            return Create(slot, MediaType.Audio, audio?.SourceFile);
        }


        /// <summary>
        /// Creates the inputs of a history item from the inputs of a view, null when none was loaded from a file.
        /// </summary>
        /// <param name="inputs">The inputs, null for an input that is empty or was not loaded from a file.</param>
        /// <returns>The inputs, or null.</returns>
        public static HistoryInput[] CreateList(params HistoryInput[] inputs)
        {
            var result = inputs.Where(x => x is not null).ToArray();
            return result.Length == 0 ? null : result;
        }


        /// <summary>
        /// Creates an input, null when it has no file.
        /// </summary>
        /// <param name="slot">The name of the input.</param>
        /// <param name="mediaType">The media type.</param>
        /// <param name="path">The file the input was loaded from.</param>
        /// <returns>The input, or null.</returns>
        private static HistoryInput Create(string slot, MediaType mediaType, string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            return new HistoryInput { Slot = slot, MediaType = mediaType, Path = path };
        }
    }
}
