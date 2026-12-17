using System;
using System.Threading;
using System.Windows.Forms;

namespace ParoTray;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var instance = new Mutex(false, @"Local\LamzuParoTray_37b0_v1", out bool firstInstance);
        if (!firstInstance)
        {
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var tray = new Tray();
        Application.Run(tray);
    }
}
