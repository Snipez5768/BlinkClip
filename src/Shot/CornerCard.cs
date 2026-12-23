using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using BlinkClip.Ui;
using static BlinkClip.Ui.Curve;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Shot;

/// <summary>
/// After a screenshot the cut-out flies in an arc into the bottom right corner of its screen and stays there for a
/// while as the bare picture, no frame (like the screenshot thumbnail on a Mac). With the mouse on it: „Anschauen“
/// (big view, where text can be marked) and „Speichern“ (the only way the picture reaches the disk); ✕ at the top
/// right. A click on the picture opens the big view, dragging it drops the picture
/// into another app (from memory, no file).
/// It goes after 6 s, or 2.5 s after the mouse left it; while the mouse is on it, it stays. No flash anywhere.
/// </summary>
internal sealed class CornerCard : Window
{
    private const double Pad = 26, Edge = 16, Frame = 0, Stay = 6;
    private const double TFly = .12, TLand = .7;

    private readonly ClipStore _store;
    private readonly ClipEntry _entry;
    private readonly BitmapSource _img;
    private readonly Native.RECT _from, _work;
    private readonly nint _mon;
    private readonly double _s, _tw, _th, _cw, _ch, _lw, _lh;
    private readonly Canvas _c;
    private readonly Border _card, _thumb, _shade, _close;
    private readonly StackPanel _buttons;
    private readonly TextBlock _done;
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly TranslateTransform _slide = new();
    private readonly Stopwatch _clock = new();
    private FlyWindow? _fly;
    private double _t0, _leaving = -1, _deadline = double.MaxValue;
    private bool _hover, _busy, _landed, _dragged;
    private Point? _down;
    private int _winX, _winY;
    private nint _hwnd;

    /// <summary>the picture started flying: it covers its place now, the frozen screen may go</summary>
    public event Action? Flying;

    /// <summary>how big a picture is in the corner: it fits into 220 × 150 (never larger than it is); very thin ones are cut, not squeezed</summary>
    private static (double W, double H) SizeOf(BitmapSource img, double s)
    {
        double k = Math.Min(1, Math.Min(220.0 / (img.PixelWidth / s), 150.0 / (img.PixelHeight / s)));
        return (Math.Max(132, img.PixelWidth / s * k), Math.Max(64, img.PixelHeight / s * k));
    }

    /// <summary>where a picture will lie in the corner (physical px): the editor lets it fly there</summary>
    public static Native.RECT Spot(BitmapSource img, nint mon)
    {
        double s = Native.ScaleOf(mon);
        var (w, h) = SizeOf(img, s);
        var work = Native.Monitor(mon).rcWork;
        int x = work.Right - (int)Math.Round((w + Edge) * s), y = work.Bottom - (int)Math.Round((h + Edge) * s);
        return new Native.RECT(x, y, x + (int)Math.Round(w * s), y + (int)Math.Round(h * s));
    }

    /// <summary>landed: comes back from the editor, the picture has just flown here</summary>
    public CornerCard(ClipStore store, ClipEntry entry, BitmapSource img, Native.RECT from, nint mon, bool reduced, bool landed = false)
    {
        _store = store;
        _entry = entry;
        _img = img;
        _from = from;
        _mon = mon;
        _work = Native.Monitor(mon).rcWork;
        _s = Native.ScaleOf(mon);

        (_tw, _th) = SizeOf(img, _s);
        _cw = _tw + 2 * Frame;
        _ch = _th + 2 * Frame;
        _lw = _cw + 2 * Pad;
        _lh = _ch + 2 * Pad;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Left = -30000; Top = -30000; Width = 10; Height = 10;
        FontFamily = Font;
        Foreground = White;
        Title = "BlinkClip Screenshot";

        _thumb = new Border
        {
            Width = _tw, Height = _th, CornerRadius = new CornerRadius(12),
            Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }, Opacity = reduced ? 1 : 0,
        };
        _shade = new Border { CornerRadius = new CornerRadius(12), Background = B("#73000000"), Opacity = 0, IsHitTestVisible = false };
        _buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0 };
        _buttons.Children.Add(Round(Icons.Eye, Loc("View large", "Groß anschauen"), View, false));
        _buttons.Children.Add(Round(Icons.Download, Loc("Save …", "Speichern …"), Save, true));
        // text recognition starts already, so the big view has it at once
        _ = ShotText.Read(img);
        _done = new TextBlock { Text = "", FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        var inner = new Grid { Margin = new Thickness(Frame) };
        inner.Children.Add(_thumb);
        inner.Children.Add(_shade);
        inner.Children.Add(_buttons);
        inner.Children.Add(_done);

        var tg = new TransformGroup();
        tg.Children.Add(_scale);
        tg.Children.Add(_slide);
        _card = new Border
        {
            Width = _cw, Height = _ch, CornerRadius = new CornerRadius(12), Background = Brushes.Transparent,
            Child = inner, RenderTransform = tg, RenderTransformOrigin = new Point(.5, .5), Cursor = Cursors.Hand, Opacity = reduced ? 1 : 0,
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 5, Direction = 270, Opacity = .4 },
            ToolTip = Loc("Click: view large · right click: edit · drag: drop into an app", "Klick: groß anschauen · Rechtsklick: bearbeiten · ziehen: in eine App legen"),
        };
        _close = new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Surface2, BorderBrush = Hairline, BorderThickness = new Thickness(.5),
            Child = Icons.Make(Icons.X, 11, B("#EBEBF5")), Cursor = Cursors.Hand, Opacity = 0, ToolTip = Loc("Close", "Schließen"),
        };
        _close.MouseLeftButtonDown += (_, e) => e.Handled = true;
        _close.MouseLeftButtonUp += (_, e) => { e.Handled = true; Leave(); };

        _c = new Canvas { Width = _lw, Height = _lh };
        Canvas.SetLeft(_card, Pad);
        Canvas.SetTop(_card, Pad);
        Canvas.SetLeft(_close, Pad + _cw - 14);
        Canvas.SetTop(_close, Pad - 8);
        _c.Children.Add(_card);
        _c.Children.Add(_close);
        Content = new Viewbox { Stretch = Stretch.Fill, Child = _c };

        _card.MouseEnter += (_, _) => Hover(true);
        _close.MouseEnter += (_, _) => Hover(true);
        _card.MouseLeave += (_, _) => { if (!_close.IsMouseOver) Hover(false); };
        _close.MouseLeave += (_, _) => { if (!_card.IsMouseOver) Hover(false); };
        _card.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _down = _buttons.IsMouseOver && _buttons.Opacity > .5 ? null : e.GetPosition(_c);
            _dragged = false;
        };
        _card.PreviewMouseMove += (_, e) =>
        {
            if (_down is not { } d || e.LeftButton != MouseButtonState.Pressed || !_landed || _leaving >= 0) return;
            var v = e.GetPosition(_c) - d;
            if (Math.Abs(v.X) < 6 && Math.Abs(v.Y) < 6) return;
            _down = null;
            _dragged = true;
            DragOut();
        };
        _card.MouseRightButtonUp += (_, e) => { e.Handled = true; Edit(); };
        _card.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            bool click = _down != null && !_dragged;
            _down = null;
            if (click) View();
        };

        if (reduced) { _t0 = TLand + .5; _landed = true; }

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.NoActivate(_hwnd);
            Fit();
        };
        Loaded += (_, _) =>
        {
            _clock.Start();
            CompositionTarget.Rendering += Tick;
            Tick(null, EventArgs.Empty);
            if (!landed) return;
            foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Glide.Along(_scale, p, .24, Glide.Feel, (0, 1), (.4, 1.1), (1, 1));
        };
        Closed += (_, _) => { CompositionTarget.Rendering -= Tick; _fly?.Close(); _fly = null; };
    }

    private double T => _t0 + _clock.Elapsed.TotalSeconds;

    private void Fit()
    {
        int w = (int)Math.Round(_lw * _s), h = (int)Math.Round(_lh * _s);
        _winX = _work.Right - (int)Math.Round((_cw + Pad + Edge) * _s);
        _winY = _work.Bottom - (int)Math.Round((_ch + Pad + Edge) * _s);
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _winX, _winY, w, h, Native.SWP_NOACTIVATE);
    }

    public void CloseNow()
    {
        CompositionTarget.Rendering -= Tick;
        Close();
    }

    private void Hover(bool on)
    {
        if (on == _hover) return;
        _hover = on;
        if (!on) _deadline = Math.Max(_deadline == double.MaxValue ? 0 : _deadline, T + 2.5);
        if (!_landed || _done.Visibility == Visibility.Visible) return;
        var a = new DoubleAnimation(on ? 1 : 0, S(.16)) { EasingFunction = Ui.Bezier.Standard };
        _shade.BeginAnimation(OpacityProperty, a);
        _buttons.BeginAnimation(OpacityProperty, a);
        _close.BeginAnimation(OpacityProperty, a);
    }

    /// <summary>a small round button on the picture (the label is its tooltip)</summary>
    private static Border Round(string icon, string tip, Action click, bool primary)
    {
        var b = Parts.Mini(icon, null, click, tip, primary);
        b.Width = b.Height = 32;
        b.CornerRadius = new CornerRadius(16);
        b.Margin = new Thickness(4, 0, 4, 0);
        ((Panel)b.Child).Children[0].SetValue(WidthProperty, 15.0);
        ((Panel)b.Child).Children[0].SetValue(HeightProperty, 15.0);
        return b;
    }

    /// <summary>dragging the picture into another app: only from memory (bitmap and PNG), no file is made</summary>
    private void DragOut()
    {
        var d = new DataObject();
        d.SetImage(_img);
        var png = new System.IO.MemoryStream();
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(_img));
        enc.Save(png);
        png.Position = 0;
        d.SetData("PNG", png, false);
        _busy = true;
        _card.Opacity = .5;
        var fx = DragDropEffects.None;
        try { fx = DragDrop.DoDragDrop(_card, d, DragDropEffects.Copy); }
        catch (Exception ex) { Log.Line("drag: " + ex.Message); }
        _busy = false;
        _card.Opacity = 1;
        if (fx != DragDropEffects.None) Leave();
        else _deadline = T + 2.5;
    }

    /// <summary>a green check with a word; then it goes, or (leave: false) the buttons come back</summary>
    private void Confirm(string text, bool leave)
    {
        _buttons.BeginAnimation(OpacityProperty, null);
        _buttons.Opacity = 0;
        _buttons.IsHitTestVisible = false;
        _close.BeginAnimation(OpacityProperty, null);
        _close.Opacity = 0;
        _done.Inlines.Clear();
        _done.Inlines.Add(new System.Windows.Documents.InlineUIContainer(new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Parts.Green, Child = Icons.Make(Icons.Check, 12, White, 2.6),
            Margin = new Thickness(0, 0, 6, -5),
        }));
        _done.Inlines.Add(new System.Windows.Documents.Run(text));
        _done.Visibility = Visibility.Visible;
        _shade.BeginAnimation(OpacityProperty, new DoubleAnimation(1, S(.12)));
        _hover = false;
        if (leave) { _deadline = T + 1.3; return; }
        _deadline = T + 4;
        var back = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        back.Tick += (_, _) =>
        {
            back.Stop();
            if (_leaving >= 0) return;
            _done.Visibility = Visibility.Collapsed;
            _buttons.IsHitTestVisible = true;
            bool over = _card.IsMouseOver || _close.IsMouseOver;
            _hover = !over;
            Hover(over);
            if (!over) _shade.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.16)));
        };
        back.Start();
    }

    private void Leave()
    {
        if (_leaving >= 0) return;
        _leaving = T;
        _close.BeginAnimation(OpacityProperty, null);
        _close.Opacity = 0;
    }

    private void View()
    {
        if (_leaving >= 0 || !_landed) return;
        // the big view grows out of the card's picture
        var p = _thumb.PointToScreen(new Point(0, 0));
        var r = new Native.RECT((int)p.X, (int)p.Y, (int)(p.X + _tw * _s), (int)(p.Y + _th * _s));
        var (store, entry, img, mon) = (_store, _entry, _img, _mon);
        CloseNow();
        Dispatcher.BeginInvoke(() => new ShotViewer(store, entry, img, r, mon).Show());
    }

    /// <summary>Rechtsklick: the picture opens in the editor (big, in the middle of its screen)</summary>
    private void Edit()
    {
        if (_leaving >= 0 || !_landed || _busy) return;
        // the editor's picture starts exactly where this one lies; the card goes once it is covered
        _busy = true;
        var p = _thumb.PointToScreen(new Point(0, 0));
        var ed = new ShotEditor(_store, _entry, _img, _mon, new Native.RECT((int)p.X, (int)p.Y, (int)(p.X + _tw * _s), (int)(p.Y + _th * _s)), corner: true);
        ed.Loaded += (_, _) => Dispatcher.BeginInvoke(CloseNow, System.Windows.Threading.DispatcherPriority.Background);
        ed.Show();
    }

    private void Save()
    {
        if (_busy) return;
        _busy = true;
        string? path = ShotFiles.Save(_img, this);
        _busy = false;
        if (path == null) { _deadline = T + 2.5; return; }
        // saved: a green check for a moment, then it goes
        Confirm(Loc("Saved", "Gespeichert"), leave: true);
    }

    private void Tick(object? sender, EventArgs e)
    {
        double t = T;

        // ---- the cut-out flies in an arc into the card's place
        if (t >= TFly && t < TLand && _fly == null && !_landed)
        {
            _fly = new FlyWindow(_img, _from, _s);
            _fly.Show();
            Flying?.Invoke();
        }
        if (_fly != null && t < TLand)
        {
            double p = (t - TFly) / (TLand - TFly);
            double q = Bezier(.4, 0, .2, 1, p);
            double k = Lerp(1, _tw / _fly.W0, Bezier(.5, 0, .3, 1, p));
            var to = new Point(_winX + (Pad + Frame + _tw / 2) * _s, _winY + (Pad + Frame + _th / 2) * _s);
            var from = _fly.From;
            var mid = new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2 - 40 * _s);
            var ctl = new Point(2 * mid.X - (from.X + to.X) / 2, 2 * mid.Y - (from.Y + to.Y) / 2);
            double a = 1 - q;
            _fly.Move(a * a * from.X + 2 * a * q * ctl.X + q * q * to.X, a * a * from.Y + 2 * a * q * ctl.Y + q * q * to.Y, k, Lerp(2, 11, q));
        }

        // ---- landed: the card closes around the picture with a small spring; the flying copy goes once it is drawn
        if (t >= TLand && !_landed)
        {
            _landed = true;
            _thumb.Opacity = 1;
            if (_fly != null)
            {
                var fly = _fly;
                _fly = null;
                Dispatcher.BeginInvoke(fly.Close, System.Windows.Threading.DispatcherPriority.Background);
            }
            if (_hover) { _hover = false; Hover(true); }
        }
        double u = t - (TLand - .08);
        if (_t0 == 0)
        {
            _card.Opacity = Seg(t, TLand - .08, TLand + .02);
            double sc = u <= 0 ? .94 : Lerp(.94, 1, Bezier(.3, 1.5, .5, 1, Cl(u / .4)));
            _scale.ScaleX = _scale.ScaleY = sc;
        }

        // ---- goes after 6 s, or 2.5 s after the mouse left; stays while the mouse is on it or a dialog is open
        if (_landed && _deadline == double.MaxValue) _deadline = TLand + Stay;
        if (_leaving < 0 && _landed && !_hover && !_busy && t > _deadline) Leave();
        if (_leaving >= 0)
        {
            // slides out to the right
            double tl = t - _leaving;
            double out_ = Bezier(.4, 0, .9, .6, Cl(tl / .32));
            _slide.X = (_cw + Pad + Edge) * out_;
            _card.Opacity = 1 - Seg(tl, .14, .32);
            if (tl > .34) CloseNow();
        }
    }
}
