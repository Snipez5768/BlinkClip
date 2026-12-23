using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// Blink's two eyes, the same everywhere (menu, settings, editor, stack island): they blink, they look after the mouse
/// over the whole screen, each on its own and a little late; they are glad when something was copied or pasted, and nod
/// off when nothing happens for a while. Only one of these at a time. Nothing runs while they are hidden or at rest.
/// All measures come from the 20 × 36 eye of docs/mockups/animationen.html.
/// </summary>
internal sealed class Eyes
{
    /// <summary>so long nothing may happen before they nod off</summary>
    public const double Idle = 30;
    private const double GladFor = .9, NodFor = 4.2, Startle = .68;

    private enum Do { Nothing, Glad, Nod }

    public readonly Canvas Face;
    public readonly Border[] Balls = new Border[2], Pupils = new Border[2];
    /// <summary>what the body does along with the eyes: hang it on the island, or (no island) on the eyes themselves</summary>
    public readonly TransformGroup Body;

    private readonly double _w, _h, _k;
    private readonly TranslateTransform[] _at = [new(), new()];
    private readonly ScaleTransform[] _small = [new(), new()];
    private readonly ScaleTransform _blink = new(), _size = new();
    private readonly RotateTransform _tilt = new();
    private readonly TranslateTransform _move = new();
    private readonly double[] _pos = new double[4], _vel = new double[4];
    private readonly DispatcherTimer _look = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch _time = Stopwatch.StartNew();
    private Native.POINT _mouse;
    private double _last, _rest, _began, _quiet;
    private bool _running, _asleep;
    private Do _now;

    /// <summary>island: the body is not moved here but hung on something else by the caller</summary>
    public Eyes(double w, double h, double gap, double pw, double ph, bool island = false)
    {
        (_w, _h, _k) = (w, h, h / 36);
        Body = new TransformGroup { Children = { _size, _tilt, _move } };
        Face = new Canvas
        {
            Width = 2 * w + gap, Height = h, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, .5),
            RenderTransform = island ? _blink : new TransformGroup { Children = { _blink, _size, _tilt, _move } },
        };
        for (int i = 0; i < 2; i++)
        {
            Pupils[i] = new Border
            {
                Width = pw, Height = ph, CornerRadius = new CornerRadius(pw / 2), Background = Pupil, RenderTransformOrigin = new Point(.5, .5),
                RenderTransform = new TransformGroup { Children = { _small[i], _at[i] } },
            };
            Canvas.SetLeft(Pupils[i], (w - pw) / 2);
            Canvas.SetTop(Pupils[i], (h - ph) / 2);
            Balls[i] = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(w / 2), Background = White, ClipToBounds = true, Child = new Canvas { Children = { Pupils[i] } } };
            Canvas.SetLeft(Balls[i], i * (w + gap));
            Canvas.SetTop(Balls[i], 0);
            Face.Children.Add(Balls[i]);
        }
        _look.Tick += (_, _) => Look();
        Face.IsVisibleChanged += (_, _) => { if (Face.IsVisible && !_asleep) Wake(); else { _look.Stop(); Stop(); Blink(false); } };   // a blink nobody sees would keep the computer drawing
    }

    /// <summary>off while they are something else (the ✕ of the menu)</summary>
    public bool Off
    {
        get => _asleep;
        set
        {
            if (value == _asleep) return;
            _asleep = value;
            if (value) { _look.Stop(); Stop(); Blink(false); }
            else if (Face.IsVisible) Wake();
        }
    }

    private double Now => _time.Elapsed.TotalSeconds;

    /// <summary>where they look instead of after the mouse (1 = as far as they can); null: after the mouse again</summary>
    public Point? Aim { get => _aim; set { _aim = value; _quiet = Now; Run(); } }
    private Point? _aim;

    private void Wake()
    {
        _quiet = Now;
        Blink(true);
        _look.Start();
        Run();
    }

    /// <summary>every 5 s (93 % open, 96 % shut)</summary>
    private void Blink(bool on)
    {
        if (!on) { _blink.BeginAnimation(ScaleTransform.ScaleYProperty, null); return; }
        var k = new DoubleAnimationUsingKeyFrames { Duration = S(5), RepeatBehavior = RepeatBehavior.Forever };
        foreach (var (v, at) in new[] { (1, 0), (1, .93), (.1, .96), (1, 1.0) }) k.KeyFrames.Add(new LinearDoubleKeyFrame(v, KeyTime.FromPercent(at)));
        _blink.BeginAnimation(ScaleTransform.ScaleYProperty, k);
    }

    // ------------------------------------------------------------------ glad, tired

    /// <summary>something was copied or pasted: they smile from below</summary>
    public void Glad() => Begin(Do.Glad);

    /// <summary>they nod off and start up again</summary>
    public void Nod() => Begin(Do.Nod);

    private void Begin(Do what)
    {
        if (_asleep) return;
        _now = what;
        _began = _quiet = Now;
        Blink(false);
        Run();
    }

    private void End()
    {
        if (_now == Do.Nothing) return;
        _now = Do.Nothing;
        _quiet = Now;
        Lids(0, 0);
        Pose(0, 0, 1, 1);
        foreach (var s in _small) s.ScaleX = s.ScaleY = 1;
        if (!_asleep && Face.IsVisible) Blink(true);
    }

    private static readonly (double, double)[]
        LidNod = [(0, 0), (.35, .55), (.58, .88), (.66, .88), (.69, 0), (1, 0)],
        DownNod = [(0, 0), (.4, 2), (.63, 13), (.7, -9), (.76, 3), (.82, 0), (1, 0)],
        TiltNod = [(0, 0), (.4, 0), (.63, 3), (.7, 0), (1, 0)],
        LookNod = [(0, 0), (.6, 5), (.7, 0), (1, 0)],
        SmallNod = [(0, 1), (.6, 1), (.7, .7), (.84, .7), (1, 1)];

    private void Act(double t)
    {
        if (_now == Do.Glad)
        {
            if (t >= GladFor) { End(); return; }
            // up in the first fifth, held, open again
            double p = t / GladFor, on = p < .22 ? Glide.Feel.Ease(p / .22) : p < .72 ? 1 : 1 - Glide.Soft.Ease((p - .72) / .28);
            Lids(.12 * on, .46 * on);
            Pose(0, 0, 1 + .06 * on, 1 - .06 * on);
            return;
        }
        if (t >= NodFor) { End(); return; }
        double q = Glide.Soft.Ease(t / NodFor);
        Lids(Glide.Between(LidNod, q), 0);
        Pose(Glide.Between(DownNod, q) * _k, Glide.Between(TiltNod, q), 1, 1);
        foreach (var s in _small) s.ScaleX = s.ScaleY = Glide.Between(SmallNod, q);
    }

    private void Pose(double y, double tilt, double sx, double sy) => (_move.Y, _tilt.Angle, _size.ScaleX, _size.ScaleY) = (y, tilt, sx, sy);

    /// <summary>the lids are not drawn, the eye is cut: no bright seam is left around a closed one. The lower one is arched</summary>
    private void Lids(double upper, double lower)
    {
        if (upper <= 0 && lower <= 0) { foreach (var b in Balls) b.Clip = null; return; }
        double top = _h * Math.Max(0, upper), low = _h * (1 - Math.Max(0, lower)), arch = _h * .23;
        var f = new PathFigure { StartPoint = new Point(-1, top), IsClosed = true };
        f.Segments.Add(new LineSegment(new Point(_w + 1, top), false));
        f.Segments.Add(new LineSegment(new Point(_w + 1, Math.Max(top, lower > 0 ? low + arch : _h)), false));
        if (lower > 0) f.Segments.Add(new ArcSegment(new Point(-1, low + arch), new Size(_w / 2 + 1, arch), 0, false, SweepDirection.Counterclockwise, false));
        else f.Segments.Add(new LineSegment(new Point(-1, _h), false));
        var g = new PathGeometry([f]);
        g.Freeze();
        foreach (var b in Balls) b.Clip = g;
    }

    // ------------------------------------------------------------------ looking after the mouse

    private void Look()
    {
        var m = Native.Cursor();
        double idle = Native.IdleSeconds();
        if (m.X != _mouse.X || m.Y != _mouse.Y) { _mouse = m; Run(); }
        if (idle < 1)
        {
            // woken while nodding: it starts up at once
            if (_now == Do.Nod && Glide.Soft.Ease((Now - _began) / NodFor) is > .1 and < Startle - .02) _began = Now - NodFor * StartleAt;
            _quiet = Now;
        }
        else if (_now == Do.Nothing && Now - _quiet > Idle) Nod();
    }

    /// <summary>when the startle comes, as a part of the time (the curve turned round)</summary>
    private static readonly double StartleAt = Enumerable.Range(0, 1001).Select(i => i / 1000.0).First(t => Glide.Soft.Ease(t) >= Startle);

    private void Run()
    {
        if (_running || _asleep) return;
        _running = true;
        _last = Now;
        _rest = 0;
        CompositionTarget.Rendering += Frame;
    }

    private void Stop()
    {
        if (_running) CompositionTarget.Rendering -= Frame;
        _running = false;
        End();
    }

    private void Frame(object? sender, EventArgs e)
    {
        double now = Now;
        if (now == _last) return;
        _rest += Math.Min(.1, now - _last);
        _last = now;
        if (_now != Do.Nothing) Act(now - _began);
        bool nod = _now == Do.Nod;
        double lookNod = nod ? Glide.Between(LookNod, Glide.Soft.Ease((now - _began) / NodFor)) * _k : 0;
        var goal = new double[4];
        if (!nod && _aim is { } a) (goal[0], goal[1], goal[2], goal[3]) = (a.X * 2.2 * _k, a.Y * 5.6 * _k, a.X * 2.2 * _k, a.Y * 5.6 * _k);
        else if (!nod && PresentationSource.FromVisual(Face) != null)
        {
            double s = VisualTreeHelper.GetDpi(Face).DpiScaleX;
            for (int i = 0; i < 2; i++)
            {
                var c = Balls[i].PointToScreen(new Point(_w / 2, _h / 2));
                (goal[2 * i], goal[2 * i + 1]) = Goal((_mouse.X - c.X) / s, (_mouse.Y - c.Y) / s);
            }
        }
        if (nod) goal[1] = goal[3] = lookNod;
        // the same steps on every screen, 60 in a second
        bool moving = _now != Do.Nothing;
        for (; _rest >= 1 / 60.0; _rest -= 1 / 60.0) Step(_pos, _vel, goal);
        for (int n = 0; n < 4; n++) moving |= Math.Abs(goal[n] - _pos[n]) > .02 * _k || Math.Abs(_vel[n]) > .02 * _k;
        for (int i = 0; i < 2; i++) (_at[i].X, _at[i].Y) = (_pos[2 * i], _pos[2 * i + 1]);
        if (moving) return;
        CompositionTarget.Rendering -= Frame;
        _running = false;
    }

    /// <summary>the further the mouse, the further the pupil, up to the edge of the eye</summary>
    internal (double X, double Y) Goal(double dx, double dy)
    {
        double d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        return (dx / d * Math.Min(2.2, d / 18) * _k, dy / d * Math.Min(5.6, d / 14) * _k);
    }

    /// <summary>late: the pupil hangs on the goal like on a soft spring</summary>
    internal static void Step(double[] pos, double[] vel, double[] goal)
    {
        for (int n = 0; n < pos.Length; n++)
        {
            vel[n] = (vel[n] + (goal[n] - pos[n]) * .05) * .8;
            pos[n] += vel[n];
        }
    }

#if DEBUG
    /// <summary>tests: one moment of a move, without the clock</summary>
    internal void Pose(bool glad, double t)
    {
        Stop();
        Blink(false);
        _now = glad ? Do.Glad : Do.Nod;
        Act(t);
        _now = Do.Nothing;
    }
    internal bool Running => _running;
    internal string Doing => _now.ToString();
    internal bool Shut => Balls[0].Clip != null;
    internal (double X, double Y) At => (_at[0].X, _at[0].Y);
#endif
}
