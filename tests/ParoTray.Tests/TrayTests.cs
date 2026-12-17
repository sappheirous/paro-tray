using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using NUnit.Framework;
using ParoTray.Device;
using static ParoTray.Tests.Desktop;
using static ParoTray.Tests.TestDevices;

namespace ParoTray.Tests;

[Apartment(ApartmentState.STA), NonParallelizable, Category("Desktop")]
public sealed class TrayTests
{
    [SetUp]
    public void SetUp()
    {
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }

    [Test]
    public void HeaderOpensAuroraAndClickRefreshesBattery()
    {
        string destination = null;
        int opens = 0,
            reads = 0;
        using (
            var app = new Tray(
                () =>
                {
                    reads++;
                    return new BatterySample(null) { Level = 71 };
                },
                false,
                url =>
                {
                    destination = url;
                    opens++;
                }
            )
        )
        {
            Assert.That(app.Menu.Items[0] == app.Menu.Header);
            app.Menu.Header.PerformClick();
            Assert.That(
                destination == "https://www.lamzu.net/#/project/items"
                    && opens == 1
                    && !app.IsRefreshing
                    && reads == 0
            );
            app.Menu.Opacity = 0;
            var click = typeof(NotifyIcon).GetMethod(
                "OnMouseClick",
                BindingFlags.Instance | BindingFlags.NonPublic
            );
            click.Invoke(
                app.NotificationIcon,
                new object[] { new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) }
            );
            Assert.That(app.Menu.Visible);
            WaitFor(() => !app.IsRefreshing);
            Assert.That(reads == 1 && app.Current.Level == 71);
            app.Menu.Close();
        }
    }

    [Test]
    public void NewConnectionEventsSupersedePendingReads()
    {
        var wired = new BatterySample(null)
        {
            Level = 71,
            Connection = "USB",
            Charging = true,
            Profile = 1,
        };
        var attached = new BatterySample(null) { Level = 71, Connection = "USB" };
        var radio = new BatterySample(null)
        {
            Level = 72,
            Connection = "8K",
            Charging = false,
            Profile = 2,
        };
        int calls = 0;
        using (var gate = new ManualResetEventSlim())
        using (
            var app = new Tray(
                delegate
                {
                    int n = Interlocked.Increment(ref calls);
                    if (n == 1)
                    {
                        gate.Wait(800);
                        return wired;
                    }

                    if (n == 2)
                    {
                        return radio;
                    }

                    if (n == 3)
                    {
                        return new BatterySample("Mouse not responding");
                    }

                    if (n == 4)
                    {
                        return attached;
                    }

                    if (n == 5)
                    {
                        return wired;
                    }

                    if (n > 6)
                    {
                        return new BatterySample(null)
                        {
                            Level = 72,
                            Connection = "8K",
                            Profile = 2,
                        };
                    }

                    return radio;
                },
                false
            )
        )
        {
            app.ConnectionChanged(0, true);
            WaitFor(() => calls == 1);
            app.ConnectionChanged(0, false);
            Assert.That(app.IsRefreshing && calls == 1);
            gate.Set();
            WaitFor(() => !app.IsRefreshing);
            Assert.That(
                calls == 2 && app.Current == radio && !app.NotificationIcon.Text.Contains("Charging")
            );
            app.ConnectionChanged(0, true);
            Assert.That(
                app.Current.Wired
                    && !app.Current.Charging
                    && app.NotificationIcon.Text.Contains("USB connected")
            );
            WaitFor(() => app.Current == attached && !app.IsRefreshing);
            Assert.That(app.Current.Wired && !app.NotificationIcon.Text.Contains("Charging"));
            WaitFor(() => app.Current == wired && !app.IsRefreshing);
            Assert.That(calls == 5 && app.NotificationIcon.Text == Tray.Name + "\n71% · Charging\nProfile 1");
            app.ConnectionChanged(0, false);
            Assert.That(
                !app.Current.Wired && !app.Current.Charging && !app.NotificationIcon.Text.Contains("Charging")
            );
            WaitFor(() => app.Current == radio && !app.IsRefreshing);
            Assert.That(
                calls == 6 && app.LastReading == radio && !app.NotificationIcon.Text.Contains("Charging")
            );
            Assert.That(app.NotificationIcon.Text == Tray.Name + "\n72%\nProfile 2");
            app.ShowSettings(new MouseSettings(RadioPath, 3, 1000, 7, 0, false, 60));
            Assert.That(app.NotificationIcon.Text == Tray.Name + "\n72%\nProfile 3");
            app.RefreshNow();
            WaitFor(() => !app.IsRefreshing);
            Assert.That(app.NotificationIcon.Text == Tray.Name + "\n72%\nProfile 2");
        }
    }
}
