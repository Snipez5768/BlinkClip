using System.Windows;
using System.Windows.Controls;

namespace BlinkClip.Ui;

/// <summary>
/// What the Win+V window consists of: the panel, the Stapel card beside it and the name bubbles. The stage has one
/// height from opening to closing. Only what stands on it changes its size: a window that changes its own size (and
/// then its place) on the screen is seen jumping.
/// </summary>
internal sealed class Stage(FrameworkElement panel, FrameworkElement card) : Panel
{
    private double _tall, _at;
    private bool _up;

    /// <summary>the height it has at least; it grows when something does not fit, and never shrinks by itself</summary>
    public double Tall { get => _tall; set { _tall = value; InvalidateMeasure(); } }

    /// <summary>up: the panel stands on this line (its height moves upwards), otherwise it hangs from it</summary>
    public void Stand(double at, bool up) { (_at, _up) = (at, up); InvalidateArrange(); }

    public double PanelHeight => panel.DesiredSize.Height;

    /// <summary>the panel's upper edge for as long as it is set (settings page); otherwise it follows from Stand</summary>
    public static readonly DependencyProperty HangProperty = DependencyProperty.Register("Hang", typeof(double), typeof(Stage), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsArrange));

    /// <summary>where the panel's upper edge is right now</summary>
    public double Top { get; private set; }

    /// <summary>where it belongs with this height</summary>
    public double TopFor(double height) => Math.Max(0, _up ? _at - height : Math.Min(_at, ActualHeight - height));

    protected override Size MeasureOverride(Size room)
    {
        double w = 0;
        foreach (UIElement c in InternalChildren) { c.Measure(new Size(room.Width, double.PositiveInfinity)); w = Math.Max(w, c.DesiredSize.Width); }
        double h = Math.Max(panel.DesiredSize.Height, card.DesiredSize.Height);
        if (_tall > 0) h = _tall = Math.Max(_tall, h);
        return new Size(double.IsInfinity(room.Width) ? w : Math.Min(w, room.Width), h);
    }

    protected override Size ArrangeOverride(Size size)
    {
        double ph = panel.DesiredSize.Height, ch = card.DesiredSize.Height;
        double hang = (double)GetValue(HangProperty);
        double top = Top = !double.IsNaN(hang) ? hang : Math.Max(0, _up ? _at - ph : Math.Min(_at, size.Height - ph));
        // the card begins where the panel begins; when it is the higher one it moves up instead of out of the window
        double side = Math.Max(0, Math.Min(top, (_up ? Math.Max(_at, top + ph) : size.Height) - ch));
        foreach (UIElement c in InternalChildren)
            c.Arrange(c == panel ? new Rect(0, top, size.Width, ph) : c == card ? new Rect(0, side, size.Width, ch) : new Rect(size));
        return size;
    }
}
