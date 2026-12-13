using Amuse.App.Common;
using Amuse.App.Resources;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using TensorStack.Common;
using TensorStack.Common.Hardware;

namespace Amuse.App.Services
{
    public sealed class HardwareService : IHardwareService
    {
        private const string CounterGPUEngine = @"\GPU Engine(*)\Utilization Percentage";
        private const string CounterGPUDedicatedUsage = @"\GPU Adapter Memory(*)\Dedicated Usage";
        private const string CounterGPUSharedUsage = @"\GPU Adapter Memory(*)\Shared Usage";
        private const string CounterGPUProcessDedicatedUsage = @"\GPU Process Memory(*)\Dedicated Usage";
        private const string CounterGPUProcessSharedUsage = @"\GPU Process Memory(*)\Shared Usage";

        private readonly int _refreshRate = 500;
        private readonly TimeSpan _shutdownTimeout = TimeSpan.FromSeconds(2);
        private readonly int _processId;
        private const uint AmdProcessorVendorId = 0x1022;

        private readonly CPUDevice _cpuDevice;
        private readonly HardwareDevices _hardwareDevices;
        private readonly ManualResetEvent _updateThreadResetEvent;
        private readonly CancellationTokenSource _cancellationTokenSource;
        private readonly PerformanceCounterQuery _gpuCounterQuery;
        private Thread _cpuUpdateThread;
        private Thread _gpuUpdateThread;
        private CPUStatus _cpuStatus;
        private NPUStatus _npuStatus;
        private GPUStatus[] _gpuStatus;
        private HashSet<int> _processIds;
        private CPUTimes _cpuTimes;
        private bool _isDisposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareService"/> class.
        /// </summary>
        /// <param name="hardwareSettings">The hardware settings.</param>
        public HardwareService(Settings hardwareSettings)
        {
            _processId = Environment.ProcessId;
            _processIds = [_processId];
            _cancellationTokenSource = new CancellationTokenSource();
            _hardwareDevices = new HardwareDevices(hardwareSettings.IsLegacyDeviceDetection);
            _cpuDevice = CreateDeviceCPU();
            _cpuTimes = DeviceInterop.GetCPUTimes();
            _gpuCounterQuery = new PerformanceCounterQuery(CounterGPUEngine, CounterGPUDedicatedUsage, CounterGPUSharedUsage, CounterGPUProcessDedicatedUsage, CounterGPUProcessSharedUsage);
            _updateThreadResetEvent = new ManualResetEvent(true);
            CreateUpdateThreadCPU(_refreshRate, _cancellationTokenSource.Token);
            CreateUpdateThreadGPU(_refreshRate, _cancellationTokenSource.Token);
        }


        public CPUDevice CPUDevice => _cpuDevice;
        public CPUStatus CPUStatus => _cpuStatus;

        public NPUDevice NPUDevice => _hardwareDevices.NPUDevice;
        public NPUStatus NPUStatus => _npuStatus;

        public GPUDevice[] GPUDevices => _hardwareDevices.GPUDevices;
        public GPUStatus[] GPUStatus => _gpuStatus ?? [];


        /// <summary>
        /// Gets the hardware GPU devices the backends can use, see <see cref="HardwareDevices.GetSupportedGPUDevices"/>.
        /// </summary>
        public IReadOnlyList<DeviceModel> GetGPUDevices()
        {
            return [.. _hardwareDevices
                .GetSupportedGPUDevices()
                .Select(x => new DeviceModel(x.Device, x.GPUDevice) { VendorIndex = x.VendorIndex })];
        }


        /// <summary>
        /// Gets the devices models can run on, the GPU devices then the NPU when the system has one, the settings keep an NPU only when an environment supports it.
        /// </summary>
        public IReadOnlyList<DeviceModel> GetDevices()
        {
            var devices = new List<DeviceModel>(GetGPUDevices());
            var npuDevice = NPUDevice;
            if (npuDevice is null)
                return devices;

            var adapter = npuDevice.AdapterInfo;

            devices.Add(new DeviceModel(new Device
            {
                Id = npuDevice.Id,
                DeviceId = devices.Count,
                Name = npuDevice.Name,
                Type = DeviceType.NPU,
                Vendor = adapter.VendorId == AmdProcessorVendorId ? VendorType.AMD : (VendorType)(int)adapter.VendorId,
                Memory = (int)npuDevice.MemoryTotal,
                HardwareID = (int)adapter.DeviceId,
                HardwareVendorId = (int)adapter.VendorId
            }, null));
            return devices;
        }


        /// <summary>
        /// Creates the CPU device.
        /// </summary>
        private CPUDevice CreateDeviceCPU()
        {
            var cpuName = AppDefault.UnknownCPU;
            try
            {
                using (var objectSearcher = new ManagementObjectSearcher("root\\CIMV2", "SELECT Name FROM Win32_Processor"))
                {
                    using (var results = objectSearcher.Get())
                    {
                        foreach (var result in results)
                        {
                            using (result)
                            {
                                cpuName = result["Name"]?.ToString().Trim() ?? cpuName;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Keep the default CPU name
            }

            var memStatus = DeviceInterop.GetMemoryStatus();
            return new CPUDevice
            {
                Name = cpuName,
                MemoryTotal = memStatus.TotalPhysicalMemory / 1024f / 1024f
            };
        }


        /// <summary>
        /// Creates the CPU status and refreshes the Amuse process tree.
        /// </summary>
        private CPUStatus CreateStatusCPU()
        {
            try
            {
                var cpuTimes = DeviceInterop.GetCPUTimes();
                var memStatus = DeviceInterop.GetMemoryStatus();
                var processIds = DeviceInterop.GetProcessTree(_processId);
                var result = new CPUStatus(_cpuDevice)
                {
                    Usage = GetUsageCPU(_cpuTimes, cpuTimes),
                    MemoryUsage = (int)memStatus.MemoryLoad,
                    MemoryAvailable = memStatus.AvailablePhysicalMemory / 1024f / 1024f,
                    ProcessMemoryUsage = DeviceInterop.GetWorkingSet(processIds) / 1024f / 1024f
                };
                _cpuTimes = cpuTimes;
                _processIds = processIds;
                return result;
            }
            catch (Exception)
            {
                return default;
            }
        }


        /// <summary>
        /// Gets the CPU usage percentage between two samples.
        /// </summary>
        /// <param name="previous">The previous sample.</param>
        /// <param name="current">The current sample.</param>
        private static int GetUsageCPU(CPUTimes previous, CPUTimes current)
        {
            var idle = current.Idle - previous.Idle;
            var total = (current.Kernel - previous.Kernel) + (current.User - previous.User);
            if (total == 0 || idle > total)
                return 0;

            return (int)Math.Round((total - idle) * 100.0 / total);
        }


        /// <summary>
        /// Creates the GPU status for each GPU device.
        /// </summary>
        /// <param name="gpuUtilization">The engine utilization per adapter.</param>
        /// <param name="gpuMemoryUsage">The memory usage per adapter.</param>
        /// <param name="gpuProcessUsage">The Amuse process memory usage per adapter.</param>
        private GPUStatus[] CreateStatusGPU(Dictionary<string, Dictionary<string, double>> gpuUtilization, Dictionary<string, GPUMemory> gpuMemoryUsage, Dictionary<string, GPUMemory> gpuProcessUsage)
        {
            var results = new GPUStatus[GPUDevices.Length];
            for (int i = 0; i < GPUDevices.Length; i++)
            {
                var device = GPUDevices[i];
                var result = new GPUStatus(device);
                if (gpuMemoryUsage.TryGetValue(device.AdapterId, out var memoryUsage))
                {
                    result.MemoryUsage = memoryUsage.DedicatedUsage / 1024f / 1024f;
                    result.SharedMemoryUsage = memoryUsage.SharedUsage / 1024f / 1024f;
                }

                if (gpuProcessUsage.TryGetValue(device.AdapterId, out var processUsage))
                {
                    result.ProcessMemoryUsage = processUsage.DedicatedUsage / 1024f / 1024f;
                    result.ProcessSharedMemoryUsage = processUsage.SharedUsage / 1024f / 1024f;
                }

                if (gpuUtilization.TryGetValue(device.AdapterId, out var utilization))
                {
                    result.UsageCuda = GetEngineUsage(utilization, "Cuda");
                    result.UsageCompute = Math.Max(GetEngineUsage(utilization, "Compute"), GetEngineUsage(utilization, "Compute0"));
                    result.UsageCompute1 = GetEngineUsage(utilization, "Compute1");
                    result.UsageGraphics = GetEngineUsage(utilization, "3D");
                    result.UsageGraphics1 = GetEngineUsage(utilization, "Graphics1");
                }

                results[i] = result;
            }
            return results;
        }


        /// <summary>
        /// Creates the NPU status.
        /// </summary>
        /// <param name="gpuUtilization">The engine utilization per adapter.</param>
        /// <param name="gpuMemoryUsage">The memory usage per adapter.</param>
        /// <param name="gpuProcessUsage">The Amuse process memory usage per adapter.</param>
        private NPUStatus CreateStatusNPU(Dictionary<string, Dictionary<string, double>> gpuUtilization, Dictionary<string, GPUMemory> gpuMemoryUsage, Dictionary<string, GPUMemory> gpuProcessUsage)
        {
            if (NPUDevice == default)
                return default;

            var result = new NPUStatus(NPUDevice);
            if (gpuMemoryUsage.TryGetValue(NPUDevice.AdapterId, out var memoryUsage))
            {
                result.MemoryUsage = memoryUsage.SharedUsage / 1024f / 1024f;
            }

            if (gpuProcessUsage.TryGetValue(NPUDevice.AdapterId, out var processUsage))
            {
                result.ProcessMemoryUsage = processUsage.DedicatedUsage / 1024f / 1024f;
                result.ProcessSharedMemoryUsage = processUsage.SharedUsage / 1024f / 1024f;
            }

            if (gpuUtilization.TryGetValue(NPUDevice.AdapterId, out var utilization))
            {
                var engineCompute = GetEngineUsage(utilization, "Compute");
                result.Usage = engineCompute > 100 ? engineCompute - 100 : engineCompute;
            }
            return result;
        }


        /// <summary>
        /// Gets the memory usage of each adapter, in bytes.
        /// </summary>
        private Dictionary<string, GPUMemory> GetMemoryUsageGPU()
        {
            var gpuMemory = new Dictionary<string, GPUMemory>();
            try
            {
                var dedicatedUsage = _gpuCounterQuery.GetValues(CounterGPUDedicatedUsage);
                var sharedUsage = _gpuCounterQuery.GetValues(CounterGPUSharedUsage);
                foreach (var adapterId in dedicatedUsage.Keys.Union(sharedUsage.Keys))
                {
                    dedicatedUsage.TryGetValue(adapterId, out var dedicated);
                    sharedUsage.TryGetValue(adapterId, out var shared);
                    gpuMemory[adapterId] = new GPUMemory((ulong)shared, (ulong)dedicated);
                }
            }
            catch (Exception)
            {
                // Counters unavailable
            }
            return gpuMemory;
        }


        /// <summary>
        /// Gets the memory usage of the Amuse process tree on each adapter, in bytes.
        /// </summary>
        /// <param name="processIds">The Amuse process ids.</param>
        private Dictionary<string, GPUMemory> GetProcessMemoryUsageGPU(HashSet<int> processIds)
        {
            var gpuMemory = new Dictionary<string, GPUMemory>();
            try
            {
                var dedicatedUsage = SumProcessUsage(_gpuCounterQuery.GetValues(CounterGPUProcessDedicatedUsage), processIds);
                var sharedUsage = SumProcessUsage(_gpuCounterQuery.GetValues(CounterGPUProcessSharedUsage), processIds);
                foreach (var adapterId in dedicatedUsage.Keys.Union(sharedUsage.Keys))
                {
                    dedicatedUsage.TryGetValue(adapterId, out var dedicated);
                    sharedUsage.TryGetValue(adapterId, out var shared);
                    gpuMemory[adapterId] = new GPUMemory((ulong)shared, (ulong)dedicated);
                }
            }
            catch (Exception)
            {
                // Counters unavailable
            }
            return gpuMemory;
        }


        /// <summary>
        /// Sums per-process counter values by adapter for the given processes.
        /// </summary>
        /// <param name="values">The counter values keyed by instance, e.g. pid_1234_luid_0x00000000_0x0000D1AB_phys_0.</param>
        /// <param name="processIds">The process ids to include.</param>
        private static Dictionary<string, double> SumProcessUsage(Dictionary<string, double> values, HashSet<int> processIds)
        {
            var results = new Dictionary<string, double>();
            foreach (var value in values)
            {
                var parts = value.Key.Split('_');
                if (parts.Length < 3 || !int.TryParse(parts[1], out var pid) || !processIds.Contains(pid))
                    continue;

                var adapterId = string.Join('_', parts.Skip(2));
                results.TryGetValue(adapterId, out var total);
                results[adapterId] = total + value.Value;
            }
            return results;
        }


        /// <summary>
        /// Gets the utilization of each engine type, summed over all processes, for each adapter.
        /// </summary>
        private Dictionary<string, Dictionary<string, double>> GetUtilizationGPU()
        {
            var gpuUtilization = new Dictionary<string, Dictionary<string, double>>();
            try
            {
                foreach (var value in _gpuCounterQuery.GetValues(CounterGPUEngine))
                {
                    if (value.Value <= 0)
                        continue;

                    var instanceName = value.Key;
                    if (!instanceName.Contains("engtype_Cuda") && !instanceName.Contains("engtype_3D") && !instanceName.Contains("engtype_Graphics") && !instanceName.Contains("engtype_Compute"))
                        continue;

                    var parts = instanceName.Split('_');
                    if (parts.Length < 11)
                        continue;

                    var adapterId = string.Join('_', parts.Skip(2).Take(5));
                    var instance = string.Concat(parts.Skip(10)).Replace(" ", string.Empty);
                    if (!gpuUtilization.TryGetValue(adapterId, out var adapterUtilization))
                    {
                        adapterUtilization = new Dictionary<string, double>();
                        gpuUtilization[adapterId] = adapterUtilization;
                    }

                    adapterUtilization.TryGetValue(instance, out var total);
                    adapterUtilization[instance] = total + value.Value;
                }
            }
            catch (Exception)
            {
                // Counters unavailable
            }
            return gpuUtilization;
        }


        /// <summary>
        /// Gets the usage percentage of an engine type.
        /// </summary>
        /// <param name="utilization">The adapter engine utilization.</param>
        /// <param name="engine">The engine type.</param>
        private static int GetEngineUsage(Dictionary<string, double> utilization, string engine)
        {
            return utilization.TryGetValue(engine, out var usage) ? (int)Math.Round(usage) : 0;
        }


        /// <summary>
        /// Creates the CPU update thread.
        /// </summary>
        /// <param name="refreshRate">The refresh rate in milliseconds.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private void CreateUpdateThreadCPU(int refreshRate, CancellationToken cancellationToken)
        {
            _cpuUpdateThread = new Thread(() =>
            {
                try
                {
                    while (!cancellationToken.IsCancellationRequested)
                    {
                        _updateThreadResetEvent.WaitOne();
                        if (cancellationToken.IsCancellationRequested)
                            break;

                        _cpuStatus = CreateStatusCPU();
                        if (cancellationToken.WaitHandle.WaitOne(refreshRate))
                            break;
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Service disposed
                }
            });
            _cpuUpdateThread.Name = "HardwareService CPU";
            _cpuUpdateThread.IsBackground = true;
            _cpuUpdateThread.Start();
        }


        /// <summary>
        /// Creates the GPU and NPU update thread.
        /// </summary>
        /// <param name="refreshRate">The refresh rate in milliseconds.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        private void CreateUpdateThreadGPU(int refreshRate, CancellationToken cancellationToken)
        {
            _gpuUpdateThread = new Thread(() =>
            {
                try
                {
                    while (!cancellationToken.IsCancellationRequested)
                    {
                        _updateThreadResetEvent.WaitOne();
                        if (cancellationToken.IsCancellationRequested)
                            break;

                        if (_gpuCounterQuery.Collect())
                        {
                            var gpuUtilization = GetUtilizationGPU();
                            var gpuMemoryUsage = GetMemoryUsageGPU();
                            var gpuProcessMemoryUsage = GetProcessMemoryUsageGPU(_processIds);
                            _gpuStatus = CreateStatusGPU(gpuUtilization, gpuMemoryUsage, gpuProcessMemoryUsage);
                            _npuStatus = CreateStatusNPU(gpuUtilization, gpuMemoryUsage, gpuProcessMemoryUsage);
                        }

                        if (cancellationToken.WaitHandle.WaitOne(refreshRate))
                            break;
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Service disposed
                }
            });
            _gpuUpdateThread.Name = "HardwareService GPU";
            _gpuUpdateThread.IsBackground = true;
            _gpuUpdateThread.Start();
        }


        /// <summary>
        /// Gets the ready fixed and removable disks.
        /// </summary>
        public IReadOnlyList<DiskDevice> GetDisks()
        {
            var disks = new List<DiskDevice>();
            foreach (var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drive.IsReady || (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable))
                        continue;

                    disks.Add(new DiskDevice(drive.Name, drive.VolumeLabel, drive.DriveFormat, drive.DriveType.ToString(), drive.TotalSize / 1024f / 1024f, drive.AvailableFreeSpace / 1024f / 1024f));
                }
                catch (IOException)
                {
                    // Drive became unavailable
                }
                catch (UnauthorizedAccessException)
                {
                    // Drive not accessible
                }
            }
            return disks;
        }


        /// <summary>
        /// Pauses the status updates.
        /// </summary>
        public void Pause()
        {
            if (!_isDisposed)
                _updateThreadResetEvent.Reset();
        }


        /// <summary>
        /// Resumes the status updates.
        /// </summary>
        public void Resume()
        {
            if (!_isDisposed)
                _updateThreadResetEvent.Set();
        }


        /// <summary>
        /// Stops the update threads and releases the counters.
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _cancellationTokenSource.Cancel();
            _updateThreadResetEvent.Set();
            var isCPUThreadStopped = _cpuUpdateThread.Join(_shutdownTimeout);
            var isGPUThreadStopped = _gpuUpdateThread.Join(_shutdownTimeout);
            if (!isCPUThreadStopped || !isGPUThreadStopped)
                return;

            _gpuCounterQuery.Dispose();
            _updateThreadResetEvent.Dispose();
            _cancellationTokenSource.Dispose();
        }


        private record struct GPUMemory(ulong SharedUsage, ulong DedicatedUsage);
    }


    public interface IHardwareService : IDisposable
    {
        CPUDevice CPUDevice { get; }
        CPUStatus CPUStatus { get; }

        NPUDevice NPUDevice { get; }
        NPUStatus NPUStatus { get; }

        GPUDevice[] GPUDevices { get; }
        GPUStatus[] GPUStatus { get; }

        void Pause();
        void Resume();

        IReadOnlyList<DeviceModel> GetGPUDevices();
        IReadOnlyList<DeviceModel> GetDevices();
        IReadOnlyList<DiskDevice> GetDisks();
    }


    /// <summary>
    /// DiskDevice structure, sizes in MB.
    /// </summary>
    public record DiskDevice(string Name, string Label, string Format, string DriveType, float SizeTotal, float SizeAvailable);



    public record CPUDevice
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public float MemoryTotal { get; set; }
    }

    public record struct CPUStatus
    {
        public CPUStatus(CPUDevice device)
        {
            Id = device.Id;
            Name = device.Name;
            MemoryTotal = device.MemoryTotal;
        }

        public int Id { get; }
        public string Name { get; }

        public float MemoryTotal { get; }

        public int Usage { get; set; }
        public int MemoryUsage { get; set; }
        public float MemoryAvailable { get; set; }
        public float ProcessMemoryUsage { get; set; }
    }

    public record struct GPUStatus
    {
        public GPUStatus(GPUDevice device)
        {
            Id = device.Id;
            Name = device.Name;
            MemoryTotal = device.MemoryTotal;
            SharedMemoryTotal = device.SharedMemoryTotal;
        }

        public int Id { get; set; }
        public string Name { get; set; }

        public float MemoryTotal { get; set; }
        public float MemoryUsage { get; set; }

        public float SharedMemoryTotal { get; set; }
        public float SharedMemoryUsage { get; set; }

        public float ProcessMemoryUsage { get; set; }
        public float ProcessSharedMemoryUsage { get; set; }

        public int UsageCuda { get; set; }
        public int UsageCompute { get; set; }
        public int UsageCompute1 { get; set; }
        public int UsageGraphics { get; set; }
        public int UsageGraphics1 { get; set; }
    }

    public record struct NPUStatus
    {
        public NPUStatus(NPUDevice device)
        {
            Id = device.Id;
            Name = device.Name;
            MemoryTotal = device.MemoryTotal;
        }

        public int Id { get; set; }
        public string Name { get; set; }

        public int Usage { get; set; }
        public float MemoryTotal { get; set; }
        public float MemoryUsage { get; set; }

        public float ProcessMemoryUsage { get; set; }
        public float ProcessSharedMemoryUsage { get; set; }
    }

    public static class DeviceInterop
    {
        [return: MarshalAs(UnmanagedType.Bool)]
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);


        public static MemoryStatusEx GetMemoryStatus()
        {
            var memStatus = new MemoryStatusEx();
            GlobalMemoryStatusEx(ref memStatus);
            return memStatus;
        }


        /// <summary>
        /// Gets the system idle, kernel and user times.
        /// </summary>
        public static CPUTimes GetCPUTimes()
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user))
                return default;

            return new CPUTimes(idle, kernel, user);
        }


        /// <summary>
        /// Gets a process and all of its descendant processes, e.g. Amuse and its AmuseHost processes.
        /// </summary>
        /// <param name="rootProcessId">The root process id.</param>
        public static HashSet<int> GetProcessTree(int rootProcessId)
        {
            var processTree = new HashSet<int> { rootProcessId };
            var snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snapshot == INVALID_HANDLE_VALUE)
                return processTree;

            try
            {
                var processes = new List<(int ProcessId, int ParentId)>();
                var entry = new ProcessEntry32 { Size = (uint)Marshal.SizeOf<ProcessEntry32>() };
                if (Process32FirstW(snapshot, ref entry))
                {
                    do
                    {
                        processes.Add(((int)entry.ProcessId, (int)entry.ParentProcessId));
                    }
                    while (Process32NextW(snapshot, ref entry));
                }

                var isChanged = true;
                while (isChanged)
                {
                    isChanged = false;
                    foreach (var (processId, parentId) in processes)
                    {
                        if (processId != parentId && processTree.Contains(parentId) && processTree.Add(processId))
                            isChanged = true;
                    }
                }
            }
            finally
            {
                CloseHandle(snapshot);
            }
            return processTree;
        }


        /// <summary>
        /// Gets the total working set of the given processes, in bytes.
        /// </summary>
        /// <param name="processIds">The process ids.</param>
        public static ulong GetWorkingSet(IEnumerable<int> processIds)
        {
            ulong workingSet = 0;
            foreach (var processId in processIds)
            {
                var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
                if (process == IntPtr.Zero)
                    continue;

                try
                {
                    var counters = new ProcessMemoryCounters { Size = (uint)Marshal.SizeOf<ProcessMemoryCounters>() };
                    if (K32GetProcessMemoryInfo(process, ref counters, counters.Size))
                        workingSet += (ulong)counters.WorkingSetSize;
                }
                finally
                {
                    CloseHandle(process);
                }
            }
            return workingSet;
        }


        private const uint TH32CS_SNAPPROCESS = 0x00000002;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry32 entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry32 entry);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool K32GetProcessMemoryInfo(IntPtr process, ref ProcessMemoryCounters counters, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry32
        {
            public uint Size;
            public uint Usage;
            public uint ProcessId;
            public IntPtr DefaultHeapId;
            public uint ModuleId;
            public uint Threads;
            public uint ParentProcessId;
            public int PriorityClassBase;
            public uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string ExeFile;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessMemoryCounters
        {
            public uint Size;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
        }

    }

    /// <summary>
    /// System CPU times in 100ns units, kernel time includes idle time.
    /// </summary>
    public record struct CPUTimes(ulong Idle, ulong Kernel, ulong User);


    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysicalMemory;
        public ulong AvailablePhysicalMemory;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;

        public MemoryStatusEx()
        {
            Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));
        }
    }


    /// <summary>
    /// Reads wildcard Windows performance counters through PDH, which is far cheaper than the WMI formatted performance classes.
    /// </summary>
    public sealed class PerformanceCounterQuery : IDisposable
    {
        private const uint PDH_FMT_DOUBLE = 0x00000200;
        private const uint PDH_FMT_NOCAP100 = 0x00008000;
        private const uint PDH_MORE_DATA = 0x800007D2;
        private const uint PDH_CSTATUS_VALID_DATA = 0x00000000;
        private const uint PDH_CSTATUS_NEW_DATA = 0x00000001;

        private readonly Dictionary<string, IntPtr> _counters = new Dictionary<string, IntPtr>();
        private IntPtr _query;
        private bool _isDisposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="PerformanceCounterQuery"/> class.
        /// </summary>
        /// <param name="counterPaths">The English counter paths, e.g. \GPU Engine(*)\Utilization Percentage.</param>
        public PerformanceCounterQuery(params string[] counterPaths)
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0)
            {
                _query = IntPtr.Zero;
                return;
            }

            foreach (var counterPath in counterPaths)
            {
                if (PdhAddEnglishCounter(_query, counterPath, IntPtr.Zero, out var counter) == 0)
                    _counters[counterPath] = counter;
            }
        }


        /// <summary>
        /// Collects a new sample for every counter in the query.
        /// </summary>
        /// <returns><c>true</c> if the sample was collected, otherwise <c>false</c>.</returns>
        public bool Collect()
        {
            if (_isDisposed || _query == IntPtr.Zero)
                return false;

            return PdhCollectQueryData(_query) == 0;
        }


        /// <summary>
        /// Gets the formatted value of each instance of a counter from the last collected sample.
        /// Rate counters return no values until two samples have been collected.
        /// </summary>
        /// <param name="counterPath">The counter path.</param>
        /// <returns>The value for each instance name.</returns>
        public Dictionary<string, double> GetValues(string counterPath)
        {
            var values = new Dictionary<string, double>();
            if (_isDisposed || !_counters.TryGetValue(counterPath, out var counter))
                return values;

            uint bufferSize = 0;
            uint itemCount = 0;
            var status = PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref bufferSize, ref itemCount, IntPtr.Zero);
            if (status != PDH_MORE_DATA || bufferSize == 0)
                return values;

            var buffer = Marshal.AllocHGlobal((int)bufferSize);
            try
            {
                status = PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref bufferSize, ref itemCount, buffer);
                if (status != 0)
                    return values;

                var itemSize = Marshal.SizeOf<PdhCounterValueItem>();
                for (int i = 0; i < itemCount; i++)
                {
                    var item = Marshal.PtrToStructure<PdhCounterValueItem>(buffer + (i * itemSize));
                    if (item.CStatus != PDH_CSTATUS_VALID_DATA && item.CStatus != PDH_CSTATUS_NEW_DATA)
                        continue;

                    var name = Marshal.PtrToStringUni(item.Name);
                    if (string.IsNullOrEmpty(name))
                        continue;

                    values.TryGetValue(name, out var existing);
                    values[name] = existing + item.Value;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return values;
        }


        /// <summary>
        /// Closes the query and releases its counters.
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            if (_query != IntPtr.Zero)
            {
                PdhCloseQuery(_query);
                _query = IntPtr.Zero;
            }
            _counters.Clear();
        }


        [StructLayout(LayoutKind.Sequential)]
        private struct PdhCounterValueItem
        {
            public IntPtr Name;
            public uint CStatus;
            public double Value;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhOpenQuery(string dataSource, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhAddEnglishCounter(IntPtr query, string counterPath, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize, ref uint itemCount, IntPtr itemBuffer);

        [DllImport("pdh.dll")]
        private static extern uint PdhCloseQuery(IntPtr query);
    }
}
