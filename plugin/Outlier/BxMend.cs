using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace Outlier;

// What has to be done to boxes that are up for them to say what they are to say now (Bx.Mends; owner 1 Jan 2027: "List stutters when adding columns."): one that is the same but for its place is
// moved, one whose own box is the same gets its new size and is looked into, and only the rest is made. ClubView does it. No Unity types here (BxMendTests).
internal static class BxMend
{
    internal static string Sign(Bx b) { var s = new StringBuilder(4096); Sign(s, b); return s.ToString(); }
    private static string Same(Bx b) { var s = new StringBuilder(256); Sign(s, b, false); Whose(s, b); return s.ToString(); }
    internal static string Self(Bx b) { var s = new StringBuilder(128); Sign(s, b, false, false, true); if (b.Act?.On is { } on) s.Append(RuntimeHelpers.GetHashCode(on)); return s.ToString(); }
    // FM's own objects behind its buttons: read anew, a button is for the new one
    private static void Whose(StringBuilder s, Bx b) { if (b.Act?.On is { } on) s.Append('@').Append(RuntimeHelpers.GetHashCode(on)); if (b.Kids != null) foreach (var k in b.Kids) Whose(s, k); }

    internal enum Kind { Move, Size, Add, Remove }
    internal readonly record struct Op(Kind What, Bx Was, Bx Now, Bx In, Bx After);      // In: the box it is put into; After: the one it lies right over, null: under all

    // Can take another size as it stands: what is in it has no size worked out from its own
    private static bool Stretches(Bx b) => b.Face == null && b.Badge == null && b.Icon == null && b.Draw == null && b.Pic == null && b.Shirt == null && b.Art == null && b.Style == null && !b.Stars.Known && !b.Scrolls && !b.Plate;
    private static bool Plain(Bx b) => b.Kids == null && b.Act == null && b.Do == null && b.Tip == null && b.Link == null && b.Pick == null && !b.Lit && !b.Scrolls && Stretches(b);

    // was, now: two boxes that are the same themselves. free: their boxes are parts of their own, so that any of them can go and come; otherwise only plain words can. False: to be made anew as a whole
    internal static bool Kids(Bx was, Bx now, bool free, List<Op> ops)
    {
        var a = was.Kids ?? new(); var b = now.Kids ?? new(); var left = new Dictionary<string, Queue<Bx>>(); var used = new HashSet<Bx>(ReferenceEqualityComparer.Instance); var found = new Bx[b.Count];
        foreach (var k in a) if (!k.Scrolls) { string s = Same(k); if (!left.TryGetValue(s, out var q)) left[s] = q = new(); q.Enqueue(k); }
        for (int i = 0; i < b.Count; i++)
        {
            var k = b[i];
            if (k.Scrolls) { found[i] = a.Find(o => o.Scrolls && !used.Contains(o)); if (!free || found[i] is not { } l || !List(l, k)) return false; used.Add(l); Take(l, k, false); continue; }
            if (left.TryGetValue(Same(k), out var q) && q.Count > 0) { var o = q.Dequeue(); found[i] = o; used.Add(o); Take(o, k, true); if (o.X != k.X || o.Y != k.Y) ops.Add(new(Kind.Move, o, k, now, null)); }
        }
        if (a.Exists(k => k.Scrolls && !used.Contains(k))) return false;
        var selves = new Dictionary<string, List<Bx>>(); foreach (var k in a) if (!used.Contains(k)) { string s = Self(k); if (!selves.TryGetValue(s, out var l)) selves[s] = l = new(); l.Add(k); }
        for (int i = 0; i < b.Count; i++)
        {
            if (found[i] != null) continue; var k = b[i]; if (!selves.TryGetValue(Self(k), out var l)) continue;
            foreach (var o in l)
            {
                if (used.Contains(o) || (o.W != k.W || o.H != k.H) && !(Stretches(k) && Stretches(o))) continue; var deeper = new List<Op>(); if (!Kids(o, k, false, deeper)) continue;
                found[i] = o; used.Add(o); Take(o, k, false); if (o.X != k.X || o.Y != k.Y || o.W != k.W || o.H != k.H) ops.Add(new(Kind.Size, o, k, now, null)); ops.AddRange(deeper); break;
            }
        }
        foreach (var k in a) if (!used.Contains(k)) { if (!free && !Plain(k)) return false; ops.Add(new(Kind.Remove, k, null, was, null)); }
        for (int i = 0; i < b.Count; i++) if (found[i] == null) { if (!free && !Plain(b[i])) return false; b[i].Apart = free; ops.Add(new(Kind.Add, null, b[i], now, i == 0 ? null : b[i - 1])); }
        return true;
    }

    // The same list, in the same place and as long; what its rows say is looked at row by row
    internal static bool List(Bx a, Bx b) => a.Row != null && b.Row != null && a.Sig == b.Sig && a.Rows == b.Rows && a.RowH == b.RowH && a.X == b.X && a.Y == b.Y && a.W == b.W && a.H == b.H;
    // A tile or a row that stays up. What is put into it needs its box: without that the new heading went to the page itself, and the page was lost (0.56.0)
    internal static bool Whole(Bx a, Bx b, List<Op> ops) { if (a.Made == null || a.X != b.X || a.Y != b.Y || a.W != b.W || a.H != b.H || Self(a) != Self(b)) return false; Take(a, b, false); return Kids(a, b, true, ops); }

    private static void Take(Bx o, Bx n, bool deep) { n.Made = o.Made; n.Part = o.Part; n.Apart = o.Apart; if (deep && n.Kids != null) for (int i = 0; i < n.Kids.Count; i++) Take(o.Kids[i], n.Kids[i], true); }

    // what a box says. own: nothing of what is in it; size, place: with its size, with its place
    private static void Sign(StringBuilder s, Bx b, bool place = true, bool size = true, bool own = false)
    {
        void Of(char c, Named w) { if (w != null) s.Append(c).Append(w.Name).Append(w.Ref != null ? '+' : '-').Append(w.Raw?.Length ?? 0); }
        if (b.Live != null) { s.Append("[~").Append(b.Live); if (b.Text != null) s.Append('t').Append(b.Size).Append(b.Bold ? 'b' : ' '); }
        else
        {
            s.Append('['); if (place) s.Append(b.X).Append(',').Append(b.Y); s.Append(','); if (size) s.Append(b.W).Append(',').Append(b.H);
            if (b.Fill is { } f) s.Append('f').Append(f).Append('/').Append(b.FillA);
            if (b.Text != null) s.Append('t').Append(b.Text).Append('|').Append(b.Size).Append('|').Append(b.Ink).Append(b.Bold ? 'b' : ' ');
        }
        if (b.Pic != null) s.Append('#').Append(b.Pic.Key);
        if (b.Edge is { } e && b.Live == null) s.Append('e').Append(e);
        if (b.Faint < 1) s.Append('v').Append(b.Faint);
        Of('l', b.Link); Of(b.Cut ? 'q' : 'p', b.Face); Of('c', b.Badge); Of('i', b.Icon);
        if (b.Style != null) s.Append('s').Append(b.Style);
        if (b.Art != null) s.Append('a').Append(b.Art);
        if (b.Shirt != null) s.Append('k').Append(b.Shirt.Back).Append('/').Append(b.Shirt.Fore).Append('/').Append(b.Shirt.Pic).Append('/').Append(b.Shirt.Dye?[2] ?? 0);
        if (b.Sig != null && (b.Live == null || b.Draw == null)) s.Append('g').Append(b.Sig);
        if (b.Way != null) { s.Append('w').Append(b.Takes).Append("/").Append(b.Ahead); foreach (float v in b.Way) s.Append(',').Append((int)v); }
        if (b.Row != null) s.Append('r').Append(b.Rows).Append('/').Append(b.Holds);
        if (b.Do != null) s.Append('d').Append(b.Do); if (b.Alt != null) s.Append('R').Append(b.Alt);
        if (b.Stars.Known) s.Append('*').Append(b.Stars.Key);
        if (b.Act is { } a) s.Append('A').Append(a.Id).Append(a.Cell).Append(a.Own).Append(a.Key).Append(a.Along).Append(a.Text).Append(a.On != null ? '+' : '-').Append(a.Main ? '!' : ' ');
        if (b.Pick != null) s.Append(b.PickLine ? 'p' : 'P').Append(b.Pick);
        if (b.Tip != null) { s.Append('h').Append(b.TipTitle); foreach (var (q, v) in b.Tip) s.Append(q).Append('=').Append(v).Append(';'); }
        if (b.Of != null) s.Append('y').Append(b.Of);
        if (b.Pie is { } pie) { s.Append('Y'); for (int i = 0; i < pie.N; i++) { s.Append(pie.Keys[i]).Append(pie.Reach[i]); if (pie.Says?.Invoke(i) is { } says) foreach (var (q, v) in says.Rows) s.Append(q).Append('=').Append(v).Append(';'); } }
        if (b.Spots != null) foreach (var q in b.Spots) { s.Append('o').Append(q.Title); foreach (var (_, v) in q.Rows) s.Append(v).Append(';'); }
        if (b.Grips != null && !own) foreach (var g in b.Grips) s.Append('G').Append(g.Key).Append(g.X).Append(g.Do);
        if (b.Kids != null && !own) foreach (var k in b.Kids) Sign(s, k);
        s.Append(']');
    }
}
