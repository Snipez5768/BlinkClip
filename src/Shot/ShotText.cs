using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace BlinkClip.Shot;

/// <summary>
/// Text recognition with Windows' own engine (Windows.Media.Ocr): runs on this PC, nothing leaves it, nothing is
/// written. The languages are the ones of the Windows profile (German, English …). Results are kept per picture.
/// </summary>
internal static class ShotText
{
    /// <summary>one word; Box in the picture's own pixels, Cuts: the left edges of its letters and the right edge of the last one</summary>
    public sealed record Word(string Text, Rect Box, double[] Cuts);
    public sealed record Line(string Text, Rect Box, IReadOnlyList<Word> Words);
    public sealed record Result(string Text, IReadOnlyList<Line> Lines);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, Task<Result>> Done = new();

    public static Task<Result> Read(BitmapSource img)
    {
        lock (Done)
        {
            if (Done.TryGetValue(img, out var t)) return t;
            t = Run(img);
            Done.Add(img, t);
            return t;
        }
    }

    /// <summary>
    /// The picture as the engine likes it: enlarged smoothly, grey, and dark text on light ground (light text on a
    /// dark theme is turned around, the engine reads that far worse).
    /// </summary>
    private static (byte[] Px, int W, int H) Prepare(byte[] a, int w, int h, double k)
    {
        var g = new byte[w * h];
        long sum = 0;
        for (int i = 0, j = 0; j < g.Length; i += 4, j++)
        {
            g[j] = (byte)((a[i] * 29 + a[i + 1] * 150 + a[i + 2] * 77) >> 8);
            sum += g[j];
        }
        if (sum / g.Length < 128) for (int j = 0; j < g.Length; j++) g[j] = (byte)(255 - g[j]);

        // bilinear enlargement
        int sw = Math.Max(1, (int)(w * k)), sh = Math.Max(1, (int)(h * k));
        var o = new byte[sw * sh * 4];
        for (int y = 0; y < sh; y++)
        {
            double fy = Math.Clamp((y + .5) / k - .5, 0, h - 1);
            int y0 = (int)fy, y1 = Math.Min(h - 1, y0 + 1);
            double dy = fy - y0;
            for (int x = 0; x < sw; x++)
            {
                double fx = Math.Clamp((x + .5) / k - .5, 0, w - 1);
                int x0 = (int)fx, x1 = Math.Min(w - 1, x0 + 1);
                double dx = fx - x0;
                double v = (g[y0 * w + x0] * (1 - dx) + g[y0 * w + x1] * dx) * (1 - dy) + (g[y1 * w + x0] * (1 - dx) + g[y1 * w + x1] * dx) * dy;
                int i = (y * sw + x) * 4;
                o[i] = o[i + 1] = o[i + 2] = (byte)v;
                o[i + 3] = 255;
            }
        }
        return (o, sw, sh);
    }

    private static readonly GlyphTypeface[] Faces = [.. new[] { "Segoe UI", "Arial", "Times New Roman" }.Select(n => new Typeface(n).TryGetGlyphTypeface(out var g) ? g : null).OfType<GlyphTypeface>()];

    /// <summary>
    /// The engine only says where a word is. Its letters: first a guess from the widths of the letters (as in some usual
    /// fonts, or all alike as in code – whichever fits the picture best), then each border moves to the emptiest
    /// column close by.
    /// </summary>
    private static double[] Cuts(byte[] px, int w, int h, string text, Rect box)
    {
        int n = text.Length, x0 = Math.Clamp((int)box.Left, 0, w - 1), x1 = Math.Clamp((int)Math.Ceiling(box.Right), x0 + 1, w), y0 = Math.Clamp((int)box.Top, 0, h - 1), y1 = Math.Clamp((int)Math.Ceiling(box.Bottom), y0 + 1, h);
        var all = new double[n + 1];
        all[0] = box.Left;
        all[n] = box.Right;
        if (n == 1) return all;

        // how much is written in each column: away from the most common grey, which is the ground
        var common = new int[32];
        for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) common[px[(y * w + x) * 4] >> 3]++;
        int ground = Array.IndexOf(common, common.Max()) * 8 + 4;
        var ink = new double[x1 - x0];
        for (int x = x0; x < x1; x++) for (int y = y0; y < y1; y++) ink[x - x0] += Math.Max(0, Math.Abs(px[(y * w + x) * 4] - ground) - 24);
        double top = Math.Max(1, ink.Max());

        (double[] At, double Cost) Try(Func<char, double> wide)
        {
            var ws = text.Select(wide).ToArray();
            double sum = ws.Sum(), per = (box.Right - box.Left) / sum, x = box.Left, cost = 0;
            var at = (double[])all.Clone();
            for (int i = 1; i < n; i++)
            {
                x += ws[i - 1] * per;
                double reach = Math.Max(1, .45 * Math.Min(ws[i - 1], ws[i]) * per), best = double.MaxValue;
                for (int c = (int)(x - reach); c <= x + reach; c++)
                {
                    if (c < x0 || c >= x1) continue;
                    double off = (c + .5 - x) / reach, v = ink[c - x0] / top + .3 * off * off;
                    if (v < best) (best, at[i]) = (v, c + .5);
                }
                if (best == double.MaxValue) (best, at[i]) = (1, x);
                at[i] = Math.Max(at[i], at[i - 1]);
                cost += best;
            }
            return (at, cost);
        }
        var alike = Try(_ => 1);
        double least = alike.Cost * 1.25;       // only code has letters of one width: it has to fit clearly better
        var take = alike.At;
        foreach (var face in Faces)
        {
            var (at, cost) = Try(c => face.CharacterToGlyphMap.TryGetValue(c, out var gl) ? Math.Max(.1, face.AdvanceWidths[gl]) : .55);
            if (cost < least) (least, take) = (cost, at);
        }
        return take;
    }

    private static async Task<Result> Run(BitmapSource img)
    {
        try
        {
            var engine = OcrEngine.TryCreateFromUserProfileLanguages()
                ?? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));
            if (engine == null) return new Result("", []);

            // small screen text reads much better enlarged (3 × for small cut-outs); the engine has a size limit
            int w = img.PixelWidth, h = img.PixelHeight;
            double k = Math.Max(w, h) < 1200 ? 3 : Math.Max(w, h) < 2400 ? 2 : 1;
            k = Math.Min(k, OcrEngine.MaxImageDimension / (double)Math.Max(w, h));
            // the pixels are read here (WPF pictures belong to their thread), the work runs beside it
            byte[] Pixels()
            {
                var src = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
                var raw = new byte[w * h * 4];
                src.CopyPixels(raw, w * 4, 0);
                return raw;
            }
            byte[]? mine = img.IsFrozen ? null : Pixels();
            var (px, sw, sh) = await Task.Run(() => Prepare(mine ?? Pixels(), w, h, k));

            using var sb = new SoftwareBitmap(BitmapPixelFormat.Bgra8, sw, sh, BitmapAlphaMode.Premultiplied);
            sb.CopyFromBuffer(px.AsBuffer());
            var r = await engine.RecognizeAsync(sb);

            // where the letters of each word begin: looked up in the picture
            var cuts = await Task.Run(() => r.Lines.SelectMany(l => l.Words).Select(x => (x.Text, x.BoundingRect)).ToList()
                .ConvertAll(x => Cuts(px, sw, sh, x.Text, new Rect(x.BoundingRect.X, x.BoundingRect.Y, x.BoundingRect.Width, x.BoundingRect.Height)).Select(c => c / k).ToArray()));
            int nth = 0;

            var lines = new List<Line>();
            foreach (var l in r.Lines)
            {
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = 0, y1 = 0;
                var words = new List<Word>();
                foreach (var word in l.Words)
                {
                    var b = word.BoundingRect;
                    x0 = Math.Min(x0, b.X); y0 = Math.Min(y0, b.Y);
                    x1 = Math.Max(x1, b.X + b.Width); y1 = Math.Max(y1, b.Y + b.Height);
                    words.Add(new Word(word.Text, new Rect(b.X / k, b.Y / k, b.Width / k, b.Height / k), cuts[nth++]));
                }
                if (x1 <= x0) continue;
                // the boxes in the picture's own pixels
                lines.Add(new Line(l.Text, new Rect(x0 / k, y0 / k, (x1 - x0) / k, (y1 - y0) / k), words));
            }
            Log.Line($"text recognition ({engine.RecognizerLanguage.LanguageTag}): {lines.Count} lines");
            return new Result(string.Join(Environment.NewLine, lines.Select(l => l.Text)), lines);
        }
        catch (Exception e)
        {
            Log.Line("text recognition: " + e.Message);
            return new Result("", []);
        }
    }
}
