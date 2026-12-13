using System.Runtime.CompilerServices;
using TensorStack.Common;
using TensorStack.Common.Hardware;

namespace Amuse.App.Common
{
    public sealed record DeviceModel : Device
    {
        private readonly GPUDevice _baseDevice;

        public DeviceModel() { }
        public DeviceModel(Device options, GPUDevice gpuDevice) : base(options)
        {
            _baseDevice = gpuDevice;
        }

        public int PCIBusId => _baseDevice?.PCIBusId ?? -1;
        public long DeviceLuid => _baseDevice?.HardwareLUID ?? 0;
        public int VendorIndex { get; set; }

        public bool Equals(DeviceModel other) => ReferenceEquals(this, other);
        public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);
    }
}
