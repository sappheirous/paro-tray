using System;
using System.IO;
using NUnit.Framework;
using ParoTray.Device;
using static ParoTray.Tests.TestDevices;

namespace ParoTray.Tests;

public sealed class MouseSessionTests
{
    private static void Reject(Action operation)
    {
        Assert.That(
            operation,
            Throws
                .TypeOf<ArgumentOutOfRangeException>()
                .Or.TypeOf<IOException>()
                .Or.TypeOf<InvalidDataException>()
        );
    }

    [Test]
    public void RejectsStaleOrUnsupportedSettingsBeforeWriting()
    {
        var mouse = new SimulatedMouse();
        var radio = new MouseSession(RadioPath, mouse.Exchange);
        var usb = new MouseSession(UsbPath, mouse.Exchange);
        var state = radio.ReadAll();
        Assert.That(
            state.Rate == 1000
                && state.Lod == 7
                && state.Profile == 2
                && state.Sleep == 600
                && mouse.Writes == 0
        );
        Assert.That(state.Debounce == 0 && state.Ripple == 0 && state.AngleSnap == 0);
        Reject(() => radio.Apply(state, Setting.Debounce, -1));
        Reject(() => radio.Apply(state, Setting.Debounce, 16));
        Reject(() => radio.Apply(state, Setting.Ripple, 2));
        Reject(() => radio.Apply(state, Setting.AngleSnap, -1));
        mouse.Debounce[2] = 16;
        mouse.Sensor[4] = 2;
        mouse.Sensor[10] = 255;
        var partial = radio.ReadAll();
        Assert.That(
            partial.Debounce == -1 && partial.AngleSnap == -1 && partial.Ripple == -1 && partial.Lod == 7
        );
        mouse.Debounce[2] = 0;
        mouse.Sensor[4] = mouse.Sensor[10] = 0;
        mouse.Profile = 3;
        Reject(() => radio.Apply(state, Setting.Sync, 1));
        mouse.Profile = 2;
        mouse.WrongProfile = true;
        Reject(() => radio.ReadAll());
        mouse.WrongProfile = false;
        mouse.Sensor[9] = 1;
        Reject(() => radio.Apply(state, Setting.Sync, 1));
        mouse.Sensor[9] = 0;
        Reject(() => usb.Apply(state, Setting.Sync, 1));
        Reject(() => radio.Apply(state, Setting.Lod, 15));
        Reject(() => radio.Apply(state, Setting.Rate, 125));
        Reject(() => usb.Apply(usb.ReadAll(), Setting.Rate, 8000));
        Reject(() => radio.Apply(state, Setting.Tracking, 1));
        Reject(() => radio.Apply(state, Setting.Profile, 4));
        Reject(() => radio.Apply(state, Setting.Profile, 0));
        Reject(() => radio.Apply(state, Setting.Sleep, 301));
        Reject(() => radio.Apply(state, Setting.Mode, 3));
        mouse.Sleep[2] = 30;
        Reject(() => radio.Apply(state, Setting.Sleep, 10));
        mouse.Sleep[2] = 600;
        Assert.That(mouse.Writes == 0);
    }

    [Test]
    public void DpiWritesPreserveOtherStagesAndRespectSplitAxes()
    {
        var mouse = new SimulatedMouse();
        var radio = new MouseSession(RadioPath, mouse.Exchange);
        var state = radio.ReadAll();
        Assert.That(state.Dpi.Current == DpiTable.Pair(800, 800) && state.Dpi.Stage == 1);
        Reject(() => radio.Apply(state, Setting.Dpi, (801 << 16) | 801));
        Reject(() => radio.Apply(state, Setting.Dpi, DpiTable.Pair(800, 1200)));
        Reject(() => radio.Apply(state, Setting.Stage, 2));
        mouse.BadLength = true;
        Assert.That(radio.ReadAll().Dpi == null);
        Reject(() => radio.Apply(state, Setting.Dpi, DpiTable.Pair(850, 850)));
        mouse.BadLength = false;
        Assert.That(mouse.Writes == 0);
        mouse.LoseAcknowledgement = true;
        state = radio.Apply(state, Setting.Dpi, DpiTable.Pair(850, 850));
        Assert.That(mouse.Writes == 1 && BitConverter.ToString(mouse.Stages) == "03-52-03-52");
        mouse.LoseAcknowledgement = false;
        mouse.Stages = new byte[] { 1, 144, 1, 144, 3, 32, 4, 176, 6, 64, 6, 64 };
        mouse.Sensor[13] = 1;
        Reject(() => radio.Apply(state, Setting.Dpi, DpiTable.Pair(800, 800)));
        state = radio.ReadAll();
        state = radio.Apply(state, Setting.Stage, 2);
        Assert.That(
            mouse.Writes == 2
                && mouse.Sensor[2] == 2
                && state.Dpi.Split
                && state.Dpi.Current == DpiTable.Pair(800, 1200)
        );
        mouse.Sensor[2] = 3;
        Reject(() => radio.Apply(state, Setting.Dpi, DpiTable.Pair(1000, 1200)));
        mouse.Sensor[2] = 2;
        mouse.Stages[0] = 3;
        mouse.Stages[1] = 32;
        Reject(() => radio.Apply(state, Setting.Dpi, DpiTable.Pair(1000, 1200)));
        mouse.Stages[0] = 1;
        mouse.Stages[1] = 144;
        state = radio.Apply(state, Setting.Dpi, DpiTable.Pair(1000, 1200));
        Assert.That(
            mouse.Writes == 3 && BitConverter.ToString(mouse.Stages) == "01-90-01-90-03-E8-04-B0-06-40-06-40"
        );
        Assert.That(
            state.Dpi.Current == DpiTable.Pair(1000, 1200) && mouse.Sensor[13] == 1 && mouse.Sensor[2] == 2
        );
    }

    [Test]
    public void SensorAndSleepSettingsStayInTheActiveProfile()
    {
        var mouse = new SimulatedMouse();
        var radio = new MouseSession(RadioPath, mouse.Exchange);
        var state = radio.ReadAll();
        int initialWrites = mouse.Writes;
        for (int ms = 0; ms <= 15; ms++)
        {
            state = radio.Apply(state, Setting.Debounce, ms);
            Assert.That(
                state.Debounce == ms && mouse.Debounce[2] == ms && mouse.Sensor[8] == 0x87 && state.Lod == 7
            );
        }

        Assert.That(mouse.Writes == initialWrites + 15);
        foreach (int enabled in new[] { 1, 0 })
        {
            state = radio.Apply(state, Setting.Ripple, enabled);
            Assert.That(
                mouse.Sensor[10] == enabled
                    && mouse.Sensor[4] != enabled
                    && state.Ripple == enabled
                    && !state.Sync
            );
            state = radio.Apply(state, Setting.AngleSnap, enabled);
            Assert.That(
                mouse.Sensor[4] == enabled
                    && mouse.Sensor[10] == enabled
                    && state.AngleSnap == enabled
                    && !state.Sync
            );
        }

        foreach (int seconds in MouseSettings.SleepTimes)
        {
            state = radio.Apply(state, Setting.Sleep, seconds);
            Assert.That(
                state.Sleep == seconds
                    && mouse.Sleep[2] == seconds
                    && mouse.Sleep[1] == 60
                    && mouse.Sleep[3] == 30
            );
        }
        int count = mouse.Writes;
        state = radio.Apply(state, Setting.Profile, 3);
        Assert.That(
            state.Profile == 3 && state.Sleep == 30 && state.Debounce == 3 && mouse.Writes == count + 1
        );
        state = radio.Apply(state, Setting.Profile, 2);
        Assert.That(
            state.Profile == 2 && state.Sleep == 1800 && state.Debounce == 15 && mouse.Writes == count + 2
        );
    }

    [Test]
    public void EncodesAllReceiverRatesAndLiftOffDistances()
    {
        var mouse = new SimulatedMouse();
        var radio = new MouseSession(RadioPath, mouse.Exchange);
        var state = radio.ReadAll();
        foreach (int hz in MouseSettings.ReceiverRates)
        {
            state = radio.Apply(state, Setting.Rate, hz);
        }

        Assert.That(mouse.Sensor[0] == 128);
        foreach (int height in new[] { 10, 20, 7 })
        {
            state = radio.Apply(state, Setting.Lod, height);
        }

        Assert.That(mouse.Sensor[8] == 0x87 && mouse.Debounce[2] == 0);
    }

    [Test]
    public void VerifiesModeChangesWithoutRepeatingLostWrites()
    {
        var mouse = new SimulatedMouse();
        var radio = new MouseSession(RadioPath, mouse.Exchange);
        var state = radio.ReadAll();
        mouse.LoseAcknowledgement = true;
        int prior = mouse.Writes;
        state = radio.Apply(state, Setting.Sync, 1);
        Assert.That(mouse.Writes == prior + 1 && state.Sync && mouse.Sensor[9] == 1);
        mouse.LoseAcknowledgement = false;
        mouse.IgnoreWrites = true;
        Reject(() => radio.Apply(state, Setting.Mode, 2));
        Assert.That(mouse.Sensor[19] == 0 && mouse.Sensor[11] == 0);
        mouse.IgnoreWrites = false;
        state = radio.Apply(state, Setting.Mode, 1);
        Assert.That(mouse.Sensor[11] == 1 && mouse.Sensor[19] == 0);
        mouse.Sensor[19] = 1;
        Reject(() => radio.Apply(state, Setting.Mode, 0));
        state = radio.Apply(radio.ReadAll(), Setting.Mode, 0);
        Assert.That(mouse.Sensor[11] == 0 && mouse.Sensor[19] == 0 && mouse.Sensor[9] == 1);
        foreach (int mode in new[] { 2, 1, 2, 0, 1, 0 })
        {
            state = radio.Apply(state, Setting.Mode, mode);
            Assert.That(
                state.Mode == mode
                    && mouse.Sensor[11] == (mode == 0 ? 0 : 1)
                    && mouse.Sensor[19] == (mode == 2 ? 1 : 0)
            );
        }
    }
}
