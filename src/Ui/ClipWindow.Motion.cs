using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// What moves in the list. Paint() builds it anew every time; here the new list is compared with what was to be seen a
/// moment before, and everything starts from there: entries glide to their new place, a deleted one flies out to the
/// right, a pinned one lifts and travels up, a new one slides in from above. While searching the hits glide up (their
/// word is blue), the others turn dark, slide under them and fold away there once the typing stops.
/// The window itself never changes its size during a move (that would flicker), only the black panel in it does.
/// </summary>
internal sealed partial class ClipWindow
{
    private const double ListMax = 380;
    private const double Glides = .32, Travels = .36, Gap = .11, Dims = .3, Folds = .24, Dark = .22;

    /// <summary>the grey behind the chosen row; it glides to the next one</summary>
    private readonly Border _pill = new()
    {
        Height = 50, CornerRadius = new CornerRadius(14), Background = Surface, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top,
        Opacity = 0, IsHitTestVisible = false, RenderTransform = new TranslateTransform(),
    };
    private TranslateTransform PillAt => (TranslateTransform)_pill.RenderTransform;
    private bool _pillOn;
    private double _pillTo, _pillH;
    /// <summary>entries that are no longer in the list but still to be seen</summary>
    private readonly Canvas _ghosts = new() { IsHitTestVisible = false }, _picGhosts = new() { IsHitTestVisible = false };
    private readonly Dictionary<ClipEntry, RowView> _dim = [];
    private HashSet<ClipEntry> _known = [];
    private string _query = "";
    private bool _moving, _still = false;
    private int _moveGen;

    /// <summary>what moves an element; made when it is needed for the first time</summary>
    private sealed class Mover
    {
        private static readonly DependencyProperty P = DependencyProperty.RegisterAttached("Mover", typeof(Mover), typeof(Mover));
        public readonly ScaleTransform Sc = new();
        public readonly RotateTransform Rot = new();
        public readonly TranslateTransform Tr = new();

        public static Mover Of(FrameworkElement el)
        {
            if (el.GetValue(P) is Mover m) return m;
            m = new Mover();
            el.SetValue(P, m);
            el.RenderTransform = new TransformGroup { Children = { m.Sc, m.Rot, m.Tr } };
            return m;
        }
        public static double X(FrameworkElement el) => (el.GetValue(P) as Mover)?.Tr.X ?? 0;
        public static double Y(FrameworkElement el) => (el.GetValue(P) as Mover)?.Tr.Y ?? 0;

        public void Rest()
        {
            foreach (var (o, p, v) in new (DependencyObject, DependencyProperty, double)[] { (Sc, ScaleTransform.ScaleXProperty, 1), (Sc, ScaleTransform.ScaleYProperty, 1), (Rot, RotateTransform.AngleProperty, 0), (Tr, TranslateTransform.XProperty, 0), (Tr, TranslateTransform.YProperty, 0) }) Glide.Set(o, p, v);
        }
    }

    /// <summary>At: along the list (rows: from the panel's upper edge; pictures: in their own strip)</summary>
    private sealed record Was(FrameworkElement V, double At, double W, double H, double Opacity, bool Pinned);

    private sealed record Seen(Dictionary<object, Was> Rows, Dictionary<ClipEntry, Was> Pics, double Panel, double Pill, double Top, double Bottom, RenderTargetBitmap? Strip, HashSet<ClipEntry> Known);

    private static object? KeyOf(object v) => v switch { RowView r => r.Entry, TextBlock t => t.Text, _ => null };

    /// <summary>what the last change started from, until it has been on the screen: a second change in the same moment starts from there too</summary>
    private Seen? _unseen;

    /// <summary>where everything is right now, in the middle of a move too; null when nothing is to be seen yet</summary>
    private Seen? Before()
    {
        if (_still || !_open || !_rows.IsVisible || _panel.ActualHeight <= 0 || _rows.ActualWidth <= 0) return null;
        if (_unseen != null) { _flying.Clear(); return _unseen; }
        double y0 = _rows.TranslatePoint(default, _panel).Y, top = _scroll.TranslatePoint(default, _panel).Y;
        var rows = new Dictionary<object, Was>();
        foreach (FrameworkElement v in _rows.Children)
            if (KeyOf(v) is { } k) rows[k] = new Was(v, y0 + VisualTreeHelper.GetOffset(v).Y + Mover.Y(v), v.ActualWidth, v.ActualHeight, v.Opacity, (k as ClipEntry)?.Pinned ?? false);
        foreach (var (e, v) in _dim) rows[e] = new Was(v, y0 + Canvas.GetTop(v) + Mover.Y(v), v.ActualWidth, v.ActualHeight, v.Opacity, false);
        foreach (var (e, pinned) in _pins) if (rows.TryGetValue(e, out var r)) rows[e] = r with { Pinned = pinned };
        var pics = new Dictionary<ClipEntry, Was>();
        foreach (var v in _pics.Children.OfType<PicView>()) pics[v.Entry] = new Was(v, VisualTreeHelper.GetOffset(v).X + Mover.X(v), v.ActualWidth, v.ActualHeight, v.Opacity, false);
        bool strip = _picScroll.IsVisible && _picScroll.ActualWidth > 0;
        return new Seen(rows, pics, _panel.ActualHeight, y0 + PillAt.Y, top, top + _scroll.ActualHeight,
            strip ? Photo(_picScroll) : null, _known);
    }

    /// <summary>pinned or not, as it was when the list was built (the entry itself has changed already)</summary>
    private Dictionary<ClipEntry, bool> _pins = [];

    /// <summary>a picture of a part of the left side, at its place in there</summary>
    private static RenderTargetBitmap Photo(FrameworkElement el)
    {
        double s = VisualTreeHelper.GetDpi(el).DpiScaleX;
        var at = VisualTreeHelper.GetOffset(el);
        var b = new RenderTargetBitmap(Math.Max(1, (int)((at.X + el.ActualWidth) * s)), Math.Max(1, (int)((at.Y + el.ActualHeight) * s)), 96 * s, 96 * s, PixelFormats.Pbgra32);
        b.Render(el);
        return b;
    }

    /// <summary>everything at its place, nothing left over</summary>
    private void Settle()
    {
        _moveGen++;
        _moving = false;
        _ghosts.Children.Clear();
        _picGhosts.Children.Clear();
        _dim.Clear();
        EndHeight();
        _empty.BeginAnimation(OpacityProperty, null);
        Remember();
        Follow(true);
    }

    private void Remember() => _pins = _store.Entries.ToDictionary(e => e, e => e.Pinned);

    private void EndHeight()
    {
        _scroll.BeginAnimation(HeightProperty, null);
        _scroll.Height = double.NaN;
        _scroll.MaxHeight = _wide ? double.PositiveInfinity : ListMax;
    }

    private void Play(Seen was)
    {
        int gen = ++_moveGen;
        if (_unseen == null)
        {
            _unseen = was;
            void Shown(object? s, EventArgs e) { CompositionTarget.Rendering -= Shown; _unseen = null; }
            CompositionTarget.Rendering += Shown;
        }
        Remember();
        EndHeight();
        foreach (var e in _store.Entries)
            if (e.InsteadOf is { } old)
            {
                // a changed text: the same row, only its words are others
                if (was.Rows.Remove(old, out var row)) was.Rows[e] = row;
                was.Known.Add(e);
                e.InsteadOf = null;
            }
        _ghosts.Children.Clear();           // the dark ones come back below; what still flies away keeps flying in its own copy
        foreach (var f in _flying) _ghosts.Children.Add(f);
        _dim.Clear();
        _root.UpdateLayout();

        double y0 = _rows.TranslatePoint(default, _panel).Y, view = _scroll.ActualHeight + 80;
        var gone = was.Rows.Where(r => r.Key is ClipEntry e && !_store.Entries.Contains(e) && r.Value.At + r.Value.H > was.Top && r.Value.At < was.Bottom).ToList();
        var goneP = was.Pics.Where(p => !_store.Entries.Contains(p.Key)).ToList();
        double wait = gone.Count > 0 ? Gap : 0, waitP = goneP.Count > 0 ? Gap : 0;
        double pillSec = Glides;

        // ---- the rows
        var here = new HashSet<object>();
        foreach (FrameworkElement v in _rows.Children)
        {
            if (KeyOf(v) is not { } k) continue;
            here.Add(k);
            double at = y0 + VisualTreeHelper.GetOffset(v).Y;
            var m = Mover.Of(v);
            if (was.Rows.TryGetValue(k, out var old))
            {
                double d = Math.Clamp(old.At - at, -view, view);
                bool pin = k is ClipEntry pe && pe.Pinned != old.Pinned;
                if (Math.Abs(d) > .5)
                {
                    Glide.Run(m.Tr, TranslateTransform.YProperty, d, 0, pin ? Travels : Glides, Glide.Feel, wait);
                    if (pin && v is RowView r)
                    {
                        r.Lift(Travels);
                        Glide.Along(m.Sc, ScaleTransform.ScaleXProperty, Travels, Glide.Feel, (0, 1), (.5, 1.04), (1, 1));
                        Glide.Along(m.Sc, ScaleTransform.ScaleYProperty, Travels, Glide.Feel, (0, 1), (.5, 1.04), (1, 1));
                        if (_sel < _flat.Count && _flat[_sel] == r.Entry) pillSec = Travels;
                    }
                }
                if (old.Opacity < 1) Glide.Run(v, OpacityProperty, old.Opacity, 1, .18, Glide.Soft);
            }
            else if (v is RowView b && _store.Returning.Contains(b.Entry))
            {
                // Rückgängig: the others make room, it flies back in from the right
                b.RenderTransformOrigin = new Point(.5, .5);
                var home = new Bezier(.2, .7, .3, 1);
                Glide.Run(m.Tr, TranslateTransform.XProperty, b.ActualWidth * .7, 0, .34, home, Gap);
                Glide.Run(m.Rot, RotateTransform.AngleProperty, 5, 0, .34, home, Gap);
                Glide.Run(v, OpacityProperty, 0, 1, .22, Glide.Soft, Gap);
            }
            else if (v is RowView r && !was.Known.Contains(r.Entry))
            {
                // just copied: the others make room (they glide), the entry slides in from above
                r.ClipToBounds = true;
                var t = new TranslateTransform();
                r.Content.RenderTransform = t;
                Glide.Run(t, TranslateTransform.YProperty, -r.ActualHeight, 0, Glides, Glide.Feel, 0, () => r.ClipToBounds = false);
                Glide.Run(r.Content, OpacityProperty, 0, 1, .18, Glide.Soft);
                _eyes.Glad();
            }
            else
            {
                Glide.Run(v, OpacityProperty, 0, 1, .2, Glide.Soft, wait);
                if (v is RowView) Glide.Run(m.Tr, TranslateTransform.YProperty, 36, 0, Glides, Glide.Feel, wait);
            }
        }

        // ---- deleted: out to the right
        foreach (var (_, g) in gone) Fly(Ghost(_ghosts, g, 8, g.At - y0));

        // ---- not found: dark, under the hits, and folded away after the last letter
        double end = _rows.ActualHeight, below = end;
        bool any = false;
        foreach (var (k, g) in was.Rows.Where(r => !here.Contains(r.Key)).OrderBy(r => r.Value.At))
        {
            if (k is not ClipEntry e)
            {
                var t = (TextBlock)g.V;
                Ghost(_ghosts, g, 18, g.At - y0);
                Glide.Run(t, OpacityProperty, g.Opacity, 0, .12, Glide.Soft, 0, () => _ghosts.Children.Remove(t));
                continue;
            }
            if (!_store.Entries.Contains(e) || g.V is not RowView v || g.At + g.H <= was.Top || g.At >= was.Bottom) continue;
            any = true;
            Ghost(_ghosts, g, 8, below);
            _dim[e] = v;
            v.RenderTransformOrigin = new Point(.5, 0);
            var m = Mover.Of(v);
            double from = g.At - y0 - below, up = end - below;
            Glide.Run(m.Tr, TranslateTransform.YProperty, from, 0, Dims, Glide.Feel);
            Glide.Run(v, OpacityProperty, g.Opacity, Dark, .18, Glide.Soft);
            below += g.H + 2;
            Later(Dims, () =>
            {
                if (gen != _moveGen) return;
                Glide.Run(m.Tr, TranslateTransform.YProperty, 0, up, Folds, Glide.Soft);
                Glide.Run(m.Sc, ScaleTransform.ScaleYProperty, 1, 0, Folds, Glide.Soft);
                Glide.Run(v, OpacityProperty, Dark, 0, Folds, Glide.Soft, 0, () => { if (gen == _moveGen) { _dim.Remove(e); _ghosts.Children.Remove(v); } });
            });
        }

        Follow(false, was.Pill - y0, pillSec, wait);
        PlayPics(was, goneP, waitP);

        // ---- the panel's height
        double hold = any ? Dims : wait, now = _panel.ActualHeight, diff = was.Panel - now, h = _scroll.ActualHeight;
        double sec = any ? Folds : Glides;
        if (!_wide && Math.Abs(diff) > .5 && _scroll.IsVisible)
        {
            _scroll.MaxHeight = Math.Max(ListMax, h + diff);
            Glide.Run(_scroll, HeightProperty, Math.Max(0, h + diff), h, sec, Glide.Calm, hold);
        }
        else hold = sec = 0;
        // after the last of all moves the window takes its new size
        Later(Math.Max(hold + sec, Travels + wait) + .05, () => { if (gen == _moveGen) EndHeight(); });
        _moving = false;
        if (_railOn) Glide.Run(_rail, OpacityProperty, 0, 1, .2, Glide.Soft, Glides + wait);
    }

    /// <summary>the pictures: the same, sideways</summary>
    private void PlayPics(Seen was, List<KeyValuePair<ClipEntry, Was>> gone, double wait)
    {
        foreach (var v in _pics.Children.OfType<PicView>())
        {
            var m = Mover.Of(v);
            v.RenderTransformOrigin = new Point(.5, .5);
            if (was.Pics.TryGetValue(v.Entry, out var old))
            {
                double d = Math.Clamp(old.At - VisualTreeHelper.GetOffset(v).X, -Pw, Pw);
                if (Math.Abs(d) > .5) Glide.Run(m.Tr, TranslateTransform.XProperty, d, 0, Glides, Glide.Feel, wait);
                continue;
            }
            Glide.Run(v, OpacityProperty, 0, 1, .18, Glide.Soft);
            if (_store.Returning.Contains(v.Entry)) { Glide.Run(m.Tr, TranslateTransform.XProperty, v.ActualWidth * .7, 0, .34, new Bezier(.2, .7, .3, 1)); continue; }
            if (was.Known.Contains(v.Entry)) continue;
            Glide.Run(m.Tr, TranslateTransform.XProperty, -v.ActualWidth, 0, Glides, Glide.Feel);
            _eyes.Glad();
        }
        bool strip = _picScroll.Visibility == Visibility.Visible;
        if (strip && was.Strip == null) { Glide.Run(_picScroll, OpacityProperty, 0, 1, .2, Glide.Soft); Glide.Run(_picHead, OpacityProperty, 0, 1, .2, Glide.Soft); }
        if (strip)
        {
            foreach (var (_, g) in gone) Fly(Ghost(_picGhosts, g, g.At, 0));
            foreach (var (e, g) in was.Pics.Where(p => _store.Entries.Contains(p.Key) && _pics.Children.OfType<PicView>().All(v => v.Entry != p.Key)))
            {
                var v = Ghost(_picGhosts, g, g.At, 0);
                Glide.Run(v, OpacityProperty, g.Opacity, 0, .15, Glide.Soft, 0, () => _picGhosts.Children.Remove(v));
            }
            return;
        }
        if (was.Strip == null) return;
        // the whole strip goes: its picture fades where it was, the rows glide over it
        var photo = new Image
        {
            Source = was.Strip, Width = was.Strip.Width, Height = was.Strip.Height, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 0, 0, -was.Strip.Height), IsHitTestVisible = false,
        };
        Grid.SetRowSpan(photo, 5);
        _left.Children.Insert(0, photo);
        Glide.Run(photo, OpacityProperty, 1, 0, .18, Glide.Soft, 0, () => _left.Children.Remove(photo));
    }

    private static FrameworkElement Ghost(Canvas to, Was g, double x, double y)
    {
        var v = g.V;
        if (VisualTreeHelper.GetParent(v) is Panel p) p.Children.Remove(v);
        Mover.Of(v).Rest();
        v.BeginAnimation(OpacityProperty, null);
        v.Margin = new Thickness(0);
        (v.Width, v.Height) = (g.W, g.H);
        Canvas.SetLeft(v, x);
        Canvas.SetTop(v, y);
        to.Children.Add(v);
        return v;
    }

    private readonly List<FrameworkElement> _flying = [];

    private void Fly(FrameworkElement v)
    {
        var m = Mover.Of(v);
        bool row = v is RowView;
        if (row) _flying.Add(v);
        v.RenderTransformOrigin = new Point(.5, .5);
        var go = new Bezier(.5, 0, .8, .6);
        Glide.Run(m.Tr, TranslateTransform.XProperty, 0, v.Width * .7, .3, go);
        Glide.Run(m.Rot, RotateTransform.AngleProperty, 0, 5, .3, go);
        Glide.Run(v, OpacityProperty, v.Opacity, 0, .3, go, 0, () => { _flying.Remove(v); (VisualTreeHelper.GetParent(v) as Panel)?.Children.Remove(v); });
    }

    /// <summary>the grey goes to the chosen row, from wherever it is (also in the middle of its way)</summary>
    private void Follow(bool instant, double? from = null, double sec = .26, double wait = 0)
    {
        var v = _sel < _flat.Count && _sel >= _picCount && _views.TryGetValue(_flat[_sel], out var iv) ? iv as RowView : null;
        if (v == null)
        {
            if (_pillOn) { if (instant) Glide.Set(_pill, OpacityProperty, 0); else Glide.Run(_pill, OpacityProperty, _pill.Opacity, 0, .15, Glide.Soft); }
            _pillOn = false;
            return;
        }
        if (_rows.ActualWidth <= 0) return;
        _rows.UpdateLayout();
        double to = VisualTreeHelper.GetOffset(v).Y, h = v.ActualHeight, at = from ?? PillAt.Y;
        if (h <= 0) return;
        if (!_pillOn || instant)
        {
            _pillOn = true;
            (_pillTo, _pillH) = (to, h);
            Glide.Set(PillAt, TranslateTransform.YProperty, to);
            Glide.Set(_pill, HeightProperty, h);
            if (instant) Glide.Set(_pill, OpacityProperty, 1); else Glide.Run(_pill, OpacityProperty, 0, 1, .15, Glide.Soft);
            return;
        }
        if (from == null && to == _pillTo && h == _pillH) return;
        (_pillTo, _pillH) = (to, h);
        Glide.Run(PillAt, TranslateTransform.YProperty, at, to, sec, Glide.Feel, wait);
        if (Math.Abs(_pill.ActualHeight - h) > .5) Glide.Run(_pill, HeightProperty, _pill.ActualHeight, h, sec, Glide.Feel, wait); else Glide.Set(_pill, HeightProperty, h);
    }

    /// <summary>the search word is marked blue; one far back in the text is brought to the front, or it would not be seen</summary>
    private static void Found(TextBlock t, string q)
    {
        string s = t.Text;
        int i = s.IndexOf(q, StringComparison.OrdinalIgnoreCase);
        if (i < 0) return;
        int cut = i + q.Length > 26 && i > 12 ? i - 8 : 0;
        t.Inlines.Clear();
        t.Inlines.Add(new Run((cut > 0 ? "… " : "") + (cut > 0 ? s[cut..i].TrimStart() : s[..i])));
        t.Inlines.Add(new Run(s.Substring(i, q.Length)) { Background = Blue, Foreground = White });
        t.Inlines.Add(new Run(s[(i + q.Length)..]));
    }

#if DEBUG
    /// <summary>the moves of the list, in a window Windows cannot display (see KnobTest)</summary>
    internal void MoveTest(Shot.KnobProbe p)
    {
        _open = _opening = true;
        ApplyMode();
        Content = null;
        using var src = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("BlinkClip-Test") { ParentWindow = -3, WindowStyle = 0 }) { SizeToContent = SizeToContent.WidthAndHeight };
        _hwnd = src.Handle;
        _root.Width = Pw + 2 * M + CW;
        src.RootVisual = _root;
        _anim.Opacity = 1;
        _scale.ScaleX = _scale.ScaleY = 1;
        TextElement.SetForeground(_root, White);
        TextElement.SetFontFamily(_root, FontFamily);
        p.Root(_root, 0, 0);
        _sel = 3;
        Paint(still: true);
        p.Wait(50);
        ClipEntry At(int i) => _flat[_picCount + i];
        RowView Row(ClipEntry e) => (RowView)_views[e];
        double Y(ClipEntry e) => VisualTreeHelper.GetOffset(Row(e)).Y + Mover.Y(Row(e));
        bool Rest() => _ghosts.Children.Count == 0 && _dim.Count == 0 && _flying.Count == 0 && double.IsNaN(_scroll.Height)
            && _rows.Children.OfType<RowView>().All(r => Mover.Y(r) == 0 && r.Opacity == 1 && r.Content.Opacity == 1 && !r.ClipToBounds && Mover.Of(r).Sc.ScaleX == 1);
        bool PillFits() => _sel < _picCount ? _pill.Opacity == 0 : Math.Abs(PillAt.Y - VisualTreeHelper.GetOffset(Row(_flat[_sel])).Y) < .01 && _pill.Opacity == 1 && Math.Abs(_pill.ActualHeight - Row(_flat[_sel]).ActualHeight) < .01;
        p.Is("am Anfang steht alles, das Grau unter der gewählten Zeile", Rest() && PillFits());
        p.Film("a-start", _panel, 0);

        // A1
        double y0 = PillAt.Y;
        _sel = _picCount + 3; Mark();
        p.Film("a1-auswahl", _panel, 30, 70, 120, 200);
        p.Is("Grau gleitet", p.Until(PillFits) && PillAt.Y != y0);
        _sel = _picCount; Mark(); p.Wait(60);
        double mid = PillAt.Y;
        _sel = _picCount + 3; Mark();
        p.Is($"unterwegs umgedreht, ohne Sprung ({mid:0} → {PillAt.Y:0})", Math.Abs(PillAt.Y - mid) < 40 && p.Until(PillFits));
        _sel = 0; Mark();
        p.Is("bei einem Bild ist es weg", p.Until(PillFits));
        _sel = _picCount + 1; Mark(); p.Until(PillFits);

        // L2
        double h0 = _panel.ActualHeight, win = _root.ActualHeight;
        var (dead, next) = (At(1), At(2));
        double was = Y(next);
        _store.Remove(dead); p.Wait(15);
        p.Is("gelöscht: die nächste steht noch, wo sie war", Math.Abs(Y(next) - was) < 6 && _ghosts.Children.Count == 1);
        p.Film("l2-loeschen", _panel, 40, 130, 190, 260, 420);
        p.Is("Fenster bleibt so lange gleich groß", _root.ActualHeight >= win - .5 || Rest());
        p.Is("danach alles am Platz", p.Until(() => Rest() && PillFits(), 2000) && _flat[_sel] == next && Y(next) < was);
        p.Is($"Höhe passt wieder ({h0:0} → {_panel.ActualHeight:0}, Fenster {win:0} → {_root.ActualHeight:0})", _panel.ActualHeight <= h0);

        // P1
        var pin = At(3);
        _sel = _picCount + 3; Mark(); p.Until(PillFits);
        was = Y(pin);
        _store.Pin(pin); p.Wait(10);
        p.Is($"angeheftet: startet, wo sie war ({was:0}, jetzt {Y(pin):0})", Math.Abs(Y(pin) - was) < 70);
        p.Film("p1-anheften", _panel, 40, 90, 150, 240, 450);
        p.Is("und ist oben angekommen", p.Until(() => Rest() && PillFits(), 2000) && Y(pin) < was && _flat[_sel] == pin);
        p.Is("Grau der Reise ist weg", p.Until(() => Row(pin).Background == Brushes.Transparent, 1000));

        // N1
        var fresh = new ClipEntry { Kind = ClipKind.Text, Text = "Gerade kopiert, kommt von oben herein", App = "Editor" };
        _store.AddForPreview(fresh);
        p.Is("neu: Augen freuen sich", _eyes.Doing == "Glad");
        p.Film("n1-neu", _panel, 40, 90, 150, 260);
        p.Is("neu: steht", p.Until(() => Rest() && PillFits(), 2000) && _flat[_sel] == pin);

        // S2 + S3
        int all = _flat.Count;
        double full = _panel.ActualHeight;
        _search.Text = "ha"; _search.Text = "haupt";
        p.Film("s-suchen", _panel, 40, 120, 250, 380, 560);
        p.Is($"Treffer ({_flat.Count} von {all}) stehen allein da", p.Until(() => Rest() && PillFits(), 2500) && _flat.Count is > 0 and < 4);
        p.Film("s-treffer", _panel, 0);
        p.Is($"Fenster kleiner ({full:0} → {_panel.ActualHeight:0})", _wide ? Math.Abs(_panel.ActualHeight - full) < 1 : _panel.ActualHeight < full);
        bool blue = Row(_flat[_sel]).Content is Grid g && g.Children.OfType<StackPanel>().SelectMany(s => s.Children.OfType<TextBlock>()).Concat(g.Children.OfType<TextBlock>()).SelectMany(t => t.Inlines.OfType<Run>()).Any(r => r.Background == Blue && r.Text == "Haupt");
        p.Is("Suchwort blau", blue);
        _search.Text = "hauptx";
        p.Film("s-nichts", _panel, 60, 200, 450, 700);
        p.Is("nichts gefunden", p.Until(() => Rest() && _empty.IsVisible && _empty.Opacity == 1, 2500));
        _search.Text = "ha"; p.Wait(60); _search.Text = "h"; p.Wait(60); _search.Text = "";
        p.Film("s-zurueck", _panel, 40, 120, 250, 500);
        p.Is("alle wieder da", p.Until(() => Rest() && PillFits(), 2500) && _flat.Count == all && Math.Abs(_panel.ActualHeight - full) < 1);

        // a picture goes, several things at once
        var pic = _flat[0];
        _store.Remove(pic);
        p.Film("l2-bild", _panel, 60, 130, 220, 400);
        p.Is("Bild gelöscht, die anderen stehen", p.Until(() => Rest() && _picGhosts.Children.Count == 0 && _pics.Children.OfType<PicView>().All(v => Mover.X(v) == 0), 2000));
        _store.Remove(At(1)); _store.Remove(At(1)); p.Wait(50); _store.Pin(At(2)); _store.AddForPreview(new ClipEntry { Kind = ClipKind.Text, Text = "Mitten hinein" }); p.Wait(30); _search.Text = "m"; p.Wait(30); _search.Text = "";
        p.Is("alles durcheinander: am Ende steht es", p.Until(() => Rest() && PillFits(), 2500));
        p.Film("z-ende", _panel, 0);
        _store.Clear();
        p.Is("geleert", p.Until(() => Rest() && (_flat.Count == 0 || PillFits()), 2500));
        p.Film("z-geleert", _panel, 0);

        // marking beside a short list: the Stapel card gets higher than the list
        for (int i = 0; i < 6; i++) _store.AddForPreview(new ClipEntry { Kind = ClipKind.Text, Text = "Kurz " + i });
        p.Until(Rest, 2500); p.Wait(400);
        var sizes = new List<string>();
        int jumps = 0;
        double h1 = _root.ActualHeight, t1 = _panel.TranslatePoint(default, _root).Y, r1 = Y(At(0));
        void Look(object? s, EventArgs e)
        {
            double h = _root.ActualHeight, t = _panel.TranslatePoint(default, _root).Y, r = Y(At(0));
            if (Math.Abs(h - h1) > .5 || Math.Abs(t - t1) > .5 || Math.Abs(r - r1) > .5) { jumps++; sizes.Add($"{_marked.Count} markiert: Fenster {h1:0}→{h:0}, Liste {t1:0}→{t:0}, Zeile {r1:0}→{r:0}"); }
            (h1, t1, r1) = (h, t, r);
        }
        CompositionTarget.Rendering += Look;
        foreach (var e in _flat.Skip(_picCount).ToList()) { ToggleMark(e); p.Wait(120); }
        foreach (var e in _marked.ToList()) { ToggleMark(e); p.Wait(120); }
        p.Wait(300);
        CompositionTarget.Rendering -= Look;
        p.Is("Markieren: Fenster und Liste stehen still" + (jumps > 0 ? " – " + string.Join("; ", sizes) : ""), jumps == 0);

        // the Stapel card: ✕ after ✕ at the same spot
        double XAt(int i) => _stackRows[i].TranslatePoint(new Point(0, 20), _root).Y;
        double CardH() => _stackCard.ActualHeight;
        bool Stands() => _drawn!.Rows.Values.All(r => r.T.Y == 0) && _drawn.FreeT.Y == 0 && _drawn.LineT.Y == 0 && _drawn.Line.ActualHeight == _marked.Count * Step && _drawn.Fill.ActualHeight == (_marked.Count - 1) * Step
            && _drawn.Host.Children.Count == _marked.Count + 3 && _stackRows.All(r => ((UIElement)r.Child).IsHitTestVisible) && Math.Abs(_drawn.Host.ActualHeight - (_slots * Step - 5)) < .5;
        foreach (var e in _flat.Skip(_picCount).Take(6).ToList()) ToggleMark(e);
        p.Is("Stapel mit 6 steht", p.Until(() => Stands() && _stackCard.Opacity == 1 && _stackCard.RenderTransform is ScaleTransform { ScaleX: 1, ScaleY: 1 }, 2000) && _marked.Count == 6 && _slots == 7);
        _overCard = () => true;
        double spot = XAt(2), tall = CardH(), least = tall, most = tall;
        void Size(object? s, EventArgs e) { least = Math.Min(least, CardH()); most = Math.Max(most, CardH()); }
        CompositionTarget.Rendering += Size;
        var after = _marked[3];
        TakeOut(_marked[2]);
        p.Wait(40);
        var hit = _stackList!.InputHitTest(new Point(_stackList.ActualWidth - 16, 2 * Step + 20)) as DependencyObject;
        while (hit != null && !_stackRows.Contains(hit)) hit = VisualTreeHelper.GetParent(hit);
        p.Is("schon unterwegs trifft ein Klick den nächsten", hit != null && _stackRows.IndexOf((Border)hit) == 2 && _marked[2] == after);
        p.Film("stapel-raus", _stackCard, 60, 130, 220, 400);
        p.Is("das nächste ✕ liegt genau dort", p.Until(Stands, 2000) && Math.Abs(XAt(2) - spot) < .01);
        TakeOut(_marked[2]); p.Wait(50); TakeOut(_marked[2]);       // the second one while the first still glides; 3 left, the third is the last one
        p.Until(Stands, 2000);
        bool same = Math.Abs(XAt(2) - spot) < .01;
        TakeOut(_marked[2]);
        p.Film("stapel-letzter", _stackCard, 60, 130, 220, 400);
        p.Is("nach dem letzten kommt der darüber zur Maus", same && p.Until(Stands, 2000) && _marked.Count == 2 && Math.Abs(XAt(1) - spot) < .01);
        CompositionTarget.Rendering -= Size;
        p.Is($"die Karte bleibt so lange gleich groß ({least:0}–{most:0})", Math.Abs(most - least) < .5);
        ReleaseStack();
        p.Is("mit der Maus darauf bleibt sie so", _held && _gap == 1);
        _overCard = () => false;
        var steps = new List<double>();
        void Shrink(object? s, EventArgs e) => steps.Add(CardH());
        CompositionTarget.Rendering += Shrink;
        ReleaseStack();
        p.Film("stapel-kleiner", _stackCard, 60, 130, 220, 400);
        p.Is($"ohne Maus wird sie kleiner ({tall:0} → {CardH():0}, weich)", p.Until(Stands, 2000) && _gap == 0 && Math.Abs(tall - CardH() - 4 * Step) < 1 && steps.Distinct().Count() > 3 && Enumerable.Range(1, steps.Count - 1).All(i => steps[i] <= steps[i - 1] + .5));
        CompositionTarget.Rendering -= Shrink;
        _overCard = () => true;
        TakeOut(_marked[0]); TakeOut(_marked[0]);
        p.Is("der letzte raus: Karte weg", p.Until(() => _stackCard.Visibility == Visibility.Collapsed, 1500) && !_held);
        _overCard = () => _stackCard.IsMouseOver;

        // pulling, with a made-up mouse: the events go through whatever lies under it, like real ones
        void Send(RoutedEvent pre, RoutedEvent ev, bool button = true)
        {
            var under = System.Windows.Input.Mouse.Captured as UIElement ?? _root.InputHitTest(_played!.Value) as UIElement;
            var mouse = System.Windows.Input.Mouse.PrimaryDevice;
            foreach (var r in new[] { pre, ev })
                under?.RaiseEvent(button ? new System.Windows.Input.MouseButtonEventArgs(mouse, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = r } : new System.Windows.Input.MouseEventArgs(mouse, 0) { RoutedEvent = r });
        }
        void Pull(Func<double, Point> way, Action? middle = null)
        {
            _played = way(0);
            Send(PreviewMouseDownEvent, MouseDownEvent);
            for (int i = 1; i <= 8; i++) { _played = way(i / 8.0); Send(PreviewMouseMoveEvent, MouseMoveEvent, false); p.Wait(20); }
            middle?.Invoke();
            Send(PreviewMouseUpEvent, MouseUpEvent);
        }

        // the circles and dots beside the list
        void Side(string what, int from, int to, params int[] want)
        {
            Point Dot(int i) => Row(At(i)).TranslatePoint(new Point(23, Row(At(i)).ActualHeight / 2), _root);
            Pull(t => { var (a, b) = (Dot(from), Dot(to)); return new Point(a.X, a.Y + (b.Y - a.Y) * t); });
            var have = _marked.Select(e => _flat.IndexOf(e) - _picCount).ToList();
            p.Is($"Leiste, {what}: {from} → {to} (markiert {string.Join(" ", have)})", !_dragging && have.SequenceEqual(want));
            p.Wait(500);
        }
        _marked.Clear(); Mark(); PaintBottom(); _scroll.ScrollToTop(); p.Wait(400);
        Side("nichts markiert", 0, 3, 0, 1, 2, 3);
        Side("auf einem blauen Punkt", 4, 5, 0, 1, 2, 3, 4, 5);
        Side("auf einem grünen Punkt", 2, 1, 0, 3, 4, 5);
        Side("nur geklickt", 3, 3, 0, 4, 5);
        Side("wieder angeklickt", 3, 3, 0, 4, 5, 3);
        _marked.Clear(); Mark(); PaintBottom(); p.Wait(300);

        // the cards in the stack
        void Card(string what, int from, int to)
        {
            var want = _marked.ToList();
            var moved = want[from];
            want.RemoveAt(from);
            want.Insert(to, moved);
            Pull(t => _stackList!.TranslatePoint(new Point(90, (_gap + from + (to - from) * t) * Step + 20), _root), from == 0 ? () => p.Film("stapel-ziehen", _stackCard, 0) : null);
            p.Is($"Stapel, {what}: {from + 1} → {to + 1}", p.Until(() => _dragFrom < 0 && _marked.SequenceEqual(want), 1200));
            p.Wait(200);
        }
        _overCard = () => false;
        foreach (var e in _flat.Skip(_picCount).Take(4).ToList()) ToggleMark(e);
        p.Until(() => Stands() && _stackCard.Opacity == 1 && _stackCard.RenderTransform is ScaleTransform { ScaleX: 1, ScaleY: 1 }, 2000);
        Card("frisch", 0, 2);
        Card("noch einmal", 3, 1);
        _overCard = () => true;
        TakeOut(_marked[^1]); p.Until(Stands, 1500);
        Card("nach dem ✕", 0, 1);
        var last = _marked[1];
        _played = _stackList!.TranslatePoint(new Point(_stackList.ActualWidth - 16, (_gap + 1) * Step + 20), _root);
        Send(PreviewMouseDownEvent, MouseDownEvent); Send(PreviewMouseUpEvent, MouseUpEvent);
        p.Is("Stapel: Klick auf das ✕ nimmt heraus", !_marked.Contains(last) && _marked.Count == 2);
        _played = null;
        _marked.Clear(); Mark(); PaintBottom(); p.Wait(300);
        _overCard = () => _stackCard.IsMouseOver;

        // opened upwards: it stands on its line, whatever its height does
        double floor = _root.ActualHeight;
        _root.Stand(floor, true); p.Wait(30);
        double foot = _anim.TranslatePoint(new Point(0, _anim.ActualHeight + M), _root).Y;
        _search.Text = "kurz 1"; p.Until(Rest, 2500); p.Wait(500);
        double foot2 = _anim.TranslatePoint(new Point(0, _anim.ActualHeight + M), _root).Y;
        p.Is($"nach oben geöffnet: unten fest ({foot:0} → {foot2:0})", Math.Abs(foot - floor) < 1 && Math.Abs(foot2 - floor) < 1);
        _search.Text = ""; _root.Stand(0, false); p.Until(Rest, 2500);

        // where the window goes (this one cannot be displayed, only its numbers count)
        _s = 1;
        _work = new Native.RECT(0, 0, 1920, 1040);
        foreach (var (what, y) in new[] { ("oben", 100), ("mittig", 420), ("knapp über der Mitte", 560), ("unten", 1000) })
        {
            _anchor = new Native.RECT(500, y, 501, y + 18);
            Place(first: true); p.Wait(30);
            int top0 = _top;
            double up = top0 + _panel.TranslatePoint(default, _root).Y, down = up + _panel.ActualHeight;
            bool near = _flip ? Math.Abs(down - (y - 8)) <= 1.5 : Math.Abs(up - (y + 26)) <= 1.5 || Math.Abs(down + M - 1040) <= 1.5;
            foreach (var e in _flat.Skip(_picCount).Take(8).ToList()) ToggleMark(e);
            p.Wait(500); Place();
            double up1 = _top + _panel.TranslatePoint(default, _root).Y, c0 = _top + _stackCard.TranslatePoint(default, _root).Y;
            p.Is($"Platz {what} ({(_flip ? "über" : "unter")} der Schreibmarke, Liste {up:0}–{down:0}, Karte {c0:0}–{c0 + CardH():0})", near && top0 == _top && Math.Abs(up - up1) < .5 && c0 >= 0 && c0 + CardH() <= 1040);
            _marked.Clear(); Mark(); PaintBottom(); p.Wait(300);
        }

        // the settings page: nothing jumps, and the upper edge stays where there is room
        void Pages(string what, int y)
        {
            _anchor = new Native.RECT(500, y, 501, y + 18);
            Place(first: true); p.Wait(60);
            double listTop = _root.Top, listH = _panel.ActualHeight;
            foreach (bool show in new[] { true, false })
            {
                double h0 = _panel.ActualHeight, t0 = _root.Top;
                int at = _top;
                var seen = new List<(double T, double H)>();
                var face0 = _face.TranslatePoint(default, _panel);
                bool faceStays = true, joined = true;
                int moved = 0;
                // the strips stay one behind the other, and no group gets past the one before it
                void Strips()
                {
                    if (_setPage?.Parent == null || !_listPage.IsVisible || _setStrip == null) return;
                    moved++;
                    joined &= Math.Abs(_setStrip.Run.Y - _listStrip.Run.Y - (_listPage.ActualHeight - HeadTall)) < 1.5
                        && _setGroups.All(g => g.At.Y > -12) && _setGroups.Where(InSight).Zip(_setGroups.Where(InSight).Skip(1)).All(z => z.Second.At.Y - z.First.At.Y > -12);
                }
                void Look(object? s, EventArgs e) { Strips(); seen.Add((_root.Top, _panel.ActualHeight)); faceStays &= _face.IsVisible && (_face.TranslatePoint(default, _panel) - face0).Length < .01; }
                CompositionTarget.Rendering += Look;
                ShowSettings(show);
                p.Until(() => (show ? _listPage.Visibility == Visibility.Collapsed : _setPage!.Parent == null) && double.IsNaN(_pages.Height), 2000); p.Wait(60);
                CompositionTarget.Rendering -= Look;
                double h1 = _panel.ActualHeight, t1 = _root.Top;
                bool Way(Func<(double T, double H), double> v, double a, double b) => seen.Zip(seen.Skip(1)).All(z => (v(z.Second) - v(z.First)) * Math.Sign(b - a) >= -.6) && seen.All(x => v(x) >= Math.Min(a, b) - .6 && v(x) <= Math.Max(a, b) + .6);
                bool room = _top + t0 + h1 + 2 * M <= 1040;
                bool starts = Math.Abs(h1 - h0) < 20 || Math.Abs(seen[0].H - h0) < Math.Abs(h1 - h0) * .6;
                bool place = show ? !room || t0 == t1 : Math.Abs(t1 - listTop) < .6 && Math.Abs(h1 - listH) < .6;
                p.Is($"Einstellungen {(show ? "auf" : "zu")}, {what} (Oberkante {_top + t0:0} → {_top + t1:0}, Höhe {h0:0} → {h1:0}, {seen.Count} Bilder; Start {starts}, Platz {place}, Streifen {joined})",
                    at == _top && faceStays && joined && moved > 5 && starts && place && seen.Count > 5 && Way(x => x.H, h0, h1) && Way(x => x.T, t0, t1) && _top + t1 + h1 + 2 * M <= 1041);
            }
        }
        foreach (var (what, y) in new[] { ("oben", 60), ("mittig", 420), ("tief", 760), ("unten", 1000) }) Pages("kurze Liste " + what, y);
        for (int i = 0; i < 8; i++) _store.AddForPreview(new ClipEntry { Kind = ClipKind.Text, Text = "Lang " + i });
        _store.AddForPreview(ClipStore.PicForPreview(BitmapSource.Create(8, 8, 96, 96, PixelFormats.Bgr32, null, new byte[256], 32), true, "Screenshot"));
        p.Until(Rest, 2500); p.Wait(500);
        foreach (var (what, y) in new[] { ("oben", 60), ("mittig", 420), ("unten", 1000) }) Pages("lange Liste " + what, y);
        foreach (var e in _store.Entries.Skip(3).ToList()) _store.Remove(e);
        p.Until(Rest, 2500); p.Wait(500);
        foreach (var (what, y) in new[] { ("oben", 60), ("tief", 760), ("unten", 1000) }) Pages("drei Einträge " + what, y);
        ShowSettings(true); p.Film("einst-auf", _root, 30, 100, 180, 280, 480); p.Wait(300);
        ShowSettings(false); p.Film("einst-zu", _root, 30, 100, 180, 280, 480); p.Wait(300);
        // the eyes: ✕ in the list, < in the settings
        (double H, double Gap) Strokes() => (_eyes.Balls[0].ActualHeight, Canvas.GetTop(_eyes.Balls[1]) - Canvas.GetTop(_eyes.Balls[0]));
        bool IsEyes() => !_eyes.Off && Math.Abs(_eyes.Balls[0].ActualWidth - 7.6) < .6 && Math.Abs(Canvas.GetLeft(_eyes.Balls[1]) - 11.6) < .01;
        bool IsCross() => _eyes.Off && Math.Abs(Strokes().H - 16) < .6 && Math.Abs(Strokes().Gap) < .01;
        bool IsBack() => _eyes.Off && Math.Abs(Strokes().H - 10.5) < .6 && Strokes().Gap > 5;
        p.Over(_face);
        p.Is("Liste: Augen werden zum ✕", p.Until(IsCross));
        p.Film("augen-liste", _face, 0);
        p.Leave(_face);
        p.Is("und wieder Augen", p.Until(IsEyes));
        ShowSettings(true); p.Until(() => !_faceRests);
        p.Is("Einstellungen: Augen stehen links", IsEyes() && _face.IsVisible);
        p.Over(_face);
        p.Film("augen-einst", _face, 40, 90, 150, 220, 420);
        p.Is("Einstellungen: Augen werden zum <", p.Until(IsBack));
        p.Film("einst-zurueck", _panel, 0);
        p.Click(_face);
        p.Is("Klick auf < führt zurück", !_onSettings && _open && _faceRests);
        p.Wait(80); p.Click(_face);
        p.Is("schneller zweiter Klick schließt nicht", _open);
        p.Is("danach sind sie unter der Maus das ✕", p.Until(() => !_faceRests && IsCross(), 2000));
        p.Leave(_face);
        p.Is("ohne Maus wieder Augen", p.Until(IsEyes));
        // everything stands when it is over
        bool ListStands() => _listStrip.Run.Y == 0 && _listStrip.Head.Opacity == 1 && _listPage.IsHitTestVisible;
        bool SetStands() => _setStrip!.Run.Y == 0 && _setStrip.HeadAt.Y == 0 && _setStrip.Head.Opacity == 1 && _setPage!.IsHitTestVisible && _setGroups.All(g => g.At.Y == 0);
        p.Is("nach dem Zurück steht die Liste", ListStands());
        ShowSettings(true); p.Wait(20);
        p.Is($"{_setGroups.Count} Gruppen kommen von unten", _setGroups.Count == 6 && _setGroups.All(g => g.At.Y > 20) && _setStrip!.Run.Y > 50);
        p.Is("danach stehen alle Gruppen", p.Until(() => !_faceRests && SetStands(), 2000));
        // scrolled down, the way back begins with what is in sight
        DependencyObject box = _setGroups[0].Parts[0];
        while (box is not ScrollViewer) box = VisualTreeHelper.GetParent(box);
        var sv = (ScrollViewer)box;
        sv.ScrollToEnd(); p.Wait(80);
        ShowSettings(false); p.Wait(120);
        p.Is($"nach unten gescrollt ({sv.VerticalOffset:0} von {sv.ScrollableHeight:0}): die sichtbaren Gruppen gehen mit ({string.Join(" ", _setGroups.Select(g => g.At.Y.ToString("0")))})", _setGroups[^1].At.Y > 5 && _setGroups[0].At.Y == 0);
        p.Until(() => !_faceRests, 2000);
        p.Is("und die Liste steht wieder", ListStands() && _pages.Children.Count == 1);
        // turned back on the way: no jump
        ShowSettings(true); p.Wait(150);
        double before = _setStrip!.Run.Y, groupAt = _setGroups[1].At.Y;
        ShowSettings(false);
        p.Is($"umgedreht: es geht von dort weiter ({before:0} → {_setStrip.Run.Y:0}, Gruppe {groupAt:0} → {_setGroups[1].At.Y:0})", Math.Abs(_setStrip.Run.Y - before) < 25 && Math.Abs(_setGroups[1].At.Y - groupAt) < 20);
        p.Until(() => !_faceRests, 2000); p.Wait(60);
        // turned back in the middle of the way
        double topL = _root.Top, highL = _panel.ActualHeight;
        ShowSettings(true); p.Wait(120); ShowSettings(false); p.Wait(120); ShowSettings(true); p.Wait(60); ShowSettings(false); p.Wait(900);
        p.Is("Einstellungen mittendrin umgedreht: Liste steht wieder", !_onSettings && _listPage.IsVisible && _pages.Children.Count == 1 && Math.Abs(_root.Top - topL) < .6 && Math.Abs(_panel.ActualHeight - highL) < .6 && ListStands());

        ShowSettings(true); p.Wait(120); ShowSettings(false, instant: true); p.Wait(60);
        p.Is("Einstellungen mittendrin sofort zu: Liste ganz da", _pages.Children.Count == 1 && _listPage.IsVisible && ListStands() && Math.Abs(_root.Top - topL) < .6 && Math.Abs(_panel.ActualHeight - highL) < .6);

        // the eyes
        Shot.KnobProbe.EyesTest(p, _eyes);
        _open = false;
    }
#endif
}
