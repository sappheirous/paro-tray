using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using NUnit.Framework;
using ParoTray.UI;

namespace ParoTray.Tests;

[SetUpFixture]
public sealed class WindowsFormsSetup
{
    [OneTimeSetUp]
    public void Initialize()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
    }
}

internal static class Desktop
{
    private static void Invoke(TrayMenu menu, string method, object argument)
    {
        typeof(TrayMenu)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(menu, new[] { argument });
    }

    internal static void Press(this TrayMenu menu, Keys key) => Invoke(menu, "ProcessDialogKey", key);

    internal static void ClickRow(this TrayMenu menu, ToolStripItem item)
    {
        var bounds = item.Bounds;
        var args = new MouseEventArgs(
            MouseButtons.Left,
            1,
            bounds.Left + bounds.Width / 2,
            bounds.Top + bounds.Height / 2,
            0
        );
        Invoke(menu, "OnMouseMove", args);
        Invoke(menu, "OnMouseDown", args);
        Invoke(menu, "OnMouseUp", args);
    }

    internal static void WaitFor(Func<bool> ready)
    {
        Stopwatch wait = Stopwatch.StartNew();
        while (!ready() && wait.ElapsedMilliseconds < 3500)
        {
            Application.DoEvents();
            Thread.Sleep(2);
        }

        Assert.That(ready());
    }
}
