using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace BurstProfile;

/// <summary>The parts of the Windows HID and device APIs that are needed to find and access the mouse.</summary>
internal static class NativeMethods
{
    private const int PresentDeviceInterfaces = 0x12; // DIGCF_PRESENT | DIGCF_DEVICEINTERFACE
    private const int ShareReadWrite = 3;
    private const int OpenExisting = 3;

    public static IEnumerable<string> GetHidDevicePaths()
    {
        HidD_GetHidGuid(out Guid hid);
        using DeviceInfoSet devices = SetupDiGetClassDevs(ref hid, null, IntPtr.Zero, PresentDeviceInterfaces);
        var item = new DeviceInterfaceData { Size = Marshal.SizeOf<DeviceInterfaceData>() };
        for (int i = 0; SetupDiEnumDeviceInterfaces(devices, IntPtr.Zero, ref hid, i, ref item); i++)
        {
            if (GetDevicePath(devices, ref item) is { } path)
            {
                yield return path;
            }
        }
    }

    /// <summary>Opens a device without read or write access, which is sufficient for feature reports.</summary>
    public static SafeFileHandle OpenDevice(string path) =>
        CreateFile(path, 0, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);

    public static ushort? GetUsagePage(SafeFileHandle device)
    {
        if (!HidD_GetPreparsedData(device, out IntPtr data))
        {
            return null;
        }

        _ = HidP_GetCaps(data, out HidCapabilities capabilities);
        _ = HidD_FreePreparsedData(data);
        return capabilities.UsagePage;
    }

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_GetFeature(SafeFileHandle device, byte[] report, int length);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_SetFeature(SafeFileHandle device, byte[] report, int length);

    private static string? GetDevicePath(DeviceInfoSet devices, ref DeviceInterfaceData item)
    {
        _ = SetupDiGetDeviceInterfaceDetail(devices, ref item, IntPtr.Zero, 0, out int size, IntPtr.Zero);
        IntPtr detail = Marshal.AllocHGlobal(size);
        try
        {
            // SP_DEVICE_INTERFACE_DETAIL_DATA: the size of its fixed part, followed by the path
            Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
            return SetupDiGetDeviceInterfaceDetail(devices, ref item, detail, size, out _, IntPtr.Zero)
                ? Marshal.PtrToStringUni(detail + sizeof(int))
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(detail);
        }
    }

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid guid);

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_FreePreparsedData(IntPtr data);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr data, out HidCapabilities capabilities);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", CharSet = CharSet.Unicode)]
    private static extern DeviceInfoSet SetupDiGetClassDevs(ref Guid guid, string? enumerator, IntPtr parent, int flags);

    [DllImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        DeviceInfoSet devices, IntPtr device, ref Guid guid, int index, ref DeviceInterfaceData item);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        DeviceInfoSet devices, ref DeviceInterfaceData item, IntPtr detail, int size, out int requiredSize, IntPtr device);

    [DllImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr devices);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string path, int access, int share, IntPtr security, int disposition, int flags, IntPtr template);

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInterfaceData
    {
        public int Size;
        public Guid InterfaceClass;
        public int Flags;
        public IntPtr Reserved;
    }

    /// <summary>HIDP_CAPS, 64 bytes, of which only the usage page is of interest.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct HidCapabilities
    {
        public ushort Usage;
        public ushort UsagePage;
    }

    private sealed class DeviceInfoSet : SafeHandleZeroOrMinusOneIsInvalid
    {
        private DeviceInfoSet()
            : base(ownsHandle: true)
        {
        }

        protected override bool ReleaseHandle() => SetupDiDestroyDeviceInfoList(handle);
    }
}
