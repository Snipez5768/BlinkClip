using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using BlinkClip.Ui;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Shot;

/// <summary>
/// „Auswählen“ (V): everything drawn can be picked again. A click picks one object, Umschalt or Strg adds or drops one, a
/// frame pulled over the picture picks all it touches, Strg + A everything. The tool bar then shows the colours, sizes and
/// opacity of the picked objects (and changes them), and the bin; Entf deletes too. Dragging moves them, Esc lets go.
/// A change is one more step (EditOp) that puts something else in the place of earlier ones, so Rückgängig stays exact.
/// </summary>
internal sealed partial class ShotEditor
{
    /// <summary>other versions of earlier objects (by their step number); null: deleted. Key: steps of one drag become one</summary>
    private sealed record EditOp(Dictionary<int, Op?> To, object? Key) : Op;

    private enum Ink { Line, LineA, Size, Fill, FillA }
    private enum SelDrag { None, Move, Band }

    private sealed record Outline(Geometry G, Pen P, bool Solid, Rect Box);

    private List<int> _sel = [];
    private bool _selInk;                          // something with a colour is picked (not only pixels)
    private Tool _selFace = Tool.Pen;
    private SelDrag _selDrag;
    private int _hover = -1, _hit = -1;
    private Point _grab, _last;
    private Rect _band;
    private List<int> _touched = [];               // what the frame touches right now
    private Dictionary<int, Op?>? _draft;          // while moving: the objects where the mouse has them
    private object? _dragKey;
    private (int Color, int Size, int Fill, double StrokeA, double FillA, double InkA, int LC, int LS, int LF, double LSA, double LFA, double LIA)? _ownInk;
    private readonly Dictionary<int, FrameworkElement> _els = [];
    private readonly Canvas _selLayer = new() { IsHitTestVisible = false };
    private readonly ConditionalWeakTable<Op, Outline> _outlines = [];
    private static readonly SolidColorBrush BandFill = B("#240A84FF"), SelHalo = B("#B3FFFFFF"), HoverLine = B("#990A84FF");

    /// <summary>which kind of tool the bar stands for: the chosen one, or the kind of the picked objects</summary>
    private Tool Face => _tool == Tool.Select ? _selFace : _tool;

    // ------------------------------------------------------------------ the objects

    /// <summary>what is to be seen now, bottom to top: every drawn object in its latest version</summary>
    private List<(int Id, Op Op)> Scene()
    {
        var l = new List<(int Id, Op Op)>();
        int n = 0;
        foreach (var op in Applied)
        {
            if (op is EditOp e)
                for (int j = l.Count - 1; j >= 0; j--)
                {
                    if (!e.To.TryGetValue(l[j].Id, out var to)) continue;
                    if (to == null) l.RemoveAt(j); else l[j] = (l[j].Id, to);
                }
            else if (op is not CropOp) l.Add((n, op));
            n++;
        }
        return l;
    }

    /// <summary>the line or area of an object, for the mouse and for the frame around it</summary>
    private Outline OutlineOf(Op op) => _outlines.GetValue(op, static o =>
    {
        Geometry g;
        double w = 0;
        bool solid = true;
        var cap = PenLineCap.Round;
        switch (o)
        {
            case StrokeOp s:
                g = ((Path)Build(s)!).Data;
                w = s.Marker ? s.W * 3.2 : s.W;
                solid = false;
                if (s.Marker) cap = PenLineCap.Square;
                break;
            case ShapeOp { Kind: Tool.Arrow } a:
                g = ArrowGeo(a.A, a.B, a.W);
                w = a.W;
                break;
            case ShapeOp s:
            {
                // the line of a shape lies inside its box
                var r = new Rect(s.A, s.B);
                w = Math.Min(s.W, Math.Max(.1, Math.Min(r.Width, r.Height)));
                if (r.Width > w && r.Height > w) r.Inflate(-w / 2, -w / 2);
                g = s.Kind == Tool.Ellipse ? new EllipseGeometry(r) : new RectangleGeometry(r);
                solid = s.F != null;
                break;
            }
            case TextOp t:
            {
                var el = Build(t)!;
                el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                g = new RectangleGeometry(new Rect(t.At, el.DesiredSize));
                break;
            }
            case NumOp n:
                g = new EllipseGeometry(n.At, n.D / 2, n.D / 2);
                break;
            case PixelOp p:
                g = new RectangleGeometry(new Rect(p.R.X, p.R.Y, p.R.Width, p.R.Height));
                break;
            default:
                g = Geometry.Empty;
                break;
        }
        var pen = new Pen(Brushes.Black, w) { StartLineCap = cap, EndLineCap = cap, LineJoin = PenLineJoin.Round };
        return new Outline(g, pen, solid, w > 0 ? g.GetRenderBounds(pen) : g.Bounds);
    });

    /// <summary>the topmost object under the mouse; inside an empty rectangle or circle that one, if nothing else is there</summary>
    private int HitAt(Point p)
    {
        double tol = 6 / _k;
        var all = Scene();
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var o = OutlineOf(all[i].Op);
            var near = o.P.Clone();
            near.Thickness += 2 * tol;
            if (o.Solid && o.G.FillContains(p) || o.G.StrokeContains(near, p)) return all[i].Id;
        }
        return all.Where(x => x.Op is ShapeOp && OutlineOf(x.Op).G.FillContains(p)).OrderBy(x => OutlineOf(x.Op).Box.Width * OutlineOf(x.Op).Box.Height).Select(x => x.Id).DefaultIfEmpty(-1).First();
    }

    private List<int> Touched(Rect band)
    {
        var g = new RectangleGeometry(band);
        return [.. Scene().Where(x =>
        {
            var o = OutlineOf(x.Op);
            if (!o.Box.IntersectsWith(band)) return false;
            if (band.Contains(o.Box) || o.P.Thickness <= 0) return true;
            return o.G.StrokeContainsWithDetail(o.P, g) != IntersectionDetail.Empty || o.Solid && o.G.FillContainsWithDetail(g) != IntersectionDetail.Empty;
        }).Select(x => x.Id)];
    }

    /// <summary>an object moved by d; a pixelated region covers what is now under it</summary>
    private Op Shifted(Op op, Vector d)
    {
        switch (op)
        {
            case StrokeOp s: return s with { Pts = [.. s.Pts.Select(p => p + d)] };
            case ShapeOp s: return s with { A = s.A + d, B = s.B + d };
            case TextOp t: return t with { At = t.At + d };
            case NumOp n: return n with { At = n.At + d };
            case PixelOp p:
            {
                var r = new Int32Rect(Math.Clamp(p.R.X + (int)Math.Round(d.X), 0, _iw - p.R.Width), Math.Clamp(p.R.Y + (int)Math.Round(d.Y), 0, _ih - p.R.Height), p.R.Width, p.R.Height);
                return r == p.R ? p : new PixelOp(r, Pixelate(r));
            }
            default: return op;
        }
    }

    // ------------------------------------------------------------------ picking

    /// <summary>picks these objects (none: lets go); the bar takes over their colours and gives the drawing colours back after</summary>
    private void Pick(IEnumerable<int> ids)
    {
        var list = ids.Distinct().ToList();
        if (list.SequenceEqual(_sel)) return;
        bool had = _sel.Count > 0, ink = _selInk;
        if (!had) KeepInk();
        _sel = list;
        _hover = -1;
        if (list.Count == 0)
        {
            GiveInkBack();
            CloseBar();
        }
        else
        {
            LoadInk();
            if (!_barOpen) OpenBar();
            else
            {
                DressPill();
                _act = !_selInk ? 0 : !ink ? 1 : _act == 2 && !IsShape(Face) ? 1 : _act;
            }
        }
        Paint();
        DrawSel();
    }

    private void KeepInk() => _ownInk = (_color, _size, _fill, _strokeA, _fillA, _inkA, _lastColor, _lastSize, _lastFill, _lastStrokeA, _lastFillA, _lastInkA);

    private void GiveInkBack()
    {
        if (_ownInk is not { } o) return;
        (_color, _size, _fill, _strokeA, _fillA, _inkA) = (o.Color, o.Size, o.Fill, o.StrokeA, o.FillA, o.InkA);
        (_lastColor, _lastSize, _lastFill, _lastStrokeA, _lastFillA, _lastInkA) = (o.LC, o.LS, o.LF, o.LSA, o.LFA, o.LIA);
        _ownInk = null;
        _selInk = false;
        _selFace = Tool.Pen;
    }

    /// <summary>the bar shows the object picked last (a rectangle or circle first, they have the most to set)</summary>
    private void LoadInk()
    {
        var ops = Scene().Where(x => _sel.Contains(x.Id)).OrderBy(x => _sel.IndexOf(x.Id)).Select(x => x.Op).Where(o => o is not PixelOp).ToList();
        var shape = ops.OfType<ShapeOp>().LastOrDefault(s => IsShape(s.Kind));
        _selInk = ops.Count > 0;
        _selFace = shape?.Kind ?? Tool.Pen;
        int Col(Color c) => Math.Max(0, Array.IndexOf(Colors, A(c, 1)));
        int Near(double[] all, double v) { int i = Array.FindIndex(all, x => Math.Abs(x - v * _k) < x * .2); return i; }
        switch (shape ?? ops.LastOrDefault())
        {
            case StrokeOp s: (_color, _size, _inkA) = (Col(s.C), Near(Widths, s.W), s.CA); break;
            case TextOp t: (_color, _size, _inkA) = (Col(t.C), Near(TextSizes, t.Size), Math.Round(t.C.A / 255.0, 2)); break;
            case NumOp n: (_color, _size, _inkA) = (Col(n.C), Near(TextSizes, n.D / 1.5), n.CA); break;
            case ShapeOp { Kind: Tool.Arrow } a: (_color, _size, _inkA) = (Col(a.C), Near(Widths, a.W), a.CA); break;
            case ShapeOp s:
                (_color, _size, _strokeA) = (Col(s.C), Near(Widths, s.W), s.CA);
                _fill = s.F is { } f ? Col(f) : -1;
                if (s.F != null) _fillA = s.FA;
                break;
        }
    }

    /// <summary>after a step, Rückgängig or Wiederholen: what is gone is no longer picked, the bar shows the new colours</summary>
    private void CheckSel()
    {
        if (_sel.Count == 0) return;
        var alive = Scene().Select(x => x.Id).ToHashSet();
        if (_sel.All(alive.Contains)) { LoadInk(); DrawSel(); }
        else Pick(_sel.Where(alive.Contains));
    }

    // ------------------------------------------------------------------ changing

    /// <summary>a colour, size or opacity was chosen in the bar: for the picked objects, otherwise for what is drawn next</summary>
    private void Inked(Ink what, object? key = null)
    {
        if (_tool != Tool.Select || _sel.Count == 0) { if (key == null) Paint(); else PaintShapeBar(); return; }
        Edit(op => (what, op) switch
        {
            (Ink.Line, StrokeOp s) => s with { C = Col },
            (Ink.Line, ShapeOp s) => s with { C = Col },
            (Ink.Line, TextOp t) => t with { C = Color.FromArgb(t.C.A, Col.R, Col.G, Col.B) },
            (Ink.Line, NumOp n) => n with { C = Col },
            (Ink.LineA, NumOp n) => n with { CA = LineA },
            (Ink.Size, NumOp n) => n with { D = NumSize },
            (Ink.LineA, StrokeOp s) => s with { CA = LineA },
            (Ink.LineA, ShapeOp s) => s with { CA = LineA },
            (Ink.LineA, TextOp t) => t with { C = A(t.C, LineA) },
            (Ink.Size, StrokeOp s) => s with { W = W },
            (Ink.Size, ShapeOp s) => s with { W = W },
            (Ink.Size, TextOp t) => t with { Size = TextSizes[_size] / _k },
            (Ink.Fill, ShapeOp s) when IsShape(s.Kind) => s with { F = _fill >= 0 ? Colors[_fill] : null, FA = s.F == null ? _fillA : s.FA },
            (Ink.FillA, ShapeOp { F: not null } s) => s with { FA = _fillA },
            _ => op,
        }, key);
    }

    /// <summary>⇄ for picked rectangles and circles: each swaps its own outline and fill</summary>
    private void SwapPicked() => Edit(op => op is ShapeOp s && IsShape(s.Kind)
        ? s with { C = s.F ?? Colors[4], CA = s.F != null ? s.FA : s.CA, F = s.C, FA = s.CA } : op);

    private void DeletePicked()
    {
        if (_selDrag == SelDrag.None) Edit(_ => null);
    }

    private void Edit(Func<Op, Op?> change, object? key = null)
    {
        var to = new Dictionary<int, Op?>();
        foreach (var (id, op) in Scene())
            if (_sel.Contains(id) && change(op) is var n && !Equals(n, op)) to[id] = n;
        if (to.Count == 0) { Paint(); return; }
        if (key != null && _done > 0 && _ops[_done - 1] is EditOp last && last.Key == key)
        {
            // still the same pull on the opacity: one step, not twenty
            foreach (var (id, op) in last.To) to.TryAdd(id, op);
            _ops.RemoveRange(_done - 1, _ops.Count - _done + 1);
            _done--;
        }
        Push(new EditOp(to, key));
    }

    // ------------------------------------------------------------------ the mouse and the keys

    private void SelDown(Point p, bool add)
    {
        _grab = _last = p = Clamp(p);
        _draft = null;
        _hit = HitAt(p);
        if (_hit < 0)
        {
            if (!add) Pick([]);
            _selDrag = SelDrag.Band;
            _band = new Rect(p, p);
        }
        else if (add) Pick(_sel.Contains(_hit) ? _sel.Where(i => i != _hit) : _sel.Append(_hit));
        else
        {
            if (!_sel.Contains(_hit)) Pick([_hit]);
            _selDrag = SelDrag.Move;
        }
        DrawSel();
    }

    private void SelMove(Point p)
    {
        if (_selDrag == SelDrag.None)
        {
            int h = HitAt(p);
            _host.Cursor = h >= 0 ? Cursors.SizeAll : Cursors.Arrow;
            if (h != _hover) { _hover = h; DrawSel(); }
            return;
        }
        // where the object was taken stays inside the picture, so it cannot get lost
        _last = p = Clamp(p);
        if (_selDrag == SelDrag.Band)
        {
            _band = new Rect(_grab, p);
            _touched = Touched(_band);
        }
        else
        {
            var d = p - _grab;
            if (_draft == null && d.Length < 3 / _k) return;
            _draft = Scene().Where(x => _sel.Contains(x.Id)).ToDictionary(x => x.Id, x => (Op?)Shifted(x.Op, d));
            foreach (var (id, op) in _draft)
            {
                int at = _paper.Children.IndexOf(_els[id]);
                _paper.Children.RemoveAt(at);
                _paper.Children.Insert(at, _els[id] = Build(op!)!);
            }
        }
        DrawSel();
    }

    private void SelUp()
    {
        var was = _selDrag;
        _selDrag = SelDrag.None;
        if (_host.IsMouseCaptured) _host.ReleaseMouseCapture();
        if (was == SelDrag.Band)
        {
            var t = _band.Width + _band.Height > 4 / _k ? _touched : [];
            _touched = [];
            Pick(_sel.Concat(t));
        }
        else if (was == SelDrag.Move)
        {
            if (_draft is { } d) { _draft = null; if (_last != _grab) Push(new EditOp(d, null)); else Rebuild(); }
            else if (_sel.Count > 1) Pick([_hit]);     // a plain click on one of several
        }
        DrawSel();
    }

    /// <summary>Esc or Rückgängig while the mouse still holds something: back to where it was</summary>
    private bool DropDrag()
    {
        if (_selDrag == SelDrag.None) return false;
        _selDrag = SelDrag.None;
        _draft = null;
        _touched = [];
        if (_host.IsMouseCaptured) _host.ReleaseMouseCapture();
        Rebuild();
        return true;
    }

    private bool SelKey(Key k, ModifierKeys mods)
    {
        if (mods == ModifierKeys.Control && k == System.Windows.Input.Key.A) { if (_selDrag == SelDrag.None) Pick(Scene().Select(x => x.Id)); return true; }
        if (mods != ModifierKeys.None) return false;
        if (k == System.Windows.Input.Key.Escape)
        {
            if (DropDrag()) return true;
            if (_sel.Count == 0) return false;
            Pick([]);
            return true;
        }
        if (k is System.Windows.Input.Key.Delete or System.Windows.Input.Key.Back) { if (_sel.Count > 0) DeletePicked(); return true; }
        return false;
    }

    // ------------------------------------------------------------------ the frames

    /// <summary>a blue frame around what is picked, a fine one around what is under the mouse, and the frame being pulled</summary>
    private void DrawSel()
    {
        _selLayer.Children.Clear();
        if (_tool != Tool.Select) return;
        var now = Scene().ToDictionary(x => x.Id, x => x.Op);
        void Frame(int id, bool on)
        {
            if (!now.TryGetValue(id, out var op)) return;
            if (_draft != null && _draft.TryGetValue(id, out var d) && d != null) op = d;
            var r = OutlineOf(op).Box;
            r.Inflate(5 / _k, 5 / _k);
            // the light line keeps it visible on a blue or dark picture
            if (on) Add(r, SelHalo, 3.2, null, 5);
            Add(r, on ? Blue : HoverLine, 1.6, null, 5);
        }
        void Add(Rect r, Brush line, double w, Brush? fill, double round)
        {
            var el = new Rectangle { Width = r.Width, Height = r.Height, RadiusX = round / _k, RadiusY = round / _k, Stroke = line, StrokeThickness = w / _k, Fill = fill };
            Canvas.SetLeft(el, r.X);
            Canvas.SetTop(el, r.Y);
            _selLayer.Children.Add(el);
        }
        foreach (int id in _sel.Union(_touched)) Frame(id, true);
        if (_hover >= 0 && !_sel.Contains(_hover)) Frame(_hover, false);
        if (_selDrag == SelDrag.Band) Add(_band, Blue, 1, BandFill, 0);
    }
}
