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
    /// Runs the FastFlowLM hosts, language, speech recognition, image, music and video models on the NPU
    /// </summary>
    public sealed class FastFlowLMService : IFastFlowLMService
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="FastFlowLMService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="environmentService">The environment service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="previewService">The preview service.</param>
        /// <param name="logger">The logger.</param>
        public FastFlowLMService(Settings settings, IEnvironmentService environmentService, IMediaService mediaService, IPreviewService previewService, ILogger<FastFlowLMService> logger)
        {
            Generate = new BackendHost(ModelOwnerType.Language, BackendType.FastFlowLM, ServerType.FastFlowLM, settings, environmentService, mediaService, null, logger);
            Transcribe = new BackendHost(ModelOwnerType.Transcribe, BackendType.FastFlowLM, ServerType.FastFlowLM, settings, environmentService, mediaService, null, logger);
            Image = new BackendHost(ModelOwnerType.Diffusion, BackendType.FastFlowLM, ServerType.FastFlowLM, settings, environmentService, mediaService, previewService, logger);
            Audio = new BackendHost(ModelOwnerType.Audio, BackendType.FastFlowLM, ServerType.FastFlowLM, settings, environmentService, mediaService, null, logger);
            Hosts = [Generate, Transcribe, Image, Audio];
        }

        public BackendHost Generate { get; }
        public BackendHost Transcribe { get; }
        public BackendHost Image { get; }
        public BackendHost Audio { get; }
        public IReadOnlyList<BackendHost> Hosts { get; }
        public BackendType Backend => BackendType.FastFlowLM;


        /// <summary>
        /// Gets the host the models of a view run in.
        /// </summary>
        /// <param name="view">The view.</param>
        public BackendHost GetHost(View view)
        {
            return view switch
            {
                View.AudioToText => Transcribe,
                View.TextToImage or View.ImageToImage or View.ImageEdit or View.ImageInpaint or View.PaintToImage or View.ImageOutpaint or View.TextToVideo => Image,
                View.TextToMusic => Audio,
                _ => Generate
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


    public interface IFastFlowLMService : IBackendService
    {
        BackendHost Generate { get; }
        BackendHost Transcribe { get; }
        BackendHost Image { get; }
        BackendHost Audio { get; }
    }
}
