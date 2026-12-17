using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using static ParoTray.UI.PopupSurface;

namespace ParoTray.UI;

internal sealed partial class TrayMenu
{
    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        if (closingFrame != null)
        {
            Present(e.Graphics, closingFrame);
            return;
        }
        using (Bitmap frame = RenderMenu(Acrylic))
        {
            Present(e.Graphics, frame);
        }
    }

    internal Bitmap RenderMenu(bool glass)
    {
        bool contrast = SystemInformation.HighContrast;
        Bitmap frame = new(Width, Height, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(frame))
        using (StringFormat format = new(StringFormat.GenericTypographic))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.TextContrast = 0;
            g.Clear(
                contrast ? SystemColors.Menu
                : glass ? Color.FromArgb(28, 17, 26, 31)
                : Solid
            );
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.FormatFlags &= ~StringFormatFlags.NoClip;
            format.Trimming = StringTrimming.EllipsisCharacter;
            format.LineAlignment = StringAlignment.Center;
            foreach (ToolStripItem item in Items)
            {
                Rectangle bounds = item.Bounds;
                Row row = item as Row;
                if (row == null)
                {
                    using (
                        Brush line = new SolidBrush(
                            contrast ? SystemColors.MenuText : Color.FromArgb(20, Color.White)
                        )
                    )
                    {
                        g.FillRectangle(line, 0, bounds.Top + bounds.Height / 2, Width, Math.Max(1, Px(1)));
                    }

                    continue;
                }
                bool hot = row.Enabled && row.Selected;
                Color ink = contrast
                    ? (hot ? SystemColors.HighlightText : SystemColors.MenuText)
                    : Color.White;
                if (!row.Enabled)
                {
                    ink = contrast ? SystemColors.GrayText : Color.FromArgb(114, Color.White);
                }

                if (hot)
                {
                    Color hover = contrast
                        ? SystemColors.Highlight
                        : Color.FromArgb(row.Pressed ? 10 : 16, Color.White);
                    using (Brush brush = new SolidBrush(hover))
                    using (
                        GraphicsPath path = Rounded(
                            Px(4),
                            bounds.Top + Px(2),
                            Width - Px(8),
                            bounds.Height - Px(2) * 2,
                            Px(4)
                        )
                    )
                    {
                        g.FillPath(brush, path);
                    }
                }

                // Grayscale antialiasing on glass needs a small coverage correction
                // at low DPI to match the stroke weight of Windows' DirectWrite text.
                int passes = row.Enabled && !contrast && scale < 1.5f ? 2 : 1;
                for (int pass = 0; pass < passes; pass++)
                {
                    using (Brush brush = new SolidBrush(pass == 0 ? ink : Color.FromArgb(110, ink)))
                    {
                        format.Alignment = StringAlignment.Center;
                        if (row == Lod)
                        {
                            DrawLift(g, brush, bounds);
                        }
                        else if (row == Ripple || row == AngleSnap)
                        {
                            DrawPathIcon(g, brush, bounds, row == Ripple);
                        }
                        else
                        {
                            g.DrawString(
                                row.Glyph,
                                row == Numbers ? percent : symbols,
                                brush,
                                new RectangleF(Px(11), bounds.Top, Px(24), bounds.Height),
                                format
                            );
                        }

                        int right = Px(16);
                        if (flyout && row.Checked)
                        {
                            g.DrawString(
                                "\uE73E",
                                symbols,
                                brush,
                                new RectangleF(Px(11), bounds.Top, Px(24), bounds.Height),
                                format
                            );
                        }

                        if (!flyout && row.Enabled && row.HasDropDownItems)
                        {
                            using (Pen pen = new(brush, Math.Max(1, scale)))
                            {
                                float x = Width - Px(18),
                                    y = bounds.Top + bounds.Height / 2f;
                                g.DrawLines(
                                    pen,
                                    new[]
                                    {
                                        new PointF(x - Px(2), y - Px(4)),
                                        new PointF(x + Px(2), y),
                                        new PointF(x - Px(2), y + Px(4)),
                                    }
                                );
                            }
                            right += Px(16);
                        }
                        bool check = row.Checked && row.Value.Length == 0;
                        if (!flyout && (check || row.Value.Length > 0))
                        {
                            format.Alignment = StringAlignment.Far;
                            int w = Px(
                                check ? 24
                                : row == Dpi ? 116
                                : row == Mode ? 98
                                : row == Header || row == Debounce ? 48
                                : 64
                            );
                            g.DrawString(
                                check ? "\uE73E" : row.Value,
                                check ? symbols : label,
                                brush,
                                new RectangleF(Width - right - w, bounds.Top, w, bounds.Height),
                                format
                            );
                            right += w + Px(4);
                        }

                        format.Alignment = StringAlignment.Near;
                        g.DrawString(
                            row.Text,
                            label,
                            brush,
                            new RectangleF(Px(43), bounds.Top, Width - Px(43) - right, bounds.Height),
                            format
                        );
                    }
                }
            }
        }

        return frame;
    }

    private void DrawPathIcon(Graphics g, Brush brush, Rectangle bounds, bool ripple)
    {
        float x = Px(23),
            y = bounds.Top + bounds.Height / 2f;
        using (Pen pen = new(brush, scale))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            if (ripple)
            {
                g.DrawBezier(pen, x - Px(7), y, x - Px(4), y - Px(12), x + Px(4), y + Px(12), x + Px(7), y);
            }
            else
            {
                g.DrawLine(pen, x - Px(7), y + Px(5), x + Px(6), y - Px(6));
                g.DrawLine(pen, x - Px(7), y + Px(5), x + Px(7), y + Px(5));
                g.DrawArc(pen, x - Px(14), y - Px(2), Px(14), Px(14), -40, 40);
            }
        }
    }

    private void DrawLift(Graphics g, Brush brush, Rectangle bounds)
    {
        float x = Px(23),
            y = bounds.Top + bounds.Height / 2f;
        using (Pen pen = new(brush, scale))
        {
            g.DrawLine(pen, x - Px(7), y + Px(6), x + Px(7), y + Px(6));
            g.DrawLine(pen, x, y + Px(3), x, y - Px(6));
            g.DrawLines(
                pen,
                new[]
                {
                    new PointF(x - Px(4), y - Px(2)),
                    new PointF(x, y - Px(6)),
                    new PointF(x + Px(4), y - Px(2)),
                }
            );
        }
    }
}
