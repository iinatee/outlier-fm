using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.CompSitePlan;
using static Outlier.Sheet;

namespace Outlier;

// For the build after 0.15 (owner 23 Dec 16:02: "Champions league is good but I'm not sure about the domestic cups"; drawings: Fm Skin/screens/
// competitions/cups-v1): Competition > Stages for a round of ties. Every tie in view, by the day it is played on, with the rounds before it in one
// list of results beside it. CompTable asks FM and shows it. No Unity or FM types here (tests: CompTablePlanTests.cs; pictures: tools/club-preview).
internal static class CompTiesPlan
{
    internal const int Most = 64;              // ties: a first round of 128 clubs
    internal const float Strip = 52, DayH = 32, Pad = 16;
    internal static bool Can(CompFacts f) => f.Rounds.Count == 1 && f.Rounds[0].Ties.Count is > 0 and <= Most && f.Rounds[0].Ties.All(q => q.Home.Is && q.Away.Is);

    // "Tuesday 25 October"
    private static readonly string[] Months = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    internal static string Long(string day)
    {
        var (y, m, d) = TransferPlan.DateOf(day);
        try { return y == 0 ? "" : $"{new DateTime(y, m, d).DayOfWeek} {d} {Months[m]}"; } catch { return ""; }
    }

    // "25 to 27 Oct"
    internal static string Span(IEnumerable<string> days)
    {
        var all = days.Where(d => d != "").OrderBy(CompTablePlan.Days).ToList();
        if (all.Count == 0) return "";
        string a = Date(all[0]), b = Date(all[^1]);
        if (a == b) return a;
        string[] p = a.Split(' '), q = b.Split(' ');
        return (p.Length == 2 && q.Length == 2 && p[1] == q[1] ? p[0] : a) + " to " + b;
    }

    // What the round means for your team; the way in FM says it (Entry) while you are not in it
    internal static string Yours(CompFacts f)
    {
        var mine = f.Rounds[0].Ties.FirstOrDefault(q => q.Ours);
        if (mine == null) return f.Yours == "" ? "" : char.ToLowerInvariant(f.Yours[0]) + f.Yours.Substring(1);
        if (!mine.Over || mine.Won == 0) return "";
        return mine.Won > 0 == mine.HomeIsOurs ? "are through" : "are out";
    }

    private static int Across(int n) => n <= 4 ? 1 : n <= 36 ? 2 : 3;

    // The part under FM's drop-downs
    internal static Bx Ties(TableFacts t, float w, float h)
    {
        var f = t.F; var page = new Bx { W = w, H = h };
        if (!Can(f)) return page;
        var round = f.Rounds[0];
        var ties = round.Ties.OrderBy(q => q.Day == "" ? int.MaxValue : CompTablePlan.Days(q.Day)).ThenBy(q => q.Ours ? 0 : 1).ThenBy(q => q.Time, StringComparer.Ordinal).ToList();
        Head(page.Add(new Bx { Key = "strip", W = w, H = Strip }), f, round, w);

        int n = ties.Count, cols = Across(n), per = (n + cols - 1) / cols;
        bool days = ties.Any(q => q.Day != "");
        const float gap = 28; float cw = Whole((w - 2 * Pad - (cols - 1) * gap) / cols), top = Strip + 4, room = h - top - 10;
        int Heads(int c) => !days ? 0 : ties.Skip(c * per).Take(per).Select(q => q.Day).Distinct().Count();
        float row = Enumerable.Range(0, cols).Where(c => c * per < n).Min(c => (room - Heads(c) * DayH) / per);
        row = Math.Min(row, cols == 1 ? 156 : n <= 8 ? 110 : 60);
        for (int c = 0; c < cols; c++)
        {
            float x = Pad + c * (cw + gap), y = top;
            if (c > 0) page.Add(new Bx { Key = "line" + c, X = x - gap / 2, Y = top + 6, W = 1, H = room - 6, Fill = Line, FillA = 0.12f });
            string day = null;
            for (int i = c * per; i < Math.Min(n, (c + 1) * per); i++)
            {
                var q = ties[i]; bool first = i == c * per;
                if (days && q.Day != day)
                {
                    int all = ties.Count(z => z.Day == q.Day); bool more = first && i > 0 && ties[i - 1].Day == q.Day;
                    Day(page.Add(new Bx { Key = "day" + i, X = x, Y = y, W = cw, H = DayH }), q.Day == "" ? "Other ties" : Long(q.Day), more ? "continued" : all == 1 ? "1 tie" : all + " ties");
                    y += DayH; first = true;
                }
                day = q.Day;
                Row(page.Add(new Bx { Key = "tie" + i, X = x, Y = y, W = cw, H = row }), q, cw, row, !first);
                y += row;
            }
        }
        return page;
    }

    private static void Head(Bx b, CompFacts f, CompRound round, float w)
    {
        b.Fill = Bar; b.FillA = 0.6f;
        Hair(b, 0, 0, w, 0.12f); Hair(b, 0, Strip - 1, w, 0.12f);
        float tw = Math.Min(Wide(round.Name, 17, true) + 6, 420), mid = Strip / 2;
        Words(b, 18, mid, tw, round.Name, 17, White, true);
        int n = round.Ties.Count; string span = Span(round.Ties.Select(q => q.Day));
        At(b, 18 + tw + 12, mid, 260, (n == 1 ? "1 tie" : n + " ties") + (span == "" ? "" : ", " + span), 13.5f, Soft);
        string say = Yours(f);
        if (say == "" || !f.Us.Is) return;
        float sw = Math.Min(Wide(say, 13.5f) + 4, 420), nw = Math.Min(Wide(f.Us.Name, 13.5f, true) + 8, 240);
        Words(b, w - 18 - sw, mid, sw, say, 13.5f, Olr.Second, false, 1);
        Club(b, w - 18 - sw - 6 - nw, mid, nw, f.Us, 13.5f, true, 1);
    }

    private static void Day(Bx b, string day, string aside)
    {
        float w = Wide(day, 15, true) + 6;
        b.Add(new Bx { Y = 6, W = w, H = 21, Text = day.ToUpperInvariant(), Size = Olr.SubSize, Ink = Sheet.Head, Bold = true, Narrow = true });
        At(b, w + 8, 17, 120, aside, 12.5f, Mute);
    }

    private static void Row(Bx b, CompTie q, float w, float h, bool hair)
    {
        if (q.Ours) { b.Fill = UsMark; b.FillA = UsWash; }
        if (hair) Hair(b, 0, 0, w, 0.06f);
        bool big = h >= 90; float mid = h / 2, bw = big ? 88 : 76, bh = h < 28 ? h : Math.Min(big ? 38 : 32, h - 6), crest = Math.Min(big ? 58 : 28, h - 6), gap = big ? 14 : 8;
        float side = (w - bw) / 2 - crest - 2 * gap - 10, z = big ? 19 : Math.Min(15, h * 0.6f), small = big ? 13 : 12;
        var m = b.Add(new Bx { X = (w - bw) / 2, Y = mid - bh / 2, W = bw, H = bh, Fill = h < 28 ? null : Sheet.Bar, Edge = h < 28 ? null : Sheet.Edge, Round = 4 });
        bool under = q.Over && q.Under != "";
        bool inside = under && !big && bh >= 31;
        if (under && !big && !inside) { m.TipTitle = $"{q.Home.Name} v {q.Away.Name}"; m.Tip = new() { ("Decided", q.Under) }; }
        MatchLinkRule.Opens(m, q.Link);
        At(m, 2, inside ? bh / 2 - 7 : bh / 2 - 1, bw - 6, q.Over ? Or(q.Main) : q.Time != "" ? q.Time : "v", inside ? 13 : big ? 18 : Math.Min(14.5f, z), White, true, 0).Link = q.Link.Is ? q.Link : null;
        if (inside) At(m, 1, bh / 2 + 7, bw - 4, q.Under, 10, Soft, false, 0);
        else if (under && big) At(b, w / 2 - 130, mid + bh / 2 + 14, 260, q.Under, 12.5f, Soft, false, 0);
        void Team(Named n, Named of, bool home, bool ours)
        {
            bool sub = of.Is && h >= 38, lost = q.Over && q.Won != 0 && q.Won > 0 != home;
            float bx = home ? (w - bw) / 2 - gap - crest : (w + bw) / 2 + gap, tx = home ? 10 : bx + crest + gap;
            sbyte al = home ? (sbyte)1 : (sbyte)-1;
            Badge(b, bx, mid, crest, n);
            Club(b, tx, sub ? mid - z * 0.55f : mid, side, n, z, ours, al, lost ? Soft : Txt, q.Over && !lost && q.Won != 0);
            if (sub) Words(b, tx, mid + (big ? 14 : 10), side, of.Brief != "" && Wide(of.Name, small) > side ? of.Brief : of.Name, small, Mute, false, al);
        }
        Team(q.Home, q.HomeOf, true, q.Ours && q.HomeIsOurs); Team(q.Away, q.AwayOf, false, q.Ours && !q.HomeIsOurs);
    }

    // ---- what was played before it ---------------------------------------------------------------------------------------------------------------

    // Days of results, the latest first, each with its matches: what is on the page as a tie isn't there again
    internal static List<(string Day, List<CompGame> Games)> Played(CompFacts f)
    {
        var shown = f.Rounds.SelectMany(r => r.Ties).Where(q => q.Over).Select(q => (q.Home.Name, q.Away.Name, q.Day)).ToHashSet();
        return f.Games.Where(g => g.Over && g.Home.Is && g.Away.Is && g.Day != "" && !shown.Contains((g.Home.Name, g.Away.Name, g.Day)))
            .GroupBy(g => g.Day).OrderByDescending(g => CompTablePlan.Days(g.Key)).Select(g => (g.Key, g.OrderBy(x => f.IsUs(x.Home) || f.IsUs(x.Away) ? 0 : 1).ThenBy(x => x.Time, StringComparer.Ordinal).ToList())).ToList();
    }

    internal static Bx Results(TableFacts t, float w, float h)
    {
        var f = t.F; var page = new Bx { W = w, H = h };
        var b = TileAt(page, "played", 0, 0, w, h, "Results", t.Fixtures ? "go:fixtures" : null);
        const float least = 24; float iw = w - 2, y = HeadH + 4, room = h - 2 - HeadH - 12;
        var days = Played(f);
        if (days.Count == 0) { if (f.GamesIn) None(b, w, HeadH + room / 2, "No earlier results to show"); return page; }
        // whole days as long as there is room; of the first one as many as there is room for
        var some = new List<(string Day, List<CompGame> Games)>(); float used = 0;
        foreach (var (day, games) in days)
        {
            float needs = DayH + games.Count * least;
            if (some.Count > 0 && used + needs > room) break;
            int most = Math.Max(1, (int)((room - used - DayH) / least));
            some.Add((day, games.Take(most).ToList()));
            used += DayH + Math.Min(most, games.Count) * least;
        }
        var rounds = some.SelectMany(d => d.Games).Select(g => g.Round).Where(r => r != "").Distinct().ToList();
        if (rounds.Count is 1 or 2) Words(b, iw - 14 - 380, 19, 380, string.Join(" and ", rounds), 13, Soft, false, 1);
        float row = Math.Min(38, (room - some.Count * DayH) / some.Sum(d => d.Games.Count)), z = Math.Min(14, row * 0.62f), d = Math.Min(22, row - 4), m = (iw - 24) / 2;
        foreach (var (day, games) in some)
        {
            Day(b.Add(new Bx { X = 14, Y = y, W = iw - 28, H = DayH }), Long(day), "");
            y += DayH;
            for (int i = 0; i < games.Count; i++, y += row)
            {
                var g = games[i];
                var r = b.Add(new Bx { X = 12, Y = y, W = iw - 24, H = row });
                if (i > 0) Hair(r, 0, 0, iw - 24, 0.06f);
                Club(r, 0, row / 2, m - 78, g.Home, z, f.IsUs(g.Home), 1);
                Badge(r, m - 68 + (22 - d) / 2, row / 2, d, g.Home);
                MatchLinkRule.Score(r, m - 43, row / 2, 86, Math.Min(26, row - 2), Or(g.Score), g.Link, z, White);
                Badge(r, m + 46 + (22 - d) / 2, row / 2, d, g.Away);
                Club(r, m + 78, row / 2, m - 78, g.Away, z, f.IsUs(g.Away));
            }
        }
        return page;
    }
}
