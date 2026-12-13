using System;
using TensorStack.Common.Tensor;

namespace Amuse.App.Common
{
    /// <summary>
    /// Grows inpaint masks and blends generated images back into the original through a feathered mask.
    /// </summary>
    public static class MaskBlend
    {
        /// <summary>
        /// Grows the white area of a black and white mask by a number of pixels.
        /// </summary>
        /// <param name="mask">The mask, white where the image is generated.</param>
        /// <param name="pixels">The number of pixels to grow by.</param>
        public static ImageTensor Grow(ImageTensor mask, int pixels)
        {
            if (pixels <= 0)
                return mask;

            var values = GetMaskValues(mask);
            BoxAverage(values, mask.Width, mask.Height, pixels);
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = values[i] > 0.0001f ? 1f : 0f;
            }
            return CreateMask(values, mask.Width, mask.Height);
        }


        /// <summary>
        /// Blends the generated image into the original through the feathered mask.
        /// </summary>
        /// <param name="original">The original image.</param>
        /// <param name="generated">The generated image.</param>
        /// <param name="mask">The mask, white where the image was generated.</param>
        /// <param name="feather">The feather width in pixels.</param>
        /// <returns>The blended image, or the generated image when the sizes differ.</returns>
        public static ImageTensor Composite(ImageTensor original, ImageTensor generated, ImageTensor mask, int feather)
        {
            if (original is null || generated is null || mask is null)
                return generated;

            var width = generated.Width;
            var height = generated.Height;
            if (original.Width != width || original.Height != height || mask.Width != width || mask.Height != height)
                return generated;

            var alpha = GetMaskValues(mask);
            var radius = Math.Max(1, feather / 3);
            for (int pass = 0; pass < 3 && feather > 0; pass++)
            {
                BoxAverage(alpha, width, height, radius);
            }

            var result = new ImageTensor(height, width, 1f);
            for (int channel = 1; channel <= 3; channel++)
            {
                var originalChannel = original.GetChannel(channel);
                var generatedChannel = generated.GetChannel(channel);
                var resultChannel = result.GetChannel(channel);
                for (int i = 0; i < alpha.Length; i++)
                {
                    resultChannel[i] = originalChannel[i] + (generatedChannel[i] - originalChannel[i]) * alpha[i];
                }
            }
            return result;
        }


        /// <summary>
        /// Reads a black and white mask as values of 0 and 1.
        /// </summary>
        /// <param name="mask">The mask.</param>
        private static float[] GetMaskValues(ImageTensor mask)
        {
            var channel = mask.GetChannel(1);
            var values = new float[channel.Length];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = channel[i] > 0f ? 1f : 0f;
            }
            return values;
        }


        /// <summary>
        /// Creates a black and white mask image from values of 0 and 1.
        /// </summary>
        /// <param name="values">The values.</param>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        private static ImageTensor CreateMask(float[] values, int width, int height)
        {
            var mask = new ImageTensor(height, width, 1f);
            for (int channel = 1; channel <= 3; channel++)
            {
                var span = mask.GetChannel(channel);
                for (int i = 0; i < values.Length; i++)
                {
                    span[i] = values[i] * 2f - 1f;
                }
            }
            return mask;
        }


        /// <summary>
        /// Averages every value with its neighbours in a square window, a separable box filter with clamped edges.
        /// </summary>
        /// <param name="values">The values, row by row.</param>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <param name="radius">The window radius.</param>
        private static void BoxAverage(float[] values, int width, int height, int radius)
        {
            var line = new float[Math.Max(width, height)];
            var window = 2 * radius + 1;
            for (int y = 0; y < height; y++)
            {
                var offset = y * width;
                var sum = 0f;
                for (int x = -radius; x <= radius; x++)
                {
                    sum += values[offset + Math.Clamp(x, 0, width - 1)];
                }
                for (int x = 0; x < width; x++)
                {
                    line[x] = sum / window;
                    sum += values[offset + Math.Min(x + radius + 1, width - 1)] - values[offset + Math.Max(x - radius, 0)];
                }
                Array.Copy(line, 0, values, offset, width);
            }

            for (int x = 0; x < width; x++)
            {
                var sum = 0f;
                for (int y = -radius; y <= radius; y++)
                {
                    sum += values[Math.Clamp(y, 0, height - 1) * width + x];
                }
                for (int y = 0; y < height; y++)
                {
                    line[y] = sum / window;
                    sum += values[Math.Min(y + radius + 1, height - 1) * width + x] - values[Math.Max(y - radius, 0) * width + x];
                }
                for (int y = 0; y < height; y++)
                {
                    values[y * width + x] = line[y];
                }
            }
        }
    }
}
