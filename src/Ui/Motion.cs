using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BlinkClip.Ui;

/// <summary>A CSS cubic-bezier curve as a WPF easing (design 3.2: Standard, federnd, Plopp …).</summary>
internal sealed class Bezier : EasingFunctionBase
{
    private readonly double _x1, _y1, _x2, _y2;

    public Bezier(double x1, double y1, double x2, double y2)
    {
        _x1 = x1; _y1 = y1; _x2 = x2; _y2 = y2;
        EasingMode = EasingMode.EaseIn; // EaseInCore is the curve itself
    }

    protected override double EaseInCore(double t) => Curve.Bezier(_x1, _y1, _x2, _y2, t);
    protected override Freezable CreateInstanceCore() => new Bezier(_x1, _y1, _x2, _y2);

    public static readonly Bezier Standard = new(.4, 0, .2, 1);
    public static readonly Bezier Springy = new(.34, 1.3, .5, 1);
    public static readonly Bezier Pop = new(.3, 1.6, .5, 1);
}

/// <summary>The curve building blocks of design 4.3; u is the time in seconds.</summary>
internal static class Curve
{
    public static double Cl(double x) => Math.Min(1, Math.Max(0, x));
    public static double Sm(double x) { x = Cl(x); return x * x * (3 - 2 * x); }
    public static double Seg(double u, double a, double b) => Sm((u - a) / (b - a));
    public static double Hold(double u, double a, double b, double c, double d) => Seg(u, a, b) * (1 - Seg(u, c, d));
    public static double Bump(double u, double c, double d) => u >= c && u <= c + d ? Math.Sin(Math.PI * (u - c) / d) : 0;
    public static double Osc(double u, double a, double amp, double f, double d) => u >= a ? amp * Math.Exp(-(u - a) * d) * Math.Cos((u - a) * f) : 0;
    public static double Lerp(double a, double b, double t) => a + (b - a) * t;

    /// <summary>y of a cubic-bezier(x1,y1,x2,y2) at x = t</summary>
    public static double Bezier(double x1, double y1, double x2, double y2, double t)
    {
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        static double B(double a, double b, double s) => 3 * a * (1 - s) * (1 - s) * s + 3 * b * (1 - s) * s * s + s * s * s;
        double lo = 0, hi = 1, s = t;
        for (int i = 0; i < 24; i++)
        {
            double x = B(x1, x2, s);
            if (Math.Abs(x - t) < 1e-5) break;
            if (x < t) lo = s; else hi = s;
            s = (lo + hi) / 2;
        }
        return B(y1, y2, s);
    }
}

/// <summary>
/// Damped spring like Apple's (design 3.2): response = length of one undamped swing, damping 1 = no overshoot.
/// </summary>
internal sealed class Spring(double response, double damping, double x)
{
    private readonly double _k = Math.Pow(2 * Math.PI / response, 2), _c = 4 * Math.PI * damping / response;
    public double X = x, V, Target = x;

    public void Snap(double x) { X = Target = x; V = 0; }

    public double Step(double dt)
    {
        dt = Math.Min(dt, .25);
        int n = Math.Max(1, (int)Math.Ceiling(dt * 240));
        double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            double a = -_k * (X - Target) - _c * V;
            V += a * h;
            X += V * h;
        }
        if (Math.Abs(X - Target) < .01 && Math.Abs(V) < .05) { X = Target; V = 0; }
        return X;
    }
}

/// <summary>Colours and fonts of design 2.</summary>
internal static class Look
{
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    public static SolidColorBrush B(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
    public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static readonly SolidColorBrush White = B("#FFFFFF");
    public static readonly SolidColorBrush Muted = B("#8CEBEBF5");   // rgba(235,235,245,.55)
    public static readonly SolidColorBrush Gray = B("#8E8E93");
    public static readonly SolidColorBrush Gray2 = B("#AEAEB2");
    public static readonly SolidColorBrush Surface = B("#1C1C1E");
    public static readonly SolidColorBrush Surface2 = B("#2C2C2E");
    public static readonly SolidColorBrush Chosen = B("#3A3A3C");
    public static readonly SolidColorBrush Blue = B("#0A84FF");
    public static readonly SolidColorBrush Pupil = B("#1C1C1E");
    public static readonly SolidColorBrush Hairline = B("#24FFFFFF"); // rgba(255,255,255,.14)

    public static Duration S(double seconds) => new(TimeSpan.FromSeconds(seconds));
}

/// <summary>Tabler outline icons (MIT), the same set Blink uses, drawn as WPF paths on a 24 × 24 grid.</summary>
internal static class Icons
{
    public const string Search = "M3 10a7 7 0 1 0 14 0a7 7 0 1 0 -14 0 M21 21l-6 -6";
    public const string Stack = "M12 4l-8 4l8 4l8 -4l-8 -4 M4 12l8 4l8 -4 M4 16l8 4l8 -4";
    public const string Text = "M4 6l16 0 M4 12l10 0 M4 18l14 0";
    public const string Link = "M9 15l6 -6 M11 6l.463 -.536a5 5 0 0 1 7.071 7.072l-.534 .464 M13 18l-.397 .534a5.068 5.068 0 0 1 -7.127 0a4.972 4.972 0 0 1 0 -7.071l.524 -.463";
    public const string Code = "M7 8l-4 4l4 4 M17 8l4 4l-4 4 M14 4l-4 16";
    public const string Photo = "M15 8h.01 M3 6a3 3 0 0 1 3 -3h12a3 3 0 0 1 3 3v12a3 3 0 0 1 -3 3h-12a3 3 0 0 1 -3 -3v-12 M3 16l5 -5c.928 -.893 2.072 -.893 3 0l5 5 M14 14l1 -1c.928 -.893 2.072 -.893 3 0l3 3";
    public const string Palette = "M12 21a9 9 0 0 1 0 -18c4.97 0 9 3.582 9 8c0 1.06 -.474 2.078 -1.318 2.828c-.844 .75 -1.989 1.172 -3.182 1.172h-2.5a2 2 0 0 0 -1 3.75a1.3 1.3 0 0 1 -1 2.25 M7.5 10.5a1 1 0 1 0 2 0a1 1 0 1 0 -2 0 M11.5 7.5a1 1 0 1 0 2 0a1 1 0 1 0 -2 0 M15.5 10.5a1 1 0 1 0 2 0a1 1 0 1 0 -2 0";
    public const string MapPin = "M9 11a3 3 0 1 0 6 0a3 3 0 0 0 -6 0 M17.657 16.657l-4.243 4.243a2 2 0 0 1 -2.827 0l-4.244 -4.243a8 8 0 1 1 11.314 0";
    public const string File = "M14 3v4a1 1 0 0 0 1 1h4 M17 21h-10a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2h7l5 5v11a2 2 0 0 1 -2 2";
    public const string X = "M7 7l10 10M17 7L7 17";
    public const string Gear = "M10.325 4.317c.426 -1.756 2.924 -1.756 3.35 0a1.724 1.724 0 0 0 2.573 1.066c1.543 -.94 3.31 .826 2.37 2.37a1.724 1.724 0 0 0 1.065 2.572c1.756 .426 1.756 2.924 0 3.35a1.724 1.724 0 0 0 -1.066 2.573c.94 1.543 -.826 3.31 -2.37 2.37a1.724 1.724 0 0 0 -2.572 1.065c-.426 1.756 -2.924 1.756 -3.35 0a1.724 1.724 0 0 0 -2.573 -1.066c-1.543 .94 -3.31 -.826 -2.37 -2.37a1.724 1.724 0 0 0 -1.065 -2.572c-1.756 -.426 -1.756 -2.924 0 -3.35a1.724 1.724 0 0 0 1.066 -2.573c-.94 -1.543 .826 -3.31 2.37 -2.37c1 .608 2.296 .07 2.572 -1.065z M9 12a3 3 0 1 0 6 0a3 3 0 0 0 -6 0";
    public const string Back = "M15 6l-6 6l6 6";
    public const string Pin = "M15 4.5l-4 4l-4 1.5l-1.5 1.5l7 7l1.5 -1.5l1.5 -4l4 -4 M9 15l-4.5 4.5 M14.5 4l5.5 5.5";
    public const string Copy = "M7 9.667a2.667 2.667 0 0 1 2.667 -2.667h8.666a2.667 2.667 0 0 1 2.667 2.667v8.666a2.667 2.667 0 0 1 -2.667 2.667h-8.666a2.667 2.667 0 0 1 -2.667 -2.667z M4.012 16.737a2.005 2.005 0 0 1 -1.012 -1.737v-10c0 -1.1 .9 -2 2 -2h10c.75 0 1.158 .385 1.5 1";
    public const string Trash = "M4 7l16 0 M10 11l0 6 M14 11l0 6 M5 7l1 12a2 2 0 0 0 2 2h8a2 2 0 0 0 2 -2l1 -12 M9 7v-3a1 1 0 0 1 1 -1h4a1 1 0 0 1 1 1v3";
    public const string Enter = "M18 6v6a3 3 0 0 1 -3 3h-10l4 -4m0 8l-4 -4";
    public const string StackPlus = "M12 4l-8 4l8 4l8 -4l-8 -4 M4 12l8 4l8 -4 M4 16l8 4l3 -1.5 M19 16v6 M16 19h6";
    public const string Eye = "M10 12a2 2 0 1 0 4 0a2 2 0 0 0 -4 0 M21 12c-2.4 4 -5.4 6 -9 6c-3.6 0 -6.6 -2 -9 -6c2.4 -4 5.4 -6 9 -6c3.6 0 6.6 2 9 6";
    public const string Download = "M4 17v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2 -2v-2 M7 11l5 5l5 -5 M12 4l0 12";
    public const string Down = "M12 5l0 14 M18 13l-6 6 M6 13l6 6";
    public const string Scan = "M4 8v-2a2 2 0 0 1 2 -2h2 M4 16v2a2 2 0 0 0 2 2h2 M16 4h2a2 2 0 0 1 2 2v2 M16 20h2a2 2 0 0 0 2 -2v-2 M12 16v-7 M9 9h6";
    // the editor's tools
    public const string Pencil = "M4 20h4l10.5 -10.5a2.828 2.828 0 1 0 -4 -4l-10.5 10.5v4 M13.5 6.5l4 4";
    public const string Highlight = "M3 19h4l10.5 -10.5a2.828 2.828 0 1 0 -4 -4l-10.5 10.5v4 M12.5 5.5l4 4 M4.5 13.5l4 4 M21 15v4h-8l4 -4z";
    public const string ArrowUpRight = "M17 7l-10 10 M8 7l9 0l0 9";
    public const string Square = "M4 6a2 2 0 0 1 2 -2h12a2 2 0 0 1 2 2v12a2 2 0 0 1 -2 2h-12a2 2 0 0 1 -2 -2z";
    public const string Circle = "M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0";
    public const string Letter = "M6 4l12 0 M12 4l0 16";
    public const string Number = "M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0 M10 10l2 -2v8";
    public const string Again = "M4 12v-3a3 3 0 0 1 3 -3h13 M17 3l3 3l-3 3 M20 12v3a3 3 0 0 1 -3 3h-13 M7 21l-3 -3l3 -3";
    public const string Open = "M12 6h-6a2 2 0 0 0 -2 2v10a2 2 0 0 0 2 2h10a2 2 0 0 0 2 -2v-6 M11 13l9 -9 M15 4h5v5";
    public const string Hash = "M5 9l14 0 M5 15l14 0 M11 4l-4 16 M17 4l-4 16";
    public const string Dots = "M4 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0 M11 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0 M18 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0";
    public const string Pixels = "M4 4h6v6h-6z M14 14h6v6h-6z M14 4h6v6h-6z M4 14h6v6h-6z";
    public const string Crop = "M8 5v10a1 1 0 0 0 1 1h10 M5 8h10a1 1 0 0 1 1 1v10";
    public const string Undo = "M9 14l-4 -4l4 -4 M5 10h11a4 4 0 1 1 0 8h-1";
    public const string Redo = "M15 14l4 -4l-4 -4 M19 10h-11a4 4 0 1 0 0 8h1";
    /// <summary>everything ticked</summary>
    public const string All = "M7 12l5 5l10 -10 M2 12l5 5 M12 12l5 -5";
    public const string Check = "M5 12l5 5l10 -10";
    public const string Pointer = "M7.904 17.563a1.2 1.2 0 0 0 2.228 .308l2.09 -3.093l4.907 4.907a1.067 1.067 0 0 0 1.509 0l1.047 -1.047a1.067 1.067 0 0 0 0 -1.509l-4.907 -4.907l3.113 -2.09a1.2 1.2 0 0 0 -.309 -2.228l-13.582 -3.904l3.904 13.563z";
    public const string Swap = "M7 10h14l-4 -4 M17 14h-14l4 4";
    public const string Info = "M3 12a9 9 0 1 0 18 0a9 9 0 0 0 -18 0 M12 8h.01 M11 12h1v4h1";
    // the screenshot kinds (Blink's own drawings)
    public const string Area = "M6 5h12a2 2 0 0 1 2 2v10a2 2 0 0 1 -2 2h-12a2 2 0 0 1 -2 -2v-10a2 2 0 0 1 2 -2z";
    public const string Window = "M6 5h12a2.5 2.5 0 0 1 2.5 2.5v9a2.5 2.5 0 0 1 -2.5 2.5h-12a2.5 2.5 0 0 1 -2.5 -2.5v-9a2.5 2.5 0 0 1 2.5 -2.5z M3.5 9.2h17";
    public const string Screen = "M5 4h14a2 2 0 0 1 2 2v8.5a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-8.5a2 2 0 0 1 2 -2z M8.5 20.5h7 M12 16.5v4";

    private static readonly Dictionary<string, Geometry> Parsed = [];

    private static Geometry Geo(string data)
    {
        if (Parsed.TryGetValue(data, out var g)) return g;
        g = Geometry.Parse(data);
        g.Freeze();
        return Parsed[data] = g;
    }

    /// <summary>the single strokes of a symbol (they can move on their own)</summary>
    public static IEnumerable<Geometry> Strokes(string data) => data.Split(" M").Select((d, i) => Geo(i == 0 ? d : "M" + d));

    public static double Length(Geometry g)
    {
        double n = 0;
        foreach (var fig in g.GetFlattenedPathGeometry(.05, ToleranceType.Absolute).Figures)
        {
            var at = fig.StartPoint;
            foreach (var seg in fig.Segments)
                foreach (var p in seg is PolyLineSegment pl ? pl.Points : seg is LineSegment l ? [l.Point] : new PointCollection()) { n += (p - at).Length; at = p; }
            if (fig.IsClosed) n += (fig.StartPoint - at).Length;
        }
        return n;
    }

    public static FrameworkElement Make(string data, double size, Brush stroke, double thickness = 2, bool dashed = false)
    {
        var p = new System.Windows.Shapes.Path
        {
            Data = Geo(data),
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
        };
        if (dashed) { p.StrokeDashArray = new DoubleCollection([1.5, 1.3]); p.StrokeDashCap = PenLineCap.Flat; }
        var c = new System.Windows.Controls.Canvas { Width = 24, Height = 24 };
        c.Children.Add(p);
        return new System.Windows.Controls.Viewbox { Width = size, Height = size, Child = c, IsHitTestVisible = false };
    }

    /// <summary>symbol and Apple colour of each kind (Blink's clipboard-richtungen)</summary>
    public static (string Icon, Color Color) Kind(ClipKind k) => k switch
    {
        ClipKind.Link => (Link, Look.C("#0A84FF")),
        ClipKind.Code => (Code, Look.C("#BF5AF2")),
        ClipKind.Image => (Photo, Look.C("#FF9F0A")),
        ClipKind.Color => (Palette, Look.C("#30D158")),
        ClipKind.Address => (MapPin, Look.C("#FF453A")),
        ClipKind.File => (File, Look.C("#40C8E0")),
        _ => (Text, Look.C("#8E8E93")),
    };
}
