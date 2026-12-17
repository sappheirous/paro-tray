using System;

namespace ParoTray.Device;

internal sealed class BatterySample
{
    internal int Level = -1;
    internal byte Profile;
    internal bool Charging;
    internal string Connection;
    internal string Error;
    internal bool Wired => Connection == "USB";
    internal DateTime Time = DateTime.Now;

    internal BatterySample(string error)
    {
        Error = error;
    }
}
