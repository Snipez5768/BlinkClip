// Nimmt docs/praesentation Bild für Bild auf, mit Edge ohne Fenster und dem Video-Encoder von Windows.
//   dotnet run -c Release -- png   <seite?abfrage> <t> <breite> <höhe> <faktor> <ziel.png>
//   dotnet run -c Release -- sheet <szene> <spalten> <ziel.png> <t1> <t2> …
//   dotnet run -c Release -- mp4   <szene> <fps> <faktor> <mbit> <ziel.mp4>
//   dotnet run -c Release -- webp  <szene> <fps> <qualität> <ziel.webp>
//   dotnet run -c Release -- frames <film.mp4> <ziel.png> <t1> <t2> …
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

// also for the threads of the encoder: seek(1,5) would mean seek(1)
CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
string root = AppContext.BaseDirectory;
while (!File.Exists(Path.Combine(root, "BlinkClip.csproj"))) root = Path.GetDirectoryName(root) ?? throw new("BlinkClip.csproj nicht gefunden");
string pages = new Uri(Path.Combine(root, "docs", "praesentation")).AbsoluteUri + "/";
await using var edge = await Edge.Start();

switch (args[0])
{
    case "png":
        await edge.Size(int.Parse(args[3]), int.Parse(args[4]), double.Parse(args[5]));
        await edge.Open(args[1].StartsWith("file:") ? args[1] : pages + args[1]);
        await edge.Eval($"typeof seek=='function'&&seek({args[2]})");
        File.WriteAllBytes(args[6], await edge.Shot());
        break;
    case "sheet":
    {
        await Scene(args[1], .5);
        int cols = int.Parse(args[2]);
        var ts = args[4..];
        var shots = new List<byte[]>();
        foreach (string t in ts) { await edge.Eval($"seek({t})"); shots.Add(await edge.Shot()); }
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
            for (int i = 0; i < ts.Length; i++) dc.DrawImage(Decode(shots[i]), new Rect(i % cols * 644, i / cols * 364, 640, 360));
        var rt = new RenderTargetBitmap(cols * 644, (ts.Length + cols - 1) / cols * 364, 96, 96, PixelFormats.Pbgra32);
        rt.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rt));
        using var f = File.Create(args[3]);
        enc.Save(f);
        break;
    }
    case "mp4":
    {
        int fps = int.Parse(args[2]);
        double k = double.Parse(args[3]);
        // several Edges draw ahead, the encoder takes the pictures in order
        var pool = new List<Edge> { edge };
        pool.AddRange(await Task.WhenAll(Enumerable.Range(1, Math.Clamp(Environment.ProcessorCount / 3, 1, 4)).Select(_ => Edge.Start())));
        double dur = (await Task.WhenAll(pool.Select(e => Scene(args[1], k, e))))[0];
        uint w = (uint)(1280 * k), h = (uint)(720 * k);
        int n = 0, total = (int)Math.Round(dur * fps);
        var ahead = new Dictionary<int, Task<byte[]>>();
        var last = new Task[pool.Count];
        int next = 0;
        async Task<byte[]> Draw(int i, Task? before)
        {
            if (before != null) await before;
            var e = pool[i % pool.Count];
            await e.Eval(FormattableString.Invariant($"seek({i / (double)fps:0.#####})"));
            var jpg = await e.Shot("jpeg");
            return await Task.Run(() =>
            {
                return Nv12(Pixels(jpg, out int pw, out int ph), pw, ph);
            });
        }
        var desc = new VideoStreamDescriptor(VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Nv12, w, h));
        desc.EncodingProperties.FrameRate.Numerator = (uint)fps;
        desc.EncodingProperties.FrameRate.Denominator = 1;
        var src = new MediaStreamSource(desc) { BufferTime = TimeSpan.Zero, Duration = TimeSpan.FromSeconds(total / (double)fps) };
        src.Starting += (_, e) => e.Request.SetActualStartPosition(TimeSpan.Zero);
        Exception? bad = null;
        src.SampleRequested += async (_, e) =>
        {
            if (n >= total || bad != null) return;      // no sample = the end
            var d = e.Request.GetDeferral();
            try
            {
                double t = n / (double)fps;
                for (; next < total && next < n + pool.Count * 2; next++) { var job = Draw(next, last[next % pool.Count]); last[next % pool.Count] = job; ahead[next] = job; }
                ahead.Remove(n, out var mine);
                var px = await mine!;
                var s = MediaStreamSample.CreateFromBuffer(px.AsBuffer(), TimeSpan.FromSeconds(t));
                s.Duration = TimeSpan.FromSeconds(1.0 / fps);
                e.Request.Sample = s;
                if (++n % 120 == 0) Console.WriteLine($"{args[1]} {n}/{total}");
            }
            catch (Exception x) { bad = x; }
            finally { d.Complete(); }
        };
        var prof = Mp4(w, h, fps, double.Parse(args[4]));
        string part = Path.GetFullPath(args[5]);
        await using (var file = new FileStream(part, FileMode.Create, FileAccess.ReadWrite))
        {
            var r = await new MediaTranscoder { HardwareAccelerationEnabled = false }.PrepareMediaStreamSourceTranscodeAsync(src, file.AsRandomAccessStream(), prof);
            if (!r.CanTranscode) throw new("Encoder: " + r.FailureReason);
            await r.TranscodeAsync();
        }
        foreach (var e in pool.Skip(1)) await e.DisposeAsync();
        if (bad != null) throw bad;
        Console.WriteLine($"{args[5]}: {n} Bilder, {new FileInfo(part).Length / 1024} KB");
        break;
    }
    case "frames":
    {
        // reads pictures back out of a finished video, with the decoder of Windows
        var film = new Windows.Media.Editing.MediaComposition();
        film.Clips.Add(await Windows.Media.Editing.MediaClip.CreateFromFileAsync(await Windows.Storage.StorageFile.GetFileFromPathAsync(Path.GetFullPath(args[1]))));
        var pics = new List<BitmapSource>();
        foreach (string t in args[3..])
        {
            using var s = (await film.GetThumbnailAsync(TimeSpan.FromSeconds(double.Parse(t)), 640, 360, Windows.Media.Editing.VideoFramePrecision.NearestFrame)).AsStreamForRead();
            using var m = new MemoryStream();
            await s.CopyToAsync(m);
            pics.Add(Decode(m.ToArray()));
        }
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen()) for (int i = 0; i < pics.Count; i++) dc.DrawImage(pics[i], new Rect(i % 4 * 484, i / 4 * 274, 480, 270));
        var rt = new RenderTargetBitmap(4 * 484, (pics.Count + 3) / 4 * 274, 96, 96, PixelFormats.Pbgra32);
        rt.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rt));
        using var f = File.Create(args[2]);
        enc.Save(f);
        break;
    }
    case "webp":
    {
        int fps = int.Parse(args[2]), q = int.Parse(args[3]);
        var pool = new List<Edge> { edge };
        pool.AddRange(await Task.WhenAll(Enumerable.Range(1, Math.Clamp(Environment.ProcessorCount / 3, 1, 4)).Select(_ => Edge.Start())));
        double dur = (await Task.WhenAll(pool.Select(e => Scene(args[1], 1, e))))[0];
        int total = (int)Math.Round(dur * fps);
        async Task Share(int count, Func<Edge, int, Task> job) { int next = -1; await Task.WhenAll(pool.Select(async e => { for (int i; (i = Interlocked.Increment(ref next)) < count;) await job(e, i); })); }
        var pngs = new byte[total][];
        await Share(total, async (e, i) => { await e.Eval(FormattableString.Invariant($"seek({i / (double)fps:0.#####})")); pngs[i] = await e.Shot(); });
        // only what changed goes into the file
        var frames = new List<(int X, int Y, int W, int H, int From, byte[] Data)>();
        byte[]? old = null;
        for (int i = 0; i < total; i++)
        {
            var px = Pixels(pngs[i], out int w, out int h);
            var (x0, y0, x1, y1) = old == null ? (0, 0, w, h) : Changed(px, old, w, h);
            if (x1 <= x0) continue;
            x0 &= ~1; y0 &= ~1;
            old = px;
            frames.Add((x0, y0, x1 - x0, y1 - y0, i, []));
        }
        await Share(frames.Count, async (e, i) => { var f = frames[i]; f.Data = await e.ToWebP(pngs[f.From], q, f.X, f.Y, f.W, f.H); frames[i] = f; });
        foreach (var e in pool.Skip(1)) await e.DisposeAsync();
        WebP.Write(args[4], 1280, 720, frames.Select((f, i) => (f.X, f.Y, f.W, f.H, ((i + 1 < frames.Count ? frames[i + 1].From : total) * 1000 / fps) - f.From * 1000 / fps, f.Data)));
        Console.WriteLine($"{args[4]}: {frames.Count} Bilder, {new FileInfo(args[4]).Length / 1024} KB");
        break;
    }
}

static MediaEncodingProfile Mp4(uint w, uint h, int fps, double mbit)
{
    var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
    p.Audio = null;
    p.Video.Width = w; p.Video.Height = h;
    p.Video.FrameRate.Numerator = (uint)fps; p.Video.FrameRate.Denominator = 1;
    p.Video.Bitrate = (uint)(mbit * 1e6);
    p.Video.ProfileId = H264ProfileIds.High;
    return p;
}

async Task<double> Scene(string name, double k, Edge? on = null)
{
    var e = on ?? edge;
    await e.Size(1280, 720, k);
    await e.Open(pages + "buehne.html?still&s=" + name);
    return (await e.Eval("window.dur"))!.GetValue<double>();
}

/// <summary>BGRA to NV12 (BT.709, limited range), what H.264 encoders take</summary>
static byte[] Nv12(byte[] px, int w, int h)
{
    var o = new byte[w * h * 3 / 2];
    Parallel.For(0, h, y =>
    {
        for (int x = 0, p = y * w * 4; x < w; x++, p += 4) o[y * w + x] = (byte)(16.5 + .0620 * px[p] + .6142 * px[p + 1] + .1826 * px[p + 2]);
        if (y % 2 == 1) return;
        for (int x = 0; x < w; x += 2)
        {
            int p = (y * w + x) * 4, q = p + w * 4;
            double b = (px[p] + px[p + 4] + px[q] + px[q + 4]) / 4.0, g = (px[p + 1] + px[p + 5] + px[q + 1] + px[q + 5]) / 4.0, r = (px[p + 2] + px[p + 6] + px[q + 2] + px[q + 6]) / 4.0;
            int c = w * h + y / 2 * w + x;
            o[c] = (byte)(128.5 - .1006 * r - .3386 * g + .4392 * b);
            o[c + 1] = (byte)(128.5 + .4392 * r - .3989 * g - .0403 * b);
        }
    });
    return o;
}

static (int X0, int Y0, int X1, int Y1) Changed(byte[] px, byte[] old, int w, int h)
{
    int x0 = w, y0 = h, x1 = 0, y1 = 0;
    for (int y = 0; y < h; y++)
    {
        var a = px.AsSpan(y * w * 4, w * 4);
        var b = old.AsSpan(y * w * 4, w * 4);
        int l = a.CommonPrefixLength(b);
        if (l == w * 4) continue;
        int r = w * 4 - 1;
        while (a[r] == b[r]) r--;
        x0 = Math.Min(x0, l / 4); x1 = Math.Max(x1, r / 4 + 1); y0 = Math.Min(y0, y); y1 = y + 1;
    }
    return (x0, y0, x1, y1);
}

static BitmapSource Decode(byte[] png)
{
    var f = BitmapDecoder.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
    var c = new FormatConvertedBitmap(f, PixelFormats.Bgr32, null, 0);
    c.Freeze();
    return c;
}

static byte[] Pixels(byte[] png, out int w, out int h)
{
    var b = Decode(png);
    w = b.PixelWidth; h = b.PixelHeight;
    var px = new byte[w * h * 4];
    b.CopyPixels(px, w * 4, 0);
    return px;
}

/// <summary>animated WebP: the single pictures come from Edge, this only puts them into one file</summary>
static class WebP
{
    public static void Write(string path, int w, int h, IEnumerable<(int X, int Y, int W, int H, int Ms, byte[] Data)> frames)
    {
        using var m = new MemoryStream();
        void N(Stream s, int v, int bytes) { for (int i = 0; i < bytes; i++) s.WriteByte((byte)(v >> 8 * i)); }
        void Chunk(Stream s, string id, byte[] d) { s.Write(Encoding.ASCII.GetBytes(id)); N(s, d.Length, 4); s.Write(d); if (d.Length % 2 == 1) s.WriteByte(0); }
        byte[] Make(Action<MemoryStream> a) { using var x = new MemoryStream(); a(x); return x.ToArray(); }
        m.Write("WEBP"u8);
        Chunk(m, "VP8X", Make(x => { N(x, 2, 4); N(x, w - 1, 3); N(x, h - 1, 3); }));
        Chunk(m, "ANIM", Make(x => { N(x, unchecked((int)0xFF000000), 4); N(x, 0, 2); }));
        foreach (var f in frames)
            Chunk(m, "ANMF", Make(x =>
            {
                N(x, f.X / 2, 3); N(x, f.Y / 2, 3); N(x, f.W - 1, 3); N(x, f.H - 1, 3); N(x, f.Ms, 3); N(x, 2, 1);
                for (int p = 12; p + 8 <= f.Data.Length;)
                {
                    string id = Encoding.ASCII.GetString(f.Data, p, 4);
                    int len = BitConverter.ToInt32(f.Data, p + 4);
                    if (id is "VP8 " or "VP8L" or "ALPH") Chunk(x, id, f.Data[(p + 8)..(p + 8 + len)]);
                    p += 8 + len + len % 2;
                }
            }));
        using var o = File.Create(path);
        o.Write("RIFF"u8); N(o, (int)m.Length, 4);
        m.WriteTo(o);
    }
}

/// <summary>Edge without a window, with its own empty profile, driven over the DevTools protocol</summary>
sealed class Edge : IAsyncDisposable
{
    private readonly ClientWebSocket _ws = new();
    private Process _p = null!;
    private string _dir = "";
    private int _id;
    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    public static async Task<Edge> Start()
    {
        var e = new Edge { _dir = Path.Combine(Path.GetTempPath(), "blinkclip-render-" + Guid.NewGuid().ToString("N")) };
        string exe = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }.Select(f => Path.Combine(Environment.GetFolderPath(f), @"Microsoft\Edge\Application\msedge.exe")).First(File.Exists);
        e._p = Process.Start(new ProcessStartInfo(exe, $"--headless=new --remote-debugging-port=0 --user-data-dir=\"{e._dir}\" --no-first-run --hide-scrollbars --force-color-profile=srgb --allow-file-access-from-files about:blank") { UseShellExecute = false, RedirectStandardError = true })!;
        e._p.ErrorDataReceived += (_, _) => { };
        e._p.BeginErrorReadLine();
        string port = Path.Combine(e._dir, "DevToolsActivePort");
        for (int i = 0; i < 100 && !File.Exists(port); i++) await Task.Delay(100);
        await Task.Delay(200);
        using var http = new HttpClient();
        var list = JsonNode.Parse(await http.GetStringAsync($"http://127.0.0.1:{File.ReadLines(port).First()}/json"))!.AsArray();
        await e._ws.ConnectAsync(new Uri(list.First(x => (string?)x!["type"] == "page")!["webSocketDebuggerUrl"]!.GetValue<string>()), default);
        return e;
    }

    public async Task<JsonNode> Call(string method, object? args = null)
    {
        int id = ++_id;
        await _ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { id, method, @params = args ?? new { } }, Json), WebSocketMessageType.Text, true, default);
        var buf = new byte[1 << 20];
        while (true)
        {
            using var m = new MemoryStream();
            WebSocketReceiveResult r;
            do { r = await _ws.ReceiveAsync(buf, default); m.Write(buf, 0, r.Count); } while (!r.EndOfMessage);
            var n = JsonNode.Parse(m.ToArray())!;
            if ((int?)n["id"] != id) continue;
            if (n["error"] != null) throw new(method + ": " + n["error"]);
            return n["result"]!;
        }
    }

    public Task Size(int w, int h, double k) => Call("Emulation.setDeviceMetricsOverride", new { width = w, height = h, deviceScaleFactor = k, mobile = false });

    public async Task Open(string url)
    {
        await Call("Page.navigate", new { url });
        for (int i = 0; i < 100; i++) { await Task.Delay(50); if ((string?)await Eval("location.href=='about:blank'?'':document.readyState") == "complete") break; }
        await Eval("document.fonts.ready.then(()=>1)");
    }

    public async Task<JsonNode?> Eval(string js)
    {
        var r = await Call("Runtime.evaluate", new { expression = js, awaitPromise = true, returnByValue = true });
        if (r["exceptionDetails"] is { } x) throw new(x["exception"]?["description"]?.ToString() ?? x.ToString());
        return r["result"]!["value"];
    }

    public async Task<byte[]> Shot(string format = "png") => Convert.FromBase64String((string)(await Call("Page.captureScreenshot", new { format, quality = format == "png" ? (int?)null : 96, optimizeForSpeed = true }))["data"]!);

    /// <summary>cuts a piece out of a picture and packs it as WebP, in the page itself</summary>
    public async Task<byte[]> ToWebP(byte[] png, int quality, int x, int y, int w, int h) => Convert.FromBase64String((string)(await Eval($$"""
        (async () => {
          const b = await createImageBitmap(await (await fetch('data:image/png;base64,{{Convert.ToBase64String(png)}}')).blob());
          const c = new OffscreenCanvas({{w}}, {{h}}); c.getContext('2d').drawImage(b, -{{x}}, -{{y}});
          const a = new Uint8Array(await (await c.convertToBlob({ type: 'image/webp', quality: {{quality}} / 100 })).arrayBuffer());
          let s = ''; for (let i = 0; i < a.length; i += 32768) s += String.fromCharCode(...a.subarray(i, i + 32768));
          return btoa(s);
        })()
        """))!);

    public async ValueTask DisposeAsync()
    {
        try { await Call("Browser.close"); } catch { }
        if (!_p.WaitForExit(4000)) _p.Kill(true);
        for (int i = 0; i < 10; i++) try { Directory.Delete(_dir, true); break; } catch { await Task.Delay(300); }
    }
}
