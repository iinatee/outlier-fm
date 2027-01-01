using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, the second step: a sentence that says who is looked for, each part of it a choice, and those found, in four lists: the best, those
// better than our own, those as good, and those nobody has scouted yet. Each row says first how the player stands beside ours, then why. The columns
// are the player's own (ColumnMenu). FindCase.cs has the one who is pressed.
internal static partial class FindPlan
{
    internal const float RowH = 82; private const float AskH = 66;
    private static ListCol C(string key, string name, string head, float want, float least, sbyte align, string group, float grows = 0, bool low = false, string tells = "", float most = 0, int goes = 0) =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = want, Least = least, Align = align, Grows = grows, Low = low, Tells = tells, Most = most, Goes = goes };
    internal static readonly ColList OfFind = new("finding", new[] { "name", "why", "price", "joins", "age" }, new[]
    {
        C("name", "Player", "", 290, 232, -1, PlayerCols.Player, 0.25f, most: 400), C("why", "Why", "", 330, 262, -1, PlayerCols.Player, 1, tells: "Beside the one of yours who plays there, and what speaks for the player", most: 560),
        C("price", "Value, wage", "", 138, 112, 1, PlayerCols.Contract, low: true), C("joins", "Would join", "", 144, 128, -1, PlayerCols.Contract, tells: "How much the player would like to join you", goes: 2), C("age", "Age", "", 42, 34, 1, PlayerCols.Player, low: true, goes: 1),
        C("ability", "Ability now and in time", "Ability", 104, 84, -1, PlayerCols.Ability, tells: "What your scouts and coaches say, and in outline what they may become"), C("role", "Role average", "Role", 76, 62, 1, PlayerCols.Ability, tells: "The attributes the role needs, as an average out of 20"),
        C("score", "Data score", "Statistics", 84, 72, 1, PlayerCols.Ability, tells: "The data score, out of 100, in the player\u2019s own league"),
    }.Concat(RecruitCols.Own.Where(c => c.Key is not ("found" or "value")).Select(c => c.Key == "club" ? c.As_(150, 120) : c)).Concat(PlayerCols.Right));

    private const float TabsH = 50, HeadY = TabsH + 6, RowsY = HeadY + 26;      // in the panel: the four lists' names, the headings, the rows
    private static float Room(float w) => ListW(w) - 2 - Pad * 2 - RowPad * 2 - RingW - ColGap;
    private static List<ColAt> Placed(RecruitView v, float w) => ColumnRule.Fit(v.Cols.Shown(OfFind), Room(w), ColGap, !v.Cols.Own(OfFind));
    private const float ColsX = Pad + RowPad + RingW + ColGap;      // where the columns begin in the panel
    internal static string ColumnAt(RecruitView v, float w, float x) => ColumnRule.At(Placed(v, w), x - ListX(w) - 1 - ColsX);
    // A right click for the columns: the headings, and the rows but for the name, where FM's own menu on a player opens
    private static Func<float, float, bool> Where(RecruitView v, float w, float body) { var p = Placed(v, w); var n = p.Find(c => c.C.Key == "name"); float lw = ListW(w); return (x, y) => v.Find.Show != 3 && x > 0 && x < lw && y >= HeadY && y < body && (y < RowsY || x < ColsX + n.X || x > ColsX + n.X + n.W); }

    // What a row says under a column, as the list is put in order by it
    private static ColVal Of(Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, ListCol col)
    {
        static ColVal N_(double x, string t) => double.IsNaN(x) ? new() : new() { Num = x, Text = t };
        return col.Key switch { "role" => N_(c.Role, c.Role.ToString("0.0", Inv)), "price" => N_(FindRule.Fee(c.P), Worth(c.P)), "why" => N_(c.Level * 1000 + c.Total, c.Verdict), "joins" => c.P.More.Joins is { } j ? N_(j, FindRule.Joining(j)) : new(), _ => RecruitCols.Of(f, v, s.N, c.P, col) };
    }

    // ---- the sentence ---------------------------------------------------------------------------------------------------------------------

    private static void Sentence(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, float x, float y, float w, Dictionary<string, (float X, float Y, float W)> at)
    {
        var q = v.Find; var t = page.Add(new Bx { Key = "sentence", X = x, Y = y, W = w, H = AskH, Fill = Tile, Edge = Edge, Round = 8 }); const float px = 18, ty = (AskH - 2 - 38) / 2; var role = FindRule.Roles(s.N, q).With; string as_ = role?.Name ?? s.N.At.One;
        double most = FindRule.Limit(q, f.Purse); bool any = (q.Cuts & Cut.Price) == 0, free = !any && most <= 0; string fee = any || double.IsNaN(most) ? "any fee" : free ? "free transfer" : RecruitRule.Money(most, f.Purse.Sign);
        int off = (q.Cuts == Cut.All || q.Cuts == (Cut.All & ~Cut.Price) ? 0 : 1) + (q.From == Src.All ? 0 : 1); string more = off > 0 ? $"More Filters ({off})" : "More Filters"; float mw = Wide(more, 14) + 30;
        var say = new (string Words, string Key, string Choice)[] { ("AEIOUaeiou".IndexOf(as_[0]) >= 0 ? "Find an" : "Find a", "role", as_), ("to", "when", Low(FindRule.Wants[(int)q.Want].Name)), (any || double.IsNaN(most) ? "for" : free ? "on a" : "for up to", "fee", fee), ("aged", "age", q.Age == 0 ? "any age" : $"up to {q.Age}") };
        float size = 16, gap = 9; float All() => say.Sum(p => Wide(p.Words, size) + 3 + Wide(p.Choice, size, true) * 0.96f + 3 + 45 + 2 * gap); while (size > 13 && px + All() > w - 2 - px - mw - 10) { size--; gap = Math.Max(6, gap - 1); }
        float cx = px;
        foreach (var (words, key, choice) in say)
        {
            float ww = Wide(words, size) + 3; T(t, cx, (AskH - 2) / 2 - (float)Math.Ceiling(size * 1.4f) / 2, ww, words, size); cx += ww + gap; bool can = key != "role" || s.N.With.Count > 1;
            if (!can) { float rw = Wide(choice, size, true) + 3; T(t, cx, (AskH - 2) / 2 - (float)Math.Ceiling(size * 1.4f) / 2, rw, choice, size, White, true); cx += rw + gap; continue; }
            float end = Token(t, cx, ty, choice, "open:" + key, q.Open == key, size); at[key] = (x + 1 + cx, y + 1 + ty + 38, end - cx); cx = end + gap;
        }
        var b = Button(t, w - 2 - px - mw, ty, mw, more, "open:more", h: 38, ink: off > 0 ? Olr.Accent : null); if (q.Open is "more" or "out") b.Fill = Olr.Action; at["more"] = (x + 1 + w - 2 - px - mw, y + 1 + ty + 38, mw);
    }

    // ---- the list -------------------------------------------------------------------------------------------------------------------------

    private static void List(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, List<FindRule.Case> list, float w, float x, float y, float lw, float body)
    {
        var q = v.Find; var n = s.N; var t = Panel(page, "list", x, y, lw, body, null); float iw = lw - 2, inner = iw - 2 * Pad; bool unseen = q.Show == 3, reading = !f.FoundIn && !f.Done || !n.Read && !f.Done;
        // the four lists
        t.Add(new Bx { W = iw, H = TabsH, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = iw, H = TabsH - 12, Fill = Olr.Bar }); t.Add(new Bx { Y = TabsH - 1, W = iw, H = 1, Fill = Olr.Edge });
        float right = unseen ? iw - Pad : ColumnMenu.Buttons(t, v.Cols, OfFind, iw - Pad, 10, x, y, 30), cx = 0; string them = n.Man?.Last ?? ""; var tabs = new List<(int Show, string Name)> { (0, "Best") }; if (them != "") { tabs.Add((1, "Better than " + them)); tabs.Add((2, "As good")); } tabs.Add((3, "Not scouted yet"));
        float px = 20; float Full_() => tabs.Sum(k => Wide(k.Name, 15) + 3 + 8 + Wide(Count(k.Show), 15, true) + 3 + 2 * px); string Count(int k) { int c = s.Count(k); return reading && s.Left.Count == 0 ? "" : (k == 0 ? Math.Min(c, FindRule.MostShown) : c).ToString(Inv); }
        if (Full_() > right) px = 13; if (Full_() > right && them != "") tabs[1] = (1, "Better");
        foreach (var (show, name) in tabs)
        {
            bool on = q.Show == show; string k = Count(show); float nw = Wide(name, 15) + 3, kw = Wide(k, 15, true) + 3, tw = px + nw + 8 + kw + px; var b = t.Add(new Bx { X = cx, W = tw, H = TabsH - 1, Fill = on ? Olr.Tile : null, Round = on && cx == 0 ? Olr.InPanel : 0, Do = on ? null : "show:" + show, Lit = !on });
            if (on) { b.Add(new Bx { X = cx == 0 ? 4 : 0, W = tw - (cx == 0 ? 4 : 0), H = 3, Fill = Olr.Accent }); t.Add(new Bx { X = cx, Y = TabsH - 1, W = tw, H = 1, Fill = Olr.Tile }); } T(b, px, 14, nw, name, 15, on ? White : Soft); T(b, px + nw + 8, 14, kw, k, 15, on ? White : Txt, true); cx += tw; t.Add(new Bx { X = cx - 1, W = 1, H = TabsH - 1, Fill = Olr.Rule });
        }
        // the headings
        float top = unseen ? TabsH : RowsY; var cols = Placed(v, w); t.Alt = "cols:open"; t.AltAt = Where(v, w, body);
        if (!unseen)
        {
            var o = ColumnMenu.Ground(t, Match, Pad + RowPad - 4, HeadY - 1, RingW + 8, "sort:", true, true, q.Sort == ""); o.Add(new Bx { X = 4, Y = 1, W = RingW, H = 18, Text = "Match", Size = 13, Align = 0, Ink = q.Sort == "" ? White : Txt, Bold = q.Sort == "" });
            foreach (var c in cols) ColumnMenu.Heading(t, c, ColsX + c.X, HeadY, c.C.Key, q.Sort, 13, c.C.Key == OfFind.First); t.Add(new Bx { Y = RowsY - 1, W = iw, H = 1, Fill = Olr.Rule });
        }
        float room = body - 2 - top - 6;
        if (list.Count > 0)
        {
            // the rows: made only near what is in view, and those that stay as they are aren't made again
            float lh = list.Count < 4 ? Math.Min(room, list.Count * RowH) : room; var l = page.Add(new Bx { Key = "rows", X = x + 1 + Pad, Y = y + 1 + top, W = inner + 8, H = lh, Mends = true });      // what stands under a short list is to be reached
            var says = list.Select(c => c.P.Id + "|" + Said(f, v, s, c, cols)).ToList();
            l.Add(new Bx { W = inner + 8, H = lh, Scrolls = true, Sig = $"find {n.Key} {q.Show}", Rows = list.Count, RowH = RowH, Holds = TrainingPeople.Said(says), Row = i => unseen ? Unseen(f, list[i], i * RowH, inner) : Row(f, v, s, list[i], cols, i * RowH, inner) });
        }
        float under = list.Count * RowH; if (list.Count >= 4 || under + 120 > room) return;
        if (list.Count == 0 && reading) { T(t, Pad, top + room / 2 - 20, inner, Wait(f, "Reading what your scouts and the leagues have found\u2026"), 15, Soft, false, 0); return; }
        // few or nobody: why, and what could be done
        int free = f.ScoutsIn ? FindRule.Free(f) : 0; bool limited = q.Age > 0 || !double.IsNaN(q.Most) || q.From != Src.All; string what = list.Count > 0 ? "" : unseen ? "Everybody found here has been scouted" : q.Show == 1 ? $"Nobody better than {them} found yet" : q.Show == 2 ? $"Nobody as good as {them} found" : "Nobody found yet";
        float fy = top + under + (list.Count == 0 ? Math.Max(20, room / 2 - 70) : 26); if (what != "") { T(t, Pad, fy, inner, what, 18, White, true, 0); fy += 32; }
        // those the fee alone keeps out of this list
        int dear = (q.Cuts & Cut.Price) == 0 ? 0 : s.In.Count(c => (c.Out & q.Cuts) == Cut.Price && FindRule.In(c, q.Show)); double most = FindRule.Limit(q, f.Purse); string over = most <= 0 ? $"{dear} more would cost a fee" : $"{dear} more {(dear == 1 ? "costs" : "cost")} over {RecruitRule.Money(most, f.Purse.Sign)}";
        string can = dear > 0 ? over : unseen && list.Count == 0 ? "" : limited ? "Try a higher fee, another age, or look in more leagues." : q.Leagues.Count > 0 ? "Look in more leagues, or send a scout to look for one." : "Send a scout to look for one."; if (can != "") { T(t, Pad, fy, inner, can, 14, Soft, false, 0); fy += 32; }
        var acts = new List<(float W, Action<float, float> Put)>(); if (dear > 0) acts.Add((dear == 1 ? 140 : 120, (bx, bw) => Button(t, bx, fy, bw, dear == 1 ? "Show the Player" : "Show Them", "cut:" + (int)Cut.Price, true))); else if (limited) acts.Add((150, (bx, bw) => Button(t, bx, fy, bw, "Remove the Limits", "fresh", true))); if (q.Leagues.Count > 0) acts.Add((130, (bx, bw) => Button(t, bx, fy, bw, "Pick Leagues", "open:leagues"))); if (f.TeamRef != null) acts.Add((150, (bx, bw) => RecruitDraw.Fm(t, bx, fy, bw, Do.Focus, f.TeamRef, "Send a Scout", !limited && dear == 0)));
        if (can == "" || acts.Count == 0) return; float aw = acts.Sum(a => a.W) + (acts.Count - 1) * 10, ax = (iw - aw) / 2; foreach (var (bw, put) in acts) { put(ax, bw); ax += bw + 10; }
    }
    private static readonly ListCol Match = new() { Key = "overall", Name = "Match", Tells = "How well the player fits what you look for, out of 100. What isn\u2019t known counts as average" };
    // Everything a row says, to know when it is another
    private static string Said(Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, List<ColAt> cols)
    {
        var p = c.P;
        return string.Join("|", p.P.Name, p.Club.Name, c.Total, p.Now.Key, p.Could.Key, c.Role.ToString("0.0", Inv), p.Score, p.ValueText, p.Wage, p.Free, Dear(p, f), c.Verdict, string.Join(",", c.Why), p.More.Joins, p.Scouted, FindRule.FoundBy(p), (int)v.Find.Want) + "|" + string.Join("|", cols.Select(q => q.C.As == ColAs.Page ? q.C.Key : q.C.Key + Of(f, v, s, c, q.C)?.Text));
    }
    private static uint VerdictInk(FindRule.Case c) => c.Level == 2 ? Olr.GoodText : c.Level == 0 ? Olr.Second : White;
    // How the player stands beside ours, whose name is made shorter where there is no room for it
    private static string Verdict(FindRule.Seek s, FindRule.Case c, float w, float size) => s.Best == null || Wide(c.Verdict, size, true) <= w ? c.Verdict : c.Verdict.Replace(s.Best.Last, Last(s.Best, 0, size));
    private static string Last(Prospect p, float w, float size) => Wide(p.Last, size, true) <= w ? p.Last : p.Last.Split(' ', '-').Last();
    // Two reasons, as far as they fit
    private static string Why(List<string> all, float w, float size)
    {
        string s = ""; int n = 0; foreach (string q in all) { string t = s == "" ? q : s + " \u00b7 " + q; if (Wide(t, size) > w && s != "") continue; s = t; if (++n == 2) break; } return s;
    }

    private static Bx Row(Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, List<ColAt> cols, float y, float w)
    {
        const float m = RowH / 2 - 0.5f; var p = c.P; var r = new Bx { Y = y, W = w, H = RowH, Do = "sel:" + p.Id, Pick = "sel:" + p.Id, Lit = true }; float x0 = RowPad + RingW + ColGap;
        Ring(r, RowPad + 2, m - 27, 54, c.Total, 17, Made(s, c));
        foreach (var q in cols)
        {
            float x = x0 + q.X, cw = q.W;
            switch (q.C.Key)
            {
                case "name": r.Add(new Bx { X = x, Y = m - 27, W = 54, H = 54, Face = p.P }); Name(r, x + 66, m - 12, cw - 66, p, 16, f); ClubOf(r, x + 66, m + 13, cw - 66, p); break;
                case "why": T(r, x, m - 23, cw, Verdict(s, c, cw, 15), 15, VerdictInk(c), true); T(r, x, m + 2, cw, Why(c.Why, cw, 14), 14, Olr.Second); break;
                case "joins": { string j = FindRule.Joining(p.More.Joins); if (j == "") Unknown(r, x, m, cw, 0, "Not known"); else T(r, x, m - 10, cw, j, 14, p.More.Joins == 0 ? Olr.Gold : p.More.Joins < 0 ? Olr.BadText : Txt, false, 0); break; }
                case "ability": if (p.Now.Known) Stars(r, x + Math.Max(0, (cw - 72) / 2), m, p.Now, p.Could); else Unknown(r, x, m, cw, 0); break;
                case "role": if (double.IsNaN(c.Role)) Unknown(r, x - 4, m, cw + 8, 0); else T(r, x, m - 11, cw, c.Role.ToString("0.0", Inv), 15.5f, RoleInk(c.Role), true, 0); break;
                case "score": Score(r, x, m, cw, p, 0); break;
                case "price": Price(r, p, f, x, m, cw, 0); break;
                default: RecruitCols.Cells(r, f, v, s.N, p, new List<ColAt> { new(q.C, x, cw) }, m); break;
            }
        }
        r.Add(new Bx { Y = RowH - 1, W = w, H = 1, Fill = Olr.Rule }); return r;
    }
    private static void Price(Bx r, Prospect p, Recruiting f, float x, float m, float w, sbyte align)
    {
        string worth = Worth(p), pay = Pay(p, f); if (worth == "") { Unknown(r, x, pay == "" ? m : m - 12, w, align); } else { float z = 15; while (z > 12 && Wide(worth, z, true) * 0.9f > w) z -= 0.5f; T(r, x, pay == "" ? m - 10.5f : m - 23, w, worth, z, Dear(p, f) ? Olr.BadText : White, true, align); }
        if (pay != "") T(r, x, m + 2, w, $"{pay} {f.Purse.Per}".Trim(), 13, Soft, false, align);
    }
    // Somebody of whom nothing is known but where they come from: a scout is what helps
    private static Bx Unseen(Recruiting f, FindRule.Case c, float y, float w)
    {
        const float m = RowH / 2 - 0.5f, bw = 170, vw = 130; var p = c.P; var r = new Bx { Y = y, W = w, H = RowH, Do = "sel:" + p.Id, Pick = "sel:" + p.Id, Lit = true }; float nw = Math.Min(290, (w - bw - vw - 60) * 0.48f), wx = RowPad + nw + 20, ww = w - RowPad - bw - 20 - vw - 20 - wx;
        r.Add(new Bx { X = RowPad, Y = m - 27, W = 54, H = 54, Face = p.P }); Name(r, RowPad + 66, m - 12, nw - 66, p, 16, f); ClubOf(r, RowPad + 66, m + 13, nw - 66, p);
        string by = FindRule.FoundBy(p); if (Wide(by, 14) * 0.94f > ww && by.IndexOf(',') is > 0 and var cut) by = by.Substring(0, cut); T(r, wx, m - 23, ww, p.Scouted ? "A scout is watching" : "Not scouted yet", 15, White, true); T(r, wx, m + 2, ww, by, 14, Olr.Second);
        Price(r, p, f, w - RowPad - bw - 20 - vw, m, vw, 0); if (p.Scouted) T(r, w - RowPad - bw, m - 10, bw, p.Days >= 0 ? $"{RecruitRule.Ago(p.Days)}" : "", 14, Soft, false, 0); else RecruitDraw.Fm(r, w - RowPad - bw, m - 18, bw, Do.Scout, p.Tag, "Send a Scout", true, 36);
        r.Add(new Bx { Y = RowH - 1, W = w, H = 1, Fill = Olr.Rule }); return r;
    }
    // The data score, or why there is none
    private static void Score(Bx r, float x, float m, float w, Prospect p, sbyte align)
    {
        if (p.HasData) { T(r, x, m - 11, w, p.Score.ToString(Inv), 15.5f, Scale.Band(p.Score), true, align); return; }
        var (s, why) = RecruitRule.ScoreCell(p); float z = 13; while (z > 11.5f && Wide(s, z) > w - 1) z -= 0.5f; var t = T(r, x, m - 9.5f, w, s, z, Mute, false, align); t.TipTitle = "No data score yet"; t.Tip = new() { ("", why) };
    }
}
