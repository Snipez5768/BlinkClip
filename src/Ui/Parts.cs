using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>The small iOS-like parts of the Win + V window and its settings page (docs/mockups/win-v-neu.html).</summary>
internal static class Parts
{
    public static readonly SolidColorBrush Red = B("#FF453A");
    public static readonly SolidColorBrush Green = B("#30D158");
    public static readonly SolidColorBrush Line = B("#2C2C2E");

    /// <summary>a round little button (26 px) with an icon or a word; primary = blue</summary>
    public static Border Mini(string? icon, string? text, Action click, string? tip = null, bool primary = false, Brush? fg = null)
    {
        var ink = new SolidColorBrush(fg is SolidColorBrush f ? f.Color : Colors.White);
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var ico = icon != null ? new Symbol(icon, 13, ink) : null;
        var label = text != null ? new TextBlock { Text = text, FontSize = 11.5, Foreground = ink, Margin = new Thickness(icon != null ? 4 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } : null;
        if (ico != null) sp.Children.Add(ico);
        if (label != null) sp.Children.Add(label);
        var b = new Border
        {
            Height = 26, MinWidth = 26, Padding = new Thickness(text != null ? 9 : 0, 0, text != null ? 9 : 0, 0), CornerRadius = new CornerRadius(13),
            Child = sp, Cursor = Cursors.Hand, Margin = new Thickness(4, 0, 0, 0), ToolTip = tip, VerticalAlignment = VerticalAlignment.Center,
        };
        _ = new Knob(b, ico, label, ink, (primary ? Blue : Surface2).Color, ink.Color, click);
        return b;
    }

    /// <summary>a round icon button for the header (30 px)</summary>
    public static Border Round(string icon, Action click, string name, string? key = null, Lens? lens = null)
    {
        var ink = new SolidColorBrush(IconRest.Color);
        var ico = new Symbol(icon, 15, ink);
        var b = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Cursor = Cursors.Hand, Child = ico, Margin = new Thickness(6, 0, 0, 0) };
        _ = new Knob(b, ico, null, ink, Surface.Color, Colors.White, click, lens);
        Tip(b, name, key);
        return b;
    }

    /// <summary>a numbered blue circle for marked entries; it pops in</summary>
    public static Border Number(int n, double size = 20)
    {
        var s = new ScaleTransform(.2, .2);
        var b = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = Green, RenderTransform = s, RenderTransformOrigin = new Point(.5, .5),
            Child = new TextBlock { Text = n.ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
        };
        var a = new DoubleAnimation(.2, 1, S(.3)) { EasingFunction = Bezier.Pop };
        s.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        return b;
    }

    /// <summary>a key cap of the footer hints</summary>
    public static Border Cap(string k, double size = 10) => new()
    {
        MinWidth = 16, Height = 16, Padding = new Thickness(4, 0, 4, 0), CornerRadius = new CornerRadius(4), Background = Surface2, Margin = new Thickness(0, 0, 3, 0),
        Child = new TextBlock { Text = k, FontSize = size, Foreground = Gray2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    // ---------------------------------------------------------------- settings parts

    /// <summary>the iOS switch: green when on, the knob springs over</summary>
    public static FrameworkElement Switch(bool on, Action<bool> changed)
    {
        bool state = on;
        var t = new TranslateTransform(on ? 16 : 0, 0);
        var bg = new SolidColorBrush(on ? Green.Color : C("#3A3A3C"));
        var knob = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = White, RenderTransform = t, HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(2, 0, 0, 0), Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Direction = 270, Opacity = .3 },
        };
        var b = new Border { Width = 40, Height = 24, CornerRadius = new CornerRadius(12), Background = bg, Child = knob, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
        b.MouseLeftButtonDown += (_, e) => e.Handled = true;
        b.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            state = !state;
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(state ? 16 : 0, S(.3)) { EasingFunction = new Bezier(.3, 1.4, .5, 1) });
            bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(state ? Green.Color : C("#3A3A3C"), S(.25)));
            changed(state);
        };
        return b;
    }

    /// <summary>− value +</summary>
    public static FrameworkElement Stepper(int value, int min, int max, int step, Action<int> changed)
    {
        int v = value;
        var num = new TextBlock { Text = v.ToString(), MinWidth = 34, TextAlignment = TextAlignment.Center, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        num.SetValue(System.Windows.Documents.Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
        Border Btn(string s, int d)
        {
            var b = new Border { Width = 28, Height = 26, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = new TextBlock { Text = s, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            b.MouseEnter += (_, _) => b.Background = Chosen;
            b.MouseLeave += (_, _) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonDown += (_, e) => e.Handled = true;
            b.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                int nv = Math.Clamp(v + d, min, max);
                if (nv == v) return;
                v = nv;
                num.Text = v.ToString();
                changed(v);
            };
            return b;
        }
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(Btn("−", -step));
        sp.Children.Add(num);
        sp.Children.Add(Btn("+", step));
        return new Border { CornerRadius = new CornerRadius(9), Background = Surface2, Child = sp, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>a line with a knob to drag, the value beside it; changed while dragging, done when let go</summary>
    public static FrameworkElement Slider(int value, int min, int max, int step, string unit, Action<int> changed, Action done)
    {
        const double W = 110, D = 18;
        int v = value;
        var num = new TextBlock { MinWidth = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
        var fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Blue, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        var knob = new Border { Width = D, Height = D, CornerRadius = new CornerRadius(D / 2), Background = White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Direction = 270, Opacity = .3 } };
        var g = new Grid { Width = W, Height = 28, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        g.Children.Add(new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Chosen, VerticalAlignment = VerticalAlignment.Center });
        g.Children.Add(fill);
        g.Children.Add(knob);
        void Show()
        {
            double x = (double)(v - min) / (max - min) * (W - D);
            knob.Margin = new Thickness(x, 0, 0, 0);
            fill.Width = x + D / 2;
            num.Text = v + unit;
        }
        void At(double x)
        {
            int nv = Math.Clamp(min + (int)Math.Round((x - D / 2) / (W - D) * (max - min) / step) * step, min, max);
            if (nv == v) return;
            v = nv;
            Show();
            changed(v);
        }
        g.MouseLeftButtonDown += (_, e) => { e.Handled = true; g.CaptureMouse(); At(e.GetPosition(g).X); };
        g.MouseMove += (_, e) => { if (g.IsMouseCaptured) At(e.GetPosition(g).X); };
        g.MouseLeftButtonUp += (_, e) => { e.Handled = true; g.ReleaseMouseCapture(); };
        g.LostMouseCapture += (_, _) => done();
        Show();
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(g);
        sp.Children.Add(num);
        return sp;
    }

    /// <summary>a segmented control (Bereich | Fenster | Ganz)</summary>
    public static FrameworkElement Segments(string[] items, int chosen, Action<int> changed)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        var boxes = new List<(Border B, TextBlock T)>();
        void Paint(int c)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                boxes[i].B.Background = i == c ? B("#636366") : Brushes.Transparent;
                boxes[i].T.Foreground = i == c ? White : Gray2;
            }
        }
        for (int i = 0; i < items.Length; i++)
        {
            int k = i;
            var t = new TextBlock { Text = items[i], FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Padding = new Thickness(10, 4, 10, 4), CornerRadius = new CornerRadius(7), Child = t, Cursor = Cursors.Hand, Margin = new Thickness(i == 0 ? 0 : 2, 0, 0, 0) };
            b.MouseLeftButtonDown += (_, e) => e.Handled = true;
            b.MouseLeftButtonUp += (_, e) => { e.Handled = true; Paint(k); changed(k); };
            boxes.Add((b, t));
            sp.Children.Add(b);
        }
        Paint(chosen);
        return new Border { CornerRadius = new CornerRadius(9), Background = Surface2, Padding = new Thickness(2), Child = sp, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>the keys of a combination as key caps</summary>
    public static void Keys(Panel into, IEnumerable<string> keys, bool recording)
    {
        into.Children.Clear();
        if (recording)
        {
            into.Children.Add(new Border
            {
                Height = 24, Padding = new Thickness(9, 0, 9, 0), CornerRadius = new CornerRadius(6), Background = B("#330A84FF"), BorderBrush = Blue, BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = Loc("Press keys …", "Tasten drücken …"), FontSize = 11, Foreground = B("#64B5FF"), VerticalAlignment = VerticalAlignment.Center },
            });
            return;
        }
        foreach (var k in keys)
            into.Children.Add(new Border
            {
                MinWidth = 22, Height = 24, Padding = new Thickness(7, 0, 7, 0), CornerRadius = new CornerRadius(6), Background = Surface2, Margin = new Thickness(3, 0, 0, 0),
                BorderBrush = B("#48484A"), BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new TextBlock { Text = k, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
    }

    /// <summary>a card of rows with hairlines between them (iOS grouped list)</summary>
    public static Border Card(params FrameworkElement[] rows)
    {
        var sp = new StackPanel();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) sp.Children.Add(new Border { Height = .5, Background = Line, Margin = new Thickness(12, 0, 0, 0) });
            sp.Children.Add(rows[i]);
        }
        return new Border { CornerRadius = new CornerRadius(14), Background = Surface, Child = sp, ClipToBounds = true };
    }

    /// <summary>one row: title (and a small line under it) left, the control right</summary>
    public static Grid Row(string title, string? sub, FrameworkElement? control, out TextBlock titleBlock)
    {
        var g = new Grid { MinHeight = 44, Margin = new Thickness(12, 0, 12, 0) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 10, 6) };
        titleBlock = new TextBlock { Text = title, FontSize = 13, TextWrapping = TextWrapping.Wrap };
        left.Children.Add(titleBlock);
        if (sub != null) left.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });
        g.Children.Add(left);
        if (control != null)
        {
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
        }
        return g;
    }

    // ------------------------------------------------------------ Blink-style buttons (round, with a name bubble)

    private static readonly SolidColorBrush IconRest = B("#AEAEB2");
    private static readonly ControlTemplate BubbleTemplate = MakeBubble();

    private static ControlTemplate MakeBubble()
    {
        var b = new FrameworkElementFactory(typeof(Border));
        b.SetValue(Border.BackgroundProperty, Surface);
        b.SetValue(Border.BorderBrushProperty, Hairline);
        b.SetValue(Border.BorderThicknessProperty, new Thickness(.5));
        b.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        b.SetValue(Border.PaddingProperty, new Thickness(8, 4, 8, 5));
        b.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var t = new ControlTemplate(typeof(ToolTip)) { VisualTree = b };
        t.Seal();
        return t;
    }

    /// <summary>a small dark bubble over the element with its name and, grey, its key</summary>
    public static ToolTip Bubble(string name, string? key = null)
    {
        var t = new TextBlock { FontSize = 11.5, Foreground = White, FontFamily = Font };
        t.Inlines.Add(new System.Windows.Documents.Run(name));
        if (key != null) t.Inlines.Add(new System.Windows.Documents.Run("  " + key) { Foreground = Gray });
        return new ToolTip
        {
            Content = t, Template = BubbleTemplate, HasDropShadow = false, Placement = System.Windows.Controls.Primitives.PlacementMode.Custom,
            CustomPopupPlacementCallback = (popup, target, _) => [new System.Windows.Controls.Primitives.CustomPopupPlacement(new Point((target.Width - popup.Width) / 2, -popup.Height - 6), System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal)],
        };
    }

    /// <summary>the name bubble that glides from button to button (the window needs a Tips layer)</summary>
    public static void Tip(FrameworkElement el, string name, string? key = null, string? hint = null) => Tips.Give(el, name, key, hint);

    /// <summary>a round symbol button without a surface (grey, under the mouse white and bigger); on = filled (blue or the given colour)</summary>
    public static Border Icon(string icon, Action click, string name, string? key = null, bool danger = false, bool on = false, Brush? onBg = null, double size = 30, Lens? lens = null)
    {
        var ink = new SolidColorBrush(on ? Colors.White : IconRest.Color);
        var ico = new Symbol(icon, 15, ink);
        var b = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = on ? onBg ?? Blue : Brushes.Transparent, Cursor = Cursors.Hand,
            Child = ico, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 1, 0),
        };
        _ = new Knob(b, ico, null, ink, null, danger ? C("#FF5A50") : Colors.White, click, lens);
        Tip(b, name, key);
        return b;
    }

    /// <summary>the main button: blue (Einfügen) or green (Alle einfügen)</summary>
    public static Border Pill(string? icon, string text, Action click, string? name = null, string? key = null, bool green = false)
    {
        var ink = new SolidColorBrush(green ? Colors.Black : Colors.White);
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var ico = icon != null ? new Symbol(icon, 13, ink) : null;
        if (ico != null) sp.Children.Add(ico);
        var label = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(icon != null ? 5 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(label);
        var b = new Border { Height = 30, Padding = new Thickness(icon != null ? 10 : 13, 0, 13, 0), CornerRadius = new CornerRadius(15), Child = sp, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
        _ = new Knob(b, ico, label, ink, (green ? Green : Blue).Color, ink.Color, click);
        if (name != null) Tip(b, name, key);
        return b;
    }

    /// <summary>the wheel scrolls as far as it was turned (a mouse notch = 48 px), so touchpads and smooth wheels glide instead of jumping three lines per message</summary>
    public static ScrollViewer Smooth(this ScrollViewer sv)
    {
        sv.PreviewMouseWheel += (_, e) =>
        {
            if (sv.ScrollableHeight <= 0) return;
            e.Handled = true;
            sv.ScrollToVerticalOffset(Math.Clamp(sv.VerticalOffset - e.Delta * 0.4, 0, sv.ScrollableHeight));
        };
        return sv;
    }

    /// <summary>marks the titles made by <see cref="Group"/></summary>
    public const string GroupTag = "group";

    public static TextBlock Group(string title) => new()
    {
        Tag = GroupTag,
        Text = title.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Gray, Margin = new Thickness(4, 14, 4, 6),
    };
}
