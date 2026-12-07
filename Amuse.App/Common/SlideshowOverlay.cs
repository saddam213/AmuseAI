using Amuse.App.Controls;
using System;
using System.Windows.Media.Imaging;
using TensorStack.WPF;

namespace Amuse.App.Common
{
    /// <summary>
    /// An overlay on the overlay track of the slideshow: a transparent image of text and images that is
    /// shown from its start for its duration over whatever slide is on screen. The layers it was made of are kept so it can be edited again.
    /// </summary>
    public sealed class SlideshowOverlay : BaseModel
    {
        private BitmapSource _image;
        private Layer[] _layers;
        private double _start;
        private double _duration;
        private double _scale;

        /// <summary>
        /// Initializes a new instance of the <see cref="SlideshowOverlay"/> class.
        /// </summary>
        /// <param name="image">The transparent image, frozen.</param>
        /// <param name="layers">The layers the image was made of.</param>
        /// <param name="start">The start in seconds.</param>
        /// <param name="duration">The duration in seconds.</param>
        /// <param name="scale">The pixels a second takes on the timeline.</param>
        public SlideshowOverlay(BitmapSource image, Layer[] layers, double start, double duration, double scale)
        {
            _image = image;
            _layers = layers;
            _start = start;
            _duration = duration;
            _scale = scale;
        }

        public double End => _start + _duration;
        public double Left => _start * _scale;
        public double Width => Math.Max(4, _duration * _scale);

        public BitmapSource Image
        {
            get { return _image; }
            set { SetProperty(ref _image, value); }
        }

        public Layer[] Layers
        {
            get { return _layers; }
            set { SetProperty(ref _layers, value); }
        }

        public double Start
        {
            get { return _start; }
            set { SetProperty(ref _start, Math.Max(0, value)); NotifyPropertyChanged(nameof(Left)); }
        }

        public double Duration
        {
            get { return _duration; }
            set { SetProperty(ref _duration, Math.Max(0.1, value)); NotifyPropertyChanged(nameof(Width)); }
        }

        public double Scale
        {
            get { return _scale; }
            set
            {
                SetProperty(ref _scale, value);
                NotifyPropertyChanged(nameof(Left));
                NotifyPropertyChanged(nameof(Width));
            }
        }
    }
}
