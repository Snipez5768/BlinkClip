using System.Windows;
using System.Windows.Media.Animation;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// The moves chosen in docs/mockups/animationen.html. Every one starts where the thing stands right now and leaves
/// nothing behind: the value itself is the goal from the start, the animation only plays on top of it.
/// </summary>
internal static class Glide
{
    /// <summary>the feeling of everything: short, a little too far, back</summary>
    public static readonly Bezier Feel = new(.34, 1.45, .5, 1);
    public static readonly Bezier Soft = Bezier.Standard;
    /// <summary>as quick as Feel, but never too far (heights of windows)</summary>
    public static readonly Bezier Calm = new(.34, 1, .5, 1);

    public static void Run(DependencyObject o, DependencyProperty p, double from, double to, double sec, IEasingFunction ease, double wait = 0, Action? then = null)
    {
        var k = new DoubleAnimationUsingKeyFrames { Duration = S(wait + sec), FillBehavior = FillBehavior.Stop };
        k.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, At(0)));
        if (wait > 0) k.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, At(wait)));
        k.KeyFrames.Add(new EasingDoubleKeyFrame(to, At(wait + sec), ease));
        if (then != null) k.Completed += (_, _) => then();
        o.SetValue(p, to);
        ((IAnimatable)o).BeginAnimation(p, k);
    }

    /// <summary>through several values; the curve runs over the whole way. It ends on the last one</summary>
    public static void Along(DependencyObject o, DependencyProperty p, double sec, Bezier ease, params (double At, double V)[] keys)
    {
        o.SetValue(p, keys[^1].V);
        ((IAnimatable)o).BeginAnimation(p, new DoubleAnimation(0, 1, S(sec)) { EasingFunction = new Way(ease, keys), FillBehavior = FillBehavior.Stop });
    }

    public static void Set(DependencyObject o, DependencyProperty p, double v)
    {
        ((IAnimatable)o).BeginAnimation(p, null);
        o.SetValue(p, v);
    }

    private static KeyTime At(double s) => KeyTime.FromTimeSpan(TimeSpan.FromSeconds(s));

    /// <summary>straight from key to key; past the last one it goes on in the same direction</summary>
    public static double Between((double At, double V)[] keys, double p)
    {
        int i = 1;
        while (i < keys.Length - 1 && p > keys[i].At) i++;
        var (a, b) = (keys[i - 1], keys[i]);
        return a.V + (b.V - a.V) * (p - a.At) / (b.At - a.At);
    }

    private sealed class Way : EasingFunctionBase
    {
        private readonly Bezier _ease;
        private readonly (double, double)[] _keys;
        public Way(Bezier ease, (double, double)[] keys) { (_ease, _keys) = (ease, keys); EasingMode = EasingMode.EaseIn; }
        protected override double EaseInCore(double t) => Between(_keys, _ease.Ease(t));
        protected override Freezable CreateInstanceCore() => new Way(_ease, _keys);
    }
}
