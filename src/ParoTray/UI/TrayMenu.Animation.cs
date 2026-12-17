using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ParoTray.UI;

internal sealed partial class TrayMenu
{
    private const int EnterMs = 167;
    private const int LeaveMs = 135;

    // Keep WS_EX_LAYERED throughout the interaction. At exactly 1 WinForms
    // removes the layer and would have to recreate it on the first fade frame.
    private const double ShownOpacity = 254.0 / 255;
    private readonly Timer animation = new() { Interval = 10 };
    private readonly Stopwatch clock = new();
    private Point rest;
    private int travel;
    private double startOpacity;
    private Bitmap closingFrame;
    private int transition;
    private bool motion;
    private bool leaving;
    private bool finishing;
    internal bool Dismissing => leaving;
    private ToolStripDropDownCloseReason reason;

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(int action, int param, out int enabled, int flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

    internal static bool AnimationsEnabled()
    {
        const int GetClientAreaAnimation = 0x1042;
        return !SystemInformation.HighContrast
            && !SystemInformation.TerminalServerSession
            && SystemInformation.IsMenuAnimationEnabled
            && SystemParametersInfo(GetClientAreaAnimation, 0, out int enabled, 0)
            && enabled != 0;
    }

    private void StartOpening()
    {
        transition++;
        ClearFrame();
        animation.Stop();
        animation.Interval = 10;
        leaving = finishing = false;
        motion = Opacity > 0 && AnimationsEnabled();
        if (Opacity > 0)
        {
            Opacity = motion ? 0.01 : 1;
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        if (resumingEditor)
        {
            return;
        }

        if (!flyout)
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            foreach (Row row in settingsRows)
            {
                if (row != Dpi && row != Rate && !row.HasDropDownItems)
                {
                    continue;
                }

                int space = row.HasDropDownItems ? row.DropDown.Width : Px(row == Dpi ? DpiWidth : 132);
                row.DropDownDirection =
                    Right + space > work.Right
                        ? ToolStripDropDownDirection.Left
                        : ToolStripDropDownDirection.Right;
            }
        }

        if (motion)
        {
            rest = Location;
            travel = Cursor.Position.Y >= rest.Y + Height / 2 ? Px(10) : -Px(10);
            clock.Restart();
            Animate(this, EventArgs.Empty);
            animation.Start();
        }

        base.OnOpened(e);
    }

    // Invert x(t)=t^3 for cubic-bezier(0,0,0,1).
    internal static double Entrance(double progress)
    {
        double t = Math.Pow(Math.Max(0, Math.Min(1, progress)), 1.0 / 3);
        return t * t * (3 - 2 * t);
    }

    internal static double Fade(double progress)
    {
        double p = Math.Max(0, Math.Min(1, progress));
        return (1 - p) * (1 - p) * (1 + 2 * p);
    }

    // Wait for composition off the UI thread. The timer also advances the
    // transition if composition is paused or the display stops presenting.
    private void FollowDisplay(int ticket)
    {
        long before = clock.ElapsedMilliseconds;
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            int result = DwmFlush();
            try
            {
                BeginInvoke(new MethodInvoker(() => OnDisplayFrame(ticket, before, result)));
            }
            catch (InvalidOperationException) { } // The popup handle was released.
        });
    }

    private void OnDisplayFrame(int ticket, long before, int result)
    {
        if (ticket != transition || !leaving || finishing)
        {
            return;
        }

        if (result != 0 || clock.ElapsedMilliseconds - before < 2)
        {
            animation.Interval = 10;
            return;
        }

        Animate(this, EventArgs.Empty);
        if (ticket == transition && leaving && !finishing)
        {
            FollowDisplay(ticket);
        }
    }

    private void ClearFrame()
    {
        closingFrame?.Dispose();
        closingFrame = null;
    }

    private void Animate(object sender, EventArgs e)
    {
        double p = Math.Min(1, clock.Elapsed.TotalMilliseconds / (leaving ? LeaveMs : EnterMs));
        if (leaving)
        {
            // Fade in place, including when interrupted halfway through entry.
            Opacity = startOpacity * Fade(p);
        }
        else
        {
            int offset = (int)Math.Round(travel * (1 - Entrance(p)));
            if (Top != rest.Y + offset)
            {
                Location = new Point(rest.X, rest.Y + offset);
            }

            Opacity = Math.Min(ShownOpacity, Math.Max(0.01, p));
        }

        if (p < 1)
        {
            return;
        }

        animation.Stop();
        if (leaving)
        {
            finishing = true;
            Close(reason);
        }
    }

    protected override void OnClosing(ToolStripDropDownClosingEventArgs e)
    {
        if (!flyout && motion && !finishing && Visible && !Disposing && Opacity > 0.02)
        {
            e.Cancel = true;
            if (!leaving)
            {
                leaving = true;
                reason = e.CloseReason;
                startOpacity = Opacity;
                closingFrame = RenderMenu(Acrylic);
                clock.Restart();
                animation.Interval = 32;
                animation.Start();
                FollowDisplay(++transition);
            }
            return;
        }

        base.OnClosing(e);
    }

    protected override bool ProcessDialogKey(Keys keyData) => leaving || base.ProcessDialogKey(keyData);

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!leaving)
        {
            base.OnMouseUp(e);
        }
    }

    protected override void OnClosed(ToolStripDropDownClosedEventArgs e)
    {
        transition++;
        ClearFrame();
        animation.Stop();
        clock.Reset();
        if (motion)
        {
            Location = rest;
            Opacity = 0.01;
        }

        motion = leaving = finishing = false;
        base.OnClosed(e);
    }
}
