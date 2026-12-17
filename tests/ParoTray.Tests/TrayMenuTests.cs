using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using NUnit.Framework;
using ParoTray.Device;
using ParoTray.UI;
using static ParoTray.Tests.TestDevices;

namespace ParoTray.Tests;

[Apartment(ApartmentState.STA), NonParallelizable, Category("Desktop")]
public sealed class TrayMenuTests
{
    [Test]
    public void LargeMenusFitOnShortDisplays()
    {
        using var menu = new TrayMenu(2);
        var delays = (TrayMenu)menu.Debounce.DropDown;
        foreach (var popup in new[] { menu, delays })
        {
            popup.Fit(720);
            int height = popup.Padding.Vertical;
            foreach (ToolStripItem item in popup.Items)
            {
                height += item.Height;
                if (item is TrayMenu.Row)
                {
                    Assert.That(item.Height, Is.GreaterThanOrEqualTo(32));
                }
            }

            Assert.That(height, Is.EqualTo(popup.Height));
            Assert.That(height, Is.LessThanOrEqualTo(720));
            popup.Fit(1080);
            Assert.That(popup.Items[0].Height, Is.EqualTo(popup == menu ? 64 : 56));
        }
    }

    [Test]
    public void DpiEditorValidatesLinkedAndSplitAxes()
    {
        foreach (bool split in new[] { false, true })
        {
            var settings = new MouseSettings(
                RadioPath,
                2,
                1000,
                7,
                0,
                true,
                600,
                new DpiTable(1, split, DpiTable.Pair(800, split ? 1600 : 800))
            );
            using (var form = new DpiEditor(settings))
            {
                form.Opacity = 0;
                form.Show();
                var fields = new System.Collections.Generic.List<TextBox>();
                foreach (Control panel in form.Controls)
                {
                    foreach (Control child in panel.Controls)
                    {
                        if (child is TextBox)
                        {
                            fields.Add((TextBox)child);
                        }
                    }
                }

                Assert.That(fields.Count == (split ? 2 : 1) && form.Value == settings.Dpi.Current);
                foreach (string invalid in new[] { "", "75", "125", "30050", "3.5", "1200dpi", "-100" })
                {
                    fields[0].Text = invalid;
                    Assert.That(!((Button)form.AcceptButton).Enabled && form.Value == 0);
                }
                fields[0].Text = "850";
                Assert.That(form.Value == DpiTable.Pair(850, split ? 1600 : 850));
                fields[0].Text = "30000";
                if (split)
                {
                    fields[1].Text = "100";
                }

                Assert.That(form.Value == DpiTable.Pair(30000, split ? 100 : 30000));
                Assert.That(((Button)form.AcceptButton).Enabled);
                form.Close();
            }
        }
    }

    [TestCase(1f)]
    [TestCase(1.25f)]
    [TestCase(1.5f)]
    [TestCase(2f)]
    public void MenuPreservesSelectionAndDispatchesChanges(float scale)
    {
        var charging = new BatterySample(null) { Level = 100, Charging = true };
        var silent = new byte[0];
        using (TrayMenu popup = new(scale))
        {
            if (
                popup.Height > Screen.PrimaryScreen.WorkingArea.Height
                || 440 * scale > Screen.PrimaryScreen.WorkingArea.Width
            )
            {
                Assert.Ignore("The desktop is too small to display this menu at the requested scale.");
            }

            popup.Opacity = 0;
            Assert.That(popup.Numbers.Text == "Show percentage");
            Assert.That(popup.Startup.Text == "Start with Windows" && popup.Quit.Text == "Exit");
            bool activated = false;
            popup.Numbers.Click += delegate
            {
                activated = true;
            };
            popup.UpdateHeader(charging, charging, "USB");
            Assert.That(
                popup.Header.AccessibleName.Contains("100%")
                    && popup.Header.AccessibleName.Contains("Charging")
            );
            popup.UpdateHeader(ParoDevice.Parse(silent), charging, "Last read 12:34:56");
            Assert.That(popup.Header.AccessibleName.Contains("No signal"));
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            Point anchor = new(screen.Right - 10, screen.Bottom - 1);
            popup.Show(anchor, ToolStripDropDownDirection.AboveLeft);
            Assert.That(popup.Visible && screen.Contains(popup.Bounds));
            Rectangle initial = popup.Bounds;
            int closures = 0;
            popup.Closed += delegate
            {
                closures++;
            };
            Assert.That(popup.Width == (int)Math.Round(244 * scale));
            Assert.That(popup.Header.Height, Is.InRange((int)(16 * scale), (int)Math.Round(32 * scale)));
            Assert.That(popup.Header.Text == "No signal");
            popup.UpdateHeader(charging, charging, "USB");
            Assert.That(popup.Header.Text == "Charging");
            Assert.That(
                !popup.Sync.Enabled && !popup.Mode.Enabled && !popup.Lod.Enabled && !popup.Rate.Enabled
            );
            Assert.That(!popup.Sleep.Enabled && !popup.Profile.Enabled);
            Assert.That(!popup.Debounce.Enabled && !popup.Ripple.Enabled && !popup.AngleSnap.Enabled);
            popup.SetSettings(
                new MouseSettings(
                    RadioPath,
                    2,
                    1000,
                    7,
                    0,
                    true,
                    600,
                    new DpiTable(1, false, DpiTable.Pair(800, 800))
                ),
                ""
            );
            Assert.That(popup.Dpi.Value == "800" && popup.Dpi.DropDownItems.Count == 7);
            Assert.That(((ToolStripMenuItem)popup.Dpi.DropDownItems[1]).Checked);
            Assert.That(popup.Sync.Checked && popup.Mode.Value == "High-Speed");
            Assert.That(popup.Profile.Value == "2" && popup.Sleep.Value == "10 min");
            Assert.That(
                popup.Mode.DropDownItems.Count == 3
                    && popup.Profile.DropDownItems.Count == 3
                    && popup.Sleep.DropDownItems.Count == 6
            );
            Assert.That(((ToolStripMenuItem)popup.Mode.DropDownItems[0]).Checked);
            Assert.That(((ToolStripMenuItem)popup.Profile.DropDownItems[1]).Checked);
            Assert.That(((ToolStripMenuItem)popup.Sleep.DropDownItems[4]).Checked);
            Assert.That(popup.Rate.DropDownItems.Count == 5 && popup.Lod.DropDownItems.Count == 3);
            Assert.That(((ToolStripMenuItem)popup.Rate.DropDownItems[1]).Checked);
            Assert.That(((ToolStripMenuItem)popup.Lod.DropDownItems[0]).Checked);
            int calls = 0;
            Setting changed = Setting.Sync;
            int requested = -1;
            popup.Change += (key, value) =>
            {
                calls++;
                changed = key;
                requested = value;
            };
            foreach (var owner in new[] { popup.Rate, popup.Lod, popup.Profile, popup.Mode, popup.Sleep })
            {
                var options = (TrayMenu)owner.DropDown;
                options.Opacity = 0;
                owner.Select();
                popup.Press(Keys.Enter);
                Assert.That(options.Visible && screen.Contains(options.Bounds));
                Assert.That(options.Right == popup.Left);
                options.Items[2].Select();
                options.Press(Keys.Enter);
                Assert.That(popup.Visible && !options.Visible && owner.Selected);
                if (owner == popup.Rate)
                {
                    Assert.That(calls == 1 && changed == Setting.Rate && requested == 2000);
                }

                if (owner == popup.Lod)
                {
                    Assert.That(calls == 2 && changed == Setting.Lod && requested == 20);
                }

                if (owner == popup.Profile)
                {
                    Assert.That(calls == 3 && changed == Setting.Profile && requested == 3);
                }

                if (owner == popup.Mode)
                {
                    Assert.That(calls == 4 && changed == Setting.Mode && requested == MouseSettings.Fps20K);
                }

                if (owner == popup.Sleep)
                {
                    Assert.That(calls == 5 && changed == Setting.Sleep && requested == 60);
                }

                Assert.That(popup.Bounds == initial && closures == 0);
            }

            popup.Sync.Select();
            popup.Press(Keys.Enter);
            Assert.That(calls == 6 && changed == Setting.Sync && requested == 0);
            Assert.That(popup.Visible);
            var dpiMenu = (TrayMenu)popup.Dpi.DropDown;
            dpiMenu.Opacity = 0;
            popup.Dpi.Select();
            popup.Press(Keys.Enter);
            Assert.That(dpiMenu.Visible && screen.Contains(dpiMenu.Bounds));
            dpiMenu.Items[2].Select();
            dpiMenu.Press(Keys.Enter);
            Assert.That(calls == 7 && changed == Setting.Dpi && requested == DpiTable.Pair(1200, 1200));
            bool custom = false;
            popup.CustomDpi += delegate
            {
                custom = true;
            };
            Assert.That(popup.Visible && !dpiMenu.Visible);
            popup.Dpi.ShowDropDown();
            dpiMenu.Items[6].Select();
            dpiMenu.Press(Keys.Enter);
            Assert.That(custom && calls == 7 && popup.Visible && !dpiMenu.Visible);
            popup.SetSettings(
                new MouseSettings(
                    RadioPath,
                    1,
                    1000,
                    7,
                    0,
                    true,
                    600,
                    new DpiTable(2, true, DpiTable.Pair(400, 400), DpiTable.Pair(800, 1200))
                ),
                ""
            );
            Assert.That(popup.Dpi.Value == "800 × 1200" && popup.Dpi.DropDownItems.Count == 4);
            dpiMenu = (TrayMenu)popup.Dpi.DropDown;
            dpiMenu.Opacity = 0;
            popup.Dpi.ShowDropDown();
            dpiMenu.Items[0].Select();
            dpiMenu.Press(Keys.Enter);
            Assert.That(calls == 8 && changed == Setting.Stage && requested == 1);
            Assert.That(popup.Visible && !dpiMenu.Visible);
            popup.SetSettings(new MouseSettings(RadioPath, 2, 1000, 7, 0, false, 300, null, 0, 1, 0), "");
            Assert.That(popup.Debounce.Value == "0 ms" && popup.Debounce.DropDownItems.Count == 16);
            Assert.That(
                popup.Ripple.Checked
                    && popup.Ripple.Value == "On"
                    && !popup.AngleSnap.Checked
                    && popup.AngleSnap.Value == "Off"
            );
            var delays = (TrayMenu)popup.Debounce.DropDown;
            delays.Opacity = 0;
            popup.Debounce.Select();
            popup.Press(Keys.Enter);
            Assert.That(delays.Visible && screen.Contains(delays.Bounds) && delays.Right == popup.Left);
            for (int i = 0; i < 16; i++)
            {
                var option = (ToolStripMenuItem)delays.Items[i];
                Assert.That(option.Checked, Is.EqualTo(i == 0));
                Assert.That(option.Text, Is.EqualTo(i + " ms"));
                Assert.That(
                    option.Bounds.Bottom,
                    Is.LessThanOrEqualTo(delays.Height),
                    $"Option {i}, scale {scale}, desktop {screen}, menu {delays.Bounds}"
                );
            }

            delays.Items[15].Select();
            delays.Press(Keys.Enter);
            Assert.That(
                calls == 9
                    && changed == Setting.Debounce
                    && requested == 15
                    && popup.Visible
                    && !delays.Visible
            );
            popup.Ripple.Select();
            popup.Press(Keys.Enter);
            Assert.That(calls == 10 && changed == Setting.Ripple && requested == 0);
            Assert.That(popup.Visible);
            popup.AngleSnap.Select();
            popup.Press(Keys.Enter);
            Assert.That(calls == 11 && changed == Setting.AngleSnap && requested == 1);
            Assert.That(popup.Visible);
            popup.ShowSaving(Setting.AngleSnap);
            Assert.That(
                popup.AngleSnap.Value == "…" && popup.Debounce.Value == "0 ms" && !popup.Rate.Enabled
            );
            popup.SetSettings(new MouseSettings(UsbPath, 1, 1000, 7, 2, true, 30), "");
            Assert.That(
                !popup.Debounce.Enabled
                    && !popup.Ripple.Enabled
                    && !popup.AngleSnap.Enabled
                    && popup.Sync.Enabled
            );
            Assert.That(!popup.Dpi.Enabled && popup.Dpi.Value == "—");
            Assert.That(
                popup.Mode.Value == "20K FPS" && popup.Profile.Value == "1" && popup.Sleep.Value == "30 s"
            );
            Assert.That(((ToolStripMenuItem)popup.Mode.DropDownItems[2]).Checked);
            Assert.That(popup.Rate.DropDownItems.Count == 4 && popup.Rate.DropDownItems[0].Text == "125 Hz");
            popup.Startup.Checked = true;
            using (Bitmap solid = popup.RenderMenu(false))
            using (Bitmap glass = popup.RenderMenu(true))
            {
                Assert.That(solid.GetPixel(2, 10).A == 255);
                Assert.That(SystemInformation.HighContrast || glass.GetPixel(2, 10).A < 255);
                Assert.That(solid.Size == popup.Size && glass.Size == popup.Size);
            }
            int bottom = 0;
            foreach (ToolStripItem item in popup.Items)
            {
                Assert.That(item.Visible && item.Bounds.Top >= bottom && item.Bounds.Bottom <= popup.Height);
                bottom = item.Bounds.Bottom;
            }

            popup.Sleep.Select();
            popup.Press(Keys.Down);
            Assert.That(popup.Numbers.Selected);
            popup.Press(Keys.Enter);
            Assert.That(activated && popup.Visible && popup.Bounds == initial && closures == 0);
            popup.Startup.Select();
            popup.Press(Keys.Enter);
            Assert.That(popup.Visible && closures == 0);
            popup.ClickRow(popup.Sync);
            Assert.That(calls == 12 && changed == Setting.Sync && requested == 0 && popup.Visible);
            popup.Rate.ShowDropDown();
            var rates = (TrayMenu)popup.Rate.DropDown;
            rates.Opacity = 0;
            rates.ClickRow(rates.Items[0]);
            Assert.That(
                calls == 13 && changed == Setting.Rate && requested == 125 && popup.Visible && !rates.Visible
            );
            popup.Press(Keys.Escape);
            Assert.That(!popup.Visible && closures == 1);
            foreach (var command in new[] { popup.Header, popup.Quit })
            {
                popup.Show(anchor, ToolStripDropDownDirection.AboveLeft);
                command.Select();
                popup.Press(Keys.Enter);
                Assert.That(!popup.Visible);
            }
        }
    }
}
