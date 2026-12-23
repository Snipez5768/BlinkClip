#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlinkClip.Shot;

/// <summary>--knob-test: raises mouse events by hand, waits for a state (not for a time) and writes what was found</summary>
internal sealed class KnobProbe(string folder, string name)
{
    private readonly System.Text.StringBuilder _log = new();
    private FrameworkElement _root = null!;
    private double _w, _h;
    private int _ok, _bad;

    public void Root(FrameworkElement root, double w, double h)
    {
        (_root, _w, _h) = (root, w, h);
        // nothing is on a screen, so WPF would let the animations stand still between two looks
        CompositionTarget.Rendering += (_, _) => { };
        Lay();
    }

    private void Lay()
    {
        if (_w > 0) { _root.Measure(new Size(_w, _h)); _root.Arrange(new Rect(0, 0, _w, _h)); }
        _root.UpdateLayout();
    }

    public void Wait(int ms)
    {
        var frame = new DispatcherFrame();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (_, _) => { t.Stop(); frame.Continue = false; };
        t.Start();
        Dispatcher.PushFrame(frame);
        Lay();
    }

    public bool Until(Func<bool> f, int max = 1200)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!f() && sw.ElapsedMilliseconds < max) Wait(10);
        return f();
    }

    /// <summary>with the mouse on it for a while, it stays as it is</summary>
    public bool Still(UIElement el, Func<bool> f) { bool on = true; for (int i = 0; i < 12; i++) { Wait(25); on &= f(); } return on; }

    public void Over(UIElement el) { el.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent, Source = el }); Lay(); }
    public void Leave(UIElement el) { el.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent, Source = el }); Lay(); }

    public void Click(UIElement el)
    {
        foreach (var ev in new[] { UIElement.PreviewMouseLeftButtonDownEvent, UIElement.MouseLeftButtonDownEvent, UIElement.MouseLeftButtonUpEvent })
            el.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = ev, Source = el });
        Lay();
    }

    public string Word(Border b) => ((Panel)b.Child).Children.OfType<TextBlock>().First().Text;

    /// <summary>an animated colour ends a rounding error beside its goal</summary>
    public static bool Same(Color a, Color b) => (a.A, a.R, a.G, a.B) == (b.A, b.R, b.G, b.B);

    public void Is(string what, bool ok) { if (ok) _ok++; else _bad++; _log.AppendLine($"{(ok ? "ok    " : "FEHLER")} {what}"); }

    public void Snap(string file)
    {
        Lay();
        double w = _root.ActualWidth, h = _root.ActualHeight;
        var rt = new RenderTargetBitmap((int)(w * 1.5), (int)(h * 1.5), 144, 144, PixelFormats.Pbgra32);
        var bg = new System.Windows.Shapes.Rectangle { Width = w, Height = h, Fill = new LinearGradientBrush(Color.FromRgb(0x3E, 0x5A, 0x8C), Color.FromRgb(0xC4, 0x8C, 0x8C), 45) };
        bg.Measure(new Size(w, h)); bg.Arrange(new Rect(0, 0, w, h));
        rt.Render(bg);
        rt.Render(_root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rt));
        using var f = File.Create(Path.Combine(folder, file + ".png"));
        enc.Save(f);
    }

    /// <summary>one picture from several moments (ms after now), side by side: the same part of the content each time</summary>
    public void Film(string file, FrameworkElement part, params int[] at)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var shots = new List<(BitmapSource Pic, long Ms)>();
        Rect cut = default;
        int z = part.ActualWidth < 60 ? 4 : 1;      // small things are filmed enlarged
        foreach (int ms in at)
        {
            // at least one beat of the clock between two pictures
            if (at.Length > 1) Wait(Math.Max(20, (int)(ms - sw.ElapsedMilliseconds)));
            var a = part.TransformToAncestor(_root).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
            if (cut == default) cut = a;
            var rt = new RenderTargetBitmap((int)_root.ActualWidth * z, (int)_root.ActualHeight * z, 96 * z, 96 * z, PixelFormats.Pbgra32);
            long when = sw.ElapsedMilliseconds;
            rt.Render(_root);
            int x = Math.Max(0, (int)cut.X - 4) * z, y = Math.Max(0, (int)cut.Y - 4) * z;
            shots.Add((new CroppedBitmap(rt, new Int32Rect(x, y, Math.Min(rt.PixelWidth - x, ((int)cut.Width + 8) * z), Math.Min(rt.PixelHeight - y, ((int)cut.Height + (z > 1 ? 8 : 60)) * z))), when));
        }
        var d = new DrawingVisual();
        double w = 0, small = Math.Min(1, 2400.0 / shots.Sum(s => s.Pic.PixelWidth)), h = shots.Max(s => s.Pic.PixelHeight) * small + 18;
        using (var c = d.RenderOpen())
        {
            c.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x5A, 0x6E, 0x9A)), null, new Rect(0, 0, shots.Sum(s => s.Pic.PixelWidth * small + 6), h));
            foreach (var (pic, ms) in shots)
            {
                c.DrawText(new FormattedText($"{ms} ms", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.White, 1), new Point(w + 6, 0));
                c.DrawImage(pic, new Rect(w, 18, pic.PixelWidth * small, pic.PixelHeight * small));
                w += pic.PixelWidth * small + 6;
            }
        }
        var all = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
        all.Render(d);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(all));
        using var f = File.Create(Path.Combine(folder, file + ".png"));
        enc.Save(f);
    }

    /// <summary>glad, nodding, looking – with the numbers of the mockup</summary>
    public static void EyesTest(KnobProbe p, BlinkClip.Ui.Eyes eyes)
    {
        eyes.Off = false;
        eyes.Glad();
        p.Is("Freuen: kneift zusammen", p.Until(() => eyes.Shut) && eyes.Doing == "Glad");
        p.Is("Freuen: geht wieder auf", p.Until(() => eyes.Doing == "Nothing" && !eyes.Shut, 2000));
        eyes.Nod();
        p.Is("Einnicken: Lider sinken", p.Until(() => eyes.Shut, 2000) && eyes.Doing == "Nod");
        eyes.Glad();
        p.Is("immer nur eine Augenanimation", eyes.Doing == "Glad");
        eyes.Off = true;
        p.Is("als ✕ ruhen die Augen", eyes.Doing == "Nothing" && !eyes.Shut && !eyes.Running);
        eyes.Off = false;
        var (pos, vel) = (new double[4], new double[4]);
        var (gx, gy) = eyes.Goal(4000, 0);
        double[] goal = [gx, gy, gx, gy];
        int n = 0;
        while (n < 400 && Math.Abs(pos[0] - gx) > .05 * gx) { BlinkClip.Ui.Eyes.Step(pos, vel, goal); n++; }
        p.Is($"Blick kommt verspätet an ({n / 60.0:0.00} s)", n is > 8 and < 60);
        p.Is("nahe Maus, kleiner Blick", eyes.Goal(9, 0).X < gx / 3 && eyes.Goal(9, 0).X > 0);
        // moments of both moves, drawn big
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Black };
        foreach (var (glad, t) in new[] { (true, .05), (true, .4), (true, .8), (false, 1.0), (false, 1.4), (false, 1.9), (false, 2.0), (false, 2.2), (false, 2.8) })
        {
            var e = new BlinkClip.Ui.Eyes(20, 36, 12, 14, 22.4);
            e.Pose(glad, t);
            row.Children.Add(new Border { Width = 100, Height = 90, Child = e.Face });
        }
        row.Measure(new Size(2000, 100)); row.Arrange(new Rect(row.DesiredSize)); row.UpdateLayout();
        var keep = (p._root, p._w, p._h);
        (p._root, p._w, p._h) = (row, row.DesiredSize.Width, row.DesiredSize.Height);
        p.Film("augen", row, 0);
        (p._root, p._w, p._h) = keep;
    }

    public void Save() => File.WriteAllText(Path.Combine(folder, name + ".txt"), _log + $"{_ok} ok, {_bad} FEHLER\n");
}
#endif
