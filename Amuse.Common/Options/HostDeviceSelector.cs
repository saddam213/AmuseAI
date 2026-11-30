using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using TensorStack.Common.Hardware;

namespace Amuse.Common
{
    /// <summary>
    /// Matches the GPU selected in the app to a backend's own device list. The app sends the adapter LUID and the host
    /// looks the GPU up in its own <see cref="HardwareDevices"/>, backends enumerate GPUs in their own order (Vulkan loader order, CUDA order).
    /// </summary>
    public static class HostDeviceSelector
    {
        private static readonly Lazy<HardwareDevices> _hardwareDevices = new Lazy<HardwareDevices>(() => new HardwareDevices());
        private static readonly Lazy<HardwareDevices> _legacyHardwareDevices = new Lazy<HardwareDevices>(() => new HardwareDevices(true));

        /// <summary>
        /// Gets the backend device index for the load options. The device or vendor index is used when the backend lists no GPUs,
        /// a backend that lists GPUs without the selected one throws rather than loading another GPU.
        /// </summary>
        /// <param name="devices">The backend devices, only the GPUs are matched.</param>
        /// <param name="options">The load options.</param>
        /// <param name="useVendorIndex">Fall back to the index among the GPUs of the same vendor (CUDA, ROCm), otherwise the high performance index (Vulkan).</param>
        /// <param name="logger">The logger.</param>
        public static int SelectIndex(IReadOnlyList<BackendDevice> devices, PipelineLoadOptions options, bool useVendorIndex, ILogger logger)
        {
            var hardwareDevices = GetHardwareDevices(options);
            var gpuDevice = GetGPUDevice(hardwareDevices, options, logger);
            var device = hardwareDevices.SelectBackendDevice(devices, gpuDevice, options.DeviceName);
            if (device is not null)
            {
                logger?.LogInformation("[HostDevice] Selected device {Index}: {Name}, Address: {Address}", device.Index, device.Name, device.Address);
                return device.Index;
            }

            var backendGPUs = HardwareDevices.GetBackendGPUs(devices);
            if (backendGPUs.Count > 0)
                throw new InvalidOperationException($"Device {options.DeviceName} ({gpuDevice?.GPUDevice.PCIAddress}) was not found in the backend devices: {string.Join(", ", backendGPUs.Select(x => $"{x.Index}: {x.Name} ({x.Address})"))}");

            var fallbackIndex = GetFallbackIndex(gpuDevice, useVendorIndex);
            logger?.LogWarning("[HostDevice] The backend lists no devices, using index {Index} for device {Name}", fallbackIndex, options.DeviceName);
            return fallbackIndex;
        }


        /// <summary>
        /// Finds the backend device index for the load options without logging, -1 when no backend GPU matches.
        /// </summary>
        /// <param name="devices">The backend devices, only the GPUs are matched.</param>
        /// <param name="options">The load options.</param>
        public static int FindIndex(IReadOnlyList<BackendDevice> devices, PipelineLoadOptions options)
        {
            var hardwareDevices = GetHardwareDevices(options);
            var gpuDevice = hardwareDevices.GetSupportedGPUDevice(options.DeviceLuid);
            return hardwareDevices.SelectBackendDevice(devices, gpuDevice, options.DeviceName)?.Index ?? -1;
        }


        /// <summary>
        /// Gets the device index for a backend that can't list its devices.
        /// </summary>
        /// <param name="options">The load options.</param>
        /// <param name="useVendorIndex">Use the index among the GPUs of the same vendor (CUDA, ROCm), otherwise the high performance index (Vulkan).</param>
        /// <param name="logger">The logger.</param>
        public static int GetIndex(PipelineLoadOptions options, bool useVendorIndex, ILogger logger)
        {
            return GetFallbackIndex(GetGPUDevice(GetHardwareDevices(options), options, logger), useVendorIndex);
        }


        /// <summary>
        /// Gets the hardware devices listed the same way as the app, legacy detection lists the DXGI adapters only.
        /// </summary>
        /// <param name="options">The load options.</param>
        private static HardwareDevices GetHardwareDevices(PipelineLoadOptions options)
        {
            return options.IsLegacyDeviceDetection
                ? _legacyHardwareDevices.Value
                : _hardwareDevices.Value;
        }


        /// <summary>
        /// Gets the supported GPU with the LUID of the load options, null when the host can't find it.
        /// </summary>
        /// <param name="hardwareDevices">The hardware devices.</param>
        /// <param name="options">The load options.</param>
        /// <param name="logger">The logger.</param>
        private static SupportedGPUDevice GetGPUDevice(HardwareDevices hardwareDevices, PipelineLoadOptions options, ILogger logger)
        {
            var gpuDevice = hardwareDevices.GetSupportedGPUDevice(options.DeviceLuid);
            if (gpuDevice is null)
                logger?.LogWarning("[HostDevice] Device {Name} (LUID: {Luid}) not found in the hardware devices", options.DeviceName, options.DeviceLuid);

            return gpuDevice;
        }


        /// <summary>
        /// Gets the index used when the backend lists no devices, 0 when the GPU is unknown.
        /// </summary>
        /// <param name="gpuDevice">The GPU.</param>
        /// <param name="useVendorIndex">Use the vendor index, otherwise the high performance index.</param>
        private static int GetFallbackIndex(SupportedGPUDevice gpuDevice, bool useVendorIndex)
        {
            if (gpuDevice is null)
                return 0;

            return useVendorIndex ? gpuDevice.VendorIndex : gpuDevice.Device.DeviceId;
        }
    }
}
