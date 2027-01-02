using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, the second step: one bar that says for which place, and in a sentence who is looked for, each part of it a choice; and those found, in
// four lists: the best, those better than our own, those as good, and those nobody has scouted yet, each the table of FindTable.cs with our own player
// on top. FindCase.cs has the one who is pressed.
internal static partial class FindPlan
{
    private const float AskH = 58, TabsH = 50;

    // ---- the bar --------------------------------------------------------------------------------------------------------------------------

    private static void Ask(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, float w, Dictionary<string, (float X, float Y, float W)> at)
    {
        var q = v.Find; bool wide = Roomy(w); var t = page.Add(new Bx { Key = "ask", X = Left, Y = Top, W = w - Left * 2, H = AskH, Fill = Tile, Edge = Edge, Round = 8 }); const float bh = 36, by = (AskH - 2 - bh) / 2, px = 10; float iw = t.W - 2; var role = FindRule.Roles(s.N, q).With; string as_ = role?.Name ?? s.N.At.One;
        double most = FindRule.Limit(q, f.Purse); bool any = (q.Cuts & Cut.Price) == 0, free = !any && most <= 0; string fee = any || double.IsNaN(most) ? "any fee" : free ? "free transfer" : RecruitRule.Money(most, f.Purse.Sign);
        int off = (q.Cuts == Cut.All || q.Cuts == (Cut.All & ~Cut.Price) ? 0 : 1) + (q.From == Src.All ? 0 : 1), with = With(f, q).Count; string more = off > 0 ? $"More Filters ({off})" : "More Filters", beside = with > 0 ? $"Compare ({with})" : "Compare";
        var say = new (string Words, string Key, string Choice)[] { ("AEIOUaeiou".IndexOf(as_[0]) >= 0 ? "Find an" : "Find a", "role", as_), ("to", "when", Low(FindRule.Wants[(int)q.Want].Name)), (any || double.IsNaN(most) ? "for" : free ? "on a" : "for up to", "fee", fee), ("aged", "age", q.Age == 0 ? "any age" : $"up to {q.Age}") };
        // the letters are made smaller before anything is left out
        float size = 15.5f, gap = 10, pad = 16; var money = wide ? Funds(f, true) : new(); string place = s.N.Name; float Tok(string c) => Wide(c, size, true) * 0.96f + 3 + 45; float Btn(string c) => Wide(c, size - 1) + 2 * pad; float Pill() => Wide(s.N.At.Pill, 12, true) * 0.75f + 17;
        float All() => px + Btn("Your Team") + gap + Pill() + 9 + Tok(place) + gap + (wide ? 13 + gap : 0) + say.Sum(p => Wide(p.Words, size) + 3 + gap * 0.8f + Tok(p.Choice) + gap) + Btn(more) + gap + Btn(beside) + px + money.Sum(m => m.Value == "" ? 0 : Math.Max(Wide(m.Value, 15, true), Wide(m.Label, 12.5f)) + 4 + 22);
        while (All() > iw) { if (size > 13) { size -= 0.5f; gap = Math.Max(6, gap - 0.5f); pad = Math.Max(10, pad - 1); } else if (money.Count > 0) money.RemoveAt(money.Count - 1); else break; }
        float cx = px, hw = Btn("Your Team"); Button(t, cx, by, hw, "Your Team", "pos:", h: bh, size: size - 1); cx += hw + gap;
        // the place, which opens the team small
        {
            float pw = Pill(), tw = pw + 9 + Tok(place); bool open = q.Open == "place"; var b = t.Add(new Bx { X = cx, Y = by, W = tw, H = bh, Fill = open ? Olr.Action : Olr.Bar, Edge = Olr.MainEdge, Round = 5, Do = "open:place", Lit = true }); Pos(b, 11, (bh - 2) / 2f, s.N.At, pw);
            T(b, 11 + pw + 9, (bh - 2) / 2 - (float)Math.Ceiling(size * 1.4f) / 2, tw - 2 - 11 - pw - 9 - 26, place, size, White, true); Arrow(b, tw - 2 - 23, (bh - 2) / 2f, open); at["place"] = (Left + 1 + cx, Top + 1 + by + bh, tw); cx += tw + gap;
        }
        if (wide) { t.Add(new Bx { X = cx + 6, Y = by + 2, W = 1, H = bh - 4, Fill = Olr.Edge }); cx += 13 + gap; }
        foreach (var (words, key, choice) in say)
        {
            float ww = Wide(words, size) + 3; T(t, cx, (AskH - 2) / 2 - (float)Math.Ceiling(size * 1.4f) / 2, ww, words, size); cx += ww + gap * 0.8f; bool can = key != "role" || s.N.With.Count > 1;
            if (!can) { float rw = Wide(choice, size, true) + 3; T(t, cx, (AskH - 2) / 2 - (float)Math.Ceiling(size * 1.4f) / 2, rw, choice, size, White, true); cx += rw + gap; continue; }
            float end = Token(t, cx, by, choice, "open:" + key, q.Open == key, size, h: bh); at[key] = (Left + 1 + cx, Top + 1 + by + bh, end - cx); cx = end + gap;
        }
        float mw = Btn(more); var m = Button(t, cx, by, mw, more, "open:more", h: bh, ink: off > 0 ? Olr.Accent : null, size: size - 1); if (q.Open is "more" or "out") m.Fill = Olr.Action; at["more"] = (Left + 1 + cx, Top + 1 + by + bh, mw);
        float zw = Btn(beside); Button(t, iw - px - zw, by, zw, beside, "tab:compare", h: bh, size: size - 1); Funds(t, iw - px - zw - 20, 10, money, 22);
    }
    private static void Arrow(Bx b, float x, float mid, bool open, uint ink = Olr.Second) => b.Add(new Bx { X = x, Y = mid - 4, W = 12, H = 8, Sig = (open ? "up " : "down ") + ink, Draw = q => q.Area(open ? new[] { 1f, 7f, 6, 1, 11, 7 } : new[] { 1f, 1f, 6, 7, 11, 1 }, ink, 1) });

    // ---- the list -------------------------------------------------------------------------------------------------------------------------

    private static void List(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, List<FindRule.Case> list, float w, float x, float y, float lw, float body)
    {
        var q = v.Find; var n = s.N; var t = Panel(page, "list", x, y, lw, body, null); float iw = lw - 2; bool unseen = q.Show == 3, reading = !f.FoundIn && !f.Done || !n.Read && !f.Done, tight = !Roomy(w); string them = n.Man?.Last ?? "";
        // the four lists, and what there is to do with the columns
        t.Add(new Bx { W = iw, H = TabsH, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = iw, H = TabsH - 12, Fill = Olr.Bar }); t.Add(new Bx { Y = TabsH - 1, W = iw, H = 1, Fill = Olr.Edge });
        float right = Tools(t, v, ListOf(q), q.Sort != "", iw - 10, 7, x, y, tight ? 13 : 14, tight ? 10 : 15, true), cx = 0; var tabs = new List<(int Show, string Name)> { (0, "Best") }; if (them != "") { tabs.Add((1, "Better than " + them)); tabs.Add((2, "As good")); } tabs.Add((3, "Not scouted yet"));
        float px = 18, size = 15; float Full_() => tabs.Sum(k => Wide(k.Name, size) + 3 + 8 + Wide(Count(k.Show), size, true) + 3 + 2 * px); string Count(int k) { int c = s.Count(k); return reading && s.Left.Count == 0 ? "" : (k == 0 ? Math.Min(c, FindRule.MostShown) : c).ToString(Inv); }
        if (Full_() > right) px = 13; if (Full_() > right && them != "") tabs[1] = (1, "Better"); if (Full_() > right) tabs[^1] = (3, "Not scouted"); while (size > 12 && Full_() > right) { size -= 0.5f; px = Math.Max(8, px - 1); }
        foreach (var (show, name) in tabs)
        {
            bool on = q.Show == show; string k = Count(show); float nw = Wide(name, size) + 3, kw = Wide(k, size, true) + 3, tw = px + nw + 8 + kw + px; var b = t.Add(new Bx { X = cx, W = tw, H = TabsH - 1, Fill = on ? Olr.Tile : null, Round = on && cx == 0 ? Olr.InPanel : 0, Do = on ? null : "show:" + show, Lit = !on });
            if (on) { b.Add(new Bx { X = cx == 0 ? 4 : 0, W = tw - (cx == 0 ? 4 : 0), H = 3, Fill = Olr.Accent }); t.Add(new Bx { X = cx, Y = TabsH - 1, W = tw, H = 1, Fill = Olr.Tile }); } T(b, px, 14, nw, name, size, on ? White : Soft); T(b, px + nw + 8, 14, kw, k, size, on ? White : Txt, true); cx += tw; t.Add(new Bx { X = cx - 1, W = 1, H = TabsH - 1, Fill = Olr.Rule });
        }
        var g = new Grid { Of = ListOf(q), Rows = list.Select(c => new Line(s, c)).ToList(), Own = s.Best == null ? null : new Line(s, s.Of(s.Best)), Marks = q.Marks, Name = $"find {n.Key} {q.Show}", Sort = q.Sort, Turn = q.Turn, Nobody = (ny, nh) => Empty(t, f, v, s, list.Count, reading, them, ny, nh) };
        Table(page, t, f, v, g, w, x, y, TabsH, body - 2 - TabsH - FootH); Ground(t, FootH);
        var does = unseen ? new[] { ("Send a Scout", Many.Watch), ("Shortlist", Many.Short), ("Not Interested", Many.No) } : new[] { ("Shortlist", Many.Short), ("Compare", Many.Compare), ("Send a Scout", Many.Watch), ("Not Interested", Many.No) }; Foot(page, f, v, q.Marks, x, y, lw, body, does);
    }
    // Few or nobody: why, and what could be done. ny, nh: the room there is under the rows
    private static void Empty(Bx t, Recruiting f, RecruitView v, FindRule.Seek s, int rows, bool reading, string them, float ny, float nh)
    {
        var q = v.Find; float iw = t.W - 2, inner = iw - 2 * Pad; bool unseen = q.Show == 3; if (nh < 120) return;
        if (rows == 0 && reading) { T(t, Pad, ny + nh / 2 - 20, inner, Wait(f, "Reading what your scouts and the leagues have found\u2026"), 15, Soft, false, 0); return; }
        bool limited = q.Age > 0 || !double.IsNaN(q.Most) || q.From != Src.All; string what = rows > 0 ? "" : unseen ? "Everybody found here has been scouted" : q.Show == 1 ? $"Nobody better than {them} found yet" : q.Show == 2 ? $"Nobody as good as {them} found" : "Nobody found yet";
        float fy = ny + (rows == 0 ? Math.Max(20, nh / 2 - 70) : 26); if (what != "") { T(t, Pad, fy, inner, what, 18, White, true, 0); fy += 32; }
        // those the fee alone keeps out of this list
        int dear = (q.Cuts & Cut.Price) == 0 ? 0 : s.In.Count(c => (c.Out & q.Cuts) == Cut.Price && FindRule.In(c, q.Show)); double most = FindRule.Limit(q, f.Purse); string over = most <= 0 ? $"{dear} more would cost a fee" : $"{dear} more {(dear == 1 ? "costs" : "cost")} over {RecruitRule.Money(most, f.Purse.Sign)}";
        string can = dear > 0 ? over : unseen && rows == 0 ? "" : limited ? "Try a higher fee, another age, or look in more leagues." : q.Leagues.Count > 0 ? "Look in more leagues, or send a scout to look for one." : "Send a scout to look for one."; if (can != "") { T(t, Pad, fy, inner, can, 14, Soft, false, 0); fy += 32; }
        var acts = new List<(float W, Action<float, float> Put)>(); if (dear > 0) acts.Add((dear == 1 ? 140 : 120, (bx, bw) => Button(t, bx, fy, bw, dear == 1 ? "Show the Player" : "Show Them", "cut:" + (int)Cut.Price, true))); else if (limited) acts.Add((150, (bx, bw) => Button(t, bx, fy, bw, "Remove the Limits", "fresh", true))); if (q.Leagues.Count > 0) acts.Add((130, (bx, bw) => Button(t, bx, fy, bw, "Pick Leagues", "open:leagues"))); if (f.TeamRef != null) acts.Add((150, (bx, bw) => RecruitDraw.Fm(t, bx, fy, bw, Do.Focus, f.TeamRef, "Send a Scout", !limited && dear == 0)));
        if (can == "" || acts.Count == 0) return; float aw = acts.Sum(a => a.W) + (acts.Count - 1) * 10, ax = (iw - aw) / 2; foreach (var (bw, put) in acts) { put(ax, bw); ax += bw + 10; }
    }
    // The data score, or why there is none
    private static void Score(Bx r, float x, float m, float w, Prospect p, sbyte align)
    {
        if (p.HasData) { T(r, x, m - 11, w, p.Score.ToString(Inv), 15, Scale.Band(p.Score), true, align); return; }
        var (s, why) = RecruitRule.ScoreCell(p); float z = 13; while (z > 11 && Wide(s, z) > w - 1) z -= 0.5f; var t = T(r, x, m - 9.5f, w, s, z, Mute, false, align); t.TipTitle = "No data score yet"; t.Tip = new() { ("", why) };
    }
}
