using System.Linq;
using TensorStack.Common;

namespace Amuse.App.Common
{
    /// <summary>
    /// The state of a backend on a device, shown on the Home view.
    /// </summary>
    public enum HomeBackendStatus
    {
        /// <summary>
        /// The device does not support the backend.
        /// </summary>
        Unsupported = 0,

        /// <summary>
        /// The backend is supported but its environment is not installed yet.
        /// </summary>
        NotInstalled = 1,

        /// <summary>
        /// The backend is ready to use.
        /// </summary>
        Ready = 2
    }


    /// <summary>
    /// A group of backends that do the same kind of work, a column of the Home device table.
    /// </summary>
    /// <param name="Name">The group name.</param>
    /// <param name="Backends">The backends.</param>
    public sealed record HomeBackendGroup(string Name, BackendType[] Backends)
    {
        public string BackendNames => string.Join(", ", Backends.Select(x => x.GetShortName()));
    }


    /// <summary>
    /// A backend group and its state on a device.
    /// </summary>
    /// <param name="Group">The backend group.</param>
    /// <param name="Status">The status, the best status of the backends in the group.</param>
    /// <param name="Names">The names of the backends the status is for.</param>
    public sealed record HomeBackendItem(HomeBackendGroup Group, HomeBackendStatus Status, string Names);


    /// <summary>
    /// A device and the state of each backend on it.
    /// </summary>
    /// <param name="Device">The device.</param>
    /// <param name="Backends">The backend groups.</param>
    public sealed record HomeDeviceItem(DeviceModel Device, HomeBackendItem[] Backends);
}
