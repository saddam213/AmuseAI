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
    /// Runs the llama.cpp hosts
    /// </summary>
    public sealed class LlamaCppService : ILlamaCppService
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="LlamaCppService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="environmentService">The environment service.</param>
        /// <param name="toolService">The tool service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="logger">The logger.</param>
        public LlamaCppService(Settings settings, IEnvironmentService environmentService, IToolService toolService, IMediaService mediaService, ILogger<LlamaCppService> logger)
        {
            Generate = new BackendHost(ModelOwnerType.Language, BackendType.LlamaCpp, ServerType.LlamaCpp, settings, environmentService, toolService, mediaService, null, logger);
            Assistant = new BackendHost(ModelOwnerType.Assistant, BackendType.LlamaCpp, ServerType.LlamaCpp, settings, environmentService, toolService, mediaService, null, logger);
            Hosts = [Generate, Assistant];
        }

        public BackendHost Generate { get; }
        public BackendHost Assistant { get; }
        public IReadOnlyList<BackendHost> Hosts { get; }


        /// <summary>
        /// Gets the host the models of a view run in.
        /// </summary>
        /// <param name="view">The view.</param>
        public BackendHost GetHost(View view)
        {
            return Generate;
        }


        /// <summary>
        /// Kills every host process, the app is closing.
        /// </summary>
        public Task StopAsync()
        {
            return Task.WhenAll(Hosts.Select(x => x.StopAsync()));
        }
    }


    public interface ILlamaCppService
    {
        BackendHost Generate { get; }
        BackendHost Assistant { get; }
        IReadOnlyList<BackendHost> Hosts { get; }
        BackendHost GetHost(View view);
        Task StopAsync();
    }
}
