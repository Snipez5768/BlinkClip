using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using BlinkClip.Ui;
using static BlinkClip.Ui.Curve;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Shot;

/// <summary>
/// After „Text vom Bildschirm“: a small black pill in the bottom right corner that says what was copied (the first
/// words) or that no text was found. It springs in, stays 2.6 s (longer while the mouse is on it) and slides out.
/// It never takes the focus.
/// </summary>
internal sealed class TextToast : Window
{
    private static TextToast? _now;
    private const double Pad = 24, Edge = 16;

    private readonly Border _pill;
    private readonly TranslateTransform _move = new();
    private readonly ScaleTransform _scale = new(.9, .9);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly double _s, _w, _h;
    private readonly Native.RECT _work;
    private double _leaving = -1, _stay = 2.6;

    public static void Show(nint mon, string? text)
    {
        bool ok = !string.IsNullOrWhiteSpace(text);
        string first = ok ? string.Join(" ", text!.Split((char[])['\r', '\n', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries)) : "";
        int lines = ok ? text!.Split('\n').Length : 0;
        Pill(mon, ok, ok ? Loc("Text copied", "Text kopiert") : Loc("No text found", "Kein Text gefunden"), ok ? (lines > 1 ? Loc($"{lines} lines · ", $"{lines} Zeilen · ") : "") + first : Loc("Nothing readable in that area", "Im Bereich war nichts Lesbares"));
    }

    /// <summary>a picture was saved from the menu (which is closed by then)</summary>
    public static void Saved(nint mon, string path) => Pill(mon, true, Loc("Saved", "Gespeichert"), System.IO.Path.GetFileName(path));

    private static void Pill(nint mon, bool ok, string title, string line)
    {
        _now?.Close();
        var t = _now = new TextToast(mon, ok, title, line);
        t.Closed += (_, _) => { if (_now == t) _now = null; };
        t.Show();
    }

    private TextToast(nint mon, bool ok, string title, string line)
    {
        _work = Native.Monitor(mon).rcWork;
        _s = Native.ScaleOf(mon);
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
        Title = "BlinkClip Text";

        var badge = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = ok ? Parts.Green : Surface2, VerticalAlignment = VerticalAlignment.Center,
            Child = Icons.Make(ok ? Icons.Check : Icons.Scan, 14, ok ? White : Gray2, ok ? 2.6 : 2),
        };
        var words = new StackPanel { Margin = new Thickness(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 260 };
        words.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold });
        words.Children.Add(new TextBlock
        {
            Text = line,
            FontSize = 11.5, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0),
        });
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(badge);
        row.Children.Add(words);
        var tg = new TransformGroup();
        tg.Children.Add(_scale);
        tg.Children.Add(_move);
        _pill = new Border
        {
            Background = Brushes.Black, CornerRadius = new CornerRadius(22), Padding = new Thickness(9, 8, 16, 8), Child = row,
            BorderBrush = Hairline, BorderThickness = new Thickness(.5), RenderTransform = tg, RenderTransformOrigin = new Point(1, 1), Opacity = 0,
            Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Opacity = .35 },
        };
        _pill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _w = _pill.DesiredSize.Width;
        _h = _pill.DesiredSize.Height;
        var c = new Canvas { Width = _w + 2 * Pad, Height = _h + 2 * Pad };
        Canvas.SetLeft(_pill, Pad);
        Canvas.SetTop(_pill, Pad);
        c.Children.Add(_pill);
        Content = new Viewbox { Stretch = Stretch.Fill, Child = c };
        _pill.MouseLeave += (_, _) => _stay = Math.Max(_stay, _clock.Elapsed.TotalSeconds + 1.5);

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            Native.NoActivate(h);
            int x = _work.Right - (int)Math.Round((_w + Pad + Edge) * _s), y = _work.Bottom - (int)Math.Round((_h + Pad + Edge) * _s);
            Native.SetWindowPos(h, Native.HWND_TOPMOST, x, y, (int)Math.Round((_w + 2 * Pad) * _s), (int)Math.Round((_h + 2 * Pad) * _s), Native.SWP_NOACTIVATE);
        };
        Loaded += (_, _) => CompositionTarget.Rendering += Tick;
        Closed += (_, _) => CompositionTarget.Rendering -= Tick;
    }

    private void Tick(object? sender, EventArgs e)
    {
        double t = _clock.Elapsed.TotalSeconds;
        double sc = Lerp(.9, 1, Bezier(.3, 1.5, .5, 1, Cl(t / .38)));
        _pill.Opacity = Seg(t, 0, .14);
        if (_leaving < 0 && t > _stay && !_pill.IsMouseOver) _leaving = t;
        if (_leaving >= 0)
        {
            double tl = t - _leaving;
            _move.X = (_w + Pad + Edge) * Bezier(.4, 0, .9, .6, Cl(tl / .3));
            _pill.Opacity = 1 - Seg(tl, .12, .3);
            if (tl > .32) { CompositionTarget.Rendering -= Tick; Close(); return; }
        }
        _scale.ScaleX = _scale.ScaleY = sc;
    }
}
