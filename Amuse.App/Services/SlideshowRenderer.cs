using Amuse.App.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics.Tensors;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TensorStack.Common;
using TensorStack.Common.Tensor;
using TensorStack.Common.Video;
using TensorStack.WPF.Image;

namespace Amuse.App.Services
{
    /// <summary>
    /// Renders the frames of a slideshow. A slide is shown for its own number of frames and the transition
    /// to the next slide plays over the last frames of a slide, so the length is always the sum of the slide frames.
    /// A slide with the zoom transition fades in and zooms in slowly for as long as it is seen.
    /// The overlays are drawn over the finished frame for the time they are on, with a short fade in and out.
    /// </summary>
    public static class SlideshowRenderer
    {
        private const float ZoomAmount = 0.1f;
        private const float OverlayFadeSeconds = 0.3f;

        /// <summary>
        /// Renders the slideshow one frame at a time, only the slide on screen, the slide it changes to and the overlays on screen are in memory.
        /// A slide comes in with its own transition, or the transition of the options when it has none.
        /// The frame tensors are reused, a frame must be written before the next is read.
        /// </summary>
        /// <param name="slides">The slides, each with the frames it is shown for.</param>
        /// <param name="overlays">The overlays.</param>
        /// <param name="options">The options.</param>
        /// <param name="progress">Reports the number of frames rendered.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public static async IAsyncEnumerable<VideoFrame> RenderAsync(IReadOnlyList<SlideshowSlide> slides, IReadOnlyList<SlideshowOverlay> overlays, SlideshowOptions options, IProgress<int> progress = default, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var frame = 0;
            var slideStart = 0;
            var currentBuffer = default(ImageTensor);
            var nextBuffer = default(ImageTensor);
            var outputBuffer = default(ImageTensor);
            var overlayBuffer = default(ImageTensor);
            var current = default(SlideImage);
            var next = default(SlideImage);
            var overlaySpans = CreateOverlaySpans(overlays, options);
            var overlayImages = new Dictionary<OverlaySpan, OverlayImage>();
            for (var index = 0; index < slides.Count; index++)
            {
                current = next ?? await LoadSlideAsync(slides[index], options, cancellationToken);
                next = null;

                var slideFrames = Math.Max(1, slides[index].Frames);
                var transitionIn = GetTransitionFrames(slides, index, options);
                var transitionFrames = GetTransitionFrames(slides, index + 1, options);
                var transitionStart = slideFrames - transitionFrames;
                var zoomStart = slideStart - transitionIn;
                var zoomLength = slideFrames + transitionIn;
                for (var position = 0; position < slideFrames; position++, frame++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var isTransition = transitionFrames > 0 && position >= transitionStart;
                    if (isTransition && next == null)
                        next = await LoadSlideAsync(slides[index + 1], options, cancellationToken);

                    var image = current.Image;
                    if (current.IsZoom)
                    {
                        currentBuffer ??= new ImageTensor(options.Height, options.Width);
                        var source = current.Image;
                        var zoom = 1f + ZoomAmount * (frame - zoomStart) / zoomLength;
                        await Task.Run(() => DrawZoom(source, currentBuffer, zoom), cancellationToken);
                        image = currentBuffer;
                    }

                    if (isTransition)
                    {
                        var nextImage = next.Image;
                        if (next.IsZoom)
                        {
                            nextBuffer ??= new ImageTensor(options.Height, options.Width);
                            var source = next.Image;
                            var nextLength = Math.Max(1, slides[index + 1].Frames) + transitionFrames;
                            var zoom = 1f + ZoomAmount * (frame - slideStart - transitionStart) / nextLength;
                            await Task.Run(() => DrawZoom(source, nextBuffer, zoom), cancellationToken);
                            nextImage = nextBuffer;
                        }

                        outputBuffer ??= new ImageTensor(options.Height, options.Width);
                        var sourceImage = image;
                        var transition = GetTransition(slides[index + 1], options);
                        var amount = (position - transitionStart + 1) / (float)(transitionFrames + 1);
                        await Task.Run(() => DrawTransition(transition, sourceImage, nextImage, outputBuffer, amount), cancellationToken);
                        image = outputBuffer;
                    }

                    foreach (var overlaySpan in overlaySpans)
                    {
                        if (frame >= overlaySpan.EndFrame)
                        {
                            overlayImages.Remove(overlaySpan);
                            continue;
                        }

                        if (frame < overlaySpan.StartFrame)
                            continue;

                        if (!overlayImages.TryGetValue(overlaySpan, out var overlayImage))
                        {
                            var bitmap = overlaySpan.Overlay.Image;
                            overlayImage = await Task.Run(() => CreateOverlayImage(bitmap, options), cancellationToken);
                            overlayImages.Add(overlaySpan, overlayImage);
                        }

                        if (image == current.Image)
                        {
                            overlayBuffer ??= new ImageTensor(options.Height, options.Width);
                            image.Memory.Span.CopyTo(overlayBuffer.Memory.Span);
                            image = overlayBuffer;
                        }

                        var target = image;
                        var opacity = GetOverlayOpacity(overlaySpan, frame, options);
                        await Task.Run(() => DrawOverlay(target, overlayImage, opacity), cancellationToken);
                    }

                    progress?.Report(frame + 1);
                    yield return new VideoFrame(frame, image, options.FrameRate);
                }
                slideStart += slideFrames;
            }
        }


        /// <summary>
        /// Gets the transition a slide comes in with, its own or the transition of the options.
        /// </summary>
        /// <param name="slide">The slide.</param>
        /// <param name="options">The options.</param>
        private static SlideshowTransition GetTransition(SlideshowSlide slide, SlideshowOptions options)
        {
            return slide.Transition ?? options.Transition;
        }


        /// <summary>
        /// Gets the frames of the transition a slide comes in with, it plays over the last frames of the slide before it.
        /// A transition is never longer than half of the shorter of the two slides, so every slide is seen on its own.
        /// </summary>
        /// <param name="slides">The slides.</param>
        /// <param name="index">The index of the slide that comes in.</param>
        /// <param name="options">The options.</param>
        /// <returns>The frames, 0 for the first slide, past the last slide and for no transition.</returns>
        private static int GetTransitionFrames(IReadOnlyList<SlideshowSlide> slides, int index, SlideshowOptions options)
        {
            if (index <= 0 || index >= slides.Count || GetTransition(slides[index], options) == SlideshowTransition.None)
                return 0;

            var shortestFrames = Math.Min(slides[index - 1].Frames, slides[index].Frames);
            return Math.Clamp(options.TransitionFrames, 0, Math.Max(0, shortestFrames / 2));
        }


        /// <summary>
        /// Creates the frame range of every overlay.
        /// </summary>
        /// <param name="overlays">The overlays.</param>
        /// <param name="options">The options.</param>
        private static OverlaySpan[] CreateOverlaySpans(IReadOnlyList<SlideshowOverlay> overlays, SlideshowOptions options)
        {
            return overlays
                .Where(x => x.Image != null)
                .OrderBy(x => x.Start)
                .Select(x => new OverlaySpan(x, (int)Math.Round(x.Start * options.FrameRate), (int)Math.Round(x.Start * options.FrameRate) + Math.Max(1, (int)Math.Round(x.Duration * options.FrameRate))))
                .ToArray();
        }


        /// <summary>
        /// Gets the opacity of an overlay at a frame, it fades in over its first frames and out over its last.
        /// </summary>
        /// <param name="overlaySpan">The overlay and its frame range.</param>
        /// <param name="frame">The frame.</param>
        /// <param name="options">The options.</param>
        private static float GetOverlayOpacity(OverlaySpan overlaySpan, int frame, SlideshowOptions options)
        {
            var length = overlaySpan.EndFrame - overlaySpan.StartFrame;
            var fadeFrames = Math.Min(OverlayFadeSeconds * options.FrameRate, length / 2f);
            if (fadeFrames < 1f)
                return 1f;

            var fadeIn = (frame - overlaySpan.StartFrame + 1) / fadeFrames;
            var fadeOut = (overlaySpan.EndFrame - frame) / fadeFrames;
            return Math.Clamp(Math.Min(fadeIn, fadeOut), 0f, 1f);
        }


        /// <summary>
        /// Loads a slide at the output size on black, or creates the image of a color slide.
        /// </summary>
        /// <param name="slide">The slide.</param>
        /// <param name="options">The options.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private static async Task<SlideImage> LoadSlideAsync(SlideshowSlide slide, SlideshowOptions options, CancellationToken cancellationToken)
        {
            var color = slide.Color;
            var isZoom = GetTransition(slide, options) == SlideshowTransition.Zoom;
            return await Task.Run(() =>
            {
                if (slide.IsColor)
                    return new SlideImage(CreateColorImage(color, options), false);

                var resizeMode = options.IsCropEnabled ? ResizeMode.Crop : ResizeMode.LetterBox;
                var image = new ImageInput(slide.FileName).ResizeImage(options.Width, options.Height, resizeMode);
                FlattenImage(image);
                return new SlideImage(image, isZoom);
            }, cancellationToken);
        }


        /// <summary>
        /// Creates the image of an overlay at the output size and finds the rows it draws on.
        /// </summary>
        /// <param name="bitmap">The frozen bitmap of the overlay.</param>
        /// <param name="options">The options.</param>
        private static OverlayImage CreateOverlayImage(BitmapSource bitmap, SlideshowOptions options)
        {
            var width = options.Width;
            var height = options.Height;
            var source = bitmap;
            if (source.PixelWidth != width || source.PixelHeight != height)
                source = new TransformedBitmap(source, new ScaleTransform(width / (double)source.PixelWidth, height / (double)source.PixelHeight));
            if (source.Format != PixelFormats.Pbgra32)
                source = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);

            var pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
            source.CopyPixels(pixels, source.PixelWidth * 4, 0);

            var count = width * height;
            var top = height;
            var bottom = -1;
            var copyWidth = Math.Min(width, source.PixelWidth);
            var copyHeight = Math.Min(height, source.PixelHeight);
            var tensor = new ImageTensor(height, width, -1f);
            var span = tensor.Memory.Span;
            for (var y = 0; y < copyHeight; y++)
            {
                for (var x = 0; x < copyWidth; x++)
                {
                    var offset = (y * source.PixelWidth + x) * 4;
                    var alpha = pixels[offset + 3];
                    if (alpha == 0)
                        continue;

                    var i = y * width + x;
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                    span[i] = Math.Min(255f, pixels[offset + 2] * 255f / alpha) / 127.5f - 1f;
                    span[count + i] = Math.Min(255f, pixels[offset + 1] * 255f / alpha) / 127.5f - 1f;
                    span[count * 2 + i] = Math.Min(255f, pixels[offset] * 255f / alpha) / 127.5f - 1f;
                    span[count * 3 + i] = alpha / 127.5f - 1f;
                }
            }
            return new OverlayImage(tensor, top, bottom);
        }


        /// <summary>
        /// Creates the image of a slide of a single color.
        /// </summary>
        /// <param name="color">The color.</param>
        /// <param name="options">The options.</param>
        private static ImageTensor CreateColorImage(Color color, SlideshowOptions options)
        {
            var image = new ImageTensor(options.Height, options.Width, 1f);
            var pixels = options.Width * options.Height;
            var span = image.Memory.Span;
            span.Slice(0, pixels).Fill(color.R / 127.5f - 1f);
            span.Slice(pixels, pixels).Fill(color.G / 127.5f - 1f);
            span.Slice(pixels * 2, pixels).Fill(color.B / 127.5f - 1f);
            return image;
        }


        /// <summary>
        /// Flattens the image onto black, the video has no alpha.
        /// </summary>
        /// <param name="image">The image.</param>
        private static void FlattenImage(ImageTensor image)
        {
            var span = image.Memory.Span;
            var pixels = image.Width * image.Height;
            for (var i = 0; i < pixels; i++)
            {
                var alpha = (span[pixels * 3 + i] + 1f) * 0.5f;
                span[i] = (span[i] + 1f) * alpha - 1f;
                span[pixels + i] = (span[pixels + i] + 1f) * alpha - 1f;
                span[pixels * 2 + i] = (span[pixels * 2 + i] + 1f) * alpha - 1f;
                span[pixels * 3 + i] = 1f;
            }
        }


        /// <summary>
        /// Draws the image zoomed in about its center.
        /// </summary>
        /// <param name="image">The image.</param>
        /// <param name="target">The target image.</param>
        /// <param name="zoom">The zoom, 1 is the whole image.</param>
        private static void DrawZoom(ImageTensor image, ImageTensor target, float zoom)
        {
            var width = target.Width;
            var height = target.Height;
            var pixels = width * height;
            var scale = 1f / zoom;
            var centerX = (width - 1) * 0.5f;
            var centerY = (height - 1) * 0.5f;
            var sourceMemory = image.Memory;
            var targetMemory = target.Memory;
            Parallel.For(0, height, y =>
            {
                var source = sourceMemory.Span;
                var destination = targetMemory.Span;
                var sourceY = centerY + (y - centerY) * scale;
                var y0 = (int)sourceY;
                var y1 = Math.Min(y0 + 1, height - 1);
                var amountY = sourceY - y0;
                for (var x = 0; x < width; x++)
                {
                    var sourceX = centerX + (x - centerX) * scale;
                    var x0 = (int)sourceX;
                    var x1 = Math.Min(x0 + 1, width - 1);
                    var amountX = sourceX - x0;
                    var index = y * width + x;
                    for (var channel = 0; channel < 3; channel++)
                    {
                        var offset = channel * pixels;
                        var top = source[offset + y0 * width + x0] + (source[offset + y0 * width + x1] - source[offset + y0 * width + x0]) * amountX;
                        var bottom = source[offset + y1 * width + x0] + (source[offset + y1 * width + x1] - source[offset + y1 * width + x0]) * amountX;
                        destination[offset + index] = top + (bottom - top) * amountY;
                    }
                    destination[pixels * 3 + index] = 1f;
                }
            });
        }


        /// <summary>
        /// Draws an overlay over the image, only the rows the overlay draws on are changed.
        /// </summary>
        /// <param name="target">The image the overlay is drawn on.</param>
        /// <param name="overlay">The overlay.</param>
        /// <param name="opacity">The opacity of the overlay, 0 to 1.</param>
        private static void DrawOverlay(ImageTensor target, OverlayImage overlay, float opacity)
        {
            if (overlay.Bottom < overlay.Top || opacity <= 0f)
                return;

            var width = target.Width;
            var pixels = width * target.Height;
            var overlayMemory = overlay.Image.Memory;
            var targetMemory = target.Memory;
            Parallel.For(overlay.Top, overlay.Bottom + 1, y =>
            {
                var source = overlayMemory.Span;
                var destination = targetMemory.Span;
                for (var i = y * width; i < (y + 1) * width; i++)
                {
                    var alpha = (source[pixels * 3 + i] + 1f) * 0.5f * opacity;
                    if (alpha <= 0f)
                        continue;

                    destination[i] += (source[i] - destination[i]) * alpha;
                    destination[pixels + i] += (source[pixels + i] - destination[pixels + i]) * alpha;
                    destination[pixels * 2 + i] += (source[pixels * 2 + i] - destination[pixels * 2 + i]) * alpha;
                }
            });
        }


        /// <summary>
        /// Draws a frame of the transition between two slides.
        /// </summary>
        /// <param name="transition">The transition.</param>
        /// <param name="source">The slide the transition starts on.</param>
        /// <param name="next">The slide the transition ends on.</param>
        /// <param name="target">The target image.</param>
        /// <param name="amount">The amount of the transition done, 0 to 1.</param>
        private static void DrawTransition(SlideshowTransition transition, ImageTensor source, ImageTensor next, ImageTensor target, float amount)
        {
            var eased = amount * amount * (3f - 2f * amount);
            if (transition == SlideshowTransition.Slide)
                DrawSlide(source, next, target, eased);
            else if (transition == SlideshowTransition.FadeBlack)
                DrawFadeBlack(source, next, target, amount);
            else
                TensorPrimitives.Lerp(source.Memory.Span, next.Memory.Span, eased, target.Memory.Span);
        }


        /// <summary>
        /// Draws the first slide fading to black, then the next slide fading in.
        /// </summary>
        /// <param name="source">The slide the transition starts on.</param>
        /// <param name="next">The slide the transition ends on.</param>
        /// <param name="target">The target image.</param>
        /// <param name="amount">The amount of the transition done, 0 to 1.</param>
        private static void DrawFadeBlack(ImageTensor source, ImageTensor next, ImageTensor target, float amount)
        {
            var pixels = target.Width * target.Height;
            var image = amount < 0.5f ? source : next;
            var level = amount < 0.5f ? 1f - amount * 2f : amount * 2f - 1f;
            var destination = target.Memory.Span;
            TensorPrimitives.Multiply(image.Memory.Span, level, destination);
            TensorPrimitives.Add(destination, level - 1f, destination);
            destination.Slice(pixels * 3, pixels).Fill(1f);
        }


        /// <summary>
        /// Draws the next slide pushing the first slide out to the left.
        /// </summary>
        /// <param name="source">The slide the transition starts on.</param>
        /// <param name="next">The slide the transition ends on.</param>
        /// <param name="target">The target image.</param>
        /// <param name="amount">The amount of the transition done, 0 to 1.</param>
        private static void DrawSlide(ImageTensor source, ImageTensor next, ImageTensor target, float amount)
        {
            var width = target.Width;
            var rows = target.Height * 4;
            var shift = Math.Clamp((int)MathF.Round(amount * width), 0, width);
            var sourceSpan = source.Memory.Span;
            var nextSpan = next.Memory.Span;
            var destination = target.Memory.Span;
            for (var row = 0; row < rows; row++)
            {
                var start = row * width;
                sourceSpan.Slice(start + shift, width - shift).CopyTo(destination.Slice(start, width - shift));
                nextSpan.Slice(start, shift).CopyTo(destination.Slice(start + width - shift, shift));
            }
        }


        /// <summary>
        /// A slide loaded at the output size.
        /// </summary>
        /// <param name="Image">The image.</param>
        /// <param name="IsZoom">Whether the slide zooms in while it is seen.</param>
        private sealed record SlideImage(ImageTensor Image, bool IsZoom);


        /// <summary>
        /// An overlay and the frames it is on.
        /// </summary>
        /// <param name="Overlay">The overlay.</param>
        /// <param name="StartFrame">The first frame.</param>
        /// <param name="EndFrame">The frame after the last frame.</param>
        private sealed record OverlaySpan(SlideshowOverlay Overlay, int StartFrame, int EndFrame);


        /// <summary>
        /// An overlay at the output size.
        /// </summary>
        /// <param name="Image">The transparent image.</param>
        /// <param name="Top">The first row the overlay draws on.</param>
        /// <param name="Bottom">The last row the overlay draws on, less than the first row when it is empty.</param>
        private sealed record OverlayImage(ImageTensor Image, int Top, int Bottom);
    }
}
