using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// What an entry can do besides being pasted: the menu on „…“ or the right button, Text ändern in its own row,
/// Rückgängig after deleting, everything marked or unmarked at once, and Strg + 1 to 9.
/// </summary>
internal sealed partial class ClipWindow
{
    /// <summary>over panel and Stapel card: the menu</summary>
    private readonly Canvas _over = new();

    private void SetUpMore()
    {
        _root.PreviewMouseDown += (_, e) =>
        {
            if (_menu == null && _edit == null || _over.IsMouseOver || _menu == null && _editCard!.IsMouseOver) return;
            // a click beside it only closes it; it must not paste the row it lands on
            if (_menu != null) CloseMenu();
            else if (_edit!.Text == _editFor!.Text) EndEdit();
            if (e.ChangedButton != MouseButton.Left) return;
            e.Handled = _dropUp = true;
        };
        _root.PreviewMouseLeftButtonUp += (_, e) => { if (_dropUp) { _dropUp = false; e.Handled = true; } };
        PreviewKeyUp += (_, e) => { if (e.Key is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl) QuickOff(); };
        _quickSoon.Tick += (_, _) => { _quickSoon.Stop(); if (_open && Keyboard.Modifiers == ModifierKeys.Control) QuickOn(); };
        _undoGoes.Tick += (_, _) => { _undoGoes.Stop(); _undoText = null; if (_open) PaintBottom(); };
        _scroll.ScrollChanged += (_, e) => { if (_quick.Count > 0 && e.VerticalChange != 0) QuickOn(); };
        _store.PictureRead += () =>
        {
            if (_open && !_onSettings && _edit == null && _query.Length > 0 && _store.Entries.Any(e => e.Kind == ClipKind.Image && !_flat.Contains(e) && (_filter == null || _filter == e.Kind) && Matches(e, _query.ToLowerInvariant()))) Paint();
        };
    }

    private bool _dropUp;

    /// <summary>the window closes: nothing of this stays open, and what was deleted is really gone</summary>
    private void EndMore()
    {
        CloseMenu();
        EndEdit();
        QuickOff();
        _undoGoes.Stop();
        _undoText = _note = null;
        _store.Forget();
    }

    // ---------------------------------------------------------------- deleting, with a way back

    private string? _undoText;
    private readonly DispatcherTimer _undoGoes = new() { Interval = TimeSpan.FromSeconds(6) };

    private void Delete(IReadOnlyList<ClipEntry> some)
    {
        if (some.Count == 0) return;
        _undoText = some.Count == 1 ? Loc("Deleted", "Gelöscht") : Loc($"{some.Count} deleted", $"{some.Count} gelöscht");
        UndoStays();
        _store.Remove(some);
        PaintBottom();
    }

    /// <summary>from now on it stands there for the whole time (again)</summary>
    private void UndoStays()
    {
        _undoGoes.Stop();
        _undoGoes.Start();
        _undoSince.Restart();
    }

    private void BringBack()
    {
        var back = _store.Restore();
        _undoGoes.Stop();
        _undoText = _store.CanRestore ? Loc("Deleted before", "Davor gelöscht") : null;
        if (_undoText != null) UndoStays();
        if (back.Count > 0 && _flat.IndexOf(back[0]) is >= 0 and var at) { _sel = at; Mark(); }
        PaintBottom();
    }

    // ---------------------------------------------------------------- all of them

    private void MarkAll()
    {
        foreach (var e in _flat) if (!_marked.Contains(e)) _marked.Add(e);
        _held = false;
        Mark();
        PaintBottom();
    }

    private void UnmarkAll()
    {
        _marked.Clear();
        Mark();
        PaintBottom();
    }

    // ---------------------------------------------------------------- Strg + 1 to 9

    private readonly DispatcherTimer _quickSoon = new() { Interval = TimeSpan.FromMilliseconds(160) };
    private List<ClipEntry> _quick = [];

    /// <summary>what the numbers 1 to 9 mean right now: the rows to be seen, from the top, then the pictures</summary>
    private List<ClipEntry> QuickList()
    {
        var l = new List<ClipEntry>();
        foreach (var r in _rows.Children.OfType<RowView>())
        {
            double y = r.TranslatePoint(default, _scroll).Y + r.ActualHeight / 2;
            if (y >= 0 && y <= _scroll.ActualHeight) l.Add(r.Entry);
        }
        foreach (var v in _pics.Children.OfType<PicView>())
        {
            double x = v.TranslatePoint(default, _picScroll).X + v.ActualWidth / 2;
            if (x >= 0 && x <= _picScroll.ActualWidth) l.Add(v.Entry);
        }
        return [.. l.Take(9)];
    }

    private void QuickOn()
    {
        if (_marked.Count > 0 || _menu != null || _edit != null || _onSettings) return;
        var was = _quick;
        _quick = QuickList();
        foreach (var e in was.Except(_quick)) if (_views.TryGetValue(e, out var v)) v.Quick(0, 0);
        for (int i = 0; i < _quick.Count; i++) if (_views.TryGetValue(_quick[i], out var v)) v.Quick(i + 1, was.Count > 0 ? 0 : .03 * i);
    }

    private void QuickOff()
    {
        _quickSoon.Stop();
        foreach (var e in _quick) if (_views.TryGetValue(e, out var v)) v.Quick(0, 0);
        _quick = [];
    }

    /// <summary>„Strg 1“ as a quiet key at the right end of a row (on a picture: in its middle)</summary>
    private sealed class QuickKey
    {
        private readonly Panel _in;
        private readonly Border _key;
        private readonly System.Windows.Documents.Run _n = new() { FontWeight = FontWeights.Bold, Foreground = White };
        private readonly TranslateTransform _at = new();
        private int _shown;

        public QuickKey(Panel into, Brush back)
        {
            _in = into;
            var t = new TextBlock { FontSize = 11, Foreground = Gray2, VerticalAlignment = VerticalAlignment.Center };
            t.Inlines.Add(Loc("Ctrl ", "Strg "));
            t.Inlines.Add(_n);
            _key = new Border { Background = back, CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 3, 8, 4), Child = t, IsHitTestVisible = false, RenderTransform = _at, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        public Border Key => _key;

        /// <summary>glides in from the right, gone (0) quicker than it came; another number only changes the number</summary>
        public void Show(int n, double wait)
        {
            bool fresh = _shown == 0;
            _shown = n;
            if (n == 0)
            {
                if (fresh) return;
                Glide.Run(_at, TranslateTransform.XProperty, 0, 14, .14, Glide.Soft);
                Glide.Run(_key, OpacityProperty, _key.Opacity, 0, .14, Glide.Soft, 0, () => { if (_shown == 0) _in.Children.Remove(_key); });
                return;
            }
            _n.Text = n.ToString();
            if (!_in.Children.Contains(_key)) _in.Children.Add(_key);
            if (!fresh) return;
            Glide.Run(_at, TranslateTransform.XProperty, 14, 0, .24, Glide.Calm, wait);
            Glide.Run(_key, OpacityProperty, 0, 1, .16, Glide.Soft, wait);
        }
    }

    // ---------------------------------------------------------------- what fits the kind

    private sealed record Deed(string Icon, string Name, string? Key, Action Run, bool Danger = false);

    /// <summary>opens a page or a folder; replaced in tests</summary>
    internal static Action<string, string?> Launch = (what, args) =>
    {
        try { Process.Start(new ProcessStartInfo(what, args ?? "") { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) { Log.Line("open: " + e.Message); }
    };

    /// <summary>only web addresses: whatever else a text may contain is never started</summary>
    internal static string? WebOf(string text)
    {
        string s = text.Trim();
        if (s.Length == 0 || s.Any(char.IsWhiteSpace)) return null;
        if (!s.Contains("://")) s = "https://" + s;
        return Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) && u.Host.Length > 0 ? u.AbsoluteUri : null;
    }

    private IEnumerable<Deed> Fitting(ClipEntry e)
    {
        if (e.Secret) yield break;
        void Go(string what, string? args = null) { Away(false); Launch(what, args); }
        switch (e.Kind)
        {
            case ClipKind.Link when WebOf(e.Text) is { } url:
                yield return new(Icons.Open, Loc("Open link", "Link öffnen"), Loc("Ctrl O", "Strg O"), () => Go(url));
                break;
            case ClipKind.Address:
                string where = string.Join(", ", e.Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
                yield return new(Icons.MapPin, Loc("Show in Google Maps", "In Google Maps zeigen"), Loc("Ctrl O", "Strg O"), () => Go("https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(where)));
                break;
            case ClipKind.Color when CssColor.Parse(e.Text) is { } c:
                foreach (var (icon, name, text) in new[] { (Icons.Hash, "HEX", CssColor.Hex(c)), (Icons.Palette, "RGB", CssColor.Rgb(c)) })
                    yield return new(icon, Loc($"Copy as {name}", $"Als {name} kopieren"), null, () => { Away(true, SaidOf(e), Loc("Copied", "Kopiert")); _store.CopyText(text, e.App); });
                break;
            case ClipKind.File when e.Files is { Length: > 0 } f && (File.Exists(f[0]) || Directory.Exists(f[0])):
                yield return new(Icons.File, Loc("Show in folder", "Im Ordner zeigen"), Loc("Ctrl O", "Strg O"), () => Go("explorer.exe", $"/select,\"{f[0]}\""));
                break;
        }
    }

    private Border? SaidOf(ClipEntry e) => _paste is { } p && p.For == e ? p.B : null;

    private static bool CanEdit(ClipEntry e) => e.Kind is not (ClipKind.Image or ClipKind.File) && !e.Secret;

    // ---------------------------------------------------------------- the menu of an entry

    private Border? _menu;
    private readonly List<(Border B, Deed Deed)> _menuRows = [];
    private int _menuAt = -1;

    private IEnumerable<Deed?> Deeds(ClipEntry e)
    {
        yield return new(Icons.Enter, Loc("Paste", "Einfügen"), "↵", () => PasteOne(e));
        if (e.Kind != ClipKind.Image) yield return new(Icons.Text, e.Kind == ClipKind.File ? Loc("Paste path as text", "Pfad als Text einfügen") : Loc("Paste without formatting", "Ohne Formatierung einfügen"), Loc("Shift ↵", "Umschalt ↵"), () => PasteOne(e, plain: true));
        yield return new(Icons.Copy, Loc("Copy", "Kopieren"), null, () => CopyOne(e, SaidOf(e)));
        yield return null;
        bool any = false;
        foreach (var d in Fitting(e)) { any = true; yield return d; }
        if (CanEdit(e)) { any = true; yield return new(Icons.Pencil, Loc("Edit text", "Text ändern"), "F2", () => StartEdit(e)); }
        if (e.Kind == ClipKind.Image && e.Image is { } img)
        {
            any = true;
            yield return new(Icons.Scan, Loc("Copy text", "Text kopieren"), null, () => CopyMenuText(e, img));
            yield return new(Icons.Eye, Loc("View large", "Groß anschauen"), null, () => ViewPicture(e, img));
            yield return new(Icons.Pencil, Loc("Edit", "Bearbeiten"), "F2", () => EditPicture(e, img));
            yield return new(Icons.Download, Loc("Save as file …", "Als Datei speichern …"), null, () => SavePicture(img));
        }
        if (any) yield return null;
        if (e.Kind != ClipKind.Image) yield return new(Icons.Pin, e.Pinned ? Loc("Unpin", "Lösen") : Loc("Pin", "Anheften"), null, () => _store.Pin(e));
        yield return new(Icons.StackPlus, _marked.Contains(e) ? Loc("Deselect", "Abwählen") : Loc("Select", "Auswählen"), "Tab", () => ToggleMark(e));
        yield return new(Icons.Stack, Loc("Select all", "Alle auswählen"), Loc("Ctrl A", "Strg A"), MarkAll);
        if (_marked.Count > 0) yield return new(Icons.X, Loc("Deselect all", "Alle abwählen"), "Esc", UnmarkAll);
        yield return null;
        yield return new(Icons.Trash, Loc("Delete", "Löschen"), null, () => Delete([e]), Danger: true);
        if (_marked.Count > 0) yield return new(Icons.Trash, Loc($"Delete selected ({_marked.Count})", $"Ausgewählte löschen ({_marked.Count})"), Loc("Del", "Entf"), () => Delete(_marked.ToList()), Danger: true);
    }

    /// <summary>Text kopieren from the menu: without a text in the picture the bar at the bottom says so</summary>
    private async void CopyMenuText(ClipEntry e, System.Windows.Media.Imaging.BitmapSource img)
    {
        var r = await Shot.ShotText.Read(img);
        if (!_open) return;
        if (r.Text.Length > 0) { Away(true); _store.AddText(r.Text, Loc("Text from image", "Text aus Bild"), img); return; }
        _note = Loc("No text found in the image", "Kein Text im Bild gefunden");
        PaintFloat();
        Later(2, () => { _note = null; if (_open) PaintFloat(); });
    }

    /// <summary>at: the spot in the window, the menu opens out of it; from „…“ the button itself becomes the card</summary>
    private void ShowMenu(ClipEntry e, Point at, Border? button = null)
    {
        CloseMenu();
        HideInfo();
        QuickOff();
        _tips.Hide();
        if (_flat.IndexOf(e) is >= 0 and var i && i != _sel) { _sel = i; Mark(); }
        var list = new StackPanel();
        foreach (var d in Deeds(e))
        {
            if (d == null) { list.Children.Add(new Border { Height = .5, Background = Hairline, Margin = new Thickness(10, 4, 10, 4) }); continue; }
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ico = Icons.Make(d.Icon, 14, d.Danger ? Parts.Red : Gray2);
            ico.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(ico);
            var t = new TextBlock { Text = d.Name, FontSize = 12.5, Foreground = d.Danger ? Parts.Red : White, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            if (d.Key != null)
            {
                var k = new TextBlock { Text = d.Key, FontSize = 10.5, Foreground = Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
                Grid.SetColumn(k, 2);
                g.Children.Add(k);
            }
            var row = new Border { Height = 30, CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 0, 10, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = g };
            int n = _menuRows.Count;
            row.MouseEnter += (_, _) => MenuTo(n);
            row.MouseLeftButtonUp += (_, ev) => { ev.Handled = true; MenuRun(n); };
            _menuRows.Add((row, d));
            list.Children.Add(row);
        }
        // what is drawn (with its shadow) and what is written on it are two things: both open up together
        var back = new Border { Background = Surface, CornerRadius = new CornerRadius(15), BorderBrush = Hairline, BorderThickness = new Thickness(.5), Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 8, Direction = 270, Opacity = .5, Color = Colors.Black } };
        var front = new Border { Padding = new Thickness(5.5), MinWidth = 214, Child = list };
        var card = _menu = new Border { Background = Brushes.Transparent, Child = new Grid { Children = { back, front } } };
        card.MouseDown += (_, ev) => ev.Handled = true;
        card.MouseRightButtonUp += (_, ev) => ev.Handled = true;
        card.MouseLeave += (_, _) => MenuTo(-1);
        _over.Children.Add(card);
        card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = card.Width = card.DesiredSize.Width, h = card.Height = card.DesiredSize.Height;
        var from = at;
        if (button != null)
        {
            from = button.TranslatePoint(new Point(button.ActualWidth / 2, button.ActualHeight / 2), _over);
            at = new Point(from.X + MenuDot - w, from.Y - MenuDot);
        }
        double x = Math.Clamp(at.X, 6, Math.Max(6, _root.ActualWidth - w - 6)), y = Math.Clamp(at.Y, 6, Math.Max(6, _root.ActualHeight - h - 10));
        Canvas.SetLeft(card, x);
        Canvas.SetTop(card, y);
        Unfold(back, front, list, w, h, Math.Clamp(from.X - x, MenuDot, w - MenuDot), Math.Clamp(from.Y - y, MenuDot, h - MenuDot));
    }

    private const double MenuDot = 15;      // half a round button

    /// <summary>from a circle as big as the button to the whole card; the rows follow one after the other</summary>
    private static void Unfold(Border back, Border front, Panel rows, double w, double h, double cx, double cy)
    {
        var small = new Rect(cx - MenuDot, cy - MenuDot, 2 * MenuDot, 2 * MenuDot);
        back.BeginAnimation(MarginProperty, new ThicknessAnimation(new Thickness(small.X, small.Y, w - small.Right, h - small.Bottom), new Thickness(0), S(.34)) { EasingFunction = Glide.Calm, FillBehavior = FillBehavior.Stop });
        var cut = new RectangleGeometry(new Rect(0, 0, w, h), 15, 15);
        front.Clip = cut;
        cut.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(small, new Rect(0, 0, w, h), S(.34)) { EasingFunction = Glide.Calm, FillBehavior = FillBehavior.Stop });
        int i = 0;
        foreach (UIElement r in rows.Children)
        {
            double wait = Math.Min(.06 + .028 * i++, .34);
            var t = new TranslateTransform();
            r.RenderTransform = t;
            Glide.Run(r, OpacityProperty, 0, 1, .22, Glide.Soft, wait);
            Glide.Run(t, TranslateTransform.YProperty, -8, 0, .22, Glide.Calm, wait);
        }
    }

    private void Fade(FrameworkElement card)
    {
        card.IsHitTestVisible = false;
        var o = new DoubleAnimation(0, S(.1));
        o.Completed += (_, _) => _over.Children.Remove(card);
        card.BeginAnimation(OpacityProperty, o);
    }

    private void CloseMenu()
    {
        if (_menu is not { } m) return;
        _menu = null;
        _menuRows.Clear();
        _menuAt = -1;
        Fade(m);
    }

    private void MenuTo(int n)
    {
        _menuAt = n;
        for (int i = 0; i < _menuRows.Count; i++) _menuRows[i].B.Background = i == n ? Chosen : Brushes.Transparent;
    }

    private void MenuRun(int n)
    {
        if (n < 0 || n >= _menuRows.Count) return;
        var run = _menuRows[n].Deed.Run;
        CloseMenu();
        _search.Focus();
        run();
    }

    private void MenuKey(Key k)
    {
        int n = _menuRows.Count;
        switch (k)
        {
            case System.Windows.Input.Key.Down: MenuTo((_menuAt + 1) % n); break;
            case System.Windows.Input.Key.Up: MenuTo(_menuAt <= 0 ? n - 1 : _menuAt - 1); break;
            case System.Windows.Input.Key.Enter: if (_menuAt >= 0) MenuRun(_menuAt); break;
            case System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift: break;
            default: CloseMenu(); break;
        }
    }

    // ---------------------------------------------------------------- Text ändern

    private TextBox? _edit;
    private ClipEntry? _editFor;
    private Border? _editCard;
    private RowView? _editRow;
    /// <summary>the list changed while a text was open: it is built anew afterwards, so nothing moves under the fingers</summary>
    private bool _paintAfter;

    /// <summary>the row itself becomes the field: it grows at its place, the others make room</summary>
    private void StartEdit(ClipEntry e)
    {
        if (!CanEdit(e) || _viewBusy) return;
        CloseMenu();
        EndEdit();
        if (!_views.TryGetValue(e, out var v) || v is not RowView row) return;
        HideInfo();
        QuickOff();
        _tips.Hide();
        if (_flat.IndexOf(e) is >= 0 and var at && at != _sel) { _sel = at; Mark(); }
        _editFor = e;
        var box = _edit = new TextBox
        {
            Text = e.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 50, MaxHeight = 220, FontSize = 13, Padding = new Thickness(9, 7, 9, 7), BorderThickness = new Thickness(0),
            Background = Brushes.Transparent, Foreground = White, CaretBrush = White, SelectionBrush = Blue, FocusVisualStyle = null, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        };
        if (e.Kind == ClipKind.Code) { box.FontFamily = new FontFamily("Cascadia Mono, Consolas"); box.FontSize = 12; }
        var bar = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        // the narrow list of the wide look has no room for it
        if (!_wide) bar.Children.Add(new TextBlock { Text = Loc("Shift ↵ new line", "Umschalt ↵ neue Zeile"), FontSize = 10.5, Foreground = Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (text, run, tip, key) in new (string, Action, string, string)[] { (Loc("Cancel", "Abbrechen"), EndEdit, Loc("Change nothing", "Nichts ändern"), "Esc"), (Loc("Save", "Speichern"), () => SaveEdit(), Loc("Only change it, don't paste", "Nur ändern, nicht einfügen"), Loc("Ctrl S", "Strg S")) })
        {
            var b = Parts.Mini(null, text, run);
            b.Height = 30; b.CornerRadius = new CornerRadius(15); b.Margin = new Thickness(0, 0, 5, 0);
            Parts.Tip(b, tip, key);
            sp.Children.Add(b);
        }
        var paste = Parts.Pill(Icons.Enter, Loc("Paste", "Einfügen"), PasteEdit, Loc("Paste the changed text", "Geändert einfügen"), "↵");
        paste.Margin = new Thickness(0);
        sp.Children.Add(paste);
        bar.Children.Add(sp);
        var field = new Border { Background = B("#0A0A0B"), CornerRadius = new CornerRadius(12), Child = box };
        var card = _editCard = new Border { Padding = new Thickness(7), Background = Brushes.Transparent, Cursor = Cursors.Arrow, Child = new StackPanel { Children = { field, bar } } };
        // the row underneath must not take it for a click on itself
        card.MouseDown += (_, ev) => ev.Handled = true;
        card.MouseUp += (_, ev) => ev.Handled = true;
        (_editRow = row).Become(card);
        Glide.Run(bar, OpacityProperty, 0, 1, .2, Glide.Soft, .1);
        box.CaretIndex = box.Text.Length;
        box.Focus();
    }

    private void EndEdit()
    {
        if (_editRow is not { } row) return;
        (_edit, _editFor, _editCard, _editRow) = (null, null, null, null);
        row.Become(null, instant: !_open);
        _search.Focus();
        if (!_paintAfter) return;
        _paintAfter = false;
        if (_open) Paint();
    }

    /// <summary>the changed text takes its place in the list; an emptied one changes nothing</summary>
    private ClipEntry? SaveEdit()
    {
        if (_edit is not { } box || _editFor is not { } old) return null;
        string text = box.Text;
        if (string.IsNullOrWhiteSpace(text) || text == old.Text) { EndEdit(); return old; }
        // the list is built anew from what is to be seen now: the open row closes by the others moving up
        (_edit, _editFor, _editCard, _editRow) = (null, null, null, null);
        _paintAfter = false;
        var e = _store.Edit(old, text);
        _search.Focus();
        if (_marked.Count == 0 && _flat.IndexOf(e) is >= 0 and var at) { _sel = at; Mark(); }
        return e;
    }

    private void PasteEdit()
    {
        if (SaveEdit() is { } e) PasteOne(e);
    }

    private void EditKey(KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; EndEdit(); }
        else if (e.Key == System.Windows.Input.Key.Enter && mods == ModifierKeys.None) { e.Handled = true; PasteEdit(); }
        else if (e.Key == System.Windows.Input.Key.S && mods == ModifierKeys.Control) { e.Handled = true; SaveEdit(); }
        else if (e.Key == System.Windows.Input.Key.Tab) e.Handled = true;
    }

    // ---------------------------------------------------------------- keys

    /// <summary>the keys of this part; true: done with</summary>
    private bool MoreKey(Key k, ModifierKeys mods, bool repeat)
    {
        if (_menu != null) { MenuKey(k); return true; }
        var cur = _sel < _flat.Count ? _flat[_sel] : null;
        if (k is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl) { if (!repeat && _quick.Count == 0) _quickSoon.Start(); return false; }
        if (k == System.Windows.Input.Key.Apps || k == System.Windows.Input.Key.F10 && mods == ModifierKeys.Shift)
        {
            if (cur != null && _views.TryGetValue(cur, out var v)) ShowMenu(cur, ((FrameworkElement)v).TranslatePoint(new Point(40, 36), _over));
            return true;
        }
        if (k == System.Windows.Input.Key.F2 && mods == ModifierKeys.None)
        {
            if (cur != null && CanEdit(cur)) StartEdit(cur);
            else if (cur is { Kind: ClipKind.Image, Image: { } img }) EditPicture(cur, img);
            return true;
        }
        if (mods != ModifierKeys.Control) return false;
        int n = k is >= System.Windows.Input.Key.D1 and <= System.Windows.Input.Key.D9 ? k - System.Windows.Input.Key.D1 : k is >= System.Windows.Input.Key.NumPad1 and <= System.Windows.Input.Key.NumPad9 ? k - System.Windows.Input.Key.NumPad1 : -1;
        if (n >= 0)
        {
            var list = _quick.Count > 0 ? _quick : QuickList();
            if (_marked.Count == 0 && n < list.Count) PasteOne(list[n]);
            return true;
        }
        switch (k)
        {
            case System.Windows.Input.Key.B:
                if (!repeat) SwitchView(!_wide);
                return true;
            case System.Windows.Input.Key.A:
                if (_flat.Count > 0 && _flat.All(_marked.Contains)) UnmarkAll(); else MarkAll();
                return true;
            case System.Windows.Input.Key.Z when _store.CanRestore:
                BringBack();
                return true;
            case System.Windows.Input.Key.O:
                if (cur != null) Fitting(cur).FirstOrDefault(d => d.Key != null)?.Run();
                return true;
        }
        return false;
    }
}
