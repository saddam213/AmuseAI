using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common.Tensor;
using TensorStack.Media.Image;
using TensorStack.StableDiffusionCpp;
using PipelineCommon = TensorStack.StableDiffusionCpp.Common;

namespace Amuse.Host.StableDiffusionCpp
{
    /// <summary>
    /// Generates part of an image, an inpaint repaints what is under the mask and an outpaint paints around the image.
    /// The mask, canvas and blend work is <see cref="ImageEditHelper"/>'s.
    /// </summary>
    internal sealed class ImageEditGenerator
    {
        private readonly StableDiffusionPipeline _pipeline;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImageEditGenerator"/> class.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="logger">The logger.</param>
        public ImageEditGenerator(StableDiffusionPipeline pipeline, ILogger logger)
        {
            _pipeline = pipeline;
            _logger = logger;
        }


        /// <summary>
        /// Generates the image, an outpaint when the options have no mask.
        /// </summary>
        /// <param name="options">The options of the image, its init image is the image to edit and its mask is white where it is repainted.</param>
        /// <param name="editOptions">The edit options.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public async Task<ImageTensor> GenerateAsync(PipelineCommon.GenerateImageOptions options, ImageEditOptions editOptions, CancellationToken cancellationToken = default)
        {
            if (options.InitImage is null)
                throw new Exception("No input image to edit.");

            var timestamp = Stopwatch.GetTimestamp();
            var input = options.MaskImage is null ? CreateOutpaintInput(options, editOptions) : CreateInpaintInput(options, editOptions);
            var result = await _pipeline.GenerateImageAsync(options with
            {
                Prompt = input.Prompt,
                InitImage = input.Image,
                MaskImage = ImageEditHelper.CreateMaskImage(input.Mask, input.Image.Width, input.Image.Height),
                RefImages = input.Reference is null ? default : [input.Reference]
            }, cancellationToken);

            result = ImageEditHelper.Blend(input.Image, result, input.Mask, editOptions.MaskGrow, editOptions.MaskFeather);
            _logger.LogInformation("[AmuseHost] [ImageEdit] Image complete, Outpaint: {IsOutpaint}, Reference: {IsReference}, Elapsed: {Elapsed:c}", options.MaskImage is null, input.Reference is not null, Stopwatch.GetElapsedTime(timestamp));
            return result;
        }


        /// <summary>
        /// Creates the input of an inpaint, the reference of an edit model shows what is under the mask or the area filled.
        /// </summary>
        /// <param name="options">The options of the image.</param>
        /// <param name="editOptions">The edit options.</param>
        private static EditInput CreateInpaintInput(PipelineCommon.GenerateImageOptions options, ImageEditOptions editOptions)
        {
            var width = options.Width;
            var height = options.Height;
            var image = ImageEditHelper.Resize(options.InitImage, width, height);
            var mask = ImageEditHelper.GrowMask(ImageEditHelper.GetMask(ImageEditHelper.Resize(options.MaskImage, width, height)), width, height, editOptions.MaskGrow);
            if (!editOptions.IsReferenceEnabled)
                return new EditInput(image, mask, default, options.Prompt);

            if (editOptions.IsMaskEditEnabled)
                return new EditInput(image, mask, image, options.Prompt);

            var replacement = string.IsNullOrWhiteSpace(options.Prompt) ? "the rest of the background, nobody and nothing in front of it" : options.Prompt;
            return new EditInput(image, mask, ImageEditHelper.FillMask(image, mask), $"Replace the blurred area with {replacement}");
        }


        /// <summary>
        /// Creates the input of an outpaint, the image on its canvas.
        /// </summary>
        /// <param name="options">The options of the image.</param>
        /// <param name="editOptions">The edit options.</param>
        private static EditInput CreateOutpaintInput(PipelineCommon.GenerateImageOptions options, ImageEditOptions editOptions)
        {
            var width = options.Width;
            var height = options.Height;
            var image = options.InitImage;
            var placement = GetPlacement(image, editOptions, width, height);
            var canvas = ImageEditHelper.CreateCanvas(image, placement.PosX, placement.PosY, placement.Width, placement.Height, width, height);
            var mask = ImageEditHelper.GrowMask(ImageEditHelper.CreateCanvasMask(placement.PosX, placement.PosY, placement.Width, placement.Height, width, height), width, height, editOptions.MaskGrow);
            var reference = editOptions.IsReferenceEnabled ? ImageEditHelper.LimitSize(image, width * height) : default;
            return new EditInput(canvas, mask, reference, options.Prompt);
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
    }
}
