using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// Herausziehen (docs/mockups/kleine-animationen.html, A2): an entry pulled out of the list shrinks under the mouse to
/// a small slip and can be dropped into any other program; its row stays pale in the list meanwhile. One of several
/// marked ones takes the others along, as far as they fit into one drop.
/// </summary>
internal sealed partial class ClipWindow
{
    private const double Pale = .35, Pulled = 6;

    private bool _out;

    /// <summary>hands it to Windows and comes back when it was let go; replaced in tests</summary>
    internal static Func<UIElement, DataObject, DragDropEffects> Drag = (from, data) => DragDrop.DoDragDrop(from, data, DragDropEffects.Copy);

    /// <summary>a row or a picture can be pulled: pressed on it (its buttons keep their presses to themselves) and moved a little</summary>
    private void Pullable(FrameworkElement v, ClipEntry e)
    {
        Point? down = null;
        v.MouseLeftButtonDown += (_, ev) => down = _edit == null ? ev.GetPosition(v) : null;
        v.MouseLeftButtonUp += (_, _) => down = null;
        v.MouseLeave += (_, ev) => { if (ev.LeftButton != MouseButtonState.Pressed) down = null; };
        void Moved(MouseEventArgs ev)
        {
            if (down is not { } d) return;
            if (ev.LeftButton != MouseButtonState.Pressed) { down = null; return; }
            var way = ev.GetPosition(v) - d;
            if (Math.Abs(way.X) < Pulled && Math.Abs(way.Y) < Pulled) return;
            down = null;
            PullOut(e, v, d);
        }
        v.MouseMove += (_, ev) => Moved(ev);
        // a quick pull is off the row before it has moved far enough on it
        v.MouseLeave += (_, ev) => Moved(ev);
    }

    private void PullOut(ClipEntry e, FrameworkElement v, Point grab)
    {
        if (!_open || _out || _dragging) return;
        var list = _marked.Contains(e) && ClipStore.Together(_marked) ? _marked.ToList() : [e];
        DataObject data;
        try { data = _store.Data(list); }
        catch (Exception ex) { Log.Line("pull: " + ex.Message); return; }
        CloseMenu();
        HideInfo();
        QuickOff();
        _tips.Hide();
        var pale = list.Select(x => _views.TryGetValue(x, out var w) ? w as FrameworkElement : null).OfType<FrameworkElement>().ToList();
        foreach (var w in pale) Glide.Run(w, OpacityProperty, 1, Pale, .2, Glide.Soft);
        _out = true;
        var fx = DragDropEffects.None;
        var slip = MakeSlip(e, list.Count, v, grab);
        void Feedback(object s, GiveFeedbackEventArgs ev) { ev.UseDefaultCursors = true; ev.Handled = true; slip.Follow(); }
        v.GiveFeedback += Feedback;
        try
        {
            slip.Begin();
            fx = Drag(v, data);
        }
        catch (Exception ex) { Log.Line("pull: " + ex.Message); }
        finally
        {
            v.GiveFeedback -= Feedback;
            slip.End();
            _out = false;
        }
        foreach (var w in pale) Glide.Run(w, OpacityProperty, Pale, 1, .24, Glide.Soft);
        if (!_open) return;
        if (fx != DragDropEffects.None)
        {
            // dropped: as after pasting the list goes, and the keys belong to the program it was dropped into
            nint to = Native.TopAt(Native.Cursor());
            _eyes.Glad();
            Away(false);
            if (to != 0 && to != _hwnd) Native.ForceForeground(to);
        }
        else if (_hwnd != 0 && !IsActive && IsVisible) { Native.ForceForeground(_hwnd); Activate(); _search.Focus(); }
    }

    private static Slip MakeSlip(ClipEntry e, int count, FrameworkElement v, Point grab)
    {
        FrameworkElement what;
        Size small;
        if (e.Kind == ClipKind.Image)
        {
            small = new Size(84, 62);
            what = new Border { CornerRadius = new CornerRadius(12), Background = e.Thumb != null ? new ImageBrush(e.Thumb) { Stretch = Stretch.UniformToFill } : Surface2 };
        }
        else
        {
            small = new Size(196, 34);
            var icon = KindIcon(e, 22);
            icon.Margin = new Thickness(8, 0, 8, 0);
            var text = new TextBlock { Text = e.Line, FontSize = 12, Foreground = White, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            Grid.SetColumn(text, 1);
            var g = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() }, Children = { icon, text } };
            what = new Border { CornerRadius = new CornerRadius(17), Background = Surface, BorderBrush = Hairline, BorderThickness = new Thickness(.5), Child = g };
        }
        return new Slip(what, count, new Size(Math.Max(1, v.ActualWidth), Math.Max(1, v.ActualHeight)), small, grab);
    }

    /// <summary>the small slip under the mouse: a window of its own that takes neither focus nor clicks</summary>
    internal sealed class Slip : Window
    {
        private const double Pad = 24;
        private readonly Border _hold;
        private readonly Point _grab;
        private readonly Size _small;
        private nint _h;

        public Slip(FrameworkElement what, int count, Size from, Size small, Point grab)
        {
            (_grab, _small) = (grab, small);
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = ShowActivated = IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = Font;
            UseLayoutRounding = true;
            Title = "BlinkClip";
            Left = Top = -30000;
            Width = from.Width + small.Width + 2 * Pad;
            Height = from.Height + small.Height + 2 * Pad + 10;
            var both = new Grid { Children = { what } };
            if (count > 1)
            {
                var n = Parts.Number(count);
                (n.HorizontalAlignment, n.VerticalAlignment, n.Margin) = (HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -7, -6, 0));
                both.Children.Add(n);
            }
            _hold = new Border { Width = from.Width, Height = from.Height, Child = both, Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 6, Direction = 270, Opacity = .5, Color = Colors.Black } };
            Canvas.SetLeft(_hold, Pad);
            Canvas.SetTop(_hold, Pad);
            Content = new Canvas { Children = { _hold } };
        }

        /// <summary>off the row and small, just right below the tip of the mouse</summary>
        public void Shrink()
        {
            Glide.Run(_hold, Canvas.LeftProperty, Pad, Pad + _grab.X - 14, .24, Glide.Calm);
            Glide.Run(_hold, Canvas.TopProperty, Pad, Pad + _grab.Y + 10, .24, Glide.Calm);
            Glide.Run(_hold, WidthProperty, _hold.Width, _small.Width, .24, Glide.Calm);
            Glide.Run(_hold, HeightProperty, _hold.Height, _small.Height, .24, Glide.Calm);
            Glide.Run(_hold, OpacityProperty, 0, 1, .1, Glide.Soft);
        }

        public void Begin()
        {
#if DEBUG
            if (ClipStore.Quiet) { Shrink(); return; }      // tests: never on the screen
#endif
            _h = new WindowInteropHelper(this).EnsureHandle();
            Native.NoActivate(_h);
            Native.ClickThrough(_h, true);
            Follow();
            Show();
            Follow();
            Shrink();
            CompositionTarget.Rendering += Frame;
        }

        private void Frame(object? s, EventArgs e) => Follow();

        public void Follow()
        {
            if (_h == 0) return;
            var p = Native.Cursor();
            double s = VisualTreeHelper.GetDpi(this).DpiScaleX;
            Native.SetWindowPos(_h, Native.HWND_TOPMOST, p.X - (int)Math.Round((Pad + _grab.X) * s), p.Y - (int)Math.Round((Pad + _grab.Y) * s), 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        public void End()
        {
            CompositionTarget.Rendering -= Frame;
            Glide.Run(_hold, OpacityProperty, _hold.Opacity, 0, .14, Glide.Soft, 0, Close);
        }

#if DEBUG
        public Border Held => _hold;
#endif
    }
}
