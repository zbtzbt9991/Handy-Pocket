using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

// A pin is independent of the picker, and owns no persistent state.
public sealed class FloatNote : Window
{
    const double Header = 38;
    static readonly Brush Blue = Ink(0x31, 0x65, 0xEF);
    static readonly Brush Muted = Ink(0x50, 0x60, 0x78);
    static readonly Brush Line = Ink(0xDA, 0xE1, 0xED);
    readonly BitmapSource original;
    readonly string plain;
    readonly TextBlock caption;
    readonly DispatcherTimer feedback;
    readonly TextBox body;
    readonly double startScale;

    static Brush Ink(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public FloatNote(string text, BitmapSource image, string title)
    {
        original = image;
        plain = text ?? "";
        Title = string.IsNullOrWhiteSpace(title) ? (image == null ? "文字贴条" : "图片贴条")
                                                 : title.Replace('\r', ' ').Replace('\n', ' ');
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 13;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.White;
        WindowChrome.SetWindowChrome(this, new WindowChrome {
            CaptionHeight = 0, ResizeBorderThickness = new Thickness(5),
            CornerRadius = new CornerRadius(10), GlassFrameThickness = new Thickness(0),
            UseAeroCaptionButtons = false
        });
        MinWidth = 200;
        MinHeight = 110;
        var area = SystemParameters.WorkArea;
        BoundSize(area);
        var root = new DockPanel();
        Content = new Border {
            Background = Brushes.White, BorderBrush = Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Child = root
        };
        var top = new DockPanel { Background = Brushes.White, Height = Header, LastChildFill = true };
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        var actions = new StackPanel { Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) };
        DockPanel.SetDock(actions, Dock.Right);
        top.Children.Add(actions);
        var copy = Tool(image == null ? "复制全文" : "复制原图",
            "M9,7 H18 Q20,7 20,9 V19 Q20,21 18,21 H9 Q7,21 7,19 V9 Q7,7 9,7 Z M4,16 V5 Q4,3 6,3 H15");
        copy.Click += delegate { Copy(false); };
        var fade = Tool("调整不透明度", "M12,3 A9,9 0 1 1 12,21 A9,9 0 1 1 12,3 Z M12,3 V21 M15,6 V18 M18,8 V16");
        fade.Click += delegate {
            var menu = Menu(false);
            menu.PlacementTarget = fade;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        };
        var close = Tool("关闭贴条  Esc", "M5,5 L19,19 M19,5 L5,19", true);
        close.Click += delegate { Close(); };
        actions.Children.Add(copy);
        actions.Children.Add(fade);
        actions.Children.Add(close);
        var grip = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
        grip.MouseLeftButtonDown += Drag;
        var pin = Glyph("M9,3 H16 M10,3 L9,10 6,13 V15 H19 V13 L16,10 15,3 M12.5,15 V21", Blue);
        pin.RenderTransformOrigin = new Point(.5, .5);
        pin.RenderTransform = new RotateTransform(32);
        pin.Margin = new Thickness(11, 0, 7, 0);
        grip.Children.Add(pin);
        caption = new TextBlock { Text = Title, Foreground = Muted, FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        grip.Children.Add(caption);
        top.Children.Add(grip);
        feedback = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        feedback.Tick += delegate { feedback.Stop(); caption.Text = Title; caption.Foreground = Muted; };
        Closed += delegate { feedback.Stop(); };

        if (image != null)
        {
            var photo = new Image { Source = image, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
            var surface = new Border { Child = photo, Background = Ink(0xF4, 0xF6, 0xFA),
                Cursor = Cursors.SizeAll, ClipToBounds = true };
            surface.MouseLeftButtonDown += Drag;
            surface.MouseWheel += delegate(object sender, MouseWheelEventArgs e) {
                Zoom(Math.Pow(1.13, Math.Max(-4, Math.Min(4, e.Delta / 120.0))), e.GetPosition(this));
                e.Handled = true;
            };
            root.Children.Add(surface);
            double nativeScale = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
            startScale = Math.Min(nativeScale, Math.Min(area.Width * .55 / image.PixelWidth,
                                                         area.Height * .55 / image.PixelHeight));
            SizeFor(startScale);
        }
        else
        {
            body = new TextBox {
                Text = plain, IsReadOnly = true, IsReadOnlyCaretVisible = false, IsUndoEnabled = false,
                TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, BorderThickness = new Thickness(0),
                Background = Brushes.White, Foreground = Ink(0x1D, 0x29, 0x3E),
                SelectionBrush = Blue, FontSize = 15, Padding = new Thickness(14, 10, 12, 12),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            TextBlock.SetLineHeight(body, 24);
            Width = Math.Min(MaxWidth, 370);
            // A TextBox with a scrollbar can initially report only one line. Measure a
            // bounded prefix so that a long clipping opens with useful reading space.
            var preview = new TextBlock {
                Text = plain.Length <= 1024 ? plain : plain.Substring(0, 1024),
                FontFamily = FontFamily, FontSize = 15, LineHeight = 24, TextWrapping = TextWrapping.Wrap
            };
            preview.Measure(new Size(Width - 54, 312));
            Height = Math.Min(MaxHeight, Math.Max(145, Math.Min(312, preview.DesiredSize.Height) + Header + 32));
            root.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0,1,0,0), Child = body });
        }
        ContextMenu = Menu(true);
        if (body != null) body.ContextMenu = ContextMenu;
        PreviewKeyDown += Keys;
    }

    static Viewbox Glyph(string data, Brush color)
    {
        var drawing = new Canvas { Width = 24, Height = 24 };
        drawing.Children.Add(new Path { Data = Geometry.Parse(data), Stroke = color, StrokeThickness = 1.9,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        return new Viewbox { Width = 16, Height = 16, Child = drawing, VerticalAlignment = VerticalAlignment.Center };
    }

    static Button Tool(string tip, string data, bool danger = false)
    {
        var button = new Button { Width = 31, Height = 28, Background = Brushes.Transparent,
            Content = Glyph(data, Muted), Cursor = Cursors.Hand, ToolTip = tip };
        AutomationProperties.SetName(button, tip);
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        frame.AppendChild(presenter);
        button.Template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
        var highlight = danger ? Ink(0xFF, 0xE7, 0xE7) : Ink(0xE9, 0xEF, 0xFF);
        button.MouseEnter += delegate { button.Background = highlight; };
        button.MouseLeave += delegate { button.Background = Brushes.Transparent; };
        return button;
    }

    ContextMenu Menu(bool full)
    {
        var menu = new ContextMenu { FontFamily = FontFamily, FontSize = 13 };
        if (full)
        {
            if (body != null)
            {
                var selected = new MenuItem { Header = "复制选中文字", InputGestureText = "Ctrl+C" };
                selected.Click += delegate { Copy(true); };
                menu.Opened += delegate { selected.IsEnabled = body.SelectionLength != 0; };
                menu.Items.Add(selected);
            }
            var all = new MenuItem { Header = original == null ? "复制全文" : "复制原图",
                                     InputGestureText = original == null ? "" : "Ctrl+C" };
            all.Click += delegate { Copy(false); };
            menu.Items.Add(all);
            if (original != null)
            {
                var reset = new MenuItem { Header = "还原大小", InputGestureText = "Ctrl+0" };
                reset.Click += delegate { Zoom(0, Center()); };
                menu.Items.Add(reset);
            }
            menu.Items.Add(new Separator());
        }
        var category = new MenuItem { Header = "不透明度" };
        if (full) menu.Items.Add(category);
        foreach (var value in new[] { 100, 90, 75, 60, 40 })
        {
            int amount = value;
            var choice = new MenuItem { Header = amount.ToString() + "%" };
            choice.Click += delegate { Opacity = amount / 100.0; };
            menu.Opened += delegate { choice.IsChecked = Math.Abs(Opacity - amount / 100.0) < .001; };
            (full ? category.Items : menu.Items).Add(choice);
        }
        if (full)
        {
            var close = new MenuItem { Header = "关闭贴条", InputGestureText = "Esc" };
            close.Click += delegate { Close(); };
            menu.Items.Add(close);
        }
        return menu;
    }

    void Copy(bool selection)
    {
        try
        {
            if (original != null) Clipboard.SetImage(original);
            else Clipboard.SetText(selection && body.SelectionLength > 0 ? body.SelectedText : plain);
            caption.Text = "已复制";
        }
        catch (ExternalException) { caption.Text = "剪贴板忙，请重试"; }
        catch (InvalidOperationException) { caption.Text = "复制失败，请重试"; }
        caption.Foreground = Blue;
        feedback.Stop();
        feedback.Start();
    }

    void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        e.Handled = true;
        if (e.ClickCount == 2 && original != null) Zoom(0, Center());
        else DragMove();
    }

    void Keys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        if (e.Key == Key.C) Copy(true);
        else if (original == null) return;
        else if (e.Key == Key.D0 || e.Key == Key.NumPad0) Zoom(0, Center());
        else if (e.Key == Key.OemPlus || e.Key == Key.Add) Zoom(1.13, Center());
        else if (e.Key == Key.OemMinus || e.Key == Key.Subtract) Zoom(1 / 1.13, Center());
        else return;
        e.Handled = true;
    }

    void BoundSize(Rect area)
    {
        MaxWidth = Math.Max(MinWidth, Math.Min(8192, area.Width * .97));
        MaxHeight = Math.Max(MinHeight, Math.Min(8192, area.Height * .97));
    }

    void SizeFor(double scale)
    {
        scale = Math.Min(scale, Math.Min((MaxWidth - 2) / original.PixelWidth,
                                         (MaxHeight - Header - 2) / original.PixelHeight));
        Width = Math.Min(MaxWidth, Math.Max(MinWidth, Math.Round(original.PixelWidth * scale) + 2));
        Height = Math.Min(MaxHeight, Math.Max(MinHeight, Math.Round(original.PixelHeight * scale) + Header + 2));
    }

    Point Center() { return new Point(ActualWidth / 2, (ActualHeight + Header) / 2); }

    void Zoom(double factor, Point anchor)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 2 || h <= Header + 2) return;
        var area = WorkArea();
        BoundSize(area);
        double scale = Math.Min((w - 2) / original.PixelWidth, (h - Header - 2) / original.PixelHeight);
        SizeFor(factor == 0 ? startScale : scale * factor);
        double x = Left + anchor.X * (1 - Width / w);
        double y = Top + (anchor.Y - Header) * (1 - (Height - Header) / (h - Header));
        Left = Math.Max(area.Left, Math.Min(x, area.Right - Width));
        Top = Math.Max(area.Top, Math.Min(y, area.Bottom - Height));
    }

    // Use the current screen's usable area, including monitors to the left of the primary screen.
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo { public int cb, x1, y1, x2, y2, left, top, right, bottom, flags; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    Rect WorkArea()
    {
        var info = new MonitorInfo { cb = Marshal.SizeOf(typeof(MonitorInfo)) };
        var monitor = MonitorFromWindow(new WindowInteropHelper(this).Handle, 2);
        var source = PresentationSource.FromVisual(this);
        if (source == null || source.CompositionTarget == null || !GetMonitorInfo(monitor, ref info))
            return SystemParameters.WorkArea;
        var matrix = source.CompositionTarget.TransformFromDevice;
        return new Rect(matrix.Transform(new Point(info.left, info.top)), matrix.Transform(new Point(info.right, info.bottom)));
    }
}
