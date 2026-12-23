using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// The list and the settings page (docs/mockups/einstellungen-oeffnen.html, 4): they hang together like one long strip.
/// The list runs out at the top and pulls the settings in from below; their groups arrive one after the other and
/// spring into place. The eyes lie over both and stay where they are.
/// </summary>
internal sealed partial class ClipWindow
{
    private const double HeadTall = 46;     // both heads: 14 above, 32 high

    /// <summary>one page: a head that only fades, and below it what runs. While it runs it is cut off under the head,
    /// so that nothing passes through the eyes</summary>
    private sealed class Strip
    {
        public readonly StackPanel Page = new();
        public readonly UIElement Head;
        public readonly TranslateTransform Run = new(), HeadAt = new();
        private readonly Grid _cut = new();

        public Strip(UIElement head, params UIElement[] below)
        {
            var run = new StackPanel { RenderTransform = Run };
            foreach (var b in below) run.Children.Add(b);
            _cut.Children.Add(run);
            Head = head;
            Head.RenderTransform = HeadAt;
            Page.Children.Add(head);
            Page.Children.Add(_cut);
        }

        public void Cut(bool on) => _cut.Clip = on ? new RectangleGeometry(new Rect(0, 0, 4000, 4000)) : null;

        public void Rest()
        {
            Cut(false);
            Page.IsHitTestVisible = true;
            Glide.Set(Run, TranslateTransform.YProperty, 0);
            Glide.Set(HeadAt, TranslateTransform.YProperty, 0);
            Glide.Set(Head, OpacityProperty, 1);
        }
    }

    /// <summary>a title of the settings with everything up to the next one</summary>
    private sealed record Group(TranslateTransform At, List<UIElement> Parts);

    private readonly Strip _listStrip;
    private Strip? _setStrip;
    private List<Group> _setGroups = [];
    private int _pageGen;

    /// <summary>how far a group hangs back behind the strip</summary>
    private static double Behind(int i) => 44 + 46 * Math.Min(i, 3);

    private FrameworkElement SettingsPage(UIElement head, StackPanel body, UIElement scroll)
    {
        _setGroups = [];
        foreach (UIElement el in body.Children)
        {
            if (_setGroups.Count == 0 || el is TextBlock { Tag: Parts.GroupTag }) _setGroups.Add(new Group(new TranslateTransform(), []));
            el.RenderTransform = _setGroups[^1].At;
            _setGroups[^1].Parts.Add(el);
        }
        _setStrip = new Strip(head, scroll);
        return _setStrip.Page;
    }

    private void ShowSettings(bool show, bool instant = false)
    {
        if (show == _onSettings) return;
        EndView();
        // before anything is built: with both pages in it the panel is measured as high as the higher one
        double h0 = _pages.ActualHeight, top0 = _root.Top, rest = _root.PanelHeight - _pages.DesiredSize.Height;
        int gen = ++_pageGen;
        bool midway = _faceRests;
        _onSettings = show;
        if (show) EndEdit();
        FaceRests(true);
        PaintFloat();
        VoidEyes();
        _keys.Recorder = null;
        // still on its way out: the same page comes back, a second one would stay behind
        if (show && (_setPage == null || !_pages.Children.Contains(_setPage))) _setPage = BuildSettings();
        var (from, to) = show ? (_listPage, _setPage) : (_setPage, _listPage);
        if (from == null || to == null || _setStrip is not { } set) return;
        if (!_pages.Children.Contains(to)) _pages.Children.Add(to);
        to.Visibility = Visibility.Visible;
        if (!show) { if (instant && _wide != _set.ListWide) ApplyMode(); Paint(still: true); }

        void Done()
        {
            from.Visibility = Visibility.Collapsed;
            if (from == _setPage) _pages.Children.Remove(from);
            _pages.BeginAnimation(HeightProperty, null);
            _pages.Height = double.NaN;
            if (instant || !show) Glide.Set(_root, Stage.HangProperty, double.NaN);
            _listStrip.Rest();
            set.Rest();
            FaceRests(false);
            // „Ansicht“ was changed in there: the list is back, now it takes its new look
            if (!show && !instant) SwitchView(_set.ListWide);
        }
        void Focus() { if (show) Keyboard.Focus(this); else { _search.Focus(); Keyboard.Focus(_search); } }

        if (instant)
        {
            Done();
            foreach (var g in _setGroups)
            {
                Glide.Set(g.At, TranslateTransform.YProperty, 0);
                foreach (var el in g.Parts) Glide.Set(el, OpacityProperty, 1);
            }
            Focus();
            return;
        }

        // the panel takes the new height meanwhile. Its upper edge, with the button just pressed, stays where it is;
        // it moves only when there is no room below, and back to the list
        double sec = show ? .44 : .4;
        _pages.BeginAnimation(HeightProperty, null);
        _pages.Height = double.NaN;
        double High(UIElement page, UIElement other)
        {
            other.Visibility = Visibility.Collapsed;
            page.Visibility = Visibility.Visible;
            _pages.Measure(new Size(Pw, double.PositiveInfinity));
            return _pages.DesiredSize.Height;
        }
        double listHigh = High(_listPage, _setPage!), h1 = show ? High(_setPage!, _listPage) : listHigh;
        _listPage.Visibility = _setPage!.Visibility = Visibility.Visible;
        double all = h1 + rest, top1 = show ? Math.Max(0, Math.Min(top0, _root.ActualHeight - all)) : _root.TopFor(all);
        Glide.Run(_root, Stage.HangProperty, top0, top1, sec, Glide.Calm);
        var ha = new DoubleAnimation(h0, h1, S(sec)) { EasingFunction = Glide.Calm };
        ha.Completed += (_, _) => { if (gen == _pageGen) Done(); };     // else turned back meanwhile
        _pages.BeginAnimation(HeightProperty, ha);

        from.VerticalAlignment = to.VerticalAlignment = VerticalAlignment.Top;
        from.IsHitTestVisible = false;
        to.IsHitTestVisible = true;
        _listStrip.Cut(true);
        set.Cut(true);

        // only the groups in sight take part in the way back (the page may be scrolled): looked up before anything moves
        var groups = show ? _setGroups : _setGroups.Where(InSight).ToList();

        // turned back on the way, everything goes on from where it is
        var y = TranslateTransform.YProperty;
        double d = listHigh - HeadTall, s0 = midway ? set.Run.Y : show ? d : 0, s1 = show ? 0 : d;
        Glide.Run(set.Run, y, s0, s1, sec, Glide.Calm);
        Glide.Run(_listStrip.Run, y, s0 - d, s1 - d, sec, Glide.Calm);

        double old = midway ? _listStrip.Head.Opacity : show ? 1 : 0, title = midway ? set.Head.Opacity : show ? 0 : 1, titleAt = midway ? set.HeadAt.Y : show ? 9 : 0;
        Glide.Run(_listStrip.Head, OpacityProperty, old, show ? 0 : 1, .13, Glide.Soft, show ? 0 : .17);
        Glide.Run(set.Head, OpacityProperty, title, show ? 1 : 0, show ? .2 : .11, Glide.Soft, show ? .11 : 0);
        Glide.Run(set.HeadAt, y, titleAt, show ? 0 : 9, show ? .4 : .2, show ? Glide.Feel : Glide.Soft, show ? .11 : 0);

        for (int i = 0; i < groups.Count; i++)
        {
            var g = groups[i];
            double wait = show ? .06 + .06 * Math.Min(i, 3) : .025 * (groups.Count - 1 - i);
            bool fresh = show && !midway;
            Glide.Run(g.At, y, fresh ? Behind(i) : g.At.Y, show ? 0 : Behind(i), show ? .46 : .26, show ? Glide.Feel : Glide.Soft, wait);
            foreach (var el in g.Parts) Glide.Run(el, OpacityProperty, fresh ? 0 : el.Opacity, show ? 1 : 0, show ? .2 : .22, Glide.Soft, show ? wait - .04 : wait);
        }
        Focus();
    }

    private bool InSight(Group g)
    {
        double top = ((FrameworkElement)g.Parts[0]).TranslatePoint(default, _setPage!).Y;
        var last = (FrameworkElement)g.Parts[^1];
        return top < _setPage!.ActualHeight && last.TranslatePoint(new Point(0, last.ActualHeight), _setPage).Y > HeadTall;
    }
}
