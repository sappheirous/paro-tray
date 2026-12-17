using System;
using System.Runtime.InteropServices;

namespace ParoTray.Device;

// Configuration Manager calls back on a worker thread. Only signal a change
// here, never wait on the UI or send HID requests from a device callback.
internal sealed class ParoWatcher : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Size = 416)] // header + WCHAR[MAX_DEVICE_ID_LEN]
    private struct Filter
    {
        public int Size;
        public int Flags;
        public int Type;
        public int Reserved;
        public Guid ClassGuid;
    }

    private delegate int Callback(IntPtr handle, IntPtr context, int action, IntPtr data, int bytes);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Register_Notification(
        ref Filter filter,
        IntPtr context,
        Callback callback,
        out IntPtr handle
    );

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Unregister_Notification(IntPtr handle);

    private readonly Callback callback;
    private readonly Action<int, bool> notify;
    private IntPtr handle;
    internal bool Active => handle != IntPtr.Zero;

    internal ParoWatcher(Action<int, bool> notify)
    {
        this.notify = notify;
        callback = OnEvent;
        Filter filter = new() { Size = Marshal.SizeOf(typeof(Filter)), ClassGuid = ParoDevice.HidClass };
        try
        {
            if (CM_Register_Notification(ref filter, IntPtr.Zero, callback, out handle) != 0)
            {
                handle = IntPtr.Zero;
            }
        }
        catch (EntryPointNotFoundException)
        {
            handle = IntPtr.Zero;
        }
    }

    private int OnEvent(IntPtr registration, IntPtr context, int action, IntPtr data, int bytes)
    {
        const int linkOffset = 24; // CM_NOTIFY_EVENT_DATA: filter type, reserved, GUID
        if ((action != 0 && action != 1) || data == IntPtr.Zero || bytes <= linkOffset)
        {
            return 0;
        }

        string path = Marshal.PtrToStringUni(IntPtr.Add(data, linkOffset), (bytes - linkOffset) / 2);
        int index = ParoDevice.InterfaceIndex(path);
        if (index >= 0)
        {
            notify(index, action == 0);
        }

        return 0;
    }

    public void Dispose()
    {
        if (!Active)
        {
            return;
        }

        CM_Unregister_Notification(handle);
        handle = IntPtr.Zero;
        GC.KeepAlive(callback);
    }
}
