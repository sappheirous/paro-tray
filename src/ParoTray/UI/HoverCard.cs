using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ParoTray.Device;

namespace ParoTray.UI;

internal sealed class HoverCard : Control
{
    [StructLayout(LayoutKind.Sequential)]
    private struct IconId
    {
        public int size;
        public IntPtr window;
        public uint id;
        public Guid guid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [DllImport("shell32.dll")]
    private static extern int Shell_NotifyIconGetRect(ref IconId id, out Rect bounds);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int command);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    internal bool Displayed => IsHandleCreated && IsWindowVisible(Handle);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint color, byte alpha, int flags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr hwnd,
        IntPtr after,
        int x,
        int y,
        int w,
        int h,
        uint flags
    );

    private double opacity;
    internal double Opacity
    {
        get { return opacity; }
        private set
        {
            opacity = value;
            SetLayeredWindowAttributes(Handle, 0, (byte)Math.Round(value * 255), 2);
        }
    }

    // .NET Framework NotifyIcon does not expose its Shell identifier publicly.
    internal static Rectangle IconBounds(NotifyIcon icon)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(NotifyIcon);
        var win = type.GetField("window", flags) ?? type.GetField("_window", flags);
        var number = type.GetField("id", flags) ?? type.GetField("_id", flags);
        if (win == null || number == null)
        {
            return Rectangle.Empty;
        }

        var native = win.GetValue(icon) as NativeWindow;
        if (native == null || native.Handle == IntPtr.Zero)
        {
            return Rectangle.Empty;
        }

        var id = new IconId
        {
            size = Marshal.SizeOf(typeof(IconId)),
            window = native.Handle,
            id = Convert.ToUInt32(number.GetValue(icon)),
        };
        if (Shell_NotifyIconGetRect(ref id, out Rect r) != 0)
        {
            return Rectangle.Empty;
        }

        return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
    }

    private readonly Timer timer = new() { Interval = 30 };
    private readonly Stopwatch clock = new();
    private readonly float scale;
    private readonly Font title;
    private readonly Font body;
    private readonly Font icons;
    private Rectangle target;
    private Point rest;
    private bool leaving;
    private bool glass;
    private bool motion;
    private bool requested;
    private double initial;
    private int offset;
    private BatterySample sample;
    private BatterySample last;
    private MouseSettings settings;
    internal event Action Requested;
    internal bool Pending => timer.Enabled && !leaving;

    private int Px(int n) => (int)Math.Round(n * scale);

    internal HoverCard()
    {
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
        {
            scale = g.DpiX / 96f;
        }

        Visible = false;
        SetTopLevel(true);
        SetStyle(ControlStyles.Selectable, false);
        ClientSize = new Size(Px(292), Px(144));
        title = new Font("Segoe UI Semibold", 15 * scale, GraphicsUnit.Pixel);
        body = new Font("Segoe UI", 14 * scale, GraphicsUnit.Pixel);
        icons = new Font("Segoe Fluent Icons", 16 * scale, GraphicsUnit.Pixel);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
        timer.Tick += Tick;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            p.Style = unchecked((int)0x80000000); // WS_POPUP
            p.ExStyle = 0x08000000 | 0x80 | 0x20 | 0x80000 | 8;
            return p;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2,
            dark = 1;
        PopupSurface.DwmSetWindowAttribute(Handle, 33, ref round, 4);
        PopupSurface.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
    }

    internal void UpdateData(BatterySample current, BatterySample previous, MouseSettings data)
    {
        sample = current;
        last = previous;
        settings = data != null && data.Profile == current.Profile ? data : null;
        if (Displayed)
        {
            Invalidate();
        }
    }

    internal void Hover(NotifyIcon icon)
    {
        Point p = Cursor.Position;
        if (Pending && target.Contains(p))
        {
            return;
        }

        Rectangle bounds = IconBounds(icon);
        if (!bounds.Contains(p))
        {
            bounds = new Rectangle(p.X - Px(8), p.Y - Px(8), Px(17), Px(17));
        }

        BeginHover(bounds);
    }

    internal void BeginHover(Rectangle bounds)
    {
        Dismiss();
        target = bounds;
        requested = false;
        clock.Restart();
        timer.Interval = 30;
        timer.Start();
    }

    internal void Dismiss()
    {
        timer.Stop();
        leaving = false;
        if (Displayed)
        {
            ShowWindow(Handle, 0);
        }
    }

    internal static Point Place(Rectangle area, Rectangle icon, Size size, int gap)
    {
        int x = icon.Left + (icon.Width - size.Width) / 2;
        int y = icon.Top - gap - size.Height;
        if (y < area.Top)
        {
            y = icon.Bottom + gap;
        }

        return new Point(
            Math.Max(area.Left, Math.Min(area.Right - size.Width, x)),
            Math.Max(area.Top, Math.Min(area.Bottom - size.Height, y))
        );
    }

    private void Tick(object sender, EventArgs e)
    {
        if (!leaving && (!target.Contains(Cursor.Position) || MouseButtons != MouseButtons.None))
        {
            if (!Displayed || !motion)
            {
                Dismiss();
                return;
            }

            initial = Opacity;
            leaving = true;
            clock.Restart();
            timer.Interval = 15;
        }

        if (leaving)
        {
            double t = clock.Elapsed.TotalMilliseconds / 115;
            if (t >= 1)
            {
                Dismiss();
                return;
            }

            Opacity = initial * TrayMenu.Fade(t);
            return;
        }

        if (!Displayed)
        {
            if (!requested && clock.ElapsedMilliseconds >= 135)
            {
                requested = true;
                Requested?.Invoke();
            }

            if (clock.ElapsedMilliseconds < 375)
            {
                return;
            }

            if (!Pending || sample == null)
            {
                Dismiss();
                return;
            }

            rest = Place(Screen.FromRectangle(target).WorkingArea, target, Size, Px(9));
            motion = TrayMenu.AnimationsEnabled();
            offset = rest.Y < target.Top ? Px(7) : -Px(7);
            Opacity = motion ? 0.01 : 254.0 / 255;
            glass = PopupSurface.ApplyGlass(Handle);
            SetWindowPos(Handle, new IntPtr(-1), rest.X, rest.Y + (motion ? offset : 0), Width, Height, 0x50);
            clock.Restart();
            timer.Interval = motion ? 15 : 60;
        }

        if (motion && timer.Interval == 15)
        {
            double t = Math.Min(1, clock.Elapsed.TotalMilliseconds / 160);
            SetWindowPos(
                Handle,
                IntPtr.Zero,
                rest.X,
                rest.Y + (int)Math.Round(offset * (1 - TrayMenu.Entrance(t))),
                0,
                0,
                0x15
            );
            Opacity = Math.Max(0.01, t * 254 / 255);
            if (t >= 1)
            {
                timer.Interval = 60;
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (Bitmap frame = Render(glass))
        {
            PopupSurface.Present(e.Graphics, frame);
        }

        base.OnPaint(e);
    }

    internal Bitmap Render(bool acrylic)
    {
        Bitmap frame = new(Width, Height, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(frame))
        using (var format = new StringFormat(StringFormat.GenericTypographic))
        {
            g.Clear(acrylic ? Color.FromArgb(28, 17, 26, 31) : Color.FromArgb(39, 45, 50));
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            format.LineAlignment = StringAlignment.Center;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.Trimming = StringTrimming.EllipsisCharacter;
            Color muted = Color.FromArgb(204, 214, 222);
            Color blue = Color.FromArgb(123, 209, 255);
            bool stale = sample.Level < 0;
            int level = stale ? (last == null ? -1 : last.Level) : sample.Level;
            Color accent =
                stale ? Color.Gray
                : sample.Charging ? Color.FromArgb(110, 225, 164)
                : level <= 10 ? Color.LightCoral
                : level <= 20 ? Color.FromArgb(255, 201, 97)
                : blue;
            Action<string, Font, Color, int, int, int> draw = (s, f, c, x, y, w) =>
            {
                using (var b = new SolidBrush(c))
                {
                    g.DrawString(s, f, b, new RectangleF(x, y, w, 24), format);
                }
            };
            draw("\uE962", icons, Color.White, 18, 12, 22);
            draw("LAMZU Paro Aurora", title, Color.White, 44, 12, 157);
            if (sample.Charging || sample.Wired)
            {
                draw("\uE945", icons, accent, 207, 12, 20);
            }

            format.Alignment = StringAlignment.Far;
            draw(level < 0 ? "—" : level + "%", title, stale ? muted : Color.White, 226, 12, 48);
            format.Alignment = StringAlignment.Near;
            using (var path = PopupSurface.Rounded(18, 46, 256, 6, 3))
            using (var track = new SolidBrush(Color.FromArgb(62, Color.White)))
            {
                g.FillPath(track, path);
            }

            if (level > 0)
            {
                using (var path = PopupSurface.Rounded(18, 46, Math.Max(6, 256 * level / 100f), 6, 3))
                using (var fill = new SolidBrush(accent))
                {
                    g.FillPath(fill, path);
                }
            }

            if (stale)
            {
                Tray.Description(sample, last, out string info);
                draw(
                    sample.Wired ? "USB connected"
                        : last == null ? "Battery unavailable"
                        : "No signal",
                    title,
                    Color.White,
                    18,
                    68,
                    256
                );
                draw(info ?? "", body, muted, 18, 98, 256);
            }
            else
            {
                string dpi =
                    settings == null || settings.Dpi == null
                        ? "—"
                        : DpiTable.Label(settings.Dpi.Current) + " DPI";
                string mode = settings == null ? "—" : TrayMenu.ValueLabel(Setting.Mode, settings.Mode, true);
                draw("\uE77B", icons, muted, 18, 67, 22);
                draw(sample.Profile > 0 ? "Profile " + sample.Profile : "—", body, Color.White, 44, 67, 100);
                draw("\uE7FC", icons, muted, 18, 101, 22);
                draw(mode, body, Color.White, 44, 101, 100);
                draw("\uE9D9", icons, muted, 153, 101, 22);
                draw(settings == null ? "—" : settings.Rate + " Hz", body, Color.White, 179, 101, 97);
                if (dpi.Length > 10)
                {
                    draw(dpi.Replace(" DPI", ""), body, Color.White, 153, 67, 122);
                }
                else
                {
                    draw("\uE773", icons, muted, 153, 67, 22);
                    draw(dpi, body, Color.White, 179, 67, 97);
                }
            }
        }

        return frame;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            title.Dispose();
            body.Dispose();
            icons.Dispose();
        }

        base.Dispose(disposing);
    }
}
