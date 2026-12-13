using Amuse.App.Common;
using Amuse.App.Dialogs;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.App.Views;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.WPF.Dialogs;
using TensorStack.WPF.Services;

namespace Amuse.App.Services
{
    /// <summary>
    /// The one source of truth for which pipeline owns each loaded model. A pipeline asks for access before its models load, and is asked what
    /// to do with every model another pipeline has loaded, whether it stays loaded next to it or is replaced by it.
    /// </summary>
    public sealed class ModelAccessService : IModelAccessService
    {
        private readonly ILogger _logger;
        private readonly IStableDiffusionCppService _stableDiffusionCppService;
        private readonly IAudioCppService _audioCppService;
        private readonly ILlamaCppService _llamaCppService;
        private readonly IVisionCppService _visionCppService;
        private readonly IReadOnlyList<IBackendService> _backendServices;
        private readonly IUpscaleService _upscaleService;
        private readonly IExtractService _extractService;
        private readonly IMemoryService _memoryService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ModelAccessService"/> class.
        /// </summary>
        /// <param name="stableDiffusionCppService">The StableDiffusion.cpp service.</param>
        /// <param name="audioCppService">The audio.cpp service.</param>
        /// <param name="llamaCppService">The llama.cpp service.</param>
        /// <param name="visionCppService">The Vision.cpp service.</param>
        /// <param name="backendServices">The backend services, a host is found by the backend of its model.</param>
        /// <param name="upscaleService">The upscale service.</param>
        /// <param name="extractService">The extract service.</param>
        /// <param name="memoryService">The memory service, the loaded models list shows the memory the new model needs.</param>
        /// <param name="logger">The logger.</param>
        public ModelAccessService(IStableDiffusionCppService stableDiffusionCppService, IAudioCppService audioCppService, ILlamaCppService llamaCppService, IVisionCppService visionCppService, IEnumerable<IBackendService> backendServices, IUpscaleService upscaleService, IExtractService extractService, IMemoryService memoryService, ILogger<ModelAccessService> logger)
        {
            _logger = logger;
            _stableDiffusionCppService = stableDiffusionCppService;
            _audioCppService = audioCppService;
            _llamaCppService = llamaCppService;
            _visionCppService = visionCppService;
            _backendServices = [.. backendServices];
            _upscaleService = upscaleService;
            _extractService = extractService;
            _memoryService = memoryService;
        }


        /// <summary>
        /// Requests access to load the models of the pipeline, asking what to do with each model another pipeline has loaded.
        /// </summary>
        /// <param name="pipeline">The pipeline to load.</param>
        /// <returns><c>true</c> when the pipeline can be loaded, <c>false</c> when the load was canceled.</returns>
        public async Task<bool> RequestAccessAsync(PipelineModel pipeline)
        {
            var owner = GetOwner(pipeline);
            if (owner == ModelOwnerType.None || !IsLoadRequired(pipeline, owner))
                return true;

            return await ResolveOwnersAsync(pipeline, owner);
        }


        /// <summary>
        /// Requests the release of a model before its files change, e.g. it is deleted or another checkpoint set is downloaded,
        /// asking to unload every loaded pipeline that uses it.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <returns><c>true</c> when no loaded pipeline uses the model, <c>false</c> when the user canceled.</returns>
        public async Task<bool> RequestModelReleaseAsync(IDownloadModel model)
        {
            if (model is null)
                return true;

            return await ReleaseAsync(AppDefault.ModelReleaseMessage, x => x.IsUsing(model));
        }


        /// <summary>
        /// Requests the release of every pipeline that runs from the environment before it is installed, updated or deleted.
        /// </summary>
        /// <param name="environment">The environment.</param>
        /// <param name="loadingPipeline">The pipeline that is loading and needs the environment, the models its view has loaded are unloaded without asking and the view reloads them.</param>
        /// <returns><c>true</c> when no loaded pipeline runs on the environment's backend, <c>false</c> when the user canceled.</returns>
        public async Task<bool> RequestEnvironmentReleaseAsync(EnvironmentModel environment, PipelineModel loadingPipeline = null)
        {
            if (environment is null)
                return true;

            return await ReleaseAsync(AppDefault.EnvironmentReleaseMessage, x => x.Backends.Contains(environment.Backend), loadingPipeline);
        }


        /// <summary>
        /// Requests the release of every loaded pipeline, e.g. before the model folder moves.
        /// </summary>
        /// <returns><c>true</c> when nothing is loaded, <c>false</c> when the user canceled.</returns>
        public async Task<bool> RequestReleaseAllAsync()
        {
            return await ReleaseAsync(AppDefault.FolderReleaseMessage, x => true);
        }


        /// <summary>
        /// Gets the views that have a pipeline loaded or loading.
        /// </summary>
        public IReadOnlyList<View> GetLoadedViews()
        {
            return GetLoadedPipelines()
                .Where(x => x.ViewType.HasValue)
                .Select(x => x.ViewType.Value)
                .Distinct()
                .ToList();
        }


        /// <summary>
        /// Asks what to do with the models of every other kind of pipeline before the pipeline loads, a busy one cancels the load.
        /// The upscaler or extractor a view loaded is kept without asking when the pipeline uses the same one.
        /// The loaded pipelines are asked about as a list, a single one too, after the pipeline of its own kind that it replaces.
        /// </summary>
        /// <param name="pipeline">The pipeline to load.</param>
        /// <param name="owner">The kind of the pipeline.</param>
        private async Task<bool> ResolveOwnersAsync(PipelineModel pipeline, ModelOwnerType owner)
        {
            var allPipelines = GetLoadedPipelines();
            var loadedPipelines = allPipelines
                .Where(x => x.Owner != owner && !IsLoadedModelKept(x.Owner, pipeline))
                .ToList();
            if (loadedPipelines.Count == 0)
                return true;

            if (loadedPipelines.Any(x => x.IsBusy))
                return await ShowBusyAsync();

            var replacedPipeline = allPipelines.FirstOrDefault(x => x.Owner == owner && IsReplaced(x, pipeline));
            return await ResolveListAsync(loadedPipelines, replacedPipeline, pipeline, owner);
        }


        /// <summary>
        /// Determines whether loading the pipeline replaces the loaded pipeline of its own kind, rather than keeping or reloading its model.
        /// </summary>
        /// <param name="loadedPipeline">The loaded pipeline of the same kind.</param>
        /// <param name="pipeline">The pipeline to load.</param>
        private bool IsReplaced(LoadedPipeline loadedPipeline, PipelineModel pipeline)
        {
            if (IsLoadedModelKept(loadedPipeline.Owner, pipeline))
                return false;

            var host = GetHost(pipeline);
            return host?.Pipeline is null || host.Pipeline.IsLoadRequired(pipeline);
        }


        /// <summary>
        /// Determines whether a loaded pipeline is kept, a shared upscaler or extractor, or object select.
        /// </summary>
        /// <param name="loadedOwner">The kind of the loaded pipeline.</param>
        /// <param name="pipeline">The pipeline to load.</param>
        private bool IsLoadedModelKept(ModelOwnerType loadedOwner, PipelineModel pipeline)
        {
            return loadedOwner == ModelOwnerType.Segment
                || (loadedOwner == ModelOwnerType.Upscale && IsUpscaleModelLoaded(pipeline))
                || (loadedOwner == ModelOwnerType.Extract && IsExtractModelLoaded(pipeline));
        }


        /// <summary>
        /// Gets the note on a loaded pipeline in the list of loaded pipelines, saying what loading the pipeline replaces of it.
        /// </summary>
        /// <param name="loadedOwner">The kind of the loaded pipeline.</param>
        /// <param name="pipeline">The pipeline to load.</param>
        /// <param name="owner">The kind of the pipeline to load.</param>
        /// <returns>The note, <c>null</c> when nothing of it is replaced.</returns>
        private string GetLoadedNote(ModelOwnerType loadedOwner, PipelineModel pipeline, ModelOwnerType owner)
        {
            switch (loadedOwner)
            {
                case ModelOwnerType.Diffusion when owner == ModelOwnerType.Upscale && GetUpscaleOwner() == ModelOwnerType.Diffusion:
                case ModelOwnerType.Diffusion when owner == ModelOwnerType.Extract && GetExtractOwner() == ModelOwnerType.Diffusion:
                    return AppDefault.ModelPipelineReplaceNote;
                case ModelOwnerType.Upscale when pipeline.UpscaleModel is not null:
                case ModelOwnerType.Extract when pipeline.ExtractModel is not null && owner != ModelOwnerType.Interpolate:
                    return AppDefault.ModelViewReplaceNote;
                default:
                    return null;
            }
        }


        /// <summary>
        /// Asks to unload the loaded pipelines that match, a loaded model cannot stay loaded while its files or environment change.
        /// </summary>
        /// <param name="messageFormat">The message format, the names of the loaded pipelines are its argument.</param>
        /// <param name="predicate">Selects the loaded pipelines that must be unloaded.</param>
        /// <param name="loadingPipeline">The pipeline that is loading, the loaded pipeline of its view is unloaded without asking and is not busy.</param>
        /// <returns><c>true</c> when no loaded pipeline matches or all were unloaded.</returns>
        private async Task<bool> ReleaseAsync(string messageFormat, Func<LoadedPipeline, bool> predicate, PipelineModel loadingPipeline = null)
        {
            var loadedPipelines = GetLoadedPipelines().Where(predicate).ToList();
            if (loadedPipelines.Count == 0)
                return true;

            var ownPipelines = loadedPipelines.Where(x => loadingPipeline is not null && x.ViewType == loadingPipeline.ViewType).ToList();
            var otherPipelines = loadedPipelines.Except(ownPipelines).ToList();
            if (otherPipelines.Any(x => x.IsBusy))
                return await ShowBusyAsync();

            var names = string.Join("', '", loadedPipelines.Select(x => x.Name));
            if (otherPipelines.Count > 0)
            {
                var otherNames = string.Join("', '", otherPipelines.Select(x => x.Name));
                if (!await DialogService.ShowMessageAsync(AppDefault.ModelLoadedTitle, string.Format(messageFormat, otherNames), MessageDialogType.YesNo, MessageBoxIconType.Question, MessageBoxStyleType.Info))
                {
                    _logger.LogInformation("[ModelAccess] [Release] Unload declined for {Names}", otherNames);
                    return false;
                }
            }

            var timestamp = Stopwatch.GetTimestamp();
            try
            {
                foreach (var loadedPipeline in loadedPipelines)
                    await loadedPipeline.UnloadAsync();

                _logger.LogInformation("[ModelAccess] [Release] Unloaded {Names}, Own: {OwnCount}, Elapsed: {Elapsed:c}", names, ownPipelines.Count, Stopwatch.GetElapsedTime(timestamp));
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ModelAccess] [Release] An exception occurred unloading {Names}, Elapsed: {Elapsed:c}", names, Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.UnloadPipelineTitle, ex.Message);
                return false;
            }
        }


        /// <summary>
        /// Gets every loaded pipeline with the models, components and backends it uses, in the order they are asked about.
        /// A pipeline that is loading is busy, its unload leaves the models that are still loading to the load that owns them.
        /// </summary>
        private List<LoadedPipeline> GetLoadedPipelines()
        {
            var loadedPipelines = new List<LoadedPipeline>();
            var upscaleOwner = GetUpscaleOwner();
            var extractOwner = GetExtractOwner();
            var isUpscaleOwned = upscaleOwner == ModelOwnerType.Diffusion;
            var isExtractOwned = extractOwner == ModelOwnerType.Diffusion;
            var diffusionHost = _stableDiffusionCppService.Generate;
            var isGenerateActive = diffusionHost.IsLoaded || diffusionHost.IsLoading;
            if (isGenerateActive || isUpscaleOwned || isExtractOwned)
            {
                var pipeline = GetDiffusionPipeline(isUpscaleOwned, isExtractOwned);
                var diffusionPipeline = new LoadedPipeline(ModelOwnerType.Diffusion, pipeline?.DiffusionModel?.Name, pipeline?.ViewType, pipeline?.Device, () => IsDiffusionPipelineBusy(isUpscaleOwned, isExtractOwned), () => UnloadDiffusionPipelineAsync(isUpscaleOwned, isExtractOwned));
                if (isGenerateActive)
                    diffusionPipeline.AddGenerate(diffusionHost.Pipeline);

                if (isUpscaleOwned)
                    diffusionPipeline.AddModel(_upscaleService.Pipeline?.UpscaleModel, _upscaleService.Pipeline?.UpscaleModel?.Backend);

                if (isExtractOwned)
                    diffusionPipeline.AddModel(_extractService.Pipeline?.ExtractModel, _extractService.Pipeline?.ExtractModel?.Backend);

                loadedPipelines.Add(diffusionPipeline);
            }

            var otherHosts = GetHosts().Except([diffusionHost, _stableDiffusionCppService.Upscale, _visionCppService.Extract]);
            foreach (var host in otherHosts)
                AddGeneratePipeline(loadedPipelines, host);

            if (upscaleOwner == ModelOwnerType.Upscale)
            {
                var upscaleModel = _upscaleService.Pipeline?.UpscaleModel;
                var upscalePipeline = new LoadedPipeline(ModelOwnerType.Upscale, upscaleModel?.Name, _upscaleService.Pipeline?.ViewType, _upscaleService.Pipeline?.Device, () => _upscaleService.IsLoading || _upscaleService.IsExecuting, () => _upscaleService.IsLoaded ? _upscaleService.UnloadAsync() : Task.CompletedTask);
                upscalePipeline.AddModel(upscaleModel, upscaleModel?.Backend);
                loadedPipelines.Add(upscalePipeline);
            }

            if (extractOwner == ModelOwnerType.Extract)
            {
                var extractModel = _extractService.Pipeline?.ExtractModel;
                var extractPipeline = new LoadedPipeline(ModelOwnerType.Extract, extractModel?.Name, _extractService.Pipeline?.ViewType, _extractService.Pipeline?.Device, () => _extractService.IsLoading || _extractService.IsExecuting, () => _extractService.IsLoaded ? _extractService.UnloadAsync() : Task.CompletedTask);
                extractPipeline.AddModel(extractModel, extractModel?.Backend);
                loadedPipelines.Add(extractPipeline);
            }

            return loadedPipelines;
        }


        /// <summary>
        /// Adds the pipeline of a host that runs a single model of its own, every host but the diffusion, upscale and extract hosts, when it is loaded or loading.
        /// </summary>
        /// <param name="loadedPipelines">The loaded pipelines.</param>
        /// <param name="host">The host.</param>
        private static void AddGeneratePipeline(List<LoadedPipeline> loadedPipelines, BackendHost host)
        {
            if (!host.IsLoaded && !host.IsLoading)
                return;

            var pipeline = host.Pipeline;
            var name = pipeline?.GenerateModel?.Name ?? pipeline?.ExtractModel?.Name;
            var loadedPipeline = new LoadedPipeline(host.OwnerType, name, pipeline?.ViewType, pipeline?.Device, () => host.IsLoading || host.IsExecuting, () => host.IsLoaded ? host.UnloadAsync() : Task.CompletedTask);
            loadedPipeline.AddGenerate(pipeline);
            if (pipeline?.GenerateModel is null)
                loadedPipeline.AddModel(pipeline?.ExtractModel, pipeline?.ExtractModel?.Backend);

            loadedPipelines.Add(loadedPipeline);
        }


        /// <summary>
        /// Gets the pipeline that names the loaded diffusion pipeline and its view, the diffusion model's, a diffusion model that is loading
        /// already has its pipeline, or the upscaler's or extractor's when only that is loaded.
        /// </summary>
        /// <param name="isUpscaleOwned">Whether the loaded upscaler belongs to the diffusion pipeline.</param>
        /// <param name="isExtractOwned">Whether the loaded extractor belongs to the diffusion pipeline.</param>
        private PipelineModel GetDiffusionPipeline(bool isUpscaleOwned, bool isExtractOwned)
        {
            var diffusionHost = _stableDiffusionCppService.Generate;
            if ((diffusionHost.IsLoaded || diffusionHost.IsLoading) && diffusionHost.Pipeline is not null)
                return diffusionHost.Pipeline;

            if (isUpscaleOwned && _upscaleService.Pipeline is not null)
                return _upscaleService.Pipeline;

            return isExtractOwned ? _extractService.Pipeline : null;
        }


        /// <summary>
        /// Gets the kind of pipeline that loaded the upscale model, it is reloaded during an execute when its tile size changes.
        /// </summary>
        public ModelOwnerType GetUpscaleOwner()
        {
            if (!_upscaleService.IsLoaded && !_upscaleService.IsLoading && !_upscaleService.IsExecuting)
                return ModelOwnerType.None;

            return IsDiffusionPipeline(_upscaleService.Pipeline) ? ModelOwnerType.Diffusion : ModelOwnerType.Upscale;
        }


        /// <summary>
        /// Gets the kind of pipeline that loaded the extract model.
        /// </summary>
        public ModelOwnerType GetExtractOwner()
        {
            if (!_extractService.IsLoaded && !_extractService.IsLoading)
                return ModelOwnerType.None;

            return IsDiffusionPipeline(_extractService.Pipeline) ? ModelOwnerType.Diffusion : ModelOwnerType.Extract;
        }


        /// <summary>
        /// Determines whether the extract views own the loaded extract model, rather than a diffusion view.
        /// </summary>
        public bool IsExtractModelOwner()
        {
            return GetExtractOwner() == ModelOwnerType.Extract;
        }


        /// <summary>
        /// Determines whether the upscale model of the pipeline is the one loaded, on the pipeline's device.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        public bool IsUpscaleModelLoaded(PipelineModel pipeline)
        {
            return _upscaleService.IsLoaded
                && pipeline?.UpscaleModel is not null
                && _upscaleService.Pipeline?.UpscaleModel == pipeline.UpscaleModel
                && _upscaleService.Pipeline?.Device == pipeline.Device;
        }


        /// <summary>
        /// Determines whether the extract model of the pipeline is the one loaded.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        public bool IsExtractModelLoaded(PipelineModel pipeline)
        {
            return _extractService.IsLoaded
                && pipeline?.ExtractModel is not null
                && _extractService.Pipeline?.ExtractModel == pipeline.ExtractModel;
        }


        /// <summary>
        /// Gets the kind of the pipeline, the kind of the host its view loads it into.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        private ModelOwnerType GetOwner(PipelineModel pipeline)
        {
            if (pipeline?.GenerateModel is null && pipeline?.UpscaleModel is null && pipeline?.ExtractModel is null)
                return ModelOwnerType.None;

            return GetHost(pipeline)?.OwnerType ?? ModelOwnerType.None;
        }


        /// <summary>
        /// Gets the host a pipeline loads into, from the backend of its model and the view that loads it.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        public BackendHost GetHost(PipelineModel pipeline)
        {
            if (pipeline is null)
                return null;

            return _backendServices.FirstOrDefault(x => x.Backend == pipeline.Backend)?.GetHost(pipeline.ViewType);
        }


        /// <summary>
        /// Gets the host a view runs the pipeline in, the model in the view's current host is unloaded when the pipeline belongs to another host.
        /// </summary>
        /// <param name="currentHost">The host the view uses now.</param>
        /// <param name="pipeline">The pipeline the view is about to load.</param>
        /// <returns>The host of the pipeline's backend, the current host when the pipeline has none.</returns>
        public async Task<BackendHost> SwitchHostAsync(BackendHost currentHost, PipelineModel pipeline)
        {
            var host = GetHost(pipeline);
            if (host is null || host == currentHost)
                return currentHost;

            try
            {
                if (currentHost is not null && currentHost.IsLoaded)
                    await currentHost.UnloadAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ModelAccess] [SwitchHost] An exception occurred unloading the {Owner} host.", currentHost.OwnerType);
            }

            return host;
        }


        /// <summary>
        /// Gets the hosts of every backend service.
        /// </summary>
        private IEnumerable<BackendHost> GetHosts()
        {
            return _backendServices.SelectMany(x => x.Hosts);
        }


        /// <summary>
        /// Determines whether loading the pipeline loads a model, a reload or update of the loaded models needs no access.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <param name="owner">The kind of the pipeline.</param>
        private bool IsLoadRequired(PipelineModel pipeline, ModelOwnerType owner)
        {
            if (owner == ModelOwnerType.Upscale || owner == ModelOwnerType.Extract)
                return true;

            var host = GetHost(pipeline);
            if (!host.IsLoaded || host.Pipeline.IsLoadRequired(pipeline))
                return true;

            return owner == ModelOwnerType.Diffusion
                && ((pipeline.UpscaleModel is not null && !IsUpscaleModelLoaded(pipeline)) || (pipeline.ExtractModel is not null && !IsExtractModelLoaded(pipeline)));
        }


        /// <summary>
        /// Determines whether the diffusion model, or the upscaler or extractor loaded with it, is loading or executing.
        /// </summary>
        /// <param name="isUpscaleOwned">Whether the loaded upscaler belongs to the diffusion pipeline.</param>
        /// <param name="isExtractOwned">Whether the loaded extractor belongs to the diffusion pipeline.</param>
        private bool IsDiffusionPipelineBusy(bool isUpscaleOwned, bool isExtractOwned)
        {
            var diffusionHost = _stableDiffusionCppService.Generate;
            return diffusionHost.IsLoading
                || diffusionHost.IsExecuting
                || (isUpscaleOwned && (_upscaleService.IsLoading || _upscaleService.IsExecuting))
                || (isExtractOwned && (_extractService.IsLoading || _extractService.IsExecuting));
        }


        /// <summary>
        /// Shows the loaded pipelines as a list, each can be unloaded from the list before the load continues with the ones left loaded.
        /// The pipeline it replaces is shown first and cannot be unloaded from the list. The memory of the device the pipeline loads on
        /// is shown with them, with the memory its model needs, and of the devices the loaded pipelines are on, with more than one
        /// device each loaded pipeline names its device.
        /// </summary>
        /// <param name="loadedPipelines">The loaded pipelines.</param>
        /// <param name="replacedPipeline">The loaded pipeline of its own kind that the pipeline replaces, <c>null</c> when there is none.</param>
        /// <param name="pipeline">The pipeline to load.</param>
        /// <param name="owner">The kind of the pipeline to load.</param>
        /// <returns><c>true</c> when the load can continue.</returns>
        private async Task<bool> ResolveListAsync(IReadOnlyList<LoadedPipeline> loadedPipelines, LoadedPipeline replacedPipeline, PipelineModel pipeline, ModelOwnerType owner)
        {
            var host = GetHost(pipeline);
            var devices = loadedPipelines
                .Prepend(replacedPipeline)
                .Where(x => x is not null)
                .Select(x => x.Device)
                .Prepend(pipeline.Device)
                .Where(x => x is not null)
                .Distinct()
                .Select(x => CreatePipelineDevice(x, pipeline, host))
                .ToList();
            var isDeviceShown = devices.Count > 1;
            var items = loadedPipelines
                .Select(x => new ModelLoadedItem(x.Name, GetViewName(x), isDeviceShown ? x.Device?.Name : null, GetLoadedNote(x.Owner, pipeline, owner), x.MemorySize, () => UnloadListAsync(x)))
                .ToList();
            var listItems = replacedPipeline is null
                ? items
                : items.Prepend(new ModelLoadedItem(replacedPipeline.Name, GetViewName(replacedPipeline), isDeviceShown ? replacedPipeline.Device?.Name : null, null, replacedPipeline.MemorySize, null, true)).ToList();

            var dialog = DialogService.GetDialog<ModelLoadedListDialog>();
            var result = await dialog.ShowDialogAsync(listItems, devices);
            var loadedNames = string.Join("', '", items.Where(x => x.Status != ModelLoadedStatus.Unloaded).Select(x => x.Name));
            _logger.LogInformation("[ModelAccess] [RequestAccess] {Count} models are loaded, Continue: {Result}, Left loaded: '{Names}'", items.Count, result, loadedNames);
            return result;
        }


        /// <summary>
        /// Creates a device of the loaded models list. Its memory in use is the estimate of the models loaded on it, other than the model
        /// in the host the pipeline loads into, which the pipeline replaces, and the device the pipeline loads on gets the memory its model needs.
        /// </summary>
        /// <param name="device">The device.</param>
        /// <param name="pipeline">The pipeline to load.</param>
        /// <param name="host">The host the pipeline loads into.</param>
        private PipelineDevice CreatePipelineDevice(DeviceModel device, PipelineModel pipeline, BackendHost host)
        {
            var memoryRequired = device == pipeline.Device ? _memoryService.GetPipelineMemory(pipeline) : 0;
            return new PipelineDevice(device, memoryRequired, () => _memoryService.GetLoadedMemory(device, host));
        }


        /// <summary>
        /// Unloads a pipeline from the list of loaded pipelines, one that started loading or executing since the list was shown cancels the load.
        /// </summary>
        /// <param name="loadedPipeline">The loaded pipeline.</param>
        /// <returns><c>true</c> when the pipeline was unloaded.</returns>
        private async Task<bool> UnloadListAsync(LoadedPipeline loadedPipeline)
        {
            if (loadedPipeline.IsBusy)
                return await ShowBusyAsync();

            return await UnloadAsync(loadedPipeline);
        }


        /// <summary>
        /// Unloads a loaded pipeline, an error is shown when it fails.
        /// </summary>
        /// <param name="loadedPipeline">The loaded pipeline.</param>
        /// <returns><c>true</c> when the pipeline was unloaded.</returns>
        private async Task<bool> UnloadAsync(LoadedPipeline loadedPipeline)
        {
            var timestamp = Stopwatch.GetTimestamp();
            try
            {
                await loadedPipeline.UnloadAsync();
                _logger.LogInformation("[ModelAccess] [Unload] Model {Name} unloaded, Elapsed: {Elapsed:c}", loadedPipeline.Name, Stopwatch.GetElapsedTime(timestamp));
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ModelAccess] [Unload] An exception occurred unloading model {Name}, Elapsed: {Elapsed:c}", loadedPipeline.Name, Stopwatch.GetElapsedTime(timestamp));
                await DialogService.ShowErrorAsync(AppErrors.UnloadPipelineTitle, ex.Message);
                return false;
            }
        }


        /// <summary>
        /// Gets the name of the view that loaded the pipeline, as shown on its menu button.
        /// </summary>
        /// <param name="loadedPipeline">The loaded pipeline.</param>
        /// <returns>The name of the view, <c>null</c> when the view is not known or the pipeline is named after it.</returns>
        private static string GetViewName(LoadedPipeline loadedPipeline)
        {
            if (!loadedPipeline.ViewType.HasValue)
                return null;

            var viewName = AppDefault.ResourceManager.GetString($"Menu_{loadedPipeline.ViewType.Value}", AppDefault.Culture);
            return viewName == loadedPipeline.Name ? null : viewName;
        }


        /// <summary>
        /// Unloads the diffusion model, and the upscaler and extractor loaded with it.
        /// </summary>
        /// <param name="isUpscaleOwned">Whether the loaded upscaler belongs to the diffusion pipeline.</param>
        /// <param name="isExtractOwned">Whether the loaded extractor belongs to the diffusion pipeline.</param>
        private async Task UnloadDiffusionPipelineAsync(bool isUpscaleOwned, bool isExtractOwned)
        {
            if (isUpscaleOwned && _upscaleService.IsLoaded)
                await _upscaleService.UnloadAsync();

            if (isExtractOwned && _extractService.IsLoaded)
                await _extractService.UnloadAsync();

            if (_stableDiffusionCppService.Generate.IsLoaded)
                await _stableDiffusionCppService.Generate.UnloadAsync();
        }


        /// <summary>
        /// Shows that a loaded model is busy, the load is canceled.
        /// </summary>
        /// <returns><c>false</c>, the load is canceled.</returns>
        private async Task<bool> ShowBusyAsync()
        {
            _logger.LogInformation("[ModelAccess] [RequestAccess] Another model is loading or executing, load canceled");
            await DialogService.ShowMessageAsync(AppDefault.ModelBusyTitle, AppDefault.ModelBusyMessage, MessageDialogType.Ok, MessageBoxIconType.Info, MessageBoxStyleType.Info);
            return false;
        }


        /// <summary>
        /// Determines whether the pipeline is a diffusion pipeline, rather than an upscale or extract only pipeline.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        private static bool IsDiffusionPipeline(PipelineModel pipeline)
        {
            return pipeline?.DiffusionModel is not null;
        }


        /// <summary>
        /// A loaded pipeline, the models, components and backends it uses, and how to unload it.
        /// </summary>
        private sealed class LoadedPipeline
        {
            private readonly Func<bool> _isBusy;
            private readonly Func<Task> _unloadAsync;
            private readonly List<IDownloadModel> _models = new List<IDownloadModel>();
            private readonly List<CheckpointComponent> _components = new List<CheckpointComponent>();
            private readonly List<BackendType> _backends = new List<BackendType>();

            /// <summary>
            /// Initializes a new instance of the <see cref="LoadedPipeline"/> class.
            /// </summary>
            /// <param name="owner">The kind of pipeline.</param>
            /// <param name="name">The name shown to the user.</param>
            /// <param name="viewType">The view that loaded the pipeline, or <c>null</c> when it is not known yet.</param>
            /// <param name="device">The device the pipeline is loaded on, or <c>null</c> when it is not known.</param>
            /// <param name="isBusy">Determines whether the pipeline is loading or executing, read when asked as dialogs are shown in between.</param>
            /// <param name="unloadAsync">The unload operation.</param>
            public LoadedPipeline(ModelOwnerType owner, string name, View? viewType, DeviceModel device, Func<bool> isBusy, Func<Task> unloadAsync)
            {
                Owner = owner;
                Name = name;
                ViewType = viewType;
                Device = device;
                _isBusy = isBusy;
                _unloadAsync = unloadAsync;
            }

            public ModelOwnerType Owner { get; }
            public string Name { get; }
            public View? ViewType { get; }
            public DeviceModel Device { get; }
            public float MemorySize { get; private set; }
            public bool IsBusy => _isBusy();
            public IReadOnlyList<BackendType> Backends => _backends;


            /// <summary>
            /// Adds the generate model of the pipeline, with its ControlNet, LoRA adapters and components, and the memory of the checkpoint set that is loaded.
            /// </summary>
            /// <param name="pipeline">The pipeline.</param>
            public void AddGenerate(PipelineModel pipeline)
            {
                var generateModel = pipeline?.GenerateModel;
                if (generateModel is null)
                    return;

                AddModel(generateModel, generateModel.Backend);
                AddModel(pipeline.ControlNetModel, null);
                foreach (var loraAdapter in pipeline.LoraAdapterModel ?? [])
                    AddModel(loraAdapter, null);

                _components.AddRange(generateModel.GetComponents());
                MemorySize += generateModel.GetMemorySize(pipeline.CheckpointType);
            }


            /// <summary>
            /// Adds a model and the backend it runs on, an upscaler with its components, an upscaler or extractor with its memory.
            /// </summary>
            /// <param name="model">The model, or <c>null</c> when only the backend is known.</param>
            /// <param name="backend">The backend, or <c>null</c> when the model runs on the pipeline's backend.</param>
            public void AddModel(IDownloadModel model, BackendType? backend)
            {
                if (model is not null)
                    _models.Add(model);

                if (model is UpscaleModel upscaleModel)
                {
                    _components.AddRange(upscaleModel.GetComponents());
                    MemorySize += upscaleModel.MemorySize;
                }

                if (model is ExtractModel extractModel)
                    MemorySize += extractModel.MemorySize;

                if (backend.HasValue && !_backends.Contains(backend.Value))
                    _backends.Add(backend.Value);
            }


            /// <summary>
            /// Determines whether the pipeline uses the model, a component is used when a loaded checkpoint references its key.
            /// </summary>
            /// <param name="model">The model.</param>
            public bool IsUsing(IDownloadModel model)
            {
                if (model is ComponentModel component)
                    return _components.Any(x => x.Type == CheckpointType.Component && x.Path == component.Key);

                return _models.Contains(model);
            }


            /// <summary>
            /// Unloads the pipeline.
            /// </summary>
            public Task UnloadAsync()
            {
                return _unloadAsync();
            }
        }
    }


    public interface IModelAccessService
    {
        Task<bool> RequestAccessAsync(PipelineModel pipeline);
        BackendHost GetHost(PipelineModel pipeline);
        Task<BackendHost> SwitchHostAsync(BackendHost currentHost, PipelineModel pipeline);
        Task<bool> RequestModelReleaseAsync(IDownloadModel model);
        Task<bool> RequestEnvironmentReleaseAsync(EnvironmentModel environment, PipelineModel loadingPipeline = null);
        Task<bool> RequestReleaseAllAsync();
        IReadOnlyList<View> GetLoadedViews();
        ModelOwnerType GetUpscaleOwner();
        ModelOwnerType GetExtractOwner();
        bool IsExtractModelOwner();
        bool IsUpscaleModelLoaded(PipelineModel pipeline);
        bool IsExtractModelLoaded(PipelineModel pipeline);
    }
}
