using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.App.Runtime;
using Amuse.App.Views;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.Common.Tensor;

namespace Amuse.App.Services
{
    /// <summary>
    /// Creates object masks with the Segment Anything model, loaded on first use in a host of its own.
    /// </summary>
    public sealed class SegmentService : ServiceBase, ISegmentService
    {
        private readonly Settings _settings;
        private readonly ILogger _logger;
        private readonly IMemoryService _memoryService;
        private readonly BackendHost _host;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private bool _isExecuting;

        /// <summary>
        /// Initializes a new instance of the <see cref="SegmentService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="visionCppService">The Vision.cpp service.</param>
        /// <param name="memoryService">The memory service.</param>
        /// <param name="logger">The logger.</param>
        public SegmentService(Settings settings, IVisionCppService visionCppService, IMemoryService memoryService, ILogger<SegmentService> logger)
        {
            _settings = settings;
            _logger = logger;
            _memoryService = memoryService;
            _host = visionCppService.Segment;
        }

        public bool IsExecuting
        {
            get { return _isExecuting; }
            private set { SetProperty(ref _isExecuting, value); }
        }


        /// <summary>
        /// Gets the installed segment model, <c>null</c> when none is installed.
        /// </summary>
        public ExtractModel GetModel()
        {
            return _settings.ExtractModels.FirstOrDefault(x => x.Type == ExtractorType.Segment && x.Status == ModelStatusType.Installed);
        }


        /// <summary>
        /// Creates the mask of the object at a point, or in a box when width and height are set.
        /// </summary>
        /// <param name="view">The view.</param>
        /// <param name="device">The device, the default device when <c>null</c>.</param>
        /// <param name="image">The image.</param>
        /// <param name="x">The point or box left.</param>
        /// <param name="y">The point or box top.</param>
        /// <param name="width">The box width, 0 for a point.</param>
        /// <param name="height">The box height, 0 for a point.</param>
        /// <returns>A white on black mask the size of the image.</returns>
        public async Task<ImageTensor> SegmentAsync(View view, DeviceModel device, ImageTensor image, int x, int y, int width, int height)
        {
            var timestamp = Stopwatch.GetTimestamp();
            await _operationLock.WaitAsync();
            try
            {
                IsExecuting = true;
                var model = GetModel() ?? throw new InvalidOperationException(AppErrors.SegmentModelNotInstalled);
                await LoadAsync(view, device ?? _settings.GetDefaultDevice(), model);
                var mask = await _host.SegmentImageAsync(image, x, y, width, height);
                _logger.LogInformation("[SegmentService] [Segment] Object mask created, Point: {X},{Y}, Box: {Width}x{Height}, Elapsed: {Elapsed:c}", x, y, width, height, Stopwatch.GetElapsedTime(timestamp));
                return mask;
            }
            catch (Exception ex) when (!_host.IsLoaded)
            {
                _logger.LogError(ex, "[SegmentService] [Segment] Segment failed, the segment host was stopped.");
                throw;
            }
            finally
            {
                IsExecuting = false;
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Unloads the segment model.
        /// </summary>
        public async Task UnloadAsync()
        {
            await _operationLock.WaitAsync();
            try
            {
                await _host.UnloadAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[SegmentService] [Unload] An exception occurred unloading segment model.");
            }
            finally
            {
                _operationLock.Release();
            }
        }


        /// <summary>
        /// Loads the model, the host keeps it loaded while the model and device stay the same.
        /// </summary>
        /// <param name="view">The view.</param>
        /// <param name="device">The device.</param>
        /// <param name="model">The model.</param>
        private async Task LoadAsync(View view, DeviceModel device, ExtractModel model)
        {
            var pipeline = _host.Pipeline;
            if (_host.IsLoaded && pipeline?.ExtractModel == model && pipeline.Device == device)
                return;

            var memoryMode = _memoryService.ResolveMemoryMode(model.MemorySize, device, _host);
            _logger.LogInformation("[SegmentService] [Load] Loading segment model {Name}, Device: {Device}, MemoryMode: {MemoryMode}...", model.Name, device?.Name, memoryMode);
            var segmentPipeline = new PipelineModel
            {
                Device = device,
                ExtractModel = model,
                ViewType = view,
                MemoryMode = memoryMode
            };
            await _host.LoadAsync(view, segmentPipeline, null);
        }
    }


    public interface ISegmentService
    {
        bool IsExecuting { get; }
        ExtractModel GetModel();
        Task<ImageTensor> SegmentAsync(View view, DeviceModel device, ImageTensor image, int x, int y, int width, int height);
        Task UnloadAsync();
    }
}
