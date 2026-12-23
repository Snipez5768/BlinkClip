using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// New versions in the window (Updates): a blue dot on the gear, and in the settings a group that looks, tells, loads
/// and starts anew. While it looks, the eyes top left look around too.
/// </summary>
internal sealed partial class ClipWindow
{
    private readonly Updates _updates;
    private readonly Border _gearDot = new()
    {
        Width = 11, Height = 11, CornerRadius = new CornerRadius(5.5), Background = Blue, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1.5), IsHitTestVisible = false, Visibility = Visibility.Collapsed,
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 1, 0), RenderTransform = new ScaleTransform(), RenderTransformOrigin = new Point(.5, .5),
    };
    private Action? _paintUpdate;
    private int _lookGen;

    private void SetUpUpdates()
    {
        _updates.Changed += () => { PaintGear(); _paintUpdate?.Invoke(); LookAround(); };
        PaintGear();
    }

    private void PaintGear()
    {
        bool on = _updates.Waiting, was = _gearDot.Visibility == Visibility.Visible;
        _gearDot.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on && !was) DotPops();
        Parts.Tip(_gear, Loc("Settings", "Einstellungen"), null, on ? Loc($"Version {_updates.Version} is available", $"Version {_updates.Version} ist verfügbar") : null);
    }

    private void DotPops()
    {
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
            Glide.Along(_gearDot.RenderTransform, p, 1.5, Glide.Soft, (0, 0), (.25, 1.35), (.4, 1), (.6, 1.3), (.78, 1), (1, 1));
    }

    private void LookAround()
    {
        int gen = ++_lookGen;
        if (_updates.State != UpdateState.Checking) { _eyes.Aim = null; if (_updates.State is UpdateState.Found or UpdateState.Current && _open && _onSettings) _eyes.Glad(); return; }
        if (!_open || !_onSettings) return;
        void To(double x)
        {
            if (gen != _lookGen) return;
            _eyes.Aim = new Point(x, .15);
            Later(.42, () => To(-x));
        }
        To(1);
    }

    /// <summary>the group „Updates“ of the settings</summary>
    private Border UpdateCard()
    {
        var host = new Grid { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        var row = Parts.Row("BlinkClip " + Updates.Mine, " ", host, out var title);
        var sub = (TextBlock)((StackPanel)title.Parent).Children[1];
        var card = Parts.Card(row, Parts.Row(Loc("Look for updates by itself", "Von selbst nach Updates suchen"), Loc("asks GitHub once a day, installs nothing on its own", "fragt einmal am Tag bei GitHub nach, installiert nichts von allein"),
            Parts.Switch(_set.AutoUpdate, on => { _set.AutoUpdate = on; _set.Save(); }), out _));
        UpdateState? was = null;
        Ellipse? ring = null;
        TextBlock? percent = null;

        void Put(FrameworkElement el, bool pop)
        {
            host.Children.Clear();
            host.Children.Add(el);
            if (!pop) return;
            Glide.Run(host, OpacityProperty, 0, 1, .18, Glide.Soft);
            var s = new ScaleTransform();
            host.RenderTransformOrigin = new Point(1, .5);
            host.RenderTransform = s;
            foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Glide.Run(s, p, .7, 1, .4, Glide.Feel);
        }
        Border Ask(string word) => Parts.Mini(Icons.Again, word, () => _ = _updates.Check(asked: true));
        void Paint()
        {
            var now = _updates.State;
            bool fresh = now != was, first = was == null;
            was = now;
            if (!_updates.Possible) { sub.Text = Loc("Updates work in the installed version only", "Updates gehen nur in der installierten Fassung"); return; }
            if (now == UpdateState.Loading && !fresh) { Turn(); return; }
            if (!fresh) return;
            sub.Foreground = Gray;
            switch (now)
            {
                case UpdateState.Checking:
                    sub.Text = Loc("Looking for a new version …", "Sucht nach einer neuen Fassung …");
                    var spin = Icons.Make(Icons.Again, 18, Blue, 2.2);
                    spin.Margin = new Thickness(0, 0, 6, 0);
                    spin.RenderTransformOrigin = new Point(.5, .5);
                    spin.RenderTransform = new RotateTransform();
                    spin.RenderTransform.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, S(1)) { RepeatBehavior = RepeatBehavior.Forever });
                    Put(spin, !first);
                    break;
                case UpdateState.Found:
                    sub.Text = Loc($"Version {_updates.Version} is available. Updating restarts BlinkClip and clears the history.", $"Version {_updates.Version} ist verfügbar. Das Update startet BlinkClip neu und leert den Verlauf.");
                    sub.Foreground = B("#64B5FF");
                    Put(Parts.Pill(Icons.Download, Loc("Update", "Aktualisieren"), () => _ = _updates.Install()), !first);
                    if (!first) Flash();
                    break;
                case UpdateState.Loading:
                    var box = new Grid { Width = 40, Height = 40 };
                    box.Children.Add(new Ellipse { Width = 36, Height = 36, Stroke = Chosen, StrokeThickness = 3 });
                    box.Children.Add(ring = new Ellipse { Width = 36, Height = 36, Stroke = Blue, StrokeThickness = 3, StrokeDashCap = PenLineCap.Round, StrokeDashArray = [Around, 100], StrokeDashOffset = Around, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(-90) });
                    box.Children.Add(percent = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                    sub.Text = Loc($"Loading version {_updates.Version} …", $"Lädt Version {_updates.Version} …");
                    Put(box, !first);
                    Turn();
                    break;
                case UpdateState.Restarting:
                    sub.Text = Loc("Restarting …", "Startet neu …");
                    sub.Foreground = Parts.Green;
                    Put(new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = Parts.Green, Child = Icons.Make(Icons.Check, 17, Brushes.Black, 2.8) }, !first);
                    break;
                case UpdateState.Failed:
                    sub.Text = _updates.Version == null ? Loc("GitHub did not answer. Are you online?", "GitHub hat nicht geantwortet. Bist du online?") : Loc("Loading did not work, nothing was changed", "Das Laden ging nicht, es wurde nichts geändert");
                    sub.Foreground = Parts.Red;
                    Put(_updates.Version == null ? Ask(Loc("Try again", "Nochmal")) : Parts.Mini(Icons.Again, Loc("Try again", "Nochmal"), () => _ = _updates.Install()), !first);
                    break;
                default:
                    var ask = Ask(Loc("Check for updates", "Nach Updates suchen"));
                    sub.Text = now == UpdateState.Current ? Loc("You have the latest version", "Du hast die neueste Fassung") : Loc("New versions come from GitHub", "Neue Fassungen kommen von GitHub");
                    Put(ask, !first);
                    if (now == UpdateState.Current && !first) Knob.Of(ask)!.Done(Loc("Up to date", "Aktuell"), 2.4);
                    break;
            }
        }
        void Turn()
        {
            if (ring == null || percent == null) return;
            percent.Text = _updates.Percent.ToString();
            Glide.Run(ring, Shape.StrokeDashOffsetProperty, ring.StrokeDashOffset, Around * (1 - _updates.Percent / 100.0), .25, Glide.Calm);
        }
        // a blue breath over the card: here is something new
        void Flash()
        {
            var b = new SolidColorBrush(Surface.Color);
            card.Background = b;
            var k = new ColorAnimationUsingKeyFrames { Duration = S(1.3), FillBehavior = FillBehavior.Stop };
            k.KeyFrames.Add(new LinearColorKeyFrame(C("#12355C"), KeyTime.FromPercent(.25)));
            k.KeyFrames.Add(new LinearColorKeyFrame(Surface.Color, KeyTime.FromPercent(1)));
            b.BeginAnimation(SolidColorBrush.ColorProperty, k);
        }
        Paint();
        _paintUpdate = Paint;       // a new page takes over from the old one
        return card;
    }

    /// <summary>the way round the ring, counted in its thickness</summary>
    private const double Around = Math.PI * 33 / 3;

#if DEBUG
    internal void UpdateTest(Shot.KnobProbe p, MadeUpFeed feed)
    {
        _open = _opening = true;
        ApplyMode();
        Content = null;
        using var src = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("BlinkClip-Test") { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = _root };
        _hwnd = src.Handle;
        _anim.Opacity = 1;
        _scale.ScaleX = _scale.ScaleY = 1;
        System.Windows.Documents.TextElement.SetForeground(_root, White);
        System.Windows.Documents.TextElement.SetFontFamily(_root, FontFamily);
        p.Root(_root, Pw + 2 * M + CW, 700);
        Paint();
        PaintBottom();
        static IEnumerable<DependencyObject> All(DependencyObject o) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(o)).Select(i => VisualTreeHelper.GetChild(o, i)).SelectMany(c => All(c).Prepend(c));
        bool Says(string s) => All(_root).OfType<TextBlock>().Any(t => t.IsVisible && t.Text.Contains(s));
        Border Button(string s) => All(_root).OfType<Border>().First(b => b.IsVisible && Knob.Of(b) != null && All(b).OfType<TextBlock>().Any(t => t.Text == s));
        bool Look(bool asked) { var t = _updates.Check(asked); return p.Until(() => t.IsCompleted, 4000); }

        int news = 0;
        _updates.News += () => news++;
        p.Is("am Anfang kein Punkt am Zahnrad", _gearDot.Visibility != Visibility.Visible);
        feed.Newer = null;
        ShowSettings(true, instant: true);
        p.Wait(150);
        p.Snap("update-1-ruhe");
        p.Click(Button(Loc("Check for updates", "Nach Updates suchen")));
        p.Is("sucht, die Augen schauen sich um", p.Until(() => _updates.State == UpdateState.Checking) && _eyes.Aim != null && Says(Loc("Looking for", "Sucht nach")));
        p.Wait(300); p.Snap("update-2-sucht");
        p.Is("schon aktuell", p.Until(() => _updates.State == UpdateState.Current, 3000) && Says(Loc("latest version", "neueste Fassung")) && _eyes.Aim == null);
        p.Wait(300); p.Snap("update-3-aktuell");
        p.Is("der Knopf fragt danach wieder", p.Until(() => Says(Loc("Check for updates", "Nach Updates suchen")), 4000));

        feed.Broken = true;
        Look(true);
        p.Is("ohne Netz: sagt es", _updates.State == UpdateState.Failed && Says(Loc("did not answer", "nicht geantwortet")) && _gearDot.Visibility != Visibility.Visible);
        p.Wait(400); p.Snap("update-4-offline");
        Look(false);
        p.Is("von selbst gesucht und kein Netz: still", _updates.State == UpdateState.Idle && news == 0);

        (feed.Broken, feed.Newer) = (false, "1.2.0");
        Look(true);
        p.Is("gefunden: Punkt am Zahnrad, Knopf da", _gearDot.Visibility == Visibility.Visible && Says("1.2.0") && Button(Loc("Update", "Aktualisieren")).IsVisible);
        p.Is("selbst gefragt: keine Insel", news == 0);
        p.Wait(150); p.Snap("update-5-gefunden");
        ShowSettings(false, instant: true);
        p.Wait(1600); p.Snap("update-6-punkt");
        ShowSettings(true, instant: true);
        p.Wait(200);
        p.Is("steht jetzt ganz oben", All(_setPage!).OfType<TextBlock>().First(t => t.Tag is Parts.GroupTag).Text == "UPDATES");
        feed.StepMs = 70;
        p.Click(Button(Loc("Update", "Aktualisieren")));
        p.Is("lädt", p.Until(() => _updates.Percent >= 50, 4000) && _updates.State == UpdateState.Loading);
        p.Is("der Ring kommt mit", p.Until(() => All(_setPage!).OfType<Ellipse>().Any(e => e.StrokeDashOffset is > 0 and < Around * .6), 600));
        p.Snap("update-7-laedt");
        p.Is("startet neu", p.Until(() => _updates.State == UpdateState.Restarting, 4000) && Says(Loc("Restarting", "Startet neu")));
        p.Wait(400); p.Snap("update-8-neustart");
        p.Is("liegt bereit", p.Until(() => feed.Swapped, 4000));
    }

    /// <summary>found by itself: the island once for each version, never again for the same one, never when switched off</summary>
    internal static void QuietTest(Shot.KnobProbe p)
    {
        var set = new Settings();
        set.UpdateSeen = "1.2.0";
        var feed = new MadeUpFeed();
        var up = new Updates(set, feed);
        int news = 0;
        up.News += () => news++;
        var t = up.Check(asked: false);
        p.Is("dieselbe Fassung meldet sich nicht zweimal, der Punkt bleibt", p.Until(() => t.IsCompleted) && news == 0 && up.Waiting);
        feed.Newer = "1.3.0";
        up = new Updates(set, feed);
        up.News += () => news++;
        t = up.Check(asked: false);
        p.Is("eine neuere meldet sich einmal", p.Until(() => t.IsCompleted) && news == 1 && set.UpdateSeen == "1.3.0");
        up = new Updates(set, feed);
        up.News += () => news++;
        t = up.Check(asked: false);
        p.Is("und nach dem nächsten Start nicht noch einmal", p.Until(() => t.IsCompleted) && news == 1);
        var off = new MadeUpFeed { Installs = false };
        var none = new Updates(new Settings(), off);
        t = none.Check(asked: true);
        p.Is("nicht installiert: sucht gar nicht", t.IsCompleted && none.State == UpdateState.Idle && !none.Possible);
    }
#endif
}
