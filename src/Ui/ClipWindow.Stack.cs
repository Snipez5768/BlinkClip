using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

// The timeline in the Stapel card. Everything in it stands on numbered places, Step apart. Taking entries out with
// their ✕ brings the next ✕ to the same spot, and the card keeps its size until the mouse has left it.
internal sealed partial class ClipWindow
{
    /// <summary>what was drawn last: every move starts from where it stands right now, in the middle of a move too</summary>
    private sealed record Drawn(Grid Host, Dictionary<ClipEntry, (Border Row, double Y, TranslateTransform T)> Rows, double FreeY, TranslateTransform FreeT, double LineY, TranslateTransform LineT, Border Line, Border Fill);

    private Drawn? _drawn;
    private ScrollViewer? _stackScroll;
    private Func<bool> _overCard;
    /// <summary>the card keeps its size; _slots: the places it has, _gap: how many of them are empty at the top</summary>
    private bool _held;
    private int _slots, _gap;

    /// <summary>the ✕ of an entry. The next one moves up to the mouse; after the last one the others come down to it</summary>
    private void TakeOut(ClipEntry e)
    {
        int at = _marked.IndexOf(e);
        if (at < 0) return;
        _marked.RemoveAt(at);
        if (!_held) _gap = 0;
        _held = _marked.Count > 0 && _overCard();
        if (_held && at == _marked.Count) _gap++;
        Mark();
        PaintBottom();
    }

    /// <summary>the mouse has gone: the card gets the size it needs</summary>
    private void ReleaseStack()
    {
        if (!_held || !_open || _dragFrom >= 0 || _overCard()) return;
        _held = false;
        PaintStackCard();
    }

    /// <summary>the timeline: grey line to the free place, green line down to the last entry, a numbered dot per entry</summary>
    private void StackItems(bool animate)
    {
        if (_stackList == null) return;
        var host = _stackList;
        var old = animate ? _drawn : null;
        double hostWas = old == null ? 0 : old.Host.ActualHeight;
        int n = _marked.Count;
        if (!_held) (_gap, _slots) = (0, n + 1);
        _slots = Math.Max(_slots, _gap + n + 1);
        host.Children.Clear();
        _stackRows.Clear();

        static double Now(double y, TranslateTransform t) => y + t.Y;
        void Go(TranslateTransform t, double? from, double to, Action? then = null)
        {
            if (from is { } y && Math.Abs(y - to) > .5) Glide.Run(t, TranslateTransform.YProperty, y - to, 0, Glides, Glide.Feel, 0, then); else then?.Invoke();
        }
        void Grow(FrameworkElement el, double? from, double to)
        {
            el.Height = to;
            // too far is only possible where something is left
            if (from is { } h && Math.Abs(h - to) > .5) Glide.Run(el, HeightProperty, h, to, Glides, to < Step || h < Step ? Glide.Calm : Glide.Feel);
        }

        // ---- the lines
        double top = _gap * Step;
        var lineT = new TranslateTransform();
        var line = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Background = Surface, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10.5, top + 20, 0, 0), RenderTransform = lineT };
        var fill = new Border
        {
            Width = 3, CornerRadius = new CornerRadius(1.5), Background = Parts.Green, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10.5, top + 20, 0, 0), RenderTransform = lineT,
            Effect = new DropShadowEffect { Color = Parts.Green.Color, BlurRadius = 10, ShadowDepth = 0, Opacity = .6 },
        };
        Grow(line, old?.Line.ActualHeight, n * Step);
        Grow(fill, old?.Fill.ActualHeight ?? (animate ? 0 : null), (n - 1) * Step);
        Go(lineT, old == null ? null : Now(old.LineY, old.LineT), top);
        host.Children.Add(line);
        host.Children.Add(fill);

        // ---- the entries
        var rows = new Dictionary<ClipEntry, (Border, double, TranslateTransform)>();
        for (int i = 0; i < n; i++)
        {
            int at = i;
            var e = _marked[i];
            double y = (_gap + i) * Step;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (e.Kind == ClipKind.Image && e.Thumb != null)
                g.Children.Add(new Border { Width = 34, Height = 24, CornerRadius = new CornerRadius(5), Background = new ImageBrush(e.Thumb) { Stretch = Stretch.UniformToFill }, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            var t = new TextBlock { Text = e.Kind == ClipKind.Image ? (e.Shot ? Loc("Screenshot ", "Screenshot ") : Loc("Image ", "Bild ")) + Ago(e.Time) : e.Line, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            var x = Parts.Icon(Icons.X, () => TakeOut(e), Loc("Take out", "Herausnehmen"), size: 24);
            Grid.SetColumn(x, 2);
            g.Children.Add(x);
            var item = new Border { Child = g, CornerRadius = new CornerRadius(12), Background = Surface, Padding = new Thickness(10, 0, 4, 0), BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1.5) };
            Grid.SetColumn(item, 1);

            var dot = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Parts.Green, BorderBrush = Brushes.Black, BorderThickness = new Thickness(2.5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            var glide = new TranslateTransform();
            var rowG = new Grid { RenderTransform = glide };
            rowG.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rowG.ColumnDefinitions.Add(new ColumnDefinition());
            rowG.Children.Add(dot);
            rowG.Children.Add(item);
            var move = new TranslateTransform();
            var lift = new ScaleTransform(1, 1);
            var row = new Border { Child = rowG, Height = 40, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, y, 0, 0), Cursor = Cursors.SizeNS, Background = Brushes.Transparent, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { lift, move } }, Tag = (dot, item, lift, move) };
            // the row stands at its place at once and only its content glides there: a quick next click already counts
            bool OnX() => Where(row).X > row.ActualWidth - 32;
            row.MouseLeftButtonDown += (_, ev) => { ev.Handled = true; if (!OnX()) StartStackDrag(at, Where(host).Y); };
            row.MouseLeftButtonUp += (_, ev) => { if (_dragFrom < 0 && OnX()) { ev.Handled = true; TakeOut(e); } };
            if (old != null && old.Rows.TryGetValue(e, out var o))
            {
                rowG.IsHitTestVisible = false;
                Go(glide, Now(o.Y, o.T), y, () => rowG.IsHitTestVisible = true);
            }
            else if (animate)
            {
                // the new one slides in, its dot pops
                var tt = new TranslateTransform(18, 0);
                item.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(18, 0, S(.45)) { EasingFunction = new Bezier(.34, 1.3, .5, 1), BeginTime = TimeSpan.FromSeconds(.1) });
                item.Opacity = 0;
                item.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.25)) { BeginTime = TimeSpan.FromSeconds(.1) });
                Pop(dot, .25);
            }
            host.Children.Add(row);
            _stackRows.Add(row);
            rows[e] = (row, y, glide);
        }

        // ---- the free place for the next one
        var ring = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Brushes.Black, BorderBrush = Chosen, BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var free = new Border
        {
            CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.5),
            BorderBrush = new DrawingBrush { Viewport = new Rect(0, 0, 8, 8), ViewportUnits = BrushMappingMode.Absolute, TileMode = TileMode.Tile, Drawing = new GeometryDrawing(Surface2, null, new RectangleGeometry(new Rect(0, 0, 4, 4))) },
            Child = new TextBlock { Text = Loc("next entry …", "nächster Eintrag …"), FontSize = 11.5, Foreground = B("#636366"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        Grid.SetColumn(free, 1);
        double freeY = (_gap + n) * Step;
        var freeT = new TranslateTransform();
        var freeG = new Grid { Height = 40, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, freeY, 0, 0), RenderTransform = freeT };
        freeG.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        freeG.ColumnDefinitions.Add(new ColumnDefinition());
        freeG.Children.Add(ring);
        freeG.Children.Add(free);
        Go(freeT, old == null ? null : Now(old.FreeY, old.FreeT), freeY);
        host.Children.Add(freeG);

        // ---- taken out: away to the right, like in the list
        if (old != null)
            foreach (var (e, o) in old.Rows.Where(r => !rows.ContainsKey(r.Key)))
            {
                o.Row.Width = o.Row.ActualWidth;
                (VisualTreeHelper.GetParent(o.Row) as Panel)?.Children.Remove(o.Row);
                o.Row.IsHitTestVisible = false;
                Panel.SetZIndex(o.Row, -1);     // behind the one that comes to its place
                host.Children.Add(o.Row);
                Fly(o.Row);
            }

        double tall = _slots * Step - 5;
        host.Height = tall;
        if (hostWas > 0 && Math.Abs(hostWas - tall) > .5) Glide.Run(host, HeightProperty, hostWas, tall, Glides, Glide.Calm);
        _stackShown = n;
        _drawn = new Drawn(host, rows, freeY, freeT, top, lineT, line, fill);
    }
}
