using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace BlinkClip;

/// <summary>a copied colour (#hex, rgb(), hsl()) read the way web pages mean it, and written in the other ways</summary>
internal static partial class CssColor
{
    public static Color? Parse(string s)
    {
        s = s.Trim();
        if (s.StartsWith('#'))
        {
            string h = s[1..];
            if (h.Length is 3) h = string.Concat(h.Select(c => $"{c}{c}"));
            if (h.Length is not (6 or 8) || !uint.TryParse(h, NumberStyles.HexNumber, null, out uint v)) return null;
            if (h.Length == 6) v = v << 8 | 0xFF;       // the last two are how opaque it is
            return Color.FromArgb((byte)v, (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8));
        }
        var n = Numbers().Matches(s).Select(m => (V: double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Pct: m.Groups[2].Value == "%")).ToArray();
        if (n.Length < 3) return null;
        byte a = n.Length > 3 ? (byte)Math.Round(Math.Clamp(n[3].Pct ? n[3].V / 100 : n[3].V, 0, 1) * 255) : (byte)255;
        if (s.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
        {
            byte C(int i) => (byte)Math.Round(Math.Clamp(n[i].Pct ? n[i].V * 2.55 : n[i].V, 0, 255));
            return Color.FromArgb(a, C(0), C(1), C(2));
        }
        if (!s.StartsWith("hsl", StringComparison.OrdinalIgnoreCase)) return null;
        double hue = ((n[0].V % 360) + 360) % 360, sat = Math.Clamp(n[1].V / 100, 0, 1), lig = Math.Clamp(n[2].V / 100, 0, 1);
        byte F(double k0) { double k = (k0 + hue / 30) % 12; return (byte)Math.Round((lig - sat * Math.Min(lig, 1 - lig) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1))) * 255); }
        return Color.FromArgb(a, F(0), F(8), F(4));
    }

    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}" + (c.A < 255 ? $"{c.A:X2}" : "");

    public static string Rgb(Color c) => c.A < 255
        ? string.Create(CultureInfo.InvariantCulture, $"rgba({c.R}, {c.G}, {c.B}, {c.A / 255.0:0.##})")
        : $"rgb({c.R}, {c.G}, {c.B})";

    [GeneratedRegex(@"(-?\d+(?:\.\d+)?|\.\d+)\s*(%?)")] private static partial Regex Numbers();
}
