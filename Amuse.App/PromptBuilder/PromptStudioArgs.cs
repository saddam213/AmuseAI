using Amuse.App.Common;
using Amuse.App.Views;
using System.Collections.Generic;
using TensorStack.WPF.Image;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// What the Prompt Studio is opened with: the prompt of the view, the pipeline it is written for and the size the pipeline generates at.
    /// </summary>
    public sealed record PromptStudioArgs
    {
        public View View { get; init; }
        public string Prompt { get; init; }
        public PipelineModel Pipeline { get; init; }
        public int Width { get; init; }
        public int Height { get; init; }

        /// <summary>
        /// Gets the length of the video the view generates in seconds, zero for an image.
        /// </summary>
        public float Duration { get; init; }

        /// <summary>
        /// Gets the input images of the view, they are the reference images the studio opens with.
        /// </summary>
        public List<ImageInput> Images { get; init; }

        /// <summary>
        /// Gets the number of input images the view has, zero for a view without. The reference images the studio is saved with are its input images.
        /// </summary>
        public int ImageInputMaxCount { get; init; }

        /// <summary>
        /// Gets a value indicating whether the view needs its input images at the size it generates at.
        /// </summary>
        public bool IsImageCropRequired { get; init; }
    }


    /// <summary>
    /// The tabs of the Prompt Studio, in the order they are shown.
    /// </summary>
    public enum PromptStudioTab
    {
        Enhance = 0,
        Layout = 1,
        History = 2
    }


    /// <summary>
    /// A prompt the Prompt Studio offers and where it came from: the original prompt, an enhance mode, an art style or the model of a history item.
    /// </summary>
    public sealed record PromptCandidate
    {
        public string Label { get; init; }
        public string Prompt { get; init; }

        /// <summary>
        /// Gets a value indicating whether the language model made the prompt up, a random prompt is asked to be different from the ones before it.
        /// </summary>
        public bool IsRandom { get; init; }


        /// <summary>
        /// Gets the prompt, it is what a screen reader reads for the prompt in a list.
        /// </summary>
        public override string ToString()
        {
            return Prompt ?? string.Empty;
        }
    }
}
