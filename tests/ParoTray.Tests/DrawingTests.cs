using System;
using System.Drawing;
using NUnit.Framework;
using ParoTray.UI;

namespace ParoTray.Tests;

public sealed class DrawingTests
{
    [Test]
    public void CardStaysOnScreenAndClearOfTheIcon()
    {
        foreach (var icon in new[] { new Rectangle(-1920, 1050, 20, 20), new Rectangle(-25, 0, 20, 20) })
        {
            var area = new Rectangle(-1920, 0, 1920, 1040);
            var size = new Size(292, 144);
            var bounds = new Rectangle(HoverCard.Place(area, icon, size, 9), size);
            Assert.That(area.Contains(bounds) && !icon.IntersectsWith(bounds));
        }
    }

    [Test]
    public void MenuTransitionsAreMonotonic()
    {
        Assert.That(TrayMenu.Entrance(0) == 0 && TrayMenu.Entrance(1) == 1);
        Assert.That(Math.Abs(TrayMenu.Entrance(0.125) - 0.5) < 0.00001);
        Assert.That(TrayMenu.Fade(0) == 1 && TrayMenu.Fade(1) == 0);
        Assert.That(TrayMenu.Fade(0.5) == 0.5 && TrayMenu.Fade(0.95) < 0.01);
        for (int i = 1; i <= 100; i++)
        {
            Assert.That(TrayMenu.Entrance(i / 100.0) > TrayMenu.Entrance((i - 1) / 100.0));
            Assert.That(TrayMenu.Fade(i / 100.0) < TrayMenu.Fade((i - 1) / 100.0));
        }
    }

    [Test]
    public void IconsRenderAtCommonTaskbarSizes()
    {
        foreach (int size in new int[] { 16, 20, 24, 32, 48 })
        {
            foreach (bool light in new bool[] { false, true })
            {
                foreach (bool nums in new bool[] { false, true })
                {
                    foreach (int n in new int[] { -1, 0, 1, 10, 20, 21, 80, 100 })
                    {
                        for (int mode = 0; mode < 3; mode++)
                        {
                            using (Bitmap b = Badge.Paint(size, n, mode == 1, mode == 2, light, nums))
                            using (Icon i = Badge.IconFrom(b))
                            {
                                Assert.That(i.Width == size && i.Height == size && b.GetPixel(0, 0).A < 20);
                            }
                        }
                    }
                }
            }
        }
    }
}
