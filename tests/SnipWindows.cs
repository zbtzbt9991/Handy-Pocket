#if !OVERLAY_TEST
#error Build only with /define:OVERLAY_TEST (invisible, non-activating overlays).
#endif
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

// C# 5. Compile together with Snip.cs. Does not invoke Snip.Capture,
// read screen pixels, move the cursor, inject events or send Windows messages.
internal static class SnipWindows
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static Rectangle Left = new Rectangle(24, 40, 392, 280);
    private static Rectangle Right = new Rectangle(416, 12, 384, 316);

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static Exception Cause(Exception ex)
    {
        while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
        return ex;
    }

    // Mouse coordinates belong to the originating HWND, including during a
    // captured drag outside that HWND. Neither PointToClient nor cursor state
    // is needed for this synthetic layout.
    private static void Mouse(Form origin, string method, MouseButtons button, int clicks, int screenX, int screenY)
    {
        var args = new MouseEventArgs(button, clicks, screenX - origin.Left, screenY - origin.Top, 0);
        var target = origin.GetType().GetMethod(method, Instance, null, new[] { typeof(MouseEventArgs) }, null);
        Check(target != null, "Missing " + method);
        target.Invoke(origin, new object[] { args });
    }

    private static void Escape(Form form)
    {
        MethodInfo target = form.GetType().GetMethod("ProcessCmdKey", Instance, null,
            new[] { typeof(Message).MakeByRefType(), typeof(Keys) }, null);
        Check(target != null, "Missing ProcessCmdKey");
        Message msg = Message.Create(form.Handle, 0x0100, (IntPtr)(int)Keys.Escape, IntPtr.Zero);
        bool consumed = (bool)target.Invoke(form, new object[] { msg, Keys.Escape });
        Check(consumed, "Escape did not consume the key");
    }

    private static void Drag(Form form, int x, int y, int endX, int endY)
    {
        Mouse(form, "OnMouseDown", MouseButtons.Left, 1, x, y);
        Mouse(form, "OnMouseMove", MouseButtons.Left, 0, (x + endX) / 2, (y + endY) / 2);
        Mouse(form, "OnMouseMove", MouseButtons.Left, 0, endX, endY);
        Mouse(form, "OnMouseUp", MouseButtons.Left, 1, endX, endY);
    }

    // Encode the absolute desktop coordinate and a 1 px checkerboard. Any
    // unwanted geometry scaling, filtering or missing seam column is detectable.
    private static Color Grid(int x, int y)
    {
        return Color.FromArgb(x & 255, y & 255, (((x + y) & 1) << 7) | ((x >> 8) << 2) | (y >> 8));
    }

    private static int CheckPaint(Form overlay, Rectangle screen, int dpi)
    {
        Type type = overlay.GetType();
        Bitmap frame = (Bitmap)type.GetField("pixels", Instance).GetValue(overlay);
        type.GetField("scale", Instance).SetValue(overlay, dpi / 96f);
        frame.SetResolution(96, 96);
        for (int y = 0; y < frame.Height; ++y)
        for (int x = 0; x < frame.Width; ++x)
            frame.SetPixel(x, y, Grid(x + screen.Left, y + screen.Top));

        using (var output = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppRgb))
        {
            output.SetResolution(dpi, dpi);
            using (var g = Graphics.FromImage(output))
            using (var paint = new PaintEventArgs(g, overlay.ClientRectangle))
            {
                MethodInfo draw = type.GetMethod("OnPaint", Instance, null, new[] { typeof(PaintEventArgs) }, null);
                draw.Invoke(overlay, new object[] { paint });
            }
            // A contiguous strip through both screens, including the seam at
            // 415/416. Stay clear of border dots and the bottom-right size hint.
            var area = Rectangle.Intersect(screen, Rectangle.FromLTRB(100, 88, 751, 209));
            for (int y = area.Top; y < area.Bottom; ++y)
            for (int x = area.Left; x < area.Right; ++x)
            {
                Color actual = output.GetPixel(x - screen.Left, y - screen.Top);
                if (actual.ToArgb() != Grid(x, y).ToArgb())
                    throw new Exception("Misaligned paint at " + x + "," + y + " (" + dpi + " dpi): " + actual);
            }
            int outside = screen == Left ? Left.Left + 18 : Right.Right - 10;
            Check(output.GetPixel(outside - screen.Left, 128 - screen.Top).ToArgb() != Grid(outside, 128).ToArgb(),
                "Missing outside dimming at " + dpi + " dpi");
            return area.Width * area.Height;
        }
    }

    private static void RunPicker(Rectangle expected, Action<Form, Form> gesture)
    {
        Type type = typeof(Snip).GetNestedType("Picker", BindingFlags.NonPublic | BindingFlags.Public);
        Check(type != null, "Missing Snip.Picker");
        ConstructorInfo ctor = type.GetConstructor(Instance, null, new[] { typeof(Rectangle[]), typeof(Bitmap[]) }, null);
        FieldInfo field = type.GetField("windows", Instance);
        MethodInfo pick = type.GetMethod("Pick", Instance, null, Type.EmptyTypes, null);
        Check(ctor != null && field != null && pick != null, "Picker constructor, windows or Pick unavailable");
        using (var a = new Bitmap(Left.Width, Left.Height, PixelFormat.Format32bppRgb))
        using (var b = new Bitmap(Right.Width, Right.Height, PixelFormat.Format32bppRgb))
        using (var timer = new Timer { Interval = 35 })
        {
            using (var g = Graphics.FromImage(a)) g.Clear(Color.Navy);
            using (var g = Graphics.FromImage(b)) g.Clear(Color.OrangeRed);
            object picker = ctor.Invoke(new object[] { new[] { Left, Right }, new[] { a, b } });
            bool driven = false;
            Exception failure = null;
            Stopwatch elapsed = Stopwatch.StartNew();
            timer.Tick += delegate {
                try
                {
                    Check(elapsed.ElapsedMilliseconds < 3500, driven ? "Pick failed to exit" : "Windows failed to initialize");
                    if (driven) return;
                    var windows = field.GetValue(picker) as Form[];
                    if (windows == null || windows.Length < 2 || windows[0] == null || windows[1] == null ||
                        !windows[0].IsHandleCreated || !windows[1].IsHandleCreated) return;
                    Check(windows.Length == 2, "Expected exactly two overlays");
                    Form left = windows[0], right = windows[1];
                    Check(left.Opacity == 0 && right.Opacity == 0, "Expected hidden OVERLAY_TEST windows");
                    Check(left.Bounds == Left && right.Bounds == Right, "Unexpected bounds " + left.Bounds + ", " + right.Bounds);
                    driven = true;
                    gesture(left, right);
                }
                catch (Exception e)
                {
                    failure = Cause(e);
                    timer.Stop();
                    Application.ExitThread();
                }
            };
            try
            {
                timer.Start();
                Rectangle result = (Rectangle)pick.Invoke(picker, null);
                if (failure != null) throw failure;
                Check(driven, "Picker exited before its test gesture");
                Check(result == expected, "Expected " + expected + ", received " + result);
            }
            finally
            {
                timer.Stop();
                var disposable = picker as IDisposable;
                if (disposable != null) disposable.Dispose();
            }
        }
    }

    private static void Case(string name, Rectangle expected, Action<Form, Form> gesture)
    {
        Exception error = null;
        var thread = new Thread(new ThreadStart(delegate {
            try
            {
                IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
                Check(old != IntPtr.Zero, "Cannot enter per-monitor V2 context, error " + Marshal.GetLastWin32Error());
                try
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, true);
                    RunPicker(expected, gesture);
                }
                finally { SetThreadDpiAwarenessContext(old); }
            }
            catch (Exception ex) { error = Cause(ex); }
        }));
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Check(thread.Join(7000), name + " timed out on STA");
        if (error != null) throw new Exception(name, error);
        Console.WriteLine("PASS " + name);
    }

    public static int Run()
    {
        try
        {
            // Inclusive pixel endpoints, with the virtual origin offset from (0,0).
            var cross = Rectangle.FromLTRB(341, 130, 671, 246);
            Case("cross-seam", cross, (l, r) => Drag(l, 341, 130, 670, 245));
            Case("reverse across seam", cross, (l, r) => Drag(r, 670, 245, 341, 130));
            Case("paint 96 dpi sources at 144/192 dpi across seam", Rectangle.FromLTRB(80, 65, 771, 301), (l, r) => {
                Mouse(l, "OnMouseDown", MouseButtons.Left, 1, 80, 65);
                Mouse(l, "OnMouseMove", MouseButtons.Left, 0, 770, 300);
                int count = CheckPaint(l, Left, 144) + CheckPaint(r, Right, 192);
                Check(count == 651 * 121, "Incomplete synthetic grid");
                Mouse(l, "OnMouseUp", MouseButtons.Left, 1, 770, 300);
            });
            Case("double click second", Right, (l, r) => {
                Mouse(r, "OnMouseDown", MouseButtons.Left, 1, 510, 124);
                Mouse(r, "OnMouseUp", MouseButtons.Left, 1, 510, 124);
                Mouse(r, "OnMouseDown", MouseButtons.Left, 2, 510, 124);
                Mouse(r, "OnMouseUp", MouseButtons.Left, 2, 510, 124);
            });
            Case("right-click cancel", Rectangle.Empty, (l, r) =>
                Mouse(r, "OnMouseUp", MouseButtons.Right, 1, 501, 117));
            Case("Escape during drag", Rectangle.Empty, (l, r) => {
                Mouse(l, "OnMouseDown", MouseButtons.Left, 1, 85, 150);
                Mouse(l, "OnMouseMove", MouseButtons.Left, 0, 470, 123);
                Escape(l);
            });
            Rectangle oldLeft = Left, oldRight = Right;
            try
            {
                Left = new Rectangle(-3840, -500, 3840, 2160);
                Right = new Rectangle(0, 0, 1920, 1080);
                Case("4K left of a 1080p primary", Left, (l, r) => {
                    Mouse(l, "OnMouseDown", MouseButtons.Left, 2, -500, 124);
                    Mouse(l, "OnMouseUp", MouseButtons.Left, 2, -500, 124);
                });
            }
            finally { Left = oldLeft; Right = oldRight; }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
