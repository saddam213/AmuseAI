using Amuse.App.Common;
using Amuse.App.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Amuse.App.Services
{
    /// <summary>
    /// Service for tracking and estimating model/pipeline memory
    /// </summary>
    public sealed class MemoryService : IMemoryService
    {
        private readonly IStableDiffusionCppService _stableDiffusionCppService;
        private readonly IAudioCppService _audioCppService;
        private readonly ILlamaCppService _llamaCppService;
        private readonly IVisionCppService _visionCppService;

        /// <summary>
        /// Initializes a new instance of the <see cref="MemoryService"/> class.
        /// </summary>
        /// <param name="stableDiffusionCppService">The StableDiffusion.cpp service.</param>
        /// <param name="audioCppService">The audio.cpp service.</param>
        /// <param name="llamaCppService">The llama.cpp service.</param>
        /// <param name="visionCppService">The Vision.cpp service.</param>
        public MemoryService(IStableDiffusionCppService stableDiffusionCppService, IAudioCppService audioCppService, ILlamaCppService llamaCppService, IVisionCppService visionCppService)
        {
            _stableDiffusionCppService = stableDiffusionCppService;
            _audioCppService = audioCppService;
            _llamaCppService = llamaCppService;
            _visionCppService = visionCppService;
        }


        /// <summary>
        /// Gets the memory used on a device by the models loaded or loading in the hosts, in GB.
        /// </summary>
        /// <param name="device">The device.</param>
        /// <param name="excludeHost">A host to leave out, e.g. the host a model is about to load into.</param>
        public float GetLoadedMemory(DeviceModel device, BackendHost excludeHost = null)
        {
            return GetHosts()
                .Where(x => x != excludeHost && (x.IsLoaded || x.IsLoading) && x.Pipeline?.Device == device)
                .Sum(x => GetPipelineMemory(x.Pipeline));
        }


        /// <summary>
        /// Gets the memory of the model a pipeline loads, in GB, its generate model, or its upscaler or extractor when it has no generate model.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        public float GetPipelineMemory(PipelineModel pipeline)
        {
            if (pipeline is null)
                return 0;

            if (pipeline.GenerateModel is not null)
                return pipeline.GenerateModel.GetMemorySize(pipeline.CheckpointType);

            if (pipeline.UpscaleModel is not null)
                return pipeline.UpscaleModel.MemorySize;

            return pipeline.ExtractModel?.MemorySize ?? 0;
        }


        /// <summary>
        /// Gets the memory left on a device by the models loaded or loading in the hosts, in whole GB.
        /// </summary>
        /// <param name="device">The device.</param>
        /// <param name="excludeHost">A host to leave out, e.g. the host a model is about to load into.</param>
        public int GetAvailableMemory(DeviceModel device, BackendHost excludeHost = null)
        {
            return Math.Max(0, device.MemoryGB - (int)Math.Ceiling(GetLoadedMemory(device, excludeHost)));
        }


        /// <summary>
        /// Resolves the Auto memory mode of a model that loads into a host, from the memory the other hosts leave on the device.
        /// </summary>
        /// <param name="memorySize">The memory size of the model, in GB.</param>
        /// <param name="device">The device.</param>
        /// <param name="host">The host the model loads into, the model it replaces is left out.</param>
        public MemoryMode ResolveMemoryMode(float memorySize, DeviceModel device, BackendHost host)
        {
            return Extensions.ResolveMemoryMode(memorySize, GetAvailableMemory(device, host));
        }


        /// <summary>
        /// Gets the hosts of every backend service.
        /// </summary>
        private IEnumerable<BackendHost> GetHosts()
        {
            return _stableDiffusionCppService.Hosts
                .Concat(_audioCppService.Hosts)
                .Concat(_llamaCppService.Hosts)
                .Concat(_visionCppService.Hosts);
        }
    }


    public interface IMemoryService
    {
        float GetLoadedMemory(DeviceModel device, BackendHost excludeHost = null);
        float GetPipelineMemory(PipelineModel pipeline);
        int GetAvailableMemory(DeviceModel device, BackendHost excludeHost = null);
        MemoryMode ResolveMemoryMode(float memorySize, DeviceModel device, BackendHost host);
    }
}
