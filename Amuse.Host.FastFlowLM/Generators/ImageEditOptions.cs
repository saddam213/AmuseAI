namespace Amuse.Host.FastFlowLM
{
    /// <summary>
    /// The options of an image that is generated in part.
    /// </summary>
    /// <param name="IsCanvasReferenceEnabled">Whether an edit model gets the canvas of an outpaint, the area around the image filled, as its reference. A model that copies its reference gets none.</param>
    /// <param name="IsMaskEditEnabled">Whether the reference shows what is under the mask, otherwise the masked area is filled with the colours around it.</param>
    /// <param name="MaskGrow">The number of pixels the mask is grown by.</param>
    /// <param name="MaskFeather">The feather width of the blend in pixels.</param>
    /// <param name="PosX">The position of the image on the canvas of an outpaint from the left.</param>
    /// <param name="PosY">The position of the image on the canvas of an outpaint from the top.</param>
    /// <param name="ImageWidth">The width of the image on the canvas of an outpaint, zero fits it to the canvas.</param>
    /// <param name="ImageHeight">The height of the image on the canvas of an outpaint, zero fits it to the canvas.</param>
    internal sealed record ImageEditOptions(bool IsCanvasReferenceEnabled, bool IsMaskEditEnabled, int MaskGrow, int MaskFeather, int PosX, int PosY, int ImageWidth, int ImageHeight);
}
