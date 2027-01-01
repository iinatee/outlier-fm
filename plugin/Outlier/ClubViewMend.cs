using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// A tile that stays up while some of its boxes change (Bx.Mends, BxMend): what is new is made out of sight, a few at a time, and then all of it is put right in one frame: what moved is moved, what
// is new is shown, what is no more goes. A tile whose frame or rows are others is made again as a whole, as any other.
internal sealed partial class ClubView
{
    private sealed class Mend { public Tile T; public Bx To; public string Sig; public int Row = -1; public readonly Queue<BxMend.Op> Adds = new(); public readonly List<BxMend.Op> Ops = new(); public readonly List<Bx> Rows = new(); public readonly List<Bx> New = new(); }
    private readonly List<Mend> _mending = new();

    private Bx RowOf(Tile t, Later l, int i) { var r = l.List.Row(i); r.Mends = t.Src is { Mends: true }; if (r.Mends) { while (l.Done.Count <= i) l.Done.Add(null); l.Done[i] = r; } return r; }

    // True: seen to, here or by what is already going on
    private bool Mended(Bx b, string sig)
    {
        int at = _mending.FindIndex(m => m.T.Key == b.Key); if (at >= 0) { if (_mending[at].Sig == sig) { Turn(_mending[at].T, b, true); return true; } Undo(_mending[at]); _mending.RemoveAt(at); }
        if (!b.Mends || _making.Exists(m => m.Key == b.Key) || !_shown.TryGetValue(b.Key, out var t) || t.Sig == sig || t.Src is not { Mends: true } was || t.Lazy.Count != 1 || b.Kids?.Exists(k => k.Scrolls) != true) return false;
        if (!t.Sig.StartsWith(Theme.Version + "[", StringComparison.Ordinal)) return false;
        var m = new Mend { T = t, To = b, Sig = sig }; if (!BxMend.Whole(was, b, m.Ops)) return false;
        Later_(m, 0); _mending.Add(m); Turn(t, b, true); return true;
    }
    private static void Later_(Mend m, int from) { for (int i = from; i < m.Ops.Count; i++) if (m.Ops[i].What == BxMend.Kind.Add) m.Adds.Enqueue(m.Ops[i]); }

    private bool Mending(long until)
    {
        BlackBox.Made(_part);
        while (_mending.Count > 0)
        {
            var m = _mending[0];
            // whatever goes wrong here costs the list a making anew, never the page
            try { if (!Mend1(m, until)) return false; _mending.Remove(m); }
            catch (Exception e) { if (_faults++ < 5) Out.Line($"{_part}: {m.T.Key} could not be changed in place, made anew: {Hover.FirstLine(e.Message)}"); _mending.Remove(m); try { Undo(m); } catch { } Anew(m.To, m.Sig); }
        }
        return true;
    }
    private static int _faults;

    // False: no more time in this frame
    private bool Mend1(Mend m, long until)
    {
        var t = m.T; var l = t.Lazy[0]; var list = m.To.Kids.Find(k => k.Scrolls);
        while (true)
        {
            if (m.Adds.Count > 0)
            {
                var op = m.Adds.Dequeue(); var into = (VisualElement)op.In.Made; m.New.Add(op.Now); if (op.Now.Apart) Put(t, into, op.Now); else Make(t, into, op.Now);
                var e = (VisualElement)op.Now.Made; e.style.display = DisplayStyle.None; if (op.After?.Made is VisualElement under) e.PlaceInFront(under); else e.SendToBack();
            }
            else if (m.Row + 1 < l.Next)
            {
                int i = ++m.Row, from = m.Ops.Count; var was = i < l.Done.Count ? l.Done[i] : null; var now = list.Row(i); now.Mends = true;
                if (was == null || !BxMend.Whole(was, now, m.Ops)) { Undo(m); Anew(m.To, m.Sig); return true; }
                m.Rows.Add(now); Later_(m, from);
            }
            else break;
            if (Stopwatch.GetTimestamp() >= until) return false;
        }
        Commit(m, l, list); return true;
    }

    private void Commit(Mend m, Later l, Bx list)
    {
        var t = m.T;
        foreach (var op in m.Ops)
        {
            if (op.What == BxMend.Kind.Add) { ((VisualElement)op.Now.Made).style.display = DisplayStyle.Flex; continue; }
            var e = (VisualElement)op.Was.Made;
            if (op.What == BxMend.Kind.Remove) { if (op.Was.Part is Tile q) { t.Parts.Remove(q); Drop(q); } else e.RemoveFromHierarchy(); continue; }
            var s = e.style; if (op.Was.X != op.Now.X) s.left = op.Now.X; if (op.Was.Y != op.Now.Y) s.top = op.Now.Y; if (op.What == BxMend.Kind.Move) continue;
            if (op.Was.W != op.Now.W) s.width = op.Now.W; if (op.Was.H != op.Now.H) s.height = op.Now.H; if (op.Now.Act != null) (t.Buttons.Find(b => b.Is(e)) ?? t.Parts.Select(q => q.Buttons.Find(b => b.Is(e))).FirstOrDefault(b => b != null))?.Size(op.Now.W, op.Now.H);
        }
        l.List = list; l.Done.Clear(); l.Done.AddRange(m.Rows); t.Src = m.To; t.Sig = m.Sig;
    }

    // What was made for it goes again, and the tile stands as it stood
    private void Undo(Mend m) { foreach (var b in m.New) { if (b.Part is Tile q) { m.T.Parts.Remove(q); Drop(q); } else ((VisualElement)b.Made)?.RemoveFromHierarchy(); } m.New.Clear(); m.Adds.Clear(); }
    private void Leave(Tile t) { int i = _mending.FindIndex(m => ReferenceEquals(m.T, t)); if (i < 0) return; var m = _mending[i]; _mending.RemoveAt(i); Undo(m); }

    // A box of a tile: as a part of its own, made at once with all that is in it, where it may go on its own
    private void Put(Tile t, VisualElement into, Bx b)
    {
        if (!b.Apart) { Make(t, into, b); return; }
        var q = new Tile { Key = t.Key, Sig = "part", Src = b }; b.Part = q; q.Left.Enqueue((into, b)); while (q.Left.Count > 0) { var (on, k) = q.Left.Dequeue(); Make(q, on, k); } q.El = (VisualElement)b.Made; t.Parts.Add(q);
    }

    // ---- a column taken by its heading and put somewhere else

    private ColumnDrag _drag;
    private void Carried() => _drag ??= new ColumnDrag(Root, _part, Strip, a => _do(a));
    private ColumnDrag.Strip Strip(Vector2 at)
    {
        if (_shown.ContainsKey("menu")) return null;
        foreach (var t in _shown.Values)
        {
            if (t.Gone || t.Src is not { Grips: { } g } b || t.El?.panel == null) continue; var o = t.El.worldBound; float y = o.y + b.GripY; if (at.y < y || at.y >= y + b.GripH || at.x < o.x || at.x >= o.xMax) continue;
            float foot = Math.Max(o.yMax, y + b.GripH); foreach (var (key, q) in _shown) if (t.Key == "heads" && key.StartsWith("row", StringComparison.Ordinal) && q.El?.panel != null) foot = Math.Max(foot, q.El.worldBound.yMax);      // (a league table's rows are tiles of their own)
            return new() { Grips = g, X = o.x, Top = y, Bottom = y + b.GripH, Foot = foot };
        }
        return null;
    }
}
