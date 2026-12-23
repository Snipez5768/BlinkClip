using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// A symbol drawn in separate strokes, so that it can play its own action when the mouse comes: the lid of the bin
/// opens, the check draws itself, the eye blinks. It can also turn into a green check for a moment.
/// </summary>
internal sealed class Symbol : Viewbox
{
    private static readonly Bezier Ease = new(.34, 1.3, .5, 1), Snappy = new(.34, 1.5, .5, 1);
    private static readonly SolidColorBrush Ok = B("#30D158");

    private readonly string _data;
    private readonly Brush _stroke;
    private readonly double _thick;
    private readonly Canvas _canvas = new() { Width = 24, Height = 24 };
    private readonly ScaleTransform _scale = new(1, 1, 12, 12), _lens = new(1, 1);
    private readonly RotateTransform _turn = new(0, 12, 12);
    private readonly TranslateTransform _move = new();
    private readonly List<(System.Windows.Shapes.Path P, RotateTransform R, TranslateTransform T)> _parts = [];
    private string _shown;

    public Symbol(string data, double size, Brush stroke, double thickness = 2)
    {
        (_data, _stroke, _thick) = (data, stroke, thickness);
        Width = Height = size;
        IsHitTestVisible = false;
        RenderTransform = _lens;
        RenderTransformOrigin = new Point(.5, .5);
        _canvas.RenderTransform = new TransformGroup { Children = { _scale, _turn, _move } };
        Child = _canvas;
        _shown = data;
        Draw(data, stroke);
    }

    /// <summary>how big the lens makes it right now (or will, once it is at rest)</summary>
    public double Lens { get; private set; } = 1;
    public string Shown => _shown;

    private void Draw(string data, Brush stroke)
    {
        _shown = data;
        _canvas.Children.Clear();
        _parts.Clear();
        foreach (var g in Icons.Strokes(data))
        {
            // the hinge of the bin's lid; everything else turns around the middle
            var r = data == Icons.Trash ? new RotateTransform(0, 20, 7) : new RotateTransform(0, 12, 12);
            var t = new TranslateTransform();
            var p = new System.Windows.Shapes.Path
            {
                Data = g, Stroke = stroke, StrokeThickness = _thick, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                RenderTransform = new TransformGroup { Children = { r, t } },
            };
            _canvas.Children.Add(p);
            _parts.Add((p, r, t));
        }
    }

    private static void Keys(Animatable o, DependencyProperty p, double sec, double from, params (double At, double To)[] keys)
    {
        var a = new DoubleAnimationUsingKeyFrames { Duration = S(sec), FillBehavior = FillBehavior.Stop };
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromPercent(0)));
        foreach (var (at, to) in keys) a.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromPercent(at), Ease));
        o.BeginAnimation(p, a);
    }

    private static void To(Animatable o, DependencyProperty p, double v, double sec, IEasingFunction e) => o.BeginAnimation(p, new DoubleAnimation(v, S(sec)) { EasingFunction = e });

    private void Shift(double x, double y, double at = .45)
    {
        if (x != 0) Keys(_move, TranslateTransform.XProperty, .55, 0, (at, x), (1, 0));
        if (y != 0) Keys(_move, TranslateTransform.YProperty, .55, 0, (at, y), (1, 0));
    }

    private void Swell(double to, double at = .5)
    {
        Keys(_scale, ScaleTransform.ScaleXProperty, .5, 1, (at, to), (1, 1));
        Keys(_scale, ScaleTransform.ScaleYProperty, .5, 1, (at, to), (1, 1));
    }

    /// <summary>the mouse comes: the symbol plays its action once (✕, gear and bin stay turned until it leaves)</summary>
    public void Play()
    {
        if (_shown != _data) return;
        var turn = RotateTransform.AngleProperty;
        var (x, y) = (TranslateTransform.XProperty, TranslateTransform.YProperty);
        switch (_data)
        {
            case Icons.X: To(_turn, turn, 90, .4, Snappy); break;
            case Icons.Gear: To(_turn, turn, 90, .6, new Bezier(.3, 1.2, .5, 1)); break;
            case Icons.Trash:
                foreach (int i in new[] { 0, 4 })
                {
                    To(_parts[i].R, turn, 20, .3, Snappy);
                    To(_parts[i].T, y, -1.6, .3, Snappy);
                }
                break;
            case Icons.Check or Icons.Square or Icons.Circle: DrawIn(); break;
            case Icons.Download: foreach (int i in new[] { 1, 2 }) Keys(_parts[i].T, y, .55, 0, (.35, -4), (.7, 1.6), (1, 0)); break;
            case Icons.Copy: Keys(_parts[0].T, x, .55, 0, (.45, 3), (1, 0)); Keys(_parts[0].T, y, .55, 0, (.45, 3), (1, 0)); break;
            case Icons.StackPlus or Icons.Stack: Keys(_parts[0].T, y, .55, 0, (.45, -2.6), (1, 0)); break;
            case Icons.Crop:
                foreach (var (i, d) in new[] { (0, -2.0), (1, 2.0) }) { Keys(_parts[i].T, x, .5, 0, (.5, d), (1, 0)); Keys(_parts[i].T, y, .5, 0, (.5, d), (1, 0)); }
                break;
            case Icons.Pencil or Icons.Highlight:
                Keys(_move, x, .6, 0, (.25, -2), (.55, 2), (.8, -1), (1, 0));
                Keys(_move, y, .6, 0, (.25, 1.5), (.55, -.5), (.8, 1), (1, 0));
                Keys(_turn, turn, .6, 0, (.25, -9), (.55, 7), (.8, -4), (1, 0));
                break;
            case Icons.Eye: Keys(_scale, ScaleTransform.ScaleYProperty, .36, 1, (.45, .08), (1, 1)); break;
            case Icons.Pin:
                Keys(_move, x, .55, 0, (.4, 2), (.75, -.6), (1, 0));
                Keys(_move, y, .55, 0, (.4, -3.5), (.75, 1.2), (1, 0));
                Keys(_turn, turn, .55, 0, (.4, 12), (.75, 0), (1, 0));
                break;
            case Icons.Undo: Shift(-3, 0); Keys(_turn, turn, .55, 0, (.45, -16), (1, 0)); break;
            case Icons.Redo: Shift(3, 0); Keys(_turn, turn, .55, 0, (.45, 16), (1, 0)); break;
            case Icons.Enter: Shift(-3.5, 0); break;
            case Icons.Back: Shift(-3, 0); break;
            case Icons.Pointer: Shift(-3, -3, .4); Swell(.86, .4); break;
            case Icons.Pixels: Keys(_turn, turn, .5, 0, (1, 90)); break;   // the same picture again after a quarter turn
            case Icons.ArrowUpRight:
                // flies out at the top right and comes back in from the bottom left
                Keys(_move, x, .5, 0, (.4, 8), (.41, -8), (1, 0));
                Keys(_move, y, .5, 0, (.4, -8), (.41, 8), (1, 0));
                var o = new DoubleAnimationUsingKeyFrames { Duration = S(.5), FillBehavior = FillBehavior.Stop };
                foreach (var (at, v) in new[] { (0.0, 1.0), (.36, 0), (.45, 0), (1, 1) }) o.KeyFrames.Add(new LinearDoubleKeyFrame(v, KeyTime.FromPercent(at)));
                _canvas.BeginAnimation(OpacityProperty, o);
                break;
            default: Swell(1.18); break;
        }
    }

    public void Rest()
    {
        if (_data is Icons.X or Icons.Gear) To(_turn, RotateTransform.AngleProperty, 0, .4, Snappy);
        if (_data == Icons.Trash && _shown == _data)
            foreach (int i in new[] { 0, 4 })
            {
                To(_parts[i].R, RotateTransform.AngleProperty, 0, .3, Snappy);
                To(_parts[i].T, TranslateTransform.YProperty, 0, .3, Snappy);
            }
    }

    /// <summary>the line draws itself</summary>
    private void DrawIn()
    {
        foreach (var (p, _, _) in _parts)
        {
            double n = Icons.Length(p.Data) / _thick;
            p.StrokeDashArray = [n, n + 2];
            var a = new DoubleAnimation(n, 0, S(.45)) { EasingFunction = Bezier.Standard, FillBehavior = FillBehavior.Stop };
            a.Completed += (_, _) => p.StrokeDashArray = null;
            p.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, a);
        }
    }

    /// <summary>turns into a check (pops in); green on its own, in the colour of the button when that turns green itself</summary>
    public void ShowCheck(bool green)
    {
        _turn.BeginAnimation(RotateTransform.AngleProperty, null);
        Draw(Icons.Check, green ? Ok : _stroke);
        Pop();
    }

    public void ShowAgain()
    {
        if (_shown == _data) return;
        Draw(_data, _stroke);
        Pop();
    }

    private void Pop()
    {
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Keys(_scale, p, .28, .3, (.6, 1.2), (1, 1));
    }

    public void Zoom(double k)
    {
        if (Math.Abs(k - Lens) < .001) return;
        Lens = k;
        To(_lens, ScaleTransform.ScaleXProperty, k, .2, new Bezier(.3, 1.1, .5, 1));
        To(_lens, ScaleTransform.ScaleYProperty, k, .2, new Bezier(.3, 1.1, .5, 1));
    }
}

/// <summary>
/// „Lupe“: the symbol under the mouse grows, the button around it keeps its size. Strength and neighbours come from
/// the settings. One Lens per bar, so the neighbours know each other.
/// </summary>
internal sealed class Lens
{
    public static bool On = true, Near;
    public static double K = 1.25;

    public static void From(Settings s) => (On, K, Near) = (s.Lens, s.LensPercent / 100.0, s.LensNear);

    private readonly List<(Border B, Symbol S)> _all = [];
    private Border? _at;

    public void Add(Border b, Symbol s) => _all.Add((b, s));

    public void Over(Border b, double x)
    {
        _at = b;
        foreach (var (o, s) in _all)
        {
            double k = 1;
            if (On && o == b) k = K;
            if (On && Near)
            {
                double d = Math.Abs(o.TranslatePoint(new Point(o.ActualWidth / 2, 0), b).X - x) / Math.Max(1, o.ActualWidth), q = Curve.Cl(1 - d / 2.1);
                k = 1 + (K - 1) * (o == b ? Math.Max(.85, q) : q * q);
            }
            s.Zoom(k);
        }
    }

    public void Out(Border b)
    {
        if (_at == b) _at = null;
        if (!Near) { foreach (var (o, s) in _all) if (o == b) s.Zoom(1); return; }
        // on to the next button: the neighbours stay big; really gone: all of them shrink
        b.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (_at == null) foreach (var (_, s) in _all) s.Zoom(1); });
    }
}

/// <summary>
/// What every button does under the mouse: its symbol plays, a button with a name grows a little, it gives in when
/// pressed and springs like rubber when let go. Only „Fertig“ changes its colour (blue → green). Afterwards it can say
/// that it is done: a check, and the word („Eingefügt“, „Kopiert“).
/// </summary>
internal sealed class Knob
{
    private static readonly DependencyProperty KnobProperty = DependencyProperty.RegisterAttached("Knob", typeof(Knob), typeof(Knob));
    public static Knob? Of(DependencyObject? b) => (Knob?)b?.GetValue(KnobProperty);

    public static readonly Color GreenInk = C("#04220C");
    private static readonly IEasingFunction Soft = new SineEase { EasingMode = EasingMode.EaseInOut };
    private static readonly Bezier Spring = new(.34, 1.5, .5, 1);

    private readonly Border _b;
    private readonly Symbol? _ico;
    private readonly TextBlock? _label;
    private readonly SolidColorBrush _fg;
    private readonly SolidColorBrush? _bg;
    private readonly Lens? _lens;
    private readonly ScaleTransform _body = new(1, 1), _come = new(1, 1);
    private readonly TranslateTransform _rise = new();
    private Color _rest, _ink, _hot;
    private Color? _fill, _fillInk;
    private bool _over, _done;
    private string? _before;
    private DispatcherTimer? _back;

    /// <summary>surface: the colour of the button at rest, null = only a symbol, its background is nobody's business here</summary>
    public Knob(Border b, Symbol? ico, TextBlock? label, SolidColorBrush fg, Color? surface, Color hot, Action click, Lens? lens = null)
    {
        (_b, _ico, _label, _fg, _ink, _hot, _lens) = (b, ico, label, fg, fg.Color, hot, lens);
        if (surface is { } c) { _rest = c; b.Background = _bg = new SolidColorBrush(c); }
        b.SetValue(KnobProperty, this);
        b.RenderTransform = new TransformGroup { Children = { _body, _come, _rise } };
        b.RenderTransformOrigin = new Point(.5, .5);
        if (ico != null && label == null) { _lens ??= new Lens(); _lens.Add(b, ico); }
        b.MouseEnter += (_, e) => Enter(e.GetPosition(b).X);
        b.MouseMove += (_, e) => { if (Lens.Near && _over && Alive) _lens?.Over(b, e.GetPosition(b).X); };
        b.MouseLeave += (_, _) => Leave();
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; Size(.93, .1, Bezier.Standard); };
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; Rubber(); if (Alive) click(); };
    }

    /// <summary>dimmed buttons (nothing to undo, text not read yet) do nothing; their fading in does not count</summary>
    private bool Alive => (double)_b.GetAnimationBaseValue(UIElement.OpacityProperty) > .5;

    public bool Over => _over;

    /// <summary>„Fertig“: fills with this colour under the mouse</summary>
    public Knob Fills(Color fill, Color ink) { (_fill, _fillInk) = (fill, ink); return this; }

    /// <summary>other colours from now on (chosen or not)</summary>
    public void Paint(Color rest, Color ink, Color? hot = null)
    {
        (_rest, _ink, _hot) = (rest, ink, hot ?? _hot);
        Colours(0);
    }

    private void Colours(double sec)
    {
        bool fill = _over && _fill != null;
        Set(_bg, _done ? Parts.Green.Color : fill ? _fill!.Value : _rest, sec);
        Set(_fg, _done && _bg != null ? GreenInk : fill ? _fillInk!.Value : _over ? _hot : _ink, sec);
    }

    private static void Set(SolidColorBrush? b, Color c, double sec)
    {
        if (b == null) return;
        if (sec > 0) { b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, S(sec)) { EasingFunction = Soft }); return; }
        b.BeginAnimation(SolidColorBrush.ColorProperty, null);
        b.Color = c;
    }

    /// <summary>a button with a name grows by 6 %, a wide one by at most a few pixels</summary>
    private double Grown => _label == null ? 1 : 1 + Math.Min(.06, 6 / Math.Max(1, _b.ActualWidth));

    private void Size(double k, double sec, IEasingFunction e)
    {
        var a = new DoubleAnimation(k, S(sec)) { EasingFunction = e };
        _body.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        _body.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    private void Enter(double x)
    {
        _over = true;
        if (!Alive) return;
        _ico?.Play();
        if (_label == null) _lens?.Over(_b, x); else Size(Grown, .3, Spring);
        Colours(_fill != null ? .29 : .16);
    }

    private void Leave()
    {
        _over = false;
        _ico?.Rest();
        _lens?.Out(_b);
        Size(1, .3, Spring);
        Colours(_fill != null ? .22 : .16);
    }

    /// <summary>let go: wide and flat, then narrow and high, then still</summary>
    private void Rubber()
    {
        double g = _over ? Grown : 1, amp = Math.Min(1, 70 / Math.Max(1, _b.ActualWidth));
        void Run(DependencyProperty p, double a, double b)
        {
            var k = new DoubleAnimationUsingKeyFrames { Duration = S(.45) };
            k.KeyFrames.Add(new EasingDoubleKeyFrame(g * (1 + a * amp), KeyTime.FromPercent(.35), new SineEase()));
            k.KeyFrames.Add(new EasingDoubleKeyFrame(g * (1 + b * amp), KeyTime.FromPercent(.65), Soft));
            k.KeyFrames.Add(new EasingDoubleKeyFrame(g, KeyTime.FromPercent(1), Soft));
            _body.BeginAnimation(p, k);
        }
        Run(ScaleTransform.ScaleXProperty, .13, -.05);
        Run(ScaleTransform.ScaleYProperty, -.16, .08);
    }

    /// <summary>comes in a little after its neighbour (opening a window)</summary>
    public void Appear(int n)
    {
        double wait = n * .04, all = wait + .3;
        void Run(Animatable o, DependencyProperty p, double from, double to)
        {
            var k = new DoubleAnimationUsingKeyFrames { Duration = S(all), FillBehavior = FillBehavior.Stop };
            k.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, Seconds(0)));
            k.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, Seconds(wait)));
            k.KeyFrames.Add(new EasingDoubleKeyFrame(to, Seconds(all), new Bezier(.3, 1.35, .5, 1)));
            o.BeginAnimation(p, k);
        }
        Run(_come, ScaleTransform.ScaleXProperty, .7, 1);
        Run(_come, ScaleTransform.ScaleYProperty, .7, 1);
        Run(_rise, TranslateTransform.YProperty, 12, 0);
        var o = new DoubleAnimationUsingKeyFrames { Duration = S(all), FillBehavior = FillBehavior.Stop };
        o.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, Seconds(0)));
        o.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, Seconds(wait)));
        o.KeyFrames.Add(new LinearDoubleKeyFrame((double)_b.GetAnimationBaseValue(UIElement.OpacityProperty), Seconds(wait + .18)));
        _b.BeginAnimation(UIElement.OpacityProperty, o);
    }

    private static KeyTime Seconds(double s) => KeyTime.FromTimeSpan(TimeSpan.FromSeconds(s));

    /// <summary>„that worked“: the symbol becomes a check, a button with a name turns green and says the word;
    /// back = seconds until it is itself again (0 = it stays, its window is closing)</summary>
    public void Done(string? word = null, double back = 0)
    {
        _back?.Stop();
        if (!_done)
        {
            _done = true;
            _before = _label?.Text;
            if (_ico?.Shown != Icons.Check || _label == null) _ico?.ShowCheck(green: _bg == null || _label == null);
            if (_label != null) Colours(.2);
        }
        if (word != null && _label != null) Say(word);
        if (back <= 0) return;
        _back = new DispatcherTimer { Interval = TimeSpan.FromSeconds(back) };
        _back.Tick += (_, _) =>
        {
            _back.Stop();
            _done = false;
            _ico?.ShowAgain();
            Colours(.25);
            // only if nobody wrote something new in the meantime
            if (_label != null && _before != null && _label.Text == word) Say(_before);
        };
        _back.Start();
    }

    /// <summary>the new word comes up from below, the button takes its width</summary>
    private void Say(string word)
    {
        double was = _label!.ActualWidth;
        _label.BeginAnimation(FrameworkElement.WidthProperty, null);
        _label.Text = word;
        _label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double now = _label.DesiredSize.Width - _label.Margin.Left - _label.Margin.Right;
        _label.InvalidateMeasure();
        var up = new TranslateTransform();
        _label.RenderTransform = up;
        up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, S(.24)) { EasingFunction = new Bezier(.3, 1.2, .5, 1) });
        _label.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, S(.2)));
        if (was > 0 && now > 0) _label.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(was, now, S(.24)) { EasingFunction = new SineEase(), FillBehavior = FillBehavior.Stop });
    }
}

/// <summary>
/// The name of the button under the mouse in a small dark bubble above it. Going on to the next button the bubble
/// glides along and only changes its text. One layer over a whole window.
/// </summary>
internal sealed class Tips : Canvas
{
    /// <summary>set on the root of a window, every element in it finds its layer</summary>
    public static readonly DependencyProperty LayerProperty = DependencyProperty.RegisterAttached("Layer", typeof(Tips), typeof(Tips), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));
    private static readonly DependencyProperty NameOfProperty = DependencyProperty.RegisterAttached("NameOf", typeof((string, string?, string?)?), typeof(Tips));

    private readonly TextBlock _line = new() { FontSize = 11.5, Foreground = White, FontFamily = Font }, _hint = new() { FontSize = 10.5, Foreground = Gray, FontFamily = Font, Margin = new Thickness(0, 1, 0, 0) };
    private readonly Border _box;
    private readonly TranslateTransform _rise = new();
    private readonly DispatcherTimer _bye = new() { Interval = TimeSpan.FromMilliseconds(90) };
    private readonly double _wait;
    private FrameworkElement? _for;

    public Tips(double wait)
    {
        _wait = wait;
        IsHitTestVisible = false;
        var sp = new StackPanel();
        sp.Children.Add(_line);
        sp.Children.Add(_hint);
        _box = new Border { Background = Surface, BorderBrush = Hairline, BorderThickness = new Thickness(.5), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 4, 8, 5), Child = sp, RenderTransform = _rise, Visibility = Visibility.Collapsed };
        Children.Add(_box);
        _bye.Tick += (_, _) => Hide();
    }

    public bool Showing => _for != null;
    public string Text => _for == null ? "" : string.Concat(_line.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text));
    public Border Box => _box;

    /// <summary>gives the element its name (again later: another name)</summary>
    public static void Give(FrameworkElement el, string name, string? key = null, string? hint = null)
    {
        bool first = el.GetValue(NameOfProperty) == null;
        el.SetValue(NameOfProperty, ((string, string?, string?)?)(name, key, hint));
        if (!first)
        {
            if (el.GetValue(LayerProperty) is Tips { } on && on._for == el) on.Show(el);
            return;
        }
        el.MouseEnter += (_, _) => (el.GetValue(LayerProperty) as Tips)?.Show(el);
        el.MouseLeave += (_, _) => (el.GetValue(LayerProperty) as Tips)?.Leave(el);
        el.PreviewMouseLeftButtonDown += (_, _) => (el.GetValue(LayerProperty) as Tips)?.Hide();
    }

    public void Show(FrameworkElement el)
    {
        if (ActualWidth <= 0 || el.GetValue(NameOfProperty) is not ValueTuple<string, string?, string?> t) return;
        _bye.Stop();
        bool was = _for != null;
        double oldMid = GetLeft(_box) + _box.DesiredSize.Width / 2, oldTop = GetTop(_box);
        _for = el;
        _line.Inlines.Clear();
        _line.Inlines.Add(new System.Windows.Documents.Run(t.Item1));
        if (t.Item2 != null) _line.Inlines.Add(new System.Windows.Documents.Run("  " + t.Item2) { Foreground = Gray });
        _hint.Text = t.Item3 ?? "";
        _hint.Visibility = t.Item3 != null ? Visibility.Visible : Visibility.Collapsed;
        _box.Visibility = Visibility.Visible;
        _box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = _box.DesiredSize.Width, h = _box.DesiredSize.Height;
        var p = el.TranslatePoint(new Point(el.ActualWidth / 2, 0), this);
        double left = Math.Clamp(p.X - w / 2, 4, Math.Max(4, ActualWidth - w - 4)), top = p.Y - h - 7;
        if (top < 2) top = el.TranslatePoint(new Point(0, el.ActualHeight), this).Y + 7;
        // only along a bar: to another place altogether it appears anew
        if (was && Math.Abs(top + h - oldTop - _box.ActualHeight) < 24 && Math.Abs(p.X - oldMid) < 260)
        {
            var e = new Bezier(.3, 1.15, .5, 1);
            BeginAnimation(_box, LeftProperty, oldMid - w / 2, left, e);
            BeginAnimation(_box, TopProperty, oldTop, top, e);
            return;
        }
        _box.BeginAnimation(LeftProperty, null);
        _box.BeginAnimation(TopProperty, null);
        SetLeft(_box, left);
        SetTop(_box, top);
        var o = new DoubleAnimationUsingKeyFrames();
        o.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        o.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(_wait))));
        o.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(_wait + .14))));
        _box.BeginAnimation(OpacityProperty, o);
        _rise.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(4, 0, S(.26)) { BeginTime = TimeSpan.FromSeconds(_wait), EasingFunction = Bezier.Springy });
    }

    private static void BeginAnimation(Border b, DependencyProperty p, double from, double to, Bezier e) => b.BeginAnimation(p, new DoubleAnimation(from, to, S(.24)) { EasingFunction = e });

    private void Leave(FrameworkElement el)
    {
        if (_for != el) return;
        _bye.Stop();
        _bye.Start();
    }

    public void Hide()
    {
        _bye.Stop();
        _for = null;
        _box.BeginAnimation(OpacityProperty, null);
        _box.Visibility = Visibility.Collapsed;
    }
}
