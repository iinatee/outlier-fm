using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Team News, Team Talk and the Tunnel Interview, each on the whole room under the page's bar: both clubs across the top, then what the page is for.
// The home side always stands left, as in the match. Places are given for the 2258 of a 21:9 screen and drawn in from there; the least is
// what 16:9 has (1680).
internal static class MatchDayPlan
{
    internal const int News = 0, Talk = 1, Interview = 2;
    internal const float MinW = 1676, MinH = 830, Side = 20, Gap = 14, Top = 10, Foot = 14;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;
    internal const uint Ground = 0x131A23, Dark = 0x0B1016, Raised = 0x1D2632, Rim = 0x2F3B49, Chosen = 0x2B4A6B, ChosenRim = 0x6F96BF, Good = 0x6FE0A2, Bad = 0xFF9A9D, Uneasy = 0xFFB56B, Amber = 0xF59A2F;
    private static float R(float v) => (float)Math.Round(v);

    internal static Bx Build(DayFacts f, int which, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float k = Math.Clamp((w - 1680) / (2258f - 1680), 0, 1), band = which == News ? 160 : 96;
        Band(page, f, w - 2 * Side, band, which == News);
        float y = Top + band + (which == News ? Gap : 12), low = h - Foot - y;
        if (which == News) TeamNews(page, f, y, w, low, k);
        else if (which == Talk) TeamTalk(page, f, y, w, low, k);
        else Asked(page, f, y, w, low);
        return page;
    }

    // ---- both clubs across the top -------------------------------------------------------------------------------------------------------------

    private static void Band(Bx page, DayFacts f, float w, float h, bool tall)
    {
        var t = page.Add(new Bx { Key = "band", X = Side, Y = Top, W = w, H = h, Fill = Ground, Edge = Edge, Round = 8 });
        float iw = w - 2, ih = h - 2, mid = tall ? 320 : 270, side = iw / 2 - mid;
        HomePlan.Blocks(t, iw, ih, ClubBlock(tall), f.Home.H, f.Away.H, 7, true);
        Club(t, f.Home, side, ih, iw, false, tall);
        Club(t, f.Away, side, ih, iw, true, tall);
        float x = iw / 2 - mid, mw = 2 * mid;
        // the weather goes first where the names are long, then the ground
        string at = string.Join(" at ", new[] { f.League.Name, f.Ground }.Where(s => s != "")), day = tall ? f.Day : "";
        string where = new[] { Joined(day, at, f.Sky), Joined(day, at), Joined(day, f.League.Name, f.Sky), Joined(day, f.League.Name) }.FirstOrDefault(s => Wide(s, 12.5f) <= mw) ?? f.League.Name;
        if (!tall)
        {
            // once the match is on, how it stands
            HomePlan.Big(t, x, f.Score != "" ? 10 : 13, mw, f.Score != "" ? f.Score : f.Time, f.Score != "" ? 31 : 27, White, 0);
            ReportPlan.Fit(t, x, 56, mw, f.Score == "" ? where : Joined(f.Stage, at), 13.5f, Soft, false, 0);
            return;
        }
        HomePlan.Big(t, x, 4, mw, f.Time, 38, White, 0);
        ReportPlan.Fit(t, x, 58, mw, where, 14, Soft, false, 0);
        if (f.Ref.Is)
        {
            const float z = 13; string said = "Referee " + f.Ref.Name; bool cards = f.Yellows != "" && f.Reds != "";
            float sw = Wide(said, z) + 2, cw = cards ? 60 + Wide(f.Yellows, z) + Wide(f.Reds, z) : 0, rx = R((iw - 26 - sw - cw) / 2), ry = 84;
            t.Add(new Bx { X = rx, Y = ry - 1, W = 22, H = 22, Face = f.Ref });
            T(t, rx + 28, ry, sw, said, z, Txt);
            if (cards)
            {
                float cx = rx + 28 + sw + 8;
                foreach (var (n, ink) in new[] { (f.Yellows, 0xF2D43Au), (f.Reds, Loss) })
                {
                    t.Add(new Bx { X = cx, Y = ry + 3, W = 10, H = 14, Fill = ink, Round = 2 });
                    T(t, cx + 15, ry, Wide(n, z) + 2, n, z, Txt);
                    cx += 15 + Wide(n, z) + 14;
                }
                t.Add(new Bx { X = rx + 28 + sw, Y = ry - 2, W = cw, H = 24, TipTitle = f.Ref.Name, Tip = new() { ("Yellow cards given", f.Yellows), ("Red cards given", f.Reds) } });
            }
        }
        if (DayRule.Parts(f.Win, f.Draw, f.Lose) is { } p) Chances(t, f, p, iw / 2 - 310, 117, 620, 26);
    }

    internal static string Joined(params string[] s) => string.Join(", ", s.Where(q => !string.IsNullOrEmpty(q)));

    private static float ClubBlock(bool tall) => tall ? 174 : 114;
    private static void Club(Bx t, DaySide s, float w, float h, float iw, bool right, bool tall)
    {
        if (!s.H.Team.Is) return;
        float d = tall ? 122 : 66, edge = tall ? 26 : 24, tx = ClubBlock(tall) + HomePlan.Trim + (tall ? 17 : 15), tw = w - tx;
        float At(float from, float wide) => right ? iw - from - wide : from;
        sbyte al = right ? (sbyte)1 : (sbyte)-1;
        t.Add(new Bx { X = At(edge, d), Y = R((h - d) / 2), W = d, H = d, Badge = s.H.Team });
        var (name, z) = HomePlan.Name(s.H.Team, tw, tall ? 38 : 25);
        float top = tall ? 38 : 16, line = tall ? 54 : 35;
        float sq = tall ? 22 : 20, fw = HomePlan.FormW(s.H.Form, sq), spare = tw - fw - 40;
        string said = !tall || s.Boss == "" ? s.H.Place : new[] { $"Manager {s.Boss}", s.Boss }.FirstOrDefault(q => Wide(q, 13) <= spare) ?? Fitted(s.Boss, spare, 13);
        if (s.H.Form.Count == 0 && said == "") top = (h - line) / 2;
        HomePlan.Big(t, At(tx, tw), top + (line - z * 1.4f) / 2, tw, name, z, White, al);
        float y = top + line + (tall ? 4 : 3);
        if (fw <= 0 && said == "") return;
        float z2 = 13.5f, sw = said == "" ? 0 : Math.Min(Wide(said, z2) + 8, tw - fw - 11), pw = fw + (fw > 0 && sw > 0 ? 11 : 0) + sw;
        var under = t.Add(new Bx { X = At(tx, pw), Y = y - 3, W = pw, H = sq + 6 });
        if (fw > 0) HomePlan.Form(under, right ? pw - fw : 0, 3, sq, s.H.Form);
        if (sw > 0) ReportPlan.Fit(under, right ? 0 : pw - sw, 3 + (sq - 19) / 2, sw, said, z2, Txt, false, al);
    }

    // What the odds say, in both clubs' colours
    private static void Chances(Bx t, DayFacts f, int[] p, float x, float y, float w, float h)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = 0x3A4757, Round = 5, TipTitle = "Chances", Tip = new() { ($"{f.Home.H.Team.Name} win", p[0] + "%"), ("Draw", p[1] + "%"), ($"{f.Away.H.Team.Name} win", p[2] + "%") } });
        float a = Math.Clamp(w * p[0] / 100f, 46, w - 150), c = Math.Clamp(w * p[2] / 100f, 46, w - 104 - a);
        var (h1, i1) = Colours(f.Home); var (h2, i2) = Colours(f.Away);
        if (HomePlan.Apart(h1, h2) < 60) (h2, i2) = (i2, h2);
        b.Add(new Bx { W = a, H = h, Fill = h1, Round = 5 }); b.Add(new Bx { X = a - 6, W = 6, H = h, Fill = h1 });
        b.Add(new Bx { X = w - c, W = c, H = h, Fill = h2, Round = 5 }); b.Add(new Bx { X = w - c, W = 6, H = h, Fill = h2 });
        T(b, 10, 4, a - 14, p[0] + "%", 12.5f, Ink(h1, i1), true);
        T(b, a, 4, w - a - c, $"Draw {p[1]}%", 12.5f, Txt, true, 0);
        T(b, w - c + 4, 4, c - 14, p[2] + "%", 12.5f, Ink(h2, i2), true, 1);
    }

    // What a side wears today, and what can be read on it
    internal static (uint Back, uint Fore) Colours(DaySide s) => (s.Back ?? s.H.One ?? 0x44586E, s.Fore ?? s.H.Two ?? White);
    internal static uint Ink(uint on, uint wish) => ClubInk.Contrast(on, wish) >= 3 ? wish : ClubInk.Contrast(on, White) >= ClubInk.Contrast(on, Dark) ? White : Dark;

    internal static void Number(Bx p, float x, float y, float w, float h, int no, DaySide s, float size)
    {
        var (back, fore) = Colours(s);
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = back, Round = 4 });
        T(b, 0, (h - size * 1.4f) / 2, w, no > 0 ? no.ToString(Inv) : "", size, Ink(back, fore), true, 0);
    }

    // ---- Team News -------------------------------------------------------------------------------------------------------------------------------

    private static void TeamNews(Bx page, DayFacts f, float y, float w, float h, float k)
    {
        float wl = R(330 + 56 * k), wr = wl, xm = Side + wl + Gap, wm = w - 2 * Side - 2 * Gap - wl - wr, xr = xm + wm + Gap, y1 = y + h;
        // who is missing keeps room for two of each side: before that one of the two instructions gives way, then the end of a long advice
        float least = HeadH + 14 + new[] { f.Home, f.Away }.Sum(s => 30 + 34 * Math.Clamp(s.H.Out.Count, 1, 2));
        int foes = Math.Min(2, f.Against.Count), lines = 6;
        while (Advice(f, wl, lines).H + Foes(foes) + 24 + least > h && (foes > 1 || lines > 2)) if (foes > 1) foes--; else lines--;
        float ha = Advised(page, f, Side, y, wl, lines), yo = y + ha + 12, ho = Opposed(page, f, Side, yo, wl, foes), yb = yo + ho + 12;
        Missing(page, f, Side, yb, wl, y1 - yb);
        const float bench = 189;
        Pitch(page, f, xm, y, wm, h - bench - 12);
        float bw = R((wm - Gap) / 2), by = y1 - bench;
        Bench(page, f, f.Home, xm, by, bw, bench);
        Bench(page, f, f.Away, xm + bw + Gap, by, wm - bw - Gap, bench);
        const float met = 223;
        bool league = f.Table.Count > 0;
        if (league) League(page, f, xr, y, wr, h - met - 12, false);
        Met(page, f, xr, league ? y1 - met : y, wr, league ? met : h, 6, 29);
    }

    internal static Bx Tile2(Bx page, string key, float x, float y, float w, float h, string title, string aside, string act = null)
    {
        var t = TileAt(page, key, x, y, w, h, title);
        HomePlan.Aside(t, w, title, aside ?? "", act);
        return t;
    }

    // HomePlan's button, its words smaller where they are many
    internal static void Press(Bx p, float x, float y, float w, float h, string s, string act, bool main)
    {
        HomePlan.Press(p, x, y, w, h, "", act, main);
        float z = 14; while (z > 10 && Wide(s, z, true) > w - 16) z -= 0.5f;
        T(p, x + 4, y + (h - z * 1.4f) / 2, w - 8, s, z, White, true, 0);
    }

    // Sheet.Player with the name whole at any length: an initial first, then smaller letters
    internal static void Who(Bx b, float x, float mid, float w, Named n, float face, float size)
    {
        if (n == null || !n.Is) return;
        float room = w - (face > 0 ? face + 8 : 0) - FaceIcon - 5;
        while (size > 8 && Wide(Fitted(n.Name, room, size), size) > room) size -= 0.5f;
        Player(b, x, mid, w, n, face, size);
    }

    // One piece of advice: its words, on how many lines, and both answers side by side or, where FM's words for the first are long, one over the other
    private const float AdviceZ = 13.5f, AdviceFace = 42;
    private static (float H, int Lines, float TextW, bool Two) Advice(DayFacts f, float w, int most)
    {
        if (f.Advice.Count == 0) return (100, 0, 0, false);
        var a = f.Advice[Math.Clamp(f.AdviceAt, 0, f.Advice.Count - 1)];
        float tw = w - 2 - 14 - AdviceFace - 11 - 14; int lines = Math.Min(most, ReportPlan.Lines(a.Text, AdviceZ, tw));
        bool two = a.Can && Wide(Or(a.Do, "Do it"), 14, true) + 34 > w - 2 - 28 - 8 - 106;
        return (Math.Max(a.Can ? 196 : 120, HeadH + 12 + 21 + ReportPlan.High(lines, AdviceZ) + 12 + (two ? 34 + 8 : 0) + (a.Can ? 34 + 13 : 0)), lines, tw, two);
    }

    private static float Advised(Bx page, DayFacts f, float x, float y, float w, int most)
    {
        int n = f.Advice.Count, at = n == 0 ? 0 : Math.Clamp(f.AdviceAt, 0, n - 1);
        const string title = "Staff advice";
        var (h, lines, tw, two) = Advice(f, w, most);
        var t = Tile2(page, "advice", x, y, w, h, title, "");
        if (n == 0) { T(t, 16, HeadH + 20, w - 34, f.Settled ? "Nothing to add before this match" : "", 13.5f, Soft); return h; }
        var a = f.Advice[at]; const float tx = 14 + AdviceFace + 11; float words = ReportPlan.High(lines, AdviceZ); string does = Or(a.Do, "Do it");
        if (n > 1)
        {
            ClubPlan.Arrow(t, w - 2 - 32, at < n - 1 ? "adv:+" : null, false); ClubPlan.Arrow(t, w - 2 - 32 - 84, at > 0 ? "adv:-" : null, true);
            T(t, w - 2 - 32 - 58, 9, 58, $"{at + 1} of {n}", 13, Soft, false, 0);
        }
        t.Add(new Bx { X = 14, Y = HeadH + 13, W = AdviceFace, H = AdviceFace, Face = a.Who });
        T(t, tx, HeadH + 11, tw, Fitted(Or(a.Who.Name, "Your staff"), tw, 14, true), 14, White, true, -1, a.Who.Is ? a.Who : null);
        string said = ReportPlan.Within(a.Text, AdviceZ, tw, lines);
        t.Add(new Bx { X = tx, Y = HeadH + 33, W = tw, H = words, Text = said, Size = AdviceZ, Ink = Txt, Wrap = true, TipTitle = said == a.Text ? null : a.Who.Name, Tip = said == a.Text ? null : new() { ("", a.Text) } });
        if (a.Can && a.Done)
        {
            float by = h - 2 - 13 - 34; var d = t.Add(new Bx { X = 14, Y = by, W = w - 30, H = 34, Fill = 0x174A33, Round = 6 });
            Tick(d, 12, 10, 14, Good); T(d, 34, 7.5f, w - 30 - 44, Or(a.Said, "Done, as advised"), 14, Good, true);
        }
        else if (a.Can)
        {
            float by = h - 2 - 13 - 34, dw = two ? w - 30 : Wide(does, 14, true) + 34;
            Press(t, 14, two ? by - 42 : by, dw, 34, does, "do:" + a.Row, true);
            Press(t, two ? 14 : 14 + dw + 8, by, two ? w - 30 : 106, 34, "I'll sort it", "sort:" + a.Row, false);
        }
        return h;
    }

    private const float FoeH = 44;
    private static float Foes(int n) => HeadH + 6 + n * FoeH + 50;
    private static float Opposed(Bx page, DayFacts f, float x, float y, float w, int most)
    {
        const string title = "Opposition instructions"; const float row = FoeH;
        int set = f.Against.Count(a => a.Set); var shown = f.Against.Take(most).ToList();
        float h = Foes(shown.Count);
        var t = Tile2(page, "against", x, y, w, h, title, set == 0 ? f.Settled ? "None set" : "" : f.ForMatch ? $"{set} set for this match" : $"{set} set");
        float ry = HeadH + 4;
        foreach (var a in shown)
        {
            var b = t.Add(new Bx { Y = ry, W = w - 2, H = row });
            // the name comes first: it is never cut, the words beside it may be on two lines
            float name = 38 + FaceIcon + 5 + Wide(Fitted(a.P.Name, 1, 11.5f), 11.5f) + 2, nw = R(Math.Min((w - 42) * 0.74f, Math.Max(name, Math.Min((w - 42) * 0.62f, Math.Max((w - 42) * 0.46f, w - 42 - 6 - Wide(a.Said, 13))))));
            Who(b, 14, row / 2, nw, a.P, 30, 13.5f);
            CompSitePlan.Words(b, 14 + nw + 6, row / 2, w - 2 - 14 - 20 - nw, a.Said, 13, Soft, false, 1);
            Hair(t, 14, ry + row, w - 30);
            ry += row;
        }
        CompSitePlan.Words(t, 14, ry + 24, w - 120, shown.Count == 0 ? "Set them for any of the eleven" : f.ForMatch ? "Your own list is kept apart" : "Set more for any of the eleven", 13, Soft);
        HomePlan.Press(t, w - 2 - 14 - 72, ry + 9, 72, 30, "Open", "go:against", false);
        return h;
    }

    private static void Missing(Bx page, DayFacts f, float x, float y, float w, float h)
    {
        var t = Tile2(page, "missing", x, y, w, h, "Missing", "");
        float room = h - 2 - HeadH - 6; const float head = 30, row = 34;
        var sides = new[] { f.Home, f.Away }.Where(s => s.H.Team.Is).ToArray();
        if (sides.Length == 0) return;
        // how many of each there is room for: both get what they need where it is there, else half each
        int[] need = sides.Select(s => Math.Max(1, s.H.Out.Count)).ToArray(); int all = Math.Max(sides.Length, (int)((room - sides.Length * head - 8) / row));
        var give = need.ToArray();
        while (give.Sum() > all) give[Array.IndexOf(give, give.Max())]--;
        float ry = HeadH + 4;
        for (int i = 0; i < sides.Length; i++)
        {
            if (i > 0) { ry += 4; Hair(t, 14, ry, w - 30); ry += 4; }
            T(t, 14, ry + 6, w - 30, sides[i].H.Team.Name, 13, Mute);
            ry += head;
            var men = sides[i].H.Out;
            if (men.Count == 0) { T(t, 14, ry + 6, w - 30, f.Settled ? "Everyone available" : "", 13.5f, Soft); ry += row; continue; }
            for (int j = 0; j < give[i]; j++)
            {
                var b = t.Add(new Bx { Y = ry, W = w - 2, H = row });
                ry += row;
                if (j == give[i] - 1 && men.Count > give[i])
                {
                    T(b, 14, 7, w - 30, j == 0 ? $"{men.Count} players" : $"and {men.Count - j} more", 13.5f, Soft);
                    b.TipTitle = sides[i].H.Team.Name; b.Tip = men.Skip(j).Select(m => (m.Name, m.State == 0 ? m.More : m.Why)).ToList();
                    continue;
                }
                var a = men[j];
                ReportPlan.Cross(b, 14, row / 2 - 8.5f, 17, a.State == 2 ? Amber : a.State == 1 ? Loss : Steel);
                string why = a.State == 0 ? a.More : a.Why.StartsWith("Out, ") ? char.ToUpperInvariant(a.Why[5]) + a.Why.Substring(6) : a.Why == "Out" ? a.More : a.Why;
                float nw = Math.Min(Wide(a.Name, 13.5f) + 2, (w - 74) * 0.62f);
                T(b, 41, row / 2 - 9.5f, nw, Fitted(a.Name, nw, 13.5f), 13.5f);
                CompSitePlan.Words(b, 41 + nw + 8, row / 2, w - 2 - 14 - 49 - nw, why, 13, Soft, false, 1);
                b.TipTitle = a.Name; b.Tip = new() { ("", Or(Joined(why, a.More == why ? "" : a.More), "Can't play")) };
            }
        }
    }

    // ---- both elevens on one pitch

    // Where one of them stands: the middle of his picture and words together, and how wide those are
    internal struct Put { public float X, Y, W, Name; }
    internal static readonly (float Disc, float Size, bool Figures)[] Sizes = { (46, 13, true), (42, 12.5f, true), (42, 12.5f, false), (38, 11.5f, false), (34, 10.5f, false), (30, 9.5f, false), (26, 8, false), (24, 7.2f, false), (24, 6.6f, false) };
    private const float LabelH = 22, Lap = 4;
    internal static float Tall(float disc) => disc + LabelH - Lap;
    internal static string Shown(DayMan m) => m.Shirt != "" ? m.Shirt : HomePlan.Family(m.P.Name);
    internal static float PlateW(DayMan m, float z) => Math.Max(24, Wide(m.No.ToString(Inv), z, true) + 10);

    // One side in its half, playing to the right: lines as they stand, moved apart until no words touch, on smaller pictures where there is no
    // room for the large
    internal static (float Disc, float Size, bool Figures, Put[] At, bool Fit) Lay(IReadOnlyList<DayMan> men, float half, float h, bool figures)
    {
        (float, float, bool, Put[], bool) last = default;
        foreach (var (disc, size, fig) in Sizes)
        {
            bool withFigures = figures && fig;
            last = Try(men, half, h, disc, size, withFigures);
            if (last.Item5) return last;
        }
        return last;
    }
    internal static (float Disc, float Size, bool Figures, Put[] At, bool Fit) Try(IReadOnlyList<DayMan> men, float half, float h, float disc, float z, bool figures)
    {
        const float edge = 8, air = 6; float tall = Tall(disc) + 3;
        var spots = Spots.Place(men.Select(m => m.Pos).ToList());
        var at = new Put[men.Count];
        for (int i = 0; i < men.Count; i++)
        {
            float name = Wide(Shown(men[i]), z, true) + 3;
            at[i].Name = name;
            at[i].W = Math.Max(PlateW(men[i], z) + 7 + Lead(men[i]) + name + 7 + (figures && !double.IsNaN(men[i].Rating) ? Wide("8.88", z - 0.5f, true) + 8 : 0), disc + 30);
        }
        var lines = Enumerable.Range(0, men.Count).GroupBy(i => Spots.Line(men[i].Pos).Row).OrderBy(g => g.Key).ToList();
        bool fit = true;
        // across: as far apart as they are tall
        foreach (var g in lines)
        {
            var row = g.OrderBy(i => spots[i].X).ToList();
            float lo = edge + tall / 2, hi = h - edge - tall / 2, need = Math.Min(tall, row.Count > 1 ? (hi - lo) / (row.Count - 1) : tall);
            if (need < tall - 0.5f) fit = false;
            for (int j = 0; j < row.Count; j++) at[row[j]].Y = Math.Max(lo + j * need, spots[row[j]].X * h);
            for (int j = row.Count - 1; j >= 0; j--) at[row[j]].Y = Math.Min(hi - (row.Count - 1 - j) * need, at[row[j]].Y);
            for (int j = 1; j < row.Count; j++) at[row[j]].Y = Math.Max(at[row[j]].Y, at[row[j - 1]].Y + need);
        }
        // up the pitch: each line where it stands, no nearer to one behind it than their words allow
        int n = lines.Count; var x = new float[n]; var wide = lines.Select(g => g.Max(i => at[i].W)).ToArray();
        float Need(int a, int b)
        {
            float most = (b - a) * 34;
            foreach (int i in lines[a]) foreach (int j in lines[b]) if (Math.Abs(at[i].Y - at[j].Y) < tall) most = Math.Max(most, (at[i].W + at[j].W) / 2 + air);
            return most;
        }
        for (int b = 0; b < n; b++)
        {
            x[b] = Math.Max(edge + wide[b] / 2, (1 - lines[b].Average(i => spots[i].Y)) * half);
            for (int a = 0; a < b; a++) x[b] = Math.Max(x[b], x[a] + Need(a, b));
        }
        for (int b = n - 1; b >= 0; b--)
        {
            x[b] = Math.Min(x[b], half - air - wide[b] / 2);
            for (int c = b + 1; c < n; c++) x[b] = Math.Min(x[b], x[c] - Need(b, c));
            if (x[b] < edge + wide[b] / 2 - 0.5f) { fit = false; x[b] = edge + wide[b] / 2; }
        }
        for (int b = 0; b < n; b++) foreach (int i in lines[b]) at[i].X = x[b];
        return (disc, z, figures, at, fit);
    }

    private static void Pitch(Bx page, DayFacts f, float x, float y, float w, float h)
    {
        string ours = f.Us.Shape, theirs = f.Them.Shape;
        var t = Tile2(page, "pitch", x, y, w, h, "Line-ups", ours != "" && theirs != "" ? f.OursHome ? $"Your {ours} against their {theirs}" : $"{theirs} against your {ours}" : "");
        float iw = w - 2, ih = h - 2 - HeadH;
        var b = t.Add(new Bx { Y = HeadH, W = iw, H = ih, Sig = "grass" });
        b.Draw = p => Grass(p, iw, ih, false);
        if (f.Home.Eleven.Count == 0 && f.Away.Eleven.Count == 0) { T(b, 0, ih / 2 - 34, iw, f.Settled ? "The line-ups aren't in yet" : "", 14, Txt, false, 0); return; }
        // both on the same size, or one side would look the more important
        var one = Lay(f.Home.Eleven, iw / 2, ih, f.OursHome); var two = Lay(f.Away.Eleven, iw / 2, ih, !f.OursHome);
        if (one.Disc != two.Disc && one.At != null && two.At != null)
        {
            float disc = Math.Min(one.Disc, two.Disc); var s = Sizes.First(q => q.Disc == disc);
            var (small, z, fig) = (disc, Math.Min(one.Size, two.Size), one.Disc == disc ? one.Figures : two.Figures);
            if (one.Disc != disc) one = Try(f.Home.Eleven, iw / 2, ih, small, z, f.OursHome && s.Figures); else two = Try(f.Away.Eleven, iw / 2, ih, small, z, !f.OursHome && s.Figures);
        }
        Men(b, f.Home, one, iw, ih, false); Men(b, f.Away, two, iw, ih, true);
    }

    internal static void Grass(IPen p, float w, float h, bool up)
    {
        const int n = 12; const uint line = 0xFFFFFF; const float a = 0.3f, th = 1.5f, e = 8;
        for (int i = 0; i < n; i++) { uint c = i % 2 == 0 ? 0x1F4B3Au : 0x1B4435u; if (up) p.Rect(0, h * i / n, w, h / n + 0.6f, c, 1); else p.Rect(w * i / n, 0, w / n + 0.6f, h, c, 1); }
        p.Path(new[] { e, e, w - e, e, w - e, h - e, e, h - e }, line, a, th, true);
        if (up)
        {
            float b = h * 0.157f, bw = w * 0.59f, s = h * 0.052f, sw = w * 0.27f;
            p.Line(e, h / 2, w - e, h / 2, line, a, th); p.Ring(w / 2, h / 2, w * 0.135f, line, a, th);
            foreach (var (d, wide) in new[] { (b, bw), (s, sw) })
            {
                p.Path(new[] { (w - wide) / 2, e, (w - wide) / 2, e + d, (w + wide) / 2, e + d, (w + wide) / 2, e }, line, a, th);
                p.Path(new[] { (w - wide) / 2, h - e, (w - wide) / 2, h - e - d, (w + wide) / 2, h - e - d, (w + wide) / 2, h - e }, line, a, th);
            }
        }
        else
        {
            float b = w * 0.157f, bh = h * 0.59f, s = w * 0.052f, sh = h * 0.27f;
            p.Line(w / 2, e, w / 2, h - e, line, a, th); p.Ring(w / 2, h / 2, h * 0.135f, line, a, th);
            foreach (var (d, high) in new[] { (b, bh), (s, sh) })
            {
                p.Path(new[] { e, (h - high) / 2, e + d, (h - high) / 2, e + d, (h + high) / 2, e, (h + high) / 2 }, line, a, th);
                p.Path(new[] { w - e, (h - high) / 2, w - e - d, (h - high) / 2, w - e - d, (h + high) / 2, w - e, (h + high) / 2 }, line, a, th);
            }
        }
    }

    // left: they play to the left, in the right half
    private static void Men(Bx b, DaySide s, (float Disc, float Size, bool Figures, Put[] At, bool Fit) lay, float w, float h, bool left)
    {
        for (int i = 0; i < s.Eleven.Count; i++) { var q = lay.At[i]; Man(b, s, s.Eleven[i], left ? w - q.X : q.X, left ? h - q.Y : q.Y, lay.Disc, lay.Size, lay.Figures); }
    }

    // the hover icon stands in the name's bar before the name, as on the Tactics pitch
    private static float Lead(DayMan m) => m.P.Ref != null ? FaceIcon + 3 : 0;
    internal static void Man(Bx b, DaySide s, DayMan m, float x, float y, float d, float z, bool figures)
    {
        float top = R(y - Tall(d) / 2), ly = top + d - Lap; var (back, _) = Colours(s);
        string name = Shown(m), mark = figures && !double.IsNaN(m.Rating) ? m.Rating.ToString(m.Live ? "0.0" : "0.00", Inv) : "";
        float pw = PlateW(m, z), nw = Wide(name, z, true) + 3, mw = mark == "" ? 0 : Wide("8.88", z - 0.5f, true) + 8, to = pw + 7 + Lead(m), lw = to + nw + 7 + mw, lx = R(x - lw / 2);
        HomePlan.Ringed(b, R(x - d / 2), top, d, m.P, back, 2);
        var l = b.Add(new Bx { X = lx, Y = ly, W = lw, H = LabelH, Fill = Dark, Round = 4 });
        Number(l, 0, 0, pw, LabelH, m.No, s, z - 0.5f);
        if (m.P.Ref != null) l.Add(new Bx { X = pw + 5, Y = R((LabelH - 22) / 2), W = FaceIcon, H = 22, Icon = m.P });
        T(l, to, (LabelH - z * 1.4f) / 2, nw, name, z, White, true);
        if (mark != "")
        {
            l.Add(new Bx { X = to + nw + 3, Y = 3, W = 1, H = LabelH - 6, Fill = Rim });
            T(l, to + nw + 4, (LabelH - (z - 0.5f) * 1.4f) / 2, mw + 1, mark, z - 0.5f, RatingInk(m.Rating), true, 0);
        }
        if (m.Captain)
        {
            var c = b.Add(new Bx { X = R(x - d / 2 - 12), Y = top + 2, W = 17, H = 17, Fill = White, Round = 4, TipTitle = "Captain", Tip = new() });
            T(c, 0, 0, 17, "C", 11.5f, Dark, true, 0);
        }
        if (m.Hurt) ReportPlan.Cross(b, R(x - d / 2 - 11), top + d / 2 + 2, 15, Amber);
    }

    private static void Bench(Bx page, DayFacts f, DaySide s, float x, float y, float w, float h)
    {
        bool ours = s == f.Us; var men = s.Bench;
        string title = ours ? "Your substitutes" : $"{Or(s.H.Team.Brief != "" ? s.H.Team.Brief : s.H.Team.Name, "Their")} substitutes";
        if (Wide(title, 16, true) > w - 40) title = "Their substitutes";
        var hurt = men.Where(m => m.Hurt).Select(m => Shown(m)).ToList();
        string said = !ours || hurt.Count == 0 ? "" : DayRule.Names(hurt, q => Wide(q, 13) < w - Wide(title, 16, true) - 190) + (hurt.Count == 1 ? " carries an injury" : " carry injuries");
        var t = Tile2(page, ours ? "bench-us" : "bench-them", x, y, w, h, title, said);
        if (men.Count == 0) { T(t, 16, HeadH + (h - HeadH) / 2 - 12, w - 34, f.Settled ? "Not named yet" : "", 13.5f, Soft, false, 0); return; }
        // three across, as many down as it takes; past eighteen (friendlies) a fourth, without pictures
        int cols = men.Count <= 18 ? 3 : 4, rows = Math.Max(4, (men.Count + cols - 1) / cols);
        float row = Math.Min(34, (h - 2 - HeadH - 10) / rows), cw = (w - 2 - 28) / cols, z = Math.Min(13.5f, row * 0.44f), nh = Math.Min(22, row - 4), face = cols == 4 || w < 520 ? 0 : Math.Min(27, row - 3);
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i];
            var b = t.Add(new Bx { X = 14 + i / rows * cw, Y = HeadH + 6 + i % rows * row, W = cw - 8, H = row });
            Number(b, 0, (row - nh) / 2, 27, nh, m.No, s, z - 0.5f);
            float room = cw - 8 - 35 - (m.Hurt ? 20 : 0), lead = (face > 0 ? face + 8 : 0) + FaceIcon + 5;
            Who(b, 35, row / 2, room, m.P, face, z);
            if (m.Hurt) { ReportPlan.Cross(b, Math.Min(cw - 8 - 17, 35 + lead + Wide(Fitted(m.P.Name, room - lead, z), z) + 5), row / 2 - 8, 16, Amber); b.TipTitle = m.P.Name; b.Tip = new() { ("Injury", Or(m.Injury, "Carrying one")) }; }
        }
    }

    // ---- the league table and the meetings, on two pages ----------------------------------------------------------------------------------------------

    internal static void League(Bx page, DayFacts f, float x, float y, float w, float h, bool full)
    {
        var t = Tile2(page, "table", x, y, w, h, "League table", full ? "" : f.League.Name);
        LeagueRows(t, f, 0, HeadH, w - 2, h - 2 - HeadH, full);
    }

    internal static void LeagueRows(Bx t, DayFacts f, float x, float y, float w, float h, bool full, float most = 26)
    {
        const float head = 24, pad = 14;
        var rows = Around(f, (int)Math.Max(3, (h - head - 4) / (full ? 24 : 20)));
        if (rows.Count == 0) { T(t, x + 16, y + h / 2 - 10, w - 32, f.Settled ? "No table yet" : "", 14, Soft, false, 0); return; }
        float row = Math.Min(most, (h - head - 4) / rows.Count), z = Math.Min(13.5f, row * 0.6f), badge = Math.Min(20, row - 4), nx = 40 + badge + 8;
        string[] heads = full ? new[] { "P", "W", "D", "L", "GD", "Pts" } : new[] { "P", "GD", "Pts" };
        float[] cols = full ? new float[] { 30, 30, 30, 30, 42, 40 } : new float[] { 32, 42, 40 };
        float sum = cols.Sum(), hx = x + w - pad - sum;
        for (int i = 0; i < cols.Length; i++) { T(t, hx, y + 4, cols[i], heads[i], 11.5f, Mute, false, 1); hx += cols[i]; }
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; bool opp = !r.Ours && r.Team.Is && r.Team.Name == f.Them.H.Team.Name; float mid = row / 2;
            var b = t.Add(new Bx { X = x, Y = y + head + i * row, W = w, H = row });
            var side = r.Ours ? f.Us : f.Them; uint tint = Accent(side.H.One == null ? null : HomePlan.Colours(side.H).Item1);
            if (r.Ours || opp) { b.Fill = tint; b.FillA = 0.17f; }
            if (CompSitePlan.ZoneInk(r.Zone) is { } zone) b.Add(new Bx { W = 4, H = row, Fill = zone, TipTitle = f.Zones.FirstOrDefault(q => q.Id == r.Zone)?.Name ?? "", Tip = new() });
            uint ink = r.Ours || opp ? ClubInk.Lift(Mix(tint, White, 0.35), ClubInk.InkRatio) : Txt;
            CompSitePlan.At(b, 8, mid, 26, r.Pos > 0 ? r.Pos.ToString(Inv) : "", z, White, true, 0);
            CompSitePlan.Badge(b, 40, mid, badge, r.Team);
            float nw = w - pad - sum - nx - 2;
            var (name, nz) = CompSitePlan.NameFor(r.Team, nw, z, r.Ours || opp);
            T(b, nx, mid - nz * 0.7f, nw, name, nz, ink, r.Ours || opp, -1, r.Team);
            string[] v = full ? new[] { r.Played, r.Won, r.Drawn, r.Lost, r.Diff, r.Points } : new[] { r.Played, r.Diff, r.Points };
            float at = w - pad - sum;
            for (int c = 0; c < cols.Length; c++) { bool pts = c == cols.Length - 1; CompSitePlan.At(b, at, mid, cols[c], v[c], z, pts ? White : Soft, pts, 1); at += cols[c]; }
        }
    }

    // As many rows as there is room for, both teams among them where they stand near enough to each other
    internal static List<CompRow> Around(DayFacts f, int most)
    {
        var all = f.Table;
        if (all.Count <= most) return all;
        int us = all.FindIndex(r => r.Ours), them = all.FindIndex(r => r.Team.Is && r.Team.Name == f.Them.H.Team.Name);
        if (us < 0) us = them; if (them < 0) them = us; if (us < 0) us = them = 0;
        int lo = Math.Min(us, them), hi = Math.Max(us, them);
        // near the top the table begins at its top; else in the middle of the two, or of ours alone where they are too far apart
        int from = hi < most ? 0 : hi - lo < most ? (lo + hi + 1 - most) / 2 : us - most / 2;
        return all.GetRange(Math.Clamp(from, 0, all.Count - most), most);
    }

    private static readonly uint[] Results = { 0xEC5A60, 0xC9A33A, 0x3FC873 };
    private static void Result(Bx b, float x, float mid, float d, int r)
    {
        if (r is not (1 or 0 or -1)) return;
        var q = b.Add(new Bx { X = x, Y = mid - d / 2, W = d, H = d, Fill = Results[r + 1], Round = 4 });
        T(q, 0, (d - 17) / 2, d, r > 0 ? "W" : r < 0 ? "L" : "D", 12, Dark, true, 0);
    }

    private static void Met(Bx page, DayFacts f, float x, float y, float w, float h, int most, float row)
    {
        var t = Tile2(page, "met", x, y, w, h, "Last meetings", DayRule.Meetings(f.Meetings));
        if (f.Meetings.Count == 0) { T(t, 16, HeadH + 20, w - 34, f.Settled ? "They haven't met before" : "", 13.5f, Soft); return; }
        int n = Math.Min(f.Meetings.Count, h > 300 ? (int)((h - HeadH - 12) / row) : most);
        for (int i = 0; i < n; i++)
        {
            var g = f.Meetings[i];
            var b = t.Add(new Bx { X = 14, Y = HeadH + 5 + i * row, W = w - 30, H = row, TipTitle = Joined(g.Comp.Name, DayRule.When(g.Day)), Tip = new() { ("Score", DayRule.Score(g)) } });
            Result(b, 0, row / 2, 20, g.Result);
            T(b, 30, row / 2 - 9.5f, 88, DayRule.When(g.Day), 13, Soft);
            T(b, 122, row / 2 - 9.5f, 90, g.Neutral ? "Neutral" : g.Home ? "Home" : "Away", 13, Soft);
            T(b, w - 30 - 90, row / 2 - 9.5f, 90, DayRule.Score(g), 13.5f, White, true, 1);
        }
    }

    // ---- Team Talk ---------------------------------------------------------------------------------------------------------------------------------------

    private static void TeamTalk(Bx page, DayFacts f, float y, float w, float h, float k)
    {
        float wl = R(470 + 170 * k), xm = Side + wl + Gap, wm = R((w - 2 * Side - wl - 2 * Gap) / 2);
        bool after = f.Said != "" || f.Done;
        Speak(page, f, Side, y, wl, h, after);
        Squad(page, f, "eleven", f.Score == "" ? "Starting eleven" : f.Over ? "Finished the match" : "On the pitch", f.Us.Eleven, xm, y, wm, h, after, true);
        Squad(page, f, "bench", f.Score == "" ? "Substitutes" : "Substitutes and taken off", f.Us.Bench, xm + wm + Gap, y, w - Side - xm - wm - Gap, h, after, false);
        if (f.Open != "") Menu(page, f, Side + wl - 14, y + h - 58, true);
    }

    private static void Speak(Bx page, DayFacts f, float x, float y, float w, float h, bool after)
    {
        int men = f.Us.Eleven.Count + f.Us.Bench.Count, picked = f.Us.Eleven.Concat(f.Us.Bench).Count(m => m.Picked);
        var t = Tile2(page, "speak", x, y, w, h, "Speak to", f.Alone ? picked == 0 ? "Choose the players" : picked == 1 ? "1 player" : $"{picked} players" : men > 0 ? $"{men} players" : "");
        float iw = w - 2, top = HeadH + 12;
        if (f.Groups.Length > 0)
        {
            var bar = t.Add(new Bx { X = 14, Y = top, W = iw - 28, H = 42, Fill = Ground2, Edge = Rim, Round = 7 });
            float bw = iw - 28 - 2 - 6, gx = 3, z = 13.5f, air = 16;
            float Sum() => f.Groups.Sum(g => Wide(g, z, true) + air);
            while (Sum() > bw && air > 8) air -= 2;
            while (Sum() > bw && z > 9) z -= 0.5f;
            float more = Math.Max(0, (bw - Sum()) / f.Groups.Length);
            for (int i = 0; i < f.Groups.Length; i++)
            {
                float gw = Wide(f.Groups[i], z, true) + air + more; bool on = i == f.Group, shut = i < f.Closed.Length && f.Closed[i] && !on;
                var b = bar.Add(new Bx { X = gx, Y = 3, W = gw, H = 34, Round = 5 });
                if (on) b.Fill = 0x33475E;
                T(b, 0, 8, gw, f.Groups[i], z, on ? White : shut ? 0x5B6675u : Soft, on, 0);
                if (!on && !shut) b.Add(new Bx { W = gw, H = 34, Round = 5, Do = "grp:" + i, Lit = true });
                gx += gw;
            }
            top += 42 + 14;
        }
        float foot = h - 2 - 13 - 36, room = foot - 12 - top;
        Choices(t, f.Says, 14, top, iw - 28, room, f.Said, after, f.Alone && picked == 0 ? "Choose the players to speak to in the lists at the right" : f.Settled ? "Nothing left to say" : "");
        if (f.More.Count > 0)
        {
            string s = Or(f.MoreName, "Hand over to"); float bw = Wide(s, 14, true) + 48;
            HomePlan.Press(t, iw - 14 - bw, foot, bw, 36, "", "menu:more", false);
            T(t, iw - 14 - bw + 16, foot + 8, bw - 40, s, 14, White, true);
            Chevron(t, iw - 14 - 25, foot + 14, true);
            CompSitePlan.Words(t, 14, foot + 18, iw - 28 - bw - 12, after ? "Speak to a group or one player next, or go on" : "Or leave it to someone else", 13, Mute);
        }
    }
    private const uint Ground2 = 0x0E141B;

    private static void Chevron(Bx p, float x, float y, bool up, uint ink = Txt)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = 12, H = 8, Sig = up ? "up" : "down" });
        b.Draw = q => q.Path(up ? new[] { 1.5f, 6.5f, 6, 2, 10.5f, 6.5f } : new[] { 1.5f, 1.5f, 6, 6, 10.5f, 1.5f }, ink, 1, 1.8f);
    }
    internal static void Tick(Bx p, float x, float y, float s, uint ink)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = s, H = s, Sig = "tick" + ink });
        b.Draw = q => q.Path(new[] { s * 0.14f, s * 0.52f, s * 0.4f, s * 0.78f, s * 0.86f, s * 0.24f }, ink, 1, Math.Max(1.6f, s * 0.13f));
    }

    // What can be said, one under the other; the assistant's own choice lit, or what you said
    private const float SayZ = 14.5f;
    private static float SayH(Say s, float w, float z, bool hot, float least) => Math.Max(least, 16 + (hot ? 21 : 0) + ReportPlan.High(ReportPlan.Lines(s.Text, z, w - 34), z) + (s.Sub != "" ? 18 : 0));
    private static void Choices(Bx t, List<Say> all, float x, float y, float w, float room, string said, bool after, string none)
    {
        if (all.Count == 0) { t.Add(new Bx { X = x, Y = y + 10, W = w, H = 60, Text = none, Size = 14, Ink = Soft, Wrap = true }); return; }
        const float gap = 8; float z = SayZ, least = 52;
        bool Hot(Say s) => after ? s.Text == said : s.Best;
        float High() => all.Sum(s => SayH(s, w, z, Hot(s), least)) + gap * (all.Count - 1);
        while (High() > room && z > 12.5f) { z -= 0.5f; least = Math.Max(40, least - 3); }
        var into = t; float at = y, wide = w;
        if (High() > room) { into = t.Add(new Bx { X = x, Y = y, W = w, H = room, Scrolls = true }); at = 0; wide = w - 14; x = 0; }
        foreach (var s in all)
        {
            bool hot = Hot(s); float h = SayH(s, wide, z, hot, least); bool dim = after && !hot;
            var b = into.Add(new Bx { X = x, Y = at, W = wide, H = h, Fill = hot ? Chosen : Raised, Edge = hot ? ChosenRim : Rim, Round = 7, FillA = dim ? 0.55f : 1, EdgeA = dim ? 0.5f : 1 });
            float words = ReportPlan.High(ReportPlan.Lines(s.Text, z, wide - 34), z), ty = (h - 2 - words - (hot ? 21 : 0) - (s.Sub != "" ? 18 : 0)) / 2;
            if (hot)
            {
                Tick(b, 16, ty + 3, 13, 0xBFD6F0);
                T(b, 34, ty, wide - 50, after ? "You said" : "Your assistant would say", 12.5f, 0xBFD6F0, true);
                ty += 21;
            }
            b.Add(new Bx { X = 16, Y = ty, W = wide - 34, H = words, Text = s.Text, Size = z, Ink = s.Off || dim ? 0x76818Fu : hot ? White : Txt, Wrap = true });
            if (s.Sub != "") T(b, 16, ty + words, wide - 34, s.Sub, 12, Mute);
            if (!s.Off && !(after && hot)) b.Add(new Bx { W = wide - 2, H = h - 2, Round = 7, Do = "say:" + s.Path, Lit = true, TipTitle = s.Hint == "" ? null : s.Text, Tip = s.Hint == "" ? null : new() { ("", s.Hint) } });
            at += h + gap;
        }
    }

    // A small menu of FM's own choices. right: its right edge; y: the edge it stands on
    private static void Menu(Bx page, DayFacts f, float right, float y, bool up)
    {
        const float row = 36; float w = Math.Clamp(f.More.Max(s => Wide(s.Text, 14)) + 44, 200, 460), h = f.More.Count * row + 12;
        page.Add(new Bx { Key = "shade", W = page.W, H = page.H, Do = "menu:" });
        var m = page.Add(new Bx { Key = "menu", X = right - w, Y = up ? y - h : y, W = w, H = h, Fill = 0x1E2835, Edge = 0x4A5A6E, Round = 8 });
        for (int i = 0; i < f.More.Count; i++)
        {
            var s = f.More[i];
            var b = m.Add(new Bx { X = 4, Y = 5 + i * row, W = w - 10, H = row, Round = 5 });
            ReportPlan.Fit(b, 14, row / 2 - 10, w - 38, s.Text, 14, s.Off ? 0x76818Fu : Txt);
            if (!s.Off) b.Add(new Bx { W = w - 10, H = row, Round = 5, Do = "say:" + s.Path, Lit = true, TipTitle = s.Hint == "" ? null : s.Text, Tip = s.Hint == "" ? null : new() { ("", s.Hint) } });
        }
    }

    private static (uint Back, uint Ink) Chip(int tone) => tone > 0 ? (0x174A33u, Good) : tone == -1 ? (0x54252Au, Bad) : tone == -2 ? (0x59320Fu, Uneasy) : (0x263140u, Soft);
    private static float ChipW(string s) => Wide(s, 12, true) + 36;
    private static void Chip(Bx p, float x, float mid, string s, int tone)
    {
        var (back, ink) = Chip(tone); float w = ChipW(s);
        var b = p.Add(new Bx { X = x, Y = mid - 12, W = w, H = 24, Fill = back, Round = 12 });
        var i = b.Add(new Bx { X = 9, Y = 5, W = 14, H = 14, Sig = "face" + tone });
        i.Draw = q =>
        {
            q.Ring(7, 7, 6, ink, 1, 1.4f); q.Disc(4.9f, 5.6f, 0.95f, ink, 1); q.Disc(9.1f, 5.6f, 0.95f, ink, 1);
            q.Path(tone > 0 ? new[] { 4, 8.4f, 5.4f, 9.8f, 7, 10.2f, 8.6f, 9.8f, 10, 8.4f } : tone < 0 ? new[] { 4, 10.3f, 5.4f, 9, 7, 8.6f, 8.6f, 9, 10, 10.3f } : new[] { 4.4f, 9.4f, 9.6f, 9.4f }, ink, 1, 1.4f);
        };
        T(b, 27, 4, w - 32, s, 12, ink, true);
    }

    private static void Squad(Bx page, DayFacts f, string key, string title, List<DayMan> men, float x, float y, float w, float h, bool after, bool eleven)
    {
        var t = Tile2(page, key, x, y, w, h, title, after ? DayRule.Sum(men) : "");
        const float head = 28, face = 38;
        float iw = w - 2, all = h - 2 - HeadH - head;
        if (men.Count == 0) { T(t, 16, h / 2, iw - 32, f.Settled ? "Not named yet" : "", 14, Soft, false, 0); return; }
        bool slim = w < 700;
        // from the right: how he took it, his playing time, his rating, his last five
        const float pad = 14; float took = slim ? after ? 112 : 0 : 124, mood = slim && after ? 26 : slim ? 118 : 128, rate = 44, form = 50, pos = slim ? 66 : 78;
        float xt = iw - pad - took, xo = xt - (slim ? 4 : 8) - mood, xr = xo - (slim ? 12 : 16) - rate, xf = xr - 10 - form, xp = pad + (f.Alone ? 25 : 0) + face + 10, xn = xp + pos + 12, nw = xf - 12 - xn;
        T(t, xp, HeadH + 6, pos, "Position", 11.5f, Mute, false, 0); T(t, xn, HeadH + 6, nw, "Player", 11.5f, Mute);
        T(t, xf, HeadH + 6, form, "Form", 11.5f, Mute); T(t, xr, HeadH + 6, rate, "Rating", 11.5f, Mute, false, 1);
        if (mood > 30) T(t, xo, HeadH + 6, mood, "Playing time", 11.5f, Mute);
        if (after) T(t, xt, HeadH + 6, took, "How they took it", 11.5f, Mute, false, 1);
        float row = Math.Min(62, all / men.Count); var into = t; float at = HeadH + head;
        if (row < 38) { row = 40; into = t.Add(new Bx { Y = at, W = iw, H = all, Scrolls = true }); at = 0; }
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; int tone = DayRule.Tone(m.Took, m.TookLevel, true); float mid = row / 2;
            var b = into.Add(new Bx { Y = at + i * row, W = iw, H = row });
            Hair(b, pad, 0, iw - 2 * pad, 0.08f);
            if (m.Picked) { b.Fill = ChosenRim; b.FillA = 0.16f; b.Add(new Bx { W = 3, H = row, Fill = ChosenRim }); }
            else if (after && tone != 0) { b.Fill = 0x9DB9DA; b.FillA = 0.06f; }
            float d = Math.Min(face, row - 6);
            b.Add(new Bx { X = xp - 10 - face + (face - d) / 2, Y = mid - d / 2, W = d, H = d, Face = m.P });
            if (f.Alone) { var c = b.Add(new Bx { X = pad, Y = mid - 8.5f, W = 17, H = 17, Fill = m.Picked ? 0x3F6690u : 0x0E141Bu, Edge = m.Picked ? ChosenRim : 0x5B6B7Fu, Round = 4 }); if (m.Picked) Tick(c, 1.5f, 1.5f, 12, White); }
            string plays = m.Plays == "" ? Spots.Name(m.Pos) : ShortPos(m.Plays, pos); float pz = 12; while (pz > 8 && Wide(plays, pz, true) > pos - 4) pz -= 0.5f;
            Pill(b, xp, mid, pos, 21, plays, eleven && m.Pos != 0 ? Spots.Colour(m.Pos) : 0x2D3A4A, pz, eleven && m.Pos != 0 ? White : 0xC5CED9);
            bool two = m.Weight > 0 && m.Standing != "" && row >= 44; float lead = m.P.Ref != null ? FaceIcon + 5 : 0, hurt = m.Hurt ? 20 : 0, ty = two ? mid - 19 : mid - 10;
            float nz = 14; while (nz > 9 && Wide(Fitted(m.P.Name, nw - lead - hurt, nz, true), nz, true) > nw - lead - hurt) nz -= 0.5f;
            string name = Fitted(m.P.Name, nw - lead - hurt, nz, true);
            if (m.P.Ref != null) b.Add(new Bx { X = xn, Y = ty - 1, W = FaceIcon, H = 22, Icon = m.P });
            T(b, xn + lead, ty + (14 - nz) * 0.7f, nw - lead - hurt, name, nz, White, true, -1, m.P);
            if (m.Hurt) { ReportPlan.Cross(b, xn + lead + Wide(name, nz, true) + 5, ty + 2, 15, Amber); }
            if (two) { bool under = Wide(m.Standing, 12) <= nw - lead; ReportPlan.Fit(b, under ? xn + lead : xn, ty + 19, under ? nw - lead : nw, m.Standing, 12, Mute); }
            Five(b, xf, mid, m.Last);
            T(b, xr, mid - 9.5f, rate, double.IsNaN(m.Rating) || m.Rating <= 0 ? "\u2013" : m.Rating.ToString(m.Live ? "0.0" : "0.00", Inv), 13.5f, double.IsNaN(m.Rating) || m.Rating <= 0 ? Mute : RatingInk(m.Rating), true, 1);
            string feels = DayRule.Mood(m.Mood);
            if (feels != "")
            {
                b.Add(new Bx { X = xo + (mood > 30 ? 0 : 8), Y = mid - 4.5f, W = 9, H = 9, Fill = DayRule.MoodInk(m.Mood), Round = 4.5f });
                if (mood > 30) ReportPlan.Fit(b, xo + 17, mid - 9.5f, mood - 17, feels, 13);
                b.Add(new Bx { X = xo, Y = 0, W = mood, H = row, TipTitle = m.P.Name, Tip = new() { ("Playing time", feels) } });
            }
            if (after && tone != 0) { string said = m.Took; float cw = ChipW(said); if (cw <= took + 6) Chip(b, iw - pad - cw, mid, said, tone); else Took(b, xt, mid, took, said, Chip(tone).Ink); }
            else if (after && m.Took is not ("" or "-")) ReportPlan.Fit(b, xt, mid - 9.5f, took, m.Took, 13, Mute, false, 1);
            if (f.Alone && !m.Off && m.Row >= 0) b.Add(new Bx { W = xp, H = row, Do = "pick:" + m.Row, Lit = true });
            if (f.Alone && !m.Off && m.Row >= 0) b.Add(new Bx { X = xf, W = iw - xf, H = row, Do = "pick:" + m.Row });
        }
    }
    // What is too long for its mark: smaller, then on two lines; never cut off
    private static void Took(Bx b, float x, float mid, float w, string said, uint ink)
    {
        float z = 11; while (z > 9.5f && Wide(said, z, true) > w) z -= 0.5f; if (Wide(said, z, true) <= w) { T(b, x, mid - z * 0.82f, w, said, z, ink, true, 1); return; }
        var words = said.Split(' '); int best = 1; float least = float.MaxValue; for (int i = 1; i < words.Length; i++) if (Math.Max(Wide(string.Join(' ', words.Take(i)), 10.5f, true), Wide(string.Join(' ', words.Skip(i)), 10.5f, true)) is var q && q < least) { least = q; best = i; }
        float z2 = 10.5f; while (z2 > 8 && least * z2 / 10.5f > w) z2 -= 0.5f; T(b, x, mid - 15, w, string.Join(' ', words.Take(best)), z2, ink, true, 1); T(b, x, mid - 1, w, string.Join(' ', words.Skip(best)), z2, ink, true, 1);
    }
    // "D (RC), M (C)": the first that fits the box
    private static string ShortPos(string s, float w) => Wide(s, 12, true) <= w - 6 ? s : s.Split(',')[0].Trim();

    // His last five marks as small columns
    private static void Five(Bx b, float x, float mid, List<double> last)
    {
        if (last.Count == 0) return;
        var v = last.Skip(Math.Max(0, last.Count - 5)).ToArray();
        var q = b.Add(new Bx { X = x, Y = mid - 10, W = 46, H = 20, Sig = string.Join(",", v.Select(r => r.ToString("0.0", Inv))) });
        q.Draw = p => { for (int i = 0; i < v.Length; i++) { bool on = v[i] > 0; float h = on ? Math.Clamp((float)(v[i] - 5.5) / 3f * 20, 5, 20) : 3; p.Rect(i * 9, 20 - h, 6, h, on ? RatingInk(v[i]) : 0x4A5666, 1); } };
        b.Add(new Bx { X = x, Y = 0, W = 48, H = b.H, TipTitle = "Last five matches", Tip = v.Select((r, i) => (i == v.Length - 1 ? "Last" : $"{v.Length - i} matches ago", r > 0 ? r.ToString("0.0", Inv) : "Didn't play")).Reverse().ToList() });
    }

    // ---- the interview -------------------------------------------------------------------------------------------------------------------------------------

    private static readonly uint[] Tones = { 0x35C46F, 0x8FA3BA, 0xE5605E };
    private static void Asked(Bx page, DayFacts f, float y, float w, float h)
    {
        bool bare = f.Over && f.Report == null;                                // after a match nothing is known of: the question has the page to itself
        float iw = w - 2 * Side, low = Math.Clamp(h * 0.4f, 270, 301), hq = bare ? h : h - low - 12;
        var t = page.Add(new Bx { Key = "asked", X = Side, Y = y, W = iw, H = hq, Fill = Tile, Edge = Edge, Round = 8 });
        const float head = 146, pic = 104;
        t.Add(new Bx { W = iw - 2, H = head, Fill = Raised, Round = 7 }); t.Add(new Bx { Y = 12, W = iw - 2, H = head - 12, Fill = Raised });
        float bx = iw - 2 - 26, tx = 26 + pic + 24;
        if (f.More.Count > 0)
        {
            string s = Or(f.MoreName, "Additional actions"); float bw = Wide(s, 14, true) + 48; bx -= bw;
            HomePlan.Press(t, bx, 21, bw, 36, "", "menu:more", false); T(t, bx + 16, 29, bw - 40, s, 14, White, true); Chevron(t, bx + bw - 25, 35, false);
            bx -= 20;
        }
        t.Add(new Bx { X = 26, Y = (head - pic) / 2, W = pic, H = pic, Face = f.Asker });
        float qw = Math.Min(1500, bx - tx), nx = tx; const float nz = 15;
        float QH(float z) => ReportPlan.High(ReportPlan.Lines(f.Question, z, qw), z);
        float size = 22; while (size > 14 && QH(size) > 78) size -= 0.5f;
        float qh = QH(size), top = Math.Max(10, (head - 28 - qh) / 2);
        string who = Or(f.Asker.Name, "");
        if (who != "") { T(t, nx, top, Wide(who, nz, true) + 4, who, nz, White, true, -1, f.Asker); nx += Wide(who, nz, true) + 14; }
        if (f.Paper != "") { T(t, nx, top + 0.5f, Wide(f.Paper, 14) + 4, f.Paper, 14, Soft); nx += Wide(f.Paper, 14) + 16; }
        if (f.AskerSaid != "") { Chip(t, nx, top + 11, f.AskerSaid, DayRule.Tone(f.AskerSaid, f.AskerLevel, false)); nx += ChipW(f.AskerSaid) + 14; }
        if (f.Of > 1 && f.Asked > 0) T(t, nx, top + 0.5f, 200, $"Question {Math.Min(f.Asked, f.Of)} of {f.Of}", 14, Soft);
        t.Add(new Bx { X = tx, Y = top + 28, W = qw, H = qh, Text = f.Question, Size = size, Ink = White, Wrap = true });
        Answers(t, f, head + 20, iw - 2, hq - 2 - head - 32);
        if (f.Report != null || bare) { if (!bare) MatchStage.Behind4(page, f.Report, Side, y + hq + 12, iw, low); if (f.Open != "") Menu(page, f, Side + iw - 28, y + 62, false); return; }
        bool league = f.Table.Count > 0 || !f.Settled;
        float fy = y + hq + 12, fw = R(league ? (iw - 36) / 4 : (iw - 24) / 3);
        Against5(page, f, Side, fy, fw, low);
        Lately(page, f, Side + fw + 12, fy, fw, low);
        Theirs(page, f, Side + 2 * (fw + 12), fy, fw, low);
        if (league) League(page, f, Side + 3 * (fw + 12), fy, iw - 3 * (fw + 12), low, true);
        if (f.Open != "") Menu(page, f, Side + iw - 28, y + 62, false);
    }

    private static void Answers(Bx t, DayFacts f, float y, float w, float room)
    {
        var heads = f.Says.Where(s => s.Head && s.In.Count > 0).ToList(); var plain = f.Says.Where(s => !s.Head).ToList();
        if (heads.Count == 0 && plain.Count == 0) { T(t, 26, y + room / 2 - 14, w - 52, f.Done ? "That was the last question" : "", 15, Soft, false, 0); return; }
        // FM's three groups side by side; answers without a group shared out over three columns, in FM's order from left to right
        var cols = new List<(string Name, uint? Ink, List<Say> In)>();
        for (int i = 0; i < heads.Count; i++) cols.Add((heads[i].Text, heads.Count == 3 ? Tones[i] : (uint?)Steel, heads[i].In));
        if (plain.Count > 0)
        {
            int n = heads.Count > 0 ? 1 : Math.Min(3, plain.Count), from = cols.Count;
            for (int i = 0; i < n; i++) cols.Add(("", null, new()));
            for (int i = 0; i < plain.Count; i++) cols[from + i % n].In.Add(plain[i]);
        }
        const float gap = 24; float cw = R((w - 52 - gap * (cols.Count - 1)) / cols.Count); bool named = cols.Any(c => c.Name != "");
        float top = named ? 38 : 0, z = 15, pad = 15;
        float SayHigh(Say s, float z) => 2 * pad + ReportPlan.High(ReportPlan.Lines(s.Text, z, cw - 38), z) - 4;
        float High(List<Say> l, float z) => l.Sum(s => SayHigh(s, z)) + 10 * Math.Max(0, l.Count - 1);
        while (z > 12 && cols.Any(c => High(c.In, z) > room - top)) { z -= 0.5f; pad = Math.Max(8, pad - 1); }
        for (int i = 0; i < cols.Count; i++)
        {
            float x = 26 + i * (cw + gap);
            if (cols[i].Name != "")
            {
                t.Add(new Bx { X = x, Y = y + 2, W = 4, H = 22, Fill = cols[i].Ink ?? Steel, Round = 2 });
                HomePlan.Big(t, x + 14, y - 1, cw - 14, cols[i].Name, 20);
            }
            var into = t; float at = y + top, ix = x, wide = cw;
            if (High(cols[i].In, z) > room - top + 1) { into = t.Add(new Bx { X = x, Y = at, W = cw, H = room - top, Scrolls = true }); at = 0; ix = 0; wide = cw - 14; }
            foreach (var s in cols[i].In)
            {
                float h = SayHigh(s, z), words = h - 2 * pad + 4;
                bool hot = s.Text == f.Said, dim = f.Said != "" && !hot;
                var b = into.Add(new Bx { X = ix, Y = at, W = wide, H = h, Fill = hot ? Chosen : Raised, Edge = hot ? ChosenRim : 0x3A4757, Round = 7, FillA = dim ? 0.55f : 1, EdgeA = dim ? 0.5f : 1 });
                b.Add(new Bx { X = 18, Y = (h - 2 - words) / 2, W = wide - 38, H = words, Text = s.Text, Size = z, Ink = s.Off || dim ? 0x76818Fu : hot ? White : Txt, Wrap = true, Mid = true });
                if (!s.Off && f.Said == "") b.Add(new Bx { W = wide - 2, H = h - 2, Round = 7, Do = "say:" + s.Path, Lit = true, TipTitle = s.Hint == "" ? null : s.Text, Tip = s.Hint == "" ? null : new() { ("", s.Hint) } });
                at += h + 10;
            }
        }
    }

    private const int FactRows = 5;
    private static float FactRow(float h) => (h - 2 - HeadH - 4) / FactRows;
    private static Bx Line(Bx t, float w, float h, int i) { float r = FactRow(h); if (i > 0) Hair(t, 16, HeadH + 2 + i * r, w - 34, 0.1f); return t.Add(new Bx { X = 16, Y = HeadH + 2 + i * r, W = w - 34, H = r }); }
    private static void Said(Bx t, float w, float h, int i, string what, string value, float size = 14)
    {
        var b = Line(t, w, h, i); float mid = b.H / 2, lw = Wide(what, 13.5f) + 4;
        T(b, 0, mid - 9.5f, lw, what, 13.5f, Soft);
        CompSitePlan.Words(b, lw + 8, mid, b.W - lw - 8, value, size, White, true, 1);
    }
    private static void Played(Bx b, Game g, bool year, bool badge)
    {
        float mid = b.H / 2, x = 34;
        Result(b, 0, mid, 22, g.Result);
        if (badge && g.Opp.Is) { b.Add(new Bx { X = x, Y = mid - 12, W = 24, H = 24, Badge = g.Opp }); x += 34; }
        T(b, x, mid - 9.5f, 92, DayRule.When(g.Day, year), 13.5f, Soft);
        T(b, x + 96, mid - 9.5f, 76, g.Neutral ? "Neutral" : g.Home ? "Home" : "Away", 13.5f, Soft);
        T(b, b.W - 90, mid - 10, 90, DayRule.Score(g), 14.5f, White, true, 1);
        b.TipTitle = $"{g.Opp.Name}, {(g.Neutral ? "neutral ground" : g.Home ? "home" : "away")}"; b.Tip = new() { ("Score", DayRule.Score(g)), ("Competition", Or(g.Comp.Name)) };
    }

    private static void Against5(Bx page, DayFacts f, float x, float y, float w, float h)
    {
        var n = f.Them.H.Team; string name = n.Brief != "" ? n.Brief : n.Name, title = name == "" ? "Last meetings" : "Against " + name;
        if (Wide(title, 16, true) > w - 60) title = "Last meetings";
        var t = Tile2(page, "met", x, y, w, h, title, DayRule.Meetings(f.Meetings));
        if (f.Meetings.Count == 0) { T(t, 16, HeadH + 20, w - 34, f.Settled ? "You haven't met before" : "", 14, Soft); return; }
        for (int i = 0; i < Math.Min(FactRows, f.Meetings.Count); i++) Played(Line(t, w, h, i), f.Meetings[i], true, true);
    }

    private static void Lately(Bx page, DayFacts f, float x, float y, float w, float h)
    {
        var t = Tile2(page, "lately", x, y, w, h, "Your last matches", DayRule.Lately(f.Us.H.Form));
        var facts = new List<(string, string)>();
        var gone = f.Us.H.Out.Where(o => o.State is 1 or 0).Select(o => o.State == 0 ? o.Name : HomePlan.Family(o.Name)).ToList();
        if (gone.Count > 0) facts.Add(("Missing", DayRule.Names(gone, s => Wide(s, 14, true) < w - 34 - 80)));
        if (f.Us.Best != "") facts.Add(("Best rating this season", f.Us.Best));
        int games = Math.Min(FactRows - facts.Count, f.Last.Count);
        for (int i = 0; i < games; i++) Played(Line(t, w, h, i), f.Last[i], false, true);
        for (int i = 0; i < facts.Count; i++) Said(t, w, h, games + i, facts[i].Item1, facts[i].Item2);
        if (games + facts.Count == 0) T(t, 16, HeadH + 20, w - 34, f.Settled ? "Nothing played yet" : "", 14, Soft);
    }

    private static void Theirs(Bx page, DayFacts f, float x, float y, float w, float h)
    {
        var s = f.Them; var t = Tile2(page, "theirs", x, y, w, h, "Their team", s.H.Place);
        string List(int state) => DayRule.Names(s.H.Out.Where(o => o.State == state).Select(o => o.Name).ToList(), q => Wide(q, 14, true) < w - 34 - 80);
        var facts = new List<(string, string)> { ("Manager", s.Boss), ("Captain", s.Captain), ("Top scorer", s.Scorer), ("Missing", List(1)), ("Doubtful", List(2)), ("Formation", s.Shape), ("Best rating", s.Best) }.Where(q => q.Item2 != "").Take(FactRows).ToList();
        for (int i = 0; i < facts.Count; i++) Said(t, w, h, i, facts[i].Item1, facts[i].Item2);
    }
}
