using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// Kompakt and Breit (docs/mockups/kleine-animationen.html, B4), with Strg + B or in the settings: first the panel
/// grows, then box, text, title and buttons of the preview rise one after the other and spring a little. Back they go
/// first, then the panel gets narrow. Where the panel has no room to its right the window has to move; a moving window
/// is seen jumping, so there it fades for a moment instead.
/// </summary>
internal sealed partial class ClipWindow
{
    private const double Grows = .4, PartsGo = .27;
    private int _viewGen;
    private bool _viewBusy, _jumps;

    private void SwitchView(bool wide)
    {
        if (wide == _wide || _viewBusy || _onSettings || _edit != null || !_open || _dragging) return;
        _set.ListWide = wide;
        Keep();
        CloseMenu();
        HideInfo();
        QuickOff();
        _tips.Hide();
        if (Shifts()) { Jump(() => { ApplyMode(); Paint(still: true); }); return; }
        int gen = ++_viewGen;
        _viewBusy = true;
        if (wide) { Reshape(); return; }
        PreviewParts(false, 0);
        Later(PartsGo, () => { if (gen == _viewGen && _open) Reshape(); });
    }

    /// <summary>the settings file; not in tests</summary>
    private void Keep()
    {
#if DEBUG
        if (ClipStore.Quiet) return;
#endif
        _set.Save();
    }

    /// <summary>the list in its new look, and the panel on its way there</summary>
    private void Reshape()
    {
        double w0 = _panel.ActualWidth, h0 = _body.ActualHeight, room = Width;
        var photo = new Image
        {
            Source = Photo(_leftBox), Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false,
        };
        photo.Margin = new Thickness(0, 0, -2000, -2000);       // it asks for no room
        Grid.SetColumnSpan(photo, 2);
        var card0 = _stackCard.Margin;
        ApplyMode(room);
        Paint(still: true);
        _root.UpdateLayout();
        double h1 = _body.ActualHeight;
        GrowWidth(w0, card0);
        if (Math.Abs(h1 - h0) > .5) Glide.Run(_body, HeightProperty, h0, h1, Grows, Glide.Calm);
        // the old rows fade over the new ones
        _body.Children.Add(photo);
        Glide.Run(photo, OpacityProperty, 1, 0, .2, Glide.Soft, 0, () => _body.Children.Remove(photo));
        Glide.Run(_leftBox, OpacityProperty, 0, 1, .22, Glide.Soft);
        if (_wide) PreviewParts(true, .13);
    }

    /// <summary>ApplyMode has set the new width; the panel glides there from the old one. The window itself is the wider of the two meanwhile</summary>
    private void GrowWidth(double from, Thickness card0)
    {
        int gen = ++_viewGen;
        _viewBusy = true;
        // both sides have their new width from the start, only the panel opens or closes over them
        if (_wide) (_preview.Width, _preview.HorizontalAlignment) = (Pw - 331, HorizontalAlignment.Left);
        else (_body.ColumnDefinitions[0].Width, _body.ColumnDefinitions[1].Width) = (new GridLength(Pw - 1), new GridLength(1, GridUnitType.Star));
        Glide.Run(_panel, WidthProperty, from, Pw, Grows, Glide.Calm);
        if (_stackCard.IsVisible && card0 != _stackCard.Margin)
            _stackCard.BeginAnimation(MarginProperty, new ThicknessAnimation(card0, _stackCard.Margin, S(Grows)) { EasingFunction = Glide.Calm, FillBehavior = FillBehavior.Stop });
        Later(Grows + .05, () => { if (gen == _viewGen) EndView(); });
    }

    /// <summary>everything as ApplyMode wants it, nothing on its way</summary>
    private void EndView()
    {
        _viewGen++;
        if (!_viewBusy) return;
        _viewBusy = false;
        if (_jumps)
        {
            // stopped while it was gone: nothing else would bring it back
            _jumps = false;
            foreach (var el in new UIElement[] { _anim, _stackCard }) Glide.Set(el, OpacityProperty, 1);
        }
        (_preview.Width, _preview.HorizontalAlignment) = (double.NaN, HorizontalAlignment.Stretch);
        bool other = _wide != _set.ListWide;
        _panel.BeginAnimation(WidthProperty, null);
        _body.BeginAnimation(HeightProperty, null);
        _stackCard.BeginAnimation(MarginProperty, null);
        _leftBox.BeginAnimation(OpacityProperty, null);
        _leftBox.Opacity = 1;
        ApplyMode();
        if (other) Paint(still: true);
    }

    /// <summary>box, what is in it, title, buttons: in from below, or (last one first) out again</summary>
    private void PreviewParts(bool come, double wait)
    {
        if (_preview.Child is not Grid { Children: [FrameworkElement meta, Border big, FrameworkElement bar] }) return;
        var all = new[] { big, big.Child as FrameworkElement, meta, bar };
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is not { } el) continue;
            var at = new TranslateTransform();
            el.RenderTransform = at;
            double d = come ? wait + .06 * i : .03 * (all.Length - 1 - i);
            Glide.Run(at, TranslateTransform.YProperty, come ? 34 : 0, come ? 0 : 34, come ? .42 : .18, come ? Glide.Feel : Glide.Soft, d);
            Glide.Run(el, OpacityProperty, come ? 0 : 1, come ? 1 : 0, .18, Glide.Soft, d);
        }
    }

    /// <summary>would the window have to move for the look that is set now</summary>
    private bool Shifts() => _hwnd != 0 && Spot(_set.ListWide) != Spot(_wide);

    /// <summary>gone for a moment; what change does (moving the window too) is not seen</summary>
    private void Jump(Action change)
    {
        int gen = ++_viewGen;
        _viewBusy = _jumps = true;
        var all = new UIElement[] { _anim, _stackCard };
        foreach (var el in all) Glide.Run(el, OpacityProperty, 1, 0, .1, Glide.Soft);
        Later(.14, () =>
        {
            if (gen != _viewGen) return;
            _viewBusy = _jumps = false;
            if (!_open) return;
            change();
            UpdateLayout();
            Place();
            foreach (var el in all) Glide.Run(el, OpacityProperty, 0, 1, .18, Glide.Soft, .03);
            if (_wide && !_onSettings) PreviewParts(true, .08);
        });
    }
}
