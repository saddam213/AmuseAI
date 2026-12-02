using System.Collections.Generic;
using System.Linq;
using TensorStack.WPF.Image;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// A view whose input images are the reference images of the Prompt Studio: the studio opens with them, and the images it is saved with go back to the view.
    /// </summary>
    public interface IPromptImageSource
    {
        /// <summary>
        /// Gets the input images of the view, in order.
        /// </summary>
        List<ImageInput> GetPromptImages();

        /// <summary>
        /// Gets the number of input images the view has with the model that is loaded.
        /// </summary>
        int GetPromptImageMaxCount();

        /// <summary>
        /// Gets a value indicating whether the view needs its input images at the size it generates at.
        /// </summary>
        bool IsPromptImageCropRequired { get; }

        /// <summary>
        /// Sets the input images of the view to the reference images of the Prompt Studio.
        /// </summary>
        /// <param name="images">The reference images, in order.</param>
        void SetPromptImages(List<ImageInput> images);
    }


    /// <summary>
    /// An image input of a view: its image and whether the view uses it.
    /// </summary>
    public sealed record PromptImageSlot
    {
        public ImageInput Image { get; init; }
        public bool IsEnabled { get; init; }
    }


    /// <summary>
    /// Fits the reference images of the Prompt Studio into the image inputs of a view.
    /// </summary>
    public static class PromptImageSlots
    {
        /// <summary>
        /// Gets the images of the inputs the view uses, in order. An input that is switched off is not one of them, its image stays in the view.
        /// </summary>
        /// <param name="slots">The image inputs of the view.</param>
        public static List<ImageInput> GetImages(params PromptImageSlot[] slots)
        {
            return slots.Where(x => x.IsEnabled && x.Image is not null).Select(x => x.Image).ToList();
        }


        /// <summary>
        /// Gets the number of images the inputs of a view take: the inputs it uses, and the empty ones it does not.
        /// </summary>
        /// <param name="slots">The image inputs of the view.</param>
        public static int GetMaxCount(params PromptImageSlot[] slots)
        {
            return slots.Count(x => x.IsEnabled || x.Image is null);
        }


        /// <summary>
        /// Puts the reference images into the image inputs of a view, in their order: the first image in the first input that is used or empty, and so on,
        /// so the inputs have the images in the order of the studio. An input that is given an image is switched on,
        /// one that is left without is emptied and, unless it is the first, switched off.
        /// An input that is switched off and has an image is left as it is.
        /// </summary>
        /// <param name="images">The reference images, in order.</param>
        /// <param name="slots">The image inputs of the view.</param>
        /// <returns>The image inputs of the view as they are to be set.</returns>
        public static PromptImageSlot[] Assign(List<ImageInput> images, params PromptImageSlot[] slots)
        {
            var result = slots.ToArray();
            var targets = Enumerable.Range(0, slots.Length).Where(x => slots[x].IsEnabled || slots[x].Image is null).ToList();
            for (var i = 0; i < targets.Count; i++)
            {
                var index = targets[i];
                if (i < images.Count)
                    result[index] = new PromptImageSlot { Image = images[i], IsEnabled = true };
                else if (slots[index].IsEnabled)
                    result[index] = new PromptImageSlot { IsEnabled = index == 0 };
            }
            return result;
        }
    }
}
