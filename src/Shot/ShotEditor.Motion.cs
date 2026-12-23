using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using BlinkClip.Ui;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Shot;

/// <summary>
/// What moves in the editor (docs/mockups/animationen.html): the picture grows out of the corner and flies back there,
/// the grey circle glides to the chosen tool, undone objects blur away, and cutting first closes the edges and then
/// zooms in. The state itself is always the new one at once; only what is seen comes after it.
/// </summary>
internal sealed partial class ShotEditor
{
    /// <summary>the feeling of all moves, for long ways: the same springing, but not further than a few pixels</summary>
    private static readonly Bezier Far = new(.34, 1.22, .5, 1);

    private readonly Native.RECT? _from;
    private readonly bool _corner;
    private readonly ScaleTransform _zoom = new();
    private readonly TranslateTransform _shift = new(), _drop = new();

    // ------------------------------------------------------------------ opening and closing

    /// <summary>a place on the screen (physical px) as the zoom and shift that put the picture there</summary>
    private (double K, double X, double Y) Towards(Native.RECT r)
    {
        var at = VisualTreeHelper.GetOffset(_frame) + VisualTreeHelper.GetOffset((Visual)_frame.Parent);
        double w = _frame.ActualWidth, h = _frame.ActualHeight, k = Math.Max(r.W / _s / w, r.H / _s / h);
        return (k, (r.Left + r.W / 2.0 - _work.Left) / _s - at.X - k * w / 2, (r.Top + r.H / 2.0 - _work.Top) / _s - at.Y - k * h / 2);
    }

    private void Zoom(double k0, double x0, double y0, double k1, double x1, double y1, double sec, IEasingFunction ease, double wait = 0, Action? then = null)
    {
        Glide.Run(_zoom, ScaleTransform.ScaleXProperty, k0, k1, sec, ease, wait);
        Glide.Run(_zoom, ScaleTransform.ScaleYProperty, k0, k1, sec, ease, wait);
        Glide.Run(_shift, TranslateTransform.XProperty, x0, x1, sec, ease, wait);
        Glide.Run(_shift, TranslateTransform.YProperty, y0, y1, sec, ease, wait, then);
    }

    /// <summary>small it has the round corners of the picture in the corner</summary>
    private void Corners(double from, double to, double sec, IEasingFunction ease)
    {
        var g = new RectangleGeometry(new Rect(0, 0, _host.Width, _host.Height), from, from);
        _host.Clip = g;
        Glide.Run(g, RectangleGeometry.RadiusXProperty, from, to, sec, ease);
        Glide.Run(g, RectangleGeometry.RadiusYProperty, from, to, sec, ease, 0, () => { if (_host.Clip == g && !_closing) _host.Clip = null; });
    }

    private void Enter()
    {
        Glide.Run(_back, OpacityProperty, 0, 1, .25, Glide.Soft);
        if (_from is { } r)
        {
            var (k, x, y) = Towards(r);
            Zoom(k, x, y, 1, 0, 0, .38, Far);
            Corners(12 / k, 4, .38, Glide.Calm);
        }
        else Zoom(.96, _frame.ActualWidth * .02, _frame.ActualHeight * .02, 1, 0, 0, .36, Bezier.Springy);
        Glide.Run(_top, OpacityProperty, 0, 1, .2, Glide.Soft, .15);
        Glide.Run(_capWrap, OpacityProperty, 0, 1, .2, Glide.Soft, .15);
        Glide.Run(_capWrap.RenderTransform, TranslateTransform.YProperty, 26, 0, .3, Glide.Feel, .15);
        // its buttons, and those above the picture, come in one after the other
        int nth = 4;
        foreach (var b in new[] { _undo, _redo }.Concat(_toolBtns.Values.Select(x => x.B))) Knob.Of(b)!.Appear(nth++);
        nth = 5;
        foreach (var b in new[] { _cancel, _textBtn, _copyBtn, _doneBtn }) Knob.Of(b)!.Appear(nth++);
        Glide.Run(_island, OpacityProperty, 0, 1, .25, Glide.Soft);
        Glide.Run(_drop, TranslateTransform.YProperty, -24, 0, .5, Bezier.Springy);
    }

    /// <summary>with a picture it flies into the corner, where the card waits; cancelled it goes back there if it came from there</summary>
    private void Exit((ClipEntry Entry, BitmapSource Pic)? result)
    {
        foreach (var el in new UIElement[] { _top, _capWrap, _island }) Glide.Run(el, OpacityProperty, el.Opacity, 0, .16, Glide.Soft);
        Glide.Run(_back, OpacityProperty, _back.Opacity, 0, .28, Glide.Soft);
        EndCrop();
        bool cut = _crop.Width != _iw || _crop.Height != _ih;
        if (result == null && _done > 0 && !cut) { _done = 0; Rebuild(); }     // what is thrown away does not fly along
        if (result == null && (!_corner || cut))
        {
            Glide.Run(_frame, OpacityProperty, 1, 0, .18, Glide.Soft, 0, () => { Close(); if (_corner) Card(_entry, _img, false); });
            return;
        }
        var (e, pic) = result ?? (_entry, _img);
        var (k, x, y) = Towards(CornerCard.Spot(pic, _mon));
        Corners(4, 12 / k, .3, Glide.Soft);
        Zoom(_zoom.ScaleX, _shift.X, _shift.Y, k, x, y, .3, Glide.Soft, 0, () =>
        {
            // the card lies over it first, then the editor goes
            Card(e, pic, true);
            Dispatcher.BeginInvoke(Close, System.Windows.Threading.DispatcherPriority.Background);
        });
    }

    private void Card(ClipEntry e, BitmapSource pic, bool landed)
    {
#if DEBUG
        if (_test) { _cards++; return; }
#endif
        new CornerCard(_store, e, pic, default, _mon, reduced: true, landed: landed).Show();
    }

    // ------------------------------------------------------------------ the chosen tool

    private readonly TranslateTransform _spotAt = new();
    private Border? _spotBorn;
    /// <summary>the grey circle under the chosen tool</summary>
    private Border _spot => _spotBorn ??= new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = Chosen, IsHitTestVisible = false, RenderTransform = _spotAt };
    private Tool _spotTool;

    private void SpotToTool()
    {
        if (_spotTool == _tool || !_places.X.TryGetValue(_toolItems[_tool], out double x)) return;
        _spotTool = _tool;
        Glide.Run(_spotAt, TranslateTransform.XProperty, _spotAt.X, x + 1, .28, Glide.Feel);
        var g = (FrameworkElement)_toolBtns[_tool].B.Child;
        var sc = new ScaleTransform();
        (g.RenderTransform, g.RenderTransformOrigin) = (sc, new Point(.5, .5));
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Glide.Along(sc, p, .3, Glide.Feel, (0, 1), (.4, 1.22), (1, 1));
    }

    // ------------------------------------------------------------------ Rückgängig, Wiederholen

    private readonly Canvas _fading = new() { IsHitTestVisible = false };

    private void Step(int way)
    {
        var old = Scene().ToDictionary(o => o.Id, o => o.Op);
        var els = new Dictionary<int, FrameworkElement>(_els);
        var was = Look();
        _done += way;
        Layout();
        Rebuild();
        CheckSel();
        Paint();
        CropMove(was);

        var now = Scene().ToDictionary(o => o.Id, o => o.Op);
        double blur = 6 / _k;
        foreach (var (id, op) in old)
        {
            if (now.TryGetValue(id, out var same) && same == op || !els.TryGetValue(id, out var el)) continue;
            // the old picture of it lies on top and goes soft
            var b = new BlurEffect { Radius = 0 };
            var ghost = new Canvas { Children = { el }, Effect = b };
            _fading.Children.Add(ghost);
            Glide.Run(b, BlurEffect.RadiusProperty, 0, blur, .24, Glide.Soft);
            Glide.Run(ghost, OpacityProperty, 1, 0, .24, Glide.Soft, 0, () => _fading.Children.Remove(ghost));
        }
        foreach (var (id, op) in now)
        {
            if (old.TryGetValue(id, out var same) && same == op || !_els.TryGetValue(id, out var el)) continue;
            Glide.Run(el, OpacityProperty, 0, el.Opacity, .24, Glide.Soft);
            if (el.Effect != null) continue;
            var b = new BlurEffect { Radius = 0 };
            el.Effect = b;
            Glide.Run(b, BlurEffect.RadiusProperty, blur, 0, .24, Glide.Soft, 0, () => { if (el.Effect == b) el.Effect = null; });
        }
    }

    // ------------------------------------------------------------------ Zuschneiden

    private sealed record Seen(Int32Rect Crop, double K, Point At, double CapY, double TopY, double TopW, RenderTargetBitmap Pic);
    private readonly Canvas _cutLayer = new() { IsHitTestVisible = false };
    private int _cutGen;

    private Point Place(FrameworkElement el) => (Point)(VisualTreeHelper.GetOffset(el) + VisualTreeHelper.GetOffset((Visual)el.Parent));

    /// <summary>the picture as it stands there now</summary>
    private Seen? Look()
    {
        if (_closing || _board.ActualWidth <= 0 || _frame.ActualWidth <= 0) return null;
        EndCrop();
        double w = _host.ActualWidth, h = _host.ActualHeight;
        var b = new RenderTargetBitmap(Math.Max(1, (int)Math.Round(w * _s)), Math.Max(1, (int)Math.Round(h * _s)), 96 * _s, 96 * _s, PixelFormats.Pbgra32);
        b.Render(_host);
        return new Seen(_crop, _k, Place(_frame), Place(_capWrap).Y, Place(_top).Y, _top.ActualWidth, b);
    }

    private void EndCrop()
    {
        _cutGen++;
        _board.Children.Remove(_cutLayer);
        _cutLayer.Children.Clear();
        foreach (var (o, p, v) in new (DependencyObject, DependencyProperty, double)[]
            { (_zoom, ScaleTransform.ScaleXProperty, 1), (_zoom, ScaleTransform.ScaleYProperty, 1), (_shift, TranslateTransform.XProperty, 0), (_shift, TranslateTransform.YProperty, 0),
              (_frame, OpacityProperty, 1), (_capWrap.RenderTransform, TranslateTransform.YProperty, 0), (_top.RenderTransform, TranslateTransform.YProperty, 0) }) Glide.Set(o, p, v);
        _top.BeginAnimation(WidthProperty, null);
        _host.Clip = null;
    }

    private static bool Inside(Int32Rect a, Int32Rect b) => a.X >= b.X && a.Y >= b.Y && a.X + a.Width <= b.X + b.Width && a.Y + a.Height <= b.Y + b.Height;

    /// <summary>smaller: the edges close, then the rest zooms to its new size. Larger again: the same backwards</summary>
    private void CropMove(Seen? was)
    {
        if (was == null || was.Crop == _crop) return;
        _board.UpdateLayout();
        bool smaller = Inside(_crop, was.Crop);
        if (!smaller && !Inside(was.Crop, _crop)) return;
        const double Edges = .28, Zooms = .36;
        int gen = _cutGen;
        var at = Place(_frame);
        double wait = smaller ? Edges : 0, width = _top.Width;
        Glide.Run(_capWrap.RenderTransform, TranslateTransform.YProperty, was.CapY - Place(_capWrap).Y, 0, Zooms, Far, wait);
        Glide.Run(_top.RenderTransform, TranslateTransform.YProperty, was.TopY - Place(_top).Y, 0, Zooms, Far, wait);
        Glide.Run(_top, WidthProperty, was.TopW, width, Zooms, Glide.Calm, wait);
        if (smaller)
        {
            double k = was.K / _k;
            var cut = new Rect((_crop.X - was.Crop.X) * was.K, (_crop.Y - was.Crop.Y) * was.K, _crop.Width * was.K, _crop.Height * was.K);
            // the old picture closes up to the cut …
            var full = new Rect(0, 0, was.Crop.Width * was.K, was.Crop.Height * was.K);
            var clip = new RectangleGeometry(cut, 4, 4);
            clip.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(full, cut, S(Edges)) { EasingFunction = Glide.Soft, FillBehavior = FillBehavior.Stop });
            var old = new Border { Child = new Image { Source = was.Pic, Width = full.Width, Height = full.Height, Stretch = Stretch.Fill, Clip = clip }, Effect = _frame.Effect };
            var line = new Rectangle { Width = cut.Width, Height = cut.Height, Stroke = White, StrokeThickness = 2, RadiusX = 4, RadiusY = 4 };
            Canvas.SetLeft(old, was.At.X); Canvas.SetTop(old, was.At.Y);
            Canvas.SetLeft(line, was.At.X + cut.X); Canvas.SetTop(line, was.At.Y + cut.Y);
            _cutLayer.Children.Add(old);
            _cutLayer.Children.Add(line);
            _board.Children.Insert(_board.Children.IndexOf(_tips), _cutLayer);
            Glide.Run(line, OpacityProperty, 1, 0, .12, Glide.Soft, Edges - .1);
            // … then the real one takes over, at the same place and size, and grows
            Glide.Run(old, OpacityProperty, 1, 0, .001, Glide.Soft, Edges, () => { if (gen == _cutGen) { _board.Children.Remove(_cutLayer); _cutLayer.Children.Clear(); } });
            Glide.Run(_frame, OpacityProperty, 0, 1, .001, Glide.Soft, Edges);
            Zoom(k, was.At.X + cut.X - at.X, was.At.Y + cut.Y - at.Y, 1, 0, 0, Zooms, Far, Edges);
        }
        else
        {
            double k = was.K / _k;
            var cut = new Rect((was.Crop.X - _crop.X) * _k, (was.Crop.Y - _crop.Y) * _k, was.Crop.Width * _k, was.Crop.Height * _k);
            var full = new Rect(0, 0, _host.Width, _host.Height);
            Zoom(k, was.At.X - at.X - cut.X * k, was.At.Y - at.Y - cut.Y * k, 1, 0, 0, Zooms, Far);
            var clip = new RectangleGeometry(full);
            var open = new RectAnimationUsingKeyFrames { Duration = S(Zooms + Edges), FillBehavior = FillBehavior.Stop };
            open.KeyFrames.Add(new DiscreteRectKeyFrame(cut, Ms(0)));
            open.KeyFrames.Add(new DiscreteRectKeyFrame(cut, Ms(Zooms * 1000)));
            open.KeyFrames.Add(new EasingRectKeyFrame(full, Ms((Zooms + Edges) * 1000), Glide.Soft));
            open.Completed += (_, _) => { if (_host.Clip == clip) _host.Clip = null; };
            clip.BeginAnimation(RectangleGeometry.RectProperty, open);
            _host.Clip = clip;
        }
    }

#if DEBUG
    private bool _test;
    private int _cards;

    /// <summary>all moves without a window, as pictures side by side</summary>
    internal void MoveTest(KnobProbe p)
    {
        _test = true;
        var root = _board;
        Content = null;
        root.Children.Insert(0, new Border { Background = new LinearGradientBrush(C("#3E5A8C"), C("#C48C8C"), 30) });
        (root.Width, root.Height) = (_work.W / _s, _work.H / _s);
        // a message-only window: Windows cannot display it, but the clock of the animations runs
        using var src = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("BlinkClip-Test") { ParentWindow = -3, WindowStyle = 0 }) { SizeToContent = SizeToContent.WidthAndHeight };
        src.RootVisual = root;
        p.Root(root, 0, 0);
        bool Rest() => _zoom.ScaleX == 1 && _shift.X == 0 && _shift.Y == 0 && _host.Clip == null && _frame.Opacity == 1 && _cutLayer.Children.Count == 0 && _fading.Children.Count == 0
            && ((TranslateTransform)_capWrap.RenderTransform).Y == 0 && ((TranslateTransform)_top.RenderTransform).Y == 0 && Math.Abs(_top.ActualWidth - _top.Width) < .01;
        Enter();
        p.Wait(1);
        var spot = CornerCard.Spot(_img, _mon);
        var corner = new Rect((spot.Left - _work.Left) / _s, (spot.Top - _work.Top) / _s, spot.W / _s, spot.H / _s);
        Rect Now() => _frame.TransformToAncestor(root).TransformBounds(new Rect(0, 0, _frame.ActualWidth, _frame.ActualHeight));
        p.Film("e-o1-auf", root, 20, 70, 130, 220, 330, 480);
        p.Is("O1: offen, alles am Platz", p.Until(() => Rest() && _back.Opacity == 1 && _capWrap.Opacity == 1 && _toolBtns.Values.All(b => b.B.Opacity == 1), 2500));

        // W1
        double x0 = _spotAt.X;
        SetTool(_tool == Tool.Text ? Tool.Pen : Tool.Text);
        p.Film("e-w1", _capWrap, 30, 80, 140, 300);
        p.Is($"W1: Kreis unter dem neuen Werkzeug ({x0:0} → {_spotAt.X:0})", p.Until(() => _spotAt.X == _toolItems[_tool].Tr.X + 1) && x0 != _spotAt.X);
        SetTool(Tool.Rect); OpenBar(); p.Wait(40);
        p.Is("W1: fährt mit, wenn die Leiste aufgeht", p.Until(() => _places.Open && _spotAt.X == _places.X[_toolItems[Tool.Rect]] + 1 && _spotAt.X == _toolItems[Tool.Rect].Tr.X + 1, 2500));
        SetTool(Tool.Arrow);
        p.Is("W1: und beim Schließen mit neuem Werkzeug", p.Until(() => !_places.Open && _spotAt.X == _places.X[_toolItems[Tool.Arrow]] + 1 && _toolItems[Tool.Arrow].Tr.X + 1 == _spotAt.X, 2500));

        bool Tools() => _places.X.All(i => Math.Abs(i.Key.Tr.X - i.Value) < .01 && i.Key.Host.Opacity == 1);
        p.Is("Leiste: alle Werkzeuge am Platz", p.Until(Tools, 2000));
        foreach (int ms in new[] { 1, 15, 30, 60, 120 }) { SetTool(Tool.Rect); OpenBar(); p.Wait(ms); SetTool(Tool.Arrow); p.Wait(ms); }
        p.Is("Leiste: auch nach schnellem Hin und Her", p.Until(Tools, 2500) && p.Until(() => _spotAt.X == _places.X[_toolItems[Tool.Arrow]] + 1));

        // R3
        Push(new ShapeOp(Tool.Rect, new Point(40, 250), new Point(340, 430), Colors[0], 8));
        Push(new ShapeOp(Tool.Arrow, new Point(800, 420), new Point(480, 220), Colors[3], 8));
        Push(new TextOp(new Point(420, 430), "Hallo", Colors[1], 40));
        p.Wait(30);
        Undo();
        p.Is("R3: ist sofort rückgängig, aber noch zu sehen", _done == 2 && _fading.Children.Count == 1);
        Undo();
        p.Film("e-r3-zurueck", _frame, 40, 110, 180, 300);
        p.Is("R3: danach ist alles sauber", p.Until(Rest, 2000) && Scene().Count == 1);
        Redo();
        p.Film("e-r3-wieder", _frame, 40, 110, 180, 300);
        p.Is("R3: wieder da, ohne Reste", p.Until(() => Rest() && _els.Values.All(e => e.Opacity == 1 && (e.Effect == null || e.Effect is DropShadowEffect)), 2000) && Scene().Count == 2);
        for (int i = 0; i < 4; i++) { Undo(); p.Wait(20); Redo(); p.Wait(20); }
        p.Is("R3: schnell hintereinander", p.Until(() => Rest() && _els.Values.All(e => e.Opacity == 1 && (e.Effect == null || e.Effect is DropShadowEffect)), 2000));

        // Z1
        var r0 = Now();
        Push(new CropOp(new Int32Rect(30, 230, 420, 220)));
        p.Wait(1);
        p.Film("e-z1", root, 30, 130, 260, 320, 380, 520, 750);
        p.Is("Z1: zugeschnitten, alles am Platz", p.Until(Rest, 2500) && _crop.Width == 420);
        Undo();
        p.Film("e-z1-zurueck", root, 30, 130, 300, 420, 520, 700);
        p.Is("Z1: rückgängig, wieder wie vorher", p.Until(Rest, 2500) && Math.Abs(Now().Width - r0.Width) < .1 && _crop.Width == _iw);
        Redo(); p.Wait(60); Undo(); p.Wait(60); Redo(); p.Wait(120); Undo();
        p.Is("Z1: mittendrin umgekehrt", p.Until(Rest, 2500) && _crop.Width == _iw);
        KnobProbe.EyesTest(p, _eyes);

        // O1 back
        _closing = true;
        Exit((_entry, _img));
        p.Film("e-o1-zu", root, 20, 80, 150, 230, 290);
        p.Is("O1: Karte kommt", p.Until(() => _cards == 1, 1500));
        var end = Now();
        p.Is($"O1: landet genau auf der Karte (Bild {end.X:0},{end.Y:0} {end.Width:0}×{end.Height:0}, Karte {corner.X:0},{corner.Y:0} {corner.Width:0}×{corner.Height:0})",
            Math.Abs(end.X - corner.X) < 1 && Math.Abs(end.Y - corner.Y) < 1 && Math.Abs(end.Width - corner.Width) < 1.5);
    }
#endif
}
