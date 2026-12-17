using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using NUnit.Framework;
using ParoTray.Device;
using ParoTray.UI;
using static ParoTray.Tests.Desktop;
using static ParoTray.Tests.TestDevices;
using Timer = System.Windows.Forms.Timer;

namespace ParoTray.Tests;

[Apartment(ApartmentState.STA), NonParallelizable, Category("Desktop")]
public sealed class InteractiveTests
{
    [SetUp]
    public void SetUp()
    {
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }

    [Test, Explicit("Shows real windows on the desktop")]
    public void MenuAndHoverCardTransitions()
    {
        Point anchor = Screen.PrimaryScreen.WorkingArea.Location;
        anchor.Offset(
            Screen.PrimaryScreen.WorkingArea.Width - 15,
            Screen.PrimaryScreen.WorkingArea.Height - 20
        );
        bool animate = TrayMenu.AnimationsEnabled();
        using (var card = new HoverCard())
        {
            var sample = new BatterySample(null) { Level = 75, Profile = 2 };
            card.UpdateData(
                sample,
                sample,
                new MouseSettings(
                    RadioPath,
                    2,
                    1000,
                    7,
                    0,
                    false,
                    60,
                    new DpiTable(1, false, DpiTable.Pair(800, 800))
                )
            );
            int painted = 0;
            card.Paint += delegate
            {
                painted++;
            };
            card.BeginHover(SystemInformation.VirtualScreen);
            WaitFor(() => card.Displayed && card.Opacity > 0.98);
            Console.WriteLine("Focus={0}, bounds={1}, paint={2}", card.ContainsFocus, card.Bounds, painted);
            Assert.That(!card.ContainsFocus && painted > 0);
            card.Dismiss();
            Assert.That(!card.Displayed);
        }
        using (TrayMenu popup = new())
        {
            int clicked = 0;
            popup.Header.Click += delegate
            {
                clicked++;
            };
            BatterySample sample = new(null) { Level = 100 };
            popup.UpdateHeader(sample, sample, "USB");
            for (int pass = 0; pass < 5; pass++)
            {
                popup.Show(anchor, ToolStripDropDownDirection.AboveLeft);
                Assert.That(popup.Visible && (animate ? popup.Opacity < 1 : popup.Opacity == 1));
                if (pass == 2 && animate)
                {
                    WaitFor(() => popup.Opacity > 0.15);
                }
                else
                {
                    WaitFor(() => popup.Opacity >= 254.0 / 255);
                }

                Rectangle start = popup.Bounds;
                double alpha = popup.Opacity;
                if (pass == 0)
                {
                    popup.Header.Select();
                    popup.Press(Keys.Enter);
                    if (popup.Dismissing)
                    {
                        popup.Press(Keys.Enter);
                    }

                    Assert.That(clicked == 1);
                }
                else if (pass == 1)
                {
                    popup.Close(ToolStripDropDownCloseReason.AppClicked);
                }
                else if (pass == 3)
                {
                    popup.Close(ToolStripDropDownCloseReason.AppFocusChange);
                }
                else
                {
                    popup.Press(Keys.Escape);
                }

                Assert.That(animate ? popup.Dismissing : !popup.Visible);
                bool stable = true;
                int frames = 0;
                WaitFor(() =>
                {
                    if (!popup.Visible)
                    {
                        return true;
                    }

                    if (popup.Bounds != start || popup.Opacity > alpha)
                    {
                        stable = false;
                    }

                    if (popup.Opacity < alpha)
                    {
                        frames++;
                    }

                    alpha = popup.Opacity;
                    return false;
                });
                Assert.That(stable && !popup.Dismissing);
                if (animate)
                {
                    Console.WriteLine("Close {0}: {1} fade steps, stable={2}", pass, frames, stable);
                    Assert.That(frames >= 2 && popup.Opacity <= 0.01);
                }
            }

            popup.SetSettings(new MouseSettings(RadioPath, 2, 1000, 7, 0, false, 600), "");
            int chosen = 0;
            popup.Change += delegate(Setting key, int value)
            {
                if (key == Setting.Rate)
                {
                    chosen = value;
                }
            };
            popup.Show(anchor, ToolStripDropDownDirection.AboveLeft);
            WaitFor(() => popup.Opacity >= 254.0 / 255);
            popup.Rate.Select();
            popup.Press(Keys.Enter);
            var choices = (TrayMenu)popup.Rate.DropDown;
            WaitFor(() => choices.Visible && choices.Opacity >= 254.0 / 255);
            Assert.That(choices.Right == popup.Left);
            choices.Items[2].Select();
            choices.Press(Keys.Enter);
            WaitFor(() => !choices.Visible);
            Assert.That(chosen == 2000 && popup.Visible && !popup.Dismissing);
            popup.ShowSaving(Setting.Rate);
            popup.SetSettings(
                new MouseSettings(
                    RadioPath,
                    2,
                    2000,
                    7,
                    0,
                    false,
                    600,
                    new DpiTable(1, false, DpiTable.Pair(800, 800))
                ),
                ""
            );
            Assert.That(popup.Rate.Value == "2000 Hz" && popup.Rate.Enabled);
            popup.Sync.Select();
            popup.Press(Keys.Enter);
            Assert.That(popup.Visible && !popup.Dismissing);
            Rectangle original = popup.Bounds;
            int reopened = 0;
            popup.Opening += delegate
            {
                reopened++;
            };
            foreach (DialogResult result in new[] { DialogResult.OK, DialogResult.Cancel })
            {
                using (
                    var editor = new DpiEditor(
                        new MouseSettings(
                            RadioPath,
                            2,
                            2000,
                            7,
                            0,
                            false,
                            600,
                            new DpiTable(1, false, DpiTable.Pair(800, 800))
                        )
                    )
                )
                using (var timer = new Timer { Interval = 225 })
                {
                    bool visible = false;
                    timer.Tick += delegate
                    {
                        timer.Stop();
                        visible = popup.Visible && !popup.Dismissing && editor.Visible;
                        (
                            result == DialogResult.OK ? editor.AcceptButton : editor.CancelButton
                        ).PerformClick();
                        if (editor.Visible && editor.DialogResult == DialogResult.None)
                        {
                            editor.DialogResult = DialogResult.Abort;
                        }
                    };
                    timer.Start();
                    Assert.That(popup.ShowEditor(editor) == result);
                    Assert.That(
                        visible
                            && popup.Visible
                            && !popup.Dismissing
                            && popup.AutoClose
                            && popup.Bounds == original
                    );
                    Assert.That(reopened == 0 && popup.Opacity >= 254.0 / 255);
                }
            }

            using (var outside = new Form())
            {
                var click = Message.Create(outside.Handle, 0x0201, (IntPtr)1, IntPtr.Zero);
                Application.FilterMessage(ref click);
                Assert.That(popup.Dismissing || !popup.Visible);
                WaitFor(() => !popup.Visible);
            }
        }
    }

    [Test, Explicit("Requires a connected LAMZU Paro Aurora")]
    public void ReadsProfileAndBatteryFromConnectedMouse()
    {
        int result = 2;
        using (Tray app = new())
        using (Timer stop = new())
        {
            Assert.That(app.NotificationIcon.ContextMenuStrip == app.Menu);
            Console.WriteLine("HID notifications active: " + app.WatchingDevices);
            Assert.That(app.WatchingDevices);
            app.Menu.Opacity = 0;
            app.Menu.Show(Screen.PrimaryScreen.WorkingArea.Location);
            WaitFor(() => app.Settings != null);
            Console.WriteLine("Profile {0}", app.Settings.Profile);
            foreach (
                var item in new[]
                {
                    app.Menu.Profile,
                    app.Menu.Dpi,
                    app.Menu.Mode,
                    app.Menu.Rate,
                    app.Menu.Debounce,
                    app.Menu.Lod,
                    app.Menu.Sync,
                    app.Menu.Ripple,
                    app.Menu.AngleSnap,
                    app.Menu.Sleep,
                }
            )
            {
                Assert.That(item.Enabled, Is.True, item.Text);
                Console.WriteLine(item.AccessibleName);
            }

            app.Menu.Close();
            if (app.Card != null)
            {
                Console.WriteLine("Tray bounds: " + HoverCard.IconBounds(app.NotificationIcon));
                app.Card.BeginHover(SystemInformation.VirtualScreen);
                WaitFor(() => app.Card.Displayed);
                WaitFor(() => app.Card.Opacity > 0.98 && app.Settings != null);
                Console.WriteLine(
                    "Focus={0}, bounds={1}, area={2}",
                    app.Card.ContainsFocus,
                    app.Card.Bounds,
                    Screen.FromControl(app.Card).WorkingArea
                );
                Assert.That(
                    !app.Card.ContainsFocus
                        && Screen.FromControl(app.Card).WorkingArea.Contains(app.Card.Bounds)
                );
                using (var image = app.Card.Render(false))
                {
                    Assert.That(image.Size == app.Card.ClientSize);
                }

                app.Menu.Show(Screen.PrimaryScreen.WorkingArea.Location);
                Assert.That(!app.Card.Displayed && !app.Card.Pending);
                app.Menu.Close();
            }
            int attempts = 0;
            stop.Interval = 700;
            stop.Tick += delegate
            {
                Console.WriteLine(
                    "Visible={0} Icon={1} Tooltip={2}",
                    app.NotificationIcon.Visible,
                    app.NotificationIcon.Icon.Size,
                    app.NotificationIcon.Text
                );
                if (app.Current.Level >= 0 || ++attempts >= 6)
                {
                    result =
                        app.NotificationIcon.Visible
                        && app.Current.Level >= 0
                        && (
                            app.Card != null
                                ? app.NotificationIcon.Text == ""
                                : app.NotificationIcon.Text.Contains("%")
                        )
                            ? 0
                            : 1;
                    app.ExitThread();
                }
                else
                {
                    app.RefreshNow();
                }
            };
            stop.Start();
            Application.Run(app);
        }

        Assert.That(result, Is.Zero);
    }
}
