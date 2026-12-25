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
    private const uint Ground = Olr.Well, Card = Olr.Well, CardRim = Olr.EdgeStrong, Rim = Olr.Rule, Raised = Olr.Bar, Dark = Olr.Deep, Green = Olr.Good, Amber = Olr.Amber;
    private static float R(float v) => (float)Math.Round(v);

    // ---- "Proceed to match?" ---------------------------------------------------------------------------------------------------------------------------------

    // What stands in the box: whether it is all well (1), worth a look (0) or wrong (-1), and the words at both ends of its line
    internal static List<(int State, string What, string Said)> Checks(DayFacts f)
    {
        var o = new List<(int, string, string)>(); var us = f.Us; int n = us.Eleven.Count;
        if (n == 0) return o;
        string bench = us.Bench.Count == 0 ? "No substitutes" : us.Bench.Count == 1 ? "1 substitute" : $"{us.Bench.Count} substitutes";
        o.Add(n >= 11 ? (1, us.Shape == "" ? "11 players selected" : $"11 players selected, {us.Shape}", bench) : (-1, n == 1 ? "Only 1 player selected" : $"Only {n} players selected", bench));
        var hurt = us.Eleven.Concat(us.Bench).Where(m => m.Hurt).ToList();
        if (hurt.Count > 0)
        {
            int first = us.Eleven.Count(m => m.Hurt); int rest = hurt.Count - first;
            string starters = first == 1 ? "1 starter" : $"{first} starters", bench2 = rest == 1 ? "1 substitute" : $"{rest} substitutes", what = (first == 0 ? bench2 : rest == 0 ? starters : $"{starters} and {bench2}") + " injured";
            o.Add((0, what, DayRule.Names(hurt.Select(Shown).ToList(), s => Wide(s, 13.5f) < 250)));
        }
        return o;
    }

    internal static float BoxH(DayFacts f) => 142 + 14 + Math.Max(f.Settled && !f.Picked ? 0 : 1, Checks(f).Count) * 38 + 24 + 46 + 24 + (Wordy(f) ? Words(f) + 14 : 0);

    // FM's question is short. Where it has more to say (somebody can't play, too few on the bench) its words stand under the clubs, whole.
    private const float BoxBlock = 152, BoxSide = BoxBlock + HomePlan.Trim + 13;
    private static bool Wordy(DayFacts f) => HomePlan.Slim(f.Title, 20) > BoxW - 2 - 2 * BoxSide;
    private static float Words(DayFacts f) => ReportPlan.High(ReportPlan.Lines(f.Title, 14, BoxW - 54), 14);

    // ---- Instant Result: the same clubs over FM's question and, where there are any, its match plans (Nathan 25 Dec 2026; screens/fm-windows/v1)
    private const float PlanH = 38;
    private static float AskH(DayFacts f) => Math.Max(24, ReportPlan.High(ReportPlan.Lines(f.Title, 15, BoxW - 54), 15));
    internal static float InstantH(DayFacts f) => 142 + 18 + AskH(f) + 18 + (f.Plan != "" ? PlanH + 22 : 0) + 46 + 26;
    // where the list of match plans stands in the page: FM's own is opened there
    internal static (float X, float Y, float W, float H) PlanAt(DayFacts f, float w, float h) => (R((w - BoxW) / 2) + 1 + 26 + 110, R((h - InstantH(f)) * 0.46f) + 1 + 142 + 18 + AskH(f) + 18, BoxW - 2 - 52 - 110, PlanH);

    internal static Bx Instant(DayFacts f, float w, float h)
    {
        float bh = InstantH(f), iw = BoxW - 2; const float top = 142;
        var page = new Bx { W = w, H = h };
        page.Add(new Bx { Key = "shade", W = w, H = h, Fill = Olr.Deep, FillA = 0.3f });
        var b = page.Add(new Bx { Key = "box", X = R((w - BoxW) / 2), Y = R((h - bh) * 0.46f), W = BoxW, H = bh, Fill = Ground, Edge = CardRim, Round = 10 });
        Clubs(b, f, iw, top, Or(f.Heading, "Instant Result"));
        b.Add(new Bx { X = 26, Y = top + 18, W = iw - 52, H = AskH(f), Text = f.Title, Size = 15, Ink = Txt, Wrap = true });
        if (f.Plan != "")
        {
            float y = top + 18 + AskH(f) + 18; T(b, 26, y + 8, 104, "Match plan", 14, Soft);
            var l = b.Add(new Bx { X = 136, Y = y, W = iw - 52 - 110, H = PlanH, Fill = Raised, Edge = Olr.ActionEdge, Round = Olr.Chip }); float lw = iw - 52 - 112;
            T(l, 13, 8, lw - 48, f.Plan, 14, Txt);
            l.Add(new Bx { X = lw - 28, Y = 12, W = 14, H = 12, Sig = "down" }).Draw = p => p.Path(new[] { 2f, 3f, 7f, 8f, 12f, 3f }, Txt, 1, 1.8f);
            l.Add(new Bx { W = lw, H = PlanH - 2, Round = Olr.Chip, Do = "plan", Lit = true });
        }
        float bw = (iw - 52 - 12) / 2, by = bh - 2 - 24 - 46;
        MatchDayPlan.Press(b, 26, by, bw, 46, Or(f.Yes, "Confirm"), "yes", true); MatchDayPlan.Press(b, 26 + bw + 12, by, bw, 46, Or(f.No, "Cancel"), "no", false);
        return page;
    }

    // Both clubs over a box, the question between them and which match it is about
    private static void Clubs(Bx b, DayFacts f, float iw, float top, string title)
    {
        var t = b.Add(new Bx { W = iw, H = top });
        HomePlan.Fields(t, iw, top, BoxBlock, f.Home.H, f.Away.H, 9, false);
        if (f.Home.H.Team.Is) t.Add(new Bx { X = 28, Y = 23, W = 96, H = 96, Badge = f.Home.H.Team });
        if (f.Away.H.Team.Is) t.Add(new Bx { X = iw - 28 - 96, Y = 23, W = 96, H = 96, Badge = f.Away.H.Team });
        const float x = BoxSide; float mw = iw - 2 * x, z = 33; while (z > 18 && HomePlan.Slim(title, z) > mw) z -= 1;
        HomePlan.Big(t, x, 38 + (46 - z * 1.4f) / 2, mw, title, z, White, 0);
        string opp = f.Them.H.Team.Is ? f.Them.H.Team.Name + (!f.Known ? "" : f.OursHome ? " at home" : " away") : "";
        string said = new[] { Joined(opp, f.League.Name, f.Time), Joined(opp, f.Time), opp }.First(s => Wide(s, 13) <= mw || s == opp);
        ReportPlan.Fit(t, x, 87, mw, said, 14, Soft, false, 0);
    }

    internal static Bx Box(DayFacts f, float w, float h)
    {
        float bh = BoxH(f);
        var page = new Bx { W = w, H = h };
        page.Add(new Bx { Key = "shade", W = w, H = h, Fill = Olr.Deep, FillA = 0.3f, Do = "no" });   // (FM darkens the page behind by itself)
        var b = page.Add(new Bx { Key = "box", X = R((w - BoxW) / 2), Y = R((h - bh) * 0.46f), W = BoxW, H = bh, Fill = Ground, Edge = CardRim, Round = 10 });
        float iw = BoxW - 2; const float top = 142;
        bool wordy = Wordy(f); Clubs(b, f, iw, top, wordy ? "Proceed to match?" : Or(f.Title, "Proceed to match?"));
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
        if (all.Count == 0) T(b, 26, y + 9, iw - 52, f.Settled && f.Picked ? "No team selected" : "", 14, Soft);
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
        const float block = 96, nx = block + HomePlan.Trim + 17;
        string place = s.H.Place == "" ? "" : f.League.Is && char.IsDigit(s.H.Place[0]) && s.H.Place.Contains(", ") ? s.H.Place.Replace(", ", $" in the {f.League.Name}, ") : s.H.Place;
        var (name, z) = HomePlan.Name(s.H.Team, 560, 35); float nw = HomePlan.Slim(name, z) + 8;
        HomePlan.Fields(c, iw, bar, Math.Min(iw - 100, nx + nw + 10 + (place == "" ? 0 : Wide(place, 14)) + 90), s.H, null, 11, false); Hair(c, 0, bar - 1, iw, 0.14f);
        if (s.H.Team.Is) c.Add(new Bx { X = (block - 54) / 2, Y = (bar - 54) / 2, W = 54, H = 54, Badge = s.H.Team });
        HomePlan.Big(c, nx, (bar - z * 1.4f) / 2, nw, name, z, White);
        ReportPlan.Fit(c, nx + nw + 10, bar / 2 - 9, iw - 300 - nx - nw - 10, place, 14, HomePlan.OnField);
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
        if (s.Eleven.Count == 0) T(g, 0, ph / 2 - 40, pw, f.Settled ? "No line-up yet" : "", 14, Soft, false, 0);
        else { var (d, size, at, _) = Lay(s.Eleven, pw, ph); for (int i = 0; i < at.Length; i++) Man(g, s, s.Eleven[i], at[i].X, at[i].Y, d, size, false); }
        // beside it: the club, who to watch, the bench
        c.Add(new Bx { X = pw, Y = bar, W = 1, H = ph, Fill = Rim });
        float x = pw + 24, rw = iw - x - 24, y = bar + 20;
        float ty = y;
        if (s.H.Form.Count > 0) { HomePlan.Form(c, x, ty, 21, s.H.Form); ty += 29; }
        if (s.Shape != "") { ReportPlan.Fit(c, x, ty, rw, s.Shape, 14, Txt); ty += 21; }
        if (s.Boss != "") { ReportPlan.Fit(c, x, ty, rw, $"Manager {s.Boss}", 14, Soft); ty += 21; }
        if (ty > y) y = ty + 14;
        string star = ours ? s.Best : s.Scorer; var man = s.Eleven.Concat(s.Bench).FirstOrDefault(m => star != "" && star.StartsWith(m.P.Name + ","));
        if (man != null)
        {
            var k = c.Add(new Bx { X = x, Y = y, W = rw, H = 62, Fill = Raised, Round = 7 });
            HomePlan.Ringed(k, 14, 10, 42, man.P, HomePlan.Colours(s.H).Item1, 2);
            string figure = star.Substring(man.P.Name.Length + 1).Trim();
            Who(k, 70, 20, rw - 84, man.P, 0, 14); T(k, 70 + FaceIcon + 5, 33, rw - 84 - FaceIcon - 5, ours ? $"Highest average rating: {figure}" : figure == "1" ? "Top scorer: 1 goal" : $"Top scorer: {figure} goals", 13, Soft);
            y += 62 + 14;
        }
        HomePlan.Big(c, x, y, rw, "Substitutes", 17); y += 32;
        var bench = s.Bench; float room = ih - 14 - y;
        if (bench.Count == 0) { T(c, x, y + 4, rw, f.Settled ? "No substitutes yet" : "", 14, Soft); return page; }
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
            string hand = o.G > u.G ? o.G - u.G == 1 ? ", 1 game in hand" : $", {o.G - u.G} games in hand" : "";
            if (gap == 0) return o.D == u.D ? $"Level on points with {name}" : $"Level on points with {name}, {(above ? "lower" : "higher")} goal difference";
            string n = gap == 1 ? "1 point" : $"{gap} points";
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
        uint one = f.LeagueOne ?? Olr.Lifted; if (HomePlan.Dull(one) && f.LeagueTwo is { } q && !HomePlan.Dull(q)) one = q;
        const float block = 82, nx = block + HomePlan.Trim + 14;
        var (name, z) = HomePlan.Name(f.League, 620, 30);
        HomePlan.Field(c, 0, nx + HomePlan.Slim(name, z) + 100, bar, one, f.League, false, 11, false); Hair(c, 0, bar - 1, iw, 0.14f);
        if (f.League.Is) c.Add(new Bx { X = 20, Y = 11, W = 42, H = 42, Badge = f.League });
        HomePlan.Big(c, nx, (bar - z * 1.4f) / 2, 640, name, z, White);
        T(c, iw - 22 - 180, bar / 2 - 10, 180, "Before kick-off", 14, Soft, false, 1);
        LeagueRows(c, f, 20, bar + 6, tw, ih - bar - 6 - 12, true, 29);
        float x = 20 + tw + 24, rw = iw - x - 22, y = bar + 18;
        var ends = new[] { ("Win", 1, Olr.Good), ("Draw", 0, Olr.Mute), ("Lose", -1, Olr.Bad) }.Select(e => (e.Item1, e.Item3, After(f, e.Item2))).Where(e => e.Item3 != null).ToList();
        if (ends.Count == 3)
        {
            T(c, x, y, rw, "League position after this match", 14, Soft); y += 32;
            foreach (var (what, colour, end) in ends)
            {
                var (place, points, said) = end.Value;
                var b = c.Add(new Bx { X = x, Y = y, W = rw, H = 92, Fill = Raised, Round = 8 });
                b.Add(new Bx { W = 5, H = 92, Fill = colour, Round = 2 });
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
