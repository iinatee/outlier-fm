using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;

namespace Outlier;

// What FM says under the columns a list was given besides its own (PlayerCols): asked for the columns that are shown, of the players that are there, and no more. A value stays until its player is
// read anew (another rows: a Continue, a return to the page) and FM has answered again. Outlier's own figures come from the squad's reading (Squad), without an ask. Log: "columns:".
internal sealed class ColumnRead
{
    private sealed class Round { public ClubAsk A; public float At; public List<(string Id, string Key)> All = new(); public HashSet<(string, string)> Came = new(); public string What = ""; }
    private readonly Dictionary<(string Id, string Key), ColVal> _is = new(); private readonly HashSet<(string, string)> _asked = new(), _known = new(); private readonly List<Round> _open = new();
    private object _of; private int _squad = -1; private static int _notes; private const float Enough = 2.5f, Cap = 6f; private const int Lots = 700;
    internal int Version; private bool _more; private float _toldAt = -1f;      // Version: up when a round is over, and now and then before: a list with FM's buttons in it isn't made again for every answer

    internal ColVal Of(string id, string key) => _is.TryGetValue((id, key), out var v) ? v : null;
    internal bool Known(string id, string key) => _known.Contains((id, key));       // FM has had its time
    internal bool Busy => _open.Count > 0;
    internal void NewSave() { End(); _is.Clear(); _known.Clear(); _of = null; _squad = -1; Version++; }
    internal void End() { foreach (var r in _open) r.A.End(); _open.Clear(); _asked.Clear(); }

    // rows: the list's players; of: another object as soon as they were read anew
    internal void Want(IReadOnlyList<(string Id, string Name, TypedValue Src)> rows, object of, IEnumerable<ListCol> cols, ClubAsk.Place at, float now, long until)
    {
        if (!ReferenceEquals(of, _of)) { End(); _of = of; _squad = -1; }
        var fresh = new List<ListCol>(); foreach (var c in cols) { if (c.As == ColAs.Page) continue; if (rows.Any(r => r.Src != null && !_asked.Contains((r.Id, c.Key)))) fresh.Add(c); }
        bool squad = _squad != Squad.Version; _squad = Squad.Version;
        if (fresh.Count > 0 || squad && cols.Any(Ours))
        {
            var men = new Dictionary<(int, int), Squad.Player>(); if (cols.Any(Ours)) foreach (var p in Squad.Players) if (p.Obj != null && Fm.AsTyped(p.Obj) is { } t && ClubAsk.Record(t) is { Kind: >= 0 } no) men[no] = p;
            foreach (var c in cols.Where(Ours)) foreach (var (id, name, src) in rows) if (src != null) { _asked.Add((id, c.Key)); _known.Add((id, c.Key)); Put(id, c.Key, (men.TryGetValue(ClubAsk.Record(src), out var p) || (p = Named(name)) != null) ? Own(c, p) : null); }
            fresh.RemoveAll(Ours);
        }
        if (fresh.Count > 0)
        {
            var r = new Round { A = new ClubAsk("columns") { Stays = true, At = at }, At = now, What = string.Join(", ", fresh.Select(c => c.Key)) };
            foreach (var c in fresh) foreach (var (id, _, src) in rows) if (src != null && _asked.Add((id, c.Key))) { r.All.Add((id, c.Key)); Ask(r, id, src, c); if (r.All.Count > Lots) break; }
            _open.Add(r);
        }
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            var r = _open[i]; if (!r.A.Empty) r.A.Pump(until); if (!r.A.Settled(now, now - r.At > Enough, Cap)) continue;
            foreach (var q in r.All) { _known.Add(q); if (!r.Came.Contains(q)) _is.Remove(q); }
            if (_notes++ < 12) Out.Line($"columns: {r.What}: {r.Came.Count} of {r.All.Count} answered in {(now - r.At) * 1000:0} ms{(r.A.AllIn ? "" : ", unanswered: " + r.A.Missing)}"); r.A.End(); _open.RemoveAt(i); _more = true; _toldAt = -1f;
        }
        if (_more && now - _toldAt > 0.6f) { _more = false; _toldAt = now; Version++; }
    }
    // by name where FM's two values for him aren't of one kind; not where two have the name
    private static Squad.Player Named(string name) { Squad.Player one = null; foreach (var p in Squad.Players) if (p.Name == name) { if (one != null) return null; one = p; } return one; }
    private static bool Ours(ListCol c) => c.As is ColAs.Score or ColAs.Stat or ColAs.Sum;

    private void Put(string id, string key, ColVal v) { var was = Of(id, key); if (was?.Key == v?.Key && (v == null || was.Num.Equals(v.Num))) return; if (v == null) _is.Remove((id, key)); else _is[(id, key)] = v; _more = true; }
    private void Ask(Round r, string id, TypedValue src, ListCol c)
    {
        void In(ColVal v) { if (v is { Any: true }) r.Came.Add((id, c.Key)); Put(id, c.Key, v); } double a = double.NaN, b = double.NaN, x = double.NaN, y = double.NaN;
        switch (c.As)
        {
            case ColAs.Attribute: r.A.Num(src, c.Path + ".AttributeMinValue", n => { a = n; In(PlayerCols.Attribute(a, b)); }); r.A.Num(src, c.Path + ".AttributeMaxValue", n => { b = n; In(PlayerCols.Attribute(a, b)); }, false); return;
            case ColAs.Stars: r.A.Num(src, c.Path + ".MinValue", n => { a = n; Star(); }); r.A.Num(src, c.Path + ".MaxValue", n => { b = n; Star(); }); void Star() { if (!double.IsNaN(a) && !double.IsNaN(b)) In(PlayerCols.Star(a, b)); } return;
            case ColAs.Grow: void All() { if (!double.IsNaN(a + b + x + y)) In(PlayerCols.Grow(a, b, x, y)); } r.A.Num(src, c.Path + ".MinValue", n => { a = n; All(); }); r.A.Num(src, c.Path + ".MaxValue", n => { b = n; All(); }); r.A.Num(src, c.Also + ".MinValue", n => { x = n; All(); }); r.A.Num(src, c.Also + ".MaxValue", n => { y = n; All(); }); return;
            default: r.A.Ask(src, c.Path, v => In(PlayerCols.Value(c, ClubRead.Said(ClubAsk.Str(v)), ClubAsk.Number(v)))); return;
        }
    }
    private static ColVal Own(ListCol c, Squad.Player p)
    {
        if (c.As == ColAs.Score) return p.Score is { } s ? new() { Text = s.ToString(Sheet.Inv), Num = s, Ink = Scale.Band(s) } : new(); if (p.Values == null) return new();
        if (c.As == ColAs.Sum) { float a = p.Values[ScoreRule.At(c.Path)], b = p.Values[ScoreRule.At(c.Also)]; return float.IsNaN(a + b) || float.IsInfinity(a + b) ? new() : new() { Text = (a + b).ToString("0.00", Sheet.Inv), Num = a + b }; }
        int i = ScoreRule.At(c.Path); return PlayerCols.Stat(c.Path, p.Values[i], p.Template != null && p.Minutes >= League.MinMinutes ? League.Pct(p.Template, i, p.Values[i]) : null);
    }
}
