using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TensorStack.WPF;

namespace Amuse.App.Common
{
    /// <summary>
    /// A slide on the image track of the slideshow: an image file or a single color, the transition it comes in with and how long it is shown.
    /// A slide without a transition or duration of its own uses the default of the slideshow.
    /// </summary>
    public sealed class SlideshowSlide : BaseModel
    {
        private int _index;
        private int _frames;
        private double _timelineWidth;
        private TimeSpan _startTime;
        private SlideshowTransition? _transition;
        private double? _duration;
        private Color _color = Colors.Black;

        /// <summary>
        /// Initializes a new instance of the <see cref="SlideshowSlide"/> class.
        /// </summary>
        /// <param name="fileName">The image file.</param>
        /// <param name="thumbnail">The thumbnail shown on the timeline.</param>
        public SlideshowSlide(string fileName, BitmapSource thumbnail)
        {
            FileName = fileName;
            Thumbnail = thumbnail;
            Name = Path.GetFileName(fileName);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="SlideshowSlide"/> class for a slide of a single color.
        /// </summary>
        /// <param name="color">The color.</param>
        public SlideshowSlide(Color color)
        {
            _color = color;
        }

        public string FileName { get; }
        public string Name { get; }
        public BitmapSource Thumbnail { get; }
        public bool IsColor => FileName == null;

        public Color Color
        {
            get { return _color; }
            set { SetProperty(ref _color, value); }
        }

        public SlideshowTransition? Transition
        {
            get { return _transition; }
            set { SetProperty(ref _transition, value); }
        }

        public double? Duration
        {
            get { return _duration; }
            set { SetProperty(ref _duration, value); }
        }

        public int Index
        {
            get { return _index; }
            set { SetProperty(ref _index, value); }
        }

        public int Frames
        {
            get { return _frames; }
            set { SetProperty(ref _frames, value); }
        }

        public TimeSpan StartTime
        {
            get { return _startTime; }
            set { SetProperty(ref _startTime, value); }
        }

        public double TimelineWidth
        {
            get { return _timelineWidth; }
            set { SetProperty(ref _timelineWidth, value); }
        }
    }
}
