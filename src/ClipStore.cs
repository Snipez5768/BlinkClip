using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlinkClip;

/// <summary>What a copied entry is; each kind has its Apple colour in the list (Link blue, Code purple …).</summary>
internal enum ClipKind { Text, Link, Code, Color, Address, Image, File }

internal sealed class ClipEntry
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public required ClipKind Kind { get; init; }
    public string Text { get; init; } = "";
    /// <summary>the picture itself, only in memory</summary>
    public BitmapSource? Image { get; init; }
    /// <summary>a small copy for the list (at most 240 px)</summary>
    public BitmapSource? Thumb { get; init; }
    public string[]? Files { get; init; }
    /// <summary>how the text looked where it was copied (bold, colours, links); pasted with it unless „ohne Formatierung“</summary>
    public string? Html { get; set; }
    public string? Rtf { get; set; }
    public bool Formatted => Html != null || Rtf != null;
    /// <summary>the text recognized in a picture, for the search (null: not read yet)</summary>
    public string? Found { get; set; }
    /// <summary>Text ändern: the entry whose place this one just took (only until the list has shown it)</summary>
    public ClipEntry? InsteadOf { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
    /// <summary>passwords and keys: hidden in the list, and (if set so) gone after a minute</summary>
    public bool Secret { get; init; }
    public DateTime? Expires { get; init; }
    /// <summary>made with Strg + Alt + S</summary>
    public bool Shot { get; init; }
    /// <summary>the app it was copied from („Google Chrome“)</summary>
    public string App { get; init; } = "";
    /// <summary>pinned entries stay on top and do not count towards the limits (still only in memory)</summary>
    public bool Pinned { get; set; }

    /// <summary>one line for the list</summary>
    public string Line => Kind switch
    {
        ClipKind.Image => $"{(Shot ? "Screenshot" : Loc("Image", "Bild"))} {Image?.PixelWidth} × {Image?.PixelHeight}",
        ClipKind.File => string.Join(", ", (Files ?? []).Select(Path.GetFileName)),
        _ when Secret => "••••••••••••",
        _ => Regex.Replace(Text.Length > 400 ? Text[..400] : Text, @"\s+", " ").Trim(),
    };
}

/// <summary>
/// The clipboard history. It listens for every copy (WM_CLIPBOARDUPDATE), skips password managers and apps that ask
/// not to be recorded, and keeps everything only in memory: nothing is written to disk, pictures included. The one
/// exception is switched on by the user: pinned texts, encrypted (<see cref="PinFile"/>).
/// Einfügen puts an entry back on the clipboard and presses Strg + V in the window that was in front.
/// </summary>
internal sealed class ClipStore : IDisposable
{
    private const int WM_CLIPBOARDUPDATE = 0x031D;
    private static readonly TimeSpan SecretLife = TimeSpan.FromMinutes(1);

    private readonly Settings _set;
    public Settings Options => _set;
    private readonly Dictionary<string, string> _appNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ClipEntry> _list = [];
    private readonly HwndSource _src;
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly DispatcherTimer _expire = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly uint[] _skipFormats;
    private readonly uint _historyFormat;
    private readonly uint _pid = (uint)Environment.ProcessId;

    public IReadOnlyList<ClipEntry> Entries => _list;
    public event Action? Changed;
    /// <summary>something new was copied (or copied again), screenshots included – the copy stack listens</summary>
    public event Action<ClipEntry>? Copied;
    /// <summary>BlinkClip itself just pasted (the clipboard now holds what it pasted)</summary>
    public event Action? Pasted;
    /// <summary>a picture was read for the search</summary>
    public event Action? PictureRead;

    private readonly PinFile _pins;
    private readonly DispatcherTimer _savePins = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private bool _keepPins;

    public ClipStore(Settings set, PinFile? pins = null)
    {
        _set = set;
        _pins = pins ?? new PinFile(PinFile.Standard);
        _keepPins = _set.KeepPins;
        if (_keepPins) _list.AddRange(_pins.Load());
        _savePins.Tick += (_, _) => SavePins();
        Changed += () => { if (_keepPins) { _savePins.Stop(); _savePins.Start(); } };
        _set.Changed += () =>
        {
            if (_keepPins != _set.KeepPins)
            {
                _keepPins = _set.KeepPins;
                if (_keepPins) SavePins(); else { _savePins.Stop(); _pins.Delete(); }
            }
            if (Trim()) Changed?.Invoke();
            ReadPictures();     // the search in pictures may just have been switched on
        };
        _skipFormats = new[] { "ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore" }.Select(RegisterClipboardFormatW).ToArray();
        _historyFormat = RegisterClipboardFormatW("CanIncludeInClipboardHistory");
        _src = new HwndSource(new HwndSourceParameters("BlinkClip Clipboard") { ParentWindow = -3 /*HWND_MESSAGE*/, WindowStyle = 0 });
        _src.AddHook(Hook);
        AddClipboardFormatListener(_src.Handle);
        _debounce.Tick += (_, _) => { _debounce.Stop(); Read(); };
        _expire.Tick += (_, _) => Expire();
        _expire.Start();
    }

    private nint Hook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WM_CLIPBOARDUPDATE) { _debounce.Stop(); _debounce.Start(); handled = true; }
        return 0;
    }

    // ---------------------------------------------------------------- reading a copy

    private void Read()
    {
#if DEBUG
        if (Quiet) return;
#endif
        try
        {
            if (_skipFormats.Any(IsClipboardFormatAvailable)) return;
            if (IsClipboardFormatAvailable(_historyFormat) && !IncludeInHistory()) return;
            var (pid, proc) = Owner();
            if (pid == _pid) return; // our own Einfügen
            if (IsPasswordManager(proc)) return;

            var data = Retry(Clipboard.GetDataObject);
            if (data == null) return;
            string app = AppName(pid, proc);
            ClipEntry? e = null;
            if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
                e = new ClipEntry { Kind = ClipKind.File, Text = string.Join("\n", files.Select(Path.GetFileName)), Files = files, App = app };
            else if (data.GetDataPresent(DataFormats.UnicodeText) && data.GetData(DataFormats.UnicodeText) is string t && t.Trim().Length > 0)
            {
                if (t.Length > 50_000) t = t[..50_000];
                var old = _list.FirstOrDefault(x => x.Kind is not (ClipKind.Image or ClipKind.File) && x.Text == t);
                var (html, rtf) = Looks(data);
                if (old != null) { (old.Html, old.Rtf) = (html, rtf); MoveTop(old); Copied?.Invoke(old); return; }
                bool secret = IsSecret(t);
                e = new ClipEntry { Kind = KindOf(t), Text = t, Secret = secret, Expires = secret && _set.SecretsExpire ? DateTime.Now + SecretLife : null, App = app, Html = secret ? null : html, Rtf = secret ? null : rtf };
            }
            else if (ReadImage(data) is { } img)
                e = ImageEntry(img, false, app);
            if (e != null) { Add(e); Copied?.Invoke(e); }
        }
        catch (Exception ex) { Debug.WriteLine("clipboard read: " + ex.Message); }
    }

    /// <summary>the formatting that came with a text (very large ones are left out)</summary>
    private static (string? Html, string? Rtf) Looks(IDataObject data)
    {
        static string? One(IDataObject data, string format)
        {
            try { return data.GetDataPresent(format, false) && data.GetData(format, false) is string { Length: > 0 and < 500_000 } s ? s : null; }
            catch { return null; }
        }
        return (One(data, DataFormats.Html), One(data, DataFormats.Rtf));
    }

    /// <summary>„PNG“ first (keeps transparency), else the bitmap Windows offers</summary>
    private static BitmapSource? ReadImage(IDataObject data)
    {
        try
        {
            if (data.GetDataPresent("PNG") && data.GetData("PNG") is MemoryStream ms)
            {
                var dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                return Solid(dec.Frames[0], PixelFormats.Bgra32);
            }
            if (data.GetDataPresent(DataFormats.Bitmap) && Retry(Clipboard.GetImage) is { } bmp)
                return Solid(bmp, PixelFormats.Bgr32); // DIBs often carry a broken alpha channel
        }
        catch (Exception ex) { Debug.WriteLine("clipboard image: " + ex.Message); }
        return null;
    }

    /// <summary>a frozen copy with its own pixels (no handles into the clipboard)</summary>
    private static BitmapSource Solid(BitmapSource src, PixelFormat fmt)
    {
        var conv = src.Format == fmt ? src : new FormatConvertedBitmap(src, fmt, null, 0);
        var wb = new WriteableBitmap(conv);
        wb.Freeze();
        return wb;
    }

    private static ClipEntry ImageEntry(BitmapSource img, bool shot, string app)
    {
        double k = Math.Min(1, 240.0 / Math.Max(img.PixelWidth, img.PixelHeight));
        BitmapSource thumb = img;
        if (k < 1)
        {
            var tb = new TransformedBitmap(img, new ScaleTransform(k, k));
            thumb = new WriteableBitmap(tb);
        }
        thumb.Freeze();
        return new ClipEntry { Kind = ClipKind.Image, Image = img, Thumb = thumb, Shot = shot, App = app };
    }

    /// <summary>„Google Chrome“ instead of „chrome“ where the program says its name</summary>
    private string AppName(uint pid, string proc)
    {
        if (proc.Length == 0) return "";
        if (_appNames.TryGetValue(proc, out var n)) return n;
        n = proc;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            if (p.MainModule?.FileVersionInfo.FileDescription is { Length: > 0 and < 40 } d) n = d.Trim();
        }
        catch { } // other users' or elevated programs
        if (n.Length > 0 && char.IsLower(n[0])) n = char.ToUpper(n[0]) + n[1..];
        return _appNames[proc] = n;
    }

    /// <summary>„CanIncludeInClipboardHistory“ = 0 means: do not record (Windows' own convention)</summary>
    private static bool IncludeInHistory()
    {
        try
        {
            if (Clipboard.GetData("CanIncludeInClipboardHistory") is MemoryStream ms && ms.Length >= 4)
                return BitConverter.ToInt32(ms.ToArray(), 0) != 0;
        }
        catch { }
        return true;
    }

    private static (uint Pid, string Proc) Owner()
    {
        try
        {
            nint w = GetClipboardOwner();
            if (w == 0) return (0, "");
            Native.GetWindowThreadProcessId(w, out uint pid);
            using var p = Process.GetProcessById((int)pid);
            return (pid, p.ProcessName);
        }
        catch { return (0, ""); }
    }

    // ---------------------------------------------------------------- the list

    /// <summary>a screenshot: into the list and onto the clipboard, never onto the disk</summary>
    public ClipEntry AddShot(BitmapSource img)
    {
        var e = ImageEntry(img, true, "Screenshot");
        Add(e);
        Put(e);
        Copied?.Invoke(e);
        return e;
    }

    /// <summary>
    /// text BlinkClip read out of a picture: into the list and onto the clipboard. With the picture the clipboard holds
    /// both: text fields take the text, picture programs the picture.
    /// </summary>
    public ClipEntry AddText(string text, string app, BitmapSource? picture = null)
    {
        var e = new ClipEntry { Kind = KindOf(text), Text = text, App = app, Image = picture };
        Add(e);
        Put(e);
        return e;
    }

    /// <summary>an edited picture takes the place of the old one: in the list and on the clipboard</summary>
    public ClipEntry Replace(ClipEntry old, BitmapSource img)
    {
        var e = ImageEntry(img, old.Shot, old.App);
        e.Pinned = old.Pinned;
        int i = _list.IndexOf(old);
        if (i >= 0) _list[i] = e; else _list.Insert(0, e);
        Put(e);
        Changed?.Invoke();
        ReadPictures();
        return e;
    }

#if DEBUG
    /// <summary>tests: the clipboard of this PC is neither read nor written, what would have gone there is kept here</summary>
    public static bool Quiet;
    public static DataObject? LastPut;
    /// <summary>only for the debug preview (--render)</summary>
    public void AddForPreview(ClipEntry e) => Add(e);
    public static ClipEntry PicForPreview(BitmapSource img, bool shot, string app) => ImageEntry(img, shot, app);
#endif

    private void Add(ClipEntry e)
    {
        _list.Insert(0, e);
        Trim();
        Changed?.Invoke();
        if (e.Kind == ClipKind.Image) ReadPictures();
    }

    /// <summary>keeps the limits of the settings; pinned entries do not count</summary>
    private bool Trim()
    {
        bool any = false;
        var free = _list.Where(x => !x.Pinned).ToList();
        foreach (var old in free.Skip(_set.KeepEntries)) any |= _list.Remove(old);
        foreach (var old in free.Take(_set.KeepEntries).Where(x => x.Kind == ClipKind.Image).Skip(_set.KeepImages)) any |= _list.Remove(old);
        return any;
    }

    private void MoveTop(ClipEntry e)
    {
        e.Time = DateTime.Now;
        _list.Remove(e);
        _list.Insert(0, e);
        Changed?.Invoke();
    }

    public void Remove(ClipEntry e) => Remove([e]);

    /// <summary>deletes them together; one Undo brings them all back</summary>
    public void Remove(IReadOnlyList<ClipEntry> some)
    {
        var out1 = some.Distinct().Select(e => (At: _list.IndexOf(e), E: e)).Where(x => x.At >= 0).OrderBy(x => x.At).Select(x => (x.E, Next: x.At + 1 < _list.Count ? _list[x.At + 1] : null)).ToList();
        if (out1.Count == 0) return;
        foreach (var (e, _) in out1) _list.Remove(e);
        _removed.Push(out1);
        Changed?.Invoke();
    }

    // what was deleted while the window is open, each with the entry that stood behind it (the numbers may have moved
    // on since then: something new was copied); given up when the window goes
    private readonly Stack<List<(ClipEntry E, ClipEntry? Next)>> _removed = new();
    /// <summary>set while the list is told that these are back</summary>
    public IReadOnlyList<ClipEntry> Returning { get; private set; } = [];
    public bool CanRestore => _removed.Count > 0;

    /// <summary>Rückgängig: the last deleted entries back to where they were</summary>
    public IReadOnlyList<ClipEntry> Restore()
    {
        if (!_removed.TryPop(out var back)) return [];
        var now = DateTime.Now;
        back.RemoveAll(x => x.E.Expires is { } t && t < now);       // a password whose minute is over stays gone
        // from the last one on, so the one behind is back already
        foreach (var (e, next) in back.AsEnumerable().Reverse())
            _list.Insert(next != null && _list.IndexOf(next) is >= 0 and var at ? at : _list.Count, e);
        var all = Returning = [.. back.Select(x => x.E)];
        Trim();
        Changed?.Invoke();
        Returning = [];
        return all;
    }

    /// <summary>from here on the deleted ones are really gone</summary>
    public void Forget() => _removed.Clear();

    /// <summary>Text ändern: the changed text takes the entry's place (without its old formatting)</summary>
    public ClipEntry Edit(ClipEntry old, string text)
    {
        if (text == old.Text) return old;
        var e = new ClipEntry { Kind = KindOf(text), Text = text, App = old.App, Time = old.Time, Pinned = old.Pinned, InsteadOf = old };
        int i = _list.IndexOf(old);
        if (i >= 0) _list[i] = e; else _list.Insert(0, e);
        Changed?.Invoke();
        return e;
    }

    private void SavePins()
    {
        _savePins.Stop();
        if (_keepPins) _pins.Save(_list);
    }

    // ---------------------------------------------------------------- the text in pictures, for the search

    private bool _reading;

    /// <summary>reads the pictures not read yet, one after the other, newest first; the recognition runs beside the window</summary>
    private async void ReadPictures()
    {
        if (_reading || !_set.PictureSearch) return;
        _reading = true;
        try
        {
            await Task.Delay(1500);     // a screenshot is flying just now
            while (_set.PictureSearch && _list.FirstOrDefault(x => x.Kind == ClipKind.Image && x.Found == null && x.Image != null) is { } e)
            {
                var r = await Shot.ShotText.Read(e.Image!);
                e.Found = r.Text;
                PictureRead?.Invoke();
                await Task.Delay(120);
            }
        }
        catch (Exception ex) { Log.Line("picture search: " + ex.Message); }
        finally { _reading = false; }
    }

    public void Pin(ClipEntry e)
    {
        e.Pinned = !e.Pinned;
        Trim();
        Changed?.Invoke();
    }

    /// <summary>Verlauf leeren: everything but the pinned entries</summary>
    public void Clear()
    {
        _list.RemoveAll(x => !x.Pinned);
        _removed.Clear();
        Changed?.Invoke();
        GC.Collect(); // the pictures can be large: give the memory back now
    }

    private void Expire()
    {
        var now = DateTime.Now;
        if (_list.RemoveAll(x => x.Expires is { } t && t < now) > 0) Changed?.Invoke();
    }

    // ---------------------------------------------------------------- putting back

    /// <summary>plain: only the letters, without fonts, colours and links</summary>
    public void Put(ClipEntry e, bool plain = false) => Set(Build(e, plain));

    /// <summary>can these go along in one drop: only texts, or only files</summary>
    public static bool Together(IReadOnlyList<ClipEntry> list) => list.Count > 0 && (list.All(e => e.Kind == ClipKind.File && e.Files is { Length: > 0 }) || list.All(e => e.Kind is not (ClipKind.Image or ClipKind.File)));

    /// <summary>for dragging into another program: one entry as it would be pasted, or several that go together</summary>
    public DataObject Data(IReadOnlyList<ClipEntry> list)
    {
        if (list.Count == 1) return Build(list[0], false);
        var d = new DataObject();
        if (list[0].Kind == ClipKind.File)
        {
            var sc = new System.Collections.Specialized.StringCollection();
            foreach (var e in list) sc.AddRange(e.Files!);
            d.SetFileDropList(sc);
        }
        else d.SetText(string.Join(Environment.NewLine, list.Select(e => e.Text)), TextDataFormat.UnicodeText);
        return d;
    }

    private DataObject Build(ClipEntry e, bool plain)
    {
        var d = new DataObject();
        switch (e.Kind)
        {
            case ClipKind.File when plain:
                d.SetText(PlainOf(e), TextDataFormat.UnicodeText);
                break;
            case ClipKind.File when e.Files is { Length: > 0 } f:
                var sc = new System.Collections.Specialized.StringCollection();
                sc.AddRange(f);
                d.SetFileDropList(sc);
                break;
            case ClipKind.Image when e.Image != null:
                d.SetImage(e.Image);
                var png = new MemoryStream();
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(e.Image));
                enc.Save(png);
                png.Position = 0;
                d.SetData("PNG", png, false);
                // screenshots stay on this PC: not into Windows' cloud clipboard
                if (e.Shot) d.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)), false);
                break;
            default:
                d.SetText(e.Text, TextDataFormat.UnicodeText);
                if (!plain && _set.KeepFormat)
                {
                    if (e.Html != null) d.SetData(DataFormats.Html, e.Html);
                    if (e.Rtf != null) d.SetData(DataFormats.Rtf, e.Rtf);
                }
                if (e.Image != null && !plain)
                {
                    // text read out of a screenshot: the picture rides along (only in memory)
                    d.SetImage(e.Image);
                    var pic = new MemoryStream();
                    var pe = new PngBitmapEncoder();
                    pe.Frames.Add(BitmapFrame.Create(e.Image));
                    pe.Save(pic);
                    pic.Position = 0;
                    d.SetData("PNG", pic, false);
                    d.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)), false);
                }
                break;
        }
        return d;
    }

    /// <summary>an entry as letters only; files as their paths</summary>
    private static string PlainOf(ClipEntry e) => e.Kind == ClipKind.File && e.Files is { Length: > 0 } f ? string.Join(Environment.NewLine, f) : e.Text;

    /// <summary>Kopieren: onto the clipboard and to the top of the list, nothing pressed</summary>
    public void Copy(ClipEntry e)
    {
        Put(e);
        MoveTop(e);
    }

    /// <summary>a text made here (a colour written another way): onto the clipboard, and into the list unless it is there already</summary>
    public void CopyText(string text, string app)
    {
        if (_list.FirstOrDefault(x => x.Kind is not (ClipKind.Image or ClipKind.File) && x.Text == text) is { } old) Copy(old);
        else AddText(text, app);
    }

    private static void PutText(string text)
    {
        var d = new DataObject();
        d.SetText(text, TextDataFormat.UnicodeText);
        Set(d);
    }

    private static void Set(DataObject d)
    {
#if DEBUG
        if (Quiet) { LastPut = d; return; }
#endif
        Retry(() => { Clipboard.SetDataObject(d, true); return true; });
    }

    /// <summary>
    /// Brings the user's window back and waits until it really is in front and the user has let go of Umschalt, Alt
    /// and the Windows key (Strg + V would otherwise become Strg + Umschalt + V …).
    /// </summary>
    private static async Task Ready(nint target)
    {
        Native.ForceForeground(target);
        for (int i = 0; i < 30; i++)
        {
            bool front = target == 0 || Native.GetForegroundWindow() == target;
            bool free = !Native.KeyHeld(0x10) && !Native.KeyHeld(0x12) && !Native.KeyHeld(0x5B) && !Native.KeyHeld(0x5C);
            if (front && free && i >= 3) return;
            if (i % 5 == 4 && !front) Native.ForceForeground(target);
            await Task.Delay(30);
        }
        Log.Line($"paste: target {target:X} front={Native.GetForegroundWindow() == target}");
    }

    /// <summary>puts the entry on the clipboard and presses Strg + V in the user's window (target)</summary>
    public async Task Paste(ClipEntry e, nint target, bool press, bool plain = false)
    {
        Put(e, plain);
        MoveTop(e);
        if (press)
        {
            await Ready(target);
            Native.CtrlV();
            await Task.Delay(150);
        }
        else Native.ForceForeground(target);
        Pasted?.Invoke();
    }

    /// <summary>
    /// Stapel-Einfügen: only texts → together in one go (one per line); with pictures or files → one after another,
    /// each with its own Strg + V, in the order they were marked.
    /// </summary>
    public async Task PasteStack(IReadOnlyList<ClipEntry> list, nint target, bool press, bool plain = false)
    {
        if (list.Count == 0) return;
        Log.Line($"stack: {list.Count} entries, press={press}");
        if (list.All(e => e.Kind != ClipKind.Image && (plain || e.Kind != ClipKind.File)))
        {
            PutText(string.Join(Environment.NewLine, list.Select(PlainOf)));
            if (press)
            {
                await Ready(target);
                Native.CtrlV();
                await Task.Delay(150);
            }
            else Native.ForceForeground(target);
            Pasted?.Invoke();
            return;
        }
        if (!press) { Native.ForceForeground(target); Put(list[^1]); Pasted?.Invoke(); return; }
        await Ready(target);
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            bool pic = e.Kind == ClipKind.Image;
            // texts in a mixed stack end with a line break, so they do not run into the next entry
            if (!pic && e.Kind != ClipKind.File && i < list.Count - 1) PutText(e.Text + Environment.NewLine); else Put(e, plain);
            await Task.Delay(pic ? 160 : 100);
            if (Native.GetForegroundWindow() != target) await Ready(target);
            Native.CtrlV();
            await Task.Delay(pic ? 450 : 260); // the app reads the clipboard a moment later
        }
        Pasted?.Invoke();
    }

    private static T? Retry<T>(Func<T> f)
    {
        for (int i = 0; ; i++)
        {
            try { return f(); }
            catch (ExternalException) when (i < 10) { Thread.Sleep(25); }
            catch (ExternalException) { return default; }
        }
    }

    public void Dispose()
    {
        _debounce.Stop();
        _expire.Stop();
        if (_savePins.IsEnabled) SavePins();
        RemoveClipboardFormatListener(_src.Handle);
        _src.Dispose();
    }

    // ---------------------------------------------------------------- rules (from Blink's ClipRules)

    private static readonly string[] PasswordManagers =
    [
        "1password", "bitwarden", "keepass", "keepassxc", "dashlane", "lastpass", "enpass", "protonpass",
        "nordpass", "roboform", "keeper", "credentialuibroker",
    ];

    private static bool IsPasswordManager(string process)
    {
        if (process.Length == 0) return false;
        string p = process.ToLowerInvariant();
        return PasswordManagers.Any(p.Contains);
    }

    private static ClipKind KindOf(string text)
    {
        string t = text.Trim();
        if (ColorRx.IsMatch(t)) return ClipKind.Color;
        if (!t.Contains('\n') && LinkRx.IsMatch(t)) return ClipKind.Link;
        if (LooksLikeCode(t)) return ClipKind.Code;
        if (t.Length < 160 && AddressRx.IsMatch(t)) return ClipKind.Address;
        return ClipKind.Text;
    }

    private static bool IsSecret(string text)
    {
        string t = text.Trim();
        if (t.Length == 0 || t.Length > 300) return false;
        if (KeyRx.IsMatch(t)) return true;
        return !t.Contains(' ') && t.Length is >= 10 and <= 64 && !t.Contains('\n') && !LinkRx.IsMatch(t)
            && t.Any(char.IsLower) && t.Any(char.IsUpper) && t.Any(char.IsDigit) && t.Any(c => !char.IsLetterOrDigit(c));
    }

    private static bool LooksLikeCode(string t)
    {
        int lines = t.Count(c => c == '\n') + 1;
        int marks = t.Count(c => c is '{' or '}' or ';' or '=' or '(' or ')' or '<' or '>');
        return CodeRx.IsMatch(t) || (lines >= 2 && marks >= Math.Max(4, t.Length / 40));
    }

    private static readonly Regex ColorRx = new(@"^(#[0-9a-fA-F]{3}([0-9a-fA-F]{3}([0-9a-fA-F]{2})?)?|rgba?\(\s*\d{1,3}\s*,\s*\d{1,3}\s*,\s*\d{1,3}\s*(,\s*[\d.]+\s*)?\)|hsla?\([^)]*\))$");
    private static readonly Regex LinkRx = new(@"^(https?://|www\.)\S+$|^[\w-]+(\.[\w-]+)+/\S*$", RegexOptions.IgnoreCase);
    private static readonly Regex CodeRx = new(@"^\s*(using |import |from \S+ import|function |const |let |var |def |class |public |private |#include|<\?php|SELECT |<[a-z]+[ >])", RegexOptions.Multiline);
    private static readonly Regex AddressRx = new(@"(\b\d{5}\s+\p{Lu}\p{L}+)|(\p{L}+(straße|strasse|str\.|weg|gasse|platz|allee|ring)\s+\d+)|(\d+\s+\p{L}+\s+(street|st\.|avenue|ave|road|rd)\b)", RegexOptions.IgnoreCase);
    private static readonly Regex KeyRx = new(@"^(sk-[A-Za-z0-9_-]{20,}|sk-ant-[A-Za-z0-9_-]{20,}|gh[pousr]_[A-Za-z0-9]{30,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z_-]{35}|xox[abposr]-[A-Za-z0-9-]{10,}|eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]+|-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*)$");

    [DllImport("user32.dll")] private static extern bool AddClipboardFormatListener(nint h);
    [DllImport("user32.dll")] private static extern bool RemoveClipboardFormatListener(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormatW(string name);
    [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint f);
    [DllImport("user32.dll")] private static extern nint GetClipboardOwner();
}
