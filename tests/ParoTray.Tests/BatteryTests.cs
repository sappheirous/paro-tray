using System;
using NUnit.Framework;
using ParoTray.Device;

namespace ParoTray.Tests;

public sealed class BatteryTests
{
    [Test]
    public void MatchesOnlyTheConfigurationInterface()
    {
        Assert.That(ParoDevice.InterfaceIndex(@"\\?\HID#VID_37B0&PID_0007&MI_02#device") == 0);
        Assert.That(ParoDevice.InterfaceIndex(@"\\?\hid#vid_37b0&pid_000e&mi_02#device") == 1);
        Assert.That(ParoDevice.InterfaceIndex(@"\\?\HID#VID_37B0&PID_000D&MI_02#device") == 2);
        Assert.That(ParoDevice.InterfaceIndex(@"\\?\HID#VID_37B0&PID_0007&MI_00#device") == -1);
        Assert.That(ParoDevice.InterfaceIndex(@"\\?\HID#VID_37B0&PID_0002&MI_02#device") == -1);
        Assert.That(ParoDevice.InterfaceIndex(@"\\?\HID#VID_0123&PID_0007&MI_02#device") == -1);
    }

    [Test]
    public void RejectsInvalidReportsAndOutOfRangePercentages()
    {
        byte[] report = { 0, 0xa1, 0, 2, 2, 0, 0x83, 0, 80 };
        Assert.That(ParoDevice.Parse(report).Level == 80 && !ParoDevice.Parse(report).Charging);
        byte[] silent = { 0, 0xa0, 0, 2, 2, 0, 0x83, 0, 0 };
        Assert.That(ParoDevice.Parse(silent).Level == -1);
        Assert.That(ParoDevice.Parse(new byte[0]).Level == -1);
        for (int i = 0; i < 7; i++)
        {
            byte[] copy = (byte[])report.Clone();
            copy[i]++;
            Assert.That(ParoDevice.Parse(copy).Level == -1);
        }

        for (int n = 0; n < 256; n++)
        {
            report[8] = (byte)n;
            report[7] = 1;
            BatterySample parsed = ParoDevice.Parse(report);
            Assert.That(n <= 100 ? (parsed.Level == n && parsed.Charging) : parsed.Level == -1);
        }
        report[8] = 100;
        report[7] = 2;
        Assert.That(ParoDevice.Parse(report).Level == -1);
    }

    [Test]
    public void DescribesChargingAndLastKnownReadings()
    {
        byte[] report = { 0, 0xa1, 0, 2, 2, 0, 0x83, 1, 100 };
        byte[] silent = new byte[0];
        BatterySample charging = ParoDevice.Parse(report);
        charging.Connection = "8K · 2.4 GHz";
        Assert.That(Tray.Description(charging, null, out _).Contains("Charging"));
        Assert.That(
            Tray.Description(ParoDevice.Parse(silent), charging, out string detail).Contains("No signal")
                && detail.Contains(Tray.Stamp(charging))
        );
        var old = new BatterySample(null) { Level = 100, Time = new DateTime(2020, 1, 1, 9, 5, 0) };
        var usb = new BatterySample("Checking battery…") { Connection = "USB" };
        string summary = Tray.Description(usb, old, out detail);
        Assert.That(summary == "100% · USB connected" && detail == "Last read 01 Jan 09:05");
        Assert.That((Tray.Name + "\n" + summary + "\n" + detail).Length <= 63);
    }
}
