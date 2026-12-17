using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ParoTray.UI;

internal static class PopupSurface
{
    internal static GraphicsPath Rounded(float x, float y, float w, float h, float radius)
    {
        GraphicsPath p = new();
        float d = radius * 2;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int State;
        public int Flags;
        public uint Tint;
        public int Animation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Attribute
    {
        public int Id;
        public IntPtr Data;
        public int Size;
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref Attribute data);

    internal static bool ApplyGlass(IntPtr window)
    {
        bool enabled = TransparencyEnabled();
        // WCA_ACCENT_POLICY works on non-activating popups. The standard transient
        // backdrop reverts to a solid inactive surface on these windows.
        const int WcaAccentPolicy = 19;
        const int AcrylicBlurBehind = 4;
        AccentPolicy policy = new()
        {
            State = enabled ? AcrylicBlurBehind : 0,
            Flags = 2,
            Tint = 0xC43B3630, // AABBGGRR
        };
        int size = Marshal.SizeOf(policy);
        Attribute data = new()
        {
            Id = WcaAccentPolicy,
            Size = size,
            Data = Marshal.AllocHGlobal(size),
        };
        try
        {
            Marshal.StructureToPtr(policy, data.Data, false);
            return SetWindowCompositionAttribute(window, ref data) && enabled;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(data.Data);
        }
    }

    private static bool TransparencyEnabled()
    {
        if (SystemInformation.HighContrast || SystemInformation.TerminalServerSession)
        {
            return false;
        }

        try
        {
            const string key =
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            return object.Equals(Registry.GetValue(key, "EnableTransparency", 1), 1);
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (System.Security.SecurityException)
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short Bits;
        public int Compression;
        public int ImageSize;
        public int XPels;
        public int YPels;
        public int Colors;
        public int Important;
    }

    [DllImport("gdi32.dll")]
    private static extern int SetDIBitsToDevice(
        IntPtr dc,
        int x,
        int y,
        int width,
        int height,
        int sourceX,
        int sourceY,
        int start,
        int count,
        IntPtr pixels,
        ref BitmapInfo info,
        int usage
    );

    internal static void Present(Graphics target, Bitmap frame)
    {
        BitmapInfo info = new()
        {
            Size = Marshal.SizeOf(typeof(BitmapInfo)),
            Width = frame.Width,
            Height = -frame.Height,
            Planes = 1,
            Bits = 32,
        };
        Rectangle rect = new(0, 0, frame.Width, frame.Height);
        BitmapData data = frame.LockBits(rect, ImageLockMode.ReadOnly, frame.PixelFormat);
        try
        {
            IntPtr dc = target.GetHdc();
            try
            {
                SetDIBitsToDevice(
                    dc,
                    0,
                    0,
                    rect.Width,
                    rect.Height,
                    0,
                    0,
                    0,
                    rect.Height,
                    data.Scan0,
                    ref info,
                    0
                );
            }
            finally
            {
                target.ReleaseHdc(dc);
            }
        }
        finally
        {
            frame.UnlockBits(data);
        }
    }
}
