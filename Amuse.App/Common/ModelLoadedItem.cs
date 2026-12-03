using System;
using System.Linq;
using System.Threading.Tasks;
using TensorStack.WPF;

namespace Amuse.App.Common
{
    /// <summary>
    /// A loaded model in the list of loaded models, with the view that loaded it, the memory it uses and how to unload it.
    /// </summary>
    public sealed class ModelLoadedItem : BaseModel
    {
        private readonly Func<Task<bool>> _unloadAsync;
        private ModelLoadedStatus _status;

        /// <summary>
        /// Initializes a new instance of the <see cref="ModelLoadedItem"/> class.
        /// </summary>
        /// <param name="name">The name of the loaded model.</param>
        /// <param name="viewName">The name of the view that loaded the model, or <c>null</c> when it is not known.</param>
        /// <param name="deviceName">The name of the device the model is loaded on, or <c>null</c> when it is not known or every model is on the same device.</param>
        /// <param name="note">What loading the new model replaces of the model, or <c>null</c> when it only stays loaded next to it.</param>
        /// <param name="memorySize">The memory the model needs in GB, with the upscaler and extractor unloaded with it, zero when it is not known.</param>
        /// <param name="unloadAsync">The unload operation, <c>false</c> when the model could not be unloaded, <c>null</c> for the model the new model replaces.</param>
        /// <param name="isReplaced">Whether the new model replaces this model, it is shown first and cannot be unloaded from the list.</param>
        public ModelLoadedItem(string name, string viewName, string deviceName, string note, float memorySize, Func<Task<bool>> unloadAsync, bool isReplaced = false)
        {
            Name = name;
            Detail = string.Join(" · ", new[] { viewName, deviceName }.Where(x => !string.IsNullOrEmpty(x)));
            Note = note;
            MemorySize = memorySize;
            IsReplaced = isReplaced;
            _unloadAsync = unloadAsync;
        }

        public string Name { get; }
        public string Detail { get; }
        public string Note { get; }
        public float MemorySize { get; }
        public bool IsReplaced { get; }

        public ModelLoadedStatus Status
        {
            get { return _status; }
            private set { SetProperty(ref _status, value); }
        }


        /// <summary>
        /// Unloads the model, it is shown as loaded again when the unload fails.
        /// </summary>
        /// <returns><c>true</c> when the model was unloaded.</returns>
        public async Task<bool> UnloadAsync()
        {
            var isUnloaded = false;
            Status = ModelLoadedStatus.Unloading;
            try
            {
                isUnloaded = await _unloadAsync();
                return isUnloaded;
            }
            finally
            {
                Status = isUnloaded ? ModelLoadedStatus.Unloaded : ModelLoadedStatus.Loaded;
            }
        }
    }


    /// <summary>
    /// A device in the list of loaded models, with its memory and the memory of the models that stay loaded on it. The device the new model
    /// loads on has the memory that model needs, it is available when the remaining memory covers it. What does not fit is offloaded
    /// to system memory, the model still runs but slower, unless the free system memory cannot hold it either. The memory in use is the
    /// estimate of the loaded models, not the device usage, so a model that has not allocated its memory yet still counts.
    /// </summary>
    public sealed class PipelineDevice : BaseModel
    {
        private readonly Func<float> _getMemoryUsage;
        private double _memoryUsage;
        private double? _systemMemoryAvailable;

        /// <summary>
        /// Initializes a new instance of the <see cref="PipelineDevice"/> class.
        /// </summary>
        /// <param name="device">The device.</param>
        /// <param name="memoryRequired">The memory the new model needs on the device in GB, zero when it loads on another device.</param>
        /// <param name="getMemoryUsage">Gets the estimated memory of the models that stay loaded on the device in GB.</param>
        public PipelineDevice(DeviceModel device, float memoryRequired, Func<float> getMemoryUsage)
        {
            Device = device;
            MemoryRequired = memoryRequired;
            _getMemoryUsage = getMemoryUsage;
        }

        public DeviceModel Device { get; }
        public string Name => Device.Name;
        public int MemoryGB => Device.MemoryGB;
        public double MemoryRemaining => Math.Max(0, MemoryGB - MemoryUsage);
        public float MemoryRequired { get; }
        public bool IsMemoryAvailable => MemoryRequired <= MemoryRemaining;
        public double MemoryOffload => Math.Max(0, MemoryRequired - MemoryRemaining);
        public bool IsOffloadAvailable => !_systemMemoryAvailable.HasValue || MemoryOffload <= _systemMemoryAvailable.Value;

        public double MemoryUsage
        {
            get { return _memoryUsage; }
            private set
            {
                SetProperty(ref _memoryUsage, value);
                NotifyPropertyChanged(nameof(MemoryRemaining));
                NotifyPropertyChanged(nameof(IsMemoryAvailable));
                NotifyPropertyChanged(nameof(MemoryOffload));
                NotifyPropertyChanged(nameof(IsOffloadAvailable));
            }
        }

        public double? SystemMemoryAvailable
        {
            get { return _systemMemoryAvailable; }
            set { SetProperty(ref _systemMemoryAvailable, value); NotifyPropertyChanged(nameof(IsOffloadAvailable)); }
        }


        /// <summary>
        /// Refreshes the memory in use from the models that are still loaded on the device.
        /// </summary>
        public void Refresh()
        {
            MemoryUsage = _getMemoryUsage();
        }
    }


    public enum ModelLoadedStatus
    {
        Loaded = 0,
        Unloading = 1,
        Unloaded = 2
    }
}
