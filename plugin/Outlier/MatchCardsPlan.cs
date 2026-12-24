using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.MatchDayPlan;

namespace Outlier;

// The box before you leave for the match, and the two cards FM shows over the stadium before kick-off: a team's line-up, the league table.
// Each stands in the middle of the room it is given. A competition with a broadcast look of its own in FM keeps that (MatchDay).
internal static class MatchCardsPlan
{
    internal const float BoxW = 700, LineW = 1240, TableW = 1120, CardH = 640;
    private const uint Ground = 0x131A23, Card = 0x121922, CardRim = 0x4A5A6E, Rim = 0x2F3B49, Raised = 0x1D2632, Dark = 0x0B1016, Green = 0x35C46F, Amber = 0xF59A2F;
    private static float R(float v) => (float)Math.Round(v);

    // ---- "Proceed to match?" ---------------------------------------------------------------------------------------------------------------------------------

    // What stands in the box: whether it is all well (1), worth a look (0) or wrong (-1), and the words at both ends of its line
    internal static List<(int State, string What, string Said)> Checks(DayFacts f)
    {
        var o = new List<(int, string, string)>(); var us = f.Us; int n = us.Eleven.Count;
        if (n == 0) return o;
        string bench = us.Bench.Count == 0 ? "No substitutes" : us.Bench.Count == 1 ? "1 substitute" : $"{us.Bench.Count} substitutes";
        o.Add(n >= 11 ? (1, us.Shape == "" ? "Eleven picked" : $"Eleven picked, {us.Shape}", bench) : (-1, $"Only {DayRule.Count(n)} picked", bench));
        var hurt = us.Eleven.Concat(us.Bench).Where(m => m.Hurt).ToList();
        if (hurt.Count > 0)
        {
            int first = us.Eleven.Count(m => m.Hurt); string c = DayRule.Count(hurt.Count); c = char.ToUpperInvariant(c[0]) + c.Substring(1);
            string what = hurt.Count == 1 ? first == 1 ? "One of the eleven carries an injury" : "One substitute carries an injury" : first == 0 ? $"{c} substitutes carry injuries" : first == hurt.Count ? $"{c} of the eleven carry injuries" : $"{c} of them carry injuries";
            o.Add((0, what, DayRule.Names(hurt.Select(Shown).ToList(), s => Wide(s, 13.5f) < 250)));
        }
        return o;
    }

    internal static float BoxH(DayFacts f) => 142 + 14 + Math.Max(f.Settled && !f.Picked ? 0 : 1, Checks(f).Count) * 38 + 24 + 46 + 24 + (Wordy(f) ? Words(f) + 14 : 0);

    // FM's question is short. Where it has more to say (somebody can't play, too few on the bench) its words stand under the clubs, whole.
    private static bool Wordy(DayFacts f) => HomePlan.Slim(f.Title, 20) > BoxW - 2 - 300;
    private static float Words(DayFacts f) => ReportPlan.High(ReportPlan.Lines(f.Title, 14, BoxW - 54), 14);

    internal static Bx Box(DayFacts f, float w, float h)
    {
        float bh = BoxH(f);
        var page = new Bx { W = w, H = h };
        page.Add(new Bx { Key = "shade", W = w, H = h, Fill = 0x080C12, FillA = 0.3f, Do = "no" });   // (FM darkens the page behind by itself)
        var b = page.Add(new Bx { Key = "box", X = R((w - BoxW) / 2), Y = R((h - bh) * 0.46f), W = BoxW, H = bh, Fill = Ground, Edge = CardRim, Round = 10 });
        float iw = BoxW - 2; const float top = 142;
        var t = b.Add(new Bx { W = iw, H = top });
        HomePlan.Sides(t, iw, top, f.Home.H, f.Away.H, 178, false);
        if (f.Home.H.Team.Is) t.Add(new Bx { X = 28, Y = 23, W = 96, H = 96, Badge = f.Home.H.Team });
        if (f.Away.H.Team.Is) t.Add(new Bx { X = iw - 28 - 96, Y = 23, W = 96, H = 96, Badge = f.Away.H.Team });
        const float x = 150; float mw = iw - 2 * x;
        bool wordy = Wordy(f); string title = wordy ? "Proceed to match?" : Or(f.Title, "Proceed to match?"); float z = 33; while (z > 18 && HomePlan.Slim(title, z) > mw) z -= 1;
        HomePlan.Big(t, x, 38 + (46 - z * 1.4f) / 2, mw, title, z, White, 0);
        string opp = f.Them.H.Team.Is ? f.Them.H.Team.Name + (!f.Known ? "" : f.OursHome ? " at home" : " away") : "";
        string said = new[] { Joined(opp, f.League.Name, f.Time), Joined(opp, f.Time), opp }.First(s => Wide(s, 13) <= mw || s == opp);
        ReportPlan.Fit(t, x, 87, mw, said, 14, Soft, false, 0);
        var all = Checks(f); float y = top + 12;
        if (wordy) { float wh = Words(f); b.Add(new Bx { X = 26, Y = y + 4, W = iw - 52, H = wh, Text = f.Title, Size = 14, Ink = Amber, Wrap = true }); y += wh + 14; }
        for (int i = 0; i < all.Count; i++)
        {
            var (state, what, more) = all[i]; var l = b.Add(new Bx { X = 26, Y = y, W = iw - 52, H = 38 });
            if (i > 0) Hair(b, 26, y, iw - 52, 0.1f);
            if (state > 0) Tick(l, 1, 11, 16, Green); else ReportPlan.Cross(l, 0, 10, 18, state == 0 ? Amber : Loss);
            float ww = Wide(what, 14) + 12;
            T(l, 32, 9, ww, what, 14);
            CompSitePlan.Words(l, 32 + ww + 12, 19, iw - 52 - 44 - ww, more, 13.5f, Soft, false, 1);
            y += 38;
        }
        if (all.Count == 0) T(b, 26, y + 9, iw - 52, f.Settled && f.Picked ? "No team picked yet" : "", 14, Soft);
        float bw = (iw - 52 - 12) / 2, by = bh - 2 - 22 - 46;
        MatchDayPlan.Press(b, 26, by, bw, 46, Or(f.Yes, "Yes"), "yes", true);
        MatchDayPlan.Press(b, 26 + bw + 12, by, bw, 46, Or(f.No, "No"), "no", false);
        return page;
    }

    // The upper corners of a card, rounded as its own
    private const float C1 = 3.2f, C2 = 11;

    // ---- a team's line-up --------------------------------------------------------------------------------------------------------------------------------------

    private static readonly (float Disc, float Size)[] Sizes = { (62, 14), (54, 13.5f), (48, 13), (42, 12.5f), (36, 11.5f), (32, 10), (28, 8.5f) };

    // An eleven attacking upwards: each line across, moved apart until no words touch
    internal static (float Disc, float Size, (float X, float Y)[] At, bool Fit) Lay(IReadOnlyList<DayMan> men, float w, float h)
    {
        (float, float, (float, float)[], bool) last = default;
        foreach (var (d, z) in Sizes) { last = Try(men, w, h, d, z); if (last.Item4) break; }
        return last;
    }
    private static (float, float, (float X, float Y)[], bool) Try(IReadOnlyList<DayMan> men, float w, float h, float disc, float z)
    {
        const float edge = 10, air = 7; float tall = Tall(disc) + 4;
        var spots = Spots.Place(men.Select(m => m.Pos).ToList()); var at = new (float X, float Y)[men.Count];
        var wide = men.Select(m => Math.Max(PlateW(m, z) + 7 + Wide(Shown(m), z, true) + 3 + 7, disc + 2 * (FaceIcon + 5))).ToArray();
        var lines = Enumerable.Range(0, men.Count).GroupBy(i => Spots.Line(men[i].Pos).Row).OrderBy(g => g.Key).Select(g => g.OrderBy(i => spots[i].X).ToList()).ToList();
        bool fit = true;
        foreach (var row in lines)
        {
            float need = row.Sum(i => wide[i]) + air * (row.Count - 1);
            if (need > w - 2 * edge) { fit = false; float gap = (w - 2 * edge) / row.Count; for (int j = 0; j < row.Count; j++) at[row[j]].X = edge + gap * (j + 0.5f); continue; }
            for (int j = 0; j < row.Count; j++) at[row[j]].X = Math.Max(j == 0 ? edge + wide[row[0]] / 2 : at[row[j - 1]].X + (wide[row[j - 1]] + wide[row[j]]) / 2 + air, spots[row[j]].X * w);
            for (int j = row.Count - 1; j >= 0; j--) at[row[j]].X = Math.Min(j == row.Count - 1 ? w - edge - wide[row[j]] / 2 : at[row[j + 1]].X - (wide[row[j + 1]] + wide[row[j]]) / 2 - air, at[row[j]].X);
        }
        int n = lines.Count; var y = new float[n]; float lo = edge + tall / 2, hi = h - edge - tall / 2;
        float Need(int a, int b) { float most = (b - a) * 26; foreach (int i in lines[a]) foreach (int j in lines[b]) if (Math.Abs(at[i].X - at[j].X) < (wide[i] + wide[j]) / 2 + 4) most = Math.Max(most, tall); return most; }
        for (int b = 0; b < n; b++) { y[b] = Math.Min(hi, lines[b].Average(i => spots[i].Y) * h); for (int a = 0; a < b; a++) y[b] = Math.Min(y[b], y[a] - Need(a, b)); }
        for (int b = n - 1; b >= 0; b--) { y[b] = Math.Max(y[b], lo); for (int c = b + 1; c < n; c++) y[b] = Math.Max(y[b], y[c] + Need(b, c)); if (y[b] > hi + 0.5f) { fit = false; y[b] = hi; } }
        for (int b = 0; b < n; b++) foreach (int i in lines[b]) at[i].Y = y[b];
        return (disc, z, at, fit);
    }

    internal static Bx LineUp(DayFacts f, bool home, float w, float h)
    {
        var s = home ? f.Home : f.Away; bool ours = s == f.Us; const float bar = 70, pw = 700;
        var page = new Bx { W = w, H = h };
        var c = page.Add(new Bx { Key = "card", X = R((w - LineW) / 2), Y = R((h - CardH) / 2), W = LineW, H = CardH, Fill = Card, Edge = CardRim, Round = 12 });
        float iw = LineW - 2, ih = CardH - 2;
        var (back, fore) = Colours(s); uint ink = Ink(back, fore), club = HomePlan.Apart(back, fore) < 60 ? ink : fore;
        c.Add(new Bx { W = iw, H = bar, Fill = back, Round = 11 }); c.Add(new Bx { Y = 14, W = iw, H = bar - 14, Fill = back });
        var stripes = c.Add(new Bx { W = iw, H = bar, Sig = $"{back},{club}" });
        stripes.Draw = p =>
        {
            p.Area(new[] { 0, C2, 0.9f, 6.6f, C1, C1, 6.6f, 0.9f, C2, 0, 96, 0, 66, bar, 0, bar }, club, 1);
            foreach (var (from, wide, a) in new[] { (250f, 32f, 0.22f), (200f, 60f, 0.45f) }) p.Area(new[] { iw - from, 0, iw - from + wide, 0, iw - from + wide - 30, bar, iw - from - 30, bar }, club, a);
            p.Area(new[] { iw - 120, 0, iw - C2, 0, iw - 6.6f, 0.9f, iw - C1, C1, iw - 0.9f, 6.6f, iw, C2, iw, bar, iw - 150, bar }, club, 1);
        };
        string place = s.H.Place == "" ? "" : f.League.Is && char.IsDigit(s.H.Place[0]) && s.H.Place.Contains(", ") ? s.H.Place.Replace(", ", $" in the {f.League.Name}, ") : s.H.Place;
        var (name, z) = HomePlan.Name(s.H.Team, 560, 35); float nw = HomePlan.Slim(name, z) + 8;
        HomePlan.Big(c, 118, (bar - z * 1.4f) / 2, nw, name, z, ink);
        ReportPlan.Fit(c, 118 + nw + 10, bar / 2 - 9, iw - 300 - 118 - nw - 10, place, 14, ink);
        // the pitch
        float ph = ih - bar;
        var g = c.Add(new Bx { Y = bar, W = pw, H = ph, Sig = "pitch" });
        g.Draw = p =>
        {
            const float a = 0.15f, th = 1.5f, e = 8;
            for (int i = 0; i < 12; i++) p.Rect(0, ph * i / 12, pw, Math.Min(ph / 12 + 0.6f, ph - ph * i / 12), i % 2 == 0 ? 0x1A2823u : 0x17231Fu, 1);
            p.Path(new[] { e, e, pw - e, e, pw - e, ph - e, e, ph - e }, White, a, th, true); p.Line(e, ph / 2, pw - e, ph / 2, White, a, th); p.Ring(pw / 2, ph / 2, 94, White, a, th);
            foreach (var (d, bw) in new[] { (90f, 413f), (30f, 189f) }) { p.Path(new[] { (pw - bw) / 2, e, (pw - bw) / 2, e + d, (pw + bw) / 2, e + d, (pw + bw) / 2, e }, White, a, th); p.Path(new[] { (pw - bw) / 2, ph - e, (pw - bw) / 2, ph - e - d, (pw + bw) / 2, ph - e - d, (pw + bw) / 2, ph - e }, White, a, th); }
        };
        if (s.Eleven.Count == 0) T(g, 0, ph / 2 - 40, pw, f.Settled ? "The line-up isn't in yet" : "", 14, Soft, false, 0);
        else { var (d, size, at, _) = Lay(s.Eleven, pw, ph); for (int i = 0; i < at.Length; i++) Man(g, s, s.Eleven[i], at[i].X, at[i].Y, d, size, false); }
        // beside it: the club, who to watch, the bench
        c.Add(new Bx { X = pw, Y = bar, W = 1, H = ph, Fill = Rim });
        float x = pw + 24, rw = iw - x - 24, y = bar + 20;
        c.Add(new Bx { X = x, Y = y, W = 84, H = 84, Badge = s.H.Team });
        float tx = x + 100, tw = rw - 100, ty = y + (s.H.Form.Count > 0 ? 6 : 20);
        if (s.H.Form.Count > 0) { HomePlan.Form(c, tx, ty, 21, s.H.Form); ty += 29; }
        if (s.Shape != "") { ReportPlan.Fit(c, tx, ty, tw, s.Shape, 14, Txt); ty += 21; }
        if (s.Boss != "") ReportPlan.Fit(c, tx, ty, tw, $"Manager {s.Boss}", 14, Soft);
        y += 84 + 16;
        string star = ours ? s.Best : s.Scorer; var man = s.Eleven.Concat(s.Bench).FirstOrDefault(m => star != "" && star.StartsWith(m.P.Name + ","));
        if (man != null)
        {
            var k = c.Add(new Bx { X = x, Y = y, W = rw, H = 62, Fill = Raised, Round = 7 });
            HomePlan.Ringed(k, 14, 10, 42, man.P, back, 2);
            string figure = star.Substring(man.P.Name.Length + 1).Trim();
            Who(k, 70, 20, rw - 84, man.P, 0, 14); T(k, 70 + FaceIcon + 5, 33, rw - 84 - FaceIcon - 5, ours ? $"{figure}, your best average rating" : figure == "1" ? "1 goal, their top scorer" : $"{figure} goals, their top scorer", 13, Soft);
            y += 62 + 14;
        }
        HomePlan.Big(c, x, y, rw, "Substitutes", 17); y += 32;
        var bench = s.Bench; float room = ih - 14 - y;
        if (bench.Count == 0) { T(c, x, y + 4, rw, f.Settled ? "Not named yet" : "", 14, Soft); return page; }
        int rows = Math.Max(6, (bench.Count + 1) / 2); float row = Math.Min(40, room / rows), cw = (rw - 14) / 2, bz = Math.Min(14, row * 0.5f), bh = Math.Min(24, row - 3);
        for (int i = 0; i < bench.Count; i++)
        {
            var b = c.Add(new Bx { X = x + i / rows * (cw + 14), Y = y + i % rows * row, W = cw, H = row });
            Number(b, 0, (row - bh) / 2, 32, bh, bench[i].No, s, bz - 1);
            Who(b, 42, row / 2, cw - 42, bench[i].P, 0, bz);
        }
        return page;
    }

    // ---- the league table ------------------------------------------------------------------------------------------------------------------------------------------

    // Where a result would leave us if nothing else were played: the place, the points, and how that stands to the next above or below
    internal static (int Place, int Points, string Said)? After(DayFacts f, int result)
    {
        var all = f.Table; var us = all.FirstOrDefault(r => r.Ours); if (us == null) return null;
        var them = all.FirstOrDefault(r => r.Team.Is && r.Team.Name == f.Them.H.Team.Name && !r.Ours);
        static bool Num(string s, out int v) => int.TryParse((s ?? "").Replace("\u2212", "-").Replace("+", ""), System.Globalization.NumberStyles.AllowLeadingSign, Inv, out v);
        var t = new List<(CompRow R, int P, int D, int G)>();
        foreach (var r in all)
        {
            if (!Num(r.Points, out int p) || !Num(r.Diff, out int d) || !Num(r.Played, out int g)) return null;
            int mine = r == us ? result : r == them ? -result : 2;
            if (mine != 2) { g++; d += mine; p += mine > 0 ? 3 : mine == 0 ? 1 : 0; }
            t.Add((r, p, d, g));
        }
        t = t.OrderByDescending(q => q.P).ThenByDescending(q => q.D).ThenBy(q => all.IndexOf(q.R)).ToList();        // OrderBy keeps the order of equals
        int at = t.FindIndex(q => q.R == us); var u = t[at];
        string Said((CompRow R, int P, int D, int G) o, bool above)
        {
            int gap = Math.Abs(o.P - u.P); string name = o.R.Team.Name;
            string hand = o.G > u.G ? o.G - u.G == 1 ? ", a game in hand" : $", {DayRule.Count(o.G - u.G)} games in hand" : "";
            if (gap == 0) return o.D == u.D ? $"Level with {name}" : $"Level with {name}, {(above ? "worse" : "better")} difference";
            string n = DayRule.Count(gap); n = char.ToUpperInvariant(n[0]) + n.Substring(1);
            return above ? $"{n} behind {name}{hand}" : $"{n} ahead of {name}";
        }
        bool up = at > 0 && (result > 0 || result == 0 && !(at + 1 < t.Count && t[at + 1].P == u.P) || at + 1 >= t.Count);
        string said = up ? Said(t[at - 1], true) : at + 1 < t.Count ? Said(t[at + 1], false) : "";
        return (at + 1, u.P, said);
    }

    internal static Bx League(DayFacts f, float w, float h)
    {
        const float bar = 64, tw = 640;
        var page = new Bx { W = w, H = h };
        var c = page.Add(new Bx { Key = "card", X = R((w - TableW) / 2), Y = R((h - CardH) / 2), W = TableW, H = CardH, Fill = Card, Edge = CardRim, Round = 12 });
        float iw = TableW - 2, ih = CardH - 2;
        uint one = f.LeagueOne ?? 0x24344A, two = f.LeagueTwo is { } q && HomePlan.Apart(one, q) >= 40 ? q : Mix(one, White, 0.22), ink = Ink(one, White);
        c.Add(new Bx { W = iw, H = bar, Fill = one, Round = 11 }); c.Add(new Bx { Y = 14, W = iw, H = bar - 14, Fill = one });
        var stripes = c.Add(new Bx { X = iw - 420, W = 420, H = bar, Sig = $"{one},{two}" });
        stripes.Draw = p => { foreach (var (from, wide, a) in new[] { (60f, 30f, 0.2f), (120f, 70f, 0.3f) }) p.Area(new[] { from, 0, from + wide, 0, from + wide - 27, bar, from - 27, bar }, two, a); p.Area(new[] { 220, 0, 420 - C2, 0, 420 - 6.6f, 0.9f, 420 - C1, C1, 420 - 0.9f, 6.6f, 420, C2, 420, bar, 193, bar }, two, 0.4f); };
        if (f.League.Is) c.Add(new Bx { X = 20, Y = 11, W = 42, H = 42, Badge = f.League });
        var (name, z) = HomePlan.Name(f.League, 620, 30);
        HomePlan.Big(c, 76, (bar - z * 1.4f) / 2, 640, name, z, ink);
        T(c, iw - 22 - 180, bar / 2 - 10, 180, "Before kick-off", 14, Ink(Mix(one, two, 0.4), White), false, 1);
        LeagueRows(c, f, 20, bar + 6, tw, ih - bar - 6 - 12, true, 29);
        float x = 20 + tw + 24, rw = iw - x - 22, y = bar + 18;
        var ends = new[] { ("Win", 1, 0x35C46Fu), ("Draw", 0, 0xC9A33Au), ("Lose", -1, 0xEC5A60u) }.Select(e => (e.Item1, e.Item3, After(f, e.Item2))).Where(e => e.Item3 != null).ToList();
        if (ends.Count == 3)
        {
            T(c, x, y, rw, "Where this match can leave you", 14, Soft); y += 32;
            foreach (var (what, colour, end) in ends)
            {
                var (place, points, said) = end.Value;
                var b = c.Add(new Bx { X = x, Y = y, W = rw, H = 92, Fill = Raised, Round = 8 });
                b.Add(new Bx { W = 5, H = 92, Fill = colour, Round = 2.5f });
                HomePlan.Big(b, 22, 17, 120, what, 20);
                HomePlan.Big(b, rw - 20 - 110, 9, 110, LeagueGraph.Ordinal(place), 31, White, 1);
                T(b, rw - 20 - 110, 56, 110, points == 1 ? "1 point" : $"{points} points", 13.5f, Soft, false, 1);
                CompSitePlan.Words(b, 22, 65, rw - 22 - 20 - 86, said, 13.5f, Soft);
                y += 102;
            }
            y += 10;
        }
        var zones = f.Zones.Where(v => v.Name != "" && CompSitePlan.ZoneInk(v.Id) != null && f.Table.Any(r => r.Zone == v.Id)).ToList();
        if (zones.Count == 0) return page;
        T(c, x, y, rw, "Zones", 14, Soft); y += 28;
        for (int i = 0; i < Math.Min(8, zones.Count); i++)
        {
            float zx = x + i % 2 * (rw / 2 + 4), zy = y + i / 2 * 27;
            c.Add(new Bx { X = zx, Y = zy + 1, W = 4, H = 18, Fill = CompSitePlan.ZoneInk(zones[i].Id) ?? Steel, Round = 2 });
            CompSitePlan.Words(c, zx + 13, zy + 10, rw / 2 - 22, zones[i].Name, 13.5f, Txt);
        }
        return page;
    }
}
