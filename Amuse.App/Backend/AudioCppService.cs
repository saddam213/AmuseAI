using Amuse.App.Common;
using Amuse.App.Services;
using Amuse.App.Views;
using Amuse.Common;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TensorStack.Common;

namespace Amuse.App.Runtime
{
    /// <summary>
    /// Runs the audio.cpp hosts
    /// </summary>
    public sealed class AudioCppService : IAudioCppService
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AudioCppService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="environmentService">The environment service.</param>
        /// <param name="toolService">The tool service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="logger">The logger.</param>
        public AudioCppService(Settings settings, IEnvironmentService environmentService, IToolService toolService, IMediaService mediaService, ILogger<AudioCppService> logger)
        {
            Speech = new BackendHost(ModelOwnerType.Speech, BackendType.AudioCpp, ServerType.AudioCpp, settings, environmentService, toolService, mediaService, null, logger);
            Transcribe = new BackendHost(ModelOwnerType.Transcribe, BackendType.AudioCpp, ServerType.AudioCpp, settings, environmentService, toolService, mediaService, null, logger);
            Generate = new BackendHost(ModelOwnerType.Audio, BackendType.AudioCpp, ServerType.AudioCpp, settings, environmentService, toolService, mediaService, null, logger);
            Hosts = [Speech, Transcribe, Generate];
        }

        public BackendHost Speech { get; }
        public BackendHost Transcribe { get; }
        public BackendHost Generate { get; }
        public IReadOnlyList<BackendHost> Hosts { get; }


        /// <summary>
        /// Gets the host the models of a view run in.
        /// </summary>
        /// <param name="view">The view.</param>
        public BackendHost GetHost(View view)
        {
            return view switch
            {
                View.AudioToText => Transcribe,
                View.TextToMusic or View.AudioToMusic => Generate,
                _ => Speech
            };
        }


        /// <summary>
        /// Kills every host process, the app is closing.
        /// </summary>
        public Task StopAsync()
        {
            return Task.WhenAll(Hosts.Select(x => x.StopAsync()));
        }
    }


    public interface IAudioCppService
    {
        BackendHost Speech { get; }
        BackendHost Transcribe { get; }
        BackendHost Generate { get; }
        IReadOnlyList<BackendHost> Hosts { get; }
        BackendHost GetHost(View view);
        Task StopAsync();
    }
}
