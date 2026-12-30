using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BurstProfile;

/// <summary>Talks to the vendor-specific HID interface of the mouse via feature reports.</summary>
internal sealed class Mouse : IDisposable
{
    private const string HardwareId = "vid_1e7d&pid_2de1";
    private const ushort VendorUsagePage = 0xFF01;

    private const byte StatusReport = 0x04;
    private const byte ActiveSlotReport = 0x05;

    private const byte StatusOk = 1;
    private const byte StatusBusy = 3;

    private const int MaxAttempts = 3;
    private const int MaxStatusPolls = 20;

    private readonly SafeFileHandle device;

    private Mouse(SafeFileHandle device) => this.device = device;

    public static Mouse Open()
    {
        foreach (string path in NativeMethods.GetHidDevicePaths())
        {
            if (path.IndexOf(HardwareId, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            SafeFileHandle device = NativeMethods.OpenDevice(path);
            if (!device.IsInvalid && NativeMethods.GetUsagePage(device) == VendorUsagePage)
            {
                return new Mouse(device);
            }

            device.Dispose();
        }

        throw new InvalidOperationException("No ROCCAT Burst Pro found.");
    }

    public void Dispose() => device.Dispose();

    public int ReadActiveSlot(int slotCount)
    {
        byte[] report = Read(ActiveSlotReport, 4);
        int slot = report[2];
        return slot < slotCount
            ? slot
            : throw new InvalidDataException($"Unexpected response from the mouse: {BitConverter.ToString(report)}");
    }

    /// <summary>
    /// Writes all data of a profile. The mouse only holds the active one,
    /// so changing just the slot number would have no effect.
    /// </summary>
    public void Apply(Profile profile)
    {
        IReadOnlyList<byte[]> reports = profile.GetReports();
        byte[][] macros = [.. profile.GetMacroReports()];

        // Swarm may access the mouse at the same time, so verify the result and retry if necessary.
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            if (reports.All(Write) && macros.All(WriteMacro) && reports.All(IsStored))
            {
                return;
            }
        }

        throw new IOException("The mouse did not accept the profile.");
    }

    private bool WriteMacro(byte[] report)
    {
        bool written = Write(report);
        Thread.Sleep(500);
        return written;
    }

    private bool Write(byte[] report)
    {
        if (!NativeMethods.HidD_SetFeature(device, report, report.Length))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        Thread.Sleep(150);
        for (int poll = 0; poll < MaxStatusPolls; poll++)
        {
            byte status = Read(StatusReport, 4)[1];
            if (status != StatusBusy)
            {
                return status == StatusOk;
            }

            Thread.Sleep(50);
        }

        return false;
    }

    private bool IsStored(byte[] report) => Read(report[0], report.Length).SequenceEqual(report);

    private byte[] Read(byte reportId, int length)
    {
        byte[] report = new byte[length];
        report[0] = reportId;
        return NativeMethods.HidD_GetFeature(device, report, length)
            ? report
            : throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
