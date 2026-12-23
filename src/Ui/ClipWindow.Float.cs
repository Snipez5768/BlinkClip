using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// What rises out of the lower edge of the panel (docs/mockups/kleine-animationen.html, D2 and F2): the capsule for
/// everything marked, and after deleting the pill with the clock that says how long Rückgängig still stands there.
/// One of them at a time; the key hints under it make room.
/// </summary>
internal sealed partial class ClipWindow
{
    private const double Below = 46;        // so far under its place it starts

    /// <summary>as big as the panel and cut like it, so they really come out of its edge; what is empty lets the mouse through</summary>
    private readonly Grid _float = new();
    private enum Floats { Nothing, Marked, Undo, Note }
    private Floats _floats;
    private Border? _floatBar;
    private TextBlock? _floatText;
    private Border? _floatNum, _floatAll;
    private Ellipse? _clock;

    /// <summary>something to say for two seconds</summary>
    private string? _note;
    private readonly System.Diagnostics.Stopwatch _undoSince = new();

    private void PaintFloat()
    {
        var want = _onSettings ? Floats.Nothing : _note != null ? Floats.Note : _marked.Count > 0 ? Floats.Marked : _undoText != null ? Floats.Undo : Floats.Nothing;
        if (want != _floats)
        {
            if (_floatBar is { } old)
            {
                old.IsHitTestVisible = false;
                Glide.Run(old.RenderTransform, TranslateTransform.YProperty, ((TranslateTransform)old.RenderTransform).Y, Below, .2, Glide.Soft);
                Glide.Run(old, OpacityProperty, old.Opacity, 0, .18, Glide.Soft, 0, () => _float.Children.Remove(old));
            }
            _floats = want;
            (_floatBar, _floatText, _floatNum, _floatAll, _clock) = (null, null, null, null, null);
            if (_bottom.Child is { } hints)
            {
                hints.IsHitTestVisible = want == Floats.Nothing;
                Glide.Run(hints, OpacityProperty, hints.Opacity, want == Floats.Nothing ? 1 : 0, .16, Glide.Soft);
            }
            VoidEyes();     // pill and big eyes want the same place
            if (want == Floats.Nothing) return;
            _floatBar = want switch { Floats.Marked => MarkedBar(), Floats.Undo => UndoBar(), _ => NoteBar() };
            var at = new TranslateTransform();
            _floatBar.RenderTransform = at;
            _float.Children.Add(_floatBar);
            Glide.Run(at, TranslateTransform.YProperty, Below, 0, .4, Glide.Feel);
            Glide.Run(_floatBar, OpacityProperty, 0, 1, .14, Glide.Soft);
        }
        if (want == Floats.Undo)
        {
            _floatText!.Text = _undoText;
            Tick();
        }
        else if (want == Floats.Marked)
        {
            var num = (TextBlock)_floatNum!.Child;
            string n = _marked.Count.ToString();
            if (num.Text != n) { if (num.Text.Length > 0) Hop(_floatNum, 0); num.Text = n; }
            _floatAll!.Opacity = _flat.All(_marked.Contains) ? .35 : 1;
        }
    }

    private static Border FloatBar(Panel inside, Thickness pad) => new()
    {
        Height = 38, CornerRadius = new CornerRadius(19), Background = Surface, BorderBrush = Hairline, BorderThickness = new Thickness(.5), Padding = pad, Child = inside, Cursor = Cursors.Arrow,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 8),
        Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 5, Direction = 270, Opacity = .55, Color = Colors.Black },
    };

    private Border MarkedBar()
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        _floatNum = new Border
        {
            MinWidth = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Parts.Green, Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        sp.Children.Add(_floatNum);
        var lens = new Lens();
        _floatAll = Parts.Icon(Icons.All, MarkAll, Loc("Select all", "Alle auswählen"), Loc("Ctrl A", "Strg A"), lens: lens);
        sp.Children.Add(_floatAll);
        sp.Children.Add(Parts.Icon(Icons.X, UnmarkAll, Loc("Deselect all", "Alle abwählen"), "Esc", lens: lens));
        sp.Children.Add(Parts.Icon(Icons.Trash, () => Delete(_marked.ToList()), Loc("Delete selected", "Ausgewählte löschen"), Loc("Del", "Entf"), danger: true, lens: lens));
        return FloatBar(sp, new Thickness(9, 0, 6, 0));
    }

    private Border UndoBar()
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        _clock = new Ellipse { Width = 18, Height = 18, Stroke = White, StrokeThickness = 2, StrokeDashArray = [ClockRound], RenderTransform = new RotateTransform(-90), RenderTransformOrigin = new Point(.5, .5) };
        sp.Children.Add(new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { new Ellipse { Width = 18, Height = 18, Stroke = Chosen, StrokeThickness = 2 }, _clock } });
        _floatText = new TextBlock { FontSize = 12, Foreground = Gray2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 8, 0) };
        sp.Children.Add(_floatText);
        var b = Parts.Mini(Icons.Undo, Loc("Undo", "Rückgängig"), BringBack);
        b.Margin = new Thickness(0);
        Parts.Tip(b, Loc("Brings it back", "Holt es zurück"), Loc("Ctrl Z", "Strg Z"));
        sp.Children.Add(b);
        return FloatBar(sp, new Thickness(10, 0, 5, 0));
    }

    private Border NoteBar() => FloatBar(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = _note, FontSize = 12, Foreground = Gray2 } } }, new Thickness(16, 0, 16, 0));

    /// <summary>the way round the ring, counted in its thickness (as WPF counts dashes)</summary>
    private const double ClockRound = Math.PI * 16 / 2;

    /// <summary>the ring runs empty in exactly the time the pill still stands there</summary>
    private void Tick()
    {
        double gone = Math.Min(1, _undoSince.Elapsed / _undoGoes.Interval);
        var a = new DoubleAnimation(ClockRound * gone, ClockRound, _undoGoes.Interval * (1 - gone));
        Timeline.SetDesiredFrameRate(a, 30);
        _clock!.BeginAnimation(Shape.StrokeDashOffsetProperty, a);
    }
}
