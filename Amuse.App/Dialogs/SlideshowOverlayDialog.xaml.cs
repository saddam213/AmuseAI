using Amuse.App.Controls;
using System;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TensorStack.WPF;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Resources;

namespace Amuse.App.Dialogs
{
    /// <summary>
    /// Edits an overlay of the slideshow: text and image layers arranged on a transparent frame the size of the video.
    /// </summary>
    public sealed partial class SlideshowOverlayDialog : DialogControl
    {
        private int _frameWidth;
        private int _frameHeight;
        private BitmapSource _image;
        private Layer[] _layers;

        /// <summary>
        /// Initializes a new instance of the <see cref="SlideshowOverlayDialog"/> class.
        /// </summary>
        public SlideshowOverlayDialog()
        {
            SaveOverlayCommand = new AsyncRelayCommand(SaveOverlayAsync, CanSaveOverlay);
            CancelOverlayCommand = new AsyncRelayCommand(CancelAsync);
            InitializeComponent();
            LayerControl.Layers.CollectionChanged += OnLayersChanged;
        }

        public AsyncRelayCommand SaveOverlayCommand { get; }
        public AsyncRelayCommand CancelOverlayCommand { get; }
        public BitmapSource Image => _image;
        public Layer[] Layers => _layers;


        /// <summary>
        /// Shows the dialog for a new overlay, or to edit the layers of an overlay.
        /// </summary>
        /// <param name="frameWidth">The width of the video.</param>
        /// <param name="frameHeight">The height of the video.</param>
        /// <param name="layers">The layers of the overlay to edit, null for a new overlay that starts with one text.</param>
        /// <param name="backdrop">The slide the overlay is over, shown behind the layers as a guide, or null.</param>
        /// <param name="isBackdropCropped">Whether the slide fills the frame, else it is fitted inside it.</param>
        /// <returns>True when the overlay was saved, its image and layers are then set.</returns>
        public async Task<bool> ShowDialogAsync(int frameWidth, int frameHeight, Layer[] layers, BitmapSource backdrop, bool isBackdropCropped)
        {
            Title = Default.Overlay;
            _frameWidth = frameWidth;
            _frameHeight = frameHeight;
            LayerControl.CanvasColor = Colors.Transparent;
            LayerControl.FrameWidth = frameWidth;
            LayerControl.FrameHeight = frameHeight;
            LayerControl.Backdrop = backdrop;
            LayerControl.BackdropStretch = isBackdropCropped ? Stretch.UniformToFill : Stretch.Uniform;
            if (layers == null)
                AddDefaultText();
            else
                AddLayers(layers);

            return await base.ShowDialogAsync();
        }


        /// <summary>
        /// Adds the text a new overlay starts with: white, sized to the frame and centered near the bottom.
        /// </summary>
        private void AddDefaultText()
        {
            LayerControl.AddTextCommand.Execute(null);
            if (LayerControl.Layers.FirstOrDefault() is not TextLayer textLayer)
                return;

            textLayer.Color = Colors.White;
            textLayer.FontSize = Math.Max(12, _frameHeight / 14);
            textLayer.PositionX = Math.Max(0, (_frameWidth - textLayer.Width) / 2);
            textLayer.PositionY = Math.Max(0, _frameHeight - textLayer.Height - _frameHeight / 12);
        }


        /// <summary>
        /// Adds a copy of every layer in the same order and place, so the overlay is unchanged when the dialog is cancelled.
        /// </summary>
        /// <param name="layers">The layers, the first is on top.</param>
        private void AddLayers(Layer[] layers)
        {
            for (var i = layers.Length - 1; i >= 0; i--)
            {
                var layer = CloneLayer(layers[i]);
                LayerControl.Layers.Insert(0, layer);
                layer.Width = layers[i].Width;
                layer.Height = layers[i].Height;
                Canvas.SetLeft(layer.Element, layers[i].PositionX);
                Canvas.SetTop(layer.Element, layers[i].PositionY);
                layer.UpdateLayer();
            }
        }


        /// <summary>
        /// Creates a copy of a layer.
        /// </summary>
        /// <param name="layer">The layer.</param>
        private static Layer CloneLayer(Layer layer)
        {
            if (layer is TextLayer textLayer)
            {
                return new TextLayer(textLayer.Name, textLayer.Text)
                {
                    FontSize = textLayer.FontSize,
                    Color = textLayer.Color,
                    FontWeight = textLayer.FontWeight,
                    FontFamily = textLayer.FontFamily,
                    FontStyle = textLayer.FontStyle,
                    Rotation = textLayer.Rotation,
                    IsVisible = textLayer.IsVisible
                };
            }

            var imageLayer = (ImageLayer)layer;
            return new ImageLayer(imageLayer.Name, imageLayer.Image)
            {
                Stretch = imageLayer.Stretch,
                Rotation = imageLayer.Rotation,
                IsVisible = imageLayer.IsVisible
            };
        }


        /// <summary>
        /// Renders the layers to the overlay image and closes the dialog.
        /// </summary>
        private Task SaveOverlayAsync()
        {
            LayerControl.SaveCommand.Execute(null);
            _layers = LayerControl.Layers.ToArray();
            return base.SaveAsync();
        }


        /// <summary>
        /// Determines whether there are layers to save.
        /// </summary>
        private bool CanSaveOverlay()
        {
            return LayerControl.Layers.Count > 0;
        }


        /// <summary>
        /// Keeps the rendered overlay image.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="image">The image.</param>
        private void OnImageGenerated(object sender, BitmapSource image)
        {
            if (image.CanFreeze)
                image.Freeze();

            _image = image;
        }


        /// <summary>
        /// Keeps the frame at the size of the video, the layer control sizes it to the first image that is added, and fits a new image inside it.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="NotifyCollectionChangedEventArgs"/> instance containing the event data.</param>
        private void OnLayersChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            LayerControl.FrameWidth = _frameWidth;
            LayerControl.FrameHeight = _frameHeight;
            if (e.Action != NotifyCollectionChangedAction.Add || e.NewItems[0] is not ImageLayer imageLayer)
                return;

            var scale = Math.Min(_frameWidth / (double)imageLayer.Image.PixelWidth, _frameHeight / (double)imageLayer.Image.PixelHeight);
            if (scale >= 1)
                return;

            imageLayer.Width = (int)(imageLayer.Image.PixelWidth * scale);
            imageLayer.Height = (int)(imageLayer.Image.PixelHeight * scale);
        }
    }
}
