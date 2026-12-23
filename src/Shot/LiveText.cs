using System.Windows;
using System.Windows.Input;

namespace BlinkClip.Shot;

/// <summary>
/// Marking the text in a picture letter by letter, like in a document – the same in „Anschauen“ and in the editor's
/// Textmodus. Drag marks letters, double click a word (dragging on goes by words), three clicks the line (by lines),
/// Umschalt + Klick up to there, Umschalt + arrows by letters, with Strg by words, Pos1 / Ende to the ends of the line.
/// A place is a number in <see cref="Full"/>: before its letter with that number.
/// </summary>
internal sealed class LiveText
{
    /// <summary>At: where it begins in the whole text; Cuts: the left edges of its letters and the right edge of the last one</summary>
    public sealed record Word(string Text, int Line, Rect R, double[] Cuts, int At) { public int End => At + Text.Length; }

    public readonly List<Word> Words = [];
    public string Full { get; private set; } = "";
    private int _a = -1, _b = -1, _unit, _lo0, _hi0;
    public bool Dragging { get; private set; }
    public bool Any => _a >= 0 && _a != _b;
    public int Lo => Math.Min(_a, _b);
    public int Hi => Math.Max(_a, _b);

    public void Load(IEnumerable<(string Text, int Line, Rect R, double[] Cuts)> words)
    {
        Words.Clear();
        Clear();
        var sb = new System.Text.StringBuilder();
        foreach (var w in words)
        {
            if (w.Text.Length == 0) continue;
            if (Words.Count > 0) sb.Append(w.Line == Words[^1].Line ? ' ' : '\n');
            Words.Add(new Word(w.Text, w.Line, w.R, w.Cuts, sb.Length));
            sb.Append(w.Text);
        }
        Full = sb.ToString();
    }

    public void Clear() { _a = _b = -1; Dragging = false; }
    public void All() { if (Words.Count > 0) (_a, _b) = (0, Full.Length); }
    public void Mark(int a, int b) => (_a, _b) = (a, b);

    /// <summary>the marked letters, or with nothing marked all of it</summary>
    public string Text => (Any ? Full[Lo..Hi] : Full).Replace("\n", Environment.NewLine);

    public bool Over(Point p, double near) => Words.Any(w => { var r = w.R; r.Inflate(4 * near, 3 * near); return r.Contains(p); });

    private int NearLine(Point p)
    {
        int line = -1;
        double best = double.MaxValue;
        foreach (var w in Words)
        {
            double d = p.Y < w.R.Top ? w.R.Top - p.Y : p.Y > w.R.Bottom ? p.Y - w.R.Bottom : 0;
            if (d < best - 1e-6) (best, line) = (d, w.Line);
        }
        return line;
    }

    private Word NearWord(Point p)
    {
        int line = NearLine(p);
        return Words.Where(w => w.Line == line).MinBy(w => p.X < w.R.Left ? w.R.Left - p.X : p.X > w.R.Right ? p.X - w.R.Right : 0)!;
    }

    /// <summary>the gap between two letters that is closest to the point, in the closest line</summary>
    public int Place(Point p)
    {
        var w = NearWord(p);
        int at = 0;
        for (int i = 1; i < w.Cuts.Length; i++) if (Math.Abs(w.Cuts[i] - p.X) < Math.Abs(w.Cuts[at] - p.X)) at = i;
        return w.At + at;
    }

    private (int Lo, int Hi) Unit(Point p)
    {
        if (_unit == 1) { int c = Place(p); return (c, c); }
        var w = NearWord(p);
        return _unit == 2 ? (w.At, w.End) : LineOf(w.Line);
    }

    private (int Lo, int Hi) LineOf(int line) => (Words.First(w => w.Line == line).At, Words.Last(w => w.Line == line).End);

    public void Down(Point p, int clicks, bool shift, double near)
    {
        if (Words.Count == 0) return;
        _unit = Math.Clamp(clicks, 1, 3);
        if (shift && _a >= 0) { _unit = 1; _b = Place(p); (_lo0, _hi0) = (_a, _a); Dragging = true; return; }
        if (clicks == 1 && !Over(p, near)) { Clear(); return; }
        (_lo0, _hi0) = Unit(p);
        (_a, _b) = (_lo0, _hi0);
        Dragging = true;
    }

    public void Drag(Point p)
    {
        if (!Dragging) return;
        var (lo, hi) = Unit(p);
        (_a, _b) = lo < _lo0 ? (_hi0, lo) : (_lo0, Math.Max(hi, _hi0));
    }

    public void Up() => Dragging = false;

    /// <summary>Umschalt + arrows, Pos1, Ende: moves the end of the marking</summary>
    public bool Key(Key k, ModifierKeys mods)
    {
        if (_a < 0 || !mods.HasFlag(ModifierKeys.Shift)) return false;
        bool word = mods.HasFlag(ModifierKeys.Control);
        int b = _b;
        switch (k)
        {
            case System.Windows.Input.Key.Left: b = word ? Words.LastOrDefault(w => w.At < _b)?.At ?? 0 : Math.Max(0, _b - 1); break;
            case System.Windows.Input.Key.Right: b = word ? Words.FirstOrDefault(w => w.End > _b)?.End ?? Full.Length : Math.Min(Full.Length, _b + 1); break;
            case System.Windows.Input.Key.Home: b = LineOf(At(_b).Line).Lo; break;
            case System.Windows.Input.Key.End: b = LineOf(At(_b).Line).Hi; break;
            default: return false;
        }
        _b = b;
        return true;
    }

    private Word At(int place) => Words.Last(w => w.At <= Math.Max(place, Words[0].At));

    /// <summary>one box per line over the letters from lo to hi, a little larger than they are</summary>
    public IEnumerable<Rect> Boxes(int lo, int hi, double padX, double padY)
    {
        for (int i = 0; i < Words.Count;)
        {
            int line = Words[i].Line;
            double top = double.MaxValue, bottom = 0, left = double.MaxValue, right = 0;
            bool open = false, close = false;
            for (; i < Words.Count && Words[i].Line == line; i++)
            {
                var w = Words[i];
                (top, bottom) = (Math.Min(top, w.R.Top), Math.Max(bottom, w.R.Bottom));
                int a = Math.Max(lo, w.At), b = Math.Min(hi, w.End);
                if (a >= b) continue;
                if (w.Cuts[a - w.At] < left) { left = w.Cuts[a - w.At]; open = a == w.At; }
                if (w.Cuts[b - w.At] > right) { right = w.Cuts[b - w.At]; close = b == w.End; }
            }
            if (right <= left) continue;
            // inside a word the edge lies exactly between the two letters
            if (open) left -= padX;
            if (close) right += padX;
            yield return new Rect(left, top - padY, right - left, bottom - top + 2 * padY);
        }
    }
}
