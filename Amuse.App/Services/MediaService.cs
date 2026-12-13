using Amuse.App.Resources;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Common.Common;
using TensorStack.Common.Video;
using TensorStack.Media.Video;
using TensorStack.WPF.Dialogs;
using TensorStack.WPF.Services;

namespace Amuse.App.Services
{
    /// <summary>
    /// App media helpers, video and audio processing is in TensorStack.Media (VideoInputStream, AudioManager, VideoManager).
    /// </summary>
    public sealed class MediaService : IMediaService
    {
        private const string OptionalFeaturesUri = "ms-settings:optionalfeatures";
        private readonly Settings _settings;
        private readonly ILogger<MediaService> _logger;
        private bool _isMediaPlayerMissingShown;

        /// <summary>
        /// Initializes a new instance of the <see cref="MediaService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="logger">The logger.</param>
        public MediaService(Settings settings, ILogger<MediaService> logger)
        {
            _settings = settings;
            _logger = logger;
        }


        /// <summary>
        /// Gets a new temporary filename for the media type.
        /// </summary>
        /// <param name="mediaType">The media type.</param>
        public string GetTempFile(MediaType mediaType)
        {
            var extension = mediaType.GetExtension();
            return FileHelper.RandomFileName(_settings.DirectoryTemp, extension);
        }


        /// <summary>
        /// Get video information
        /// </summary>
        /// <param name="filename">The filename.</param>
        public async Task<VideoInfo> GetVideoInfoAsync(string filename)
        {
            return await VideoManager.LoadVideoInfoAsync(filename);
        }


        /// <summary>
        /// Tells the user, once per session, that media can't play without Windows Media Player and how to install it.
        /// </summary>
        public async Task ShowMediaPlayerMissingAsync()
        {
            if (_isMediaPlayerMissingShown)
                return;

            _isMediaPlayerMissingShown = true;
            _logger.LogWarning("[MediaService] [MediaPlayer] Windows Media Player is not installed, video and audio can't be played");
            if (!await DialogService.ShowMessageAsync(AppErrors.MediaPlayerMissingTitle, AppErrors.MediaPlayerMissing, MessageDialogType.YesNo, MessageBoxIconType.Warning, MessageBoxStyleType.Warning))
                return;

            try
            {
                Process.Start(new ProcessStartInfo(OptionalFeaturesUri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[MediaService] [MediaPlayer] Failed to open Optional features");
                await DialogService.ShowErrorAsync(AppErrors.MediaPlayerMissingTitle, ex.Message);
            }
        }
    }


    public interface IMediaService : IVideoService
    {
        string GetTempFile(MediaType mediaType);
        Task ShowMediaPlayerMissingAsync();
    }
}
