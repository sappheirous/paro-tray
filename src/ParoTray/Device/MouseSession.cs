using System;
using System.IO;
using System.Threading;
using static ParoTray.Device.MouseSettings;

namespace ParoTray.Device;

internal sealed class MouseSession
{
    private readonly Func<byte[], byte[]> exchange;
    private readonly string path;

    internal MouseSession(string path, Func<byte[], byte[]> exchange)
    {
        this.path = path;
        this.exchange = exchange;
    }

    private byte[] Command(byte page, byte command, byte profile, int value = 0, DpiTable table = null)
    {
        byte[] request = new byte[65];
        request[3] = 2;
        bool sleep = page == 0 && (command & 0x7f) == (byte)Setting.Sleep;
        bool profileCommand = page == 0 && (command & 0x7f) == (byte)Setting.Profile;
        request[4] = (byte)(
            profileCommand ? 1
            : sleep ? 3
            : 2
        );
        request[5] = page;
        request[6] = command;
        request[7] = profile;
        request[8] = (byte)(sleep ? value >> 8 : value);
        if (sleep)
        {
            request[9] = (byte)(value & 255);
        }

        bool readTable = page == 1 && command == 0x81;
        if (readTable)
        {
            request[4] = 10;
            request[8] = DpiTable.MaxStages;
        }
        table?.Fill(request);
        byte[] reply = exchange(request);
        if (
            reply == null
            || reply.Length != 65
            || reply[0] != 0
            || reply[1] != 0xa1
            || reply[2] != 0
            || reply[3] != 2
            || reply[5] != page
            || reply[6] != command
        )
        {
            throw new IOException("Mouse did not confirm the command.");
        }

        if (
            command >= 0x80
            && ((!readTable && reply[4] != request[4]) || (!profileCommand && reply[7] != profile))
        )
        {
            throw new InvalidDataException("Unexpected profile reply.");
        }

        return reply;
    }

    internal byte Active()
    {
        byte id = Command(0, 0x85, 0)[7];
        if (Array.IndexOf(Profiles, (int)id) < 0)
        {
            throw new InvalidDataException("Unknown profile.");
        }

        return id;
    }

    private int ReadRaw(byte profile, Setting key)
    {
        if (key == Setting.Profile)
        {
            return Active();
        }

        if (key == Setting.Sleep)
        {
            byte[] r = Command(0, 0x87, profile);
            return (r[8] << 8) | r[9];
        }
        byte page = (byte)((int)key >> 8);
        byte command = (byte)(0x80 | ((int)key & 0x7f));
        return Decode(key, Command(page, command, profile)[8]);
    }

    private int Read(byte profile, Setting key)
    {
        int current = ReadRaw(profile, key);
        if (key == Setting.Mode && current == Competition && ReadRaw(profile, Setting.Tracking) == 1)
        {
            return Fps20K;
        }

        return current;
    }

    private int ReadOptional(byte id, Setting key)
    {
        try
        {
            return Read(id, key);
        }
        catch (InvalidDataException)
        {
            return -1;
        }
        catch (IOException)
        {
            return -1;
        }
    }

    internal MouseSettings ReadAll()
    {
        byte id = Active();
        int rate = Read(id, Setting.Rate),
            lod = Read(id, Setting.Lod);
        int mode = Read(id, Setting.Mode),
            sleep = Read(id, Setting.Sleep);
        bool sync = Read(id, Setting.Sync) == 1;
        int debounce = ReadOptional(id, Setting.Debounce);
        int ripple = ReadOptional(id, Setting.Ripple);
        int snap = ReadOptional(id, Setting.AngleSnap);
        DpiTable dpi = null;
        // An unsupported DPI report must not disable unrelated settings.
        try
        {
            dpi = ReadDpi(id);
        }
        catch (InvalidDataException) { }
        catch (IOException) { }
        if (Active() != id)
        {
            throw new IOException("Active profile changed.");
        }

        return new MouseSettings(path, id, rate, lod, mode, sync, sleep, dpi, debounce, ripple, snap);
    }

    private DpiTable ReadDpi(byte id)
    {
        byte[] table = Command(1, 0x81, id);
        byte split = Command(1, 0x8d, id)[8];
        byte stage = Command(1, 0x82, id)[8];
        return DpiTable.Parse(table, stage, split);
    }

    private MouseSettings ApplyDpi(MouseSettings before, Setting key, int value)
    {
        byte id = before.Profile;
        if (before.Path != path || before.Dpi == null || Active() != id)
        {
            throw new IOException("Mouse or profile changed.");
        }

        DpiTable expected = before.Dpi.Change(key, value);
        if (!before.Dpi.Same(ReadDpi(id)) || Active() != id)
        {
            throw new IOException("DPI settings changed. Reopen the menu.");
        }

        if (expected.Same(before.Dpi))
        {
            return before;
        }

        try
        {
            if (key == Setting.Stage)
            {
                Command(1, 0x02, id, expected.Stage);
            }
            else
            {
                Command(1, 0x01, id, 0, expected);
            }
        }
        catch (IOException)
        {
            Thread.Sleep(150);
        } // Check for a lost acknowledgement.
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (attempt > 0)
            {
                Thread.Sleep(150);
            }

            MouseSettings after;
            try
            {
                after = ReadAll();
            }
            catch (IOException)
            {
                continue;
            }

            if (after.Profile != id)
            {
                throw new IOException("Profile changed.");
            }

            if (expected.Same(after.Dpi))
            {
                return after;
            }
        }
        throw new IOException("Could not verify DPI.");
    }

    private void Write(byte id, Setting key, int value, int encoded)
    {
        if (Active() != id)
        {
            throw new IOException("Active profile changed.");
        }

        try
        {
            if (key == Setting.Profile)
            {
                Command(0, 0x05, (byte)value);
            }
            else if (key == Setting.Sleep)
            {
                Command(0, 0x07, id, value);
            }
            else
            {
                Command((byte)((int)key >> 8), (byte)((int)key & 0xff), id, encoded);
            }
        }
        catch (IOException)
        {
            // Changing modes can interrupt the acknowledgement. Verify, never resend.
            Thread.Sleep(150);
        }

        // The receiver can briefly report the old slot while loading a profile.
        int attempts = key == Setting.Profile ? 9 : 3;
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            if (attempt > 0)
            {
                Thread.Sleep(150);
            }

            try
            {
                if (ReadRaw(id, key) == value)
                {
                    return;
                }
            }
            catch (IOException)
            {
                if (attempt == attempts - 1)
                {
                    throw;
                }
            }
        }
        throw new IOException("Mouse did not confirm the requested value.");
    }

    private void ChangeMode(byte id, int previous, int next)
    {
        // 20K FPS requires Competition. Clear tracking before leaving it.
        if (previous == Fps20K)
        {
            Write(id, Setting.Tracking, 0, 0);
        }

        if (next == HighSpeed)
        {
            Write(id, Setting.Mode, 0, 0);
        }
        else
        {
            if (previous == HighSpeed)
            {
                Write(id, Setting.Mode, 1, 1);
            }

            int tracking = next == Fps20K ? 1 : 0;
            if (ReadRaw(id, Setting.Tracking) != tracking)
            {
                Write(id, Setting.Tracking, tracking, tracking);
            }
        }
    }

    internal MouseSettings Apply(MouseSettings before, Setting key, int value)
    {
        if (key == Setting.Dpi || key == Setting.Stage)
        {
            return ApplyDpi(before, key, value);
        }

        int code = value;
        int[] allowed =
            key == Setting.Profile ? Profiles
            : key == Setting.Sleep ? SleepTimes
            : key == Setting.Mode ? Modes
            : null;
        if (allowed == null)
        {
            code = Encode(key, value, before.Rates);
        }
        else if (Array.IndexOf(allowed, value) < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        byte id = before.Profile;
        if (before.Path != path || Active() != id || Read(id, key) != before.Get(key))
        {
            throw new IOException("Device or setting changed. Reopen the menu.");
        }

        if (value == before.Get(key))
        {
            return before;
        }

        if (key == Setting.Mode)
        {
            ChangeMode(id, before.Mode, value);
        }
        else
        {
            Write(id, key, value, code);
        }

        if (key == Setting.Profile)
        {
            id = (byte)value;
        }

        MouseSettings after;
        try
        {
            after = ReadAll();
        }
        catch (IOException)
        {
            Thread.Sleep(150);
            after = ReadAll();
        }

        if (after.Profile != id || after.Get(key) != value)
        {
            throw new IOException("Could not verify the new setting.");
        }

        return after;
    }
}
