using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// The empty list (docs/mockups/kleine-animationen.html, C3): the eyes slip away from their place top left and look
/// big over the lower edge: left, right, down for a moment and up again; then they look after the mouse as always.
/// There they stay, in the middle, wherever the mouse is. The header closes the gap they leave and a plain ✕ comes in
/// top right in their stead. There is only ever one pair: they wait while a pill (Rückgängig) stands where they would
/// come up, and in the settings they are top left as always.
/// </summary>
internal sealed partial class ClipWindow
{
    private const double Peeks = 5, Ducked = 48;
    /// <summary>the key hints (there is nothing to paste or tick) make room, so the eyes stand on the panel's own edge</summary>
    private const double HintsTall = BottomH + 20, VoidHigh = 156 + HintsTall, WideTall = 560;

    private readonly Eyes _big = new(22.8, 40.5, 12, 14.4, 24.9);
    private readonly TranslateTransform _bigAt = new(0, Ducked), _faceAt = new();
    private readonly TextBlock _emptyHead = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _emptySub = new() { FontSize = 11.5, Foreground = Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
    /// <summary>the header without the eyes: one round button further left, and in the room on its right the ✕</summary>
    private const double CloseRoom = 36;
    private readonly Grid _close = new() { Opacity = 0, IsHitTestVisible = false, RenderTransform = new TranslateTransform(CloseRoom, 0) };
    private Border _closeBtn = null!;
    private bool _void, _faceAway, _voidSeen;
    private int _voidGen;

    private Grid Void() => new()
    {
        Height = VoidHigh, ClipToBounds = true, Visibility = Visibility.Collapsed,
        Children =
        {
            new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 16, 42), Children = { _emptyHead, _emptySub } },
            new Border { Child = _big.Face, RenderTransform = _bigAt, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom },
        },
    };

    /// <summary>while the list is built: what stands there when it is empty, and how high everything is</summary>
    private void EmptyLook(bool empty)
    {
        if (empty)
        {
            bool none = _store.Entries.Count == 0;
            _emptyHead.Text = none ? Loc("Nothing here yet", "Noch nichts da") : Loc("Nothing found", "Nichts gefunden");
            _emptySub.Text = none ? Loc("Copy something and it shows up here", "Kopiere etwas, dann steht es hier") : _query.Length > 0 ? Loc("Try another word", "Versuch ein anderes Wort") : Loc("None of these right now", "Davon ist gerade nichts dabei");
        }
        _empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        _pill.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;       // it would still take the room of a row
        _bottom.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        _body.Height = _wide ? WideTall + (empty ? HintsTall : 0) : double.NaN;
        // the wide look: down to the lower edge of the list (its filters and the line above it take the rest)
        _empty.Height = _wide ? WideTall + HintsTall - 44.5 : VoidHigh;
    }

    /// <summary>after the list was built: is it empty now, or no longer. wait: first the last rows go</summary>
    private void PaintVoid(bool empty, double wait)
    {
        if (empty == _void) return;
        _void = empty;
        _voidSeen = false;
        if (empty) Glide.Run(_empty, OpacityProperty, 0, 1, .24, Glide.Soft, wait);
        VoidEyes(wait);
    }

    /// <summary>the pair is either small top left or big at the lower edge: in the settings and beside a pill it is the small one</summary>
    private void VoidEyes(double wait = 0)
    {
        bool away = _void && !_onSettings && _floats == Floats.Nothing;
        if (away == _faceAway) return;
        _faceAway = away;
        int gen = ++_voidGen;
        var small = (FrameworkElement)_face.Child;
        // the search takes the place of the eyes: nothing up there may catch the mouse any more
        _face.IsHitTestVisible = !away;
        if (away && _faceOver) { _unmorph?.Invoke(); _tips.Hide(); }
        _close.IsHitTestVisible = away;
        if (!away && _closeBtn.IsMouseOver) _tips.Hide();
        Glide.Run(_close, OpacityProperty, _close.Opacity, away ? 1 : 0, away ? .22 : .14, Glide.Soft, away ? wait + .06 : 0);
        Glide.Run(_listStrip.HeadAt, TranslateTransform.XProperty, _listStrip.HeadAt.X, away ? -CloseRoom : 0, .36, Glide.Calm, wait);
        Glide.Run(_faceAt, TranslateTransform.YProperty, _faceAt.Y, away ? 14 : 0, away ? .2 : .3, away ? Glide.Soft : Glide.Feel, away ? wait : wait + .16);     // back only once the search has made room
        Glide.Run(small, OpacityProperty, small.Opacity, away ? 0 : 1, .16, Glide.Soft, away ? wait : wait + .16);
        if (!away)
        {
            _big.Aim = null;
            Glide.Run(_bigAt, TranslateTransform.YProperty, _bigAt.Y, Ducked, .16, Glide.Soft);
            return;
        }
        Glide.Set(_bigAt, TranslateTransform.YProperty, Ducked);
        _big.Aim = new Point(0, -.4);
        void At(double sec, Action a) => Later(sec, () => { if (gen == _voidGen && _open) a(); });
        double t = wait + .12;
        At(t, () => Glide.Run(_bigAt, TranslateTransform.YProperty, Ducked, Peeks, .42, Glide.Feel));
        // looking round only the first time, not whenever the mouse was top left
        if (_voidSeen) { At(t + .4, () => _big.Aim = null); return; }
        _voidSeen = true;
        At(t + .3, () => _big.Aim = new Point(-1, -.3));
        At(t + .95, () => _big.Aim = new Point(1, -.3));
        At(t + 1.6, () =>
        {
            _big.Aim = new Point(0, -.6);
            Glide.Along(_bigAt, TranslateTransform.YProperty, .76, Glide.Soft, (0, Peeks), (.34, Ducked), (.62, Ducked), (1, Peeks));
        });
        At(t + 2.8, () => _big.Aim = null);
    }
}
