using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Amuse.Host.OnnxRuntime
{
    /// <summary>
    /// Enumerates the adapters exactly the way the DirectML execution provider numbers them.
    /// </summary>
    /// <remarks>
    /// <c>AppendExecutionProvider_DML(deviceId)</c> takes an index into <c>IDXGIFactory1.EnumAdapters1</c>,
    /// not the application's device number, so the device has to be translated to an adapter index here.
    /// The index cannot be cached across processes: adapter order depends on the per-application GPU
    /// preference, and the same call returns a different order inside this process.
    /// </remarks>
    internal static class DxgiAdapters
    {
        internal sealed class AdapterInfo
        {
            public int Index { get; init; }
            public string Description { get; init; }
            public uint VendorId { get; init; }
            public uint LuidLow { get; init; }
            public long DedicatedVideoMemory { get; init; }
        }

        private static readonly Guid Factory1Iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");

        [StructLayout(LayoutKind.Sequential)]
        private struct Luid
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDesc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideoMemory;
            public UIntPtr DedicatedSystemMemory;
            public UIntPtr SharedSystemMemory;
            public Luid AdapterLuid;
        }

        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIFactory1
        {
            [PreserveSig] int SetPrivateData(ref Guid name, uint size, IntPtr data);
            [PreserveSig] int SetPrivateDataInterface(ref Guid name, IntPtr unknown);
            [PreserveSig] int GetPrivateData(ref Guid name, ref uint size, IntPtr data);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr parent);
            [PreserveSig] int EnumAdapters(uint index, out IntPtr adapter);
            [PreserveSig] int MakeWindowAssociation(IntPtr hwnd, uint flags);
            [PreserveSig] int GetWindowAssociation(out IntPtr hwnd);
            [PreserveSig] int CreateSwapChain(IntPtr device, IntPtr desc, out IntPtr swapChain);
            [PreserveSig] int CreateSoftwareAdapter(IntPtr module, out IntPtr adapter);
            [PreserveSig] int EnumAdapters1(uint index, out IDXGIAdapter1 adapter);
            [PreserveSig] int IsCurrent();
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter1
        {
            [PreserveSig] int SetPrivateData(ref Guid name, uint size, IntPtr data);
            [PreserveSig] int SetPrivateDataInterface(ref Guid name, IntPtr unknown);
            [PreserveSig] int GetPrivateData(ref Guid name, ref uint size, IntPtr data);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr parent);
            [PreserveSig] int EnumOutputs(uint index, out IntPtr output);
            [PreserveSig] int GetDesc(out AdapterDesc desc);
            [PreserveSig] int CheckInterfaceSupport(ref Guid riid, out long umdVersion);
            [PreserveSig] int GetDesc1(out IntPtr desc);
        }

        [DllImport("dxgi.dll", ExactSpelling = true)]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1 factory);

        /// <summary>
        /// Finds the adapter whose LUID matches the device reported by the application.
        /// </summary>
        /// <param name="hardwareLuid">The device LUID, as exposed by the application device model.</param>
        /// <returns>The matching adapter, or null when no adapter reports that LUID.</returns>
        public static AdapterInfo FindByLuid(int hardwareLuid)
        {
            foreach (var adapter in Enumerate())
            {
                if (adapter.LuidLow == (uint)hardwareLuid)
                    return adapter;
            }

            return null;
        }

        /// <summary>
        /// Enumerates the hardware adapters in the order used by DirectML.
        /// </summary>
        /// <returns>The adapters, each with the index DirectML expects.</returns>
        public static List<AdapterInfo> Enumerate()
        {
            var adapters = new List<AdapterInfo>();
            var iid = Factory1Iid;
            var result = CreateDXGIFactory1(ref iid, out var factory);
            if (result < 0)
                throw new Exception($"CreateDXGIFactory1 failed with 0x{result:X8}");

            try
            {
                for (uint index = 0; index < 8; index++)
                {
                    if (factory.EnumAdapters1(index, out var adapter) != 0)
                        break;

                    try
                    {
                        if (adapter.GetDesc(out var desc) != 0)
                            continue;

                        adapters.Add(new AdapterInfo
                        {
                            Index = (int)index,
                            Description = desc.Description,
                            VendorId = desc.VendorId,
                            LuidLow = desc.AdapterLuid.LowPart,
                            DedicatedVideoMemory = (long)desc.DedicatedVideoMemory.ToUInt64()
                        });
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(adapter);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(factory);
            }

            return adapters;
        }
    }
}
