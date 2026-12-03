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
    /// Runs the Vision.cpp hosts
    /// </summary>
    public sealed class VisionCppService : IVisionCppService
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="VisionCppService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="environmentService">The environment service.</param>
        /// <param name="toolService">The tool service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="logger">The logger.</param>
        public VisionCppService(Settings settings, IEnvironmentService environmentService, IToolService toolService, IMediaService mediaService, ILogger<VisionCppService> logger)
        {
            Extract = new BackendHost(ModelOwnerType.Extract, BackendType.VisionCpp, ServerType.VisionCpp, settings, environmentService, toolService, mediaService, null, logger);
            Interpolate = new BackendHost(ModelOwnerType.Interpolate, BackendType.VisionCpp, ServerType.VisionCpp, settings, environmentService, toolService, mediaService, null, logger);
            Hosts = [Extract, Interpolate];
        }

        public BackendHost Extract { get; }
        public BackendHost Interpolate { get; }
        public IReadOnlyList<BackendHost> Hosts { get; }


        /// <summary>
        /// Gets the host the models of a view run in.
        /// </summary>
        /// <param name="view">The view.</param>
        public BackendHost GetHost(View view)
        {
            return view switch
            {
                View.VideoInterpolate => Interpolate,
                _ => Extract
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


    public interface IVisionCppService
    {
        BackendHost Extract { get; }
        BackendHost Interpolate { get; }
        IReadOnlyList<BackendHost> Hosts { get; }
        BackendHost GetHost(View view);
        Task StopAsync();
    }
}
