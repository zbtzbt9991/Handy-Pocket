using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Media.Imaging;

internal static class Snip
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point screenPoint, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

    // Called explicitly from the application's STA thread, after hiding its window.
    public static BitmapSource Capture()
    {
        Rectangle desktop = SystemInformation.VirtualScreen;
        if (desktop.Width <= 0 || desktop.Height <= 0) return null;
        using (var pixels = new Bitmap(desktop.Width, desktop.Height, PixelFormat.Format32bppRgb))
        {
            try { DwmFlush(); } catch (DllNotFoundException) { }
            using (Graphics g = Graphics.FromImage(pixels))
                g.CopyFromScreen(desktop.Location, Point.Empty, desktop.Size, CopyPixelOperation.SourceCopy);

            Rectangle crop;
            using (var picker = new Overlay(desktop, pixels))
            {
                if (picker.ShowDialog() != DialogResult.OK) return null;
                crop = picker.Selection;
            }
            return CopyRegion(pixels, crop);
        }
    }

    // Copy before releasing the screen bitmap. Its unused alpha byte is not opacity.
    private static BitmapSource CopyRegion(Bitmap pixels, Rectangle crop)
    {
        var data = pixels.LockBits(crop, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try
        {
            int bytes = checked((crop.Height - 1) * data.Stride + crop.Width * 4);
            var result = new WriteableBitmap(crop.Width, crop.Height, 96, 96,
                System.Windows.Media.PixelFormats.Bgr32, null);
            result.WritePixels(new System.Windows.Int32Rect(0, 0, crop.Width, crop.Height),
                data.Scan0, bytes, data.Stride);
            result.Freeze();
            return result;
        }
        finally { pixels.UnlockBits(data); }
    }

    private sealed class Overlay : Form
    {
        private static readonly Color Blue = Color.FromArgb(49, 101, 239);
        private readonly Rectangle desktop;
        private readonly Bitmap pixels;
        private Point start, pointer;
        private Rectangle monitor;
        private float scale = 1f;
        private bool dragging, whole;
        internal Rectangle Selection { get; private set; }

        internal Overlay(Rectangle bounds, Bitmap image)
        {
            desktop = bounds;
            pixels = image;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            MaximumSize = desktop.Size;
            Bounds = desktop;
            Cursor = Cursors.Cross;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.StandardClick |
                ControlStyles.StandardDoubleClick, true);
            Point p = Control.MousePosition;
            UpdateMonitor(new Point(p.X - desktop.X, p.Y - desktop.Y));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = desktop;
            Activate();
        }

        private void UpdateMonitor(Point p)
        {
            pointer = p;
            if (monitor.Contains(p)) return;
            Point global = new Point(p.X + desktop.X, p.Y + desktop.Y);
            monitor = Screen.FromPoint(global).Bounds;
            monitor.Offset(-desktop.Left, -desktop.Top);
            try
            {
                uint dx, dy;
                if (GetDpiForMonitor(MonitorFromPoint(global, 2), 0, out dx, out dy) == 0 && dx > 0)
                    scale = dx / 96f;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        private static Rectangle Box(Point a, Point b, Rectangle limits)
        {
            // Include both endpoints so the last row/column is selectable.
            return Rectangle.Intersect(limits, Rectangle.FromLTRB(
                Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
                Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            UpdateMonitor(e.Location);
            dragging = true;
            whole = e.Clicks >= 2;
            start = e.Location;
            this.Capture = true;
            Selection = whole ? Rectangle.Intersect(ClientRectangle, monitor) : Rectangle.Empty;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Rectangle previous = monitor;
            UpdateMonitor(e.Location);
            if (dragging && !whole)
            {
                Selection = Box(start, pointer, ClientRectangle);
                Invalidate();
            }
            else if (previous != monitor) Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
            if (!dragging || e.Button != MouseButtons.Left) return;
            dragging = false;
            this.Capture = false;
            if (!whole) Selection = Box(start, e.Location, ClientRectangle);
            if (Selection.Width > 0 && Selection.Height > 0 && (whole || start != e.Location))
                DialogResult = DialogResult.OK;
            else
            {
                Selection = Rectangle.Empty;
                Invalidate();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.KeyCode) != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
            DialogResult = DialogResult.Cancel;
            return true;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            if (Visible && DialogResult == DialogResult.None) DialogResult = DialogResult.Cancel;
            base.OnDeactivate(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = Selection;
            g.DrawImageUnscaled(pixels, 0, 0);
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
            DrawHint(g, r);
        }

        private void DrawHint(Graphics g, Rectangle r)
        {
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
