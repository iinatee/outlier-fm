using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// One player's match, exactly over his own side's columns (owner 24 Dec 2026 15:00: "The individual player screen is good for what it shows, the buttons don't
// work & the design is still cartoonish"). Everything the large card had (MatchStageCard.cs) in the page's own look, with the rest of the match still to be seen
// beside it. StageCard.cs puts it on the screen, MatchNowBar.cs does what its buttons say.
internal static partial class MatchGrid
{
    internal const float ManH = 660;                                          // under this the lines stand too close: the whole is drawn smaller

    // Where it lies on a page of this size: over his side's table and pitches
    internal static (float X, float Y, float W, float H) ManAt(float w, float h, bool home) => Over(At(w, h, home ? 0 : 5, 0, 2, 4), w, home);

    // A part of the card in a frame of its own, with its heading as a bar (owner 26 Dec 2026, of 0.37: "The card could use slightly more framing throughout")
    private const float Skirt = 8;
    private static Bx Boxed(Bx t, float x, float y, float w, float h, string title = null, string aside = null)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Edge = Olr.Edge, Round = 5 }); if (title != null) Head(b, 0, w - 2, title, aside); return b;
    }

    internal static Bx Man(StageFacts f, NowMan m, StageMan k, bool season, float w, float h, bool menu = true, string pick = null, string list = "")
    {
        var n = f.Now; var s = n.Of(m.Home); bool played = MatchStage.Played(n, m), on = s.Men.Contains(m), ours = m.Home == n.OursHome; season |= !played; var all = MatchStage.On(n).ToList(); if (!all.Contains(m)) all.Add(m);
        var page = new Bx { W = w, H = h }; var t = Panel(page, "card", 0, 0, w, h); t.FillA = 1; t.Do = "card"; float iw = w - 2, ih = h - 2; uint c = MatchNowPlan.Mark(n, m.Home);
        // who he is: his face where a club has its badge
        const float hh = 88; HomePlan.Fields(t, iw, hh, 88, f.Side(m.Home), null, 5, false); t.Add(new Bx { X = 6, Y = 5, W = 78, H = 78, Fill = Olr.Bar, Round = 4 }); t.Add(new Bx { X = 8, Y = 7, W = 74, H = 74, Face = m.P });
        float right = iw - 40; void Between(float at) => t.Add(new Bx { X = at, Y = 10, W = 1, H = 44, Fill = Olr.Edge }); var x = t.Add(new Bx { X = iw - 32, Y = 7, W = 25, H = 25, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "close", Lit = true, TipTitle = "Close", Tip = new() }); x.Add(new Bx { X = 7, Y = 7, W = 10, H = 10, Sig = "x", Draw = p => { p.Line(0, 0, 9, 9, Ink, 1, 1.6f); p.Line(0, 9, 9, 0, Ink, 1, 1.6f); } });
        if (m.Rating > 0) { var rated = all.Where(q => q.Rating > 0).ToList(); string nth = NowRule.Nth(1 + rated.Count(q => q.Rating > m.Rating)); float nw = Room(nth, 13), ow = 52 + 6 + nw; T(t, right - 60, 9, 60, "Rating", 13, Grey, false, 1); T(t, right - ow, 33.5f, nw, nth, 13, Grey, false, 1).Live = "rank"; Rating(t, right, 43, m.Rating, "mark", 52); t.Add(new Bx { X = right - ow, Y = 5, W = ow, H = 54, Lit = true, TipTitle = "Rating", Tip = new() { ("Rank", $"{nth} of {rated.Count}") } }); right -= ow + 14; Between(right + 7); }
        if (m.Fit > 0) { float cw = Room("Condition", 13); T(t, right - cw, 9, cw, "Condition", 13, Grey, false, 1); T(t, right - 66, 32, 66, $"{Math.Min(100, m.Fit):0}%", 15, Condition(m.Fit), false, 1).Live = "fit"; right -= cw + 14; Between(right + 7); }
        if (!played && SharpStep(m.Sharp) > 0) { float cw = Room("Sharpness", 13); T(t, right - cw, 9, cw, "Sharpness", 13, Grey, false, 1); Sharp(t, right, 42, m, "sharp", 15); right -= cw + 14; Between(right + 7); }
        // how he feels has a place and a name of its own, not beside where he plays (owner 26 Dec 2026, of 0.36: "Body language next to positions doesn't work")
        if (m.Mood != "") { float mw = Math.Clamp(Math.Max(Room("Body language", 13), Room(m.Mood, 15)), 60, 132); T(t, right - mw, 9, mw, "Body language", 13, Grey, false, 1); ReportPlan.Fit(t, right - mw, 32, mw, m.Mood, 15, m.Mood is "Normal" ? Ink : Mind(m), false, 1).Live = "mood"; right -= mw + 14; Between(right + 7); }
        string name = m.P.Is ? m.P.Name : m.Says; float room = right - 106, big = 25; while (big > 16 && HomePlan.Slim(name, big) + 6 > room) big -= 0.5f; HomePlan.Big(t, 106, 21 - big * 0.7f, room, name, big);
        if (m.Pos != 0) Spot(t, 106, 48, 56, m.Pos);
        if (m.Hurt) { var j = Inj(m, true); j.X = m.Pos != 0 ? 170 : 106; j.Y = 40; if (j.X + j.W < right) t.Add(j); }
        { float dx = (m.Pos != 0 ? 170 : 106) + (m.Hurt ? Inj(m, true).W + 8 : 0); foreach (var q in Deeds(m, 21, right - dx - 6)) { q.X += dx; q.Y += 37.5f; t.Add(q); } }
        // under it what he plays, and at its end his number and his time: they have the whole width there
        string under = k.Roles != "" ? k.Roles : m.Plays, time = $"Number {m.No}, {(played ? MatchNowCard.Time(n, m) : "on the bench")}"; float tw = Math.Min(Room(time, 13), 220); ReportPlan.Fit(t, iw - 12 - tw, 61, tw, time, 13, Soft, false, 1).Live = "time"; if (under != "") ReportPlan.Fit(t, 106, 61, iw - 118 - tw - 16, under, 13, Grey).Live = "under"; Hr(t, 0, hh, iw);

        const float foot = 46; int lines = MatchNowCard.Lines(m).Length; float top = hh + 1 + Skirt, end = ih - foot - Skirt, lw = R((iw - 3 * Skirt) * 0.515f), mapH; bool map = played && s.Heat.Grids.ContainsKey(m.No); const float own = HeadH + 24;      // own: what the table has over and under its lines
        float lh = played ? Math.Max(17, Math.Min(28, (end - top - 286 - Skirt - own) / lines)) : 0, mid = played ? end - own - lh * lines : end + Skirt, high = mid - Skirt - top;
        // his figures set against the others' as a pizza: of this match or of his season
        var pie = Boxed(t, Skirt, top, lw, high, season ? "Season profile" : "Match profile"); if (played) Switch(pie, lw - 9, (HeadH - 24) / 2, season); Pie(pie, f, m, k, season, all, 2, HeadH, lw - 6, high - HeadH - 4);
        float rx = 2 * Skirt + lw, rw = iw - rx - Skirt;
        if (map)
        {
            var (al, ac) = MatchNowCard.Middle(s.Heat.Grids[m.No], s.Heat.Across, s.Heat.Along, s.Heat.Turned); var b = Boxed(t, rx, top, rw, high, "Heat map"); float gw = rw - 18;
            mapH = Math.Min(R(gw * 0.62f), high - HeadH - 62); var g = Lawn(b, 8, HeadH + 8, gw, mapH); if (s.Heat.Pics.GetValueOrDefault(m.No) is { } pic) g.Add(new Bx { W = gw, H = mapH, Pic = pic });
            T(b, 10, HeadH + mapH + 13, gw - 4, MatchNowCard.Where(al, ac).TrimEnd('.'), 13, Soft); int me = s.Net?.Men.FindIndex(z => z.No == m.No) ?? -1; if (me >= 0 && me < s.Net.From.Count && s.Net.From[me].Count > 0) ReportPlan.Fit(b, 10, HeadH + mapH + 33, (gw - 4) * 0.96f, "Main pass targets: " + string.Join(", ", s.Net.From[me].OrderByDescending(z => z.Scale).Take(3).Select(z => s.Net.Men[z.To].Name)), 13, Soft);
        }
        else { Season(t, k, rx, top, rw, high, played); var b = t.Kids[^1]; b.Edge = Olr.Edge; b.Round = 5; }
        if (played) Against(Boxed(t, Skirt, mid, iw - 2 * Skirt, end - mid), m, k, season, all, iw - 2 * Skirt - 2, lh * lines);

        // what FM lets you do with him
        t.Add(new Bx { Y = ih - foot, W = iw, H = foot, Fill = Olr.Bar, Round = 5 }); Hr(t, 0, ih - foot, iw); float bx = 12, by = ih - foot + 9; bool can = false; void Do(string text, string act, bool main = false, bool list = false) { float q = Wide(text, 14) + (list ? 38 : 24); var b = t.Add(new Bx { X = bx, Y = by, W = q, H = 28, Fill = main ? Field : Olr.Bar, Edge = main ? Olr.MainEdge : Olr.EdgeStrong, Round = 4, Do = act + m.No, Lit = true }); T(b, 11, 3.2f, q - 14, text, 14, main ? White : Ink); if (list) Chevron(b, q - 21, 10); bx += q + 6; can = true; }
        // a list of its own over the button, read off FM's menu of him: that menu itself lies at the foot of the screen, under the squad (owner 25 Dec 2026, 85). What
        // couldn't be read opens there still
        float lx = -1; void List(string text, string key, bool main = false) { bool own = key is "sub" or "on" || !k.Listed || k.Lists.ContainsKey(key); if (list == key) lx = bx; Do(text, $"say:{key}:", main, true); if (own) t.Kids[^1].Do = "list:" + key; }
        // a change FM has taken waits for the next break in play: till then he is no longer in FM's squad bar, or already is, and nothing can be told to him (owner 26 Dec 2026, of
        // 0.36: "I don't think any actually make any change". It had been made, and nothing here said so)
        var (off, next) = f.Coming.Find(c => c.Off == m || c.On == m); bool waits = off != null;
        if (waits) { float uw = Wide(f.Coming.Count > 1 ? "Undo all" : "Undo", 14) + 24; ReportPlan.Fit(t, 12, by + 4, iw - 24 - 60 - uw - 12, off == m ? $"{next.Says} comes on for {m.Says} at the next stoppage" : $"Comes on for {off.Says} at the next stoppage", 14, Good); bx = iw - 12 - 60 - uw; Press(t, bx, by, f.Coming.Count > 1 ? "Undo all" : "Undo", "undo", false, 28, uw); can = true; list = list.StartsWith("did:", StringComparison.Ordinal) ? list : ""; }
        else if (ours && on && menu) { List("Substitute", "sub", true); List("Roles", "role"); Do("Instructions", "say:inst:"); List("Shout", "shout"); List("Tweak", "tweak"); }
        else if (ours && menu && !m.Red && !(m.Off > 0)) { List("Bring on", "on", true); Do("Actions", "say:menu:", false, true); } else if (pick != null) Do(pick, "pick:", true); else if (!ours && menu) Do("Opposition instructions", "say:oppo:", true);
        if (!can) T(t, 12, by + 4, 300, ours ? m.Red ? "Sent off" : m.Off > 0 ? "Substituted off" : "" : "", 13, Grey);
        float ax = iw - 12 - 53; foreach (bool back in new[] { true, false }) { var a = t.Add(new Bx { X = ax, Y = by, W = 25, H = 28, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = back ? "man:back" : "man:next", Lit = true, TipTitle = back ? "Previous player" : "Next player", Tip = new() }); a.Add(new Bx { X = 7, Y = 7, W = 9, H = 13, Sig = back ? "<" : ">", Draw = p => p.Path(back ? new[] { 7f, 1f, 2f, 6.5f, 7f, 12f } : new[] { 2f, 1f, 7f, 6.5f, 2f, 12f }, Ink, 1, 1.6f) }); ax += 28; }
        if (list.StartsWith("did:", StringComparison.Ordinal)) { float dw = Math.Min(iw - 24, Wide(list[4..], 14) + 44); var d = page.Add(new Bx { Key = "did", X = 12, Y = by - 40, W = dw, H = 32, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4 }); d.Add(new Bx { X = 11, Y = 9, W = 14, H = 12, Sig = "did", Draw = p => p.Path(new[] { 1f, 6f, 5f, 10f, 12f, 1f }, Olr.Good, 1, 2) }); ReportPlan.Fit(d, 32, 5.2f, dw - 42, list[4..], 14, Ink); }
        else if (lx >= 0) Listed(page, s, m, k, n, list, lx, by - 5, iw, by - 12, f.Coming);
        return page;
    }

    private static readonly (string Key, string Head)[] _roles = { ("role", "In possession"), ("oop", "Out of possession") };
    // What can be chosen, over the button that opened it: his roles side by side, a shout, a tweak, who comes on for him or who goes off
    private static void Listed(Bx t, NowSide side, NowMan m, StageMan k, NowFacts n, string key, float x, float foot, float iw, float most, List<(NowMan Off, NowMan On)> coming)
    {
        const float rh = 29; var cols = new List<(string Head, List<(string Name, string Do)> L, List<NowMan> Men)>();
        if (key is "sub" or "on") { var men = (key == "sub" ? side.Rest.Where(q => !(q.Off > 0) && !q.Red && !coming.Any(c => c.On == q)) : side.Men.Where(q => !q.Red && !coming.Any(c => c.Off == q))).ToList(); if (n.Subs == 0) men.Clear(); cols.Add((n.Subs == 0 ? "No substitutions left" : key == "sub" ? $"On for {m.Says}" : $"Off for {m.Says}", men.Select(q => (q.Says, key == "sub" ? $"say:sub:{m.No}:{q.No}" : $"say:sub:{q.No}:{m.No}")).ToList(), men)); }
        else foreach (var (q, head) in key == "role" ? _roles : new[] { (key, key == "shout" ? "Touchline shouts" : "Tweaks") }) if (k.Lists.TryGetValue(q, out var l) && l.Count > 0) cols.Add((head, l, null));
        if (cols.Count == 0) cols.Add(("Loading", new(), null));
        var wide = cols.Select(c => Math.Max(Wide(c.Head, 13) + 24, c.L.Count == 0 ? 0 : c.L.Max(q => Wide(q.Name, 14)) + (c.Men == null ? 48 : c.Men.Any(q => q.Pos != 0) ? 176 : 134 + (c.Men.Any(q => SharpStep(q.Sharp) > 0) ? 112 : 0) + c.Men.Max(q => Wide(q.Plays, 13))))).ToList(); float w = Math.Min(wide.Sum() + 2, iw - 16), h = Math.Min(cols.Max(c => c.L.Count) * rh + HeadH + 8, most); bool scroll = cols.Max(c => c.L.Count) * rh + HeadH + 8 > most;
        var b = t.Add(new Bx { Key = "list", X = Math.Clamp(x, 8, iw - 8 - w), Y = foot - h, W = w, H = h, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6, Do = "stay" }); float cx = 0, grow = (w - 2) / wide.Sum();
        for (int c = 0; c < cols.Count; c++)
        {
            var (head, l, men) = cols[c]; float cw = wide[c] * grow; T(b, cx + 12, 5, cw - 16, head, 13, Grey); if (key == "sub" && men != null && men.Any(z => SharpStep(z.Sharp) > 0)) { T(b, cx + cw - 165, 5.5f, 76, "Sharpness", 12, Grey, false, 1); T(b, cx + cw - 82, 5.5f, 70, "Condition", 12, Grey, false, 1); } if (c > 0) b.Add(new Bx { X = cx, Y = 8, W = 1, H = h - 18, Fill = Olr.Edge });
            var into = b.Add(new Bx { X = cx + 1, Y = HeadH, W = cw - 1, H = h - HeadH - 6, Scrolls = scroll && l.Count * rh > h - HeadH - 6, Sig = scroll ? "list" + c : null });
            for (int i = 0; i < l.Count; i++)
            {
                bool now = men == null && k.Roles.Split(", ") is var plays && key == "role" && l[i].Name == plays[Math.Min(c, plays.Length - 1)]; var r = into.Add(new Bx { X = 4, Y = i * rh, W = cw - (into.Scrolls ? 20 : 10), H = rh - 1, Round = 4, Do = now ? "stay" : l[i].Do, Lit = !now, Hot = Olr.Picked, Fill = now ? Olr.Picked : null });
                if (men == null) { ReportPlan.Fit(r, 9, 4.5f, r.W - 18, l[i].Name, 14, now ? White : Ink); continue; }
                var q = men[i]; bool spot = men.Any(z => z.Pos != 0); bool sharp = !spot && men.Any(z => SharpStep(z.Sharp) > 0); if (q.Pos != 0) Spot(r, 6, 14, 50, q.Pos); float nx = spot ? 64 : 9; ReportPlan.Fit(r, nx, 4.5f, r.W - nx - 92, q.Says, 14, q.Hurt ? HarmWord(q.Knock) : Ink); if (!spot && q.Plays != "") { float px = 9 + men.Max(z => Wide(z.Says, 14)) + 14; ReportPlan.Fit(r, px, 5, r.W - px - 52 - (sharp ? 96 : 0), q.Plays, 13, Grey); } if (sharp) Sharp(r, r.W - 83, 14, q, null); if (q.Fit > 0) T(r, r.W - (spot ? 90 : 46), 4.5f, 40, $"{Math.Min(100, q.Fit):0}%", 13, Condition(q.Fit), false, 1); if (q.Rating > 0) T(r, r.W - 44, 4.5f, 36, q.Rating.ToString("0.0", Inv), 13, MarkInk(q.Rating), false, 1);
            }
            cx += cw;
        }
    }

    private static void Switch(Bx t, float right, float y, bool season)
    {
        float a = 58, b = 62, x = right - a - b; var s = t.Add(new Bx { X = x, Y = y, W = a + b, H = 23, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4 }); foreach (bool q in new[] { false, true }) { var o = s.Add(new Bx { X = q ? a : 0, W = (q ? b : a) - 2, H = 21, Do = q ? "pie:season" : "pie:match", Lit = true, Round = 4, Fill = q == season ? Field : Olr.Bar }); T(o, 0, 1, (q ? b : a) - 2, q ? "Season" : "Match", 12.5f, q == season ? White : Soft, false, 0); }
    }

    // most: no more slices than that, and always an even number of them then
    private static void Pie(Bx card, StageFacts f, NowMan m, StageMan k, bool season, List<NowMan> all, float x, float y, float w, float h, int most = 0)
    {
        var t = card.Add(new Bx { X = x, Y = y, W = w, H = h }); var l = season ? k.Season.Select(q => (What: q.Item1.Replace(" / 90", ""), Value: q.Item2, Pct: q.Item3)).ToList() : MatchNowCard.Lines(m).Where(q => q.At is not (NowRule.Foul or NowRule.Km)).Select(q => (What: q.Name, Value: MatchStage.Told(m, q), Pct: MatchStage.Pct(all, m, q.At, q.Less))).ToList();
        if (most > 0) { l = l.Where(q => q.Value != "").Take(most).ToList(); if (l.Count % 2 == 1) l.RemoveAt(l.Count - 1); }
        if (l.Count == 0) { T(t, 12, h / 2 - 10, w - 24, k.Settled ? "No season stats yet" : "Loading", 13, Grey, false, 0); return; }
        if (season && k.Against != "")
        {
            // whom he is compared with, whole: on a second line where one is too short
            var said = Lines(k.Against, w - 20, 12); float under = 4 + 17 * (said.Count + 1); T(t, 10, h - under, w - 20, MatchStage.Elsewhere(m, k) is { Length: > 0 } best ? "Per 90 minutes. " + best : "Per 90 minutes", 12, Grey, false, 0); for (int i = 0; i < said.Count; i++) ReportPlan.Fit(t, 10, h - under + 17 * (i + 1), w - 20, said[i], 12, Grey, false, 0); h -= under + 6;
        }
        float d = Math.Min(h - 72, w - 176), cx = w / 2, cy = h / 2; HomePlan.Wheel(t, l.Select(q => new Spoke { Label = q.What, Value = q.Pct, Low = 0, High = 100 }).ToList(), cx - d / 2, cy - d / 2, d, "man");
        // a slice says what its row in the comparison says. Not on the pages where the match stands still: no such table there
        if (most == 0) { var told = Mates(m, k, season, all).GroupBy(q => q.Name).ToDictionary(g => g.Key, g => g.First().Tip); t.Kids[^1].Pie.Says = i => (l[i].What, told.TryGetValue(l[i].What, out var rows) ? rows : new() { (season ? "Season" : "This match", l[i].Value) }); }
        var at = new List<(int I, float X, float Room, sbyte Al, string What, string Under, float Y)>();
        for (int i = 0; i < l.Count; i++)
        {
            double a = i * 2 * Math.PI / l.Count; float sx = (float)Math.Sin(a), sy = -(float)Math.Cos(a), px = cx + (d / 2 + 9) * sx, py = cy + (d / 2 + 9) * sy; sbyte al = Math.Abs(sx) < 0.2f ? (sbyte)0 : sx > 0 ? (sbyte)-1 : (sbyte)1; if (al == 0) py += sy < 0 ? -9 : 10;
            float room = al == 0 ? 150 : al < 0 ? w - px - 4 : px - 4, lx = al == 0 ? px - 75 : al < 0 ? px : 4; py = Math.Clamp(py, 17, h - 16); // a long name on two lines, in the middle of its place as the short ones are
            string what = l[i].What, rest = ""; if (Wide(what, 11.5f) > room && what.IndexOf(' ') is > 0 and var cut) { (what, rest) = (what[..cut], what[(cut + 1)..]); py = Math.Clamp(py - 7, 17, h - 30); }
            at.Add((i, lx, room, al, what, rest, py));
        }
        // those of one side one under another: where two would touch, both give way, the upper one first
        foreach (sbyte side in new sbyte[] { -1, 1 })
        {
            var those = Enumerable.Range(0, at.Count).Where(i => at[i].Al == side).OrderBy(i => at[i].Y).ToList(); float Tall(int i) => at[i].Under != "" ? 44 : 30; float free = those.Count < 2 ? 0 : Math.Min(2, (h - those.Sum(Tall)) / (those.Count - 1));
            void To(int i, float y) { var q = at[i]; q.Y = y; at[i] = q; }
            for (int j = those.Count - 2; j >= 0; j--) { float over = at[those[j]].Y + Tall(those[j]) + free - at[those[j + 1]].Y; if (over > 0) To(those[j], Math.Max(17, at[those[j]].Y - over)); }
            for (int j = 1; j < those.Count; j++) { float over = at[those[j - 1]].Y + Tall(those[j - 1]) + free - at[those[j]].Y; if (over > 0) To(those[j], at[those[j]].Y + over); }
        }
        // what was moved up or down is beside another part of the circle now: clear of it, however wide that is (the owner's pictures of 0.39: "0.95" and "37.1" stood in it)
        for (int j = 0; j < at.Count; j++)
        {
            var q = at[j]; if (q.Al == 0) continue; float top = q.Y - 15 - cy, foot = q.Y + (q.Under != "" ? 29 : 15) - cy, near = top > 0 ? top : foot < 0 ? -foot : 0, r = d / 2 + 5; if (near >= r) continue;
            float out_ = (float)Math.Sqrt(r * r - near * near), px = q.Al < 0 ? Math.Max(q.X, cx + out_) : Math.Min(q.X + q.Room, cx - out_); q.X = q.Al < 0 ? px : 2; q.Room = q.Al < 0 ? w - px - 2 : px - 2; at[j] = q;
        }
        foreach (var (i, lx, room, al, what, rest, py) in at)
        {
            T(t, lx, py - 17, room, l[i].Value, 13, White, true, al).Live = season ? null : "pv" + i; ReportPlan.Fit(t, lx, py - 1, room, what, 12, Soft, false, al).About("man", l[i].What); if (rest != "") ReportPlan.Fit(t, lx, py + 13, room, rest, 12, Soft, false, al).About("man", l[i].What);
        }
    }

    // Broken in two at the comma, or else the space, that leaves neither line too long and both about the same
    private static List<string> Lines(string s, float w, float size)
    {
        if (Wide(s, size) <= w) return new() { s }; (int At, float W) best = (-1, float.MaxValue);
        for (int i = 1; i < s.Length - 1; i++) if (s[i] == ' ') { float wide = Math.Max(Wide(s[..i], size), Wide(s[(i + 1)..], size)); if (wide <= w && s[i - 1] == ',') wide *= 0.7f; if (wide < best.W) best = (i, wide); }
        return best.At < 0 ? new() { s } : new() { s[..best.At], s[(best.At + 1)..] };
    }

    // One figure of the comparison: how far its bar goes, 0 to 1
    private sealed record Mate(string Name, string Value, string Median, float Part, uint Ink, string Rank, List<(string, string)> Tip);
    private static List<Mate> Mates(NowMan m, StageMan k, bool season, List<NowMan> all)
    {
        // of the season: against the players of his position, on the same scale as the match: nothing at the left, the most any of them has at the right
        if (season) return k.Season.Select(q =>
        {
            bool told = q.Value.Any(char.IsDigit), ranked = k.Among.TryGetValue(q.What, out var a) && told; string name = q.What.Replace(" / 90", ""), nth = ranked ? NowRule.Nth(a.Rank) : "-";
            var tip = new List<(string, string)> { (q.What.EndsWith(" / 90", StringComparison.Ordinal) ? "Per 90 minutes" : "Season", q.Value) }; if (ranked) { tip.Add(("Median", a.Median)); tip.Add(("Mean", a.Mean)); tip.Add(("Rank", $"{nth} of {a.Of}")); }
            return new Mate(name, told ? q.Value : "", ranked ? a.Median : "", ranked ? a.Part : 0, ranked ? Scale.Band(q.Pct) : Nought, nth, tip);
        }).ToList();
        return MatchNowCard.Lines(m).Select(q =>
        {
            var said = all.Where(z => z.V[q.At] >= 0).ToList(); double v = m.V[q.At], most = said.Count == 0 ? 0 : said.Max(z => z.V[q.At]); var mids = Guards.Middle(said.Select(z => z.V[q.At])) ?? default; bool told = v > 0; string nth = told ? NowRule.Nth(MatchStage.Place(all, m, q.At, q.Less)) : "-";
            string Write(double x) => NowRule.Write(Math.Round(x, q.How == 'g' ? 2 : 1), q.How == 'n' && x != Math.Floor(x) ? 'k' : q.How) + (q.How == 'k' ? " km" : ""); var tip = new List<(string, string)> { ("Rank", told ? $"{nth} of {all.Count}" : "None yet"), ("Median", Write(mids.Mid)), ("Mean", Write(mids.Mean)) }; if (most > 0) tip.Add(("Most", $"{Write(most)}, {said.First(z => z.V[q.At] == most).Says}"));
            return new Mate(q.Name, MatchStage.Told(m, q), said.Count > 0 ? Write(mids.Mid) : "", told && most > 0 ? (float)(v / most) : 0, told ? Scale.Band(MatchStage.Pct(all, m, q.At, q.Less)) : Nought, nth, tip);
        }).ToList();
    }

    // His figures under one another, each a bar in the colour of how he does: of this match against all 22, of his season against those of
    // his position. No line at the median (owner 27 Dec 2026, of 0.45: "Take out the median lines. Doesn't work here."); it is a column beside the bars, the mean is under the mouse (owner 27 Dec 2026, asked if the table
    // goes to the median like the graphs: "Pick whichever is cleanest"; before that 26 Dec 2026, of 0.40, where the season had the percentile with
    // the line in the middle of every bar: "Median being the line is dumb. Have it be average for both and don't list what the line is")
    private static void Against(Bx t, NowMan m, StageMan k, bool season, List<NowMan> all, float w, float room)
    {
        Head(t, 0, w, season ? "Compared with position" : "Compared with all players"); var l = Mates(m, k, season, all); if (l.Count == 0) { T(t, 12, HeadH + 24, w - 24, k.Settled ? "No season stats yet" : "Loading", 13, Grey, false, 0); return; }
        const float nameW = 148, valW = 88, midW = 66, rankW = 54; float sx = 12 + nameW, vx = w - 12 - rankW - midW - valW, sw = vx - sx - 12, hy = HeadH - 1, y = HeadH + 20, rh = Math.Min(28, room / l.Count);
        T(t, vx, hy, valW, season ? "Season" : "This match", 12.5f, Grey, false, 1); T(t, w - 12 - rankW - midW, hy, midW, "Median", 12.5f, Grey, false, 1); T(t, w - 12 - rankW, hy, rankW, "Rank", 12.5f, Grey, false, 1);
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; float mid = rh / 2, x = sx - 12, tall = Math.Min(10, rh - 8); var r = t.Add(new Bx { X = 12, Y = y + i * rh, W = w - 24, H = rh, TipTitle = q.Name, Tip = q.Tip }).About("man", q.Name); Hr(r, 0, 0, w - 24);
            ReportPlan.Fit(r, 0, mid - 9.5f, nameW - 8, q.Name, 13, Ink); r.Add(new Bx { X = x, Y = mid - tall / 2, W = sw, H = tall, Fill = MatchStage.Track, Round = 2 }); if (q.Part > 0) r.Add(new Bx { X = x, Y = mid - tall / 2, W = Math.Max(3, sw * q.Part), H = tall, Fill = q.Ink, Round = 2 });
            ReportPlan.Fit(r, vx - 12, mid - 9.5f, valW, q.Value, 13, q.Part > 0 ? White : Soft, false, 1).Live = "a" + i; T(r, w - 24 - rankW - midW, mid - 9.5f, midW, q.Median, 13, Soft, false, 1).Live = "m" + i; T(r, w - 24 - rankW, mid - 9.5f, rankW, q.Rank, 13, q.Ink, false, 1).Live = "r" + i;
        }
    }

    // Where there is no map of him yet: what he has done before this match
    private static void Season(Bx t, StageMan k, float x, float y, float w, float h, bool brief, string title = "Season stats")
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h }); Head(b, 0, w, title, k.Settled || k.Facts.Count > 0 ? "" : "Loading"); float rh = 25, at = HeadH; foreach (var (what, v) in k.Facts) { if (at + rh > h - 4) return; Hr(b, 12, at, w - 24); ReportPlan.Fit(b, 12, at + 3, w - 90, what, 13, Soft); T(b, w - 92, at + 3, 80, v, 13, White, false, 1); at += rh; }
        if (k.Last.Count == 0 || at + (brief ? 30 : 60) > h) return; if (!brief) { at += 8; Head(b, at, w, "Last five matches"); at += HeadH; }
        foreach (var (o, s, r) in k.Last) { if (at + rh > h - 4) return; Hr(b, 12, at, w - 24); ReportPlan.Fit(b, 12, at + 3, w - 144, o, 13, Soft); T(b, w - 130, at + 3, 60, s, 13, Ink, false, 1); T(b, w - 62, at + 3, 50, r.ToString("0.00", Inv), 13, MarkInk(r), false, 1); at += rh; }
    }
}
