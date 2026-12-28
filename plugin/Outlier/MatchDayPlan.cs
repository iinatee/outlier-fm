using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Team News, on the whole room under the page's bar: both clubs across the top, then what the page is for (the team talk and the interviews: MatchGridTalk.cs).
// The home side always stands left, as in the match. Places are given for the 2258 of a 21:9 screen and drawn in from there; the least is
// what 16:9 has (1680).
internal static class MatchDayPlan
{
    internal const int News = 0, Talk = 1, Interview = 2;
    internal const float MinW = 1676, MinH = 830, Side = 20, Gap = 14, Top = 10, Foot = 14;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;
    internal const uint Ground = Olr.Well, Dark = Olr.Deep, Raised = Olr.Bar, Rim = Olr.Rule, Good = Olr.GoodText, Amber = Olr.Amber;
    private static float R(float v) => (float)Math.Round(v);

    internal static Bx Build(DayFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; const float band = 160; float y = Top + band + Gap;
        Band(page, f, w - 2 * Side, band); TeamNews(page, f, y, w, h - Foot - y, Math.Clamp((w - 1680) / (2258f - 1680), 0, 1)); return page;
    }

    // ---- both clubs across the top -------------------------------------------------------------------------------------------------------------

    private static void Band(Bx page, DayFacts f, float w, float h)
    {
        var t = page.Add(new Bx { Key = "band", X = Side, Y = Top, W = w, H = h, Fill = Ground, Edge = Edge, Round = 8 });
        float iw = w - 2, ih = h - 2, mid = 320, side = iw / 2 - mid;
        HomePlan.Fields(t, iw, ih, side - 26, f.Home.H, f.Away.H, 7, true);
        Club(t, f.Home, side - 26, ih, iw, false);
        Club(t, f.Away, side - 26, ih, iw, true);
        float x = iw / 2 - mid, mw = 2 * mid;
        // the weather goes first where the names are long, then the ground
        string at = string.Join(" at ", new[] { f.League.Name, f.Ground }.Where(s => s != "")), day = f.Day;
        string where = new[] { Joined(day, at, f.Sky), Joined(day, at), Joined(day, f.League.Name, f.Sky), Joined(day, f.League.Name) }.FirstOrDefault(s => Wide(s, 12.5f) <= mw) ?? f.League.Name;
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
                foreach (var (n, ink) in new[] { (f.Yellows, Olr.Gold), (f.Reds, Loss) })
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

    private const float ClubBlock = 174;
    private static void Club(Bx t, DaySide s, float w, float h, float iw, bool right)
    {
        if (!s.H.Team.Is) return;
        float d = 122, edge = 26, tx = edge + d + 22, tw = w - tx - 12;
        float At(float from, float wide) => right ? iw - from - wide : from;
        sbyte al = right ? (sbyte)1 : (sbyte)-1;
        t.Add(new Bx { X = At(edge, d), Y = R((h - d) / 2), W = d, H = d, Badge = s.H.Team });
        var (name, z) = HomePlan.Name(s.H.Team, tw, 38);
        float top = 38, line = 54;
        float sq = 22, fw = HomePlan.FormW(s.H.Form, sq), spare = tw - fw - 40;
        string said = s.Boss == "" ? s.H.Place : new[] { $"Manager {s.Boss}", s.Boss }.FirstOrDefault(q => Wide(q, 13) <= spare) ?? Fitted(s.Boss, spare, 13);
        if (s.H.Form.Count == 0 && said == "") top = (h - line) / 2;
        HomePlan.Big(t, At(tx, tw), top + (line - z * 1.4f) / 2, tw, name, z, White, al);
        float y = top + line + 4;
        if (fw <= 0 && said == "") return;
        float z2 = 13.5f, sw = said == "" ? 0 : Math.Min(Wide(said, z2) + 8, tw - fw - 30), pw = 6 + fw + (fw > 0 && sw > 0 ? 11 : fw > 0 ? 6 : 0) + (sw > 0 ? sw + 8 : 0);
        var under = HomePlan.Plate(t, At(tx - 2, pw), y - 3, pw, sq + 6);
        if (fw > 0) HomePlan.Form(under, right ? pw - 6 - fw : 6, 3, sq, s.H.Form);
        if (sw > 0) ReportPlan.Fit(under, right ? 8 : pw - sw - 8, 3 + (sq - 19) / 2, sw, said, z2, Txt, false, al);
    }

    // What the odds say, in both clubs' colours
    private static void Chances(Bx t, DayFacts f, int[] p, float x, float y, float w, float h)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Edge, Round = 6, TipTitle = "Win probability", Tip = new() { ($"{f.Home.H.Team.Name} win", p[0] + "%"), ("Draw", p[1] + "%"), ($"{f.Away.H.Team.Name} win", p[2] + "%") } });
        float a = Math.Clamp(w * p[0] / 100f, 46, w - 150), c = Math.Clamp(w * p[2] / 100f, 46, w - 104 - a);
        var (h1, i1) = Colours(f.Home); var (h2, i2) = Colours(f.Away);
        if (HomePlan.Apart(h1, h2) < 60) (h2, i2) = (i2, h2);
        b.Add(new Bx { W = a, H = h, Fill = h1, Round = 6 }); b.Add(new Bx { X = a - 6, W = 6, H = h, Fill = h1 });
        b.Add(new Bx { X = w - c, W = c, H = h, Fill = h2, Round = 6 }); b.Add(new Bx { X = w - c, W = 6, H = h, Fill = h2 });
        T(b, 10, 4, a - 14, p[0] + "%", 12.5f, Ink(h1, i1), true);
        T(b, a, 4, w - a - c, $"Draw {p[1]}%", 12.5f, Txt, true, 0);
        T(b, w - c + 4, 4, c - 14, p[2] + "%", 12.5f, Ink(h2, i2), true, 1);
    }

    // What a side wears today, and what can be read on it
    internal static (uint Back, uint Fore) Colours(DaySide s) => (s.Back ?? s.H.One ?? Olr.EdgeStrong, s.Fore ?? s.H.Two ?? White);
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
    internal static void Tick(Bx p, float x, float y, float s, uint ink)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = s, H = s, Sig = "tick" + ink });
        b.Draw = q => q.Path(new[] { s * 0.14f, s * 0.52f, s * 0.4f, s * 0.78f, s * 0.86f, s * 0.24f }, ink, 1, Math.Max(1.6f, s * 0.13f));
    }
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
        bool two = a.Can && Wide(Or(a.Do, "Apply"), 14, true) + 34 > w - 2 - 28 - 8 - 106;
        return (Math.Max(a.Can ? 196 : 120, HeadH + 12 + 21 + ReportPlan.High(lines, AdviceZ) + 12 + (two ? 34 + 8 : 0) + (a.Can ? 34 + 13 : 0)), lines, tw, two);
    }

    private static float Advised(Bx page, DayFacts f, float x, float y, float w, int most)
    {
        int n = f.Advice.Count, at = n == 0 ? 0 : Math.Clamp(f.AdviceAt, 0, n - 1);
        const string title = "Staff advice";
        var (h, lines, tw, two) = Advice(f, w, most);
        var t = Tile2(page, "advice", x, y, w, h, title, "");
        if (n == 0) { T(t, 16, HeadH + 20, w - 34, f.Settled ? "No advice for this match" : "", 13.5f, Soft); return h; }
        var a = f.Advice[at]; const float tx = 14 + AdviceFace + 11; float words = ReportPlan.High(lines, AdviceZ); string does = Or(a.Do, "Apply");
        if (n > 1)
        {
            ClubPlan.Arrow(t, w - 2 - 32, at < n - 1 ? "adv:+" : null, false); ClubPlan.Arrow(t, w - 2 - 32 - 84, at > 0 ? "adv:-" : null, true);
            T(t, w - 2 - 32 - 58, 9, 58, $"{at + 1} of {n}", 13, Soft, false, 0);
        }
        t.Add(new Bx { X = 14, Y = HeadH + 13, W = AdviceFace, H = AdviceFace, Face = a.Who });
        T(t, tx, HeadH + 11, tw, Fitted(Or(a.Who.Name, "Staff"), tw, 14, true), 14, White, true, -1, a.Who.Is ? a.Who : null);
        string said = ReportPlan.Within(a.Text, AdviceZ, tw, lines);
        t.Add(new Bx { X = tx, Y = HeadH + 33, W = tw, H = words, Text = said, Size = AdviceZ, Ink = Txt, Wrap = true, TipTitle = said == a.Text ? null : a.Who.Name, Tip = said == a.Text ? null : new() { ("", a.Text) } });
        if (a.Can && a.Done)
        {
            float by = h - 2 - 13 - 34; var d = t.Add(new Bx { X = 14, Y = by, W = w - 30, H = 34, Fill = 0x174A33, Round = 6 });
            Tick(d, 12, 10, 14, Good); T(d, 34, 7.5f, w - 30 - 44, Or(a.Said, "Applied"), 14, Good, true);
        }
        else if (a.Can)
        {
            float by = h - 2 - 13 - 34, dw = two ? w - 30 : Wide(does, 14, true) + 34;
            Press(t, 14, two ? by - 42 : by, dw, 34, does, "do:" + a.Row, true);
            Press(t, two ? 14 : 14 + dw + 8, by, two ? w - 30 : 106, 34, "Open Tactics", "sort:" + a.Row, false);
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
        CompSitePlan.Words(t, 14, ry + 24, w - 120, f.ForMatch && shown.Count > 0 ? "For this match only" : "", 13, Soft);
        HomePlan.Press(t, w - 2 - 14 - 72, ry + 9, 72, 30, "Open", "go:against", false);
        return h;
    }

    // "Doubtful, moderate calf muscle strain" broke on four lines at the tooltip's right (0.47.2): how he is on the left, what he has beside it
    internal static List<(string, string)> Reason(string why)
    {
        int cut = why.IndexOf(", ", StringComparison.Ordinal);
        return cut < 0 || why.Length <= 24 ? new() { ("", why) } : new() { (why[..cut], char.ToUpperInvariant(why[cut + 2]) + why[(cut + 3)..]) };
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
            if (men.Count == 0) { T(t, 14, ry + 6, w - 30, f.Settled ? "No players missing" : "", 13.5f, Soft); ry += row; continue; }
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
                // 16:9: "Doubtful" alone where the reason doesn't fit; the tooltip has it all
                float left = w - 2 - 14 - 49 - nw; int cut = why.IndexOf(", ", StringComparison.Ordinal);
                string seen = cut > 0 && Wide(why, 13) > left && w < 340 ? why[..cut] : why;
                CompSitePlan.Words(b, 41 + nw + 8, row / 2, left, seen, 13, Soft, false, 1);
                b.TipTitle = a.Name; b.Tip = Reason(Or(Joined(why, a.More == why ? "" : a.More), "Unavailable"));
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
        var t = Tile2(page, "pitch", x, y, w, h, "Line-ups", ours != "" && theirs != "" ? f.OursHome ? $"{ours} v {theirs}" : $"{theirs} v {ours}" : "");
        float iw = w - 2, ih = h - 2 - HeadH;
        var b = t.Add(new Bx { Y = HeadH, W = iw, H = ih, Sig = "grass" });
        b.Draw = p => Grass(p, iw, ih, false);
        if (f.Home.Eleven.Count == 0 && f.Away.Eleven.Count == 0) { T(b, 0, ih / 2 - 34, iw, f.Settled ? "No line-ups yet" : "", 14, Txt, false, 0); return; }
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
        const int n = 12; const uint line = Olr.White; const float a = 0.3f, th = 1.5f, e = 8;
        for (int i = 0; i < n; i++) { uint c = i % 2 == 0 ? Olr.Pitch : Olr.PitchMown; if (up) p.Rect(0, h * i / n, w, h / n + 0.6f, c, 1); else p.Rect(w * i / n, 0, w / n + 0.6f, h, c, 1); }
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
        string said = !ours || hurt.Count == 0 ? "" : DayRule.Names(hurt, q => Wide(q, 13) < w - Wide(title, 16, true) - 190) + (" injured");
        var t = Tile2(page, ours ? "bench-us" : "bench-them", x, y, w, h, title, said);
        if (men.Count == 0) { T(t, 16, HeadH + (h - HeadH) / 2 - 12, w - 34, f.Settled ? "No line-up yet" : "", 13.5f, Soft, false, 0); return; }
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
            if (m.Hurt) { ReportPlan.Cross(b, Math.Min(cw - 8 - 17, 35 + lead + Wide(Fitted(m.P.Name, room - lead, z), z) + 5), row / 2 - 8, 16, Amber); b.TipTitle = m.P.Name; b.Tip = new() { ("Injury", Or(m.Injury, "Injured")) }; }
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
        var rows = Around(f, (int)Math.Max(3, (h - head - 4) / (full ? 24 : 19)));       // (19: twenty clubs on Team News)
        if (rows.Count == 0) { T(t, x + 16, y + h / 2 - 10, w - 32, f.Settled ? "No table yet" : "", 14, Soft, false, 0); return; }
        float row = Math.Min(most, (h - head - 4) / rows.Count), z = Math.Clamp(row * 0.6f, 12, 13.5f), badge = Math.Min(20, row - 4), nx = 40 + badge + 8;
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

    private static void Met(Bx page, DayFacts f, float x, float y, float w, float h, int most, float row)
    {
        var t = Tile2(page, "met", x, y, w, h, "Last meetings", DayRule.Meetings(f.Meetings));
        if (f.Meetings.Count == 0) { T(t, 16, HeadH + 20, w - 34, f.Settled ? "No previous meetings" : "", 13.5f, Soft); return; }
        int n = Math.Min(f.Meetings.Count, h > 300 ? (int)((h - HeadH - 12) / row) : most);
        for (int i = 0; i < n; i++)
        {
            var g = f.Meetings[i];
            var b = t.Add(new Bx { X = 14, Y = HeadH + 5 + i * row, W = w - 30, H = row, TipTitle = Joined(g.Comp.Name, DayRule.When(g.Day)), Tip = new() { ("Score", DayRule.Score(g)) } });
            if (g.Result != 2) Result(b, 0, row / 2 - 10, 20, g.Result);
            T(b, 30, row / 2 - 9.5f, 88, DayRule.When(g.Day), 13, Soft);
            T(b, 122, row / 2 - 9.5f, 90, g.Neutral ? "Neutral" : g.Home ? "Home" : "Away", 13, Soft);
            T(b, w - 30 - 90, row / 2 - 9.5f, 90, DayRule.Score(g), 13.5f, White, true, 1);
        }
    }
}
