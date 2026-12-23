#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlinkClip.Shot;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

internal sealed partial class ClipWindow
{
    /// <summary>menu, Rückgängig, everything marked, Strg + 1 to 9, Text ändern, plain text, kept pins and the search in
    /// pictures; in a window Windows cannot display, and without touching the clipboard of this PC</summary>
    internal void MoreTest(KnobProbe p, string folder)
    {
        var opened = new List<string>();
        Launch = (what, args) => opened.Add(what + (args != null ? " " + args : ""));
        _open = _opening = true;
        ApplyMode();
        Content = null;
        using var src = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("BlinkClip-Test") { ParentWindow = -3, WindowStyle = 0 }) { SizeToContent = SizeToContent.WidthAndHeight };
        _hwnd = src.Handle;
        _root.Width = Pw + 2 * M + CW;
        _root.Tall = 900;
        src.RootVisual = _root;
        _anim.Opacity = 1;
        _scale.ScaleX = _scale.ScaleY = 1;
        TextElement.SetForeground(_root, White);
        TextElement.SetFontFamily(_root, FontFamily);
        p.Root(_root, 0, 0);
        Paint(still: true);
        p.Wait(60);
        RowView Row(ClipEntry e) => (RowView)_views[e];
        bool Rest() => _ghosts.Children.Count == 0 && _picGhosts.Children.Count == 0 && _flying.Count == 0 && double.IsNaN(_scroll.Height)
            && _rows.Children.OfType<RowView>().All(r => Mover.Y(r) == 0 && Mover.X(r) == 0 && r.Opacity == 1 && Mover.Of(r).Rot.Angle == 0) && _pics.Children.OfType<PicView>().All(v => Mover.X(v) == 0 && v.Opacity == 1);
        ClipEntry Of(ClipKind k) => _flat.First(e => e.Kind == k);
        string Put1() => ClipStore.LastPut?.GetData(DataFormats.UnicodeText) as string ?? "";
        void Again() { p.Wait(20); _open = true; _hideGen++; _anim.BeginAnimation(OpacityProperty, null); _anim.Opacity = 1; _root.IsHitTestVisible = true; Paint(still: true); p.Wait(30); }
        bool Pill(Floats what) => _floats == what && _float.Children.Count == (what == Floats.Nothing ? 0 : 1) && _bottom.Child.Opacity == (what == Floats.Nothing ? 1 : 0) && (_floatBar == null || _floatBar.Opacity == 1 && ((TranslateTransform)_floatBar.RenderTransform).Y == 0);
        bool Small() => !_faceAway && ((UIElement)_face.Child).Opacity == 1 && _faceAt.Y == 0 && _face.IsHitTestVisible && _listStrip.HeadAt.X == 0 && _close.Opacity == 0 && !_close.IsHitTestVisible;
        bool Big() => _faceAway && ((UIElement)_face.Child).Opacity == 0 && !_face.IsHitTestVisible && _bigAt.Y == Peeks && _empty.IsVisible && _listStrip.HeadAt.X == -CloseRoom && _close.Opacity == 1 && _close.IsHitTestVisible;
        const ModifierKeys Ctrl = ModifierKeys.Control, None = ModifierKeys.None;

        // ---- Rückgängig
        double bottom = _bottom.ActualHeight;
        var order = _store.Entries.ToList();
        _sel = _picCount + 2; Mark();
        var dead = _flat[_sel];
        Delete([dead]);
        p.Wait(30);
        p.Is("gelöscht: unten steht Rückgängig, gleich hoch", !_store.Entries.Contains(dead) && _undoText == "Gelöscht" && Math.Abs(_bottom.ActualHeight - bottom) < .01);
        p.Film("u-geloescht", _panel, 60, 160, 260, 500);
        p.Until(Rest, 2000);
        p.Is("die Pille steht, die Tasten darunter sind weg", p.Until(() => Pill(Floats.Undo)) && _floatText!.Text == "Gelöscht");
        double ring = _clock!.StrokeDashOffset;
        p.Wait(400);
        p.Is($"die Uhr läuft ({ring:0.0} → {_clock.StrokeDashOffset:0.0} von {ClockRound:0.0})", _clock.StrokeDashOffset > ring + .5 && Math.Abs(_clock.StrokeDashOffset / ClockRound - _undoSince.Elapsed.TotalSeconds / 6) < .04);
        double lane = _floatBar!.TranslatePoint(default, _panel).Y, listEnd = _scroll.TranslatePoint(new Point(0, _scroll.ActualHeight), _panel).Y;
        p.Is($"sie verdeckt die Liste nicht ({lane:0.0} unter {listEnd:0.0})", lane > listEnd - 3);
        p.Is("Strg + Z", MoreKey(System.Windows.Input.Key.Z, Ctrl, false) && _store.Entries.SequenceEqual(order) && _flat[_sel] == dead);
        p.Wait(15);
        p.Is($"sie kommt von rechts ({Mover.X(Row(dead)):0})", Mover.X(Row(dead)) > 50);
        p.Film("u-zurueck", _panel, 40, 140, 220, 320, 500);
        p.Is("und steht wieder", p.Until(Rest, 2000) && _undoText == null && p.Until(() => Pill(Floats.Nothing)) && Math.Abs(_bottom.ActualHeight - bottom) < .01);
        var two = new[] { _flat[_picCount], _flat[_picCount + 1] };
        Delete([two[0]]); p.Wait(40); Delete([two[1]]); p.Wait(40);
        BringBack(); p.Is("zweimal gelöscht, einmal zurück", _store.Entries.Contains(two[1]) && !_store.Entries.Contains(two[0]) && _undoText != null);
        var late = new ClipEntry { Kind = ClipKind.Text, Text = "inzwischen kopiert" };
        _store.AddForPreview(late); p.Wait(40);
        BringBack(); p.Is("obwohl inzwischen etwas Neues kam", _store.Entries.Skip(1).SequenceEqual(order));
        _store.Remove(late); _store.Forget(); p.Is("und noch einmal", _store.Entries.SequenceEqual(order) && !_store.CanRestore && p.Until(Rest, 2000));
        var pic = _flat[0];
        Delete([pic]); p.Until(Rest, 2000); BringBack();
        p.Is("auch ein Bild", _store.Entries.SequenceEqual(order) && p.Until(Rest, 2000) && _flat[0] == pic);

        // ---- everything at once
        p.Is("Strg + A", MoreKey(System.Windows.Input.Key.A, Ctrl, false) && _marked.Count == _flat.Count && _marked.SequenceEqual(_flat));
        p.Wait(500);
        p.Is("unten gleich hoch, die Kapsel zeigt " + ((TextBlock)_floatNum!.Child).Text, Math.Abs(_bottom.ActualHeight - bottom) < .01 && Pill(Floats.Marked) && ((TextBlock)_floatNum.Child).Text == _flat.Count.ToString() && _floatAll!.Opacity < 1);
        p.Snap("m-alle");
        var bin = ((Panel)_floatBar!.Child).Children.OfType<Border>().Last();
        p.Over(bin); p.Wait(500);
        p.Is("ihr Name steht in der Blase: " + _tips.Text, _tips.Text.StartsWith("Ausgewählte löschen"));
        p.Snap("m-kapsel");
        p.Leave(bin);
        p.Is("nochmal: keins mehr", MoreKey(System.Windows.Input.Key.A, Ctrl, false) && _marked.Count == 0);
        p.Film("m-kapsel-geht", _panel, 30, 90, 200);
        ToggleMark(_flat[0]); ToggleMark(_flat[_picCount]);
        p.Film("m-kapsel-kommt", _panel, 30, 100, 180, 400);
        p.Is("abgewählt und sofort wieder ausgewählt: die Karte ist da", _stackCard.IsVisible && _stackCard.Opacity == 1);
        p.Snap("m-zwei");
        MarkAll(); UnmarkAll();
        ToggleMark(_flat[0]); ToggleMark(_flat[_picCount]); ToggleMark(_flat[_picCount + 1]);
        var gone = _marked.ToList();
        Delete(_marked.ToList());
        p.Is("Auswahl gelöscht", gone.All(e => !_store.Entries.Contains(e)) && _marked.Count == 0 && _undoText == "3 gelöscht" && p.Until(Rest, 2500));
        BringBack();
        p.Is("Auswahl zurück", _store.Entries.SequenceEqual(order) && p.Until(Rest, 2500));
        MarkAll(); Delete(_marked.ToList());
        p.Is("alles gelöscht", _store.Entries.Count == 0 && p.Until(Rest, 2500) && _empty.IsVisible);
        p.Is("leer mit Pille: die Augen bleiben noch oben", p.Until(Small) && _emptyHead.Text == "Noch nichts da");
        p.Snap("m-leer");
        _undoGoes.Stop(); _undoText = null; PaintBottom();
        p.Film("v-augen", _panel, 60, 200, 330, 480, 900, 1500, 2100, 2600);
        p.Is("ohne Pille schauen sie über die Kante", p.Until(Big, 3500) && p.Until(() => _big.Aim == null));
        p.Snap("v-leer");
        Rect In(FrameworkElement el) => new(el.TranslatePoint(default, _panel), el.RenderSize);
        var (cross, wheel, field) = (In(_closeBtn), In(_gear), In((FrameworkElement)((FrameworkElement)_search.Parent).Parent));
        p.Is($"das ✕ steht oben rechts ({_panel.ActualWidth - cross.Right:0.0} vom Rand), neben dem Zahnrad ({cross.Left - wheel.Right:0.0}), die Suche links ({field.Left:0.0})", Math.Abs(_panel.ActualWidth - cross.Right - 12.5) < 1 && Math.Abs(cross.Left - wheel.Right - 6) < .6 && Math.Abs(cross.Top - wheel.Top) < .1 && field.Left is > 12 and < 22);
        p.Is("an seiner Stelle trifft die Maus das ✕", _panel.InputHitTest(new Point(cross.Left + 15, cross.Top + 15)) is DependencyObject hit && (hit == _closeBtn || _closeBtn.IsAncestorOf(hit)));
        double mid = _big.Face.TranslatePoint(new Point(_big.Face.ActualWidth / 2, 0), _leftBox).X;
        p.Is($"die Augen stehen in der Mitte ({mid:0.0} von {_leftBox.ActualWidth:0.0})", Math.Abs(mid - _leftBox.ActualWidth / 2) < 1);
        p.Over(_face); p.Wait(500);
        p.Is("Maus oben links: sie bleiben unten", Big());
        p.Leave(_face);
        p.Over(_closeBtn); p.Wait(500);
        p.Is("Maus auf dem ✕: sie bleiben unten, in der Blase steht " + _tips.Text, Big() && _tips.Text.StartsWith("Schließen"));
        p.Snap("v-x");
        p.Leave(_closeBtn);
        ShowSettings(true); p.Until(() => !_faceRests, 2000);
        p.Is("in den Einstellungen stehen sie links", p.Until(Small));
        ShowSettings(false); p.Until(() => !_faceRests, 2000);
        p.Is("zurück in der leeren Liste unten", p.Until(Big, 2000));
        BringBack();
        p.Is("alles zurück", _store.Entries.SequenceEqual(order) && p.Until(Rest, 2500) && p.Until(Small) && !_empty.IsVisible && _bottom.IsVisible);
        _search.Text = "gibtesnicht";
        p.Film("v-suche", _panel, 60, 300, 560, 760, 1100);
        p.Is("nichts gefunden: " + _emptySub.Text, p.Until(Big, 3000) && _emptyHead.Text == "Nichts gefunden" && _emptySub.Text == "Versuch ein anderes Wort");
        double foot = _empty.TranslatePoint(new Point(0, _empty.ActualHeight), _panel).Y;
        p.Is($"ihre Kante ist die Kante des Fensters ({foot:0.0} von {_panel.ActualHeight:0.0}), nichts zu scrollen", Math.Abs(foot - _panel.ActualHeight) < 1.6 && _scroll.ScrollableHeight < .6);
        p.Snap("v-nichts");
        p.Click(_closeBtn);
        p.Is("ein Klick auf das ✕ schließt", p.Until(() => !_open, 1000));
        Again();
        p.Is("wieder offen: Augen unten, ✕ oben rechts", p.Until(Big, 3500));
        _search.Text = "";
        p.Film("v-suche-weg", _panel, 60, 160, 400);
        p.Is("Suche leer: alles wieder da", p.Until(Rest, 2500) && p.Until(Small));

        // ---- Strg + 1 to 9
        p.Wait(350);
        QuickOn();
        p.Film("q-film", _panel, 30, 120, 220, 400, 600);
        p.Is($"Zahlen: {_quick.Count}, zuerst die Zeilen", _quick.Count is > 4 and <= 9 && _quick[0] == _flat[_picCount]);
        p.Snap("q-zahlen");
        List<Border> Keys() => [.. _quick.Select(e => ((Panel)(_views[e] is RowView r ? r.Content : (UIElement)_views[e])).Children.OfType<Border>().FirstOrDefault(b => b.Child is TextBlock { Inlines.Count: 2 } t && ((Run)t.Inlines.First()).Text == "Strg ")).OfType<Border>()];
        p.Is("jede hat ihre Taste, ganz da", Keys().Count == _quick.Count && p.Until(() => Keys().All(k => k.Opacity == 1 && ((TranslateTransform)k.RenderTransform).X == 0)));
        QuickOff(); QuickOn();
        p.Is("losgelassen und gleich wieder gedrückt: alle da", p.Until(() => Keys().Count == _quick.Count && Keys().All(k => k.Opacity == 1)));
        p.Wait(200); p.Is("und sie bleiben", Keys().Count == _quick.Count);
        var second = _quick[1];
        ClipStore.LastPut = null;
        MoreKey(System.Windows.Input.Key.D2, Ctrl, false);
        p.Is("Strg + 2 fügt die zweite ein", !_open && Put1() == second.Text && _quick.Count == 0);
        Again();
        QuickOn(); p.Wait(500); var keys = Keys(); QuickOff();
        p.Is("Zahlen sind weg", keys.Count > 4 && p.Until(() => keys.All(k => k.Parent == null)) && _views.Values.OfType<RowView>().All(r => ((Panel)r.Content).Children.OfType<TextBlock>().All(t => t.Opacity == 1)));
        var first = QuickList()[0];
        MoreKey(System.Windows.Input.Key.NumPad1, Ctrl, false);
        p.Is("auch ohne zu warten, mit dem Ziffernblock", Put1() == first.Text);
        Again();

        // ---- plain
        var bold = new ClipEntry { Kind = ClipKind.Text, Text = "fett", App = "Word", Html = "<b>fett</b>", Rtf = "{\\rtf1 fett}" };
        _store.AddForPreview(bold);
        _store.Put(bold);
        bool Has(string f) => ClipStore.LastPut!.GetDataPresent(f);
        p.Is("mit Formatierung", Has(DataFormats.Html) && Has(DataFormats.Rtf) && Put1() == "fett");
        _store.Put(bold, plain: true);
        p.Is("Umschalt + Enter: nur Text", !Has(DataFormats.Html) && !Has(DataFormats.Rtf) && Put1() == "fett");
        _set.KeepFormat = false; _store.Put(bold);
        p.Is("Schalter aus: nur Text", !Has(DataFormats.Html) && Put1() == "fett");
        _set.KeepFormat = true;
        var file = new ClipEntry { Kind = ClipKind.File, Text = "win.ini", Files = [@"C:\Windows\win.ini"], App = "Explorer" };
        _store.AddForPreview(file);
        _store.Put(file, plain: true);
        p.Is("Datei: ihr Pfad", Put1() == @"C:\Windows\win.ini" && !Has(DataFormats.FileDrop));

        // ---- the menu
        p.Until(Rest, 2000); p.Wait(400);
        string Names() => string.Join("|", _menuRows.Select(r => r.Deed.Name));
        void Do(string name) => MenuRun(_menuRows.FindIndex(r => r.Deed.Name == name));
        var link = Of(ClipKind.Link);
        _sel = _flat.IndexOf(link); Mark(); p.Wait(300);
        if (!_wide) p.Click(_acts[^2]); else ShowMenu(link, new Point(120, 200));
        p.Film("k-auf", _root, 30, 90, 160, 250, 400, 650);
        p.Is("Menü: " + Names(), _menu != null && Names().StartsWith("Einfügen|Ohne Formatierung einfügen|Kopieren|Link öffnen|Text ändern|"));
        MenuKey(System.Windows.Input.Key.Down); MenuKey(System.Windows.Input.Key.Down);
        p.Snap("k-menue");
        var c = _menu!;
        if (!_wide)
        {
            var dots = _acts[^2].TranslatePoint(new Point(_acts[^2].ActualWidth / 2, _acts[^2].ActualHeight / 2), _root);
            p.Is($"es liegt über dem Knopf ({dots.X:0},{dots.Y:0} in {Canvas.GetLeft(c):0},{Canvas.GetTop(c):0}+{c.ActualWidth:0}×{c.ActualHeight:0})", new Rect(Canvas.GetLeft(c), Canvas.GetTop(c), c.ActualWidth, c.ActualHeight).Contains(dots));
        }
        p.Is("alle Zeilen stehen", _menuRows.All(r => r.B.Opacity == 1 && ((TranslateTransform)r.B.RenderTransform).Y == 0));
        p.Is("ganz im Fenster", Canvas.GetLeft(c) >= 0 && Canvas.GetTop(c) >= 0 && Canvas.GetLeft(c) + c.ActualWidth <= _root.ActualWidth && Canvas.GetTop(c) + c.ActualHeight <= _root.ActualHeight);
        MenuKey(System.Windows.Input.Key.Escape);
        p.Is("Esc schließt nur das Menü", _menu == null && _open && p.Until(() => _over.Children.Count == 0));
        // the click beside it must not paste what it lands on
        ShowMenu(link, new Point(60, 400)); p.Wait(60);
        ClipStore.LastPut = null;
        _played = Row(_flat[_picCount]).TranslatePoint(new Point(150, 20), _root);
        var under = (UIElement)_root.InputHitTest(_played.Value);
        bool pasted = false;
        foreach (var (pre, then) in new[] { (PreviewMouseDownEvent, MouseDownEvent), (PreviewMouseUpEvent, MouseUpEvent) })
        {
            // as WPF does it: what is handled on the way down does not come back up
            var first1 = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = pre };
            under.RaiseEvent(first1);
            pasted |= !first1.Handled;
            if (!first1.Handled) under.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = then });
        }
        _played = null;
        p.Is("Klick daneben schließt nur", !pasted && _menu == null && _open && ClipStore.LastPut == null);
        ShowMenu(link, new Point(100, 100)); Do("Link öffnen");
        p.Is("Link: " + opened.LastOrDefault(), opened.Count == 1 && opened[0] == "https://example.com/blink-island/releases" && !_open);
        Again();
        ShowMenu(Of(ClipKind.Address), new Point(100, 100)); Do("In Google Maps zeigen");
        p.Is("Adresse: " + opened[^1], opened[^1] == "https://www.google.com/maps/search/?api=1&query=Alexanderplatz%201%2C%2010178%20Berlin");
        Again();
        _sel = _flat.IndexOf(file); Mark(); MoreKey(System.Windows.Input.Key.O, Ctrl, false);
        p.Is("Datei: " + opened[^1], opened[^1] == "explorer.exe /select,\"C:\\Windows\\win.ini\"");
        Again();
        var color = Of(ClipKind.Color);
        ShowMenu(color, new Point(100, 100)); Do("Als RGB kopieren");
        p.Is("Farbe als " + Put1(), Put1() == "rgb(10, 132, 255)" && _store.Entries.Count(e => e.Kind == ClipKind.Color) == 2);
        Again();
        _sel = _flat.IndexOf(color); Mark(); p.Wait(400);
        p.Snap("k-farbe");
        p.Is("nur Webadressen werden geöffnet", WebOf("javascript:alert(1)") == null && WebOf("file:///C:/Windows") == null && WebOf("C:\\Windows\\notepad.exe") == null && WebOf("ms-settings://x") == null && WebOf("www.blink.de/a") == "https://www.blink.de/a");
        string Css(string s) => CssColor.Parse(s) is { } x ? CssColor.Hex(x) + " " + CssColor.Rgb(x) : "nichts";
        foreach (var (s, want) in new[] { ("#fff", "#FFFFFF rgb(255, 255, 255)"), ("#0A84FF80", "#0A84FF80 rgba(10, 132, 255, 0.5)"), ("rgb(10, 132, 255)", "#0A84FF rgb(10, 132, 255)"), ("rgba(10,132,255,.5)", "#0A84FF80 rgba(10, 132, 255, 0.5)"), ("hsl(210, 100%, 50%)", "#0080FF rgb(0, 128, 255)"), ("rgb(100% 0% 0%)", "#FF0000 rgb(255, 0, 0)"), ("#12", "nichts") })
            p.Is($"{s} = {Css(s)}", Css(s) == want);
        Wide1();

        // ---- Text ändern
        var pinned = _flat.First(e => e.Pinned);
        int at = _store.Entries.ToList().IndexOf(pinned), all = _store.Entries.Count;
        _sel = _flat.IndexOf(pinned); Mark(); p.Wait(300);
        var below = _flat[_flat.IndexOf(pinned) + 1];
        double high = Row(pinned).ActualHeight, next0 = Row(below).TranslatePoint(default, _rows).Y;
        MoreKey(System.Windows.Input.Key.F2, None, false);
        p.Film("e-film", _panel, 30, 90, 160, 360);
        p.Is("Text ändern ist offen", _edit?.Text == pinned.Text && _editRow == Row(pinned));
        p.Until(() => double.IsNaN(Row(pinned).Height));
        double more = Row(pinned).ActualHeight - high;
        p.Is($"die Zeile ist gewachsen ({high:0} → {Row(pinned).ActualHeight:0}), die nächste rückt genauso weit", more > 40 && Math.Abs(Row(below).TranslatePoint(default, _rows).Y - next0 - more) < .5);
        p.Is("das Grau reicht bis ans Ende", p.Until(() => Math.Abs(_pill.ActualHeight - Row(pinned).ActualHeight) < .5));
        p.Is("alle Knöpfe passen hinein", ((Panel)((Panel)((Panel)_editCard!.Child).Children[1]).Children[^1]).Children.OfType<Border>().All(b => b.ActualWidth > 40 && b.TranslatePoint(default, Row(pinned)).X >= 4 && b.TranslatePoint(new Point(b.ActualWidth, 0), Row(pinned)).X <= Row(pinned).ActualWidth - 4));
        p.Snap("e-aendern");
        // a click into the field must not paste the row
        ClipStore.LastPut = null;
        p.Click(_edit!);
        p.Is("Klick ins Feld bleibt im Feld", _open && _edit != null && ClipStore.LastPut == null);
        int rows = _flat.Count;
        var meanwhile = new ClipEntry { Kind = ClipKind.Text, Text = "währenddessen kopiert" };
        _store.AddForPreview(meanwhile); p.Wait(30);
        p.Is("währenddessen Kopiertes wartet", _flat.Count == rows && _edit != null);
        EndEdit();
        p.Film("e-zu", _panel, 30, 120, 340);
        p.Is("und kommt danach", p.Until(Rest, 2000) && _flat.Count == rows + 1 && Math.Abs(Row(pinned).ActualHeight - high) < .5);
        _store.Remove(meanwhile); _store.Forget(); p.Until(Rest, 2000); p.Wait(400);
        MoreKey(System.Windows.Input.Key.F2, None, false); p.Wait(400);
        _edit!.Text = "Alexanderplatz 2, 10178 Berlin";
        double y = VisualTreeHelper.GetOffset(Row(pinned)).Y;
        var changed = SaveEdit()!;
        p.Is("geändert, am selben Platz, noch angeheftet, gewählt", _store.Entries.Count == all && _store.Entries[at] == changed && changed.Pinned && changed.Kind == ClipKind.Address && _flat[_sel] == changed && VisualTreeHelper.GetOffset(Row(changed)).Y == y);
        p.Is("ohne dass etwas fliegt", _ghosts.Children.Count == 0 && Mover.Y(Row(changed)) == 0 && changed.InsteadOf == null && _editRow == null);
        p.Film("e-gespeichert", _panel, 30, 120, 260, 400);
        p.Is("die Zeile ist wieder so hoch wie vorher", p.Until(Rest, 2000) && Math.Abs(Row(changed).ActualHeight - high) < .5);
        StartEdit(changed); _edit!.Text = "   "; SaveEdit();
        p.Is("leer ändert nichts", _store.Entries[at] == changed);
        StartEdit(changed); EndEdit(); p.Is("Abbrechen", _store.Entries[at] == changed && _edit == null && p.Until(() => Math.Abs(Row(changed).ActualHeight - high) < .5 && double.IsNaN(Row(changed).Height)));
        StartEdit(changed); _edit!.Text = "Neuer Text"; PasteEdit();
        p.Is("ändern und einfügen", !_open && Put1() == "Neuer Text");
        Again();

        // ---- pulling an entry out
        DataObject? got = null;
        double paled = 1;
        int drags = 0;
        var drop = DragDropEffects.None;
        var realDrag = Drag;
        Drag = (from, d) => { drags++; got = d; p.Wait(260); paled = ((UIElement)from).Opacity; return drop; };
        void PullOff(ClipEntry e) => PullOut(e, (FrameworkElement)_views[e], new Point(150, 20));
        var txt = _flat.First(e => e.Kind == ClipKind.Text);
        int sel0 = _sel;
        PullOff(txt);
        p.Is($"herausgezogen: {got?.GetData(DataFormats.UnicodeText)}, Zeile blass ({paled:0.00})", (string?)got?.GetData(DataFormats.UnicodeText) == txt.Text && Math.Abs(paled - Pale) < .01);
        p.Is("nicht abgelegt: alles wie vorher", _open && !_out && p.Until(Rest, 1500) && _store.Entries.Contains(txt));
        PullOff(_flat[0]);
        p.Is("ein Bild: Bild und PNG", got!.GetDataPresent(DataFormats.Bitmap) && got.GetDataPresent("PNG"));
        PullOff(file);
        p.Is("eine Datei", got.GetFileDropList() is { Count: 1 } l && l[0] == @"C:\Windows\win.ini");
        var mates = _flat.Where(e => e.Kind is ClipKind.Text or ClipKind.Link).Take(3).ToList();
        foreach (var e in mates) ToggleMark(e);
        PullOff(mates[1]);
        p.Is("ausgewählte kommen zusammen mit", (string?)got.GetData(DataFormats.UnicodeText) == string.Join(Environment.NewLine, mates.Select(e => e.Text)));
        ToggleMark(_flat[0]);
        PullOff(mates[1]);
        p.Is("mit einem Bild dabei: nur dieser", (string?)got.GetData(DataFormats.UnicodeText) == mates[1].Text);
        UnmarkAll(); p.Wait(300);
        // through the real events: pressed and moved far enough, and no paste afterwards
        var pulled = Row(mates[0]);
        pulled.BringIntoView(); p.Wait(60);
        drags = 0; ClipStore.LastPut = null;
        pulled.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = MouseLeftButtonDownEvent });
        pulled.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = MouseMoveEvent });
        p.Is("gedrückt, aber nicht bewegt: nichts", drags == 0);
        foreach (var (e, name) in new[] { (txt, "o-zettel"), (_flat[0], "o-zettel-bild") })
        {
            var v = (FrameworkElement)_views[e];
            var slip = MakeSlip(e, 3, v, new Point(120, 25));
            var held = (Canvas)slip.Content;
            slip.Content = null;
            held.Background = Brushes.DimGray;
            _over.Children.Add(held); (held.Width, held.Height) = (460, 160); _root.UpdateLayout();
            slip.Shrink();
            p.Film(name, held, 20, 80, 140, 300);
            p.Is($"der Zettel ist klein ({slip.Held.ActualWidth:0}×{slip.Held.ActualHeight:0})", slip.Held.ActualWidth <= 196 && slip.Held.ActualHeight <= 62);
            _over.Children.Remove(held);
        }
        drop = DragDropEffects.Copy;
        PullOff(txt);
        p.Is("abgelegt: das Fenster geht, nichts in der Zwischenablage", !_open && ClipStore.LastPut == null);
        Again();
        Drag = realDrag;

        // ---- Kompakt and Breit
        bool first2 = _wide;
        foreach (bool wide in new[] { !first2, first2 })
        {
            var seen = new List<(double W, double H)>();
            void LookW(object? s, EventArgs e) => seen.Add((_panel.ActualWidth, _panel.ActualHeight));
            double w0 = _panel.ActualWidth, h0 = _panel.ActualHeight, win = _root.ActualHeight;
            CompositionTarget.Rendering += LookW;
            MoreKey(System.Windows.Input.Key.B, Ctrl, false);
            p.Film(wide ? "w-breit" : "w-kompakt", _root, 40, 130, 220, 330, 450, 700);
            p.Until(() => !_viewBusy, 2000); p.Wait(400);
            CompositionTarget.Rendering -= LookW;
            double w1 = _panel.ActualWidth, h1 = _panel.ActualHeight;
            bool Smooth(Func<(double W, double H), double> v, double a, double b) => seen.Zip(seen.Skip(1)).All(z => (v(z.Second) - v(z.First)) * Math.Sign(b - a) >= -.6);
            p.Is($"{(wide ? "Breit" : "Kompakt")}: {w0:0}×{h0:0} → {w1:0}×{h1:0} in {seen.Select(x => Math.Round(x.W)).Distinct().Count()} Schritten", _wide == wide && w1 == (wide ? 780 : 430) && seen.Select(x => Math.Round(x.W)).Distinct().Count() > 5 && Smooth(x => x.W, w0, w1));
            p.Is("Höhe ohne Zucken", Smooth(x => x.H, h0, h1) && _root.ActualHeight >= win - .5);
            p.Is("danach steht alles", Rest() && _left.IsVisible && _leftBox.Opacity == 1 && _body.Children.Count == 2 && double.IsNaN(_preview.Width) && (!wide || _preview.Child is Grid g && g.Children.OfType<FrameworkElement>().All(x => x.Opacity == 1 && x.RenderTransform is TranslateTransform { Y: 0 })) && _body.Height.Equals(wide ? WideTall : double.NaN));
        }
        // changed in the settings: the list comes back first, then it takes its new look
        ShowSettings(true); p.Until(() => !_faceRests, 2000);
        _set.ListWide = !first2;
        ShowSettings(false); p.Wait(100);
        p.Is("aus den Einstellungen zurück, noch wie vorher", _wide == first2);
        p.Is("und danach die neue Ansicht", p.Until(() => !_faceRests && _wide != first2 && !_viewBusy, 2500));
        MoreKey(System.Windows.Input.Key.B, Ctrl, false); p.Wait(60); ShowSettings(true); p.Wait(500); ShowSettings(false); p.Until(() => !_faceRests && !_viewBusy, 2500);
        p.Is("mittendrin in die Einstellungen: am Ende steht es", _wide == first2 && _panel.ActualWidth == (first2 ? 780 : 430) && p.Until(Rest, 2000) && _anim.Opacity == 1);
        // no room on the right: the window would have to move, so it fades instead
        (_work, _anchor) = (new Native.RECT(0, 0, 1920, 1040), new Native.RECT(1500, 300, 1501, 318));
        _s = 1;
        p.Is("am rechten Rand wird ausgeblendet", Spot(true) != Spot(false));
        double dim = 1;
        void Dim(object? s, EventArgs e) => dim = Math.Min(dim, _anim.Opacity);
        CompositionTarget.Rendering += Dim;
        MoreKey(System.Windows.Input.Key.B, Ctrl, false); p.Wait(500);
        MoreKey(System.Windows.Input.Key.B, Ctrl, false); p.Wait(500);
        CompositionTarget.Rendering -= Dim;
        p.Is($"hin und zurück ({dim:0.00})", dim < .3 && _wide == first2 && _anim.Opacity == 1 && !_viewBusy && _panel.ActualWidth == (first2 ? 780 : 430));
        MoreKey(System.Windows.Input.Key.B, Ctrl, false); p.Wait(60); ShowSettings(true); p.Wait(600);
        p.Is("ausgeblendet in die Einstellungen: es bleibt sichtbar", _anim.Opacity == 1);
        ShowSettings(false); p.Until(() => !_faceRests, 2000); p.Wait(700);
        if (_wide != first2) { MoreKey(System.Windows.Input.Key.B, Ctrl, false); p.Wait(700); }
        p.Is("und zurück", _wide == first2 && _anim.Opacity == 1 && p.Until(Rest, 2000));
        _work = _anchor = default;

        // ---- the search reads pictures
        var board = new Border { Width = 420, Height = 120, Background = Brushes.White, Child = new TextBlock { Text = "Rechnung Nummer 4711", FontSize = 28, Foreground = Brushes.Black, Margin = new Thickness(20) } };
        board.Measure(new Size(420, 120)); board.Arrange(new Rect(0, 0, 420, 120));
        var rt = new RenderTargetBitmap(420, 120, 96, 96, PixelFormats.Pbgra32); rt.Render(board); rt.Freeze();
        var shot = _store.AddShot(rt);
        p.Is("Bild im Hintergrund gelesen: " + shot.Found, p.Until(() => shot.Found != null, 8000) && shot.Found!.Contains("Rechnung"));
        _search.Text = "rechnung"; p.Wait(60);
        p.Is("Suche findet das Bild", _flat.Count == 1 && _flat[0] == shot);
        p.Until(Rest, 2500); p.Snap("s-bildtext");
        _search.Text = ""; p.Until(Rest, 2500);

        // ---- kept pins
        string path = Path.Combine(folder, "angeheftet.dat");
        File.Delete(path);
        var set = new Settings { KeepPins = true };
        using (var a = new ClipStore(set, new PinFile(path)))
        {
            var keep = new ClipEntry { Kind = ClipKind.Text, Text = "Grüße aus Köln", App = "Mail", Html = "<i>x</i>" };
            a.AddForPreview(keep); a.Pin(keep);
            var pass = new ClipEntry { Kind = ClipKind.Text, Text = "Geheim123!", Secret = true, Pinned = true };
            a.AddForPreview(pass);
            a.AddForPreview(new ClipEntry { Kind = ClipKind.Text, Text = "nicht angeheftet" });
        }
        byte[] raw = File.ReadAllBytes(path);
        p.Is("Datei ist verschlüsselt", !System.Text.Encoding.UTF8.GetString(raw).Contains("Köln"));
        using (var b = new ClipStore(set, new PinFile(path)))
        {
            p.Is("nach dem Neustart nur das Angeheftete, ohne Passwort", b.Entries.Count == 1 && b.Entries[0] is { Text: "Grüße aus Köln", Pinned: true, App: "Mail", Html: "<i>x</i>" });
            b.Pin(b.Entries[0]); p.Wait(600);
        }
        using (var b = new ClipStore(set, new PinFile(path))) p.Is("gelöst: nicht mehr darin", b.Entries.Count == 0);
        using (var b = new ClipStore(set, new PinFile(path))) { set.KeepPins = false; set.Touch(); p.Is("Schalter aus löscht die Datei", !File.Exists(path)); }
        using (var b = new ClipStore(new Settings(), new PinFile(path))) { var e = new ClipEntry { Kind = ClipKind.Text, Text = "x" }; b.AddForPreview(e); b.Pin(e); p.Wait(600); }
        p.Is("von Haus aus wird nichts geschrieben", !File.Exists(path));
        set.KeepPins = true;
        File.WriteAllText(path, "kaputt");
        using (var b = new ClipStore(set, new PinFile(path))) p.Is("kaputte Datei: zur Seite gelegt", b.Entries.Count == 0 && File.Exists(path + ".unlesbar"));

        Letters(p);
        _open = false;

        void Wide1()
        {
            if (!_wide) return;
            p.Is("breit: alle Knöpfe passen nebeneinander", _acts.All(b => b.ActualWidth > 20 && b.TranslatePoint(default, _panel).X >= 330 && b.TranslatePoint(new Point(b.ActualWidth, 0), _panel).X <= Pw) && _acts[^2].TranslatePoint(new Point(_acts[^2].ActualWidth, 0), _panel).X <= _acts[^1].TranslatePoint(default, _panel).X);
        }
    }

    /// <summary>where the letters are found in a picture, against where they really are; and marking them</summary>
    private static void Letters(KnobProbe p)
    {
        foreach (var (font, size) in new[] { ("Segoe UI", 13.0), ("Segoe UI", 24.0), ("Consolas", 14.0), ("Times New Roman", 18.0), ("Arial", 12.0) })
        {
            const string text = "Willkommen im Textmodus Passwort geheim";
            var tb = new TextBlock { Text = text, FontFamily = new FontFamily(font), FontSize = size, Foreground = Brushes.Black, Margin = new Thickness(20) };
            var host = new Border { Background = Brushes.White, Child = tb, Width = 620, Height = 80 };
            host.Measure(new Size(620, 80)); host.Arrange(new Rect(0, 0, 620, 80)); host.UpdateLayout();
            var rt = new RenderTargetBitmap(620, 80, 96, 96, PixelFormats.Pbgra32); rt.Render(host); rt.Freeze();
            var task = ShotText.Read(rt);
            p.Until(() => task.IsCompleted, 8000);
            double worst = 0, sum = 0; int n = 0;
            string at = "";
            foreach (var w in task.Result.Lines.SelectMany(l => l.Words))
            {
                int i = text.IndexOf(w.Text, StringComparison.Ordinal);
                if (i < 0) continue;
                for (int k = 1; k < w.Text.Length; k++)
                {
                    double real = tb.ContentStart.GetPositionAtOffset(i + k + 1)!.GetCharacterRect(LogicalDirection.Forward).X + 20, off = Math.Abs(w.Cuts[k] - real) / size;
                    if (off > worst) (worst, at) = (off, w.Text.Insert(k, "|"));
                    sum += off; n++;
                }
            }
            p.Is($"{font} {size}: {n} Grenzen, im Mittel {sum / Math.Max(1, n) * size:0.0} px daneben, höchstens {worst * size:0.0} px ({at})", n > 20 && sum / n < .09 && worst < .4);
        }

        var t = new LiveText();
        double[] Even(double x, int n) => [.. Enumerable.Range(0, n + 1).Select(i => x + i * 10.0)];
        t.Load([("Hallo", 0, new Rect(0, 0, 50, 20), Even(0, 5)), ("Welt", 0, new Rect(60, 0, 40, 20), Even(60, 4)), ("Zeile", 1, new Rect(0, 30, 50, 20), Even(0, 5))]);
        void Pull(double x, double y, double x2, double y2, int clicks = 1) { t.Down(new Point(x, y), clicks, false, 1); t.Drag(new Point(x2, y2)); t.Up(); }
        void Says(string what, string want) => p.Is($"{what}: „{(t.Any ? t.Text.ReplaceLineEndings("/") : "nichts")}“", (t.Any ? t.Text.ReplaceLineEndings("/") : "nichts") == want);
        Pull(11, 10, 39, 10); Says("drei Buchstaben", "all");
        Pull(39, 10, 11, 10); Says("rückwärts", "all");
        Pull(31, 10, 79, 10); Says("über die Lücke", "lo We");
        Pull(71, 10, 19, 40); Says("über zwei Zeilen", "elt/Ze");
        Pull(22, 10, 22, 10); Says("nur geklickt", "nichts");
        Pull(22, 10, 22, 10, 2); Says("Doppelklick", "Hallo");
        Pull(72, 10, 22, 10, 2); Says("Doppelklick und ziehen", "Hallo Welt");
        Pull(22, 10, 22, 10, 3); Says("dreifach", "Hallo Welt");
        Pull(22, 10, 22, 40, 3); Says("dreifach und ziehen", "Hallo Welt/Zeile");
        Pull(11, 10, 29, 10); t.Down(new Point(81, 10), 1, true, 1); t.Up(); Says("Umschalt + Klick", "allo We");
        t.Key(System.Windows.Input.Key.Left, ModifierKeys.Shift); Says("Umschalt + links", "allo W");
        t.Key(System.Windows.Input.Key.Left, ModifierKeys.Shift | ModifierKeys.Control); Says("Strg + Umschalt + links", "allo ");
        t.Key(System.Windows.Input.Key.End, ModifierKeys.Shift); Says("Umschalt + Ende", "allo Welt");
        t.Key(System.Windows.Input.Key.Right, ModifierKeys.Shift); t.Key(System.Windows.Input.Key.Right, ModifierKeys.Shift); Says("in die nächste Zeile", "allo Welt/Z");
        t.All(); Says("Strg + A", "Hallo Welt/Zeile");
        t.Mark(1, 4); var box = t.Boxes(t.Lo, t.Hi, 3, 2).ToList();
        p.Is("der Kasten endet genau an den Buchstaben", box.Count == 1 && box[0] == new Rect(10, -2, 30, 24));
        t.Down(new Point(300, 200), 1, false, 1); p.Is("ins Leere: nichts markiert", !t.Any && !t.Dragging);
        p.Is("ohne Markierung: alles", t.Text.ReplaceLineEndings("/") == "Hallo Welt/Zeile");
    }
}
#endif
