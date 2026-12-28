using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using PixelFormats = System.Windows.Media.PixelFormats;

// Only calls the geometry and composition functions. No screen, window,
// clipboard, disk image, or user data is sampled to generate expected pixels.
internal static class SnipPixels
{
    private static int boxes, crops, pixels, gaps;

    private static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("SnipPixels: " + label);
    }

    private static Rectangle CheckBox(Rectangle limits, Point a, Point b, Rectangle expected)
    {
        Rectangle actual = Snip.Box(a, b, limits);
        ++boxes;
        Require(actual == expected, String.Format("Box {0} -> {1} in {2}: {3}, expected {4}",
            a, b, limits, actual, expected));
        return actual;
    }

    // BGRX. Vary all three channels by monitor and source position. The high
    // byte is deliberately meaningless and is never interpreted as alpha.
    private static int Pattern(int n, int x, int y)
    {
        int r = 1 + (31 * n + 17 * x + y * 3) % 253;
        int g = 1 + (49 * n +  7 * x + y * 5) % 251;
        int b = 1 + (73 * n + 13 * x + y * 9) % 241;
        return (r << 16) | (g << 8) | b;
    }

    private static Bitmap Frame(int index, Rectangle bounds)
    {
        var frame = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
        // Metadata must not affect a crop expressed in physical pixels.
        float dpi = new float[] { 96, 144, 120, 192 }[index % 4];
        frame.SetResolution(dpi, dpi);
        var data = frame.LockBits(new Rectangle(Point.Empty, frame.Size),
            ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try
        {
            int[] row = new int[bounds.Width];
            for (int y = 0; y < bounds.Height; ++y)
            {
                for (int x = 0; x < row.Length; ++x)
                    row[x] = Pattern(index, x, y) | (((x + y) % 256) << 24);
                Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, y * data.Stride), row.Length);
            }
        }
        finally { frame.UnlockBits(data); }
        return frame;
    }

    private static void Compare(string name, Rectangle[] screens, Rectangle selection, BitmapSource actual)
    {
        ++crops;
        Require(actual != null && actual.IsFrozen, name + " must return a frozen bitmap");
        Require(actual.Format == PixelFormats.Bgr32, name + " pixel format: " + actual.Format);
        Require(actual.PixelWidth == selection.Width && actual.PixelHeight == selection.Height,
            name + " wrong crop size " + selection);
        var buf = new int[selection.Width * selection.Height];
        actual.CopyPixels(buf, selection.Width * 4, 0);
        int p = 0;
        // SnipPixels oracle: look up the single source for each global pixel.
        // No rectangle intersections, blits or lock-stride calculations here.
        for (int gy = selection.Top; gy < selection.Bottom; ++gy)
        for (int gx = selection.Left; gx < selection.Right; ++gx)
        {
            int expected = 0;
            for (int n = 0; n < screens.Length; ++n)
            {
                Rectangle s = screens[n];
                if (!s.Contains(gx, gy)) continue;
                expected = Pattern(n, gx - s.Left, gy - s.Top);
                break;
            }
            int rgb = buf[p++] & 0xFFFFFF;
            if (rgb != expected)
                throw new InvalidOperationException(String.Format(
                    "{0}, crop {1}, global ({2},{3}): RGB {4:X6}, expected {5:X6}",
                    name, selection, gx, gy, rgb, expected));
            ++pixels;
            if (expected == 0) ++gaps;
        }
    }

    private static void Layout(string name, Rectangle[] screens, params Rectangle[] selections)
    {
        var frames = new Bitmap[screens.Length];
        var outputs = new BitmapSource[selections.Length];
        Rectangle limits = screens[0];
        foreach (var screen in screens) limits = Rectangle.Union(limits, screen);
        try
        {
            for (int i = 0; i < frames.Length; ++i) frames[i] = Frame(i, screens[i]);
            for (int i = 0; i < selections.Length; ++i)
            {
                Rectangle r = selections[i];
                Require(limits.Contains(r), name + " invalid fixture " + r);
                var br = new Point(r.Right - 1, r.Bottom - 1);
                var tr = new Point(br.X, r.Top);
                var bl = new Point(r.Left, br.Y);
                CheckBox(limits, r.Location, br, r);
                CheckBox(limits, br, r.Location, r);
                CheckBox(limits, bl, tr, r);
                Rectangle crop = CheckBox(limits, tr, bl, r);
                outputs[i] = Snip.Compose(screens, frames, crop);
            }
        }
        finally
        {
            foreach (var f in frames) if (f != null) f.Dispose();
        }
        // Prove that output remains readable after all source buffers are freed.
        for (int i = 0; i < selections.Length; ++i)
            Compare(name, screens, selections[i], outputs[i]);
    }

    public static void Run()
    {
        boxes = crops = pixels = gaps = 0;
        var clip = new Rectangle(-23, -17, 50, 40);
        CheckBox(clip, new Point(45, 40), new Point(-40, -32), clip);
        CheckBox(clip, new Point(-34, 2), new Point(-7, 34), new Rectangle(-23, 2, 17, 21));
        CheckBox(clip, new Point(60, -45), new Point(25, -13), new Rectangle(25, -17, 2, 5));
        CheckBox(clip, new Point(26, 22), new Point(27, 23), new Rectangle(26, 22, 1, 1));
        CheckBox(clip, new Point(-23, -17), new Point(-23, -17), new Rectangle(-23, -17, 1, 1));
        Layout("positive offset, interior and last pixel",
            new[] { new Rectangle(601, 308, 31, 23) },
            new Rectangle(601, 308, 31, 23), new Rectangle(607, 317, 11, 7),
            new Rectangle(631, 330, 1, 1), new Rectangle(631, 308, 1, 23),
            new Rectangle(601, 330, 31, 1));
        Layout("left of primary, reversed monitor enumeration",
            new[] { new Rectangle(0, 0, 17, 12), new Rectangle(-13, -4, 13, 18) },
            new Rectangle(-13, -4, 30, 18), new Rectangle(-1, 4, 2, 1),
            new Rectangle(-9, 2, 15, 8), new Rectangle(-4, -3, 4, 5),
            new Rectangle(0, 0, 17, 12), new Rectangle(2, -3, 6, 2));
        Layout("portrait monitor above, gap below, right offset",
            new[] { new Rectangle(-4, -23, 11, 23), new Rectangle(12, 3, 9, 11),
                    new Rectangle(0, 0, 12, 7), new Rectangle(-2, 10, 14, 8) },
            new Rectangle(-4, -23, 25, 41), new Rectangle(0, -1, 6, 2),
            new Rectangle(-2, -11, 18, 23), new Rectangle(3, 6, 8, 5),
            new Rectangle(0, 7, 12, 3), new Rectangle(12, 3, 1, 11));
        Layout("negative origin, four quadrants at the seam",
            new[] { new Rectangle(-8, -9, 8, 9), new Rectangle(0, 0, 13, 6),
                    new Rectangle(0, -9, 13, 9), new Rectangle(-8, 0, 8, 6) },
            new Rectangle(-1, -1, 2, 2), new Rectangle(-7, -8, 19, 13),
            new Rectangle(-8, -9, 21, 15), new Rectangle(0, -9, 1, 15));
        Layout("actual physical sizes, mixed DPI and tall secondary",
            new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(-1080, -440, 1080, 1920),
                    new Rectangle(1920, -360, 2560, 1440) },
            new Rectangle(-10, 21, 1951, 35), new Rectangle(-1, 1078, 3, 15),
            new Rectangle(1919, -2, 4, 5), new Rectangle(4469, 1072, 11, 8),
            new Rectangle(-1080, -440, 1, 1920), new Rectangle(-1, 1079, 4481, 1));
        Layout("4K left of 1080p, double-click and span full width",
            new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(-3840, -500, 3840, 2160) },
            new Rectangle(-3840, -500, 3840, 2160), new Rectangle(0, 0, 1920, 1080),
            new Rectangle(-3840, 0, 5760, 1080));
        Console.WriteLine("PASS SnipPixels: {0} boxes, {1} frozen crops, {2} pixels ({3} gap pixels).",
            boxes, crops, pixels, gaps);
    }

}
