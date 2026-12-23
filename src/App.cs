using System.Windows;
using System.Windows.Threading;
using BlinkClip.Shot;
using BlinkClip.Ui;
using WF = System.Windows.Forms;
using SD = System.Drawing;

namespace BlinkClip;

/// <summary>
/// BlinkClip: Blink's clipboard and screenshot, on their own. Win + V opens the history at the caret, Strg + Alt + S
/// takes a screenshot that only lives in the clipboard, Strg + Alt + V starts the copy stack. Lives in the
/// notification area; one copy at a time.
/// </summary>
public static class App
{
    [STAThread]
    public static void Main(string[] args)
    {
#if DEBUG
        if (args.Length > 0) { ClipStore.Quiet = true; Lang.ForTests(); }
        if (args.Length == 2 && args[0] == "--language-png") { var app1 = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app1.Startup += (_, _) => { try { new LanguagePick(new Settings()).Snapshot(args[1]); } finally { app1.Shutdown(); } }; app1.Run(); return; }
        if (args.Length == 2 && args[0] == "--ico") { WriteIcon(args[1]); return; }
        if (args.Length == 3 && args[0] == "--update-test") { UpdateTest(args[1], args[2]); return; }
        if (args.Length == 2 && args[0] == "--update-done") { Installed.Hooks(); System.IO.File.AppendAllText(args[1], $"started anew: {Updates.Mine}, told: {Installed.Updated}\n"); return; }
        if (args.Length == 2 && args[0] == "--others") { System.IO.File.WriteAllLines(args[1], Installed.Others().Select(p => $"{p.Id} {p.MainModule!.FileName}").Append("autostart on " + Autostart.On + ", mine " + Autostart.Mine)); return; }
        if (args.Length == 2 && args[0] == "--render") { Preview(args[1]); return; }
        if (args.Length == 3 && args[0] == "--knob-test") { if (args[2].StartsWith("editor")) EditorPng(args[1], args[2]); else Preview(args[1], knobs: args[2]); return; }
        if (args.Length == 3 && args[0] == "--ocr") { OcrTest(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--editor-png") { EditorPng(args[1], args[2]); return; }
        if (args.Length == 2 && args[0] == "--editor-test") { EditorPng(args[1], "test"); return; }
        if (args.Length == 2 && args[0] == "--island-png") { var app0 = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app0.Startup += (_, _) => { try { StackIsland.Snapshot(args[1]); } finally { app0.Shutdown(); } }; app0.Run(); return; }
        if (args.Length >= 3 && args[0] == "--card-test") { CardTest(int.Parse(args[1]), int.Parse(args[2]), args.Length > 3 ? args[3] : ""); return; }
#endif
        Installed.Hooks();
        using var call = new EventWaitHandle(false, EventResetMode.AutoReset, "BlinkClip.Open");
        using var single = new Mutex(true, "BlinkClip.SingleInstance", out bool first);
        if (!first) { call.Set(); return; }     // started again, from the start menu: the running one opens its window
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Log.Line(e.Exception.ToString()); e.Handled = true; };
        app.Startup += (_, _) => Start(app, call);
        app.Run();
    }

    private static KeyHook.Keys KeysOf(Settings s) => new(s.ListKey, s.ShotKey, s.StackKey, s.TextKey, s.AgainKey, s.TakeListKey);

    private static void Start(Application app, WaitHandle call)
    {
        var set = Settings.Load();
        Lens.From(set);
        var store = new ClipStore(set);
        var keys = new KeyHook(KeysOf(set));
        var stack = new CopyStack(store, keys);
        var updates = new Updates(set, new ReleaseFeed());
        var list = new ClipWindow(store, set, keys, stack, updates);
        list.Warm();
        var shots = new ShotService(store, set);

        keys.List += () => app.Dispatcher.BeginInvoke(() => { if (!shots.Busy) list.Toggle(); });
        keys.Shot += () => app.Dispatcher.BeginInvoke(() => { if (list.IsOpen) list.Toggle(); shots.Start(); });
        keys.Text += () => app.Dispatcher.BeginInvoke(() => { if (list.IsOpen) list.Toggle(); shots.Start(textOnly: true); });
        keys.Again += () => app.Dispatcher.BeginInvoke(() => { if (list.IsOpen) list.Toggle(); shots.Again(); });
        keys.Stack += () => app.Dispatcher.BeginInvoke(() => { if (list.IsOpen) list.Toggle(); stack.Toggle(); });
        keys.OverlayKey += vk => app.Dispatcher.BeginInvoke(() => shots.Key(vk));
        shots.BusyChanged += busy => keys.CaptureKeys = busy;

        var tray = new WF.NotifyIcon { Icon = MakeIcon(), Visible = true };
        var menu = new WF.ContextMenuStrip();
        var open = menu.Items.Add("", null, (_, _) => list.Toggle(fromTray: true));
        // a moment later, so the menu is gone before the screen freezes
        var shot = menu.Items.Add("", null, (_, _) => After(250, () => shots.Start()));
        var again = menu.Items.Add("", null, (_, _) => After(250, shots.Again));
        var textShot = menu.Items.Add("", null, (_, _) => After(250, () => shots.Start(textOnly: true)));
        var copyStack = menu.Items.Add("", null, (_, _) => stack.Toggle());
        menu.Items.Add(new WF.ToolStripSeparator());
        var update = menu.Items.Add("", null, (_, _) => After(150, () => { list.OpenSettings(); if (!updates.Waiting) _ = updates.Check(asked: true); }));
        var settings = menu.Items.Add("", null, (_, _) => After(150, list.OpenSettings));
        menu.Items.Add(new WF.ToolStripSeparator());
        var quit = menu.Items.Add("", null, (_, _) => app.Shutdown());
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, e) => { if (e.Button == WF.MouseButtons.Left) list.Toggle(fromTray: true); };

        void Texts()
        {
            open.Text = Loc($"Open clipboard\t{set.ListKey}", $"Zwischenablage öffnen\t{set.ListKey}");
            shot.Text = $"Screenshot\t{set.ShotKey}";
            again.Text = Loc($"Repeat screenshot\t{set.AgainKey}", $"Screenshot wiederholen\t{set.AgainKey}");
            textShot.Text = Loc($"Text from screen\t{set.TextKey}", $"Text vom Bildschirm\t{set.TextKey}");
            copyStack.Text = (stack.On ? Loc("End copy stack", "Kopier-Stapel beenden") : Loc("Start copy stack", "Kopier-Stapel starten")) + $"\t{set.StackKey}";
            update.Text = updates.Waiting ? Loc($"Update to {updates.Version} …", $"Auf {updates.Version} aktualisieren …") : Loc("Check for updates", "Nach Updates suchen");
            settings.Text = Loc("Settings …", "Einstellungen …");
            quit.Text = Loc("Quit", "Beenden");
            string t = $"BlinkClip · {set.ListKey}, {set.ShotKey}";
            tray.Text = t.Length < 64 ? t : "BlinkClip";
        }
        Texts();
        set.Changed += () => { keys.Combos = KeysOf(set); Lens.From(set); Texts(); };
        stack.StateChanged += Texts;

        // a new version: the island, but never over the copy stack's own, a screenshot or something that fills the screen
        updates.Changed += Texts;
        updates.Quit += app.Shutdown;
        void Tell()
        {
            if (!updates.Waiting || list.IsOpen && list.OnSettings) return;
            if (stack.On || shots.Busy || list.IsOpen || Native.FullScreen) { After(5000, Tell); return; }
            new UpdateIsland(updates).Show();
        }
        updates.News += Tell;
        updates.Watch();
        if (Installed.Updated is { } fresh) After(700, () => new UpdateIsland(null, fresh).Show());

        var called = ThreadPool.RegisterWaitForSingleObject(call, (_, _) => app.Dispatcher.BeginInvoke(() => { if (!list.IsOpen && !shots.Busy) list.Toggle(fromTray: true); }), null, Timeout.Infinite, executeOnlyOnce: false);
        // just installed: show that it is there
        void Welcome() { if (Installed.First) After(600, () => { if (!list.IsOpen) list.Toggle(fromTray: true); }); }
        if (set.Language != null) Welcome();
        else
        {
            var pick = new LanguagePick(set);
            pick.Closed += (_, _) => Welcome();
            pick.Show();
        }

        app.Exit += (_, _) =>
        {
            called.Unregister(null);
            stack.Stop();
            tray.Visible = false;
            tray.Dispose();
            keys.Dispose();
            store.Dispose();
        };
    }

#if DEBUG
    /// <summary>only for testing, nothing shown: reads a PNG with the text recognition and writes the result to a file</summary>
    private static void OcrTest(string png, string outFile)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            var dec = new System.Windows.Media.Imaging.PngBitmapDecoder(new Uri(System.IO.Path.GetFullPath(png)), System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            var img = dec.Frames[0];
            img.Freeze();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = await ShotText.Read(img);
            System.IO.File.WriteAllText(outFile, $"{img.PixelWidth} x {img.PixelHeight}, {r.Lines.Count} lines, {sw.ElapsedMilliseconds} ms\n{r.Text}");
            app.Shutdown();
        };
        app.Run();
    }

    /// <summary>
    /// only for testing, in a packed copy with a name of its own: looks for a new version in a folder (or "github"), loads it,
    /// swaps and starts anew with --update-done. Never touches the installed BlinkClip
    /// </summary>
    private static void UpdateTest(string log, string source)
    {
        void Say(string s) => System.IO.File.AppendAllText(log, s + "\n");
        Velopack.VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            var up = new Updates(new Settings(), new ReleaseFeed(source == "github" ? null : new Velopack.Sources.SimpleFileSource(new System.IO.DirectoryInfo(source)), "--update-done", log));
            up.Quit += app.Shutdown;
            Say($"running: {Updates.Mine}, installed: {up.Possible}");
            await up.Check(asked: true);
            Say($"looked: {up.State} {up.Version}");
            await up.Install();
            Say($"loaded: {up.State} {up.Percent} %");
            if (up.State != UpdateState.Restarting) app.Shutdown();
        };
        app.Run();
    }

    /// <summary>
    /// only for testing on another screen: a made-up picture as corner card on the monitor at (x, y), without the
    /// screenshot overlay (that would cover every screen). Right click opens the editor there.
    /// </summary>
    private static void EditorPng(string png, string mode)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += (_, _) =>
        {
            try
            {
                var store = new ClipStore(new Settings());
                var c = new System.Windows.Controls.Canvas { Width = 900, Height = 500, Background = Look.B("#F4F4F6") };
                var t = new System.Windows.Controls.TextBlock { Text = "Neues Konto anlegen\nBenutzername: luca.design\nPasswort: geheim123", FontSize = 34, Foreground = Look.B("#111111") };
                System.Windows.Controls.Canvas.SetLeft(t, 40);
                System.Windows.Controls.Canvas.SetTop(t, 50);
                c.Children.Add(t);
                c.Measure(new Size(900, 500));
                c.Arrange(new Rect(0, 0, 900, 500));
                var rt = new System.Windows.Media.Imaging.RenderTargetBitmap(900, 500, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rt.Render(c);
                rt.Freeze();
                var e = store.AddShot(rt);
                { var ed = new ShotEditor(store, e, rt, Native.MonitorAt(100, 100), CornerCard.Spot(rt, Native.MonitorAt(100, 100)), corner: true); if (mode == "test") ed.ClickTest(png); else if (mode.StartsWith("editor")) { var p = new KnobProbe(png, mode); try { if (mode == "editor") ed.KnobTest(p); else ed.MoveTest(p); } finally { p.Save(); } } else ed.Snapshot(png, mode); }
            }
            catch (Exception ex) { System.IO.File.WriteAllText(png + ".err.txt", ex.ToString()); }
            app.Shutdown();
        };
        app.Run();
    }

    private static void CardTest(int x, int y, string what)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += (_, _) =>
        {
            var store = new ClipStore(new Settings());
            var c = new System.Windows.Controls.Canvas { Width = 720, Height = 400, Background = new System.Windows.Media.LinearGradientBrush(Look.C("#1d2b64"), Look.C("#f8cdda"), 30) };
            var t = new System.Windows.Controls.TextBlock { Text = "BlinkClip Editor Test\nPasswort: geheim123", FontSize = 40, FontWeight = FontWeights.SemiBold, Foreground = Look.White };
            System.Windows.Controls.Canvas.SetLeft(t, 40);
            System.Windows.Controls.Canvas.SetTop(t, 60);
            c.Children.Add(t);
            c.Measure(new Size(720, 400));
            c.Arrange(new Rect(0, 0, 720, 400));
            var rt = new System.Windows.Media.Imaging.RenderTargetBitmap(720, 400, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rt.Render(c);
            rt.Freeze();
            var e = store.AddShot(rt);
            var mon = Native.MonitorAt(x, y);
            var m = Native.Monitor(mon).rcWork;
            if (what == "edit") new ShotEditor(store, e, rt, mon).Show();
            else if (what == "view") new ShotViewer(store, e, rt, new Native.RECT(m.Right - 300, m.Bottom - 200, m.Right - 80, m.Bottom - 80), mon).Show();
            else new CornerCard(store, e, rt, default, mon, reduced: true).Show();
        };
        app.Run();
    }

    /// <summary>draws the Win + V window with made-up entries into PNGs (folder), without showing anything</summary>
    private static void Preview(string folder, string? knobs = null)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += (_, _) =>
        {
            try
            {
                var set = new Settings();
                var store = new ClipStore(set);
                var keys = new KeyHook(KeysOf(set), start: false);
                var stack = new CopyStack(store, keys);
                System.Windows.Media.Imaging.BitmapSource Pic(string a, string b)
                {
                    var r = new System.Windows.Shapes.Rectangle { Width = 320, Height = 200, Fill = new System.Windows.Media.LinearGradientBrush(Look.C(a), Look.C(b), 45) };
                    r.Measure(new Size(320, 200)); r.Arrange(new Rect(0, 0, 320, 200));
                    var rt = new System.Windows.Media.Imaging.RenderTargetBitmap(320, 200, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rt.Render(r);
                    rt.Freeze();
                    return rt;
                }
                ClipEntry T(ClipKind k, string text, string appName, double minAgo, bool pin = false) =>
                    new() { Kind = k, Text = text, App = appName, Time = DateTime.Now.AddMinutes(-minAgo), Pinned = pin };
                store.AddForPreview(T(ClipKind.File, Loc("Report_Q4.pdf", "Bericht_Q4.pdf"), "Explorer", 4000));
                store.AddForPreview(T(ClipKind.Text, Loc("Thanks, that works perfectly! I will send you the documents tomorrow morning.", "Danke dir, das passt perfekt so! Ich schicke dir die Unterlagen morgen früh."), "Mail", 1500));
                store.AddForPreview(T(ClipKind.Address, "Alexanderplatz 1, 10178 Berlin", "Maps", 1400, pin: true));
                var p3 = ClipStore.PicForPreview(Pic("#355C7D", "#C06C84"), true, "Screenshot"); p3.Time = DateTime.Now.AddMinutes(-1300); store.AddForPreview(p3);
                store.AddForPreview(T(ClipKind.Color, "#0A84FF", "Figma", 60));
                var p2 = ClipStore.PicForPreview(Pic("#0F2027", "#FF9F0A"), false, "Google Chrome"); p2.Time = DateTime.Now.AddMinutes(-20); store.AddForPreview(p2);
                store.AddForPreview(T(ClipKind.Code, "const isl = new Island({ eyes: true });", "VSCodium", 12));
                store.AddForPreview(T(ClipKind.Text, Loc("Shall we meet at 6 pm at the main station?", "Treffen wir uns um 18 Uhr am Hauptbahnhof?"), "WhatsApp", 5));
                store.AddForPreview(T(ClipKind.Link, "https://example.com/blink-island/releases", "Google Chrome", 2));
                store.AddForPreview(ClipStore.PicForPreview(Pic("#1d2b64", "#f8cdda"), true, "Screenshot"));
                if (knobs is "bewegung-breit" or "mehr-breit") set.ListWide = true;
                var feed = new MadeUpFeed();
                var updates = new Updates(set, feed);
                var w = new ClipWindow(store, set, keys, stack, updates);
                if (knobs != null) { var p = new KnobProbe(folder, knobs); try { if (knobs == "menue") w.KnobTest(p); else if (knobs == "sprache") w.LangTest(p); else if (knobs == "update") { w.UpdateTest(p, feed); ClipWindow.QuietTest(p); } else if (knobs == "update-insel") UpdateIsland.Test(p); else if (knobs.StartsWith("mehr")) w.MoreTest(p, folder); else w.MoveTest(p); } finally { p.Save(); app.Shutdown(); } return; }
                foreach (var scene in new[] { "list", "row", "search", "settings", "settings-knobs", "wide", "wide-text", "info" })
                {
                    var w2 = scene == "list" ? w : new ClipWindow(store, set, keys, stack, updates);
                    w2.Render(System.IO.Path.Combine(folder, $"win-v-{scene}.png"), scene);
                }
            }
            catch (Exception e) { System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "render-error.txt"), e.ToString()); }
            app.Shutdown();
        };
        app.Run();
    }
#endif

    private static void After(int ms, Action a)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (_, _) => { t.Stop(); a(); };
        t.Start();
    }

    /// <summary>the island with its two eyes, as the tray icon</summary>
    private static SD.Icon MakeIcon()
    {
        using var bmp = Drawing(32);
        return SD.Icon.FromHandle(bmp.GetHicon());
    }

    private static SD.Bitmap Drawing(int size)
    {
        var bmp = new SD.Bitmap(size, size);
        using (var g = SD.Graphics.FromImage(bmp))
        {
            g.ScaleTransform(size / 32f, size / 32f);
            g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
            using var pill = Rounded(new SD.RectangleF(1, 6, 30, 20), 10);
            g.FillPath(SD.Brushes.Black, pill);
            using var rim = new SD.Pen(SD.Color.FromArgb(90, 255, 255, 255), 1);
            g.DrawPath(rim, pill);
            using var eye1 = Rounded(new SD.RectangleF(10.5f, 9.5f, 4.5f, 13), 2.25f);
            using var eye2 = Rounded(new SD.RectangleF(17, 9.5f, 4.5f, 13), 2.25f);
            g.FillPath(SD.Brushes.White, eye1);
            g.FillPath(SD.Brushes.White, eye2);
        }
        return bmp;
    }

#if DEBUG
    /// <summary>the same drawing as blinkclip.ico, for the program file, the start menu and the installer</summary>
    private static void WriteIcon(string path)
    {
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
        // the big one as PNG, the others as plain pixels: not every part of Windows reads small PNGs
        var png = sizes.Select(s =>
        {
            using var b = Drawing(s);
            using var m = new System.IO.MemoryStream();
            if (s == 256) { b.Save(m, SD.Imaging.ImageFormat.Png); return m.ToArray(); }
            using var o = new System.IO.BinaryWriter(m);
            o.Write(40); o.Write(s); o.Write(2 * s); o.Write((short)1); o.Write((short)32);
            for (int i = 0; i < 6; i++) o.Write(0);
            for (int y = s - 1; y >= 0; y--) for (int x = 0; x < s; x++) o.Write(b.GetPixel(x, y).ToArgb());
            o.Write(new byte[(s + 31) / 32 * 4 * s]);      // the old mask: the alpha of the pixels counts
            o.Flush();
            return m.ToArray();
        }).ToArray();
        using var w = new System.IO.BinaryWriter(System.IO.File.Create(path));
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int at = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32);      // 256 is written as 0
            w.Write(png[i].Length); w.Write(at);
            at += png[i].Length;
        }
        foreach (var p in png) w.Write(p);
    }
#endif

    private static SD.Drawing2D.GraphicsPath Rounded(SD.RectangleF r, float rad)
    {
        var p = new SD.Drawing2D.GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
