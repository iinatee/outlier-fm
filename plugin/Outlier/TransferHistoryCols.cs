using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.TransferPlan;

namespace Outlier;

// The columns of the three lists by a right click, each list with a choice of its own (OwnCols.DealsIn, DealsSold, DealsLoan). What is known of the deal itself is the page's; a column of any
// player's is asked of FM for the player as he is now. Without a choice the lists stand as TransferPlan.Columns has them
internal static partial class TransferHistory
{
    private static readonly Part[] Parts = { Part.In, Part.Sold, Part.Loan };
    private static readonly HashSet<Part> Anew = new();
    private static readonly Dictionary<Part, string> By = new();      // the column added that a list is sorted by (Order's Col.More)
    private static readonly Dictionary<Part, ColumnHost> Cols = Parts.ToDictionary(q => q, q => new ColumnHost(OwnCols.Of(q), "transferhistory", () => Room(q), () => Anew.Add(q)));
    private static readonly Dictionary<Part, ColumnRead> Extra = Parts.ToDictionary(q => q, _ => new ColumnRead()); private static readonly Dictionary<Part, int> Seen_ = new();
    private static ClubAsk.Place _extraAt; private static float _extraLook;
    private static float Room(Part part) => _page != null && _page.Widths.TryGetValue(part, out float w) ? w - PadL - PadR : 0;

    private static List<(Col Col, float Width, ListCol Of)> Placed(Page p, Part part, float width)
    {
        var list = OwnCols.Of(part); var now = Columns(width, part != Part.Loan, p.Stats); ColumnStore.Book.Comes(list, now.Select(c => OwnCols.Key(c.Col)).ToList());
        if (!Cols[part].Own) return now.Select(c => (c.Col, c.Width, (ListCol)null)).ToList();
        return OwnCols.Placed(Cols[part].Shown, width - PadL - PadR).Select(c => (OwnCols.Plain(c.C.Key) ?? Col.More, c.W, c.C)).ToList();
    }

    // A season whose figures FM no longer has would be given this season's: none, then
    private static readonly HashSet<string> OfSeason = new() { "best", "yellow", "red" };
    private static ColVal Val(Page p, R r, Part part, ListCol c)
    {
        var d = r.D; ColVal N(double v, string s) => double.IsNaN(v) ? new() : new() { Num = v, Text = s }; if (OwnCols.Asked(c)) return Extra[part].Of(r.No, c.Key); if (OfSeason.Contains(c.Key) && !p.Stats) return new();
        return c.Key switch
        {
            "best" => N(r.Best, Whole(r.Best)), "yellow" => N(r.Yellow, Whole(r.Yellow)), "red" => N(r.Red, Whole(r.Red)),
            "addons" => d.Loan || !(d.Fee >= 0) ? new() : N(Math.Max(d.Fee, double.IsNaN(d.Potential) ? d.Fee : d.Potential), Money(Math.Max(d.Fee, double.IsNaN(d.Potential) ? d.Fee : d.Potential) * p.Factor, p.Sym)),
            "profit" => d.Loan || d.Profit == 0 ? new() : N(d.Profit, Signed(d.Profit * p.Factor, p.Sym)),
            "board" => r.Board == "" ? new() : N(GradeAt(r.Board), r.Board), _ => new(),
        };
    }
    private static bool Known(Page p, R r, Part part, ListCol c) => OwnCols.Asked(c) ? r.Man == null && p.Complete || Extra[part].Known(r.No, c.Key) : r.More || p.Complete;
    private static string SaysOf(Page p, R r, Part part, List<(Col Col, float Width, ListCol Of)> cols) { string s = ""; foreach (var c in cols) if (c.Col == Col.More) s += (Val(p, r, part, c.Of)?.Key ?? "") + (Known(p, r, part, c.Of) ? ".|" : "|"); return s; }

    private static List<R> InOrder(Page p, Part part, List<Deal> deals)
    {
        var (by, down) = Order[part]; if (by == Col.More)
        {
            if (p.Lists.TryGetValue(part, out var l) && l.Cols.Find(c => c.Of?.Key == By.GetValueOrDefault(part)) is { Of: not null } c) return OwnCols.Sorted(deals.OrderBy(d => d.Order).Select(d => (R)d.Tag), r => Val(p, r, part, c.Of), c.Of.Low, down == c.Of.Low);
            Order[part] = (Col.Date, false); By.Remove(part); Head(p, part); (by, down) = Order[part];      // its column was put away
        }
        return Sorted(deals, by, down).Select(d => (R)d.Tag).ToList();
    }

    private static string ColumnAt(Page p, Part part, Vector2 at)
    {
        if (!p.Complete || p != _page || !p.Lists.TryGetValue(part, out var l)) return null; bool head = l.Head.worldBound.Contains(at); float x = l.Head.WorldToLocal(at).x - PadL;
        if (!head && RowAt(l.View.WorldToLocal(at).y, l.View.scrollOffset.y, p.Order.TryGetValue(part, out var rows) ? rows.Count : 0) < 0) return null;
        string key = ""; foreach (var (c, w, of) in l.Cols) { if (x >= 0 && x < w) { key = of?.Key ?? OwnCols.Key(c); break; } x -= w; }
        return !head && key == "name" ? null : key;
    }

    // One list with other columns: its rows again, where it was scrolled to
    private static void Relist(Page p, Part part)
    {
        if (!p.Lists.TryGetValue(part, out var l)) return; var cols = Placed(p, part, p.Widths[part]); p.Lists[part] = (l.Head, l.List, l.View, cols); var deals = Of(p, part); if (deals.Count == 0) { Head(p, part); return; }
        var at = l.View.scrollOffset; var rows = p.Order[part] = InOrder(p, part, deals); Head(p, part); l.List.Clear(); foreach (var r in rows) l.List.Add(r.El = Line_(p, r, part, cols)); l.View.scrollOffset = at;
    }

    private static void ColsTick(float now)
    {
        var p = _page; foreach (var q in Parts) { Cols[q].Strip ??= () => StripOf(q); Cols[q].Over(_body); if (Cols[q].Open && (_next != null || p == null)) Cols[q].Close(); Cols[q].Tick(); }
        if (p is not { Complete: true } || _next != null) return;
        if (p.ToDraw.Count == 0) { foreach (var q in Anew) Relist(p, q); Anew.Clear(); }
        bool look = now >= _extraLook; if (look) _extraLook = now + 0.25f;
        foreach (var q in Parts)
        {
            var read = Extra[q]; if (!p.Lists.TryGetValue(q, out var l)) { if (read.Busy) read.End(); continue; } var more = l.Cols.Where(c => c.Col == Col.More).Select(c => c.Of).ToList(); var cols = more.Where(OwnCols.Asked).ToList();
            if (cols.Count == 0) { if (read.Busy) read.End(); } else if (look || read.Busy) read.Want(p.Order.GetValueOrDefault(q, new()).Select(r => (r.No, r.D.Name, r.Man)).ToList(), p, cols, _extraAt ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), now, Idle.ForPage(2));
            if (!look || more.Count == 0 || p.ToDraw.Count > 0 || Anew.Count > 0) continue;
            bool sorted = Order[q].Col == Col.More && Seen_.GetValueOrDefault(q, -1) != read.Version && l.Cols.Exists(c => c.Of?.Key == By.GetValueOrDefault(q) && OwnCols.Asked(c.Of)); Seen_[q] = read.Version; if (sorted) { Anew.Add(q); continue; }
            long until = Idle.ForPage(3); foreach (var r in p.Order.GetValueOrDefault(q, new()))
            {
                if (r.El == null || r.Said == SaysOf(p, r, q, l.Cols)) continue; int at = l.List.IndexOf(r.El); if (at < 0) continue; r.El.RemoveFromHierarchy(); l.List.Insert(at, r.El = Line_(p, r, q, l.Cols)); if (System.Diagnostics.Stopwatch.GetTimestamp() > until) break;
            }
        }
    }
    private static ColumnDrag.Strip StripOf(Part q) => _page is { Complete: true } p && _next == null && p.Lists.TryGetValue(q, out var l) && l.Head.worldBound is var b ? ColumnDrag.Of(l.Head, l.View, PadL, l.Cols.Select(c => (c.Of?.Key ?? OwnCols.Key(c.Col), (c.Of ?? OwnCols.Of(q).Of(OwnCols.Key(c.Col))).Name, c.Width, true)), "name", false) : null;
    private static void ColsDrop() { foreach (var q in Parts) { Cols[q].Close(); Cols[q].Over(null); Extra[q].End(); } Anew.Clear(); Seen_.Clear(); }
    private static void ColsNewSave() { ColsDrop(); foreach (var q in Parts) Extra[q].NewSave(); _extraAt = null; }
}
