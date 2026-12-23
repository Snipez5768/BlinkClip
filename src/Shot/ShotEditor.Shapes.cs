using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using BlinkClip.Ui;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Shot;

/// <summary>
/// The colours of a tool live in the tool bar itself, there is no second bar. Clicking the chosen tool again (or a right
/// click) opens a button next to it. For Stift, Marker, Pfeil and Text that is „Farbe“, with the colours and sizes open at
/// once; Rechteck and Kreis have an outline and a fill: „Rand ⇄ Füllung“, ⇄ (or X) swaps the two, and a click on one of
/// them opens its colours (Füllung has „keine“ – dark with a red stroke). On the open button a drag to the left or right
/// sets the opacity: a light bar in the button and the number show it.
/// Opening: the other tools shrink away, the dot under the tool rolls through the bar, pulls it open and lets each colour
/// pop up as it passes. The tool stays under the mouse; once the mouse has left the bar, the bar glides to the middle.
/// Under the chosen shape tool sit two dots: the outline as a ring, the fill as a full dot.
/// The setting „Form auf Rand und Füllung“ (on by default) shows squares on the buttons for Rechteck instead of dots.
/// </summary>
internal sealed partial class ShotEditor
{
    private static int _lastFill = -1;
    private static double _lastStrokeA = 1, _lastFillA = .5, _lastInkA = 1;
    private int _fill = _lastFill;                 // -1: no fill
    private double _strokeA = _lastStrokeA, _fillA = _lastFillA, _inkA = _lastInkA;
    private bool _barOpen;
    private int _act;                              // 0: no colours open, 1: Rand or Farbe, 2: Füllung

    private Border _pillBox = null!, _swap = null!;
    private RotateTransform _swapRot = null!;
    private readonly Part?[] _parts = new Part?[3];
    private readonly Dictionary<Tool, (FrameworkElement Pair, Ellipse Ring, Grid Fill)> _pairs = [];

    // everything in the bar is an item with its own place, so each can move on its own
    private const double BarH = 52, BarPad = 6;
    private Canvas _stage = null!;
    private readonly Canvas _items = new() { Height = BarH };
    private readonly RectangleGeometry _shape = new(new Rect(0, 0, 100, BarH), BarH / 2, BarH / 2);   // the black bar and what cuts its content
    private readonly TranslateTransform _slide = new(), _dotAt = new();
    private readonly ScaleTransform _dotSize = new();
    private readonly Ellipse _roll = new() { Width = 12, Height = 12, Opacity = 0, IsHitTestVisible = false, StrokeThickness = .8, RenderTransformOrigin = new Point(.5, .5) };
    private readonly List<Item> _all = [], _row = [];              // _row: the closed bar, left to right
    private readonly Dictionary<Tool, Item> _toolItems = [];
    private readonly Item[] _swatches = new Item[Colors.Length], _sizes = new Item[Widths.Length];
    private Item _pill = null!, _none = null!, _sepA = null!, _sepB = null!, _sepC = null!, _trash = null!;
    private Places _places = new([], 0, 0, false, 0);
    private readonly System.Windows.Threading.DispatcherTimer _away = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private bool _overBar, _centred;
    private double _slideTo;

    private sealed class Item
    {
        public Grid Host = null!;
        public FrameworkElement El = null!;
        public readonly ScaleTransform Sc = new();
        public readonly TranslateTransform Tr = new();
        public double W;
        public double Mid => Tr.X + W / 2;
    }

    /// <summary>where everything is (left edges, the closed bar starts at 0), and the state it belongs to</summary>
    private sealed record Places(Dictionary<Item, double> X, double Left, double W, bool Open, int Act);

    private sealed class Part
    {
        public Border B = null!, Bar = null!;
        public Grid Ico = null!;
        public TextBlock Pct = null!, Label = null!;
        public TranslateTransform Shift = new();
        public bool Dragged;
        public double X0, A0;
    }

    private static string PartHint => Loc("Click: colors · when open, drag left/right: opacity", "Klicken: Farben · offen nach links/rechts ziehen: Deckkraft");
    private static readonly Bezier Grow = new(.34, 1.2, .5, 1), Calm = new(.2, 0, 0, 1), Soft = new(.3, 1.15, .45, 1), PopUp = new(.34, 1.45, .5, 1),
        Out = new(.4, 0, 1, 1), InOut = new(.4, 0, .6, 1), Roll = new(.35, .2, .5, 1), Glider = new(.45, 0, .15, 1);
    private static readonly SolidColorBrush NoFill = B("#1C1C1E"), NoFillRing = B("#48484A"), Slash = B("#FF453A"), PartHover = B("#2C2C2E"),
        ActBar = B("#26FFFFFF"), BlackRing = B("#8CFFFFFF"), SwatchRing = B("#40FFFFFF");

    private static bool IsShape(Tool t) => t is Tool.Rect or Tool.Ellipse;
    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);

    /// <summary>the opacity of the line; Rand has its own, the other tools share one</summary>
    private double LineA
    {
        get => IsShape(Face) ? _strokeA : _inkA;
        set { if (IsShape(Face)) _strokeA = _lastStrokeA = value; else _inkA = _lastInkA = value; }
    }

    /// <summary>an arrow, a rectangle or a circle as it is drawn now: colour, size and opacity, the fill if any</summary>
    private ShapeOp ShapeNow(Point b) => _tool == Tool.Arrow
        ? new ShapeOp(_tool, _a, b, Col, W, _inkA)
        : new ShapeOp(_tool, _a, b, Col, W, _strokeA, _fill >= 0 ? Colors[_fill] : null, _fillA);

    // ------------------------------------------------------------------ building

    /// <summary>the two dots under a shape tool: the outline (ring) and the fill</summary>
    private FrameworkElement Pair(Tool t)
    {
        var ring = new Ellipse { Width = 6, Height = 6, StrokeThickness = 1.6 };
        var fill = new Grid { Width = 6, Height = 6, Clip = new EllipseGeometry(new Point(3, 3), 3, 3), Margin = new Thickness(3, 0, 0, 0) };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3), Opacity = 0, IsHitTestVisible = false };
        sp.Children.Add(ring);
        sp.Children.Add(fill);
        _pairs[t] = (sp, ring, fill);
        return sp;
    }

    private void BuildShapeBar(params Border[] tools)
    {
        var pill = new StackPanel { Orientation = Orientation.Horizontal };
        pill.Children.Add(MakePart(1));
        var swapFg = new SolidColorBrush(Gray.Color);
        var swapIco = Icons.Make(Icons.Swap, 14, swapFg);
        _swapRot = new RotateTransform();
        swapIco.RenderTransform = _swapRot;
        swapIco.RenderTransformOrigin = new Point(.5, .5);
        var swap = _swap = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = swapIco, Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center };
        swap.MouseEnter += (_, _) => { swapFg.Color = System.Windows.Media.Colors.White; };
        swap.MouseLeave += (_, _) => { swapFg.Color = Gray.Color; };
        Click(swap, Swap);
        Tip(swap, Loc("Swap border and fill", "Rand und Füllung tauschen"), "X");
        pill.Children.Add(swap);
        pill.Children.Add(MakePart(2));
        _pillBox = new Border { Background = Surface, CornerRadius = new CornerRadius(17), Padding = new Thickness(3), Child = pill, Margin = new Thickness(4, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };

        foreach (var el in new[] { _undo, _redo, Sep() }) _row.Add(MakeItem(el, 0));
        foreach (var b in tools)
        {
            var it = MakeItem(b, 0);
            _row.Add(it);
            _toolItems[_toolBtns.First(x => x.Value.B == b).Key] = it;
        }
        _pill = MakeItem(_pillBox, 2);
        _sepA = MakeItem(Sep(), 1);
        _none = MakeItem(Swatch(-1), 1);
        for (int i = 0; i < Colors.Length; i++) _swatches[i] = MakeItem(Swatch(i), 1);
        _sepB = MakeItem(Sep(), 1);
        for (int i = 0; i < Widths.Length; i++) _sizes[i] = MakeItem(SizeDot(i), 1);
        _sepC = MakeItem(Sep(), 1);
        var bin = IconBtn(Icons.Trash, DeletePicked, Slash.Color);
        Tip(bin, Loc("Delete", "Löschen"), Loc("Del", "Entf"));
        _trash = MakeItem(bin, 1);
        _items.Clip = _shape;
        Panel.SetZIndex(_spot, -1);
        Canvas.SetTop(_spot, (BarH - 40) / 2);
        _items.Children.Add(_spot);

        _roll.RenderTransform = new TransformGroup { Children = { _dotSize, _dotAt } };
        _stage = new Canvas { Width = _row.Sum(i => i.W) + 2 * BarPad, Height = BarH, RenderTransform = _slide };
        _stage.Children.Add(new System.Windows.Shapes.Path
        {
            Data = _shape, Fill = Brushes.Black, Stroke = Hairline, StrokeThickness = .5,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 12, Direction = 270, Opacity = .4 },
        });
        _stage.Children.Add(_items);
        _stage.Children.Add(_roll);
        _away.Tick += (_, _) => { _away.Stop(); if (_barOpen && !_overBar) Centre(.42); };
        Closed += (_, _) => _away.Stop();
        Arrange(true);
    }

    private Item MakeItem(FrameworkElement el, int z)
    {
        var it = new Item { El = el };
        // the element itself springs when it is clicked, so the moving is done by a frame around it
        it.Host = new Grid { Height = BarH, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { it.Sc, it.Tr } }, Opacity = 0, IsHitTestVisible = false };
        it.Host.Children.Add(el);
        it.Host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        it.W = it.Host.DesiredSize.Width;
        Panel.SetZIndex(it.Host, z);
        _items.Children.Add(it.Host);
        _all.Add(it);
        return it;
    }

    /// <summary>„Rand“ or „Füllung“: symbol, name, and while open the opacity (bar and number)</summary>
    private Border MakePart(int k)
    {
        var p = new Part();
        p.Ico = new Grid { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, RenderTransform = p.Shift };
        p.Pct = new TextBlock { FontSize = 11, Foreground = B("#AEAEB2"), Margin = new Thickness(4, 0, 0, 0), MinWidth = 34, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(7, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(p.Ico);
        p.Label = new TextBlock { Text = k == 1 ? Loc("Border", "Rand") : Loc("Fill", "Füllung"), FontSize = 12, Foreground = White, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(p.Label);
        sp.Children.Add(p.Pct);
        p.Bar = new Border { Background = ActBar, HorizontalAlignment = HorizontalAlignment.Left, Width = 0, IsHitTestVisible = false };
        var g = new Grid();
        g.Children.Add(p.Bar);
        g.Children.Add(sp);
        p.B = new Border { Height = 28, CornerRadius = new CornerRadius(14), Background = Brushes.Transparent, Child = g, Cursor = Cursors.Hand };
        p.B.SizeChanged += (_, e) => { p.B.Clip = new RectangleGeometry(new Rect(e.NewSize), 14, 14); PaintBar(k); };
        p.B.MouseEnter += (_, _) => { if (_barOpen && _act != k) p.B.Background = PartHover; };
        p.B.MouseLeave += (_, _) => { if (_barOpen && _act != k) p.B.Background = Brushes.Transparent; };
        p.B.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            DragFrom(p, k, e.GetPosition(p.B).X);
            p.B.CaptureMouse();
        };
        p.B.MouseMove += (_, e) =>
        {
            if (p.B.IsMouseCaptured) DragTo(p, k, e.GetPosition(p.B).X);
        };
        p.B.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            bool dragged = p.Dragged;
            if (p.B.IsMouseCaptured) p.B.ReleaseMouseCapture();
            if (!dragged) SetAct(_act == k ? 0 : k);
        };
        Tip(p.B, k == 1 ? Loc("Border", "Rand") : Loc("Fill", "Füllung"), null, PartHint);
        _parts[k] = p;
        return p.B;
    }

    private void DragFrom(Part p, int k, double x)
    {
        p.Dragged = false;
        p.X0 = x;
        _dragKey = new object();
        p.A0 = k == 1 ? LineA : _fillA;
    }

    /// <summary>on the open button a drag sets the opacity</summary>
    private void DragTo(Part p, int k, double x)
    {
        if (_act != k) return;
        double dx = x - p.X0;
        if (!p.Dragged && Math.Abs(dx) < 3) return;
        p.Dragged = true;
        if (k == 2 && _fill < 0) return;
        double v = Math.Clamp(Math.Round((p.A0 + dx / Math.Max(70, p.B.ActualWidth)) * 20) / 20, .1, 1);
        if (k == 1) LineA = v; else _fillA = _lastFillA = v;
        Inked(k == 1 ? Ink.LineA : Ink.FillA, _dragKey);
    }

    /// <summary>a 16 px symbol: a ring or an outlined square (Rand), a dot or a filled square (Füllung)</summary>
    private void PaintIco(Grid ico, int k, double size)
    {
        bool sq = Face == Tool.Rect && _store.Options.ShapeIcons;
        double r = sq ? size * .22 : size / 2;
        ico.Clip = new RectangleGeometry(new Rect(0, 0, size, size), r, r);
        ico.Children.Clear();
        var cr = new CornerRadius(r);
        if (k == 1)
        {
            var line = new SolidColorBrush(A(Col, LineA));
            ico.Children.Add(IsShape(Face) ? new Border { CornerRadius = cr, BorderThickness = new Thickness(size * .2), BorderBrush = line } : new Border { CornerRadius = cr, Background = line });
            if (Col == System.Windows.Media.Colors.Black) ico.Children.Add(new Border { CornerRadius = cr, BorderThickness = new Thickness(.8), BorderBrush = BlackRing });
        }
        else if (_fill < 0) NoFillMark(ico, size, cr);
        else
        {
            ico.Children.Add(new Border { CornerRadius = cr, Background = new SolidColorBrush(A(Colors[_fill], _fillA)) });
            if (Colors[_fill] == System.Windows.Media.Colors.Black) ico.Children.Add(new Border { CornerRadius = cr, BorderThickness = new Thickness(.8), BorderBrush = BlackRing });
        }
    }

    /// <summary>„keine Füllung“: dark like the buttons, with a red stroke across</summary>
    private static void NoFillMark(Grid g, double size, CornerRadius cr)
    {
        g.Children.Add(new Border { CornerRadius = cr, Background = NoFill, BorderBrush = NoFillRing, BorderThickness = new Thickness(size > 10 ? 1.5 : 0) });
        g.Children.Add(new Line { X1 = 0, Y1 = size, X2 = size, Y2 = 0, Stroke = Slash, StrokeThickness = Math.Max(1.3, size * .15) });
    }

    // ------------------------------------------------------------------ opening and closing

    private void ToggleBar() { if (_barOpen) CloseBar(); else OpenBar(); }

    private void OpenBar(bool instant = false)
    {
        if (!HasColor(_tool) && _sel.Count == 0 || _closing || _barOpen) return;
        HideTip();
        DressPill();
        _barOpen = true;
        // picked in the picture: the mouse is not at the bar, it can open in the middle at once
        _centred = _tool == Tool.Select && !_overBar;
        _act = _tool == Tool.Select ? _selInk ? 1 : 0 : IsShape(_tool) ? 0 : 1;
        PaintShapeBar();
        if (instant) Arrange(true);
    }

    /// <summary>„Rand ⇄ Füllung“ or „Farbe“</summary>
    private void DressPill()
    {
        // only shapes have a fill; the others show their colours at once
        bool shape = IsShape(Face);
        _parts[1]!.Label.Text = shape ? Loc("Border", "Rand") : Loc("Color", "Farbe");
        Tip(_parts[1]!.B, shape ? Loc("Border", "Rand") : Loc("Color", "Farbe"), null, shape ? PartHint : Loc("Drag left/right: opacity", "Nach links/rechts ziehen: Deckkraft"));
        _swap.Visibility = _parts[2]!.B.Visibility = shape ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CloseBar(bool instant = false)
    {
        if (!_barOpen) return;
        _barOpen = false;
        _act = 0;
        PaintShapeBar();
        Arrange(instant);
    }

    private void SetAct(int k, bool instant = false)
    {
        if (k == _act || !_barOpen) return;
        if (k == 0 && HasColor(_tool) && !IsShape(_tool)) { CloseBar(instant); return; }   // „Farbe“ alone is nothing to choose from
        _act = k;
        PaintShapeBar();
        if (instant) Arrange(true);
    }

    /// <summary>the places for the current state; the chosen tool keeps its place</summary>
    private Places Plan()
    {
        var list = new List<Item>();
        void Tail()
        {
            if (_tool != Tool.Select) { Choices(); return; }
            if (_selInk) Choices();
            if (_act != 0) list.Add(_sepC);
            list.Add(_trash);
        }
        void Choices()
        {
            list.Add(_pill);
            if (_act == 0) return;
            list.Add(_sepA);
            if (_act == 2) list.Add(_none);
            list.AddRange(_swatches);
            if (_act != 1) return;
            list.Add(_sepB);
            list.AddRange(_sizes);
        }
        var me = _toolItems[_tool];
        if (_barOpen)
        {
            // the number may just have appeared: without this Measure would answer with the width from before
            foreach (var p in _parts)
                for (DependencyObject? d = p?.Pct; d is UIElement u; d = u == _pillBox ? null : VisualTreeHelper.GetParent(u)) u.InvalidateMeasure();
            _pillBox.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _pill.W = Math.Ceiling(_pillBox.DesiredSize.Width);
        }
        if (_barOpen && _act != 0) { list.Add(me); Tail(); }
        else foreach (var i in _row) { list.Add(i); if (_barOpen && i == me) Tail(); }
        double w = list.Sum(i => i.W) + 2 * BarPad, left = 0;
        if (_barOpen)
        {
            left = _row.TakeWhile(i => i != me).Sum(i => i.W) - list.TakeWhile(i => i != me).Sum(i => i.W);
            // never past the edge of the monitor
            double half = _work.W / _s / 2 - 8, mid = _stage.Width / 2 - _slideTo;
            left = Math.Max(mid - half, Math.Min(left, mid + half - w));
        }
        var x = new Dictionary<Item, double>();
        double at = left + BarPad;
        foreach (var i in list) { x[i] = at; at += i.W; }
        return new Places(x, left, w, _barOpen, _act);
    }

    /// <summary>
    /// Brings everything from where it is on the screen right now to its place (so a click in between just turns it round).
    /// Called on every repaint too: if nothing has a new place, nothing moves.
    /// </summary>
    private void Arrange(bool instant)
    {
        var old = _places;
        var now = Plan();
        if (!instant && now.Open == old.Open && now.Act == old.Act && now.X.Count == old.X.Count && Math.Abs(now.W - old.W) < .5 && Math.Abs(now.Left - old.Left) < .5) return;
        _places = now;
        foreach (var (t, i) in _toolItems) Panel.SetZIndex(i.Host, t == _tool ? 3 : 0);
        foreach (var i in _all) i.Host.IsHitTestVisible = now.X.ContainsKey(i);
        var rect = new Rect(now.Left, 0, now.W, BarH);
        if (instant)
        {
            _shape.BeginAnimation(RectangleGeometry.RectProperty, null);
            _shape.Rect = rect;
            _roll.BeginAnimation(OpacityProperty, null);
            foreach (var i in _all)
            {
                bool on = now.X.TryGetValue(i, out double at);
                Put(i, at, 0, 1);
                i.Host.BeginAnimation(OpacityProperty, null);
                i.Host.Opacity = on ? 1 : 0;
            }
            SlideTo(0, 0);
            _spotTool = _tool;
            Glide.Set(_spotAt, TranslateTransform.XProperty, now.X[_toolItems[_tool]] + 1);
            return;
        }

        var me = _toolItems[_tool];
        bool closing = old.Open && !now.Open, rolls = now.Act != 0 && old.Act == 0;
        double tool = me.Mid, toolTo = now.X.TryGetValue(me, out double mx) ? mx + me.W / 2 : tool, pill = old.X.ContainsKey(_pill) ? _pill.Mid : tool;

        // the dot starts under the tool, for a shape at the symbol that was clicked
        double from = tool, fromY = 14, end = now.Left + now.W - 20;
        if (rolls && old.X.ContainsKey(_pill))
        {
            from = _pill.Tr.X + _parts[_act]!.Ico.TranslatePoint(new Point(8, 0), _pill.Host).X;
            fromY = 0;
        }
        double When(double x) => 60 + 430 * RollTime(Math.Clamp((x - from) / Math.Max(1, end - from), 0, 1));

        var size = new RectAnimationUsingKeyFrames();
        var (wait, ms, ease) = rolls ? (60, 430, Roll) : (30, 320, Calm);
        size.KeyFrames.Add(new DiscreteRectKeyFrame(_shape.Rect, Ms(0)));
        size.KeyFrames.Add(new DiscreteRectKeyFrame(_shape.Rect, Ms(wait)));
        size.KeyFrames.Add(new EasingRectKeyFrame(rect, Ms(wait + ms), ease));
        _shape.BeginAnimation(RectangleGeometry.RectProperty, size);

        int n = 0;
        foreach (var i in old.X.Keys.Where(i => !now.X.ContainsKey(i)))
        {
            if (_row.Contains(i)) Move(i, i.Tr.X, 0, .2, 0, 160, Out, 0, 140);
            else if (i == _pill) Move(i, toolTo - i.W / 2, 14, .08, 0, 230, InOut, 0, 220);
            else Move(i, pill + (i.Mid - pill) * .35 - i.W / 2, 0, .2, 0, 180, Out, 0, 170);
        }
        foreach (var (i, x) in now.X)
        {
            if (old.X.ContainsKey(i))
            {
                // also when it has not started yet to leave its place: it was on its way to another one
                if (Math.Abs(i.Tr.X - x) > .1 || Math.Abs(old.X[i] - x) > .1 || i.Sc.ScaleX != 1 || i.Tr.Y != 0 || i.Host.Opacity < 1) Move(i, x, 0, 1, closing ? 40 : 30, closing ? 280 : 320, Calm, 1, 120);
                // the grey circle rides along with its tool
                if (i == me && _spotTool == _tool) Glide.Run(_spotAt, TranslateTransform.XProperty, _spotAt.X, x + 1, closing ? .28 : .32, Calm, closing ? .04 : .03);
                continue;
            }
            bool seen = i.Host.Opacity > .05;   // still on its way out: turn round from there
            if (_row.Contains(i))
            {
                if (!seen) Put(i, x, 0, .3);
                Move(i, x, 0, 1, 70 + n * 10, 280, Calm, 1, 130);
            }
            else if (i == _pill)
            {
                if (!seen) Put(i, tool - i.W / 2, 14, .08);
                Move(i, x, 0, 1, 60, 320, Soft, 1, 60);
            }
            else
            {
                if (!seen) Put(i, x - 6, 0, .12);
                Move(i, x, 0, 1, rolls ? When(x + i.W / 2) : 40 + n * 20, 260, PopUp, 1, 60);
            }
            n++;
        }

        if (rolls)
        {
            var c = _act == 2 && _fill >= 0 ? Colors[_fill] : Col;
            _roll.Fill = new SolidColorBrush(c);
            _roll.Stroke = c == System.Windows.Media.Colors.Black ? BlackRing : null;
            Run(_dotAt, TranslateTransform.XProperty, from - 6, end - 6, 60, 430, Roll);
            Run(_dotAt, TranslateTransform.YProperty, BarH / 2 - 6 + fromY, BarH / 2 - 6, 60, 430, Roll);
            var grow = new DoubleAnimationUsingKeyFrames();
            foreach (var (v, t) in new[] { (.4, 0), (1, 110), (1, 490), (0, 560) }) grow.KeyFrames.Add(new LinearDoubleKeyFrame(v, Ms(t)));
            _dotSize.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            _dotSize.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            Run(_roll, OpacityProperty, 1, 0, 490, 70, Bezier.Standard);
        }
        else if (_roll.Opacity > 0) Run(_roll, OpacityProperty, _roll.Opacity, 0, 0, 80, Bezier.Standard);

        _away.Stop();
        if (!now.Open) SlideTo(0, .3);
        else if (_overBar) _centred = false;      // the mouse is choosing: nothing may slip away from under it
        else if (_centred) Centre(.3);
        else _away.Start();
    }

    /// <summary>how far through its time the rolling dot is when it has covered y of its way</summary>
    private static double RollTime(double y)
    {
        double lo = 0, hi = 1;
        for (int i = 0; i < 20; i++) { double m = (lo + hi) / 2; if (Curve.Bezier(.35, .2, .5, 1, m) < y) lo = m; else hi = m; }
        return lo;
    }

    private static KeyTime Ms(double ms) => KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms));

    /// <summary>from a value, after a wait, to another</summary>
    private static void Run(IAnimatable el, DependencyProperty p, double from, double to, double wait, double ms, Bezier ease)
    {
        var k = new DoubleAnimationUsingKeyFrames();
        k.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, Ms(0)));
        if (wait > 0) k.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, Ms(wait)));
        k.KeyFrames.Add(new EasingDoubleKeyFrame(to, Ms(wait + ms), ease));
        el.BeginAnimation(p, k);
    }

    private static void Put(Item i, double x, double y, double s)
    {
        i.Tr.BeginAnimation(TranslateTransform.XProperty, null);
        i.Tr.BeginAnimation(TranslateTransform.YProperty, null);
        i.Sc.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        i.Sc.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        (i.Tr.X, i.Tr.Y, i.Sc.ScaleX, i.Sc.ScaleY) = (x, y, s, s);
    }

    private static void Move(Item i, double x, double y, double s, double wait, double ms, Bezier ease, double o, double oMs)
    {
        Run(i.Tr, TranslateTransform.XProperty, i.Tr.X, x, wait, ms, ease);
        Run(i.Tr, TranslateTransform.YProperty, i.Tr.Y, y, wait, ms, ease);
        Run(i.Sc, ScaleTransform.ScaleXProperty, i.Sc.ScaleX, s, wait, ms, ease);
        Run(i.Sc, ScaleTransform.ScaleYProperty, i.Sc.ScaleY, s, wait, ms, ease);
        Run(i.Host, OpacityProperty, i.Host.Opacity, o, wait, oMs, Bezier.Standard);
    }

    // ------------------------------------------------------------------ back to the middle

    /// <summary>p: the mouse as seen from the bar. Once it has left the open bar for a moment, the bar glides to the middle</summary>
    private void BarMouse(Point p)
    {
        var r = _shape.Rect;
        r.Inflate(6, 6);
        bool over = r.Contains(p) || _parts.Any(x => x?.B.IsMouseCaptured == true);   // pulling the opacity may lead outside
        if (over == _overBar) return;
        _overBar = over;
        _away.Stop();
        if (!over && _barOpen && !_centred) _away.Start();
    }

    private void Centre(double sec)
    {
        _centred = true;
        SlideTo(Math.Round(_stage.Width / 2 - _places.Left - _places.W / 2), sec);
    }

    private void SlideTo(double x, double sec)
    {
        double from = _slide.X;
        _slideTo = x;
        if (sec > 0 && Math.Abs(from - x) > .1) { Run(_slide, TranslateTransform.XProperty, from, x, 0, sec * 1000, Glider); return; }
        _slide.BeginAnimation(TranslateTransform.XProperty, null);
        _slide.X = x;
    }

    // ------------------------------------------------------------------ the colours and sizes

    private Border Swatch(int i)
    {
        var b = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        if (i >= 0) b.Background = new SolidColorBrush(Colors[i]);
        else
        {
            b.ToolTip = Loc("no fill", "keine Füllung");
            var g = new Grid { Width = 20, Height = 20, Clip = new EllipseGeometry(new Point(10, 10), 10, 10) };
            NoFillMark(g, 20, new CornerRadius(10));
            g.Children.Add(new Ellipse { Stroke = White, StrokeThickness = 2.5 });   // shown when chosen
            b.Child = g;
        }
        b.MouseLeftButtonDown += (_, e) => e.Handled = true;
        b.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (_act == 2) { _fill = _lastFill = i; Inked(Ink.Fill); }
            else if (_act == 1 && i >= 0) { _color = _lastColor = i; Inked(Ink.Line); }
        };
        return b;
    }

    private Border SizeDot(int i)
    {
        var dot = new Ellipse { Width = 4 + i * 3.5, Height = 4 + i * 3.5, Fill = White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = dot, ToolTip = new[] { Loc("Thin", "Dünn"), Loc("Medium", "Mittel"), Loc("Thick", "Dick") }[i], Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center };
        b.MouseLeftButtonDown += (_, e) => e.Handled = true;
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; _size = _lastSize = i; Inked(Ink.Size); };
        return b;
    }

    /// <summary>rings the chosen colour and size</summary>
    private void PaintChoice()
    {
        for (int i = 0; i < Colors.Length; i++)
        {
            bool on = i == (_act == 2 ? _fill : _color), black = Colors[i] == System.Windows.Media.Colors.Black;
            var b = (Border)_swatches[i].El;
            b.BorderBrush = on ? White : black ? BlackRing : SwatchRing;
            b.BorderThickness = new Thickness(on ? 2.5 : black ? 1.5 : .5);
        }
        ((Grid)((Border)_none.El).Child).Children[^1].Visibility = _fill < 0 ? Visibility.Visible : Visibility.Hidden;
        for (int i = 0; i < Widths.Length; i++) ((Border)_sizes[i].El).Background = i == _size ? Chosen : Brushes.Transparent;
    }

    // ------------------------------------------------------------------ swapping and painting

    /// <summary>⇄: outline and fill change colours (and opacity); without a fill the outline turns white</summary>
    private void Swap()
    {
        if (!IsShape(Face)) return;
        _swapRot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 180, S(.36)) { EasingFunction = Grow });
        Point Where(Part p) => p.Ico.TranslatePoint(new Point(0, 0), _pillBox);
        if (_barOpen && _parts[1] is { } a && _parts[2] is { } b && a.B.IsVisible)
        {
            // the two symbols cross over, the colours change halfway
            double d = Where(b).X - Where(a).X;
            foreach (var (p, dir) in new[] { (a, 1.0), (b, -1.0) })
            {
                var k = new DoubleAnimationUsingKeyFrames { Duration = S(.42) };
                k.KeyFrames.Add(new EasingDoubleKeyFrame(d * dir, KeyTime.FromPercent(.5), Bezier.Standard));
                k.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), Bezier.Standard));
                p.Shift.BeginAnimation(TranslateTransform.XProperty, k);
            }
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(210) };
            bool picked = _tool == Tool.Select;
            t.Tick += (_, _) => { t.Stop(); if (picked == (_tool == Tool.Select)) DoSwap(); };
            t.Start();
        }
        else DoSwap();
    }

    private void DoSwap()
    {
        if (_tool == Tool.Select) { if (_sel.Count > 0) SwapPicked(); return; }
        int s = _color;
        _color = _lastColor = _fill >= 0 ? _fill : 4;
        _fill = _lastFill = s;
        (_strokeA, _fillA) = (_fillA, _strokeA);
        _lastStrokeA = _strokeA;
        _lastFillA = _fillA;
        Paint();
    }

    /// <summary>symbols, the open button with its opacity, and the two dots under the shape tools</summary>
    private void PaintShapeBar()
    {
        foreach (var (t, (pair, ring, fill)) in _pairs)
        {
            ring.Stroke = new SolidColorBrush(Col);
            fill.Children.Clear();
            if (_fill < 0) NoFillMark(fill, 6, new CornerRadius(3));
            else fill.Children.Add(new Border { Background = new SolidColorBrush(Colors[_fill]) });
            double want = t == _tool ? 1 : 0;
            if (pair.Opacity != want || pair.HasAnimatedProperties) pair.BeginAnimation(OpacityProperty, new DoubleAnimation(want, S(.2)));
        }
        if (!_barOpen) return;      // while it closes the button keeps its face
        for (int k = 1; k <= 2; k++)
        {
            if (_parts[k] is not { } p) continue;
            bool on = _act == k;
            p.B.Background = on ? Chosen : p.B.IsMouseOver ? PartHover : Brushes.Transparent;
            p.B.Cursor = on && (k == 1 || _fill >= 0) ? Cursors.SizeWE : Cursors.Hand;
            PaintIco(p.Ico, k, 16);
            p.Pct.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            // „keine“ holds the place of the number, so the colours do not jump when a fill is chosen
            p.Pct.Text = k == 2 && _fill < 0 ? Loc("none", "keine") : Math.Round((k == 1 ? LineA : _fillA) * 100) + " %";
            PaintBar(k);
        }
        if (_act != 0) PaintChoice();
        Arrange(false);
    }

    private void PaintBar(int k)
    {
        if (_parts[k] is not { } p) return;
        bool on = _act == k && (k == 1 || _fill >= 0);
        p.Bar.Width = on ? p.B.ActualWidth * (k == 1 ? LineA : _fillA) : 0;
    }

#if DEBUG
    /// <summary>clicks through Rand/Füllung without a window (events raised by hand) and writes what happens</summary>
    internal void ClickTest(string folder)
    {
        var log = new System.Text.StringBuilder();
        var root = (Grid)Content;
        Content = null;
        double w = _work.W / _s, h = _work.H / _s;
        void Lay() { root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout(); }
        void Snap(string name)
        {
            Lay();
            var rt = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
            rt.Render(root);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rt));
            using var f = System.IO.File.Create(System.IO.Path.Combine(folder, name + ".png"));
            enc.Save(f);
        }
        static void Wait(int ms)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (_, _) => { t.Stop(); frame.Continue = false; };
            t.Start();
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
        void Raise(UIElement el, string what)
        {
            try
            {
                var mid = el.TranslatePoint(new Point(el.RenderSize.Width / 2, el.RenderSize.Height / 2), root);
                // like a real click: what is switched off for the mouse does not count
                Visual? v = null;
                VisualTreeHelper.HitTest(root, o => o is UIElement { IsHitTestVisible: false } or UIElement { Visibility: not Visibility.Visible } ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue,
                    r => { v = r.VisualHit as Visual; return HitTestResultBehavior.Stop; }, new PointHitTestParameters(mid));
                bool hit = v != null && (v == el || v.IsDescendantOf(el));
                el.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent, Source = el });
                el.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent, Source = el });
                el.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent, Source = el });
                if (what.StartsWith("tauschen")) Wait(260);   // the colours change halfway
                Settle();
                log.AppendLine($"{what}: getroffen={hit} tool={_tool} open={_barOpen} act={_act} color={_color} fill={_fill} alpha={LineA:0.00}/{_fillA:0.00} size={_size} breite={_shape.Rect.Width:0} slide={_slide.X:0}{Check()}");
                if (!hit)
                {
                    var chain = new List<string>();
                    for (DependencyObject? d = v; d != null && chain.Count < 6; d = VisualTreeHelper.GetParent(d)) chain.Add(d.GetType().Name + (d is UIElement u ? $"({u.Opacity:0.0})" : ""));
                    log.AppendLine($"  FEHLER: nicht getroffen, bei {mid.X:0.0},{mid.Y:0.0}: {string.Join(" < ", chain)}");
                }
            }
            catch (Exception ex) { log.AppendLine(what + ": FEHLER " + ex); }
        }
        // waits until everything is at rest, not longer
        void Settle(bool centred = false)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            do { Wait(12); Lay(); } while (sw.ElapsedMilliseconds < 1200 && (Check() != "" || centred && !_centred));
        }
        // everything that belongs to the state is at rest, inside the bar and beside its neighbour; everything else is gone
        string Check()
        {
            var bad = "";
            double end = _places.Left + BarPad;
            foreach (var i in _all)
            {
                bool on = _places.X.TryGetValue(i, out double x);
                if (Math.Abs(i.Host.Opacity - (on ? 1 : 0)) > .001 || i.Host.IsHitTestVisible != on) bad += $" sichtbar? ({i.Host.Opacity:0.00})";
                if (on && (Math.Abs(i.Tr.X - x) > .01 || Math.Abs(i.Tr.Y) > .01 || Math.Abs(i.Sc.ScaleX - 1) > .001)) bad += $" nicht am Platz ({i.Tr.X - x:0.0})";
                if (on && i.Host.ActualWidth > i.W + .5) bad += $" zu breit ({i.Host.ActualWidth:0.0} > {i.W:0.0})";
            }
            foreach (var (i, x) in _places.X) { if (Math.Abs(x - end) > .01) bad += " Lücke"; end = x + i.W; }
            if (Math.Abs(end + BarPad - _shape.Rect.Right) > .01) bad += " Leiste passt nicht";
            if (_roll.Opacity > .001) bad += " Punkt noch da";
            if (Math.Abs(_slide.X - _slideTo) > .01) bad += " gleitet noch";
            double mid = _places.Left + _places.W / 2 + _slide.X - _stage.Width / 2;
            if ((!_barOpen || _centred) && Math.Abs(mid) > 1) bad += $" nicht mittig ({mid:0.0})";
            return bad == "" ? "" : " FEHLER:" + bad;
        }
        double ScreenX(UIElement el) => el.TranslatePoint(new Point(el.RenderSize.Width / 2, 0), root).X;   // the middle: the edges spring a little when let go
        void Over(bool on) => BarMouse(on ? new Point(_places.Left + 30, 26) : new Point(0, -300));
        void Same(string what, double before, double after) => log.AppendLine($"  {what} gewandert: {after - before:0.0}{(Math.Abs(after - before) > .5 ? " FEHLER" : "")}");
        foreach (var el in new UIElement[] { _back, _top, _capWrap, _island }) el.Opacity = 1;
        Lay();
        log.AppendLine($"start: tool={_tool}");
        var swap = ((StackPanel)_pillBox.Child).Children[1];
        foreach (var t in new[] { Tool.Pen, Tool.Marker, Tool.Arrow, Tool.Text, Tool.Number })
        {
            var tb = _toolBtns[t].B;
            if (_tool != t) Raise(tb, "wähle " + t);
            Over(true);
            double was = ScreenX(tb);
            Raise(tb, "nochmal " + t);
            Same("Werkzeug", was, ScreenX(tb));
            Raise(_swatches[2].El, "  Grün");
            Raise(_sizes[1].El, "  Mittel");
            Same("Werkzeug", was, ScreenX(tb));
            DragFrom(_parts[1]!, 1, 100); DragTo(_parts[1]!, 1, 100 - _parts[1]!.B.ActualWidth / 2);
            log.AppendLine($"  ziehen: {LineA:0.00}");
            Over(false);
            Settle(true);
            log.AppendLine($"  Maus weg: mittig={_centred} slide={_slide.X:0}{(_centred ? "" : " FEHLER")}{Check()}");
            Snap("0-" + t);
            _a = new Point(60, 260 + (int)t * 35);
            var to = _a + new Vector(300, 20);
            Push(t switch { Tool.Arrow => ShapeNow(to), Tool.Text => new TextOp(_a, "Text", A(Col, LineA), 40), Tool.Number => NumNow(to), _ => new StrokeOp([_a, to], Col, W, t == Tool.Marker, LineA) });
            DragFrom(_parts[1]!, 1, 0); DragTo(_parts[1]!, 1, 500);
            log.AppendLine($"  zurück: {LineA:0.00}");
            Over(true);
            if (t == Tool.Arrow) Raise(_parts[1]!.B, "  Farbe-Knopf schließt"); else Raise(tb, "  Werkzeug schließt");
        }
        Snap("0-bild");

        // how it looks on the way
        void Film(string name, Action go, int ms)
        {
            Settle();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            go();
            while (sw.ElapsedMilliseconds < ms) Wait(4);
            log.AppendLine($"film {name} {ms}: {sw.ElapsedMilliseconds} ms");
            Snap($"{name}-{ms}");
            Settle();
            log.AppendLine($"  Ende:{Check()}");
        }
        SetTool(Tool.Arrow); _color = _lastColor = 0; Paint(); Over(true);
        foreach (int ms in new[] { 60, 130, 200, 280, 380 }) { Film("film-auf", () => OpenBar(), ms); Film("film-zu", () => CloseBar(), ms); }
        // clicked again while it still opens, several times
        for (int i = 0; i < 7; i++) { ToggleBar(); Wait(60 + i * 35); }
        Settle();
        log.AppendLine($"schnell geklickt: open={_barOpen}{Check()}");
        CloseBar(); Settle();

        var rb = _toolBtns[Tool.Rect].B;
        Raise(rb, "klick Rechteck");
        Over(true);
        double rx = ScreenX(rb);
        Raise(rb, "nochmal Rechteck");
        Snap("1-offen");
        Film("film-fuellung", () => SetAct(2), 180);
        Same("Werkzeug", rx, ScreenX(rb));
        Snap("2-fuellung");
        double green = ScreenX(_swatches[2].El);
        Raise(_swatches[2].El, "klick Farbe");
        Same("Farbe", green, ScreenX(_swatches[2].El));
        Snap("2b-farbe");
        Raise(_parts[1]!.B, "klick Rand");
        Snap("3-rand");
        for (int i = 0; i < Colors.Length; i++) Raise(_swatches[i].El, "Rand-Farbe " + i);
        for (int i = 0; i < Widths.Length; i++) Raise(_sizes[i].El, "Stärke " + i);
        Raise(_parts[2]!.B, "wieder Füllung");
        DragFrom(_parts[2]!, 2, 0); DragTo(_parts[2]!, 2, 60);
        log.AppendLine($"  Füllung ziehen: {_fillA:0.00}");
        for (int i = 0; i < Colors.Length; i++) Raise(_swatches[i].El, "Füllung-Farbe " + i);
        Raise(_swatches[2].El, "Füllung Grün");
        Raise(swap, "tauschen");
        Raise(_none.El, "keine Füllung");
        Raise(swap, "tauschen ohne Füllung");
        Over(false); Settle(true);
        log.AppendLine($"  Maus weg: mittig={_centred} slide={_slide.X:0}{(_centred ? "" : " FEHLER")}{Check()}");
        Over(true);
        rx = ScreenX(rb);
        Raise(_parts[2]!.B, "Füllung zu, Maus auf der Leiste");
        Same("Werkzeug", rx, ScreenX(rb));
        Raise(rb, "Rechteck schließt");
        Raise(_toolBtns[Tool.Ellipse].B, "klick Kreis");
        Raise(_toolBtns[Tool.Ellipse].B, "nochmal Kreis");
        Snap("4-kreis");
        Raise(_parts[1]!.B, "Kreis Rand");
        Snap("5-kreis-rand");
        Raise(_parts[1]!.B, "Rand wieder zu");
        foreach (var (t, (tb, _, _)) in _toolBtns) { Raise(tb, "Werkzeug " + t); if (_tool != t) log.AppendLine("  FEHLER: nicht gewählt"); }

        // ---- Auswählen: known objects, then everything that can be done with them
        log.AppendLine("--- Auswählen");
        void Is(string what, bool ok) => log.AppendLine($"  {what}: {(ok ? "ok" : "FEHLER")}");
        T At<T>(int id) where T : Op => (T)Scene().First(x => x.Id == id).Op;
        void ClickAt(double x, double y, bool add = false) { SelDown(new Point(x, y), add); SelUp(); Settle(); }
        void DragBy(double x, double y, double x2, double y2) { SelDown(new Point(x, y), false); for (int i = 1; i <= 4; i++) SelMove(new Point(x + (x2 - x) * i / 4, y + (y2 - y) * i / 4)); SelUp(); Settle(); }
        Color Pixel(int x, int y) { var px = new byte[4]; new System.Windows.Media.Imaging.CroppedBitmap(new System.Windows.Media.Imaging.FormatConvertedBitmap(Render(), PixelFormats.Bgra32, null, 0), new Int32Rect(x, y, 1, 1)).CopyPixels(px, 4, 0); return Color.FromRgb(px[2], px[1], px[0]); }
        _ops.Clear(); _done = 0; Rebuild();
        SetTool(Tool.Arrow); _color = _lastColor = 0; _size = _lastSize = 1; _inkA = _lastInkA = 1; _strokeA = _lastStrokeA = 1; _fillA = _lastFillA = .5; _fill = _lastFill = -1;
        double lw = W;
        Push(new StrokeOp([new Point(50, 300), new Point(150, 300), new Point(250, 300)], Colors[0], lw, false));                  // 0
        Push(new ShapeOp(Tool.Arrow, new Point(50, 400), new Point(250, 400), Colors[0], lw));                                     // 1
        Push(new ShapeOp(Tool.Rect, new Point(350, 260), new Point(550, 400), Colors[0], lw));                                     // 2
        Push(new ShapeOp(Tool.Ellipse, new Point(620, 260), new Point(760, 400), Colors[0], lw, 1, Colors[3], .5));                // 3
        Push(new TextOp(new Point(400, 310), "Text", Colors[0], TextSizes[1] / _k));                                               // 4
        Push(new PixelOp(new Int32Rect(40, 60, 200, 50), Pixelate(new Int32Rect(40, 60, 200, 50))));                               // 5
        Over(false);
        Raise(_toolBtns[Tool.Select].B, "Auswählen");
        Is("nichts gewählt, Leiste zu", _sel.Count == 0 && !_barOpen);
        ClickAt(150, 303); Is("Strich angeklickt", _sel.SequenceEqual([0]) && _barOpen && _act == 1 && _centred && Check() == "");
        Snap("6-strich");
        Raise(_swatches[2].El, "  Strich grün");
        Is("Strich ist grün, Schritt dazu", At<StrokeOp>(0).C == Colors[2] && _done == 7 && Pixel(150, 300) == Colors[2]);
        Raise(_sizes[2].El, "  Strich dick");
        Is("Strich ist dick", Math.Abs(At<StrokeOp>(0).W - Widths[2] / _k) < .001 && _size == 2);
        int steps = _done;
        DragFrom(_parts[1]!, 1, 100); for (int x = 95; x >= 50; x -= 5) DragTo(_parts[1]!, 1, x);
        Is($"Deckkraft {At<StrokeOp>(0).CA:0.00}, ein Schritt", At<StrokeOp>(0).CA < .7 && _done == steps + 1 && Math.Abs(At<StrokeOp>(0).CA - LineA) < .001);
        Undo(); Is("zurück: Deckkraft", At<StrokeOp>(0).CA == 1 && LineA == 1 && _sel.Count == 1);
        Undo(); Undo(); Is("zurück: rot", At<StrokeOp>(0).C == Colors[0] && _color == 0);
        Redo(); Is("vor: grün", At<StrokeOp>(0).C == Colors[2] && _color == 2);
        ClickAt(150, 400); Is("Pfeil statt Strich", _sel.SequenceEqual([1]) && _color == 0);
        ClickAt(150, 300, true); Is("Umschalt nimmt dazu", _sel.SequenceEqual([1, 0]));
        Raise(_swatches[3].El, "  beide blau");
        Is("beide blau", At<StrokeOp>(0).C == Colors[3] && At<ShapeOp>(1).C == Colors[3]);
        ClickAt(150, 300, true); Is("Umschalt nimmt heraus", _sel.SequenceEqual([1]));
        ClickAt(420, 325); Is("Text im Rechteck", _sel.SequenceEqual([4]));
        Raise(_swatches[1].El, "  Text gelb"); Is("Text gelb", At<TextOp>(4).C == Colors[1]);
        Raise(_sizes[2].El, "  Text groß"); Is("Text groß", Math.Abs(At<TextOp>(4).Size - TextSizes[2] / _k) < .001);
        ClickAt(530, 380); Is("leeres Rechteck von innen, Rand und Füllung", _sel.SequenceEqual([2]) && _act == 1 && _fill == -1 && _parts[2]!.B.Visibility == Visibility.Visible && Check() == "");
        Snap("7-rechteck");
        Raise(_parts[2]!.B, "  Füllung"); Raise(_swatches[2].El, "  Füllung grün");
        Is("Füllung grün", At<ShapeOp>(2) is { } r2 && r2.F == Colors[2] && r2.C == Colors[0]);
        Raise(swap, "tauschen der Auswahl"); Is("getauscht", At<ShapeOp>(2) is { } r3 && r3.F == Colors[0] && r3.C == Colors[2] && _color == 2 && _fill == 0);
        Raise(_none.El, "  keine Füllung"); Is("keine Füllung", At<ShapeOp>(2).F == null);
        ClickAt(690, 330); Is("Kreis, Füllung noch offen", _sel.SequenceEqual([3]) && _act == 2 && _fill == 3);
        ClickAt(150, 300); Is("zurück zum Strich: Farbe", _act == 1 && _sel.SequenceEqual([0]) && Check() == "");
        Raise(_parts[1]!.B, "  Farbe zu: Werkzeuge wieder da"); Is("Werkzeuge da, Auswahl bleibt", _act == 0 && _barOpen && _sel.Count == 1);
        Snap("8-werkzeuge");
        Raise(_parts[1]!.B, "  Farbe auf");
        ClickAt(100, 80); Is("Verpixelt: nur der Papierkorb", _sel.SequenceEqual([5]) && _act == 0 && !_places.X.ContainsKey(_pill) && _places.X.ContainsKey(_trash) && Check() == "");
        Snap("9-pixel");
        DragBy(100, 80, 100, 130); Is("Verpixelt verschoben, neu gerechnet", At<PixelOp>(5).R is { X: 40, Y: 110 } && _ops[^1] is EditOp);
        DragBy(150, 300, 190, 220); Is("Strich verschoben", At<StrokeOp>(0).Pts[0] == new Point(90, 220) && _sel.SequenceEqual([0]));
        Undo(); Is("zurück: Strich am Platz", At<StrokeOp>(0).Pts[0] == new Point(50, 300));
        SelDown(new Point(150, 300), false); SelMove(new Point(200, 350)); Is("Esc beim Ziehen", SelKey(System.Windows.Input.Key.Escape, ModifierKeys.None) && At<StrokeOp>(0).Pts[0] == new Point(50, 300) && _draft == null && _sel.Count == 1);
        DragBy(20, 440, 300, 280); Is("Rahmen: Strich und Pfeil", _sel.Order().SequenceEqual([0, 1]));
        DragBy(345, 450, 560, 390); Is("Rahmen berührt nur das Rechteck", _sel.SequenceEqual([2]));
        SelDown(new Point(20, 440), false); SelMove(new Point(300, 280)); Snap("10-rahmen"); SelUp(); Settle();
        steps = _done;
        Raise(_trash.El, "  Papierkorb"); Is("gelöscht, Leiste zu", Scene().Count == 4 && _sel.Count == 0 && !_barOpen && _done == steps + 1 && Pixel(150, 300) != Colors[3]);
        Undo(); Settle(); Is("zurück: wieder da", Scene().Count == 6 && Pixel(150, 300) == Colors[3]);
        SelKey(System.Windows.Input.Key.A, ModifierKeys.Control); Settle(); Is("Strg A", _sel.Count == 6 && Check() == "");
        Snap("11-alle");
        SelKey(System.Windows.Input.Key.Delete, ModifierKeys.None); Settle(); Is("Entf löscht alles", Scene().Count == 0 && !_barOpen);
        Undo(); ClickAt(690, 330); Raise(_toolBtns[Tool.Select].B, "Werkzeug nochmal: Auswahl weg"); Is("Auswahl weg", _sel.Count == 0 && !_barOpen);
        ClickAt(690, 330); SetTool(Tool.Arrow); Settle();
        Is("Zeichenfarbe unverändert", _color == 0 && _size == 1 && _fill == -1 && _inkA == 1 && _strokeA == 1 && _fillA == .5 && _lastColor == 0 && _lastFill == -1 && _lastTool == Tool.Arrow && _sel.Count == 0 && Check() == "");
        Push(new CropOp(new Int32Rect(300, 200, 500, 250))); SetTool(Tool.Select); ClickAt(690, 330); Is("nach dem Zuschneiden", _sel.SequenceEqual([3]));
        SelMove(new Point(400, 325)); Snap("12-zuschnitt");

        // Nummern
        SetTool(Tool.Arrow);
        _ops.Clear(); _done = 0; Layout(); Rebuild();
        Over(false); Settle(true);
        Raise(_toolBtns[Tool.Number].B, "Nummern");
        string Nums() => string.Join(" ", Scene().Select(x => x.Op).OfType<NumOp>().Select(n => n.N));
        for (int i = 0; i < 3; i++) Push(NumNow(new Point(150 + i * 120, 300)));
        Is("Nummern zählen hoch: " + Nums(), Nums() == "1 2 3" && Pixel(138, 300) == Colors[0]);
        Undo(); Push(NumNow(new Point(390, 300))); Is("nach Rückgängig wieder die 3", Nums() == "1 2 3");
        _color = 1; Push(NumNow(new Point(510, 300))); _color = 4; Push(NumNow(new Point(630, 300))); _color = 0;
        for (int i = 6; i <= 12; i++) Push(NumNow(new Point(150 + (i - 6) * 90, 400)));
        Snap("13-nummern");
        // through the mouse: it springs up once, and goes on springing when let go
        _a = new Point(700, 500); _pts = [_a]; _drawing = true; SpringUp(); Preview(_a);
        Wait(10);
        double k0 = _pop!.ScaleX;
        Wait(30); Preview(new Point(704, 500));
        double k1 = ((ScaleTransform)_live!.RenderTransform).ScaleX;
        Push(NumNow(new Point(704, 500)));
        if (_live != null) { _paper.Children.Remove(_live); _live = null; }
        _drawing = false;
        var sprung = _els[Scene()[^1].Id];
        double k2 = ((ScaleTransform)sprung.RenderTransform).ScaleX;
        Wait(450);
        Is($"Nummer ploppt auf ({k0:0.00} → {k1:0.00} → {k2:0.00} → {((ScaleTransform)sprung.RenderTransform).ScaleX:0.00})", k0 < .8 && k1 > k0 && k2 >= k1 - .01 && ((ScaleTransform)sprung.RenderTransform).ScaleX == 1 && _pop == null);
        Undo();
        SetTool(Tool.Select); ClickAt(270, 300); Is("Nummer gewählt", _sel.Count == 1 && At<NumOp>(_sel[0]).N == 2);
        Raise(_swatches[2].El, "  Nummer grün"); Raise(_sizes[2].El, "  Nummer groß");
        Is("Nummer ist grün und groß", At<NumOp>(_sel[0]) is { } no && no.C == Colors[2] && Math.Abs(no.D - TextSizes[2] * 1.5 / _k) < .001);
        DragBy(270, 300, 270, 220); Is("Nummer verschoben", At<NumOp>(_sel[0]).At == new Point(270, 220));
        DeletePicked(); Settle(); Is("gelöscht, die anderen behalten ihre Zahl: " + Nums(), Nums() == "1 3 4 5 6 7 8 9 10 11 12" && NumNow(default).N == 13);

        // Textmodus, letter by letter
        _ops.Clear(); _done = 0; Layout(); Rebuild(); SetTool(Tool.Arrow);
        for (int i = 0; i < 300 && _read == null; i++) Wait(20);
        SetTool(Tool.Read); Settle();
        var word = _text.Words.FirstOrDefault(v => v.Text.StartsWith("Benutzername"));
        Is("Text erkannt", word != null);
        if (word != null)
        {
            double wy = word.R.Y + word.R.Height / 2;
            _text.Down(new Point(word.Cuts[2] + .5, wy), 1, false, 1 / _k); _text.Drag(new Point(word.Cuts[7] + .5, wy)); _text.Up(); ShowMarked();
            Is("Buchstaben markiert: " + _text.Text, _text.Text == "nutze" && _textText.Text == "Auswahl kopieren");
            Snap("14-buchstaben");
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "log.txt"), log.ToString());
    }
#endif
}
