using Amuse.App.Common;
using Amuse.App.Dialogs;
using Amuse.App.Services;
using Amuse.Common;
using Amuse.Common.Config;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.WPF.Services;

namespace Amuse.App.Runtime
{
    /// <summary>
    /// Backend client for the Vision.cpp host (extractors and frame interpolation).
    /// </summary>
    public sealed class VisionCppClient : BackendClient
    {
        private readonly IEnvironmentService _environmentService;
        private readonly ServerType _serverType;

        /// <summary>
        /// Initializes a new instance of the <see cref="VisionCppClient"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="toolService">The tool service.</param>
        /// <param name="mediaService">The media service.</param>
        /// <param name="environmentService">The environment service.</param>
        /// <param name="logger">The logger.</param>
        /// <param name="serverType">The Vision.cpp server to connect to.</param>
        public VisionCppClient(Settings settings, IToolService toolService, IMediaService mediaService, IEnvironmentService environmentService, ILogger logger, ServerType serverType)
            : base(settings, toolService, mediaService, logger)
        {
            _environmentService = environmentService;
            _serverType = serverType;
            StopHostOnException = true;
        }


        /// <summary>
        /// Creates the pipeline client.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected override async Task<PipelineClient> CreatePipelineClientAsync(CancellationToken cancellationToken = default)
        {
            var environment = await InitializeEnvironmentAsync() ?? throw new OperationCanceledException();
            var createOptions = _environmentService.CreatePipelineOptions(environment);
            var clientConfig = new ClientConfig
            {
                ServerPath = App.DirectoryServer,
                ServerType = _serverType,
                IsDebugMode = Settings.IsServerDebugEnabled,
                ServerVariables = createOptions.Variables
            };
            return await CreatePipelineClientAsync(clientConfig, createOptions, cancellationToken);
        }


        /// <summary>
        /// Initializes the Vision.cpp environment, installing it if required.
        /// </summary>
        /// <returns>The environment, null if the install was cancelled.</returns>
        private async Task<EnvironmentModel> InitializeEnvironmentAsync()
        {
            var environment = _environmentService.GetEnvironment(Pipeline.Device, BackendType.VisionCpp, Pipeline.ExtractModel.Pipeline);
            if ((environment.Status == BackendStatus.Create || environment.Status == BackendStatus.Load) && _environmentService.Exists(environment))
                return environment;

            var environmentDialog = DialogService.GetDialog<EnvironmentDialog>();
            if (environment.Status == BackendStatus.Update)
            {
                if (await environmentDialog.UpdateAsync(environment, Pipeline))
                    return environment;
            }
            else
            {
                if (await environmentDialog.CreateAsync(environment, true, Pipeline))
                    return environmentDialog.Environment;
            }
            return null;
        }
    }
}
