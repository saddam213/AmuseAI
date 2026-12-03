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
    /// Runs the StableDiffusion.cpp hosts
    /// </summary>
    public sealed class StableDiffusionCppService : IStableDiffusionCppService
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="StableDiffusionCppService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="environmentService">The environment service.</param>
        /// <param name="toolService">The tool service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="previewService">The preview service.</param>
        /// <param name="logger">The logger.</param>
        public StableDiffusionCppService(Settings settings, IEnvironmentService environmentService, IToolService toolService, IMediaService mediaService, IPreviewService previewService, ILogger<StableDiffusionCppService> logger)
        {
            Generate = new BackendHost(ModelOwnerType.Diffusion, BackendType.StableDiffusionCpp, ServerType.StableDiffusionCpp, settings, environmentService, toolService, mediaService, previewService, logger);
            Upscale = new BackendHost(ModelOwnerType.Upscale, BackendType.StableDiffusionCpp, ServerType.StableDiffusionCpp, settings, environmentService, toolService, mediaService, null, logger);
            Hosts = [Generate, Upscale];
        }

        public BackendHost Generate { get; }
        public BackendHost Upscale { get; }
        public IReadOnlyList<BackendHost> Hosts { get; }


        /// <summary>
        /// Gets the host the models of a view run in.
        /// </summary>
        /// <param name="view">The view.</param>
        public BackendHost GetHost(View view)
        {
            return view switch
            {
                View.ImageUpscale or View.VideoUpscale => Upscale,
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


    public interface IStableDiffusionCppService
    {
        BackendHost Generate { get; }
        BackendHost Upscale { get; }
        IReadOnlyList<BackendHost> Hosts { get; }
        BackendHost GetHost(View view);
        Task StopAsync();
    }
}
