using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common.Tensor;
using TensorStack.FastFlowLM;
using TensorStack.FastFlowLM.Common;
using TensorStack.Media.Image;

namespace Amuse.Host.FastFlowLM
{
    /// <summary>
    /// Generates part of an image on the NPU, an inpaint repaints what is under the mask and an outpaint paints around the image.
    /// The mask, canvas and blend work is <see cref="ImageEditHelper"/>'s. The image is generated from the image and the mask as a
    /// start image (image to image with a mask) and a model that edits gets the image as its reference as well, like
    /// StableDiffusion.cpp's edit models. Whether a model edits is its own <see cref="SamplingSupport"/>, not the request's.
    /// </summary>
    internal sealed class ImageEditGenerator
    {
        private readonly FastFlowLMPipeline _pipeline;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImageEditGenerator"/> class.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="logger">The logger.</param>
        public ImageEditGenerator(FastFlowLMPipeline pipeline, ILogger logger)
        {
            _pipeline = pipeline;
            _logger = logger;
        }


        /// <summary>
        /// Generates the image, an outpaint when the options have no mask.
        /// </summary>
        /// <param name="options">The options of the image, its start image is the image to edit and its mask is white where it is repainted.</param>
        /// <param name="editOptions">The edit options.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public async Task<ImageTensor> GenerateAsync(GenerateImageOptions options, ImageEditOptions editOptions, CancellationToken cancellationToken = default)
        {
            if (options.StartImage is null)
                throw new Exception("No input image to edit.");

            // Support
            var support = _pipeline.DiffusionSamplingSupport;
            var isEditModel = support.HasFlag(SamplingSupport.Reference);
            var isStartImage = support.HasFlag(SamplingSupport.StartImage);
            if (!isEditModel && !isStartImage)
                throw new NotSupportedException("The model has no VAE encoder, it does not inpaint or outpaint.");

            // Input
            var timestamp = Stopwatch.GetTimestamp();
            var isOutpaint = options.MaskImage is null;
            var input = isOutpaint
                ? CreateOutpaintInput(options, editOptions, isEditModel && (editOptions.IsCanvasReferenceEnabled || !isStartImage))
                : CreateInpaintInput(options, editOptions, isEditModel);
            var isReference = input.Reference is not null;
            var width = input.Image.Width;
            var height = input.Image.Height;
            var size = GetGenerateSize(width, height);

            // Generate
            var result = await _pipeline.GenerateImageAsync(options with
            {
                Prompt = input.Prompt,
                Width = size.Width,
                Height = size.Height,
                InputImages = isReference ? [ImageEditHelper.Resize(input.Reference, size.Width, size.Height)] : null,
                StartImage = isStartImage ? ImageEditHelper.Resize(input.Image, size.Width, size.Height) : null,
                MaskImage = isStartImage ? ImageEditHelper.Resize(ImageEditHelper.CreateMaskImage(input.Mask, width, height), size.Width, size.Height) : null
            }, cancellationToken);

            // Blend
            result = ImageEditHelper.Blend(input.Image, ImageEditHelper.Resize(result, width, height), input.Mask, editOptions.MaskGrow, editOptions.MaskFeather);
            _logger.LogInformation("[AmuseHost] [ImageEdit] Image complete, Outpaint: {IsOutpaint}, Reference: {IsReference}, Size: {Width} x {Height}, Generated: {GenerateWidth} x {GenerateHeight}, Elapsed: {Elapsed:c}", isOutpaint, isReference, width, height, size.Width, size.Height, Stopwatch.GetElapsedTime(timestamp));
            return result;
        }


        /// <summary>
        /// Creates the input of an inpaint, the reference of an edit model shows what is under the mask or the area filled.
        /// </summary>
        /// <param name="options">The options of the image.</param>
        /// <param name="editOptions">The edit options.</param>
        /// <param name="isReference">Whether the model gets a reference.</param>
        private static EditInput CreateInpaintInput(GenerateImageOptions options, ImageEditOptions editOptions, bool isReference)
        {
            var width = options.Width;
            var height = options.Height;
            var image = ImageEditHelper.Resize(options.StartImage, width, height);
            var mask = ImageEditHelper.GrowMask(ImageEditHelper.GetMask(ImageEditHelper.Resize(options.MaskImage, width, height)), width, height, editOptions.MaskGrow);
            if (!isReference)
                return new EditInput(image, mask, default, options.Prompt);

            if (editOptions.IsMaskEditEnabled)
                return new EditInput(image, mask, image, options.Prompt);

            return new EditInput(image, mask, ImageEditHelper.FillMask(image, mask), GetReplacePrompt(options.Prompt));
        }


        /// <summary>
        /// Creates the input of an outpaint, the image on its canvas. A reference of the NPU has the size of the image that is
        /// generated, so the reference of an edit model is the canvas with the area around the image filled, not the image itself.
        /// </summary>
        /// <param name="options">The options of the image.</param>
        /// <param name="editOptions">The edit options.</param>
        /// <param name="isReference">Whether the model gets a reference.</param>
        private static EditInput CreateOutpaintInput(GenerateImageOptions options, ImageEditOptions editOptions, bool isReference)
        {
            var width = options.Width;
            var height = options.Height;
            var image = options.StartImage;
            var placement = GetPlacement(image, editOptions, width, height);
            var canvas = ImageEditHelper.CreateCanvas(image, placement.PosX, placement.PosY, placement.Width, placement.Height, width, height);
            var mask = ImageEditHelper.GrowMask(ImageEditHelper.CreateCanvasMask(placement.PosX, placement.PosY, placement.Width, placement.Height, width, height), width, height, editOptions.MaskGrow);
            if (!isReference)
                return new EditInput(canvas, mask, default, options.Prompt);

            return new EditInput(canvas, mask, ImageEditHelper.FillMask(canvas, mask), GetReplacePrompt(options.Prompt));
        }


        /// <summary>
        /// Gets the prompt of an edit that replaces the filled area.
        /// </summary>
        /// <param name="prompt">The prompt.</param>
        private static string GetReplacePrompt(string prompt)
        {
            var replacement = string.IsNullOrWhiteSpace(prompt) ? "the rest of the background, nobody and nothing in front of it" : prompt;
            return $"Replace the blurred area with {replacement}";
        }


        /// <summary>
        /// Gets where the image is placed on the canvas, fitted to its centre when the options have no size.
        /// </summary>
        /// <param name="image">The image.</param>
        /// <param name="editOptions">The edit options.</param>
        /// <param name="width">The canvas width.</param>
        /// <param name="height">The canvas height.</param>
        private static Placement GetPlacement(ImageTensor image, ImageEditOptions editOptions, int width, int height)
        {
            if (editOptions.ImageWidth > 0 && editOptions.ImageHeight > 0)
                return new Placement(editOptions.PosX, editOptions.PosY, editOptions.ImageWidth, editOptions.ImageHeight);

            var scale = Math.Min((double)width / image.Width, (double)height / image.Height);
            var imageWidth = (int)Math.Round(image.Width * scale);
            var imageHeight = (int)Math.Round(image.Height * scale);
            return new Placement((width - imageWidth) / 2, (height - imageHeight) / 2, imageWidth, imageHeight);
        }


        /// <summary>
        /// Gets the size the model generates at: the image size in multiples of the model's size step, made smaller when it has
        /// more pixels than the model makes. An edit with one reference runs at every size the model makes.
        /// </summary>
        /// <param name="width">The image width.</param>
        /// <param name="height">The image height.</param>
        private GenerateSize GetGenerateSize(int width, int height)
        {
            var step = _pipeline.ImageSizeStep;
            if (step <= 0)
                return new GenerateSize(width, height);

            var maxPixels = (double)_pipeline.ImageMaxPixels;
            var scale = maxPixels > 0 ? Math.Min(1, Math.Sqrt(maxPixels / ((double)width * height))) : 1;
            var minSize = Math.Max(step, _pipeline.ImageMinSize);
            return new GenerateSize(Math.Max(minSize, (int)(width * scale) / step * step), Math.Max(minSize, (int)(height * scale) / step * step));
        }


        /// <summary>
        /// What the model is given for an edit.
        /// </summary>
        /// <param name="Image">The image, for an outpaint on its canvas.</param>
        /// <param name="Mask">The mask of what is generated.</param>
        /// <param name="Reference">The reference image, null for a model that takes none.</param>
        /// <param name="Prompt">The prompt.</param>
        private sealed record EditInput(ImageTensor Image, float[] Mask, ImageTensor Reference, string Prompt);


        /// <summary>
        /// Where the image is placed on the canvas, in canvas pixels.
        /// </summary>
        /// <param name="PosX">The position from the left.</param>
        /// <param name="PosY">The position from the top.</param>
        /// <param name="Width">The width.</param>
        /// <param name="Height">The height.</param>
        private sealed record Placement(int PosX, int PosY, int Width, int Height);


        /// <summary>
        /// The size the model generates at.
        /// </summary>
        /// <param name="Width">The width.</param>
        /// <param name="Height">The height.</param>
        private sealed record GenerateSize(int Width, int Height);
    }
}
