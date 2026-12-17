using System;
using System.Drawing;
using System.Windows.Forms;
using ParoTray.Device;
using static ParoTray.UI.PopupSurface;

namespace ParoTray.UI;

// ContextMenuStrip handles tray placement, focus, keyboard navigation and dismissal.
// Paint a single premultiplied surface so DWM can composite Acrylic behind the text.
internal sealed partial class TrayMenu : ContextMenuStrip
{
    private const int MenuWidth = 244;
    private readonly bool flyout;
    private readonly int width;
    private readonly float scale;
    private readonly Font label;
    private readonly Font symbols;
    private readonly Font percent;
    internal readonly ToolStripMenuItem Header;
    internal readonly ToolStripMenuItem Numbers;
    internal readonly ToolStripMenuItem Startup;
    internal readonly ToolStripMenuItem Quit;
    internal readonly Row Profile;
    internal readonly Row Dpi;
    internal readonly Row Mode;
    internal readonly Row Rate;
    internal readonly Row Debounce;
    internal readonly Row Lod;
    internal readonly Row Sync;
    internal readonly Row Ripple;
    internal readonly Row AngleSnap;
    internal readonly Row Sleep;
    private readonly Row[] settingsRows;
    internal event Action<Setting, int> Change;
    internal event Action CustomDpi;
    private DpiTable displayedDpi;
    private const int DpiWidth = 196;
    private int[] rates;
    internal bool Acrylic { get; private set; }
    private static readonly Color Solid = Color.FromArgb(39, 45, 50);

    private int Px(int units) => (int)Math.Round(units * scale);

    internal TrayMenu()
        : this(0) { }

    internal TrayMenu(float dpiScale, int flyoutWidth = 0)
    {
        flyout = flyoutWidth > 0;
        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
        {
            scale = dpiScale > 0 ? dpiScale : screen.DpiX / 96f;
        }

        label = new Font("Segoe UI Variable Text", 14 * scale, GraphicsUnit.Pixel);
        if (label.Name != "Segoe UI Variable Text")
        {
            label.Dispose();
            label = new Font("Segoe UI", 14 * scale, GraphicsUnit.Pixel);
        }

        percent = new Font("Segoe UI", 18 * scale, GraphicsUnit.Pixel);
        symbols = new Font("Segoe Fluent Icons", 16 * scale, GraphicsUnit.Pixel);
        if (symbols.Name != "Segoe Fluent Icons")
        {
            symbols.Dispose();
            symbols = new Font("Segoe MDL2 Assets", 16 * scale, GraphicsUnit.Pixel);
        }

        AutoSize = false;
        ShowImageMargin = ShowCheckMargin = ShowItemToolTips = false;
        DropShadowEnabled = true;
        Font = label;
        BackColor = Solid;
        ForeColor = Color.White;
        DoubleBuffered = false;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
        width = Px(flyout ? flyoutWidth : MenuWidth);
        animation.Tick += Animate;
        if (flyout)
        {
            return;
        }

        Header = new Row(this, "LAMZU Paro Aurora", "");
        Profile = new Row(this, "Profile", "\uE77B");
        Dpi = new Row(this, "DPI", "\uE962");
        Mode = new Row(this, "Mode", "\uE7FC");
        Rate = new Row(this, "Polling Rate", "\uE9D9");
        Debounce = new Row(this, "Debounce Time", "\uE916");
        Lod = new Row(this, "LOD", "");
        Sync = Toggle("Motion Sync", "\uE895", Setting.Sync);
        Ripple = Toggle("Ripple Control", "", Setting.Ripple);
        AngleSnap = Toggle("Angle Snap", "", Setting.AngleSnap);
        Sleep = new Row(this, "Sleep Time", "\uE708");
        settingsRows = new[] { Profile, Dpi, Mode, Rate, Debounce, Lod, Sync, Ripple, AngleSnap, Sleep };
        Options(Profile, Setting.Profile, MouseSettings.Profiles);
        Options(Mode, Setting.Mode, MouseSettings.Modes);
        Options(Debounce, Setting.Debounce, MouseSettings.DebounceTimes);
        Options(Lod, Setting.Lod, MouseSettings.Heights);
        Options(Sleep, Setting.Sleep, MouseSettings.SleepTimes);
        SetSettings(null, "…");
        Numbers = new Row(this, "Show percentage", "%");
        Startup = new Row(this, "Start with Windows", "\uE7E8");
        Quit = new Row(this, "Exit", "\uE8BB");
        Items.AddRange(
            new ToolStripItem[]
            {
                Header,
                Divider(),
                Profile,
                Dpi,
                Mode,
                Rate,
                Debounce,
                Lod,
                Sync,
                Ripple,
                AngleSnap,
                Sleep,
                Divider(),
                Numbers,
                Startup,
                Divider(),
                Quit,
            }
        );
        Fit();
    }

    private void Fit() => Fit(Screen.FromPoint(Cursor.Position).WorkingArea.Height);

    internal void Fit(int availableHeight)
    {
        // WinForms caps the popup height to the desktop before laying out its items.
        // On short displays, reduce row padding so the last commands stay reachable.
        int fixedHeight = Padding.Vertical;
        int rows = 0;
        foreach (ToolStripItem item in Items)
        {
            if (item is Row)
            {
                rows++;
            }
            else
            {
                fixedHeight += item.Height;
            }
        }

        int limit = Math.Max(1, (availableHeight - fixedHeight - Px(4)) / Math.Max(1, rows));
        int height = fixedHeight;
        foreach (ToolStripItem item in Items)
        {
            if (item is Row row)
            {
                row.Height = Math.Min(row.PreferredHeight, limit);
                height += row.Height;
            }
        }

        Size = new Size(width, height);
    }

    protected override void OnItemClicked(ToolStripItemClickedEventArgs e)
    {
        // The default DropDown implementation dismisses the entire menu chain.
        // Keep the root in menu mode so Esc and outside clicks still work.
        if (flyout)
        {
            var owner = OwnerItem as ToolStripDropDownItem;
            if (owner != null)
            {
                owner.HideDropDown();
                owner.Select();
            }
        }
        else if (e.ClickedItem == Header || e.ClickedItem == Quit)
        {
            base.OnItemClicked(e);
        }
    }

    private void Choose(Setting key, int value)
    {
        Change?.Invoke(key, value);
    }

    internal static string ValueLabel(Setting key, int value, bool compact)
    {
        switch (key)
        {
            case Setting.Profile:
                return (compact ? "" : "Profile ") + value;
            case Setting.Mode:
                if (value == MouseSettings.Fps20K)
                {
                    return "20K FPS";
                }

                return (value == MouseSettings.Competition ? "Competition" : "High-Speed")
                    + (compact ? "" : " Mode");
            case Setting.Sleep:
                if (value == 0 || value == 0xff00 || value == 0xffff)
                {
                    return "Off";
                }

                return value % 60 == 0 ? (value / 60) + " min" : value + " s";
            case Setting.Rate:
                return value + " Hz";
            case Setting.Debounce:
                return value + " ms";
            case Setting.Lod:
                return MouseSettings.HeightLabel(value);
            default:
                throw new ArgumentOutOfRangeException(nameof(key));
        }
    }

    private Row Toggle(string title, string icon, Setting key)
    {
        Row toggle = new(this, title, icon) { Tag = key };
        toggle.Click += delegate
        {
            if (toggle.Enabled)
            {
                Choose(key, toggle.Checked ? 0 : 1);
            }
        };
        return toggle;
    }

    private void Options(ToolStripMenuItem owner, Setting key, int[] values)
    {
        owner.Tag = key;
        TrayMenu choices = new(scale, key == Setting.Mode ? 196 : 132);
        foreach (int value in values)
        {
            string title = ValueLabel(key, value, false);
            Row choice = new(choices, title, "", key == Setting.Debounce ? 28 : 32) { Tag = value };

            choice.Click += delegate
            {
                if (owner.Enabled && !choice.Checked)
                {
                    Choose(key, value);
                }
            };
            choices.Items.Add(choice);
        }

        choices.Fit();
        owner.DropDown = choices;
    }

    private void DpiOption(TrayMenu choices, string title, Setting key, int value, bool selected)
    {
        Row option = new(choices, title, "") { Checked = selected };
        option.Click += delegate
        {
            if (Dpi.Enabled && !selected)
            {
                Choose(key, value);
            }
        };
        choices.Items.Add(option);
    }

    private void UpdateDpi(DpiTable table)
    {
        Dpi.Value = DpiTable.Label(table.Current);
        if (table.Same(displayedDpi))
        {
            return;
        }

        if (displayedDpi != null)
        {
            Dpi.DropDown.Dispose();
        }

        displayedDpi = table;
        TrayMenu choices = new(scale, DpiWidth);
        if (table.Count == 1 && !table.Split)
        {
            var presets = new System.Collections.Generic.SortedSet<int> { 400, 800, 1200, 1600, 3200 };
            presets.Add(DpiTable.X(table.Current));
            foreach (int dpi in presets)
            {
                DpiOption(
                    choices,
                    dpi + " DPI",
                    Setting.Dpi,
                    DpiTable.Pair(dpi, dpi),
                    dpi == DpiTable.X(table.Current)
                );
            }
        }
        else
        {
            for (int i = 1; i <= table.Count; i++)
            {
                DpiOption(
                    choices,
                    i + "   ·   " + DpiTable.Label(table.At(i)),
                    Setting.Stage,
                    i,
                    i == table.Stage
                );
            }
        }

        choices.Items.Add(choices.Divider());
        Row edit = new(choices, "Custom DPI…", "\uE70F");
        edit.Click += delegate
        {
            if (Dpi.Enabled && CustomDpi != null)
            {
                CustomDpi();
            }
        };
        choices.Items.Add(edit);
        choices.Fit();
        Dpi.DropDown = choices;
    }

    private bool resumingEditor;

    internal DialogResult ShowEditor(DpiEditor editor)
    {
        AutoClose = false;
        try
        {
            return editor.ShowDialog(this);
        }
        finally
        {
            AutoClose = true;
            // The modal dialog removes WinForms' menu input filter. Reattach it
            // to the still-visible menu without animating or reloading the profile.
            if (Visible && !leaving && !IsDisposed)
            {
                resumingEditor = true;
                try
                {
                    Show(Location, ToolStripDropDownDirection.BelowRight);
                }
                finally
                {
                    resumingEditor = false;
                }
            }
        }
    }

    internal void ShowSaving(Setting key)
    {
        foreach (Row row in settingsRows)
        {
            row.Enabled = false;
            if (row == Dpi ? key == Setting.Dpi || key == Setting.Stage : object.Equals(row.Tag, key))
            {
                row.Value = "…";
                row.AccessibleName = row.Text + ", saving";
            }
        }

        Invalidate();
    }

    internal void SetSettings(MouseSettings settings, string placeholder)
    {
        if (settings != null && rates != settings.Rates)
        {
            if (rates != null)
            {
                Rate.DropDown.Dispose();
            }

            rates = settings.Rates;
            Options(Rate, Setting.Rate, rates);
        }

        foreach (Row row in settingsRows)
        {
            row.Enabled =
                settings != null && (row == Dpi ? settings.Dpi != null : settings.Get((Setting)row.Tag) >= 0);
            row.Checked = false;
            row.Value = settings != null && !row.Enabled ? "—" : placeholder;
            if (row.Enabled)
            {
                if (row == Dpi)
                {
                    UpdateDpi(settings.Dpi);
                }
                else if (!row.HasDropDownItems)
                {
                    row.Checked = settings.Get((Setting)row.Tag) == 1;
                    row.Value = row.Checked ? "On" : "Off";
                }
                else
                {
                    Setting key = (Setting)row.Tag;
                    int selected = settings.Get(key);
                    row.Value = ValueLabel(key, selected, true);
                    foreach (Row option in row.DropDownItems)
                    {
                        option.Checked = (int)option.Tag == selected;
                    }
                }
            }
            else if (row.HasDropDownItems && row.DropDown.Visible)
            {
                row.HideDropDown();
            }

            row.AccessibleName = row.Text + ", " + row.Value;
        }

        Invalidate();
    }

    private ToolStripSeparator Divider()
    {
        return new ToolStripSeparator
        {
            AutoSize = false,
            Margin = Padding.Empty,
            Size = new Size(width, Px(3)),
        };
    }

    internal void UpdateHeader(BatterySample current, BatterySample last, string info)
    {
        string level = last == null ? "" : last.Level + "%";
        string text = "LAMZU Paro Aurora";
        if (current.Wired && !current.Charging)
        {
            text = "USB connected";
        }
        else if (current.Level < 0)
        {
            text = last != null ? "No signal" : info;
        }
        else if (current.Charging)
        {
            text = "Charging";
        }

        ((Row)Header).Value = level;
        Header.Text = text;
        Header.AccessibleName = text + " " + level + (last == null ? "" : ", " + info);
        Header.Invalidate();
    }

    internal sealed class Row : ToolStripMenuItem
    {
        internal readonly string Glyph;
        internal readonly int PreferredHeight;
        internal string Value = "";

        internal Row(TrayMenu menu, string text, string glyph, int height = 32)
            : base(text)
        {
            Glyph = glyph;
            PreferredHeight = menu.Px(height);
            AutoSize = false;
            Margin = Padding.Empty;
            Size = new Size(menu.width, PreferredHeight);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 3,
            dark = 1,
            noBorder = -2;
        DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        DwmSetWindowAttribute(Handle, 34, ref noBorder, 4);
    }

    protected override void OnOpening(System.ComponentModel.CancelEventArgs e)
    {
        if (resumingEditor)
        {
            return;
        }

        base.OnOpening(e);
        if (e.Cancel)
        {
            return;
        }

        Acrylic = ApplyGlass(Handle);
        StartOpening();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (settingsRows != null)
            {
                foreach (Row row in settingsRows)
                {
                    if (row.HasDropDownItems)
                    {
                        row.DropDown.Dispose();
                    }
                }
            }

            transition++;
            ClearFrame();
            animation.Dispose();
            label.Dispose();
            percent.Dispose();
            symbols.Dispose();
        }

        base.Dispose(disposing);
    }
}
