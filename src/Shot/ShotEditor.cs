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

/// <summary>
/// „Bearbeiten“ (right click on the corner card, or the button in the big view), in Blink's look (design 6.4): the
/// screenshot big in the middle, Blink's small island at the top looking down at it; under it a black capsule with
/// round buttons – Rückgängig, Wiederholen, Auswählen (see ShotEditor.Select.cs), Stift, Marker, Pfeil, Rechteck, Kreis, Text, Verpixeln, Zuschneiden,
/// Textmodus – whose names come as small bubbles; the chosen tool carries a dot in its colour, clicking it again (or a
/// right click) slides its colours, sizes and opacity out in the same bar – for Rechteck and Kreis „Rand ⇄ Füllung“
/// (see ShotEditor.Shapes.cs). Above the picture: ✕ on the left, Textmodus, Als Kopie and the
/// blue Fertig on the right.
/// Everything is kept as a list of steps over the untouched picture (so Rückgängig is exact) and drawn into a new
/// picture only at the end. „Fertig“ (Enter) puts it in the place of the original (history and clipboard),
/// „Als Kopie“ keeps the original and adds the edited one. Nothing is written to the disk.
/// Textmodus (K, or the Text button): text is marked letter by letter like in a document – drag, double click a word, three clicks
/// the line, Strg + A all – and copied with Strg + C or „Auswahl kopieren“; Esc drops the marking, then leaves it.
/// Keys: V Auswählen, P Stift, M Marker, A Pfeil, R Rechteck, O Kreis, T Text, N Nummern, B Verpixeln, C Zuschneiden, K Textmodus,
/// X tauscht Rand und Füllung, Strg + Z / Strg + Y,
/// Umschalt keeps squares, circles and 45° arrows. Esc: with changes twice.
/// </summary>
internal sealed partial class ShotEditor : Window
{
    private enum Tool { Pen, Marker, Arrow, Rect, Ellipse, Text, Number, Pixel, Crop, Read, Select }

    private abstract record Op;
    private sealed record StrokeOp(Point[] Pts, Color C, double W, bool Marker, double CA = 1) : Op;
    private sealed record ShapeOp(Tool Kind, Point A, Point B, Color C, double W, double CA = 1, Color? F = null, double FA = 1) : Op;
    private sealed record TextOp(Point At, string Text, Color C, double Size) : Op;
    /// <summary>1, 2, 3 … in a circle; At is its middle, D how wide it is</summary>
    private sealed record NumOp(Point At, int N, Color C, double D, double CA = 1) : Op;
    private sealed record PixelOp(Int32Rect R, BitmapSource Pic) : Op;
    private sealed record CropOp(Int32Rect R) : Op;

    private static readonly Color[] Colors = [C("#FF453A"), C("#FFD60A"), C("#30D158"), C("#0A84FF"), C("#FFFFFF"), C("#000000")];
    private static readonly double[] Widths = [2.5, 5, 9];      // on screen (DIP); in the picture divided by the zoom
    private static readonly double[] TextSizes = [16, 24, 38];
    private static Tool _lastTool = Tool.Arrow;
    private static int _lastColor, _lastSize = 1;

    private readonly ClipStore _store;
    private readonly ClipEntry _entry;
    private readonly BitmapSource _img;
    private readonly nint _mon;
    private readonly Native.RECT _work;
    private readonly double _s, _maxW, _maxH;
    private readonly int _iw, _ih;
    private readonly List<Op> _ops = [];
    private int _done;
    private Tool _tool, _before;
    private int _color, _size;

    private readonly Canvas _host, _paper;
    private readonly Border _back, _frame, _island;
    private readonly Grid _top, _capWrap;
    private readonly Tips _tips = new(.12);
    private readonly Dictionary<Tool, (Border B, SolidColorBrush Fg, Ellipse Dot)> _toolBtns = [];
    private readonly Lens _lens = new();
    private readonly Eyes _eyes = new(9, 16, 5.5, 6.2, 10, island: true);
    private readonly Grid _board;
    private readonly Border _undo, _redo, _cancel;
    private readonly TextBlock _cancelText, _textText;
    private readonly Border _cancelRoom, _cancelRed, _textBtn, _copyBtn, _doneBtn;
    private readonly EllipseGeometry _cancelFill = new(new Point(16, 16), 0, 0);
    private readonly System.Windows.Threading.DispatcherTimer _cancelSay = new() { Interval = TimeSpan.FromSeconds(.6) };
    private bool _asking;
    private double _k;
    private Int32Rect _crop;
    private FrameworkElement? _live;
    private List<Point>? _pts;
    private Point _a;
    private bool _drawing, _closing;
    private TextBox? _typing;
    private Point _typeAt;
    private DateTime _armed = DateTime.MinValue;
    private byte[]? _px;
    private nint _hwnd;
    private readonly System.Diagnostics.Stopwatch _age = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>from: where the picture lies on the screen now (physical px), it grows out of there; corner: that is the corner card</summary>
    public ShotEditor(ClipStore store, ClipEntry entry, BitmapSource img, nint mon, Native.RECT? from = null, bool corner = false)
    {
        (_from, _corner) = (from, corner);
        _store = store;
        _entry = entry;
        _img = img;
        _mon = mon;
        _work = Native.Monitor(mon).rcWork;
        _s = Native.ScaleOf(mon);
        _iw = img.PixelWidth;
        _ih = img.PixelHeight;
        _tool = _before = _lastTool;
        _color = _lastColor;
        _size = _lastSize;
        _maxW = _work.W / _s - 100;
        _maxH = _work.H / _s - 250;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Left = -30000; Top = -30000; Width = 10; Height = 10;
        FontFamily = Font;
        FontSize = 12.5;
        Foreground = White;
        Title = Loc("BlinkClip Edit", "BlinkClip Bearbeiten");

        _back = new Border { Background = B("#B3000000"), Opacity = 0 };

        _paper = new Canvas { Width = _iw, Height = _ih };
        _host = new Canvas { ClipToBounds = true, Background = Brushes.Transparent, Cursor = Cursors.Cross };
        _host.Children.Add(_paper);
        _host.MouseLeftButtonDown += Down;
        _host.MouseMove += MoveTo;
        _host.MouseLeftButtonUp += Up;
        _host.LostMouseCapture += (_, _) => { _text.Up(); if (_drawing) Up(null, null); if (_selDrag != SelDrag.None) SelUp(); };
        _host.MouseLeave += (_, _) => { if (_hover >= 0) { _hover = -1; DrawSel(); } };
        _frame = new Border
        {
            Child = _host, CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Center,
            RenderTransform = new TransformGroup { Children = { _zoom, _shift } },
            Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 12, Direction = 270, Opacity = .45 },
        };

        // ---- Blink's little island at the top: it rests small and looks down at the picture (and after the mouse)
        _island = new Border
        {
            Width = 120, Height = 34, CornerRadius = new CornerRadius(17), Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 0, 0), Child = _eyes.Face, Opacity = 0, IsHitTestVisible = false,
            RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { _eyes.Body, _drop } },
            Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Direction = 270, Opacity = .3 },
        };

        // ---- above the picture: ✕ on the left; Textmodus, Als Kopie and Fertig on the right
        _cancelText = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        _cancelRoom = new Border { Width = 0, ClipToBounds = true, Child = _cancelText };
        _cancelRed = new Border { Background = B("#F0382D"), CornerRadius = new CornerRadius(16), Clip = _cancelFill };
        var xInk = new SolidColorBrush(System.Windows.Media.Colors.White);
        var xIco = new Symbol(Icons.X, 15, xInk) { Margin = new Thickness(8.5, 0, 8.5, 0) };
        var xsp = new StackPanel { Orientation = Orientation.Horizontal };
        xsp.Children.Add(xIco);
        xsp.Children.Add(_cancelRoom);
        var xg = new Grid();
        xg.Children.Add(_cancelRed);
        xg.Children.Add(xsp);
        _cancel = new Border { Height = 32, MinWidth = 32, CornerRadius = new CornerRadius(16), Child = xg, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left };
        _ = new Knob(_cancel, xIco, null, xInk, XBack.Color, xInk.Color, Cancel);
        _cancel.MouseEnter += (_, _) => { CancelRed(true); if (!_asking) _cancelSay.Start(); };
        _cancel.MouseLeave += (_, _) => { _cancelSay.Stop(); if (!_asking) { CancelSay(null); CancelRed(false); } };
        _cancelSay.Tick += (_, _) => { _cancelSay.Stop(); HideTip(); CancelSay(Loc("Cancel", "Abbrechen")); };
        Closed += (_, _) => _cancelSay.Stop();
        Tip(_cancel, Loc("Close", "Schließen"), "Esc");

        _textBtn = Btn(Icons.Scan, Loc("Reading text …", "Text wird gelesen …"), TextButton, Ghost, out _textText);
        _textBtn.Opacity = .5;
        Tip(_textBtn, Loc("Text mode: select and copy text", "Textmodus: Text markieren und kopieren"), "K");
        _copyBtn = Btn(Icons.Copy, Loc("As copy", "Als Kopie"), () => Finish(true), Surface2, out _);
        Tip(_copyBtn, Loc("Keeps the original and adds the edited image", "Das Original bleibt, das bearbeitete Bild kommt dazu"), null);
        _doneBtn = Btn(Icons.Check, Loc("Done", "Fertig"), () => Finish(false), Blue, out _, bold: true);
        Knob.Of(_doneBtn)!.Fills(Parts.Green.Color, Knob.GreenInk);
        Tip(_doneBtn, Loc("Replaces the original", "Ersetzt das Original"), "Enter");
        var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        right.Children.Add(_textBtn);
        right.Children.Add(_copyBtn);
        right.Children.Add(_doneBtn);
        _top = new Grid { Margin = new Thickness(0, 0, 0, 14), HorizontalAlignment = HorizontalAlignment.Center, Opacity = 0, RenderTransform = new TranslateTransform() };
        _top.Children.Add(_cancel);
        _top.Children.Add(right);

        // ---- under the picture: the black capsule with round tool buttons (names come as a small bubble)
        _undo = IconBtn(Icons.Undo, Undo);
        Tip(_undo, Loc("Undo", "Rückgängig"), Loc("Ctrl Z", "Strg Z"));
        _redo = IconBtn(Icons.Redo, Redo);
        Tip(_redo, Loc("Redo", "Wiederholen"), Loc("Ctrl Y", "Strg Y"));
        BuildShapeBar(
            ToolBtn(Tool.Select, Icons.Pointer, Loc("Select", "Auswählen"), "V"),
            ToolBtn(Tool.Pen, Icons.Pencil, Loc("Pen", "Stift"), "P"),
            ToolBtn(Tool.Marker, Icons.Highlight, "Marker", "M"),
            ToolBtn(Tool.Arrow, Icons.ArrowUpRight, Loc("Arrow", "Pfeil"), "A"),
            ToolBtn(Tool.Rect, Icons.Square, Loc("Rectangle", "Rechteck"), "R"),
            ToolBtn(Tool.Ellipse, Icons.Circle, Loc("Circle", "Kreis"), "O"),
            ToolBtn(Tool.Text, Icons.Letter, "Text", "T"),
            ToolBtn(Tool.Number, Icons.Number, Loc("Numbers", "Nummern"), "N"),
            ToolBtn(Tool.Pixel, Icons.Pixels, Loc("Pixelate", "Verpixeln"), "B"),
            ToolBtn(Tool.Crop, Icons.Crop, Loc("Crop", "Zuschneiden"), "C"),
            ToolBtn(Tool.Read, Icons.Scan, Loc("Text mode", "Textmodus"), "K"));
        _capWrap = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0), Opacity = 0, RenderTransform = new TranslateTransform() };
        _capWrap.Children.Add(_stage);

        var middle = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 30, 0, 0) };
        middle.Children.Add(_top);
        middle.Children.Add(_frame);
        middle.Children.Add(_capWrap);
        var root = _board = new Grid();
        root.Children.Add(_back);
        root.Children.Add(_island);
        root.Children.Add(middle);
        root.Children.Add(_tips);
        root.SetValue(Tips.LayerProperty, _tips);
        Content = root;
        PreviewMouseMove += (_, e) => BarMouse(e.GetPosition(_stage));
        MouseLeave += (_, _) => BarMouse(new Point(-9999, -9999));

        Layout();
        Rebuild();
        Paint();
        LoadText();

        PreviewKeyDown += Key;
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.ToolWindow(_hwnd);
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _work.Left, _work.Top, _work.W, _work.H, 0);
        };
        Deactivated += (_, _) =>
        {
            // right after opening Windows may hand the focus back: take it again (it never closes by itself)
            if (!_closing && _age.ElapsedMilliseconds < 700) Dispatcher.BeginInvoke(() => Native.ForceForeground(_hwnd));
        };
        Loaded += (_, _) =>
        {
            Native.ForceForeground(_hwnd);
            Activate();
            Focus();
            Enter();
        };
    }

    // ------------------------------------------------------------------ the bar

    private static readonly SolidColorBrush Ghost = B("#1AFFFFFF"), XBack = B("#24FFFFFF"), Dim = B("#AEAEB2");

    private static FrameworkElement Sep() => new Rectangle { Width = 1, Height = 22, Fill = B("#29FFFFFF"), Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>a click that gives in a little under the finger (springs back)</summary>
    private static void Click(Border b, Action click)
    {
        var sc = new ScaleTransform(1, 1);
        b.RenderTransform = sc;
        b.RenderTransformOrigin = new Point(.5, .5);
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; Press(sc, .92); };
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; Press(sc, 1); if (b.Opacity > .5) click(); };
        b.MouseLeave += (_, _) => Press(sc, 1);
    }

    private static void Press(ScaleTransform sc, double to)
    {
        var a = new DoubleAnimation(to, S(to < 1 ? .1 : .3)) { EasingFunction = to < 1 ? Bezier.Standard : Bezier.Springy };
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    /// <summary>a 32 px capsule button with symbol and name (above the picture)</summary>
    private static Border Btn(string icon, string text, Action click, SolidColorBrush normal, out TextBlock label, bool bold = false)
    {
        var ink = new SolidColorBrush(System.Windows.Media.Colors.White);
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var ico = new Symbol(icon, 15, ink);
        sp.Children.Add(ico);
        label = new TextBlock { Text = text, FontSize = 12.5, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = ink, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(label);
        var b = new Border { Height = 32, Padding = new Thickness(12, 0, 14, 0), CornerRadius = new CornerRadius(16), Child = sp, Cursor = Cursors.Hand, Margin = new Thickness(8, 0, 0, 0) };
        _ = new Knob(b, ico, label, ink, normal.Color, ink.Color, click);
        return b;
    }

    /// <summary>a round 40 px symbol button in the capsule (Rückgängig, Wiederholen, Löschen)</summary>
    private Border IconBtn(string icon, Action click, Color? ink = null)
    {
        var fg = new SolidColorBrush(ink ?? Dim.Color);
        var ico = new Symbol(icon, 18, fg);
        var b = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = ico, Margin = new Thickness(1, 0, 1, 0) };
        _ = new Knob(b, ico, null, fg, null, ink ?? System.Windows.Media.Colors.White, click, _lens);
        return b;
    }

    // ---- the ✕: red runs out from the symbol, after a moment it says „Abbrechen“

    private void CancelRed(bool on)
    {
        double r = on ? 24 : 0, now = on ? _cancelFill.RadiusX : Math.Max(24, _cancel.ActualWidth - 15);
        var a = new DoubleAnimation(now, r, S(on ? .38 : .28)) { EasingFunction = new CubicEase { EasingMode = on ? EasingMode.EaseOut : EasingMode.EaseIn } };
        // filled: from now on it covers whatever width the word needs
        if (on) a.Completed += (_, _) => { if (_cancel.IsMouseOver || _asking) CancelFull(); };
        _cancelFill.BeginAnimation(EllipseGeometry.RadiusXProperty, a);
        _cancelFill.BeginAnimation(EllipseGeometry.RadiusYProperty, a);
    }

    private void CancelFull()
    {
        foreach (var p in new[] { EllipseGeometry.RadiusXProperty, EllipseGeometry.RadiusYProperty }) _cancelFill.BeginAnimation(p, new DoubleAnimation(400, S(0)));
    }

    private void CancelSay(string? word)
    {
        double w = 0;
        if (word != null)
        {
            _cancelText.Text = word;
            _cancelText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            w = _cancelText.DesiredSize.Width + 13;
            CancelFull();
        }
        _cancelRoom.BeginAnimation(WidthProperty, new DoubleAnimation(w, S(.34)) { EasingFunction = new Bezier(.3, 1.15, .4, 1) });
        _cancelText.BeginAnimation(OpacityProperty, new DoubleAnimation(word != null ? 1 : 0, S(.18)));
    }

    private static bool HasColor(Tool t) => t <= Tool.Number;

    private Border ToolBtn(Tool t, string icon, string name, string key)
    {
        var fg = new SolidColorBrush(Dim.Color);
        // the chosen tool carries a dot in the current colour
        var dot = new Ellipse { Width = 5, Height = 5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 4), Opacity = 0, IsHitTestVisible = false };
        var g = new Grid();
        var ico = new Symbol(icon, 18, fg);
        g.Children.Add(ico);
        g.Children.Add(dot);
        if (IsShape(t)) g.Children.Add(Pair(t));
        var b = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = g, Margin = new Thickness(1, 0, 1, 0) };
        _ = new Knob(b, ico, null, fg, System.Windows.Media.Colors.Transparent, System.Windows.Media.Colors.White, () =>
        {
            if (t == _tool && HasColor(t)) ToggleBar();
            else if (t == _tool && t == Tool.Select) Pick([]);
            else SetTool(t);
        }, _lens);
        b.MouseRightButtonUp += (_, e) => { e.Handled = true; SetTool(t); OpenBar(); };
        Tip(b, name, key, IsShape(t) ? Loc("Click again: border and fill", "Nochmal klicken: Rand und Füllung") : t == Tool.Number ? Loc("Each click sets the next number · click again: color and size", "Jeder Klick setzt die nächste Zahl · nochmal klicken: Farbe und Größe") : HasColor(t) ? Loc("Click again: color, width and opacity", "Nochmal klicken: Farbe, Stärke und Deckkraft") : t == Tool.Select ? Loc("Click or drag a frame · Del deletes", "Anklicken oder Rahmen ziehen · Entf löscht") : null);
        _toolBtns[t] = (b, fg, dot);
        return b;
    }

    // ------------------------------------------------------------------ the bubbles, the eyes

    private static void Tip(FrameworkElement el, string name, string? key, string? hint = null) => Tips.Give(el, name, key, hint);

    private void HideTip() => _tips.Hide();

    /// <summary>shows which tool, colour and size are chosen, and whether there is something to undo</summary>
    private void Paint()
    {
        var col = new SolidColorBrush(Colors[_color]);
        foreach (var (t, (b, _, dot)) in _toolBtns)
        {
            bool on = t == _tool;
            Knob.Of(b)!.Paint(System.Windows.Media.Colors.Transparent, on ? System.Windows.Media.Colors.White : Dim.Color);
            dot.Fill = col;
            // black would vanish on the grey: it gets a thin light ring
            dot.Stroke = Colors[_color] == System.Windows.Media.Colors.Black ? B("#8CFFFFFF") : null;
            dot.StrokeThickness = .8;
            double want = on && HasColor(t) && !IsShape(t) ? 1 : 0;
            if (dot.Opacity != want || dot.HasAnimatedProperties) dot.BeginAnimation(OpacityProperty, new DoubleAnimation(want, S(.2)));
        }
        PaintShapeBar();
        SpotToTool();
        _undo.Opacity = _done > 0 ? 1 : .35;
        _redo.Opacity = _done < _ops.Count ? 1 : .35;
        _host.Cursor = _tool switch { Tool.Pen or Tool.Marker => Cursors.Pen, Tool.Text => Cursors.IBeam, Tool.Read or Tool.Select => Cursors.Arrow, _ => Cursors.Cross };
        PaintTextButton();
        DrawWords();
    }

    private void SetTool(Tool t)
    {
        CommitText();
        if (t != _tool) { DropDrag(); Pick([]); CloseBar(); }
        if (t != Tool.Crop && t != Tool.Read) _before = t;
        if (t != Tool.Read) _text.Clear();
        // a marker is yellow unless another colour than the red start was chosen
        if (t == Tool.Marker && _tool != Tool.Marker && _color == 0) _color = 1;
        _tool = t;
        if (t != Tool.Crop && t != Tool.Select) _lastTool = t;      // a new picture has nothing to pick yet
        _hover = -1;
        Paint();
        DrawSel();
    }

    // ------------------------------------------------------------------ the picture and its steps

    private IEnumerable<Op> Applied => _ops.Take(_done);

    /// <summary>fits the (cut) picture into the screen; the paper keeps the picture's own pixels as its units</summary>
    private void Layout()
    {
        _crop = Applied.OfType<CropOp>().LastOrDefault()?.R ?? new Int32Rect(0, 0, _iw, _ih);
        _k = Math.Min(1 / _s, Math.Min(_maxW / _crop.Width, _maxH / _crop.Height));
        _host.Width = Math.Max(1, _crop.Width * _k);
        _host.Height = Math.Max(1, _crop.Height * _k);
        var tg = new TransformGroup();
        tg.Children.Add(new TranslateTransform(-_crop.X, -_crop.Y));
        tg.Children.Add(new ScaleTransform(_k, _k));
        _paper.RenderTransform = tg;
        _top.Width = Math.Max(_host.Width, 420);
        RefreshWords();
    }

    private void Rebuild()
    {
        _paper.Children.Clear();
        _paper.Children.Add(new Image { Source = _img, Width = _iw, Height = _ih, Stretch = Stretch.Fill });
        _els.Clear();
        foreach (var (id, op) in Scene()) if (Build(op) is { } el) _paper.Children.Add(_els[id] = el);
        if (_typing != null) _paper.Children.Add(_typing);
        _paper.Children.Add(_fading);
        _paper.Children.Add(_wordLayer);
        _paper.Children.Add(_selLayer);
        DrawWords();
        DrawSel();
    }

    private void Push(Op op)
    {
        _ops.RemoveRange(_done, _ops.Count - _done);
        _ops.Add(op);
        _done++;
        _armed = DateTime.MinValue;
        var was = op is CropOp ? Look() : null;
        if (op is CropOp) { Layout(); _tool = _before; }
        Rebuild();
        if (op is NumOp && _pop != null && Scene() is { Count: > 0 } all && _els.TryGetValue(all[^1].Id, out var num)) Springs(num, _pop);
        _pop = null;
        CheckSel();
        Paint();
        if (was != null) CropMove(was);
    }

    /// <summary>the number under the pressed mouse springs up; the one it becomes when let go goes on from there</summary>
    private ScaleTransform? _pop;

    private static void Springs(FrameworkElement num, ScaleTransform pop) => (num.RenderTransform, num.RenderTransformOrigin) = (pop, new Point(.5, .5));

    private void SpringUp()
    {
        _pop = new ScaleTransform();
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Glide.Run(_pop, p, .3, 1, .32, Glide.Feel);
    }

    private void Undo()
    {
        CommitText();
        if (DropDrag() || _done == 0) return;
        Step(-1);
    }

    private void Redo()
    {
        if (DropDrag() || _done >= _ops.Count) return;
        Step(1);
    }

    private static Brush Br(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    /// <summary>one step as something to draw (in the picture's pixels)</summary>
    private static FrameworkElement? Build(Op op)
    {
        switch (op)
        {
            case StrokeOp s:
            {
                var fig = new PathFigure { StartPoint = s.Pts[0], IsFilled = false };
                var pts = s.Pts.Length > 1 ? s.Pts.Skip(1) : [new Point(s.Pts[0].X + .1, s.Pts[0].Y + .1)];
                fig.Segments.Add(new PolyLineSegment(pts, true) { IsSmoothJoin = true });
                return new Path
                {
                    Data = new PathGeometry([fig]), Stroke = Br(s.C), StrokeThickness = s.Marker ? s.W * 3.2 : s.W, Opacity = (s.Marker ? .42 : 1) * s.CA,
                    StrokeStartLineCap = s.Marker ? PenLineCap.Square : PenLineCap.Round, StrokeEndLineCap = s.Marker ? PenLineCap.Square : PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                };
            }
            case ShapeOp { Kind: Tool.Arrow } a:
                return new Path { Data = ArrowGeo(a.A, a.B, a.W), Stroke = Br(a.C), Fill = Br(a.C), StrokeThickness = a.W, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = a.CA };
            case ShapeOp sh:
            {
                var r = new Rect(sh.A, sh.B);
                Shape el = sh.Kind == Tool.Ellipse ? new Ellipse() : new Rectangle { RadiusX = sh.W * .9, RadiusY = sh.W * .9 };
                el.Width = Math.Max(1, r.Width);
                el.Height = Math.Max(1, r.Height);
                el.Stroke = Br(A(sh.C, sh.CA));
                if (sh.F is { } fc) el.Fill = Br(A(fc, sh.FA));
                el.StrokeThickness = sh.W;
                Canvas.SetLeft(el, r.X);
                Canvas.SetTop(el, r.Y);
                return el;
            }
            case TextOp t:
            {
                var tb = new TextBlock
                {
                    Text = t.Text, FontSize = t.Size, FontFamily = Font, FontWeight = FontWeights.SemiBold, Foreground = Br(A(t.C, 1)), Opacity = t.C.A / 255.0, Padding = new Thickness(2, 0, 2, 0),
                    Effect = A(t.C, 1) == System.Windows.Media.Colors.Black ? null : new DropShadowEffect { BlurRadius = t.Size * .25, ShadowDepth = 0, Opacity = .7, Color = System.Windows.Media.Colors.Black },
                };
                Canvas.SetLeft(tb, t.At.X);
                Canvas.SetTop(tb, t.At.Y);
                return tb;
            }
            case NumOp n:
            {
                var g = new Grid { Width = n.D, Height = n.D, Opacity = n.CA };
                g.Children.Add(new Ellipse { Fill = Br(n.C), Stroke = Br(System.Windows.Media.Colors.White), StrokeThickness = n.C == System.Windows.Media.Colors.White ? 0 : n.D * .07 });
                bool light = .299 * n.C.R + .587 * n.C.G + .114 * n.C.B > 170;
                g.Children.Add(new TextBlock
                {
                    Text = n.N.ToString(), FontSize = n.D * (n.N > 99 ? .4 : n.N > 9 ? .5 : .58), FontFamily = Font, FontWeight = FontWeights.Bold, Foreground = light ? Brushes.Black : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                });
                Canvas.SetLeft(g, n.At.X - n.D / 2);
                Canvas.SetTop(g, n.At.Y - n.D / 2);
                return g;
            }
            case PixelOp p:
            {
                var im = new Image { Source = p.Pic, Width = p.R.Width, Height = p.R.Height, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor);
                Canvas.SetLeft(im, p.R.X);
                Canvas.SetTop(im, p.R.Y);
                return im;
            }
            default:
                return null;
        }
    }

    /// <summary>a line with a filled head at B</summary>
    private static Geometry ArrowGeo(Point a, Point b, double w)
    {
        var v = b - a;
        double len = v.Length;
        if (len < .5) return new LineGeometry(a, b);
        v /= len;
        double head = Math.Min(len * .6, Math.Max(w * 4.2, 10));
        double ang = 27 * Math.PI / 180;
        Vector Rot(Vector u, double t) => new(u.X * Math.Cos(t) - u.Y * Math.Sin(t), u.X * Math.Sin(t) + u.Y * Math.Cos(t));
        var l = b - Rot(v, ang) * head;
        var r = b - Rot(v, -ang) * head;
        var g = new GeometryGroup();
        g.Children.Add(new LineGeometry(a, b - v * head * .7));
        var tri = new PathFigure { StartPoint = b, IsClosed = true, IsFilled = true };
        tri.Segments.Add(new LineSegment(l, true));
        tri.Segments.Add(new LineSegment(r, true));
        g.Children.Add(new PathGeometry([tri]));
        return g;
    }

    /// <summary>the region as big blocks of its mean colour (from the untouched picture)</summary>
    private BitmapSource Pixelate(Int32Rect r)
    {
        if (_px == null)
        {
            var src = new FormatConvertedBitmap(_img, PixelFormats.Bgra32, null, 0);
            _px = new byte[_iw * _ih * 4];
            src.CopyPixels(_px, _iw * 4, 0);
        }
        int block = Math.Clamp((int)Math.Round(Math.Max(r.Width, r.Height) / 14.0), (int)Math.Round(7 * _s), (int)Math.Round(26 * _s));
        var o = new byte[r.Width * r.Height * 4];
        for (int by = 0; by < r.Height; by += block)
            for (int bx = 0; bx < r.Width; bx += block)
            {
                int w = Math.Min(block, r.Width - bx), h = Math.Min(block, r.Height - by);
                long sb = 0, sg = 0, sr = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = ((r.Y + by + y) * _iw + r.X + bx + x) * 4;
                        sb += _px[i]; sg += _px[i + 1]; sr += _px[i + 2];
                    }
                int n = w * h;
                byte cb = (byte)(sb / n), cg = (byte)(sg / n), cr = (byte)(sr / n);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int j = ((by + y) * r.Width + bx + x) * 4;
                        o[j] = cb; o[j + 1] = cg; o[j + 2] = cr; o[j + 3] = 255;
                    }
            }
        var bmp = BitmapSource.Create(r.Width, r.Height, 96, 96, PixelFormats.Bgra32, null, o, r.Width * 4);
        bmp.Freeze();
        return bmp;
    }

    // ------------------------------------------------------------------ drawing with the mouse

    private double W => Widths[_size] / _k;
    private Color Col => Colors[_color];
    private double NumSize => TextSizes[_size] * 1.5 / _k;
    /// <summary>the next number: one more than the highest there is</summary>
    private NumOp NumNow(Point p) => new(p, Scene().Select(x => x.Op).OfType<NumOp>().Select(n => n.N).DefaultIfEmpty().Max() + 1, Col, NumSize, LineA);

    private Point Clamp(Point p) => new(Math.Clamp(p.X, _crop.X, _crop.X + _crop.Width), Math.Clamp(p.Y, _crop.Y, _crop.Y + _crop.Height));

    /// <summary>Umschalt: squares and circles, arrows in 45° steps</summary>
    private Point Constrain(Point a, Point b)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == 0) return b;
        var v = b - a;
        if (_tool == Tool.Arrow)
        {
            double ang = Math.Round(Math.Atan2(v.Y, v.X) / (Math.PI / 4)) * (Math.PI / 4);
            return a + new Vector(Math.Cos(ang), Math.Sin(ang)) * v.Length;
        }
        double d = Math.Max(Math.Abs(v.X), Math.Abs(v.Y));
        return a + new Vector(Math.Sign(v.X) * d, Math.Sign(v.Y) * d);
    }

    private static Int32Rect ToInt(Rect r) => new((int)Math.Floor(r.X), (int)Math.Floor(r.Y), Math.Max(0, (int)Math.Ceiling(r.Right) - (int)Math.Floor(r.X)), Math.Max(0, (int)Math.Ceiling(r.Bottom) - (int)Math.Floor(r.Y)));

    private void Down(object sender, MouseButtonEventArgs e)
    {
        HideTip();
        if (_tool == Tool.Select)
        {
            SelDown(e.GetPosition(_paper), (Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Control)) != 0);
            if (_selDrag != SelDrag.None) _host.CaptureMouse();
            e.Handled = true;
            return;
        }
        SetAct(0);
        if (_typing != null) { CommitText(); return; }
        var p = e.GetPosition(_paper);
        if (_tool == Tool.Read) { WordDown(p, e.ClickCount); e.Handled = true; return; }
        if (_tool == Tool.Text) { StartText(Clamp(p)); e.Handled = true; return; }
        _drawing = true;
        _a = _tool is Tool.Pen or Tool.Marker ? p : Clamp(p);
        _pts = [_a];
        _host.CaptureMouse();
        if (_tool == Tool.Number) SpringUp();
        Preview(_a);
        if (_tool == Tool.Number && _live != null) Glide.Run(_live, OpacityProperty, 0, _live.Opacity, .09, Glide.Soft);
        e.Handled = true;
    }

    private void MoveTo(object sender, MouseEventArgs e)
    {
        if (_tool == Tool.Read)
        {
            var q = e.GetPosition(_paper);
            if (_text.Dragging) { _text.Drag(q); ShowMarked(); }
            else _host.Cursor = _text.Over(q, 1 / _k) ? Cursors.IBeam : Cursors.Arrow;
            return;
        }
        if (_tool == Tool.Select) { SelMove(e.GetPosition(_paper)); return; }
        if (!_drawing || _pts == null) return;
        var p = e.GetPosition(_paper);
        if (_tool is Tool.Pen or Tool.Marker)
        {
            if ((p - _pts[^1]).Length < .8 / _k) return;
            _pts.Add(p);
        }
        Preview(p);
    }

    /// <summary>what is being drawn right now, redrawn on every move</summary>
    private void Preview(Point p)
    {
        if (_live != null) _paper.Children.Remove(_live);
        _live = null;
        var b = Constrain(_a, Clamp(p));
        switch (_tool)
        {
            case Tool.Number:
                _live = Build(NumNow(Clamp(p)));
                if (_live != null && _pop != null) Springs(_live, _pop);
                break;
            case Tool.Pen or Tool.Marker:
                _live = Build(new StrokeOp([.. _pts!], Col, W, _tool == Tool.Marker, LineA));
                break;
            case Tool.Arrow or Tool.Rect or Tool.Ellipse:
                _live = Build(ShapeNow(b));
                break;
            case Tool.Pixel:
            {
                var r = new Rect(_a, b);
                var m = new Rectangle { Width = Math.Max(1, r.Width), Height = Math.Max(1, r.Height), Stroke = White, StrokeThickness = 1.5 / _k, StrokeDashArray = [4, 3], Fill = B("#33FFFFFF") };
                Canvas.SetLeft(m, r.X);
                Canvas.SetTop(m, r.Y);
                _live = m;
                break;
            }
            case Tool.Crop:
            {
                var r = new Rect(_a, b);
                var all = new Rect(_crop.X, _crop.Y, _crop.Width, _crop.Height);
                var shade = new Path { Fill = B("#99000000"), Data = new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { new RectangleGeometry(all), new RectangleGeometry(r) } } };
                var line = new Rectangle { Width = Math.Max(1, r.Width), Height = Math.Max(1, r.Height), Stroke = White, StrokeThickness = 2 / _k };
                Canvas.SetLeft(line, r.X);
                Canvas.SetTop(line, r.Y);
                var c = new Canvas();
                c.Children.Add(shade);
                c.Children.Add(line);
                _live = c;
                break;
            }
        }
        if (_live != null) _paper.Children.Add(_live);
    }

    private void Up(object? sender, MouseButtonEventArgs? e)
    {
        if (_text.Dragging) { _text.Up(); if (_host.IsMouseCaptured) _host.ReleaseMouseCapture(); return; }
        if (_selDrag != SelDrag.None) { SelUp(); return; }
        if (!_drawing || _pts == null) return;
        _drawing = false;
        var p = e?.GetPosition(_paper) ?? _pts[^1];
        if (_host.IsMouseCaptured) _host.ReleaseMouseCapture();
        if (_live != null) _paper.Children.Remove(_live);
        _live = null;
        var b = Constrain(_a, Clamp(p));
        double min = 3 / _k;
        switch (_tool)
        {
            case Tool.Number:
                Push(NumNow(Clamp(p)));
                break;
            case Tool.Pen or Tool.Marker:
                Push(new StrokeOp([.. _pts], Col, W, _tool == Tool.Marker, LineA));
                break;
            case Tool.Arrow or Tool.Rect or Tool.Ellipse:
                if ((b - _a).Length >= min) Push(ShapeNow(b));
                break;
            case Tool.Pixel:
            {
                var r = ToInt(new Rect(_a, b));
                if (r.Width >= 3 && r.Height >= 3) Push(new PixelOp(r, Pixelate(r)));
                break;
            }
            case Tool.Crop:
            {
                var r = ToInt(new Rect(_a, b));
                if (r.Width >= 8 && r.Height >= 8) Push(new CropOp(r));
                break;
            }
        }
        _pts = null;
    }

    // ------------------------------------------------------------------ text

    private void StartText(Point p)
    {
        double size = TextSizes[_size] / _k;
        _typeAt = p;
        var brush = Br(A(Col, LineA));
        _typing = new TextBox
        {
            FontSize = size, FontFamily = Font, FontWeight = FontWeights.SemiBold, Foreground = brush, CaretBrush = Br(Col), Background = B("#26000000"),
            BorderBrush = B("#99FFFFFF"), BorderThickness = new Thickness(1 / _k), Padding = new Thickness(0), MinWidth = 60 / _k, AcceptsReturn = true,
            Margin = new Thickness(-1 / _k),
        };
        Canvas.SetLeft(_typing, p.X);
        Canvas.SetTop(_typing, p.Y);
        _typing.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; DropText(); }
            else if (e.Key == System.Windows.Input.Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; CommitText(); }
        };
        _paper.Children.Add(_typing);
        var box = _typing;
        Dispatcher.BeginInvoke(() => { box.Focus(); Keyboard.Focus(box); }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void DropText()
    {
        if (_typing == null) return;
        _paper.Children.Remove(_typing);
        _typing = null;
        Focus();
    }

    private void CommitText()
    {
        if (_typing == null) return;
        string t = _typing.Text.TrimEnd();
        var c = ((SolidColorBrush)_typing.Foreground).Color;
        double size = _typing.FontSize;
        DropText();
        if (t.Length > 0) Push(new TextOp(_typeAt, t, c, size));
    }

    // ------------------------------------------------------------------ keys and the end

    private void Key(object sender, KeyEventArgs e)
    {
        if (_typing != null) return;
        var mods = Keyboard.Modifiers;
        var k = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        if (_tool == Tool.Select && SelKey(k, mods)) { e.Handled = true; return; }
        if (k == System.Windows.Input.Key.Escape && _act != 0) { e.Handled = true; SetAct(0); return; }
        if (k == System.Windows.Input.Key.Escape && _barOpen) { e.Handled = true; CloseBar(); return; }
        if (k == System.Windows.Input.Key.Escape && _tool == Tool.Read) { e.Handled = true; if (_text.Any) { _text.Clear(); ShowMarked(); } else SetTool(_before); return; }
        if (_tool == Tool.Read && _text.Key(k, mods)) { e.Handled = true; ShowMarked(); return; }
        if (_tool == Tool.Read && mods == ModifierKeys.Control && k == System.Windows.Input.Key.C) { e.Handled = true; CopyText(); return; }
        if (_tool == Tool.Read && mods == ModifierKeys.Control && k == System.Windows.Input.Key.A) { e.Handled = true; _text.All(); ShowMarked(); return; }
        if (k == System.Windows.Input.Key.Escape) { e.Handled = true; if (_drawing) { _drawing = false; _host.ReleaseMouseCapture(); Rebuild(); } else Cancel(); return; }
        if (mods == ModifierKeys.Control && k == System.Windows.Input.Key.Z) { e.Handled = true; Undo(); return; }
        if ((mods == ModifierKeys.Control && k == System.Windows.Input.Key.Y) || (mods == (ModifierKeys.Control | ModifierKeys.Shift) && k == System.Windows.Input.Key.Z)) { e.Handled = true; Redo(); return; }
        if (k == System.Windows.Input.Key.Enter && mods == ModifierKeys.None) { e.Handled = true; Finish(false); return; }
        if (mods != ModifierKeys.None) return;
        if (k == System.Windows.Input.Key.X && IsShape(Face)) { e.Handled = true; Swap(); return; }
        Tool? t = k switch
        {
            System.Windows.Input.Key.P => Tool.Pen, System.Windows.Input.Key.M => Tool.Marker, System.Windows.Input.Key.A => Tool.Arrow,
            System.Windows.Input.Key.R => Tool.Rect, System.Windows.Input.Key.O => Tool.Ellipse, System.Windows.Input.Key.T => Tool.Text,
            System.Windows.Input.Key.N => Tool.Number, System.Windows.Input.Key.B => Tool.Pixel, System.Windows.Input.Key.C => Tool.Crop, System.Windows.Input.Key.K => Tool.Read, System.Windows.Input.Key.V => Tool.Select, _ => null,
        };
        if (t is { } tool) { e.Handled = true; SetTool(tool); }
    }

    // ------------------------------------------------------------------ the text mode (K)

    private readonly Canvas _wordLayer = new() { IsHitTestVisible = false };
    /// <summary>the recognized words inside the cut picture, in reading order (boxes in the picture's pixels)</summary>
    private readonly LiveText _text = new();
    private ShotText.Result? _read;

    private async void LoadText()
    {
        var r = await ShotText.Read(_img);
        if (_closing) return;
        _read = r;
        if (r.Lines.Count == 0) Tip(_textBtn, Loc("No text was found in this image", "In diesem Bild wurde kein Text erkannt"), null);
        RefreshWords();
        Paint();
    }

    private void RefreshWords()
    {
        _text.Load([]);
        if (_read == null) return;
        var crop = new Rect(_crop.X, _crop.Y, _crop.Width, _crop.Height);
        _text.Load(_read.Lines.SelectMany((l, li) => l.Words.Where(w => crop.Contains(new Point(w.Box.X + w.Box.Width / 2, w.Box.Y + w.Box.Height / 2))).Select(w => (w.Text, li, w.Box, w.Cuts))));
    }

    /// <summary>the pill button: outside the text mode it opens it, inside it copies (the marking, or all)</summary>
    private void TextButton()
    {
        if (_read == null) return;
        if (_tool != Tool.Read) { if (_text.Words.Count > 0) SetTool(Tool.Read); return; }
        CopyText();
    }

    private void PaintTextButton()
    {
        if (_read == null) { _textText.Text = Loc("Reading text …", "Text wird gelesen …"); _textBtn.Opacity = .5; return; }
        bool any = _text.Words.Count > 0;
        _textBtn.Opacity = any ? 1 : .5;
        bool on = _tool == Tool.Read;
        Knob.Of(_textBtn)!.Paint((on ? Blue : Ghost).Color, System.Windows.Media.Colors.White);
        if (!any) Tip(_textBtn, Loc("No text was found in this image", "In diesem Bild wurde kein Text erkannt"), null);
        else if (on) Tip(_textBtn, Loc("Copies the selected text, or all of it", "Kopiert den markierten Text, ohne Markierung alles"), Loc("Ctrl C", "Strg C"), Loc("Drag, double click = word, triple = line", "Ziehen, Doppelklick = Wort, dreifach = Zeile"));
        else Tip(_textBtn, Loc("Text mode: select and copy text", "Textmodus: Text markieren und kopieren"), "K");
        _textText.Text = !any ? Loc("No text", "Kein Text") : !on ? Loc("Text mode", "Textmodus") : _text.Any ? Loc("Copy selection", "Auswahl kopieren") : Loc("Copy all", "Alles kopieren");
    }

    /// <summary>in the text mode every line is softly marked, the chosen words strongly (like a text selection)</summary>
    private void DrawWords()
    {
        _wordLayer.Children.Clear();
        if (_tool != Tool.Read || _text.Words.Count == 0) return;
        foreach (var r in _text.Boxes(0, _text.Full.Length, 3 / _k, 2 / _k)) _wordLayer.Children.Add(Box(r, "#2E0A84FF"));
        if (_text.Any) foreach (var r in _text.Boxes(_text.Lo, _text.Hi, 3 / _k, 2 / _k)) _wordLayer.Children.Add(Box(r, "#8C0A84FF"));
    }

    private Border Box(Rect r, string fill)
    {
        var b = new Border { Width = r.Width, Height = r.Height, CornerRadius = new CornerRadius(3 / _k), Background = B(fill) };
        Canvas.SetLeft(b, r.X);
        Canvas.SetTop(b, r.Y);
        return b;
    }

    private void WordDown(Point p, int clicks)
    {
        _text.Down(p, clicks, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), 1 / _k);
        if (_text.Dragging) _host.CaptureMouse();
        ShowMarked();
    }

    private void ShowMarked()
    {
        DrawWords();
        PaintTextButton();
    }

    /// <summary>the marked words (or, with nothing marked, all in the cut picture); with the picture as it is now</summary>
    private void CopyText()
    {
        if (_text.Words.Count == 0) return;
        CommitText();
        _store.AddText(_text.Text, Loc("Text from screenshot", "Text aus Screenshot"), _done > 0 ? Render() : _img);
        Knob.Of(_textBtn)!.Done(Loc("Copied", "Kopiert"), 1.4);
        _eyes.Glad();
    }

    /// <summary>Abbrechen / Esc: with changes it asks once („Verwerfen?“), then closes</summary>
    private void Cancel()
    {
        if (_done > 0 && DateTime.Now - _armed > TimeSpan.FromSeconds(3))
        {
            _armed = DateTime.Now;
            _asking = true;
            _cancelSay.Stop();
            HideTip();
            CancelSay(Loc("Discard?", "Verwerfen?"));
            var back = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            back.Tick += (_, _) =>
            {
                back.Stop();
                _asking = false;
                if (_cancel.IsMouseOver) CancelSay(Loc("Cancel", "Abbrechen")); else { CancelSay(null); CancelRed(false); }
            };
            back.Start();
            return;
        }
        Leave(null);
    }

    /// <summary>draws the picture with all steps at its full size (then cut)</summary>
    private BitmapSource Render()
    {
        var c = new Canvas { Width = _iw, Height = _ih };
        c.Children.Add(new Image { Source = _img, Width = _iw, Height = _ih, Stretch = Stretch.Fill });
        foreach (var (_, op) in Scene()) if (Build(op) is { } el) c.Children.Add(el);
        c.Measure(new Size(_iw, _ih));
        c.Arrange(new Rect(0, 0, _iw, _ih));
        c.UpdateLayout();
        var rt = new RenderTargetBitmap(_iw, _ih, 96, 96, PixelFormats.Pbgra32);
        rt.Render(c);
        BitmapSource res = _crop.Width == _iw && _crop.Height == _ih ? rt : new CroppedBitmap(rt, _crop);
        // a plain copy, so nothing of the drawing stays attached
        var plain = new WriteableBitmap(res);
        plain.Freeze();
        return plain;
    }

    private void Finish(bool copy)
    {
        CommitText();
        if (_closing) return;
        if (_done == 0 && !copy) { Leave(null); return; }
        var pic = Render();
        var e = copy ? _store.AddShot(pic) : _store.Replace(_entry, pic);
        Log.Line($"editor: {(copy ? "copy" : "replaced")} {pic.PixelWidth} × {pic.PixelHeight}, {_done} steps");
        // the picture is on the clipboard already; the button says so for a moment, then the editor goes
        _closing = true;
        HideTip();
        ((UIElement)Content).IsHitTestVisible = false;
        Knob.Of(copy ? _copyBtn : _doneBtn)!.Done(Loc("Copied", "Kopiert"));
        _eyes.Glad();
        var stay = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(.5) };
        stay.Tick += (_, _) => { stay.Stop(); Fade((e, pic)); };
        stay.Start();
    }

    /// <summary>closes; with a result the corner card shows the edited picture again</summary>
    private void Leave((ClipEntry Entry, BitmapSource Pic)? result)
    {
        if (_closing) return;
        _closing = true;
        Fade(result);
    }

    private void Fade((ClipEntry Entry, BitmapSource Pic)? result)
    {
        GiveInkBack();      // the next picture starts with the colours chosen for drawing
        HideTip();
        Exit(result);
    }

#if DEBUG
    /// <summary>the buttons under a made-up mouse (no window, nothing shown)</summary>
    internal void KnobTest(KnobProbe p)
    {
        var root = (Grid)Content;
        Content = null;
        root.Children.Insert(0, new Border { Background = new LinearGradientBrush(C("#3E5A8C"), C("#C48C8C"), 30) });
        foreach (var el in new UIElement[] { _back, _top, _capWrap, _island }) el.Opacity = 1;
        p.Root(root, _work.W / _s, _work.H / _s);
        p.Snap("editor-ruhe");
        var blue = Blue.Color;
        Color Back(Border b) => ((SolidColorBrush)b.Background).Color;
        p.Is("Fertig in Ruhe blau", KnobProbe.Same(Back(_doneBtn), blue));
        p.Over(_doneBtn);
        p.Wait(140); p.Snap("editor-fertig-halb");
        p.Is("Fertig unterwegs zwischen Blau und Grün", Back(_doneBtn) is var m && m != blue && m != Parts.Green.Color);
        p.Is("Fertig wird grün", p.Until(() => KnobProbe.Same(Back(_doneBtn), Parts.Green.Color)));
        p.Is("Schild an Fertig", _tips.Showing && _tips.Text.StartsWith("Ersetzt"));
        p.Snap("editor-fertig");
        p.Leave(_doneBtn);
        p.Is("Fertig wieder blau", p.Until(() => KnobProbe.Same(Back(_doneBtn), blue)));
        var sc = (ScaleTransform)((TransformGroup)_copyBtn.RenderTransform).Children[0];
        p.Over(_copyBtn);
        p.Is("Als Kopie füllt sich nicht, wächst", p.Until(() => sc.ScaleX > 1.05 && sc.ScaleX <= 1.0601) && KnobProbe.Same(Back(_copyBtn), Surface2.Color));
        p.Leave(_copyBtn);

        // the lens and the gliding name
        var (pen, arrow) = (_toolBtns[Tool.Pen].B, _toolBtns[Tool.Arrow].B);
        SetTool(Tool.Marker);
        Symbol Ico(Border b) => b.Child as Symbol ?? ((Panel)b.Child).Children.OfType<Symbol>().First();
        double Big(Border b) => ((ScaleTransform)Ico(b).RenderTransform).ScaleX;
        p.Over(pen);
        p.Is("Lupe: Symbol 125 %, Knopf gleich groß", p.Until(() => Math.Abs(Big(pen) - 1.25) < .001) && ((ScaleTransform)((TransformGroup)pen.RenderTransform).Children[0]).ScaleX == 1);
        p.Is("Werkzeug füllt sich nicht", Back(pen).A == 0);
        p.Is("Nachbarn bleiben klein", Big(arrow) == 1 && Big(_toolBtns[Tool.Marker].B) == 1);
        p.Snap("editor-lupe");
        double x0 = Canvas.GetLeft(_tips.Box);
        p.Leave(pen); p.Over(arrow);
        p.Wait(60);
        double x1 = Canvas.GetLeft(_tips.Box);
        p.Is("Schild gleitet zum Pfeil", p.Until(() => { double w = _tips.Box.ActualWidth, mid = arrow.TranslatePoint(new Point(20, 0), _tips).X; return Math.Abs(Canvas.GetLeft(_tips.Box) + w / 2 - mid) < 1; }) && x1 > x0 - 20 && _tips.Text.StartsWith("Pfeil"));
        p.Is("Stift wieder klein", p.Until(() => Big(pen) == 1));
        Lens.Near = true;
        p.Over(arrow);
        _lens.Over(arrow, 20);   // the event carries the place of the real mouse
        p.Is("Nachbarn wachsen mit", p.Until(() => Big(_toolBtns[Tool.Rect].B) > 1.02 && Big(_toolBtns[Tool.Rect].B) < Big(arrow)));
        p.Snap("editor-lupe-nachbarn");
        p.Leave(arrow);
        p.Is("alle wieder klein", p.Until(() => _toolBtns.Values.All(b => Big(b.B) == 1)));
        Lens.Near = false; Lens.On = false;
        p.Over(pen); p.Wait(250);
        p.Is("Lupe aus: nichts wächst", Big(pen) == 1);
        p.Leave(pen);
        Lens.On = true;
        p.Is("Schild geht weg", p.Until(() => !_tips.Showing));
        p.Is("grauer Kreis unter dem gewählten Werkzeug", p.Until(() => Math.Abs(_spotAt.X - _toolItems[Tool.Marker].Tr.X - 1) < .01) && Back(_toolBtns[Tool.Marker].B).A == 0);
        p.Is("Rückgängig ist gedimmt und rührt sich nicht", _undo.Opacity < .5 && p.Still(_undo, () => Big(_undo) == 1));

        // ✕: red, then the word
        p.Over(_cancel);
        p.Wait(120); p.Snap("editor-x-halb");
        p.Is("X erst rund", _cancel.ActualWidth < 33);
        p.Is("X sagt Abbrechen", p.Until(() => _cancel.ActualWidth > 95 && _cancelText.Text == "Abbrechen", 1600));
        p.Wait(350); p.Snap("editor-x-abbrechen");
        p.Is("Abbrechen passt hinein", _cancelRoom.ActualWidth >= _cancelText.ActualWidth + 12);
        p.Leave(_cancel);
        p.Is("X wieder rund und nicht mehr rot", p.Until(() => _cancel.ActualWidth < 32.5 && _cancelFill.RadiusX == 0));
        Push(new StrokeOp([new Point(50, 300), new Point(250, 300)], Colors[0], 5, false));
        p.Over(_cancel); p.Click(_cancel);
        p.Is("X fragt bei Änderungen", p.Until(() => _cancelText.Text == "Verwerfen?" && _cancel.ActualWidth > 95) && !_closing);
        p.Wait(300); p.Snap("editor-x-verwerfen");
        p.Leave(_cancel);
        p.Is("Frage bleibt stehen, auch ohne Maus", p.Still(_cancel, () => _cancelText.Text == "Verwerfen?" && _cancelFill.RadiusX == 400));
        p.Is("Frage geht nach 3 s", p.Until(() => _cancel.ActualWidth < 32.5 && _cancelFill.RadiusX == 0, 4500));

        // done
        p.Over(_doneBtn);
        Knob.Of(_doneBtn)!.Done("Kopiert");
        p.Is("Fertig sagt Kopiert", p.Until(() => p.Word(_doneBtn) == "Kopiert" && KnobProbe.Same(Back(_doneBtn), Parts.Green.Color)));
        p.Wait(260); p.Snap("editor-kopiert");
        Knob.Of(_copyBtn)!.Done("Kopiert", .5);
        p.Is("Als Kopie sagt Kopiert, mit Haken", p.Until(() => p.Word(_copyBtn) == "Kopiert" && KnobProbe.Same(Back(_copyBtn), Parts.Green.Color) && Ico(_copyBtn).Shown == Icons.Check));
        p.Is("und danach wieder Als Kopie", p.Until(() => p.Word(_copyBtn) == "Als Kopie" && KnobProbe.Same(Back(_copyBtn), Surface2.Color) && Ico(_copyBtn).Shown == Icons.Copy));
        // every symbol can move and comes to rest
        int nth = 0;
        foreach (var (_, (b, _, _)) in _toolBtns) { Knob.Of(b)!.Appear(nth++); p.Over(b); }
        p.Wait(260); p.Snap("editor-auftritt");
        p.Is("Auftritt endet vollständig", p.Until(() => _toolBtns.Values.All(x => x.B.Opacity == 1 && ((TranslateTransform)((TransformGroup)x.B.RenderTransform).Children[2]).Y == 0), 2500));
    }

    /// <summary>draws the editor (without showing it) over a made-up desktop into a PNG; pop: with the colours of the chosen tool open;
    /// shape: a filled rectangle, „Rand ⇄ Füllung“ open with the fill colours</summary>
    internal void Snapshot(string png, string mode)
    {
        var root = (Grid)Content;
        Content = null;
        root.Children.Insert(0, new Border { Background = new LinearGradientBrush(C("#3E5A8C"), C("#C48C8C"), 30) });
        foreach (var el in new UIElement[] { _back, _top, _capWrap, _island }) el.Opacity = 1;
        double w = _work.W / _s, h = _work.H / _s;
        root.Measure(new Size(w, h));
        root.Arrange(new Rect(0, 0, w, h));
        root.UpdateLayout();
        bool pop = mode == "pop";
        if (mode == "shape")
        {
            SetTool(Tool.Rect);
            _color = 0; _fill = 3; _fillA = .45;
            Push(new ShapeOp(Tool.Rect, new Point(470, 40), new Point(860, 210), Colors[0], 5, 1, Colors[3], .45));
            OpenBar(true);
            root.UpdateLayout();
            SetAct(2, true);
            root.UpdateLayout();
            Arrange(true);
            root.UpdateLayout();
            PaintShapeBar();
            foreach (var (pr, _, _) in _pairs.Values) { pr.BeginAnimation(OpacityProperty, null); pr.Opacity = 0; }
            _pairs[Tool.Rect].Pair.Opacity = 1;
            root.UpdateLayout();
        }
        if (pop)
        {
            OpenBar(true);
            root.UpdateLayout();
            Arrange(true);
            root.UpdateLayout();
        }
        var rt = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
        rt.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rt));
        using var f = System.IO.File.Create(png);
        enc.Save(f);
    }
#endif
}
