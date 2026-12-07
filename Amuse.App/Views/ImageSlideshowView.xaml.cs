using Amuse.App.Common;
using Amuse.App.Dialogs;
using Amuse.App.Resources;
using Amuse.App.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TensorStack.Common;
using TensorStack.Common.Audio;
using TensorStack.Common.Common;
using TensorStack.Media.Audio;
using TensorStack.Media.Video;
using TensorStack.WPF;
using TensorStack.WPF.Image;
using TensorStack.WPF.Resources;
using TensorStack.WPF.Services;

namespace Amuse.App.Views
{
    /// <summary>
    /// Interaction logic for ImageSlideshowView.xaml
    /// </summary>
    public partial class ImageSlideshowView : ViewBase
    {
        private const int AudioLevelCount = 600;
        private const double MinPixelsPerSecond = 2;
        private const double MaxPixelsPerSecond = 640;
        private static readonly double[] MarkerSteps = [0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600];
        private readonly IMediaService _mediaService;
        private SlideshowSlide _selectedSlide;
        private SlideshowSlide _dragSlide;
        private SlideshowSlide _previewSlide;
        private SlideshowOverlay _selectedOverlay;
        private SlideshowOverlay _dragOverlay;
        private Point _dragStart;
        private double _dragOverlayStart;
        private BitmapSource _previewImage;
        private Color _previewColor = Colors.Black;
        private SlideshowOverlay[] _previewOverlays = [];
        private AudioInputStream _sourceAudio;
        private float[] _audioLevels;
        private TimeSpan[] _markers = [];
        private double _markerWidth;
        private double _pixelsPerSecond = 40;
        private double _timelineWidth;
        private double _audioWidth;
        private double _slidesWidth;
        private int _frameCount;
        private int _loadingSlides;
        private string _renderFile;
        private string _renderState;
        private int _frameWidth = 1920;
        private int _frameHeight = 1080;
        private int _frameRate = 30;
        private double _timelineDuration = 20;
        private double _transitionDuration = 1;
        private bool _isFitToAudio;
        private bool _isCropEnabled = true;
        private bool _isAudioFadeEnabled = true;
        private SlideshowTransition _transition = SlideshowTransition.Crossfade;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImageSlideshowView"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="navigationService">The navigation service.</param>
        /// <param name="downloadService">The download service.</param>
        /// <param name="modelAccessService">The model access service.</param>
        /// <param name="historyService">The history service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="logger">The logger.</param>
        public ImageSlideshowView(Settings settings, NavigationService navigationService, IModelDownloadService downloadService, IModelAccessService modelAccessService, IHistoryService historyService, IMediaService mediaService, ILogger<ImageSlideshowView> logger)
            : base(settings, navigationService, downloadService, modelAccessService, historyService, logger)
        {
            _mediaService = mediaService;
            Slides = new ObservableCollection<SlideshowSlide>();
            Slides.CollectionChanged += (s, e) => UpdateTimeline();
            Overlays = new ObservableCollection<SlideshowOverlay>();
            Overlays.CollectionChanged += OnOverlaysChanged;
            Transitions = Enum.GetValues<SlideshowTransition>();
            AddImagesCommand = new AsyncRelayCommand(AddImagesAsync, CanEdit);
            AddColorCommand = new AsyncRelayCommand(AddColorAsync, CanEdit);
            AddOverlayCommand = new AsyncRelayCommand(AddOverlayAsync, CanEdit);
            EditOverlayCommand = new AsyncRelayCommand(EditOverlayAsync, CanEditOverlay);
            LoadAudioCommand = new AsyncRelayCommand(LoadAudioAsync, CanEdit);
            RemoveAudioCommand = new AsyncRelayCommand(RemoveAudioAsync, CanRemoveAudio);
            ClearCommand = new AsyncRelayCommand(ClearAsync, CanClear);
            ZoomInCommand = new AsyncRelayCommand(ZoomInAsync, CanZoomIn);
            ZoomOutCommand = new AsyncRelayCommand(ZoomOutAsync, CanZoomOut);
            MoveLeftCommand = new AsyncRelayCommand(MoveLeftAsync, CanMoveLeft);
            MoveRightCommand = new AsyncRelayCommand(MoveRightAsync, CanMoveRight);
            RemoveCommand = new AsyncRelayCommand(RemoveAsync, CanRemove);
            PreviewCommand = new AsyncRelayCommand(PreviewAsync, CanExecute);
            SaveCommand = new AsyncRelayCommand(SaveAsync, CanExecute);
            InitializeComponent();
            UpdateTimeline();
        }

        public override View View => View.ImageSlideshow;
        public ObservableCollection<SlideshowSlide> Slides { get; }
        public ObservableCollection<SlideshowOverlay> Overlays { get; }
        public SlideshowTransition[] Transitions { get; }
        public AsyncRelayCommand AddImagesCommand { get; }
        public AsyncRelayCommand AddColorCommand { get; }
        public AsyncRelayCommand AddOverlayCommand { get; }
        public AsyncRelayCommand EditOverlayCommand { get; }
        public AsyncRelayCommand LoadAudioCommand { get; }
        public AsyncRelayCommand RemoveAudioCommand { get; }
        public AsyncRelayCommand ClearCommand { get; }
        public AsyncRelayCommand ZoomInCommand { get; }
        public AsyncRelayCommand ZoomOutCommand { get; }
        public AsyncRelayCommand MoveLeftCommand { get; }
        public AsyncRelayCommand MoveRightCommand { get; }
        public AsyncRelayCommand RemoveCommand { get; }
        public AsyncRelayCommand PreviewCommand { get; }
        public AsyncRelayCommand SaveCommand { get; }
        public TimeSpan Duration => TimeSpan.FromSeconds(_frameCount / (double)GetFrameRate());
        public bool HasAudio => _sourceAudio != null;

        public SlideshowSlide SelectedSlide
        {
            get { return _selectedSlide; }
            set
            {
                if (!SetProperty(ref _selectedSlide, value))
                    return;

                if (value != null)
                    SelectedOverlay = null;

                NotifyPropertyChanged(nameof(SelectedDuration));
                UpdatePreview();
            }
        }

        public SlideshowOverlay SelectedOverlay
        {
            get { return _selectedOverlay; }
            set
            {
                if (!SetProperty(ref _selectedOverlay, value))
                    return;

                if (value != null)
                    SelectedSlide = null;

                UpdatePreview();
            }
        }

        public double? SelectedDuration
        {
            get { return _selectedSlide?.Duration; }
            set
            {
                if (_selectedSlide == null)
                    return;

                _selectedSlide.Duration = value > 0 ? value : null;
                NotifyPropertyChanged();
                UpdateTimeline();
            }
        }

        public BitmapSource PreviewImage
        {
            get { return _previewImage; }
            set { SetProperty(ref _previewImage, value); }
        }

        public Color PreviewColor
        {
            get { return _previewColor; }
            set { SetProperty(ref _previewColor, value); }
        }

        public SlideshowOverlay[] PreviewOverlays
        {
            get { return _previewOverlays; }
            set { SetProperty(ref _previewOverlays, value); }
        }

        public AudioInputStream SourceAudio
        {
            get { return _sourceAudio; }
            set
            {
                SetProperty(ref _sourceAudio, value);
                NotifyPropertyChanged(nameof(HasAudio));
                IsFitToAudio = value != null;
                UpdateTimeline();
            }
        }

        public float[] AudioLevels
        {
            get { return _audioLevels; }
            set { SetProperty(ref _audioLevels, value); }
        }

        public TimeSpan[] Markers
        {
            get { return _markers; }
            set { SetProperty(ref _markers, value); }
        }

        public double MarkerWidth
        {
            get { return _markerWidth; }
            set { SetProperty(ref _markerWidth, value); }
        }

        public double PixelsPerSecond
        {
            get { return _pixelsPerSecond; }
            set { SetProperty(ref _pixelsPerSecond, value); UpdateTimeline(); }
        }

        public double TimelineWidth
        {
            get { return _timelineWidth; }
            set { SetProperty(ref _timelineWidth, value); }
        }

        public double AudioWidth
        {
            get { return _audioWidth; }
            set { SetProperty(ref _audioWidth, value); }
        }

        public double SlidesWidth
        {
            get { return _slidesWidth; }
            set { SetProperty(ref _slidesWidth, value); }
        }

        public int FrameWidth
        {
            get { return _frameWidth; }
            set { SetProperty(ref _frameWidth, value); }
        }

        public int FrameHeight
        {
            get { return _frameHeight; }
            set { SetProperty(ref _frameHeight, value); }
        }

        public int FrameRate
        {
            get { return _frameRate; }
            set { SetProperty(ref _frameRate, value); UpdateTimeline(); }
        }

        public double TimelineDuration
        {
            get { return _timelineDuration; }
            set { SetProperty(ref _timelineDuration, value); UpdateTimeline(); }
        }

        public double TransitionDuration
        {
            get { return _transitionDuration; }
            set { SetProperty(ref _transitionDuration, value); }
        }

        public bool IsFitToAudio
        {
            get { return _isFitToAudio; }
            set { SetProperty(ref _isFitToAudio, value); UpdateTimeline(); }
        }

        public bool IsCropEnabled
        {
            get { return _isCropEnabled; }
            set { SetProperty(ref _isCropEnabled, value); }
        }

        public bool IsAudioFadeEnabled
        {
            get { return _isAudioFadeEnabled; }
            set { SetProperty(ref _isAudioFadeEnabled, value); }
        }

        public SlideshowTransition Transition
        {
            get { return _transition; }
            set { SetProperty(ref _transition, value); }
        }


        /// <summary>
        /// Renders the slideshow to a temp video and plays it in the media preview dialog, nothing is added to history.
        /// </summary>
        private async Task PreviewAsync()
        {
            var videoFile = await RenderAsync();
            if (videoFile == null)
                return;

            try
            {
                var video = await VideoInputStream.CreateAsync(videoFile);
                await DialogService.GetDialog<MediaPreviewDialog>().ShowDialogAsync(video);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[ImageSlideshow] [Preview] An exception occurred showing the preview, File: {File}", videoFile);
                await DialogService.ShowErrorAsync(AppErrors.UnexpectedErrorTitle, ex.Message);
            }
        }


        /// <summary>
        /// Renders the slideshow and adds it to history, a preview of the same timeline is saved as it is.
        /// </summary>
        private async Task SaveAsync()
        {
            var videoFile = await RenderAsync();
            if (videoFile == null)
                return;

            try
            {
                if (Settings.HistoryItems <= 0)
                {
                    var saveFile = await DialogService.SaveFileAsync(Default.SaveVideo, Default.Video, filter: $"{Default.VideoFiles}|*.mp4", defualtExt: "mp4");
                    if (string.IsNullOrEmpty(saveFile))
                        return;

                    await Task.Run(() => File.Copy(videoFile, saveFile, true));
                    Logger.LogInformation("[ImageSlideshow] [Save] Slideshow saved to file, File: {File}", saveFile);
                    return;
                }

                var video = await VideoInputStream.CreateAsync(videoFile);
                await HistoryService.AddAsync(video, new ComposeHistory { Model = "None", Source = View });
                _renderFile = null;
                _renderState = null;
                Logger.LogInformation("[ImageSlideshow] [Save] Slideshow saved to history, Frames: {Frames}", video.FrameCount);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[ImageSlideshow] [Save] An exception occurred saving the slideshow, File: {File}", videoFile);
                await DialogService.ShowErrorAsync(AppErrors.UnexpectedErrorTitle, ex.Message);
            }
        }


        /// <summary>
        /// Renders the slideshow to a temp video, the audio is added in the same pass.
        /// </summary>
        /// <returns>The video file, null when the render was cancelled or failed.</returns>
        private async Task<string> RenderAsync()
        {
            var timestamp = Stopwatch.GetTimestamp();
            var audioFile = default(string);
            var videoFile = default(string);
            Logger.LogInformation("[ImageSlideshow] [Render] Rendering slideshow, Slides: {Slides}, Overlays: {Overlays}, Transition: {Transition}", Slides.Count, Overlays.Count, _transition);

            try
            {
                IsViewBusy = true;
                CancellationTokenSource = new CancellationTokenSource();
                Progress.Indeterminate($"{AppDefault.RenderingVideo}...");
                UpdateTimeline();

                var cancellationToken = CancellationTokenSource.Token;
                var slides = Slides.ToArray();
                var overlays = Overlays.ToArray();
                var options = CreateOptions();
                var frameCount = _frameCount;
                var renderState = CreateRenderState(options);
                if (renderState == _renderState && File.Exists(_renderFile))
                {
                    Logger.LogInformation("[ImageSlideshow] [Render] Timeline is unchanged, using the last render, File: {File}", _renderFile);
                    return _renderFile;
                }

                FileHelper.DeleteFile(_renderFile);
                _renderFile = null;
                _renderState = null;
                audioFile = await CreateAudioAsync(TimeSpan.FromSeconds(frameCount / (double)options.FrameRate), cancellationToken);

                videoFile = _mediaService.GetTempFile(MediaType.Video);
                var progress = new Progress<int>(frame => OnProgress(frame, frameCount));
                var frames = SlideshowRenderer.RenderAsync(slides, overlays, options, progress, cancellationToken);
                await VideoManager.WriteVideoStreamAsync(videoFile, frames, audioSourceFile: audioFile ?? _sourceAudio?.SourceFile, cancellationToken: cancellationToken);

                _renderFile = videoFile;
                _renderState = renderState;
                Logger.LogInformation("[ImageSlideshow] [Render] Rendering slideshow complete, Frames: {Frames}, Elapsed: {Elapsed:c}", frameCount, Stopwatch.GetElapsedTime(timestamp));
                return videoFile;
            }
            catch (OperationCanceledException)
            {
                Logger.LogInformation("[ImageSlideshow] [Render] Rendering slideshow cancelled, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                return null;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[ImageSlideshow] [Render] An exception occurred rendering slideshow, Elapsed: {Elapsed:c}", Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.UnexpectedErrorTitle, ex.Message);
                return null;
            }
            finally
            {
                FileHelper.DeleteFile(audioFile);
                IsViewBusy = false;
                Progress.Clear();
                CancellationTokenSource?.Dispose();
                CancellationTokenSource = null;
                CommandManager.InvalidateRequerySuggested();
            }
        }


        /// <summary>
        /// Creates a text of everything the render depends on, two timelines with the same text render the same video.
        /// </summary>
        /// <param name="options">The options.</param>
        private string CreateRenderState(SlideshowOptions options)
        {
            var slides = Slides.Select(x => $"{GetFileState(x.FileName)}|{x.Color}|{x.Transition}|{x.Frames}");
            var overlays = Overlays.Select(x => $"{RuntimeHelpers.GetHashCode(x.Image)}|{x.Start}|{x.Duration}");
            return string.Join(";", [options.ToString(), GetFileState(_sourceAudio?.SourceFile), _isAudioFadeEnabled.ToString(), .. slides, "overlays", .. overlays]);
        }


        /// <summary>
        /// Gets the name and last write time of a file.
        /// </summary>
        /// <param name="fileName">The file, or null.</param>
        private static string GetFileState(string fileName)
        {
            return fileName == null ? string.Empty : $"{fileName}@{File.GetLastWriteTimeUtc(fileName).Ticks}";
        }


        /// <summary>
        /// Determines whether the slideshow can be rendered, not while slides are still being added.
        /// </summary>
        private bool CanExecute()
        {
            return Slides.Count > 0 && _loadingSlides == 0 && !IsViewBusy;
        }


        /// <summary>
        /// Creates the render options, the sizes are made even and the transition duration is converted to frames.
        /// </summary>
        private SlideshowOptions CreateOptions()
        {
            var frameRate = GetFrameRate();
            return new SlideshowOptions
            {
                Width = Math.Clamp(_frameWidth, 16, 4096) & ~1,
                Height = Math.Clamp(_frameHeight, 16, 4096) & ~1,
                FrameRate = frameRate,
                TransitionFrames = (int)Math.Round(_transitionDuration * frameRate),
                Transition = _transition,
                IsCropEnabled = _isCropEnabled
            };
        }


        /// <summary>
        /// Gets the frame rate, limited to 1 to 120.
        /// </summary>
        private int GetFrameRate()
        {
            return Math.Clamp(_frameRate, 1, 120);
        }


        /// <summary>
        /// Gets the length of the timeline in seconds, the length of the audio when fit to audio is on, else the length that is set.
        /// </summary>
        private double GetTimelineSeconds()
        {
            if (_isFitToAudio && _sourceAudio != null)
                return _sourceAudio.Duration.TotalSeconds;

            return Math.Max(0.1, _timelineDuration);
        }


        /// <summary>
        /// Updates the frames, start time and width of every slide, then the tracks and time markers of the timeline.
        /// A slide with a duration of its own keeps it, the other slides share what is left of the timeline,
        /// never less than an even share of the timeline (1 second at most) so they stay visible when the set durations leave no room.
        /// A slide ends on the frame nearest to its end time, so the frames add up to the timeline and are not rounded per slide.
        /// </summary>
        private void UpdateTimeline()
        {
            var frameRate = GetFrameRate();
            var timelineSeconds = GetTimelineSeconds();
            var fixedSeconds = Slides.Where(x => x.Duration.HasValue).Sum(x => x.Duration.Value);
            var sharedCount = Slides.Count(x => !x.Duration.HasValue);
            var sharedMinimum = Math.Min(1.0, timelineSeconds / Math.Max(1, Slides.Count));
            var sharedSeconds = sharedCount == 0 ? 0 : Math.Max(sharedMinimum, (timelineSeconds - fixedSeconds) / sharedCount);
            var endSeconds = 0.0;
            var frameCount = 0;
            for (var i = 0; i < Slides.Count; i++)
            {
                var slide = Slides[i];
                endSeconds += slide.Duration ?? sharedSeconds;
                var endFrame = Math.Max(frameCount + 1, (int)Math.Round(endSeconds * frameRate));
                slide.Index = i + 1;
                slide.StartTime = TimeSpan.FromSeconds(frameCount / (double)frameRate);
                slide.Frames = endFrame - frameCount;
                slide.TimelineWidth = slide.Frames / (double)frameRate * _pixelsPerSecond;
                frameCount = endFrame;
            }

            foreach (var overlay in Overlays)
                overlay.Scale = _pixelsPerSecond;

            var slideSeconds = frameCount / (double)frameRate;
            var audioSeconds = _sourceAudio?.Duration.TotalSeconds ?? 0;
            var overlaySeconds = Overlays.Count == 0 ? 0 : Overlays.Max(x => x.End);
            var totalSeconds = Math.Max(Math.Max(slideSeconds, audioSeconds), Math.Max(timelineSeconds, overlaySeconds));
            var markerStep = MarkerSteps.FirstOrDefault(x => x * _pixelsPerSecond >= 70, MarkerSteps[^1]);
            _frameCount = frameCount;
            SlidesWidth = slideSeconds * _pixelsPerSecond;
            AudioWidth = audioSeconds * _pixelsPerSecond;
            TimelineWidth = totalSeconds * _pixelsPerSecond;
            MarkerWidth = markerStep * _pixelsPerSecond;
            Markers = Enumerable.Range(0, (int)Math.Min(2000, Math.Ceiling(totalSeconds / markerStep))).Select(x => TimeSpan.FromSeconds(x * markerStep)).ToArray();
            NotifyPropertyChanged(nameof(Duration));
        }


        /// <summary>
        /// Follows the overlays that are added and removed, the timeline is as long as the last overlay ends.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="NotifyCollectionChangedEventArgs"/> instance containing the event data.</param>
        private void OnOverlaysChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            foreach (var overlay in e.OldItems?.OfType<SlideshowOverlay>() ?? [])
                overlay.PropertyChanged -= OnOverlayChanged;

            foreach (var overlay in e.NewItems?.OfType<SlideshowOverlay>() ?? [])
                overlay.PropertyChanged += OnOverlayChanged;

            UpdateTimeline();
        }


        /// <summary>
        /// Updates the timeline when an overlay is moved or its length changes.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="PropertyChangedEventArgs"/> instance containing the event data.</param>
        private void OnOverlayChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SlideshowOverlay.Start) || e.PropertyName == nameof(SlideshowOverlay.Duration))
                UpdateTimeline();
        }


        /// <summary>
        /// Updates the preview to the start of the selected slide or overlay: the slide on screen then and the overlays over it.
        /// </summary>
        private void UpdatePreview()
        {
            var seconds = _selectedOverlay?.Start ?? _selectedSlide?.StartTime.TotalSeconds ?? 0;
            var slide = _selectedSlide ?? Slides.LastOrDefault(x => x.StartTime.TotalSeconds <= seconds);
            PreviewOverlays = Overlays.Where(x => x == _selectedOverlay || (x.Start <= seconds && x.End > seconds)).ToArray();
            PreviewColor = slide == null || !slide.IsColor ? Colors.Black : slide.Color;
            _previewSlide = slide;
            _ = LoadPreviewAsync(slide);
        }


        /// <summary>
        /// Loads the preview image of a slide, an image that loads after another slide was asked for is dropped.
        /// </summary>
        /// <param name="slide">The slide, null for none.</param>
        private async Task LoadPreviewAsync(SlideshowSlide slide)
        {
            try
            {
                var image = slide == null || slide.IsColor ? null : await LoadBitmapAsync(slide.FileName, 960);
                if (_previewSlide == slide)
                    PreviewImage = image;
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "[ImageSlideshow] [LoadPreview] Failed to load preview, File: {File}", slide.FileName);
            }
        }


        /// <summary>
        /// Creates the audio track with a fade out at the end of the video or of the audio, whichever is first.
        /// </summary>
        /// <param name="duration">The video duration.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The audio file, null when the audio is used as it is or there is none.</returns>
        private async Task<string> CreateAudioAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            if (_sourceAudio == null || !_isAudioFadeEnabled)
                return null;

            var length = _sourceAudio.Duration < duration ? _sourceAudio.Duration : duration;
            var fade = TimeSpan.FromSeconds(Math.Min(2.0, length.TotalSeconds / 2));
            var audioTimeline = new AudioTimeline(duration) { Overlap = fade };
            audioTimeline.Segments.Add(new AudioSegment(_sourceAudio.SourceFile, TimeSpan.Zero, length - fade, TimeSpan.Zero) { IsFirst = true });
            return await AudioManager.CreateAudioTimelineAsync(audioTimeline, cancellationToken);
        }


        /// <summary>
        /// Shows the render progress.
        /// </summary>
        /// <param name="frame">The frames rendered.</param>
        /// <param name="frameCount">The frame count.</param>
        private void OnProgress(int frame, int frameCount)
        {
            if (IsViewBusy)
                Progress.Update(frame, frameCount, $"{Default.Frame} {frame}/{frameCount}");
        }


        /// <summary>
        /// Loads an image file as a frozen bitmap no wider than the width.
        /// </summary>
        /// <param name="fileName">The image file.</param>
        /// <param name="width">The width the image is decoded at.</param>
        private static Task<BitmapSource> LoadBitmapAsync(string fileName, int width)
        {
            return Task.Run(() =>
            {
                var bitmap = ImageService.LoadFromFile(fileName, width);
                if (bitmap.CanFreeze)
                    bitmap.Freeze();
                return bitmap;
            });
        }


        /// <summary>
        /// Adds the images picked in the open file dialog to the end of the image track.
        /// </summary>
        private async Task AddImagesAsync()
        {
            var dialog = new OpenFileDialog
            {
                Title = Default.OpenImage,
                Filter = TensorStack.WPF.Common.ImageFileFilter,
                Multiselect = true
            };
            if (dialog.ShowDialog() == true)
                await AddSlidesAsync(dialog.FileNames, Slides.Count);
        }


        /// <summary>
        /// Adds a slide for every file that is an image, in name order. The slideshow can't be rendered until every file is added.
        /// </summary>
        /// <param name="fileNames">The files.</param>
        /// <param name="index">The place on the image track the first slide is added at.</param>
        private async Task AddSlidesAsync(IEnumerable<string> fileNames, int index)
        {
            _loadingSlides++;
            try
            {
                foreach (var fileName in fileNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        var thumbnail = await LoadBitmapAsync(fileName, 260);
                        Slides.Insert(Math.Clamp(index, 0, Slides.Count), new SlideshowSlide(fileName, thumbnail));
                        index++;
                    }
                    catch (Exception ex)
                    {
                        Logger.LogWarning(ex, "[ImageSlideshow] [AddSlides] File is not an image, File: {File}", fileName);
                    }
                }
            }
            finally
            {
                _loadingSlides--;
                CommandManager.InvalidateRequerySuggested();
            }
        }


        /// <summary>
        /// Adds a black slide after the selected slide, or at the end of the image track, and selects it.
        /// </summary>
        private Task AddColorAsync()
        {
            var index = _selectedSlide == null ? Slides.Count : Slides.IndexOf(_selectedSlide) + 1;
            var slide = new SlideshowSlide(Colors.Black);
            Slides.Insert(index, slide);
            SlideList.SelectedItem = slide;
            return Task.CompletedTask;
        }


        /// <summary>
        /// Opens the overlay editor and adds the overlay it makes over the selected slide, or at the start of the timeline for 4 seconds, and selects it.
        /// </summary>
        private async Task AddOverlayAsync()
        {
            try
            {
                var options = CreateOptions();
                var start = _selectedSlide?.StartTime.TotalSeconds ?? _selectedOverlay?.End ?? 0;
                var backdrop = await CreateBackdropAsync(start);
                var dialog = DialogService.GetDialog<SlideshowOverlayDialog>();
                if (!await dialog.ShowDialogAsync(options.Width, options.Height, null, backdrop, _isCropEnabled) || dialog.Image == null)
                    return;

                var duration = _selectedSlide == null ? 4 : _selectedSlide.Frames / (double)GetFrameRate();
                var overlay = new SlideshowOverlay(dialog.Image, dialog.Layers, start, duration, _pixelsPerSecond);
                Overlays.Add(overlay);
                SelectedOverlay = overlay;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[ImageSlideshow] [AddOverlay] An exception occurred adding an overlay");
                await DialogService.ShowErrorAsync(AppErrors.UnexpectedErrorTitle, ex.Message);
            }
        }


        /// <summary>
        /// Opens the overlay editor with the layers of the selected overlay and replaces its image when it is saved.
        /// </summary>
        private async Task EditOverlayAsync()
        {
            try
            {
                var overlay = _selectedOverlay;
                var options = CreateOptions();
                var backdrop = await CreateBackdropAsync(overlay.Start);
                var dialog = DialogService.GetDialog<SlideshowOverlayDialog>();
                if (!await dialog.ShowDialogAsync(options.Width, options.Height, overlay.Layers, backdrop, _isCropEnabled) || dialog.Image == null)
                    return;

                overlay.Image = dialog.Image;
                overlay.Layers = dialog.Layers;
                UpdatePreview();
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[ImageSlideshow] [EditOverlay] An exception occurred editing an overlay");
                await DialogService.ShowErrorAsync(AppErrors.UnexpectedErrorTitle, ex.Message);
            }
        }


        /// <summary>
        /// Creates the image of the slide that is on screen at a time, shown behind an overlay while it is edited.
        /// </summary>
        /// <param name="seconds">The time in seconds.</param>
        /// <returns>The image, a single pixel for a color slide, null when there is no slide or its file can't be read.</returns>
        private async Task<BitmapSource> CreateBackdropAsync(double seconds)
        {
            var slide = Slides.LastOrDefault(x => x.StartTime.TotalSeconds <= seconds);
            if (slide == null)
                return null;

            if (slide.IsColor)
                return BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { slide.Color.B, slide.Color.G, slide.Color.R, 255 }, 4);

            try
            {
                return await LoadBitmapAsync(slide.FileName, 960);
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "[ImageSlideshow] [CreateBackdrop] Failed to load slide, File: {File}", slide.FileName);
                return null;
            }
        }


        /// <summary>
        /// Determines whether there is a selected overlay to edit.
        /// </summary>
        private bool CanEditOverlay()
        {
            return !IsViewBusy && _selectedOverlay != null;
        }


        /// <summary>
        /// Determines whether the timeline can be changed.
        /// </summary>
        private bool CanEdit()
        {
            return !IsViewBusy;
        }


        /// <summary>
        /// Loads the audio track picked in the open file dialog.
        /// </summary>
        private async Task LoadAudioAsync()
        {
            var fileName = await DialogService.OpenFileAsync(Default.LoadAudio, filter: TensorStack.WPF.Common.AudioFileFilter);
            if (!string.IsNullOrEmpty(fileName))
                await SetAudioAsync(fileName);
        }


        /// <summary>
        /// Sets the audio track, the timeline takes its length.
        /// </summary>
        /// <param name="fileName">The audio or video file.</param>
        private async Task SetAudioAsync(string fileName)
        {
            try
            {
                var audio = await AudioInputStream.CreateAsync(fileName);
                var levels = await AudioManager.LoadLevelsAsync(fileName, 20);
                AudioLevels = CreateAudioLevels(levels);
                SourceAudio = audio;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[ImageSlideshow] [SetAudio] An exception occurred loading audio, File: {File}", fileName);
                await DialogService.ShowErrorAsync(AppErrors.UnexpectedErrorTitle, ex.Message);
            }
            CommandManager.InvalidateRequerySuggested();
        }


        /// <summary>
        /// Creates the levels drawn for the audio track, the peak of each part scaled to the loudest part.
        /// </summary>
        /// <param name="levels">The levels of the audio.</param>
        private static float[] CreateAudioLevels(float[] levels)
        {
            var count = Math.Min(AudioLevelCount, levels.Length);
            var result = new float[count];
            for (var i = 0; i < levels.Length; i++)
            {
                var index = (int)((long)i * count / levels.Length);
                result[index] = Math.Max(result[index], Math.Abs(levels[i]));
            }

            var peak = result.Length == 0 ? 0f : result.Max();
            for (var i = 0; i < result.Length; i++)
                result[i] = peak <= 0f ? 0.05f : Math.Max(0.05f, result[i] / peak);

            return result;
        }


        /// <summary>
        /// Removes the audio track.
        /// </summary>
        private Task RemoveAudioAsync()
        {
            SourceAudio = null;
            AudioLevels = null;
            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the audio track can be removed.
        /// </summary>
        private bool CanRemoveAudio()
        {
            return !IsViewBusy && _sourceAudio != null;
        }


        /// <summary>
        /// Removes every slide and overlay and the audio.
        /// </summary>
        private async Task ClearAsync()
        {
            if (!await DialogService.ShowMessageAsync(AppDefault.ClearTimeline, AppDefault.ClearTimelineMessage, TensorStack.WPF.Dialogs.MessageDialogType.YesNo, TensorStack.WPF.Dialogs.MessageBoxIconType.Question, TensorStack.WPF.Dialogs.MessageBoxStyleType.Info))
                return;

            Overlays.Clear();
            Slides.Clear();
            await RemoveAudioAsync();
        }


        /// <summary>
        /// Determines whether the timeline can be cleared.
        /// </summary>
        private bool CanClear()
        {
            return !IsViewBusy && (Slides.Count > 0 || Overlays.Count > 0 || _sourceAudio != null);
        }


        /// <summary>
        /// Zooms the timeline in, a second takes more room.
        /// </summary>
        private Task ZoomInAsync()
        {
            PixelsPerSecond = Math.Min(MaxPixelsPerSecond, _pixelsPerSecond * 1.5);
            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the timeline can zoom in.
        /// </summary>
        private bool CanZoomIn()
        {
            return _pixelsPerSecond < MaxPixelsPerSecond;
        }


        /// <summary>
        /// Zooms the timeline out, a second takes less room.
        /// </summary>
        private Task ZoomOutAsync()
        {
            PixelsPerSecond = Math.Max(MinPixelsPerSecond, _pixelsPerSecond / 1.5);
            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the timeline can zoom out.
        /// </summary>
        private bool CanZoomOut()
        {
            return _pixelsPerSecond > MinPixelsPerSecond;
        }


        /// <summary>
        /// Moves the selected slide one place earlier.
        /// </summary>
        private Task MoveLeftAsync()
        {
            var index = Slides.IndexOf(_selectedSlide);
            Slides.Move(index, index - 1);
            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the selected slide can move earlier.
        /// </summary>
        private bool CanMoveLeft()
        {
            return !IsViewBusy && Slides.IndexOf(_selectedSlide) > 0;
        }


        /// <summary>
        /// Moves the selected slide one place later.
        /// </summary>
        private Task MoveRightAsync()
        {
            var index = Slides.IndexOf(_selectedSlide);
            Slides.Move(index, index + 1);
            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether the selected slide can move later.
        /// </summary>
        private bool CanMoveRight()
        {
            var index = Slides.IndexOf(_selectedSlide);
            return !IsViewBusy && index >= 0 && index < Slides.Count - 1;
        }


        /// <summary>
        /// Removes the selected overlay, or the selected slides.
        /// </summary>
        private Task RemoveAsync()
        {
            if (_selectedOverlay != null)
            {
                Overlays.Remove(_selectedOverlay);
                return Task.CompletedTask;
            }

            foreach (var slide in SlideList.SelectedItems.Cast<SlideshowSlide>().ToArray())
                Slides.Remove(slide);

            return Task.CompletedTask;
        }


        /// <summary>
        /// Determines whether there is a selected overlay or slide to remove.
        /// </summary>
        private bool CanRemove()
        {
            return !IsViewBusy && (_selectedSlide != null || _selectedOverlay != null);
        }


        /// <summary>
        /// Gets the slide of the timeline element an event came from.
        /// </summary>
        /// <param name="source">The source of the event.</param>
        private static SlideshowSlide GetSlide(object source)
        {
            return (source as FrameworkElement)?.DataContext as SlideshowSlide;
        }


        /// <summary>
        /// Remembers the slide the mouse went down on, it is dragged once the mouse moves.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="MouseButtonEventArgs"/> instance containing the event data.</param>
        private void OnSlidesMouseDown(object sender, MouseButtonEventArgs e)
        {
            _dragStart = e.GetPosition(SlideList);
            _dragSlide = GetSlide(e.OriginalSource);
        }


        /// <summary>
        /// Starts dragging a slide to another place on the image track.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="MouseEventArgs"/> instance containing the event data.</param>
        private void OnSlidesMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragSlide == null || IsViewBusy || e.LeftButton != MouseButtonState.Pressed)
                return;

            var position = e.GetPosition(SlideList);
            if (Math.Abs(position.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(position.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            var slide = _dragSlide;
            _dragSlide = null;
            DragDrop.DoDragDrop(SlideList, new DataObject(typeof(SlideshowSlide), slide), DragDropEffects.Move);
        }


        /// <summary>
        /// Moves a dragged slide to the slide it is dropped on, or adds dropped image files there.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        private async void OnSlidesDrop(object sender, DragEventArgs e)
        {
            if (IsViewBusy)
                return;

            e.Handled = true;
            var target = GetSlide(e.OriginalSource);
            if (e.Data.GetData(typeof(SlideshowSlide)) is SlideshowSlide slide)
            {
                if (target != null && target != slide)
                    Slides.Move(Slides.IndexOf(slide), Slides.IndexOf(target));

                SlideList.SelectedItem = slide;
                return;
            }

            if (e.Data.GetData(DataFormats.FileDrop) is string[] fileNames)
                await AddSlidesAsync(fileNames, target == null ? Slides.Count : Slides.IndexOf(target));
        }


        /// <summary>
        /// Remembers the overlay the mouse went down on, it moves along the overlay track with the mouse.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="MouseButtonEventArgs"/> instance containing the event data.</param>
        private void OnOverlaysMouseDown(object sender, MouseButtonEventArgs e)
        {
            _dragOverlay = (e.OriginalSource as FrameworkElement)?.DataContext as SlideshowOverlay;
            _dragStart = e.GetPosition(OverlayList);
            _dragOverlayStart = _dragOverlay?.Start ?? 0;
        }


        /// <summary>
        /// Moves the overlay under the mouse to a new start, it stays on the part of the timeline that has slides.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="MouseEventArgs"/> instance containing the event data.</param>
        private void OnOverlaysMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragOverlay == null || IsViewBusy || e.LeftButton != MouseButtonState.Pressed)
                return;

            var distance = e.GetPosition(OverlayList).X - _dragStart.X;
            if (!OverlayList.IsMouseCaptured && Math.Abs(distance) < SystemParameters.MinimumHorizontalDragDistance)
                return;

            OverlayList.CaptureMouse();
            var lastStart = Math.Max(0, Duration.TotalSeconds - 0.1);
            _dragOverlay.Start = Math.Clamp(Math.Round(_dragOverlayStart + distance / _pixelsPerSecond, 2), 0, lastStart);
        }


        /// <summary>
        /// Ends moving an overlay.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="MouseButtonEventArgs"/> instance containing the event data.</param>
        private void OnOverlaysMouseUp(object sender, MouseButtonEventArgs e)
        {
            _dragOverlay = null;
            OverlayList.ReleaseMouseCapture();
            UpdatePreview();
        }


        /// <summary>
        /// Opens the overlay editor for the overlay that is double clicked, a double click on the empty track does nothing.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="MouseButtonEventArgs"/> instance containing the event data.</param>
        private async void OnOverlaysMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is SlideshowOverlay && CanEditOverlay())
                await EditOverlayAsync();
        }


        /// <summary>
        /// Removes the selected overlay or slides when Delete is pressed on the timeline.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="KeyEventArgs"/> instance containing the event data.</param>
        private async void OnTimelineKeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Delete && CanRemove())
                await RemoveAsync();
        }


        /// <summary>
        /// Scrolls the timeline sideways with the mouse wheel.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="MouseWheelEventArgs"/> instance containing the event data.</param>
        private void OnTimelineMouseWheel(object sender, MouseWheelEventArgs e)
        {
            TimelineViewer.ScrollToHorizontalOffset(TimelineViewer.HorizontalOffset - e.Delta);
            e.Handled = true;
        }


        /// <summary>
        /// Sets a dropped audio or video file as the audio track.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="DragEventArgs"/> instance containing the event data.</param>
        private async void OnAudioDrop(object sender, DragEventArgs e)
        {
            if (IsViewBusy || e.Data.GetData(DataFormats.FileDrop) is not string[] fileNames || fileNames.Length == 0)
                return;

            e.Handled = true;
            await SetAudioAsync(fileNames[0]);
        }
    }
}
