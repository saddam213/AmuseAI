namespace Amuse.App.Common
{
    /// <summary>
    /// The options a slideshow is rendered with.
    /// </summary>
    public sealed record SlideshowOptions
    {
        public int Width { get; init; }
        public int Height { get; init; }
        public float FrameRate { get; init; }
        public int TransitionFrames { get; init; }
        public SlideshowTransition Transition { get; init; }
        public bool IsCropEnabled { get; init; }
    }
}
