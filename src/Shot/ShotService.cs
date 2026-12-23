using System.Windows;
using System.Windows.Media.Imaging;

namespace BlinkClip.Shot;

/// <summary>
/// Strg + Alt + S: freezes all monitors, shows the overlays, cuts out what was chosen, puts it into the clipboard
/// history and onto the clipboard (only in memory, never as a file) and lets it fly into the corner card.
/// Strg + Alt + R takes the last region once more, at once and without the overlay.
/// </summary>
internal sealed class ShotService(ClipStore store, Settings set)
{
    private readonly List<ShotOverlay> _overlays = [];
    private BitmapSource? _virt;
    private Native.RECT _vr;
    private List<ScreenGrab.Win> _windows = [];
    private CornerCard? _card;
    private bool _capturing;
    private (Native.RECT R, bool Text)? _last;

    public ShotMode Mode { get; private set; } = ShotMode.Area;
    /// <summary>„Text vom Bildschirm“: the cut-out is only read, its text goes onto the clipboard, no picture is kept</summary>
    public bool TextOnly { get; private set; }
    public bool Busy => _overlays.Count > 0;
    /// <summary>true while the overlays are open and choosing (Esc and Enter belong to them)</summary>
    public event Action<bool>? BusyChanged;

    /// <summary>Esc or Enter from the keyboard hook (the overlay may not have the focus)</summary>
    public void Key(int vk)
    {
        if (!Busy || _capturing) return;
        if (vk == 0x1B) Cancel();
        else if (vk == 0x0D) foreach (var o in _overlays) if (o.Enter()) break;
    }

    public void Start(bool textOnly = false)
    {
        if (Busy) return;
        try
        {
            _vr = ScreenGrab.Virtual();
            _virt = ScreenGrab.Grab(_vr);
            _windows = ScreenGrab.Windows();
        }
        catch (Exception e)
        {
            System.Diagnostics.Debug.WriteLine("screenshot: " + e.Message);
            return;
        }
        _card?.CloseNow();
        _card = null;
        _capturing = false;
        TextOnly = textOnly;
        Mode = textOnly ? ShotMode.Area : (ShotMode)set.ShotMode;
        var cur = Native.Cursor();
        nint here = Native.MonitorAt(cur.X, cur.Y);
        ShotOverlay? main = null;
        foreach (var m in Native.Monitors())
        {
            var o = new ShotOverlay(this, m, _virt, _vr, m == here);
            _overlays.Add(o);
            if (m == here) main = o;
        }
        foreach (var o in _overlays) o.Show();
        (main ?? _overlays.FirstOrDefault())?.TakeFocus();
        BusyChanged?.Invoke(true);
    }

    public void SetMode(ShotMode m)
    {
        Mode = m;
        foreach (var o in _overlays) o.Refresh();
    }

    /// <summary>the front-most window under a point (Fenster)</summary>
    public ScreenGrab.Win? WindowAt(int x, int y) => _windows.FirstOrDefault(w => w.Rect.Contains(x, y));

    public void Cancel()
    {
        foreach (var o in _overlays) o.Close();
        _overlays.Clear();
        _virt = null;
        BusyChanged?.Invoke(false);
    }

    /// <summary>Text vom Bildschirm: the screen thaws at once, the text goes onto the clipboard, a small note says so</summary>
    private async void ReadText(BitmapSource crop, Native.RECT r)
    {
        var mon = Native.MonitorAt(r.Left + r.W / 2, r.Top + r.H / 2);
        if (Busy) Cancel();
        var res = await ShotText.Read(crop);
        if (res.Text.Length > 0) store.AddText(res.Text, Loc("Text from screen", "Text vom Bildschirm"));
        TextToast.Show(mon, res.Text);
    }

    private CornerCard Card(ClipEntry entry, BitmapSource crop, Native.RECT r, nint mon, bool reduced)
    {
        var card = _card = new CornerCard(store, entry, crop, r, mon, reduced);
        card.Closed += (_, _) => { if (_card == card) _card = null; };
        return card;
    }

    /// <summary>Screenshot wiederholen: the same region as last time, as it looks now; without a last one the usual overlay</summary>
    public void Again()
    {
        if (Busy) return;
        if (_last is not { } last) { Start(); return; }
        BitmapSource crop;
        Native.RECT r;
        try
        {
            r = last.R.Intersect(ScreenGrab.Virtual());     // a monitor may be gone
            if (r.Empty) { _last = null; Start(); return; }
            crop = ScreenGrab.Grab(r);
        }
        catch (Exception e) { Log.Line("screenshot again: " + e.Message); return; }
        _card?.CloseNow();
        _card = null;
        if (last.Text) { ReadText(crop, r); return; }
        var entry = store.AddShot(crop);
        var mon = Native.MonitorAt(r.Left + r.W / 2, r.Top + r.H / 2);
        Card(entry, crop, r, mon, !SystemParameters.ClientAreaAnimation).Show();
    }

    public void Capture(Native.RECT r)
    {
        if (_capturing || _virt == null) return;
        r = r.Intersect(_vr);
        if (r.Empty) { Cancel(); return; }
        _capturing = true;
        BusyChanged?.Invoke(false);
        var crop = ScreenGrab.Crop(_virt, _vr, r);
        _last = (r, TextOnly);
        if (TextOnly) { ReadText(crop, r); return; }
        var entry = store.AddShot(crop);

        foreach (var o in _overlays) o.Captured(r, crop);
        bool reduced = !SystemParameters.ClientAreaAnimation;
        var mon = Native.MonitorAt(r.Left + r.W / 2, r.Top + r.H / 2);
        if (!set.ShotIsland)
        {
            // no island: the frozen screen thaws and goes
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(reduced ? 60 : 240) };
            t.Tick += (_, _) => { t.Stop(); Cancel(); };
            t.Start();
            return;
        }
        var card = Card(entry, crop, r, mon, reduced);

        if (reduced)
        {
            Cancel();
            card.Show();
            return;
        }
        // the frozen screen goes only once the flying picture covers its place
        card.Flying += () => card.Dispatcher.BeginInvoke(Cancel, System.Windows.Threading.DispatcherPriority.Background);
        card.Show();
    }
}
