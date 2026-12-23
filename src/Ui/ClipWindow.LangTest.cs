#if DEBUG
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>only for testing (--knob-test folder sprache): the language changes while the window is open</summary>
internal sealed partial class ClipWindow
{
    internal void LangTest(Shot.KnobProbe p)
    {
        // like the switch in the settings, but without writing the settings of this PC
        void Speak(string lang) { _set.Language = lang; Lang.From(_set); _set.Touch(); p.Wait(120); }
        static IEnumerable<DependencyObject> All(DependencyObject o) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(o)).Select(i => VisualTreeHelper.GetChild(o, i)).SelectMany(c => All(c).Prepend(c));
        string Words() => string.Join(" | ", All(_root).OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text).Where(t => t.Length > 0));

        _set.Language = Lang.En; Lang.From(_set); _set.Touch();     // nothing hangs in the probe yet
        _open = _opening = true;
        ApplyMode();
        Content = null;
        using var src = new HwndSource(new HwndSourceParameters("BlinkClip-Test") { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = _root };
        _hwnd = src.Handle;
        _anim.Opacity = 1;
        _scale.ScaleX = _scale.ScaleY = 1;
        System.Windows.Documents.TextElement.SetForeground(_root, White);
        System.Windows.Documents.TextElement.SetFontFamily(_root, FontFamily);
        p.Root(_root, Pw + 2 * M + CW, 700);
        Paint();
        PaintBottom();
        p.Wait(200);

        string en = Words();
        p.Is("Liste englisch: " + en, en.Contains("Type to search") && en.Contains("IMAGES") && en.Contains("paste") && !en.Contains("Bild") && !en.Contains("Tippen"));
        p.Snap("sprache-liste-en");
        Speak(Lang.De);
        string de = Words();
        p.Is("Liste deutsch, ohne neu zu öffnen: " + de, de.Contains("Tippen zum Suchen") && de.Contains("BILDER") && de.Contains("einfügen") && de.Contains("HEUTE") && !de.Contains("TODAY") && !de.Contains("Type to"));
        Speak(Lang.En);
        p.Is("und wieder genau wie vorher", Words() == en);

        ShowSettings(true, instant: true);
        p.Wait(200);
        int pages = _pages.Children.Count;
        string sen = Words();
        p.Is("Einstellungen englisch: " + sen, sen.Contains("Settings") && sen.Contains("GENERAL") && sen.Contains("Language · Sprache") && !sen.Contains("Einstellungen"));
        p.Snap("sprache-einstellungen-en");
        Speak(Lang.De);
        string sde = Words();
        p.Is("Einstellungen deutsch, Seite bleibt offen: " + sde, _onSettings && sde.Contains("Einstellungen") && sde.Contains("ALLGEMEIN") && !sde.Contains("Settings"));
        p.Is("keine zweite Seite", _pages.Children.Count == pages);
        p.Snap("sprache-einstellungen-de");
        Speak(Lang.En);
        p.Is("Einstellungen wieder genau wie vorher", Words() == sen);
        Speak(Lang.De);
        ShowSettings(false, instant: true);
        p.Wait(200);
        string back = Words();
        p.Is("zurück in der Liste, alles deutsch: " + back, !_onSettings && back.Contains("Tippen zum Suchen") && back.Contains("HEUTE") && back.Contains("ANGEHEFTET") && back.Contains("5 Min.") && !back.Contains("TODAY") && !back.Contains(" min"));
    }
}
#endif
