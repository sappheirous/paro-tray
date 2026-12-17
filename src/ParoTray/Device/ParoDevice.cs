using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace ParoTray.Device;

internal static class ParoDevice
{
    internal static readonly Guid HidClass = new("4d1e55b2-f16f-11cf-88cb-001111000030");

    private static readonly object deviceLock = new();

    // The cable takes precedence while the wireless receiver remains plugged in.
    private static readonly string[] productIds = { "0007", "000E", "000D" };
    private static readonly string[] connectionNames = { "USB", "8K · 2.4 GHz", "1K · 2.4 GHz" };

    internal static int InterfaceIndex(string path)
    {
        if (path == null)
        {
            return -1;
        }

        for (int i = 0; i < productIds.Length; i++)
        {
            if (
                path.StartsWith(
                    @"\\?\hid#vid_37b0&pid_" + productIds[i] + "&mi_02#",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return i;
            }
        }

        return -1;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_List_SizeW(
        out int length,
        ref Guid type,
        string id,
        int flags
    );

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_ListW(
        ref Guid type,
        string id,
        [Out] char[] paths,
        int length,
        int flags
    );

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string path,
        uint access,
        int share,
        IntPtr security,
        int disposition,
        int flags,
        IntPtr template
    );

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);

    [DllImport("hid.dll")]
    private static extern bool HidD_FreePreparsedData(IntPtr data);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] request, int length);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetFeature(SafeFileHandle handle, [In, Out] byte[] reply, int length);

    private static string[] Paths()
    {
        Guid hid = HidClass;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (CM_Get_Device_Interface_List_SizeW(out int length, ref hid, null, 0) != 0)
            {
                break;
            }

            char[] paths = new char[length];
            int result = CM_Get_Device_Interface_ListW(ref hid, null, paths, length, 0);
            if (result == 0)
            {
                return new string(paths).Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
            }

            if (result != 0x1A)
            {
                break;
            }
        }

        return null;
    }

    internal static BatterySample Poll()
    {
        lock (deviceLock)
        {
            return PollBattery();
        }
    }

    private static BatterySample PollBattery()
    {
        try
        {
            string[] paths = Paths();
            if (paths == null)
            {
                return new BatterySample("Could not list devices");
            }

            BatterySample failure = null;
            for (int i = 0; i < productIds.Length; i++)
            {
                foreach (string path in paths)
                {
                    if (InterfaceIndex(path) != i)
                    {
                        continue;
                    }

                    BatterySample reading;
                    try
                    {
                        reading = Read(path);
                    }
                    catch (Win32Exception ex)
                    {
                        reading = new BatterySample("USB error " + ex.NativeErrorCode);
                    }
                    reading.Connection = connectionNames[i];
                    if (reading.Level >= 0)
                    {
                        return reading;
                    }

                    failure ??= reading;
                }

                // While USB is enumerated a receiver may still return its old status.
                if (failure != null && failure.Wired)
                {
                    return failure;
                }
            }

            return failure ?? new BatterySample("Device not found");
        }
        catch (Exception ex)
        {
            return new BatterySample("Read error 0x" + ex.HResult.ToString("X8"));
        }
    }

    private static string Validate(SafeFileHandle handle)
    {
        if (handle.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        if (!HidD_GetPreparsedData(handle, out IntPtr data))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        ushort[] caps = new ushort[32];
        try
        {
            if (HidP_GetCaps(data, caps) != 0x110000)
            {
                return "Unknown USB interface";
            }
        }
        finally
        {
            HidD_FreePreparsedData(data);
        }

        if (caps[1] != 0xffff || caps[0] != 0 || caps[4] != 65)
        {
            return "Unsupported USB interface";
        }

        return null;
    }

    private static SafeFileHandle OpenDevice(string path)
    {
        const uint readWrite = 0xC0000000;
        const int shareReadWrite = 3;
        const int openExisting = 3;
        return CreateFileW(path, readWrite, shareReadWrite, IntPtr.Zero, openExisting, 0, IntPtr.Zero);
    }

    private static BatterySample Read(string path)
    {
        using (SafeFileHandle handle = OpenDevice(path))
        {
            string error = Validate(handle);
            if (error != null)
            {
                return new BatterySample(error);
            }

            // Report ID 0 followed by the Aurora battery status request.
            byte[] request = new byte[65];
            request[3] = 2;
            request[4] = 2;
            request[6] = 0x83;
            if (!HidD_SetFeature(handle, request, request.Length))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            Thread.Sleep(100);
            byte[] reply = new byte[65];
            if (!HidD_GetFeature(handle, reply, reply.Length))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            BatterySample sample = Parse(reply);
            if (sample.Level >= 0)
            {
                // Keep the valid battery reading even if the profile query fails.
                var session = new MouseSession(path, packet => Exchange(handle, packet));
                try
                {
                    sample.Profile = session.Active();
                }
                catch (IOException) { }
                catch (InvalidDataException) { }
            }

            return sample;
        }
    }

    internal static BatterySample Parse(byte[] reply)
    {
        if (
            reply.Length < 9
            || reply[0] != 0
            || reply[1] != 0xa1
            || reply[2] != 0
            || reply[3] != 2
            || reply[4] != 2
            || reply[5] != 0
            || reply[6] != 0x83
            || reply[7] > 1
            || reply[8] > 100
        )
        {
            return new BatterySample("Mouse not responding");
        }

        return new BatterySample(null) { Level = reply[8], Charging = reply[7] == 1 };
    }

    private static byte[] Exchange(SafeFileHandle handle, byte[] request)
    {
        bool reading = request[6] >= 0x80;
        for (int send = 0; send < (reading ? 2 : 1); send++)
        {
            if (!HidD_SetFeature(handle, request, request.Length))
            {
                throw new IOException("USB request failed.");
            }

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Thread.Sleep(attempt == 0 && !reading ? 100 : 25);
                byte[] reply = new byte[65];
                if (!HidD_GetFeature(handle, reply, reply.Length))
                {
                    break;
                }

                if (reply[1] == 0xa1 && reply[5] == request[5] && reply[6] == request[6])
                {
                    return reply;
                }

                if (reply[1] == 0xa2)
                {
                    throw new IOException("Unsupported request.");
                }
            }
        }
        throw new IOException("Mouse not responding.");
    }

    internal static MouseSettings Settings(
        MouseSettings previous = null,
        Setting key = Setting.Rate,
        int value = 0
    )
    {
        lock (deviceLock)
        {
            string[] paths = Paths();
            if (paths == null)
            {
                throw new IOException("Could not list devices.");
            }

            for (int i = 0; i < productIds.Length; i++)
            {
                string path = null;
                foreach (string candidate in paths)
                {
                    if (InterfaceIndex(candidate) != i)
                    {
                        continue;
                    }

                    if (path != null)
                    {
                        throw new IOException("Multiple matching mice.");
                    }

                    path = candidate;
                }

                if (path == null)
                {
                    continue;
                }

                using (SafeFileHandle handle = OpenDevice(path))
                {
                    string error = Validate(handle);
                    if (error != null)
                    {
                        throw new IOException(error);
                    }

                    var session = new MouseSession(path, request => Exchange(handle, request));
                    return previous == null ? session.ReadAll() : session.Apply(previous, key, value);
                }
            }
            throw new IOException("Device not found.");
        }
    }
}
