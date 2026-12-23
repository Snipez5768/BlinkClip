using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// There is a new version: a small pill with only the eyes drops in at the top, they look aside, and it springs open to
/// that side. The arrow keeps falling through its blue circle and the island glows blue for a moment. On „Update“ the
/// island fills up from the left, turns green and BlinkClip starts anew; the new one says hello with a green tick.
/// </summary>
internal sealed class UpdateIsland : Window
{
    private const double High = 42, Small = 54, Room = 34, Shows = 14, Hello = 3.4;
    private readonly Updates? _up;
    private readonly Border _pill, _badge, _act, _close, _fill;
    private readonly TextBlock _title, _more;
    private readonly StackPanel _words;
    private readonly Grid _inner = new();
    private readonly Eyes _eyes = new(8, 14, 5, 5, 8.6);
    private readonly TranslateTransform _drop = new(0, -30), _shake = new(), _fall = new();
    private readonly ScaleTransform _scale = new(.6, .6);
    private readonly DropShadowEffect _shine = new() { BlurRadius = 18, ShadowDepth = 6, Direction = 270, Opacity = .3, Color = Colors.Black };
    private readonly double _full;
    private UpdateState _was = UpdateState.Found;
    private bool _leaving, _green;
    private nint _hwnd;

    /// <summary>up: a new version waits. updated: this is the new version, just started</summary>
    public UpdateIsland(Updates? up, string? updated = null)
    {
        _up = up;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Left = -20000; Top = -20000;
        FontFamily = Font;
        FontSize = 12.5;
        Foreground = White;
        UseLayoutRounding = true;
        Title = "BlinkClip Update";

        var arrow = Icons.Make(updated != null ? Icons.Check : Icons.Down, 14, White, 2.6);
        arrow.RenderTransform = _fall;
        _badge = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = updated != null ? Parts.Green : Blue, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = arrow, Clip = new EllipseGeometry(new Point(12, 12), 12, 12),
        };
        _title = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        _more = new TextBlock { Foreground = Gray2, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _words = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 0, 6, 0), Children = { _title, _more }, VerticalAlignment = VerticalAlignment.Center };
        _act = Parts.Mini(null, Loc("Update", "Aktualisieren"), () => _ = _up?.Install(), primary: true);
        _act.Margin = new Thickness(6, 0, 0, 0);
        _close = Parts.Mini(Icons.X, null, () => Leave());
        _close.Margin = new Thickness(5, 0, 0, 0);
        if (updated != null) _act.Visibility = _close.Visibility = Visibility.Collapsed;

        _title.Text = updated != null ? Loc("Updated", "Aktualisiert") : Loc("Update available", "Update verfügbar");
        _more.Text = updated ?? up?.Version ?? "";
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(16, 0, updated != null ? 14 : 8, 0), Children = { _eyes.Face, _badge, _words, _act, _close } };
        foreach (var t in new[] { _title, _more }) { t.FontFamily = Font; t.FontSize = 12.5; }     // measured before the window hands them down
        row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _full = Math.Ceiling(row.DesiredSize.Width) + 2;
        _words.MinWidth = _words.DesiredSize.Width - 15;      // the words change later, the island keeps its size

        _fill = new Border { Background = Blue, HorizontalAlignment = HorizontalAlignment.Left, Width = 0, Opacity = .55 };
        _inner.Children.Add(_fill);
        _inner.Children.Add(row);
        _inner.SizeChanged += (_, e) => _inner.Clip = new RectangleGeometry(new Rect(e.NewSize), e.NewSize.Height / 2, e.NewSize.Height / 2);
        _pill = new Border
        {
            Height = High, Width = Small, CornerRadius = new CornerRadius(High / 2), Background = Brushes.Black, BorderBrush = Hairline, BorderThickness = new Thickness(.75), Child = _inner, Opacity = 0,
            HorizontalAlignment = HorizontalAlignment.Center, RenderTransformOrigin = new Point(.5, 0), RenderTransform = new TransformGroup { Children = { _scale, _shake, _drop } }, Effect = _shine,
        };
        // the window has its full size from the start, only the pill in it opens
        Content = new Grid { Width = _full + 2 * Room, Height = High + 6 + Room, Children = { new Grid { Margin = new Thickness(0, 6, 0, Room), Children = { _pill } } } };

        SourceInitialized += (_, _) => { _hwnd = new WindowInteropHelper(this).Handle; Native.NoActivate(_hwnd); };
        SizeChanged += (_, _) => Place();
        Loaded += (_, _) => { Place(); Enter(); Later(updated != null ? Hello : Shows, Bored); };
        if (_up == null) return;
        _up.Changed += Paint;
        Closed += (_, _) => _up.Changed -= Paint;
    }

    private void Place()
    {
        if (_hwnd == 0) return;
        var p = Native.Cursor();
        var mon = Native.MonitorAt(p.X, p.Y);
        double s = Native.ScaleOf(mon);
        var work = Native.Monitor(mon).rcWork;
        int w = (int)Math.Round(ActualWidth * s);
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, work.Left + (work.W - w) / 2, work.Top + (int)Math.Round(4 * s), 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    private void Later(double sec, Action a)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) };
        t.Tick += (_, _) => { t.Stop(); if (!_leaving) a(); };
        t.Start();
    }

    /// <summary>nobody cared: it goes by itself, but not from under the mouse and not in the middle of the update</summary>
    private void Bored()
    {
        if (_pill.IsMouseOver || _up is { State: UpdateState.Loading or UpdateState.Restarting }) Later(3, Bored);
        else Leave();
    }

    private void Enter()
    {
        const double open = .5;
        Glide.Run(_pill, OpacityProperty, 0, 1, .2, Glide.Soft);
        Glide.Run(_drop, TranslateTransform.YProperty, -30, 0, .5, Glide.Feel);
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Glide.Run(_scale, p, .6, 1, .5, Glide.Feel);
        _eyes.Aim = new Point(0, .5);
        Later(.3, () => _eyes.Aim = new Point(1, 0));
        Later(1.7, () => { _eyes.Aim = null; if (_up == null) _eyes.Glad(); });

        Glide.Run(_pill, WidthProperty, Small, _full, .6, Glide.Feel, open);
        double wait = open + .1;
        foreach (var el in new FrameworkElement[] { _badge, _words, _act, _close })
        {
            // the buttons have moves of their own (Knob): those only fade
            if (el is not Border || el == _badge) { var at = new TranslateTransform(); el.RenderTransform = at; Glide.Run(at, TranslateTransform.XProperty, -18, 0, .46, Glide.Feel, wait); }
            Glide.Run(el, OpacityProperty, 0, 1, .2, Glide.Soft, wait);
            wait += .07;
        }
        Later(open + .35, () => Shine(_up == null ? Parts.Green.Color : Blue.Color));
        if (_up != null) for (int i = 0; i < 4; i++) Later(1.3 + i * 2.6, () => { if (_up.State == UpdateState.Found) Fall(); });
    }

    /// <summary>out at the bottom of its circle and in again from the top</summary>
    private void Fall() => Glide.Along(_fall, TranslateTransform.YProperty, .62, Glide.Soft, (0, 0), (.5, 22), (.5001, -22), (1, 0));

    private void Shine(Color c)
    {
        var col = new ColorAnimationUsingKeyFrames { Duration = S(1.5), FillBehavior = FillBehavior.Stop };
        col.KeyFrames.Add(new LinearColorKeyFrame(c, KeyTime.FromPercent(.25)));
        col.KeyFrames.Add(new LinearColorKeyFrame(Colors.Black, KeyTime.FromPercent(1)));
        _shine.BeginAnimation(DropShadowEffect.ColorProperty, col);
        Glide.Along(_shine, DropShadowEffect.OpacityProperty, 1.5, Glide.Soft, (0, .3), (.3, .95), (1, .3));
        Glide.Along(_shine, DropShadowEffect.BlurRadiusProperty, 1.5, Glide.Soft, (0, 18), (.3, 30), (1, 18));
    }

    private void Paint()
    {
        if (_up == null || _leaving) return;
        var now = _up.State;
        bool fresh = now != _was;
        _was = now;
        switch (now)
        {
            case UpdateState.Loading:
                if (fresh) { _title.Text = Loc("Loading", "Lädt"); Buttons(false); _eyes.Aim = new Point(1, 0); }
                _more.Text = $"{_up.Percent} %";
                Glide.Run(_fill, WidthProperty, _fill.ActualWidth, _full * _up.Percent / 100, .25, Glide.Calm);
                break;
            case UpdateState.Restarting when fresh:
                Turn();
                break;
            case UpdateState.Failed when fresh:
                _title.Text = Loc("That did not work", "Das ging nicht");
                _more.Text = "";
                _eyes.Aim = null;
                Glide.Run(_fill, WidthProperty, _fill.ActualWidth, 0, .3, Glide.Soft);
                Glide.Along(_shake, TranslateTransform.XProperty, .45, Glide.Soft, (0, 0), (.2, -7), (.45, 6), (.7, -3), (1, 0));
                // the button gets a longer word: the words make room, the island keeps its size
                var word = (TextBlock)((Panel)_act.Child).Children[0];
                double wide = word.DesiredSize.Width;
                word.Text = Loc("Try again", "Nochmal");
                word.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                _words.MinWidth = Math.Max(0, _words.MinWidth - Math.Ceiling(word.DesiredSize.Width - wide));
                Buttons(true);
                break;
            case UpdateState.Idle or UpdateState.Current:
                Leave();
                break;
        }
    }

    private void Buttons(bool on)
    {
        foreach (var b in new[] { _act, _close })
        {
            b.IsHitTestVisible = on;
            Glide.Run(b, OpacityProperty, b.Opacity, on ? 1 : 0, .16, Glide.Soft);
        }
    }

    /// <summary>loaded: a green wipe from the left, the same the copy stack ends with</summary>
    private void Turn()
    {
        if (_green) return;
        _green = true;
        var wipe = new Border { Background = Parts.Green, RenderTransform = new TranslateTransform() };
        var said = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new TranslateTransform(),
            Children = { Icons.Make(Icons.Check, 14, Brushes.Black, 2.8), new TextBlock { Text = Loc("Restarting …", "Startet neu …"), FontWeight = FontWeights.Bold, Foreground = Brushes.Black, Margin = new Thickness(7, 0, 0, 0) } },
        };
        _inner.Children.Add(wipe);
        _inner.Children.Add(said);
        Glide.Run(wipe.RenderTransform, TranslateTransform.XProperty, -_full - 2, 0, .43, new Bezier(.6, 0, .2, 1));
        Glide.Run(said, OpacityProperty, 0, 1, .25, Glide.Soft, .25);
        Glide.Run(said.RenderTransform, TranslateTransform.YProperty, 7, 0, .35, Glide.Feel, .25);
        Shine(Parts.Green.Color);
    }

    /// <summary>closes to the eyes and slips up</summary>
    private void Leave()
    {
        if (_leaving) return;
        _leaving = true;
        IsHitTestVisible = false;
        _eyes.Aim = new Point(0, -1);
        foreach (var el in new FrameworkElement[] { _badge, _words, _act, _close }) Glide.Run(el, OpacityProperty, el.Opacity, 0, .12, Glide.Soft);
        Glide.Run(_pill, WidthProperty, _pill.ActualWidth, Small, .32, Glide.Calm);
        Glide.Run(_drop, TranslateTransform.YProperty, 0, -34, .26, new Bezier(.5, 0, .9, .6), .26);
        Glide.Run(_pill, OpacityProperty, 1, 0, .16, Glide.Soft, .36, Close);
    }

#if DEBUG
    /// <summary>the island without its window, through all its moments</summary>
    internal static void Test(Shot.KnobProbe p)
    {
        p.Root(new Border(), 10, 10);       // to wait on, until the first island hangs there
        var feed = new MadeUpFeed();
        var up = new Updates(new Settings(), feed);
        bool quit = false;
        up.Quit += () => quit = true;
        void Do(Task t) => p.Is("lief durch", p.Until(() => t.IsCompleted, 8000) && !t.IsFaulted);
        Do(up.Check(asked: true));
        p.Is("gefunden: " + up.Version, up.State == UpdateState.Found && up.Version == "1.2.0");

        (UpdateIsland, HwndSource) Hang(UpdateIsland i)
        {
            var root = (Grid)i.Content;
            i.Content = null;
            root.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, White);
            root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty, Font);
            root.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, 12.5);
            var src = new HwndSource(new HwndSourceParameters("BlinkClip-Test") { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = root };
            p.Root(root, root.Width, root.Height);
            i.Enter();
            return (i, src);
        }
        var (a, s1) = Hang(new UpdateIsland(up));
        var all = (FrameworkElement)s1.RootVisual;
        p.Is("fängt klein an, nur die Augen", a._pill.ActualWidth <= Small + 1);
        p.Film("insel-1-kommt", all, 60, 200, 420, 560, 660, 800, 1000);
        p.Is("geht ganz auf", p.Until(() => Math.Abs(a._pill.ActualWidth - a._full) < .5, 2500));
        p.Is("alles ist da", p.Until(() => a._badge.Opacity == 1 && a._act.Opacity == 1 && a._close.Opacity == 1, 1500));
        p.Is("nichts ragt heraus", a._close.TranslatePoint(new Point(a._close.ActualWidth, 0), a._pill).X <= a._full - 6 && a._more.ActualWidth > 10);
        p.Film("insel-2-pfeil", all, 100, 300, 450, 600);
        p.Snap("insel-steht");

        var load = up.Install();
        p.Is("füllt sich", p.Until(() => a._fill.ActualWidth > a._full * .3) && a._title.Text == Loc("Loading", "Lädt"));
        p.Film("insel-3-laedt", all, 20, 200, 400);
        p.Is("Knöpfe sind weg", a._act.Opacity == 0 && !a._act.IsHitTestVisible);
        p.Is("wird grün", p.Until(() => a._green, 4000));
        p.Film("insel-4-neustart", all, 60, 200, 330, 600);
        Do(load);
        p.Is("neue Fassung liegt bereit, BlinkClip geht", feed.Swapped && quit && up.Percent == 100);
        s1.Dispose();

        // breaks off on the way, then works
        (feed.Broken, feed.Swapped, quit) = (false, false, false);
        up = new Updates(new Settings(), feed);
        up.Quit += () => quit = true;
        Do(up.Check(asked: true));
        var (b, s2) = Hang(new UpdateIsland(up));
        p.Until(() => Math.Abs(b._pill.ActualWidth - b._full) < .5, 2500);
        p.Wait(500);
        feed.Broken = true;
        Do(up.Install());
        p.Wait(600);
        p.Is("Abbruch wird gesagt, nichts ist installiert", up.State == UpdateState.Failed && !feed.Swapped && !quit && b._act.IsHitTestVisible && b._fill.ActualWidth < 1);
        p.Is("das ✕ hat noch Platz", b._close.TranslatePoint(new Point(b._close.ActualWidth, 0), b._pill).X <= b._full - 6);
        p.Snap("insel-abbruch");
        feed.Broken = false;
        p.Click(b._act);
        p.Is("„Nochmal“ lädt erneut und klappt", p.Until(() => feed.Swapped && quit, 8000));
        s2.Dispose();

        var (c, s3) = Hang(new UpdateIsland(null, "1.2.0"));
        p.Film("insel-5-hallo", (FrameworkElement)s3.RootVisual, 60, 300, 640, 900, 1300);
        p.Is("neue Fassung stellt sich vor", c._title.Text == Loc("Updated", "Aktualisiert") && c._more.Text == "1.2.0");
        c.Leave();
        p.Film("insel-6-geht", (FrameworkElement)s3.RootVisual, 40, 160, 300, 420);
        s3.Dispose();
    }
#endif
}
