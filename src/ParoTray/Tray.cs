using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using ParoTray.Device;
using ParoTray.UI;

namespace ParoTray;

internal sealed class Tray : ApplicationContext
{
    internal const string Name = "LAMZU Paro Aurora";
    private const string AuroraUrl = "https://www.lamzu.net/#/project/items";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "LamzuParoTray";
    private const string Prefs = @"HKEY_CURRENT_USER\Software\ParoTray";
    private const string Theme =
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private readonly System.Windows.Forms.Timer timer = new();
    private readonly ParoWatcher watcher;
    private readonly Func<BatterySample> read;
    private Icon icon;
    private string iconKey;
    private int connectionVersion;
    private int settingsVersion;
    private bool saving;
    private bool switching;
    private bool waitingForUsb;
    private bool closed;
    private DateTime nextPoll;

    internal NotifyIcon NotificationIcon { get; } = new();
    internal HoverCard Card { get; }
    internal TrayMenu Menu { get; } = new();
    internal bool IsRefreshing { get; private set; }
    internal BatterySample Current { get; private set; } = new("Checking battery…");
    internal BatterySample LastReading { get; private set; }
    internal MouseSettings Settings { get; private set; }
    internal bool WatchingDevices => watcher?.Active == true;

    private static string Command => $"\"{Application.ExecutablePath}\"";

    private static bool ReadFlag(string key, string field)
    {
        try
        {
            return object.Equals(Registry.GetValue(key, field, 0), 1);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsStartup()
    {
        try
        {
            return object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\" + RunKey, RunName, null), Command);
        }
        catch
        {
            return false;
        }
    }

    private void ToggleStartup(object sender, EventArgs e)
    {
        try
        {
            bool enabled = IsStartup();
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled)
                {
                    key.DeleteValue(RunName, false);
                }
                else
                {
                    key.SetValue(RunName, Command);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Could not change the startup setting.\nError 0x" + ex.HResult.ToString("X8"),
                Name
            );
        }

        Menu.Startup.Checked = IsStartup();
    }

    private static void OpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(
                "Could not open LAMZU Aurora in your default browser.\n" + url,
                Name,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
        }
    }

    internal Tray()
        : this(ParoDevice.Poll, true) { }

    internal Tray(Func<BatterySample> read, bool live, Action<string> openUrl = null)
    {
        this.read = read;
        ConfigureMenu(openUrl ?? OpenBrowser);

        if (live && !SystemInformation.HighContrast)
        {
            Card = new HoverCard();
            Card.Requested += RequestCardData;
            Menu.Opening += (_, _) => Card.Dismiss();
            NotificationIcon.MouseDown += (_, _) => Card.Dismiss();
        }

        Draw();
        if (!live)
        {
            return;
        }

        NotificationIcon.MouseMove += OnMouseMove;
        Menu.Opening += (_, _) => LoadSettings();
        Menu.Change += SaveSetting;
        Menu.CustomDpi += EditDpi;

        watcher = WatchConnections();
        NotificationIcon.Visible = true;
        timer.Interval = 50;
        timer.Tick += OnTimerTick;
        timer.Start();
    }

    private void ConfigureMenu(Action<string> openUrl)
    {
        Menu.Header.AccessibleDescription = "Open LAMZU Aurora in your default browser";
        Menu.Header.Click += (_, _) => openUrl(AuroraUrl);
        Menu.Startup.Click += ToggleStartup;
        Menu.Numbers.Checked = ReadFlag(Prefs, "Numbers");
        Menu.Numbers.Click += TogglePercentage;

        // Let the menu finish its closing animation before stopping the message loop.
        bool exitRequested = false;
        Menu.Quit.Click += (_, _) =>
        {
            exitRequested = true;
            if (!Menu.Visible)
            {
                ExitThread();
            }
        };
        Menu.Closed += (_, _) =>
        {
            if (exitRequested)
            {
                ExitThread();
            }
        };
        Menu.Opening += (_, _) =>
        {
            Menu.Startup.Checked = IsStartup();
            Draw();
            RefreshNow();
        };

        NotificationIcon.ContextMenuStrip = Menu;
        NotificationIcon.MouseClick += OnMouseClick;
    }

    private void TogglePercentage(object sender, EventArgs e)
    {
        Menu.Numbers.Checked = !Menu.Numbers.Checked;
        Draw();
        try
        {
            Registry.SetValue(Prefs, "Numbers", Menu.Numbers.Checked ? 1 : 0);
        }
        catch (Exception)
        {
            MessageBox.Show(
                "Could not save your icon preference. It will apply until you exit the app.",
                Name
            );
        }
    }

    private void OnMouseClick(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || Menu.Visible)
        {
            return;
        }

        // Reuse NotifyIcon's right-click placement and foreground handling.
        var show = typeof(NotifyIcon).GetMethod(
            "ShowContextMenu",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        if (show != null)
        {
            show.Invoke(NotificationIcon, null);
        }
        else
        {
            Menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
        }
    }

    private void RequestCardData()
    {
        if (Menu.Visible || saving || closed)
        {
            Card.Dismiss();
            return;
        }

        RefreshNow();
        LoadSettings();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (saving || Menu.Visible || closed || Control.MouseButtons != MouseButtons.None)
        {
            return;
        }

        if (Card != null)
        {
            Card.Hover(NotificationIcon);
        }
        else if ((DateTime.Now - Current.Time).TotalSeconds >= 3)
        {
            RefreshNow();
        }
    }

    private ParoWatcher WatchConnections()
    {
        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        return new ParoWatcher(
            (index, added) =>
            {
                try
                {
                    ui.Post(_ => ConnectionChanged(index, added), null);
                }
                // The UI thread may be shutting down when Windows reports a device change.
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.InvalidAsynchronousStateException) { }
            }
        );
    }

    private void OnTimerTick(object sender, EventArgs e)
    {
        timer.Interval = 3000;
        if (DateTime.UtcNow >= nextPoll)
        {
            RefreshNow();
        }
        else
        {
            Draw();
        }
    }

    private async void LoadSettings()
    {
        if (closed || saving)
        {
            return;
        }

        int ticket = ++settingsVersion;
        Settings = null;
        Menu.SetSettings(null, "…");
        MouseSettings result;
        try
        {
            result = await Task.Run(() => ParoDevice.Settings());
        }
        catch (Exception)
        {
            result = null;
        }

        if (closed || ticket != settingsVersion)
        {
            return;
        }

        ShowSettings(result);
    }

    internal void ShowSettings(MouseSettings result)
    {
        Settings = result;
        Menu.SetSettings(Settings, "—");
        if (result != null)
        {
            Current.Profile = result.Profile;
        }

        Draw();
    }

    private async void EditDpi()
    {
        MouseSettings before = Settings;
        if (closed || saving || before?.Dpi == null)
        {
            return;
        }

        // Finish dispatching the flyout click before the editor takes focus.
        await Task.Yield();
        if (closed || !Menu.Visible || Menu.Dismissing || before != Settings)
        {
            return;
        }

        using (var editor = new DpiEditor(before))
        {
            if (Menu.ShowEditor(editor) != DialogResult.OK || closed)
            {
                return;
            }

            if (before != Settings)
            {
                NotificationIcon.ShowBalloonTip(
                    4500,
                    Name,
                    "The connection or settings changed. Reopen the menu to set DPI.",
                    ToolTipIcon.Warning
                );
                return;
            }

            SaveSetting(Setting.Dpi, editor.Value);
        }
    }

    private async void SaveSetting(Setting key, int value)
    {
        MouseSettings before = Settings;
        if (closed || saving || before == null || before.Get(key) == value)
        {
            return;
        }

        saving = true;
        Settings = null;
        int ticket = ++settingsVersion;
        // WinForms finishes dispatching the menu click before closing its flyout.
        await Task.Yield();
        if (closed)
        {
            return;
        }

        try
        {
            if (ticket != settingsVersion)
            {
                return;
            }

            Menu.ShowSaving(key);
            MouseSettings updated = await Task.Run(() => ParoDevice.Settings(before, key, value));
            if (closed || ticket != settingsVersion)
            {
                return;
            }

            ShowSettings(updated);
        }
        catch (Exception)
        {
            if (!closed)
            {
                Menu.SetSettings(null, "—");
                NotificationIcon.ShowBalloonTip(
                    4500,
                    Name,
                    "Could not verify the change. Wake the mouse and reopen the menu to check the active profile.",
                    ToolTipIcon.Warning
                );
            }
        }
        finally
        {
            saving = false;
            if (!closed && Settings == null && Menu.Visible && !Menu.Dismissing)
            {
                LoadSettings();
            }
        }
    }

    internal void ConnectionChanged(int index, bool added)
    {
        if (closed)
        {
            return;
        }

        connectionVersion++;
        settingsVersion++;
        Settings = null;
        Menu.SetSettings(null, "…");
        if ((Menu.Visible && !Menu.Dismissing) || (Card != null && Card.Pending))
        {
            LoadSettings();
        }

        switching = true;
        waitingForUsb = index == 0 && added;
        // Cable presence is known before the firmware reports charging.
        if (index == 0)
        {
            Current = added
                ? new BatterySample("Checking battery…") { Connection = "USB" }
                : new BatterySample("Switching to receiver…");
            Draw();
        }

        RefreshNow();
    }

    // The device can be enumerated before its first valid status is available.
    // Stop retrying once the link is stable. A new USB event supersedes this burst.
    private async void VerifyConnection(int version)
    {
        foreach (int delay in new[] { 250, 300, 300, 300, 300, 400, 900 })
        {
            await Task.Delay(delay);
            if (closed || version != connectionVersion)
            {
                return;
            }

            if (Current.Level >= 0 && (Current.Wired ? Current.Charging : !Current.Charging))
            {
                return;
            }

            RefreshNow();
        }

        waitingForUsb = false;
    }

    internal async void RefreshNow()
    {
        if (closed || IsRefreshing)
        {
            return;
        }

        IsRefreshing = true;
        // Serialize HID requests; never let a late reply overwrite a cable event.
        while (!closed)
        {
            int version = connectionVersion;
            BatterySample sample = await Task.Run(read);
            if (closed)
            {
                return;
            }

            if (version != connectionVersion)
            {
                continue;
            }

            if (sample.Wired)
            {
                waitingForUsb = false;
            }

            if (!waitingForUsb)
            {
                Current = sample;
                if (sample.Level >= 0)
                {
                    LastReading = sample;
                }
            }

            nextPoll = DateTime.UtcNow.AddSeconds(sample.Level >= 0 ? 29 : 8);
            if (switching)
            {
                switching = false;
                VerifyConnection(version);
            }
            break;
        }

        Draw();
        IsRefreshing = false;
    }

    internal static string Stamp(BatterySample s)
    {
        return s.Time.ToString(
            s.Time.Date == DateTime.Today ? "HH:mm:ss" : "dd MMM HH:mm",
            System.Globalization.CultureInfo.InvariantCulture
        );
    }

    internal static string Description(BatterySample sample, BatterySample previous, out string info)
    {
        if (sample.Level >= 0)
        {
            info = sample.Profile == 0 ? "Profile unavailable" : "Profile " + sample.Profile;
            return sample.Level + "%" + (sample.Charging ? " · Charging" : "");
        }

        if (sample.Wired)
        {
            info = previous == null ? sample.Error : "Last read " + Stamp(previous);
            return previous == null ? "USB connected" : previous.Level + "% · USB connected";
        }

        if (previous != null)
        {
            info = "Last read " + Stamp(previous);
            return previous.Level + "% · No signal";
        }

        info = sample.Error;
        return "—";
    }

    private void Draw()
    {
        if (closed)
        {
            return;
        }

        string summary = Description(Current, LastReading, out string info);
        Menu.UpdateHeader(Current, LastReading, info);
        string hint = Name + "\n" + summary + "\n" + info;
        if (hint.Length > 63)
        {
            hint = hint.Substring(0, 62) + "…";
        }

        if (Card != null)
        {
            Card.UpdateData(Current, LastReading, Settings);
        }
        else if (NotificationIcon.Text != hint)
        {
            NotificationIcon.Text = hint;
        }

        bool light = ReadFlag(Theme, "SystemUsesLightTheme");
        if (SystemInformation.HighContrast)
        {
            light = SystemColors.Window.GetBrightness() > 0.5f;
        }

        int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
        bool stale = Current.Level < 0;
        int level = LastReading == null ? -1 : LastReading.Level;
        string key = String.Join(
            "/",
            size,
            level,
            Current.Charging,
            Current.Wired,
            stale,
            light,
            Menu.Numbers.Checked
        );
        if (key == iconKey)
        {
            return;
        }

        using (
            Bitmap pic = Badge.Paint(
                size,
                level,
                Current.Charging,
                stale,
                light,
                Menu.Numbers.Checked,
                Current.Wired
            )
        )
        {
            Icon old = icon;
            icon = Badge.IconFrom(pic);
            NotificationIcon.Icon = icon;
            old?.Dispose();
            iconKey = key;
        }
    }

    protected override void ExitThreadCore()
    {
        closed = true;
        timer.Stop();
        NotificationIcon.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            closed = true;
            watcher?.Dispose();
            Card?.Dispose();
            timer.Dispose();
            NotificationIcon.Dispose();
            Menu.Dispose();
            icon?.Dispose();
        }

        base.Dispose(disposing);
    }
}
