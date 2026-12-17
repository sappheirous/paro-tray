using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ParoTray.UI;

internal static class Badge
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    internal static Icon IconFrom(Bitmap bmp)
    {
        IntPtr h = bmp.GetHicon();
        try
        {
            using (Icon borrowed = Icon.FromHandle(h))
            {
                return (Icon)borrowed.Clone();
            }
        }
        finally
        {
            DestroyIcon(h);
        }
    }

    private static void Round(Graphics g, Brush b, float x, float y, float w, float h, float radius)
    {
        float d = Math.Min(2 * radius, Math.Min(w, h));
        if (d <= 0)
        {
            return;
        }

        using (GraphicsPath path = new())
        {
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(b, path);
        }
    }

    internal static Bitmap Paint(
        int size,
        int level,
        bool charging,
        bool stale,
        bool light,
        bool numbers,
        bool wired = false
    )
    {
        Color fg = light ? Color.FromArgb(25, 25, 25) : Color.White;
        bool dim = stale || level < 0;
        Color fill =
            charging && !dim ? (light ? Color.FromArgb(15, 123, 54) : Color.FromArgb(106, 220, 132))
            : wired ? (light ? Color.FromArgb(0, 95, 160) : Color.FromArgb(115, 196, 255))
            : dim ? fg
            : level <= 10 ? (light ? Color.FromArgb(196, 43, 28) : Color.FromArgb(255, 111, 103))
            : level <= 20 ? (light ? Color.FromArgb(158, 91, 0) : Color.FromArgb(255, 196, 57))
            : fg;
        const int scale = 4;
        using (Bitmap hi = new(scale * size, scale * size, PixelFormat.Format32bppPArgb))
        using (Graphics g = Graphics.FromImage(hi))
        using (Brush ink = new SolidBrush(fg))
        using (Brush meter = new SolidBrush(fill))
        {
            g.ScaleTransform(scale * size / 16f, scale * size / 16f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (numbers && level >= 0)
            {
                using (FontFamily family = new("Segoe UI"))
                using (GraphicsPath label = new())
                {
                    label.AddString(
                        level.ToString(),
                        family,
                        (int)FontStyle.Bold,
                        100,
                        PointF.Empty,
                        StringFormat.GenericTypographic
                    );
                    RectangleF box = label.GetBounds();
                    float width =
                        level == 100 ? 16
                        : level >= 10 ? 14
                        : 7;
                    g.TranslateTransform((16 - width) / 2, 2.5f);
                    g.ScaleTransform(width / box.Width, 11 / box.Height);
                    g.TranslateTransform(-box.X, -box.Y);
                    g.FillPath(meter, label);
                }
            }
            else
            {
                Round(g, ink, 0, 3, 14, 10, 2.4f);
                g.CompositingMode = CompositingMode.SourceCopy;
                Round(g, Brushes.Transparent, 1, 4, 12, 8, 1.4f);
                g.CompositingMode = CompositingMode.SourceOver;
                Round(g, ink, 15, 6, 1, 4, 0.5f);
                if (level < 0 && !wired)
                {
                    Round(g, ink, 4, 7.3f, 6, 1.4f, 0.7f);
                }
                else if (level > 0)
                {
                    Round(g, meter, 2, 5, Math.Max(1f, level / 10f), 6, 0.8f);
                }

                if (wired || (charging && !stale))
                {
                    PointF[] bolt =
                    {
                        new(8.7f, 1.5f),
                        new(4, 8.7f),
                        new(7, 8.7f),
                        new(5.5f, 14.5f),
                        new(10.3f, 7.2f),
                        new(7.4f, 7.2f),
                    };
                    g.CompositingMode = CompositingMode.SourceCopy;
                    using (Pen cut = new(Color.Transparent, 1.9f))
                    {
                        cut.LineJoin = LineJoin.Round;
                        g.DrawPolygon(cut, bolt);
                    }
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.FillPolygon(ink, bolt);
                }
            }
            g.Flush();
            Bitmap b = new(size, size, PixelFormat.Format32bppArgb);
            using (Graphics outG = Graphics.FromImage(b))
            {
                outG.InterpolationMode = InterpolationMode.HighQualityBicubic;
                outG.PixelOffsetMode = PixelOffsetMode.Half;
                using (ImageAttributes a = new())
                {
                    if (dim)
                    {
                        ColorMatrix m = new() { Matrix33 = 0.56f };
                        a.SetColorMatrix(m);
                    }

                    outG.DrawImage(
                        hi,
                        new Rectangle(0, 0, size, size),
                        0,
                        0,
                        hi.Width,
                        hi.Height,
                        GraphicsUnit.Pixel,
                        a
                    );
                }
            }

            return b;
        }
    }
}
