using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.RecruitRule;
using static Outlier.Sheet;

namespace Outlier;

// Transfers > Squad Planner: every player by position over five seasons, as long as the contract runs, with the age in each; the
// players lent out, and in magenta those put in the plan on Targets. Beside it what to sort out. FM's own planner, the pitch with
// its positions, is a click away. Boxes only.
internal static class SeasonsPlan
{
    private const float RightW = 404, HeadH_ = 38, FootH = 34, GroupW = 104;

    internal static Bx Build(Recruiting f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        Money(page, f, w, "Position View");
        float y = Top + StripH + Space, body = h - y - Top, gw = w - Left * 2 - RightW - Space;
        Seasons_(page, f, Left, y, gw, body);
        Side(page, f, Left + gw + Space, y, RightW, body);
        return page;
    }

    private static string Age(Prospect p, int i) => double.IsNaN(p.Age) ? "" : ((int)Math.Round(p.Age) + i).ToString(Inv);

    private static void Seasons_(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "seasons", x, y, w, h, null);
        if (f.Needs.Count == 0) { T(t, 20, h / 2 - 12, w - 42, f.OwnIn ? "No players yet" : Wait(f, "Reading your squad\u2026"), 15, f.OwnIn ? White : Mute, true, 0); return; }
        bool byYear = ByYear(f.Own); int first = First(f.Today.Year > 0 ? f.Today : (f.Own.Where(p => p.End.Year > 0).Select(p => p.End.Year).DefaultIfEmpty(2026).Min(), 7, 1), byYear);
        const float px = 12; float iw = w - 2 - px * 2, rx = px + GroupW + 8, rw = iw - GroupW - 8;
        var c = Columns(rw, 8, 206, 78, 62, -1, -1, -1, -1, -1);
        // the seasons' columns touch: a contract is one bar
        float sx = c[3].X, sw = (rw - sx) / RecruitRule.Seasons;
        Label(t, rx, 11, c[0].W, "Player"); Label(t, rx + c[1].X, 11, c[1].W, "Ability"); Label(t, rx + c[2].X, 11, c[2].W, "Wage", 1);
        for (int i = 0; i < RecruitRule.Seasons; i++)
        {
            string s = SeasonName(first + i, byYear); float sW = Wide(s, 14, true) + 4;
            T(t, rx + sx + i * sw + 10, 9, sW, s, 14, White, true);
            if (i == 0) T(t, rx + sx + 10 + sW + 4, 10, sw - sW - 16, "this season", 12.5f, Soft);
        }
        t.Add(new Bx { X = px, Y = HeadH_ - 1, W = iw, H = 1, Fill = 0x3A4757 });

        // the squad in the pitch's order, the plan's under their position
        var groups = f.Needs.OrderBy(n => Order(n.At)).Select(n => (N: n, Own: Rows(n, out int more), More: more, Plan: f.Plan.Where(e => ReferenceEquals(Posn.Nearest(f.Needs, e.Mask), n)).ToList())).Where(g => g.Own.Count + g.Plan.Count > 0).ToList();
        int rows = groups.Sum(g => g.Own.Count + g.Plan.Count + (g.More > 0 ? 1 : 0));
        const float between = 9; float room = h - 2 - HeadH_ - FootH - 6;
        float rh = Math.Clamp((float)Math.Floor((room - between * groups.Count) / Math.Max(1, rows)), 22, 30);
        Bx into = t; float at = HeadH_ + 4, ox = 0;
        if (rows * rh + groups.Count * between > room) { into = t.Add(new Bx { X = px, Y = HeadH_ + 2, W = iw + 10, H = room, Scrolls = true }); at = 2; ox = -px; }
        foreach (var g in groups)
        {
            int n = g.Own.Count + g.Plan.Count + (g.More > 0 ? 1 : 0); float gh = n * rh;
            var b = into.Add(new Bx { X = px + ox, Y = at, W = GroupW, H = gh, Round = 4, Do = "need:" + g.N.At.Key, Lit = true });
            Pos(b, 6, rh / 2, g.N.At);
            if (!double.IsNaN(g.N.Stars) && n > 1) b.Add(new Bx { X = 6, Y = rh + 2, W = 72, H = 16, Stars = new DealRule.Stars(g.N.Stars * 2, g.N.Stars * 2) });
            float ry = at;
            foreach (var p in g.Own) { Man(into, f, p, rx + ox, ry, rw, rh, c, sx, sw, first, byYear); ry += rh; }
            if (g.More > 0) { T(into, rx + ox + 21, ry + (rh - 18) / 2, 300, $"{g.More} more on loan", 12.5f, Mute); ry += rh; }
            foreach (var e in g.Plan) { Planned_(into, f, e, rx + ox, ry, rw, rh, c, sx, sw, first); ry += rh; }
            at += gh + between;
            if (!g.Equals(groups[^1])) into.Add(new Bx { X = px + ox, Y = at - between / 2 - 0.5f, W = iw, H = 1, Fill = 0x2C3745 });
        }

        // how many, and for how much, each season
        float fy = h - 2 - FootH;
        t.Add(new Bx { X = px, Y = fy, W = iw, H = 1, Fill = 0x3A4757 });
        T(t, rx, fy + 8, 260, "Under contract", 13.5f, White, true);
        for (int i = 0; i < RecruitRule.Seasons; i++)
        {
            var on = f.Own.Where(p => !p.LoanIn && p.End.Year > 0 && LastSeason(p.End, byYear) >= first + i).ToList();
            double sum = on.Where(p => !double.IsNaN(p.Wage)).Sum(p => p.Wage);
            T(t, rx + sx + i * sw + 10, fy + 8, sw - 12, $"{on.Count} players" + (sum > 0 ? $", {OfferFigures.Short(sum, f.Purse.Sign)}" : ""), 13, Txt);
        }
    }

    // back to front, right to left
    private static int Order(Posn.Spot s) => (int)(s.Y * 10) * 10 + (int)(-s.X * 2) + 2;

    private static void Man(Bx into, Recruiting f, Prospect p, float x, float y, float w, float rh, (float X, float W)[] c, float sx, float sw, int first, bool byYear)
    {
        var r = into.Add(new Bx { X = x, Y = y, W = w, H = rh });
        float m = rh / 2;
        Who(r, 0, m, c[0].W, p.P, 0, 13.5f, true);
        Stars(r, c[1].X, m, p.Now, p.Could, "-", c[1].W);
        T(r, c[2].X, m - 9, c[2].W, double.IsNaN(p.Wage) ? "-" : OfferFigures.Short(p.Wage, f.Purse.Sign), 12.5f, Soft, false, 1);
        var b = Bars(p, first, byYear);
        for (int i = 0; i < b.Length; i++)
        {
            if (b[i] == RecruitRule.Bar.None) continue;
            bool start = i == 0, end = i == b.Length - 1 || b[i + 1] == RecruitRule.Bar.None, last = b[i] == RecruitRule.Bar.Last, loan = b[i] == RecruitRule.Bar.Loan;
            // one long bar a contract: round only at its ends
            var e = r.Add(new Bx { X = sx + i * sw + (start ? 2 : 0), Y = 2, W = sw - (start ? 2 : 0) - (end ? 4 : 0), H = rh - 4, Fill = last ? 0x6B4E1Eu : loan ? 0x26323Fu : 0x31506Fu, Round = start || end ? 3 : 0 });
            string say = loan ? p.LoanIn ? "On loan here" : "On loan" : last ? "Last year" : "", age = Age(p, i);
            float aw = 60;
            T(e, 8, (rh - 4 - 18) / 2, aw, start && age != "" ? "Age " + age : age, 12.5f, last ? 0xF3DDB0u : 0xCFE0F2u);
            if (say != "") T(e, aw + 6, (rh - 4 - 17) / 2, e.W - aw - 14, say, 12, last ? Amber : Soft, false, 1);
        }
        if (p.End.Year == 0) T(r, sx + 10 + (b[0] == RecruitRule.Bar.None ? 0 : sw), m - 9, sw * 2, p.LoanIn ? "" : "Contract not known", 12.5f, Mute);
    }

    private static void Planned_(Bx into, Recruiting f, PlanBook.Entry e, float x, float y, float w, float rh, (float X, float W)[] c, float sx, float sw, int first)
    {
        var p = f.Found.Find(q => e.Same(q));
        var r = into.Add(new Bx { X = x, Y = y, W = w, H = rh });
        float m = rh / 2;
        if (p != null) Who(r, 0, m, c[0].W, p.P, 0, 13.5f, true, 0xFF8CC4); else T(r, 21, m - 9.5f, c[0].W - 21, e.Name, 13.5f, 0xFF8CC4, true);
        Stars(r, c[1].X, m, p?.Now ?? default, p?.Could ?? default, "-", c[1].W);
        T(r, c[2].X, m - 9, c[2].W, Or(e.Wage), 12.5f, Soft, false, 1);
        int from = Math.Clamp(e.Season - first, 0, RecruitRule.Seasons - 1);
        var b = r.Add(new Bx { X = sx + from * sw + 2, Y = 1, W = (RecruitRule.Seasons - from) * sw - 6, H = rh - 2, Fill = Pink, FillA = 0.10f, Edge = Pink, Round = 3 });
        for (int i = from; i < RecruitRule.Seasons; i++)
            if (e.Born > 0) T(b, (i - from) * sw + 7, (rh - 4 - 18) / 2, 60, (i == from ? "Age " : "") + (first + i - e.Born).ToString(Inv), 12.5f, 0xF7C6DF);
        T(b, 66, (rh - 4 - 17) / 2, sw - 80, "If signed", 12, 0xFF8CC4, false, 1);
    }

    // ---- what to sort out ----------------------------------------------------------------------------------------------------------------

    private static void Side(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "side", x, y, w, h, "What to Sort Out");
        float iw = w - 2 - Pad * 2, at = 48, foot = h - 2 - 12 - 34;
        if (f.Needs.Count == 0) return;
        var issues = Issues(f, 4);
        if (issues.Count == 0) { T(t, Pad, at + 4, iw, "Nothing: every position is covered, and no contract ends soon.", 13.5f, Soft); at += 34; }
        foreach (var i in issues)
        {
            var b = t.Add(new Bx { X = Pad, Y = at, W = iw, H = 58, Fill = 0x1F2935, Edge = 0x313E4D, Round = 6, Do = "need:" + i.At.At.Key, Lit = true });
            Pos(b, iw - 2 - 12 - 56, 19, i.At.At);
            T(b, 12, 8, iw - 2 - 24 - 64, i.Title, 14, White, true);
            T(b, 12, 30, iw - 26, i.Why, 13, Soft);
            at += 66;
        }
        at += 12;
        // the plan is asked for its room first: the list of contracts takes what is left
        int plan = Math.Min(Math.Max(1, f.Plan.Count), 5); float ph = 26 + plan * 30 + 16;
        var ends = f.Own.Where(p => p.End.Year > 0 && !p.Renewed && !p.LoanIn && Gap(f.Today, p.End) <= 36).OrderBy(p => p.End).ThenByDescending(p => double.IsNaN(p.Wage) ? 0 : p.Wage).ToList();
        int show = Math.Min(ends.Count, (int)Math.Max(0, (foot - 10 - ph - at - 26) / 30));
        Head3(t, Pad, at, iw, "Contracts that end first"); at += 24;
        if (ends.Count == 0) { T(t, Pad, at + 4, iw, "None in the next three years", 13.5f, Soft); at += 30; }
        for (int i = 0; i < show; i++)
        {
            var p = ends[i]; var r = t.Add(new Bx { X = Pad, Y = at, W = iw, H = 30 });
            Who(r, 0, 14.5f, iw - 180, p.P, 0, 13.5f, true);
            T(r, iw - 176, 5, 90, double.IsNaN(p.Wage) ? "" : $"{OfferFigures.Short(p.Wage, f.Purse.Sign)} {f.Purse.Per}", 13, Soft, false, 1);
            T(r, iw - 80, 5, 80, Short(p.End), 13.5f, Gap(f.Today, p.End) <= 21 ? Amber : Txt, true, 1);
            r.Add(new Bx { Y = 29, W = iw, H = 1, Fill = Thin });
            at += 30;
        }
        at += 16;
        Head3(t, Pad, at, iw, "In your plan"); at += 24;
        if (f.Plan.Count == 0) T(t, Pad, at + 4, iw, "Nobody yet. Add players on Targets.", 13.5f, Soft);
        foreach (var e in f.Plan.Take(plan))
        {
            var p = f.Found.Find(q => e.Same(q)); var r = t.Add(new Bx { X = Pad, Y = at, W = iw, H = 30 });
            if (p != null) Who(r, 0, 14.5f, iw - 140, p.P, 0, 13.5f, true, 0xFF8CC4); else T(r, 21, 5, iw - 161, e.Name, 13.5f, 0xFF8CC4, true);
            Words(r, iw - 66, 5, "Remove", "unplan:" + e.Id, 13);
            Pos(r, iw - 56, 14.5f, Posn.Of(e.Mask));
            r.Add(new Bx { Y = 29, W = iw, H = 1, Fill = Thin });
            at += 30;
        }
        Button(t, Pad, foot, iw, "Find Players for the Gaps", "need:" + f.Needs[0].At.Key, true);
    }

    private static readonly string[] Months = { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    private static string Short((int Year, int Month, int Day) d) => (d.Month is >= 1 and <= 12 ? Months[d.Month] + " " : "") + d.Year.ToString(Inv);
}
