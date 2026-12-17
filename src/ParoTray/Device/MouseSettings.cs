using System;
using System.IO;

namespace ParoTray.Device;

internal sealed class MouseSettings
{
    internal static readonly int[] ReceiverRates = { 500, 1000, 2000, 4000, 8000 };
    internal static readonly int[] StandardRates = { 125, 250, 500, 1000 };
    internal static readonly int[] Heights = { 7, 10, 20 }; // tenths of a millimetre
    internal static readonly int[] Profiles = { 1, 2, 3 };
    internal static readonly int[] SleepTimes = { 10, 30, 60, 300, 600, 1800 }; // seconds
    internal static readonly int[] DebounceTimes = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 };
    internal const int HighSpeed = 0;
    internal const int Competition = 1;
    internal const int Fps20K = 2;
    internal static readonly int[] Modes = { HighSpeed, Competition, Fps20K };
    internal readonly string Path;
    internal readonly byte Profile;
    internal readonly int Rate;
    internal readonly int Lod;
    internal readonly int Mode;
    internal readonly int Sleep;
    internal readonly int Debounce;
    internal readonly int Ripple;
    internal readonly int AngleSnap; // -1 when unavailable
    internal readonly bool Sync;
    internal readonly DpiTable Dpi;
    internal int[] Rates => ParoDevice.InterfaceIndex(Path) == 1 ? ReceiverRates : StandardRates;

    internal MouseSettings(
        string path,
        byte profile,
        int rate,
        int lod,
        int mode,
        bool sync,
        int sleep,
        DpiTable dpi = null,
        int debounce = -1,
        int ripple = -1,
        int angleSnap = -1
    )
    {
        Path = path;
        Profile = profile;
        Rate = rate;
        Lod = lod;
        Mode = mode;
        Sync = sync;
        Sleep = sleep;
        Dpi = dpi;
        Debounce = debounce;
        Ripple = ripple;
        AngleSnap = angleSnap;
    }

    internal static string HeightLabel(int value) => value == 7 ? "0.7 mm" : (value / 10) + " mm";

    private static readonly int[] hz = { 125, 250, 500, 1000, 2000, 4000, 8000 };
    private static readonly byte[] codes = { 8, 4, 2, 1, 32, 64, 128 };

    internal static byte Encode(Setting key, int value, int[] rates)
    {
        switch (key)
        {
            case Setting.Rate:
                if (Array.IndexOf(rates, value) >= 0)
                {
                    return codes[Array.IndexOf(hz, value)];
                }

                break;
            case Setting.Lod:
                if (Array.IndexOf(Heights, value) >= 0)
                {
                    return (byte)(value == 7 ? 0x87 : value / 10);
                }

                break;
            case Setting.Debounce:
                if (Array.IndexOf(DebounceTimes, value) >= 0)
                {
                    return (byte)value;
                }

                break;
            case Setting.AngleSnap:
            case Setting.Ripple:
            case Setting.Sync:
                if (value == 0 || value == 1)
                {
                    return (byte)value;
                }

                break;
        }
        throw new ArgumentOutOfRangeException(nameof(value));
    }

    internal static int Decode(Setting key, byte raw)
    {
        switch (key)
        {
            case Setting.Rate:
                if (raw == 0x10)
                {
                    return 1000;
                }

                int index = Array.IndexOf(codes, raw);
                if (index >= 0)
                {
                    return hz[index];
                }

                break;
            case Setting.Lod:
                if (raw == 0x87)
                {
                    return 7;
                }

                if (raw == 1 || raw == 2)
                {
                    return raw * 10;
                }

                break;
            case Setting.Debounce:
                if (Array.IndexOf(DebounceTimes, (int)raw) >= 0)
                {
                    return raw;
                }

                break;
            case Setting.AngleSnap:
            case Setting.Ripple:
            case Setting.Sync:
            case Setting.Mode:
            case Setting.Tracking:
                if (raw <= 1)
                {
                    return raw;
                }

                break;
        }
        throw new InvalidDataException("Unknown mouse setting.");
    }

    internal int Get(Setting key)
    {
        switch (key)
        {
            case Setting.Dpi:
                return Dpi.Current;
            case Setting.Stage:
                return Dpi.Stage;
            case Setting.Sync:
                return Sync ? 1 : 0;
            case Setting.Debounce:
                return Debounce;
            case Setting.AngleSnap:
                return AngleSnap;
            case Setting.Ripple:
                return Ripple;
            case Setting.Mode:
                return Mode;
            case Setting.Profile:
                return Profile;
            case Setting.Sleep:
                return Sleep;
            case Setting.Rate:
                return Rate;
            case Setting.Lod:
                return Lod;
            default:
                throw new ArgumentOutOfRangeException(nameof(key));
        }
    }
}
