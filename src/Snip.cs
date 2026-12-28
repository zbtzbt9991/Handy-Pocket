using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Media.Imaging;

internal static class Snip
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    private delegate bool MonitorProc(IntPtr monitor, IntPtr dc, ref Rect rect, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(
        IntPtr dc, IntPtr clip, MonitorProc callback, IntPtr state);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point position);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(
        IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point origin);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();

    // Keep the WPF panel's DPI mode untouched. Enumerate, capture, create HWNDs
    // and process pointer input in one per-monitor-aware thread per invocation.
    public static Task<BitmapSource> CaptureAsync()
    {
        var completion = new TaskCompletionSource<BitmapSource>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new Thread(() => {
            try { completion.SetResult(Capture()); }
            catch (Exception ex) { completion.SetException(ex); }
        });
        worker.IsBackground = true;
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completion.Task;
    }

    private static IntPtr EnterPixelMode()
    {
        try
        {
            IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4)); // PMv2
            if (old == IntPtr.Zero) old = SetThreadDpiAwarenessContext(new IntPtr(-3)); // Windows 10 1607
            if (old != IntPtr.Zero) return old;
        }
        catch (EntryPointNotFoundException) { }
        throw new InvalidOperationException("系统无法启用逐屏缩放，请检查 Windows 版本及兼容性设置");
    }

    private static Rectangle[] Displays()
    {
        var displays = new List<Rectangle>();
        MonitorProc collect = delegate(IntPtr monitor, IntPtr dc, ref Rect r, IntPtr state) {
            Rectangle bounds = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            if (bounds.Width > 0 && bounds.Height > 0 && !displays.Contains(bounds))
                displays.Add(bounds);
            return true;
        };
        if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, collect, IntPtr.Zero) || displays.Count == 0)
            throw new InvalidOperationException("未能读取显示器，请检查连接后重试");
        return displays.ToArray();
    }

    // In-memory display geometry only. The help window can copy it on request.
    internal static volatile string LastDisplays;
    private static string Describe(Rectangle[] screens, Overlay[] windows)
    {
        var lines = new List<string>();
        for (int i = 0; i < screens.Length; ++i)
        {
            Rectangle r = screens[i];
            uint dpi = windows == null || windows[i] == null ? 0 : windows[i].Dpi;
            string zoom = dpi == 0 ? "" : " · " + Math.Round(dpi * 100.0 / 96) + "%";
            lines.Add((r.Location == Point.Empty ? "主屏" : "副屏") + "  " + r.Width + " × " +
                r.Height + zoom + " · (" + r.X + ", " + r.Y + ")");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static BitmapSource Capture()
    {
        LastDisplays = null;
        IntPtr previous = EnterPixelMode();
        try
        {
            Rectangle[] screens = Displays();
            LastDisplays = Describe(screens, null);
            var frames = new Bitmap[screens.Length];
            try
            {
                // Finish collecting every frame before showing the first overlay.
                DwmFlush();
                for (int i = 0; i < screens.Length; ++i)
                {
                    Rectangle s = screens[i];
                    frames[i] = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppRgb);
                    using (Graphics g = Graphics.FromImage(frames[i]))
                        g.CopyFromScreen(s.Location, Point.Empty, s.Size, CopyPixelOperation.SourceCopy);
                }
                Rectangle crop = new Picker(screens, frames).Pick();
                return crop.IsEmpty ? null : Compose(screens, frames, crop);
            }
            finally { foreach (Bitmap frame in frames) if (frame != null) frame.Dispose(); }
        }
        finally { SetThreadDpiAwarenessContext(previous); }
    }

    // All rectangles use signed desktop pixel coordinates. Include the last pixel.
    internal static Rectangle Box(Point a, Point b, Rectangle limits)
    {
        return Rectangle.Intersect(limits, Rectangle.FromLTRB(
            Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
            Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1));
    }

    internal static BitmapSource Compose(Rectangle[] screens, Bitmap[] frames, Rectangle selection)
    {
        if ((long)selection.Width * selection.Height > 45000000)
            throw new InvalidOperationException("截图区域过大，请缩小选区");
        // Allocate only the requested crop. Gaps outside real monitors stay black.
        var image = new WriteableBitmap(selection.Width, selection.Height, 96, 96,
            System.Windows.Media.PixelFormats.Bgr32, null);
        for (int i = 0; i < screens.Length; ++i)
        {
            Rectangle area = Rectangle.Intersect(screens[i], selection);
            if (area.Width <= 0 || area.Height <= 0) continue;
            var target = new System.Windows.Int32Rect(area.Left - selection.Left,
                area.Top - selection.Top, area.Width, area.Height);
            area.Offset(-screens[i].X, -screens[i].Y);
            var data = frames[i].LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                int bytes = checked((area.Height - 1) * data.Stride + area.Width * 4);
                image.WritePixels(target, data.Scan0, bytes, data.Stride);
            }
            finally { frames[i].UnlockBits(data); }
        }
        image.Freeze();
        return image;
    }

    private sealed class Picker
    {
        private readonly Rectangle[] screens;
        private readonly Bitmap[] frames;
        private readonly Overlay[] windows;
        private readonly Rectangle limits;
        private ApplicationContext loop;
        private Exception failure;
        private bool ready, done, dragging, whole;
        internal Point Start, Pointer;
        internal Rectangle Selection;

        internal Picker(Rectangle[] screens, Bitmap[] frames)
        {
            this.screens = screens;
            this.frames = frames;
            windows = new Overlay[screens.Length];
            limits = screens[0];
            foreach (Rectangle s in screens) limits = Rectangle.Union(limits, s);
        }

        internal Rectangle Pick()
        {
            using (loop = new ApplicationContext())
            {
                ThreadExceptionEventHandler fail = (sender, args) => Finish(false, args.Exception);
                Application.ThreadException += fail;
                try
                {
                    GetCursorPos(out Pointer);
                    int focus = Array.FindIndex(screens, s => s.Contains(Pointer));
                    if (focus < 0) { focus = 0; Pointer = screens[0].Location; }
                    for (int i = 0; i < screens.Length; ++i)
                        windows[i] = new Overlay(this, screens[i], frames[i], i == focus);
                    for (int i = 0; i < windows.Length; ++i)
                        if (i != focus) windows[i].Display();
                    windows[focus].Display();
#if !OVERLAY_TEST
                    windows[focus].Activate();
#endif
                    ready = true;
                    if (!done) Application.Run(loop);
                }
                finally
                {
                    ready = false;
                    Application.ThreadException -= fail;
                    LastDisplays = Describe(screens, windows);
                    foreach (Overlay w in windows) if (w != null) w.Dispose();
                }
            }
            if (failure != null) throw failure;
            return done ? Selection : Rectangle.Empty;
        }

        internal void Finish(bool accept, Exception error = null)
        {
            if (done) return;
            done = true;
            failure = error;
            if (!accept) Selection = Rectangle.Empty;
            if (ready) loop.ExitThread();
        }

        internal void Interrupted(bool displayChanged)
        {
            if (!ready || done) return;
            Finish(false, displayChanged ?
                new InvalidOperationException("显示设置已变化，请重新截图") : null);
        }

        private void Refresh()
        {
            foreach (Overlay w in windows) w.Invalidate();
        }

        internal void Down(Point p, Rectangle screen, bool doubleClick)
        {
            Start = Pointer = p;
            dragging = true;
            whole = doubleClick;
            Selection = whole ? screen : Rectangle.Empty;
            Refresh();
        }

        internal void Move(Point p)
        {
            Point old = Pointer;
            Pointer = p;
            if (dragging && !whole) Selection = Box(Start, p, limits);
            if (dragging || !Array.Exists(screens, s => s.Contains(p) && s.Contains(old))) Refresh();
        }

        internal void Up(Point p)
        {
            if (!dragging) return;
            dragging = false;
            Pointer = p;
            if (!whole) Selection = Box(Start, p, limits);
            if ((whole || Start != p) && Selection.Width > 0 && Selection.Height > 0)
                Finish(true);
            else
            {
                Selection = Rectangle.Empty;
                Refresh();
            }
        }
    }

    private sealed class Overlay : Form
    {
        private static readonly Color Blue = Color.FromArgb(49, 101, 239);
        private readonly Picker picker;
        private readonly Rectangle screen;
        private readonly Bitmap pixels;
        private readonly bool focus;
        internal uint Dpi { get; private set; }
        private float scale = 1f;

        internal Overlay(Picker owner, Rectangle bounds, Bitmap image, bool focus)
        {
            picker = owner;
            screen = bounds;
            pixels = image;
            this.focus = focus;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
#if OVERLAY_TEST
            Opacity = 0;
#else
            TopMost = true;
#endif
            // Override the default track size, which may be based on a smaller display.
            MaximumSize = screen.Size;
            Bounds = screen;
            Cursor = Cursors.Cross;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.StandardClick |
                ControlStyles.StandardDoubleClick, true);
        }

        protected override bool ShowWithoutActivation
        {
            get {
#if OVERLAY_TEST
                return true;
#else
                return !focus;
#endif
            }
        }

        internal void Display()
        {
            // WinForms may constrain large forms or reposition them during handle creation.
            // Reassert native bounds and verify the mapping before accepting mouse input.
            AlignToPixels();
            Show();
            AlignToPixels();
            Point origin = Point.Empty;
            Rect r;
            if (!GetClientRect(Handle, out r) || !ClientToScreen(Handle, ref origin) ||
                origin != screen.Location || r.Right != screen.Width || r.Bottom != screen.Height)
                throw new InvalidOperationException("截图窗口与屏幕尺寸不一致，请检查显示设置");
            Dpi = GetDpiForWindow(Handle);
            if (Dpi > 0) scale = Dpi / 96f;
            Invalidate();
        }

        private void AlignToPixels()
        {
            const uint NoActivate = 0x10, NoZOrder = 0x04;
            if (!SetWindowPos(Handle, IntPtr.Zero, screen.Left, screen.Top, screen.Width,
                screen.Height, NoActivate | NoZOrder))
                throw new InvalidOperationException("无法定位截图窗口，请重新截图");
        }

        // Mouse capture keeps sending moves to the original window across a seam.
        private Point Global(MouseEventArgs e) { return new Point(screen.X + e.X, screen.Y + e.Y); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Capture = true;
            picker.Down(Global(e), screen, e.Clicks >= 2);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            picker.Move(Global(e));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) { picker.Finish(false); return; }
            if (e.Button != MouseButtons.Left) return;
            Capture = false;
            picker.Up(Global(e));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.KeyCode) != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
            picker.Finish(false);
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            picker.Finish(false);
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            const int ActivateApp = 0x1c, DisplayChange = 0x7e, DpiChanged = 0x02e0;
            // Changing the active overlay on this same thread must not cancel the crop.
            if (m.Msg == ActivateApp && m.WParam == IntPtr.Zero) picker.Interrupted(false);
            if (m.Msg == DisplayChange || m.Msg == DpiChanged) picker.Interrupted(true);
            base.WndProc(ref m);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = picker.Selection;
            if (!r.IsEmpty) r.Offset(-screen.X, -screen.Y);
            g.PageUnit = GraphicsUnit.Pixel;
            g.DrawImage(pixels, new Rectangle(Point.Empty, pixels.Size),
                0, 0, pixels.Width, pixels.Height, GraphicsUnit.Pixel);
            var state = g.Save();
            if (!r.IsEmpty) g.ExcludeClip(r);
            using (var mask = new SolidBrush(Color.FromArgb(127, 6, 14, 31)))
                g.FillRectangle(mask, ClientRectangle);
            g.Restore(state);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (!r.IsEmpty)
            {
                using (var edge = new Pen(Blue, 2 * scale))
                {
                    g.DrawRectangle(edge, r);
                    float radius = 3.5f * scale;
                    foreach (int x in new[] { r.Left, r.Right })
                    foreach (int y in new[] { r.Top, r.Bottom })
                    {
                        var dot = new RectangleF(x - radius, y - radius, 2 * radius, 2 * radius);
                        g.FillEllipse(Brushes.White, dot);
                        g.DrawEllipse(edge, dot);
                    }
                }
            }
            if (screen.Contains(picker.Pointer)) DrawHint(g, r);
        }

        private void DrawHint(Graphics g, Rectangle r)
        {
            Rectangle monitor = ClientRectangle;
            Point pointer = new Point(picker.Pointer.X - screen.X, picker.Pointer.Y - screen.Y);
            Point start = new Point(picker.Start.X - screen.X, picker.Start.Y - screen.Y);
            bool idle = r.IsEmpty;
            string text = idle ? "拖动框选    ·    双击截取此屏    ·    右键或 Esc 取消"
                : r.Width + " × " + r.Height + " px";
            using (var face = new Font("Microsoft YaHei UI", 14 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var panel = new SolidBrush(Color.FromArgb(237, 17, 26, 46)))
            using (var path = new GraphicsPath())
            using (var align = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                float w = g.MeasureString(text, face).Width + 27 * scale, h = 37 * scale;
                float gap = 14 * scale, d = 16 * scale;
                float x = idle ? monitor.Left + (monitor.Width - w) / 2 : pointer.X + gap;
                float y = idle ? monitor.Top + 30 * scale : pointer.Y + gap;
                if (!idle && pointer.X < start.X) x = pointer.X - gap - w;
                if (!idle && pointer.Y < start.Y) y = pointer.Y - gap - h;
                x = Math.Max(monitor.Left + gap, Math.Min(x, monitor.Right - gap - w));
                y = Math.Max(monitor.Top + gap, Math.Min(y, monitor.Bottom - gap - h));
                path.AddArc(x, y, d, d, 180, 90);
                path.AddArc(x + w - d, y, d, d, 270, 90);
                path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
                path.AddArc(x, y + h - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(panel, path);
                g.DrawString(text, face, Brushes.White, new RectangleF(x, y, w, h), align);
            }
        }
    }
}
