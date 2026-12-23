using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using BlinkClip.Ui;
using static BlinkClip.Ui.Look;

namespace BlinkClip;

/// <summary>
/// Kopier-Stapel (docs/mockups/win-v-neu.html, 3A): once started (Strg + Alt + V or the stack button of the Win + V
/// window), everything copied goes onto the stack; every Strg + V then pastes the next entry in the order it was
/// copied. The clipboard always holds the entry that comes next; when the stack is empty it ends by itself.
/// A small island with eyes at the top of the screen shows how many are left and what comes next.
/// </summary>
internal sealed class CopyStack
{
    private readonly ClipStore _store;
    private readonly KeyHook _keys;
    private readonly List<ClipEntry> _items = [];
    private int _out;
    private StackIsland? _island;
    private readonly DispatcherTimer _advance = new() { Interval = TimeSpan.FromMilliseconds(200) };
    // a Strg + V was seen and the next entry is not on the clipboard yet
    private volatile bool _owed;

    public bool On { get; private set; }
    public int Left => _items.Count - _out;
    public ClipEntry? Next => _out < _items.Count ? _items[_out] : null;
    public event Action? StateChanged;

    public CopyStack(ClipStore store, KeyHook keys)
    {
        _store = store;
        _keys = keys;
        store.Copied += Copied;
        // BlinkClip's own Einfügen took the clipboard: the next entry goes back onto it
        store.Pasted += async () =>
        {
            await Task.Delay(500); // the app reads what BlinkClip pasted first
            if (On && Next is { } n) _store.Put(n);
        };
        keys.PasteSeen += () => Application.Current.Dispatcher.BeginInvoke(Pasted);
        // the next Strg + V comes before the last one moved on: move on now, before the app sees the key
        keys.PasteCatchUp = () =>
        {
            if (!_owed) return;
            Application.Current.Dispatcher.Invoke(CatchUp, DispatcherPriority.Send, CancellationToken.None, TimeSpan.FromMilliseconds(200));
        };
        _advance.Tick += (_, _) => { _advance.Stop(); _owed = false; Advance(); };
    }

    public void Toggle()
    {
        if (On) Stop();
        else Start();
    }

    public void Start()
    {
        if (On) return;
        On = true;
        _items.Clear();
        _out = 0;
        _keys.WatchPaste = true;
        _island?.CloseNow();
        _island = new StackIsland(this);
        _island.Show();
        _island.Refresh(pop: false);
        StateChanged?.Invoke();
    }

    public void Stop(bool done = false)
    {
        if (!On) return;
        On = false;
        _owed = false;
        _advance.Stop();
        _keys.WatchPaste = false;
        _items.Clear();
        _out = 0;
        _island?.Leave(done);
        _island = null;
        StateChanged?.Invoke();
    }

    /// <summary>entries already in the history (texts, pictures, files) go onto the stack in this order; starts it when it is off</summary>
    public void Add(IReadOnlyList<ClipEntry> list)
    {
        if (list.Count == 0) return;
        if (!On) Start();
        _items.AddRange(list);
        if (Next is { } n) _store.Put(n);
        _island?.Refresh(pop: true);
        StateChanged?.Invoke();
        Log.Line($"copy stack: {list.Count} from the history ({string.Join(", ", list.Select(x => x.Kind))})");
    }

    private DateTime _lastAdd;

    private void Copied(ClipEntry e)
    {
        if (!On) return;
        // some apps announce one copy twice: the same entry right again is not a second one
        if (_items.Count > _out && _items[^1] == e && (DateTime.Now - _lastAdd).TotalMilliseconds < 400) return;
        _lastAdd = DateTime.Now;
        _items.Add(e);
        // the clipboard keeps the entry that comes next (the oldest one not yet pasted)
        if (Next is { } n && n != e) _store.Put(n);
        _island?.Refresh(pop: true);
        StateChanged?.Invoke();
    }

    /// <summary>a real Strg + V: the app reads the clipboard now; a moment later (or at the next Strg + V, whichever
    /// comes first) the next entry takes its place – every press counts, however fast</summary>
    private void Pasted()
    {
        if (!On || Left == 0) return;
        _owed = true;
        _advance.Stop();
        _advance.Start();
    }

    private void CatchUp()
    {
        if (!_owed) return;
        _owed = false;
        _advance.Stop();
        Advance();
    }

    private void Advance()
    {
        if (!On || Left == 0) return;
        _out++;
        if (Next is { } n) _store.Put(n);
        _island?.Refresh(pop: true);
        StateChanged?.Invoke();
        if (Left == 0) Stop(done: true);
    }

    public IEnumerable<ClipEntry> Coming => _items.Skip(_out);
    public int Total => _items.Count;
    /// <summary>setting „Ring um die Zahl“: the island shows how much of the stack is left as a ring</summary>
    public bool Ring => _store.Options.StackRing;
}

/// <summary>The copy stack's island: a black pill at the top with eyes, a little pile of cards and the count.</summary>
internal sealed class StackIsland : Window
{
    private readonly CopyStack _stack;
    private readonly Border _pill;
    private readonly Grid _cards = new() { Width = 34, Height = 26, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title, _info;
    // the count: a big white glowing number that rolls like a counter; optionally inside a ring showing what is left
    private readonly Grid _countBox = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 3, 0) };
    private readonly Border _countClip;
    private readonly Grid _countHost = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly System.Windows.Shapes.Ellipse _track = new() { Width = 28, Height = 28, Stroke = B("#2C2C2E"), StrokeThickness = 2.5 };
    private readonly System.Windows.Shapes.Ellipse _arc = new()
    {
        Width = 28, Height = 28, Stroke = Brushes.White, StrokeThickness = 2.5, StrokeDashCap = PenLineCap.Round, StrokeDashArray = new DoubleCollection { RingLen, 100 },
        RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(-90), Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 4, ShadowDepth = 0, Opacity = .8 },
    };
    private const double RingLen = 2 * Math.PI * 12.75 / 2.5; // the circle in stroke widths
    private readonly TextBlock _unit = new() { Text = Loc("left", "übrig"), Foreground = B("#AEAEB2"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 1, 0, 0) };
    private TextBlock? _countNow;
    private int _shown = -1;
    private bool _ringOn;
    private readonly Eyes _eyes = new(8, 14, 5, 5, 8.6);
    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 9, 0) };
    private readonly Grid _inner = new();
    private readonly SolidColorBrush _edge = new(Color.FromArgb(0x24, 255, 255, 255));
    private bool _leaving;
    private readonly ScaleTransform _scale = new(.6, .6), _bump = new(1, 1);
    private readonly TranslateTransform _drop = new(0, -24);
    private readonly BlurEffect _blur = new() { Radius = 6 };
    private nint _hwnd;
    private double _s = 1;
    private Native.RECT _work;

    public StackIsland(CopyStack stack)
    {
        _stack = stack;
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
        Title = Loc("BlinkClip Stack", "BlinkClip Stapel");

        var eyes = _eyes.Face;

        _title = new TextBlock { Text = Loc("Stack", "Stapel"), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        _info = new TextBlock { Foreground = Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), MaxWidth = 300, TextTrimming = TextTrimming.CharacterEllipsis };
        var close = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Surface2, Child = Icons.Make(Icons.X, 12, B("#EBEBF5")),
            Margin = new Thickness(12, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = Loc("End stack", "Stapel beenden"), VerticalAlignment = VerticalAlignment.Center,
        };
        close.MouseEnter += (_, _) => close.Background = Chosen;
        close.MouseLeave += (_, _) => close.Background = Surface2;
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; _stack.Stop(); };

        var row = _row;
        row.Children.Add(eyes);
        row.Children.Add(_cards);
        row.Children.Add(_title);
        _countClip = new Border { ClipToBounds = true, Child = _countBox, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _countHost.Children.Add(_track);
        _countHost.Children.Add(_arc);
        _countHost.Children.Add(_countClip);
        row.Children.Add(_countHost);
        row.Children.Add(_unit);
        row.Children.Add(_info);
        row.Children.Add(close);
        var inner = _inner;
        inner.Children.Add(row);

        var tg = new TransformGroup();
        tg.Children.Add(_scale);
        tg.Children.Add(_bump);
        tg.Children.Add(_drop);
        _pill = new Border
        {
            Height = 42, CornerRadius = new CornerRadius(21), Background = new SolidColorBrush(Colors.Black), BorderBrush = _edge, BorderThickness = new Thickness(.75),
            Padding = new Thickness(0), Child = inner, RenderTransform = tg, RenderTransformOrigin = new Point(.5, 0),
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 6, Direction = 270, Opacity = .3 }, Opacity = 0,
        };
        var host = new Grid { Margin = new Thickness(16, 6, 16, 22) };
        host.Children.Add(_pill);
        Content = host;

        SourceInitialized += (_, _) => { _hwnd = new WindowInteropHelper(this).Handle; Native.NoActivate(_hwnd); };
        SizeChanged += (_, _) => Place();
        Loaded += (_, _) => Enter();
    }

    private void Place()
    {
        if (_hwnd == 0) return;
        if (_work.W == 0)
        {
            var p = Native.Cursor();
            var mon = Native.MonitorAt(p.X, p.Y);
            _s = Native.ScaleOf(mon);
            _work = Native.Monitor(mon).rcWork;
        }
        int w = (int)Math.Round(ActualWidth * _s);
        int x = _work.Left + (_work.W - w) / 2, y = _work.Top + (int)Math.Round(4 * _s);
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    /// <summary>drops in from the top and springs out of the blur</summary>
    private void Enter()
    {
        Place();
        var ease = new Bezier(.3, 1.35, .5, 1);
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.6, 1, S(.5)) { EasingFunction = ease });
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.6, 1, S(.5)) { EasingFunction = ease });
        _drop.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-24, 0, S(.5)) { EasingFunction = ease });
        _pill.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.25)));
        _pill.Effect = null;
        var host = (Grid)Content;
        host.Effect = _blur;
        var b = new DoubleAnimation(6, 0, S(.3));
        b.Completed += (_, _) => { host.Effect = null; _pill.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 6, Direction = 270, Opacity = .3 }; };
        _blur.BeginAnimation(BlurEffect.RadiusProperty, b);
    }

    /// <summary>new count and next entry; pop = a little bump of the island (something was copied or pasted)</summary>
    public void Refresh(bool pop) => Paint(_stack.Left, _stack.Coming.Take(3).ToList(), pop, _stack.Total, _stack.Ring);

    private void Paint(int left, List<ClipEntry> coming, bool pop, int total, bool ring)
    {
        if (_leaving) return;
        _cards.Children.Clear();
        for (int i = coming.Count - 1; i >= 0; i--)
        {
            var (icon, color) = Icons.Kind(coming[i].Kind);
            var card = new Border
            {
                Width = 28, Height = 20, CornerRadius = new CornerRadius(6), Background = i == 0 ? Surface2 : B("#232325"), BorderBrush = Brushes.Black, BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                RenderTransform = new TranslateTransform(i * 3, -i * 3),
                Child = i == 0 ? Icons.Make(icon, 11, new SolidColorBrush(color)) : null,
            };
            _cards.Children.Add(card);
        }
        if (coming.Count == 0)
            _cards.Children.Add(new Border { Width = 28, Height = 20, CornerRadius = new CornerRadius(6), BorderBrush = B("#48484A"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom });

        _title.Text = Loc("Stack", "Stapel");
        _info.Text = left == 0
            ? Loc("Copy things one by one – Ctrl + V pastes them in the same order", "Kopiere jetzt der Reihe nach – Strg + V gibt es genauso wieder")
            : Loc($"· next: {Short(coming[0])}", $"· als Nächstes: {Short(coming[0])}");
        _countHost.Visibility = _unit.Visibility = left == 0 ? Visibility.Collapsed : Visibility.Visible;
        SetRing(ring);
        if (left > 0) ShowCount(left, pop, Math.Max(total, left));
        else { _countBox.Children.Clear(); _countNow = null; _shown = 0; }
        if (pop)
        {
            _eyes.Glad();
            var k = new DoubleAnimationUsingKeyFrames { Duration = S(.35) };
            k.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromPercent(.35)) { EasingFunction = Bezier.Standard });
            k.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1)) { EasingFunction = Bezier.Springy });
            _bump.BeginAnimation(ScaleTransform.ScaleXProperty, k);
            _bump.BeginAnimation(ScaleTransform.ScaleYProperty, k);
        }
    }

    /// <summary>with the ring: a smaller number inside a 28 px circle; without: the big number alone</summary>
    private void SetRing(bool ring)
    {
        if (ring == _ringOn && _countClip.Height > 0) return;
        _ringOn = ring;
        _track.Visibility = _arc.Visibility = ring ? Visibility.Visible : Visibility.Collapsed;
        _countClip.Width = ring ? 22 : double.NaN;
        _countClip.Height = ring ? 22 : 32;
        _countClip.Margin = ring ? new Thickness(0) : new Thickness(0, -4, 0, -4);
        _countHost.Width = ring ? 28 : double.NaN;
        _countBox.Margin = ring ? new Thickness(0) : new Thickness(3, 0, 3, 0);
        _countBox.Children.Clear();
        _countNow = null;
        _shown = -1;
    }

    /// <summary>N1 (docs/mockups/stapel-insel-animationen.html): the digits roll through a little window like a
    /// counter – down when fewer are left, up when more – with a short motion blur and a spring at the end; the white
    /// glow flares once. With the ring, the ring runs to what is left.</summary>
    private void ShowCount(int n, bool animate, int total)
    {
        if (_ringOn)
        {
            double off = RingLen * (1 - n / (double)total);
            if (animate) _arc.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation(off, S(.52)) { EasingFunction = new Bezier(.34, 1.45, .5, 1) });
            else { _arc.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, null); _arc.StrokeDashOffset = off; }
        }
        if (n == _shown && _countNow != null) return;
        bool fewer = n < _shown;
        var old = _countNow;
        double dist = _ringOn ? 18 : 24;
        var tr = new TranslateTransform();
        var glow = new DropShadowEffect { Color = Colors.White, BlurRadius = 8, ShadowDepth = 0, Opacity = .55 };
        var t = new TextBlock
        {
            Text = n.ToString(), FontSize = _ringOn ? 12.5 : 17, FontWeight = FontWeights.Bold, Foreground = White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Effect = glow, RenderTransform = tr,
        };
        _countBox.Children.Add(t);
        _countNow = t;
        _shown = n;
        if (old == null) return;
        if (!animate) { _countBox.Children.Remove(old); return; }

        double d = fewer ? 1 : -1;
        var spring = new Bezier(.34, 1.45, .5, 1);
        var otr = (TranslateTransform)old.RenderTransform;
        otr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-dist * d, S(.38)) { EasingFunction = spring });
        var fade = new DoubleAnimation(.15, S(.3));
        fade.Completed += (_, _) => _countBox.Children.Remove(old);
        old.BeginAnimation(OpacityProperty, fade);
        tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dist * d, 0, S(.46)) { EasingFunction = spring });
        // motion blur over the window while it rolls
        var blur = new BlurEffect { Radius = 1.6 };
        _countClip.Effect = blur;
        var b = new DoubleAnimation(1.6, 0, S(.32));
        b.Completed += (_, _) => { if (_countClip.Effect == blur) _countClip.Effect = null; };
        blur.BeginAnimation(BlurEffect.RadiusProperty, b);
        var calm = new CubicEase { EasingMode = EasingMode.EaseOut };
        glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty, new DoubleAnimation(18, 8, S(.7)) { EasingFunction = calm });
        glow.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(1, .55, S(.7)) { EasingFunction = calm });
        if (_ringOn && _arc.Effect is DropShadowEffect rg)
            rg.BeginAnimation(DropShadowEffect.BlurRadiusProperty, new DoubleAnimation(9, 4, S(.7)) { EasingFunction = calm });
    }

    private static string Short(ClipEntry e)
    {
        string s = e.Line;
        return s.Length > 34 ? s[..34] + " …" : s;
    }

    /// <summary>done = the stack ran empty – C4: a green wipe runs over the island from the left and it says
    /// „✓ Stapel fertig“; then it pulls into a thin line and slips up out of sight, like into a notch</summary>
    public void Leave(bool done)
    {
        if (_leaving) return;
        _leaving = true;
        if (!done) { Out(); return; }
        double w = _pill.ActualWidth > 0 ? _pill.ActualWidth : 300;
        var (wipe, text) = DoneParts(w);

        wipe.RenderTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-w - 2, 0, S(.43)) { EasingFunction = new Bezier(.6, 0, .2, 1) });
        _row.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.25)) { BeginTime = TimeSpan.FromSeconds(.15) });
        text.Opacity = 0;
        text.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.3)) { BeginTime = TimeSpan.FromSeconds(.3) });
        text.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, S(.3)) { BeginTime = TimeSpan.FromSeconds(.3), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        var shine = new DropShadowEffect { Color = Parts.Green.Color, BlurRadius = 0, ShadowDepth = 0, Opacity = .8 };
        _pill.Effect = shine;
        shine.BeginAnimation(DropShadowEffect.BlurRadiusProperty, new DoubleAnimation(0, 22, S(.4)) { BeginTime = TimeSpan.FromSeconds(.2) });

        var t1 = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        t1.Tick += (_, _) =>
        {
            t1.Stop();
            text.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.12)));
            var ease = new Bezier(.6, 0, .4, 1);
            var wk = new DoubleAnimationUsingKeyFrames { Duration = S(.56) };
            wk.KeyFrames.Add(new EasingDoubleKeyFrame(w, KeyTime.FromPercent(0)));
            wk.KeyFrames.Add(new EasingDoubleKeyFrame(64, KeyTime.FromPercent(.6)) { EasingFunction = ease });
            wk.KeyFrames.Add(new EasingDoubleKeyFrame(20, KeyTime.FromPercent(1)) { EasingFunction = ease });
            var hk = new DoubleAnimationUsingKeyFrames { Duration = S(.56) };
            hk.KeyFrames.Add(new EasingDoubleKeyFrame(42, KeyTime.FromPercent(0)));
            hk.KeyFrames.Add(new EasingDoubleKeyFrame(8, KeyTime.FromPercent(.6)) { EasingFunction = ease });
            hk.KeyFrames.Add(new EasingDoubleKeyFrame(4, KeyTime.FromPercent(1)) { EasingFunction = ease });
            var yk = new DoubleAnimationUsingKeyFrames { Duration = S(.56) };
            yk.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            yk.KeyFrames.Add(new EasingDoubleKeyFrame(-4, KeyTime.FromPercent(.6)) { EasingFunction = ease });
            yk.KeyFrames.Add(new EasingDoubleKeyFrame(-10, KeyTime.FromPercent(1)) { EasingFunction = ease });
            var ok = new DoubleAnimationUsingKeyFrames { Duration = S(.56) };
            ok.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(.6)));
            ok.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1)));
            ok.Completed += (_, _) => Close();
            _pill.BeginAnimation(WidthProperty, wk);
            _pill.BeginAnimation(HeightProperty, hk);
            _drop.BeginAnimation(TranslateTransform.YProperty, yk);
            _pill.BeginAnimation(OpacityProperty, ok);
        };
        t1.Start();
    }

    /// <summary>the green wipe and the „✓ Stapel fertig“ over the island, clipped to its round shape</summary>
    private (Border Wipe, FrameworkElement Text) DoneParts(double w)
    {
        _inner.Clip = new RectangleGeometry(new Rect(0, 0, w, 42), 21, 21);
        _inner.SizeChanged += (_, e) => { double r = e.NewSize.Height / 2; _inner.Clip = new RectangleGeometry(new Rect(e.NewSize), r, r); };
        var wipe = new Border { Background = Parts.Green, CornerRadius = new CornerRadius(21), RenderTransform = new TranslateTransform(-w - 2, 0) };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new TranslateTransform() };
        sp.Children.Add(Icons.Make(Icons.Check, 14, Brushes.Black, 2.8));
        sp.Children.Add(new TextBlock { Text = Loc("Stack done", "Stapel fertig"), FontWeight = FontWeights.Bold, Foreground = Brushes.Black, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        _pill.Width = w;
        _inner.Children.Add(wipe);
        _inner.Children.Add(sp);
        return (wipe, sp);
    }

#if DEBUG
    /// <summary>headless: the island with a count (with and without ring) and its „fertig“ frame, as PNGs</summary>
    internal static void Snapshot(string folder)
    {
        var list = new List<ClipEntry> { new() { Kind = ClipKind.Text, Text = "Treffen wir uns um 18 Uhr am Hauptbahnhof?" }, new() { Kind = ClipKind.Link, Text = "https://example.com" } };
        foreach (bool ring in new[] { false, true })
        {
            var i = new StackIsland(null!);
            i.Paint(3, list, pop: false, total: 5, ring: ring);
            Ready(i);
            Save(i, System.IO.Path.Combine(folder, ring ? "island-ring.png" : "island-count.png"));
        }
        var d = new StackIsland(null!);
        d.Paint(1, list, pop: false, total: 5, ring: false);
        Ready(d);
        Save(d, System.IO.Path.Combine(folder, "island-measure.png"));
        var (wipe, _) = d.DoneParts(d._pill.ActualWidth);
        ((TranslateTransform)wipe.RenderTransform).X = 0;
        d._row.Opacity = 0;
        d._pill.Effect = new DropShadowEffect { Color = Parts.Green.Color, BlurRadius = 22, ShadowDepth = 0, Opacity = .8 };
        Save(d, System.IO.Path.Combine(folder, "island-done.png"));

        static void Ready(StackIsland i)
        {
            i._pill.Opacity = 1;
            i._scale.ScaleX = i._scale.ScaleY = 1;
            i._drop.Y = 0;
        }
        static void Save(StackIsland i, string png)
        {
            var host = (Grid)i.Content;
            i.Content = null;
            var bg = new Border { Background = B("#5A6E9A"), Child = host };
            bg.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, White);
            bg.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty, Font);
            bg.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, 12.5);
            bg.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            bg.Arrange(new Rect(bg.DesiredSize));
            bg.UpdateLayout();
            var rt = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(bg.ActualWidth * 2), (int)Math.Ceiling(bg.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            rt.Render(bg);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rt));
            using (var f = System.IO.File.Create(png)) enc.Save(f);
            bg.Child = null;
            i.Content = host;
        }
    }
#endif

    private void Out()
    {
        var ease = new Bezier(.4, 0, .6, 1);
        var a = new DoubleAnimation(.7, S(.25)) { EasingFunction = ease };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        _drop.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-16, S(.25)) { EasingFunction = ease });
        var o = new DoubleAnimation(0, S(.22));
        o.Completed += (_, _) => Close();
        _pill.BeginAnimation(OpacityProperty, o);
    }

    public void CloseNow() => Close();
}
