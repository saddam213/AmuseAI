using Amuse.App.Views;
using System.Collections.Generic;
using System.Threading.Tasks;
using TensorStack.Common;

namespace Amuse.App.Runtime
{
    /// <summary>
    /// A backend and the hosts it runs, the common part of every backend service so hosts are found by backend without naming the service
    /// </summary>
    public interface IBackendService
    {
        BackendType Backend { get; }
        IReadOnlyList<BackendHost> Hosts { get; }
        BackendHost GetHost(View view);
        Task StopAsync();
    }
}
