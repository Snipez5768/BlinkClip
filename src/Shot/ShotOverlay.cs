using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using BlinkClip.Ui;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Shot;

internal enum ShotMode { Area, Window, Screen }

/// <summary>
/// The screenshot overlay of one monitor (design 6.1): the frozen picture, darkened, a crosshair instead of the
/// pointer; on the monitor where it started the bar at the bottom (Bereich, Fenster, Ganz). Drag a frame and let go:
/// it is taken at once. Shift while letting go keeps the frame for adjusting; then Enter, a double click or letting go
/// again takes it.
/// Everything inside is laid out in this monitor's logical pixels and stretched onto the window, so it stays exact
/// on screens with different scaling.
/// </summary>
internal sealed class ShotOverlay : Window
{
    private readonly ShotService _svc;
    public Native.RECT Mon { get; }
    private readonly double _s, _lw, _lh;
    private readonly bool _main;
    private readonly Canvas _c = new();
    private readonly Image _frozen;
    private readonly RectangleGeometry _hole = new(new Rect(0, 0, 0, 0));
    private readonly Path _dim;
    private readonly Rectangle _selW, _selD;
    private readonly Ellipse[] _grips = new Ellipse[4];
    private readonly Border _tag;
    private readonly TextBlock _tagText;
    private readonly Canvas _cross;
    private readonly Rectangle _flash;
    private Border? _bar;
    private readonly Dictionary<ShotMode, (Border Box, SolidColorBrush Fg)> _modes = [];
    private nint _hwnd;

    private Rect? _sel;              // logical px of this monitor
    private Native.RECT? _selPhys;   // the real window frame (Fenster) may reach beyond the monitor
    private bool _drag, _adjust, _done;
    private int _grip = -1;          // 0..3 corners, 4 = move
    private Point _p0;
    private Rect _r0;

    public ShotOverlay(ShotService svc, nint mon, BitmapSource virt, Native.RECT vr, bool main)
    {
        _svc = svc;
        _main = main;
        Mon = Native.Monitor(mon).rcMonitor;
        _s = Native.ScaleOf(mon);
        _lw = Mon.W / _s;
        _lh = Mon.H / _s;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Brushes.Black;
        Left = -30000; Top = -30000; Width = 100; Height = 100;
        FontFamily = Font;
        UseLayoutRounding = true;
        Title = "BlinkClip Screenshot";

        _c.Width = _lw;
        _c.Height = _lh;
        _c.ClipToBounds = true;
        _c.Background = Brushes.Black;
        _c.Cursor = Cursors.None;
        Content = new Viewbox { Stretch = Stretch.Fill, Child = _c };

        var mine = new CroppedBitmap(virt, new Int32Rect(Mon.Left - vr.Left, Mon.Top - vr.Top, Mon.W, Mon.H));
        mine.Freeze();
        _frozen = new Image { Source = mine, Width = _lw, Height = _lh, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(_frozen, BitmapScalingMode.NearestNeighbor);
        _c.Children.Add(_frozen);

        _dim = new Path { Fill = B("#47000000"), Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, _lw, _lh)), _hole), IsHitTestVisible = false };
        _c.Children.Add(_dim);
        _selD = new Rectangle { Stroke = B("#40000000"), StrokeThickness = 1, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        _selW = new Rectangle { Stroke = White, StrokeThickness = 1.5, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        _c.Children.Add(_selD);
        _c.Children.Add(_selW);
        for (int i = 0; i < 4; i++)
        {
            _grips[i] = new Ellipse { Width = 8, Height = 8, Fill = White, IsHitTestVisible = false, Visibility = Visibility.Collapsed, Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = .35 } };
            _c.Children.Add(_grips[i]);
        }
        _tagText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = White };
        System.Windows.Documents.Typography.SetNumeralAlignment(_tagText, FontNumeralAlignment.Tabular);
        _tag = new Border { Background = B("#C7000000"), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 2, 7, 2), Child = _tagText, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        _c.Children.Add(_tag);

        // crosshair: 22 × 22, white line 2.4 px with a black middle line 1 px
        _cross = new Canvas { Width = 22, Height = 22, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        _cross.Children.Add(new Line { X1 = 0, Y1 = 11, X2 = 22, Y2 = 11, Stroke = White, StrokeThickness = 2.4 });
        _cross.Children.Add(new Line { X1 = 11, Y1 = 0, X2 = 11, Y2 = 22, Stroke = White, StrokeThickness = 2.4 });
        _cross.Children.Add(new Line { X1 = .6, Y1 = 11, X2 = 21.4, Y2 = 11, Stroke = Brushes.Black, StrokeThickness = 1 });
        _cross.Children.Add(new Line { X1 = 11, Y1 = .6, X2 = 11, Y2 = 21.4, Stroke = Brushes.Black, StrokeThickness = 1 });
        _c.Children.Add(_cross);

        if (_main) _c.Children.Add(_bar = Bar(mine));

        _flash = new Rectangle { Width = _lw, Height = _lh, Fill = White, Opacity = 0, IsHitTestVisible = false };
        _c.Children.Add(_flash);

        _c.MouseMove += Move;
        _c.MouseLeftButtonDown += Down;
        _c.MouseLeftButtonUp += Up;
        _c.MouseLeave += (_, _) => _cross.Visibility = Visibility.Collapsed;
        KeyDown += OnKey;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.ToolWindow(_hwnd);
            Cover();
        };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Cover);
        Loaded += (_, _) => { Cover(); Refresh(); };
    }

    private void Cover()
    {
        if (_hwnd != 0) Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, Mon.Left, Mon.Top, Mon.W, Mon.H, Native.SWP_NOACTIVATE);
    }

    public void TakeFocus()
    {
        Native.ForceForeground(_hwnd);
        Activate();
        Focus();
    }

    // ---------------------------------------------------------------- the bar

    private Border Bar(BitmapSource mine)
    {
        // glass: the frozen picture behind it, blurred, under rgba(30,30,32,.74)
        var back = new Image { Source = mine, Width = _lw, Height = _lh, Stretch = Stretch.Fill, Effect = new BlurEffect { Radius = 30 }, IsHitTestVisible = false };
        var backHost = new Canvas { ClipToBounds = true, IsHitTestVisible = false };
        backHost.Children.Add(back);
        var tint = new Border { Background = B("#BD1E1E20") };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 6), VerticalAlignment = VerticalAlignment.Center };
        var close = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Hairline, Child = Icons.Make(Icons.X, 13, B("#EBEBF5")), Margin = new Thickness(2, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, ToolTip = Loc("Cancel (Esc)", "Abbrechen (Esc)") };
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; _svc.Cancel(); };
        row.Children.Add(close);
        row.Children.Add(ModeButton(ShotMode.Area, Icons.Area, Loc("Area", "Bereich"), true));
        row.Children.Add(ModeButton(ShotMode.Window, Icons.Window, Loc("Window", "Fenster"), false));
        row.Children.Add(ModeButton(ShotMode.Screen, Icons.Screen, Loc("Full", "Ganz"), false));

        var inner = new Grid();
        inner.Children.Add(backHost);
        inner.Children.Add(tint);
        inner.Children.Add(row);
        inner.SizeChanged += (_, _) => inner.Clip = new RectangleGeometry(new Rect(inner.RenderSize), 17, 17);

        var t = new TranslateTransform(0, 90);
        var bar = new Border
        {
            Height = 52, CornerRadius = new CornerRadius(18), BorderBrush = Hairline, BorderThickness = new Thickness(1), Child = inner,
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 10, Direction = 270, Opacity = .3 },
            Cursor = Cursors.Arrow, RenderTransform = t, Opacity = 0,
        };
        bar.SizeChanged += (_, _) =>
        {
            double x = Math.Round((_lw - bar.ActualWidth) / 2), y = _lh - 22 - 52;
            Canvas.SetLeft(bar, x);
            Canvas.SetTop(bar, y);
            Canvas.SetLeft(back, -x - 1);
            Canvas.SetTop(back, -y - 1);
        };
        bar.MouseEnter += (_, _) => _cross.Visibility = Visibility.Collapsed;
        bar.MouseLeftButtonDown += (_, e) => e.Handled = true;
        bar.MouseLeftButtonUp += (_, e) => e.Handled = true;
        bar.MouseMove += (_, e) => e.Handled = true;
        // springs in from below: 90 px deep, 0.55 s cubic-bezier(.34,1.28,.5,1)
        bar.Loaded += (_, _) =>
        {
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(90, 0, S(.55)) { EasingFunction = new Bezier(.34, 1.28, .5, 1) });
            bar.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.2)));
        };
        return bar;
    }

    private Border ModeButton(ShotMode m, string icon, string name, bool dashed)
    {
        var fg = new SolidColorBrush(C("#AEAEB2"));
        var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var ic = Icons.Make(icon, 16, fg, 2, dashed);
        ic.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(ic);
        sp.Children.Add(new TextBlock { Text = name, FontSize = 10.5, Foreground = fg, Margin = new Thickness(0, 2, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
        var b = new Border { Height = 40, MinWidth = 50, Padding = new Thickness(6, 0, 6, 0), CornerRadius = new CornerRadius(11), Background = Brushes.Transparent, Child = sp, Margin = new Thickness(1, 0, 1, 0), Cursor = Cursors.Hand };
        b.MouseEnter += (_, _) => { if (_svc.Mode != m) b.Background = B("#14FFFFFF"); };
        b.MouseLeave += (_, _) => { if (_svc.Mode != m) b.Background = Brushes.Transparent; };
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; _svc.SetMode(m); };
        _modes[m] = (b, fg);
        return b;
    }

    // ---------------------------------------------------------------- choosing

    /// <summary>the kind changed (or the window opened): start afresh under the pointer</summary>
    public void Refresh()
    {
        foreach (var (m, (box, fg)) in _modes)
        {
            bool on = m == _svc.Mode;
            box.Background = on ? Chosen : Brushes.Transparent;
            fg.Color = on ? Colors.White : C("#AEAEB2");
        }
        _drag = _adjust = false;
        _grip = -1;
        _sel = null;
        _selPhys = null;
        var p = Native.Cursor();
        if (Mon.Contains(p.X, p.Y)) Hover(new Point((p.X - Mon.Left) / _s, (p.Y - Mon.Top) / _s));
        else Draw();
    }

    private void Move(object sender, MouseEventArgs e)
    {
        if (_done) return;
        var p = e.GetPosition(_c);
        Canvas.SetLeft(_cross, p.X - 11);
        Canvas.SetTop(_cross, p.Y - 11);
        _cross.Visibility = Visibility.Visible;

        if (_svc.Mode != ShotMode.Area) { Hover(p); return; }
        if (_drag) { _sel = Fit(Norm(_p0, p)); Draw(); }
        else if (_grip >= 0) { _sel = Fit(Adjusted(p)); Draw(); }
    }

    /// <summary>Fenster: the window under the pointer; Ganz: this monitor</summary>
    private void Hover(Point p)
    {
        if (_svc.Mode == ShotMode.Screen)
        {
            _sel = new Rect(0, 0, _lw, _lh);
            _selPhys = Mon;
        }
        else if (_svc.Mode == ShotMode.Window)
        {
            var w = _svc.WindowAt((int)(Mon.Left + p.X * _s), (int)(Mon.Top + p.Y * _s));
            _selPhys = w?.Rect;
            _sel = w == null ? null : Fit(new Rect((w.Rect.Left - Mon.Left) / _s, (w.Rect.Top - Mon.Top) / _s, w.Rect.W / _s, w.Rect.H / _s));
        }
        Draw();
    }

    private void Down(object sender, MouseButtonEventArgs e)
    {
        if (_done) return;
        var p = e.GetPosition(_c);
        _c.CaptureMouse();
        if (_svc.Mode != ShotMode.Area) return;
        if (_adjust && _sel is Rect s)
        {
            if (e.ClickCount == 2 && s.Contains(p)) { Shoot(); return; }
            _grip = GripAt(p, s);
            if (_grip < 0 && s.Contains(p)) _grip = 4;
            if (_grip >= 0) { _p0 = p; _r0 = s; return; }
        }
        _adjust = false;
        _drag = true;
        _p0 = p;
        _sel = null;
        Draw();
    }

    private void Up(object sender, MouseButtonEventArgs e)
    {
        if (_done) return;
        _c.ReleaseMouseCapture();
        bool shift = Native.KeyHeld(0x10);
        if (_svc.Mode != ShotMode.Area)
        {
            if (_sel != null) Shoot();
            return;
        }
        if (_drag)
        {
            _drag = false;
            if (_sel is not { Width: >= 4, Height: >= 4 }) { _sel = null; Draw(); return; }
            if (shift) { _adjust = true; Draw(); }
            else Shoot();
        }
        else if (_grip >= 0)
        {
            _grip = -1;
            if (!shift) Shoot();
        }
    }

    /// <summary>Enter: takes the frame being adjusted (or the window / screen under the pointer)</summary>
    public bool Enter()
    {
        if (_done || _sel == null || !(_adjust || _svc.Mode != ShotMode.Area)) return false;
        Shoot();
        return true;
    }

    /// <summary>Esc and Enter come through the keyboard hook (ShotService.Key), also when Windows withheld the focus</summary>
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.D1 or Key.NumPad1) _svc.SetMode(ShotMode.Area);
        else if (e.Key is Key.D2 or Key.NumPad2) _svc.SetMode(ShotMode.Window);
        else if (e.Key is Key.D3 or Key.NumPad3) _svc.SetMode(ShotMode.Screen);
    }

    private static Rect Norm(Point a, Point b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private Rect Fit(Rect r)
    {
        r.Intersect(new Rect(0, 0, _lw, _lh));
        return r.IsEmpty ? new Rect(0, 0, 0, 0) : r;
    }

    private static int GripAt(Point p, Rect s)
    {
        Point[] c = [s.TopLeft, s.TopRight, s.BottomRight, s.BottomLeft];
        for (int i = 0; i < 4; i++)
            if ((p - c[i]).Length <= 10) return i;
        return -1;
    }

    private Rect Adjusted(Point p)
    {
        if (_grip == 4) return new Rect(_r0.X + p.X - _p0.X, _r0.Y + p.Y - _p0.Y, _r0.Width, _r0.Height);
        Point[] c = [_r0.TopLeft, _r0.TopRight, _r0.BottomRight, _r0.BottomLeft];
        return Norm(c[(_grip + 2) % 4], p); // the opposite corner stays
    }

    private void Draw()
    {
        if (_sel is Rect s && s.Width > 0 && s.Height > 0)
        {
            _hole.Rect = s;
            Place(_selW, s);
            Place(_selD, new Rect(s.X - 1.25, s.Y - 1.25, s.Width + 2.5, s.Height + 2.5));
            _selW.Visibility = _selD.Visibility = Visibility.Visible;
            bool grips = _svc.Mode == ShotMode.Area && (_adjust || _drag);
            Point[] c = [s.TopLeft, s.TopRight, s.BottomRight, s.BottomLeft];
            for (int i = 0; i < 4; i++)
            {
                _grips[i].Visibility = grips ? Visibility.Visible : Visibility.Collapsed;
                Canvas.SetLeft(_grips[i], c[i].X - 4);
                Canvas.SetTop(_grips[i], c[i].Y - 4);
            }
            var phys = PhysOf(s);
            _tagText.Text = _svc.TextOnly ? $"Text · {phys.W} × {phys.H}" : $"{phys.W} × {phys.H}";
            _tag.Visibility = Visibility.Visible;
            _tag.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double tw = _tag.DesiredSize.Width, th = _tag.DesiredSize.Height;
            double ty = s.Bottom + 8 + th <= _lh ? s.Bottom + 8 : Math.Max(4, s.Bottom - th - 8);
            Canvas.SetLeft(_tag, Math.Clamp(s.X + (s.Width - tw) / 2, 4, Math.Max(4, _lw - tw - 4)));
            Canvas.SetTop(_tag, ty);
        }
        else
        {
            _hole.Rect = new Rect(0, 0, 0, 0);
            _selW.Visibility = _selD.Visibility = _tag.Visibility = Visibility.Collapsed;
            foreach (var g in _grips) g.Visibility = Visibility.Collapsed;
        }
    }

    private static void Place(FrameworkElement el, Rect r)
    {
        Canvas.SetLeft(el, r.X);
        Canvas.SetTop(el, r.Y);
        el.Width = Math.Max(0, r.Width);
        el.Height = Math.Max(0, r.Height);
    }

    private Native.RECT PhysOf(Rect s) => new(
        Mon.Left + (int)Math.Round(s.Left * _s), Mon.Top + (int)Math.Round(s.Top * _s),
        Mon.Left + (int)Math.Round(s.Right * _s), Mon.Top + (int)Math.Round(s.Bottom * _s));

    private void Shoot()
    {
        if (_sel is not Rect s || s.Width < 1 || s.Height < 1) return;
        var r = _svc.Mode == ShotMode.Window && _selPhys is { } w ? w : PhysOf(s);
        _svc.Capture(r);
    }

    // ---------------------------------------------------------------- after the shot

    /// <summary>the frozen picture stays (it looks like the live screen): the dimming and the frame melt away, the
    /// cut-out lifts off with a growing shadow. No flash.</summary>
    public void Captured(Native.RECT r, BitmapSource crop)
    {
        _done = true;
        _c.Cursor = Cursors.Arrow;
        _cross.Visibility = Visibility.Collapsed;
        _tag.Visibility = Visibility.Collapsed;
        foreach (var el in new UIElement[] { _dim, _selW, _selD })
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.18)) { EasingFunction = Bezier.Standard });
        foreach (var g in _grips) g.Visibility = Visibility.Collapsed;
        _bar?.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.15)));
        var mine = r.Intersect(Mon);
        if (mine.Empty) return;
        var lr = new Rect((r.Left - Mon.Left) / _s, (r.Top - Mon.Top) / _s, r.W / _s, r.H / _s);
        var img = new Image
        {
            Source = crop, Width = lr.Width, Height = lr.Height, Stretch = Stretch.Fill,
            Clip = new RectangleGeometry(new Rect(0, 0, lr.Width, lr.Height), 2, 2),
        };
        var shadow = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 8, Direction = 270, Opacity = 0 };
        shadow.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(0, .35, S(.15)));
        var lift = new Border { Child = img, Effect = shadow, IsHitTestVisible = false };
        Canvas.SetLeft(lift, lr.X);
        Canvas.SetTop(lift, lr.Y);
        _c.Children.Insert(_c.Children.IndexOf(_flash), lift);
    }
}
