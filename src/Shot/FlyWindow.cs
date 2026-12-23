using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace BlinkClip.Shot;

/// <summary>
/// The cut-out on its way into the corner card: a small window of its own. It has no clock: the card moves it every
/// frame, so it lands exactly in the place of the card's picture.
/// </summary>
internal sealed class FlyWindow : Window
{
    private const double Pad = 30;
    private readonly double _s, _w0, _h0;
    private readonly RectangleGeometry _clip;
    private nint _hwnd;

    /// <summary>where it starts: the middle of the cut-out, physical px</summary>
    public Point From { get; }
    /// <summary>its size in DIPs (the thumbnail is a part of it)</summary>
    public double W0 => _w0;

    public FlyWindow(BitmapSource crop, Native.RECT from, double scale)
    {
        _s = scale;
        _w0 = from.W / _s;
        _h0 = from.H / _s;
        From = new Point(from.Left + from.W / 2.0, from.Top + from.H / 2.0);

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        IsHitTestVisible = false;
        Left = -30000; Top = -30000; Width = 10; Height = 10;
        Title = "BlinkClip";

        _clip = new RectangleGeometry(new Rect(0, 0, _w0, _h0), 2, 2);
        var img = new Image { Source = crop, Width = _w0, Height = _h0, Stretch = Stretch.Fill, Clip = _clip };
        var lift = new Border { Child = img, Margin = new Thickness(Pad), Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 8, Direction = 270, Opacity = .35 } };
        var g = new Grid { Width = _w0 + 2 * Pad, Height = _h0 + 2 * Pad };
        g.Children.Add(lift);
        Content = new Viewbox { Stretch = Stretch.Fill, Child = g };

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.NoActivate(_hwnd);
            Move(From.X, From.Y, 1, 2);
        };
    }

    /// <summary>centre (physical px), size k (1 = as cut out) and the corner radius it shows at that size (DIPs)</summary>
    public void Move(double cx, double cy, double k, double radius)
    {
        k = Math.Max(.01, k);
        _clip.RadiusX = _clip.RadiusY = radius / k;
        int w = Math.Max(2, (int)Math.Round((_w0 + 2 * Pad) * _s * k)), h = Math.Max(2, (int)Math.Round((_h0 + 2 * Pad) * _s * k));
        if (_hwnd != 0) Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, (int)Math.Round(cx - w / 2.0), (int)Math.Round(cy - h / 2.0), w, h, Native.SWP_NOACTIVATE);
    }
}
