using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The reports at half-time and at full-time, and what stands under the questions of the interview after the match, in the style of the match page
// (MatchStage). One page for both breaks: the score in the band, how the match went in one graph (who was on top, and under it the chances added up),
// the figures, the best player, everybody's marks. What the break is for has the lower right corner: at half-time whom to change and what the staff
// say, after the match who is hurt or suspended, the next one and how the others played. A tile FM has nothing for gives its place away.
// No Unity or FM types (pictures: tools/club-preview/MatchReports.cs, pages "break-").

internal static partial class MatchStage
{
    // Why he is the best: only what speaks for him, the two that count most
    internal static string Did(NowMan m)
    {
        string N(double v, string one, string many) => v == 1 ? one : $"{v:0} {many}"; var l = new List<string>();
        if (m.Goals > 0) l.Add(N(m.Goals, "goal", "goals")); if (m.Assists > 0) l.Add(N(m.Assists, "assist", "assists"));
        foreach (var (at, least, one, many) in new[] { (NowRule.Saves, 2, "save", "saves"), (NowRule.Key, 2, "key pass", "key passes"), (NowRule.Tackle, 3, "tackle won", "tackles won"), (NowRule.Cut, 3, "interception", "interceptions"), (NowRule.Past, 3, "dribble", "dribbles") }) if (m.V[at] >= least) l.Add(N(m.V[at], one, many));
        string s = string.Join(", ", l.Take(2)); return s == "" ? "" : char.ToUpperInvariant(s[0]) + s[1..];
    }

    // Who can't play the next one or carries something, and when that is
    private static void Leaves(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        const string title = "Before the next match"; var t = TileAt(page, "leaves", x, y, w, h, title); float iw = w - 2, foot = r.Next.Is ? 74 : 0, room = h - 2 - HeadH - foot; var l = r.After.Take(3).ToList(); float rh = room / 3;
        if (l.Count == 0) T(t, 16, HeadH + 20, iw - 32, "Nobody hurt or suspended", 14, Soft);
        for (int i = 0; i < l.Count; i++)
        {
            var (m, why, gone) = l[i]; uint ink = gone ? 0xF0686B : Amber; var b = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(b, 0, 0, iw, 0.09f); float face = Math.Min(40, rh - 10);
            HomePlan.Ringed(b, 16, (rh - face) / 2, face, m.P, ink, 2); Name(b, 28 + face, rh / 2 - 20, iw - face - 44, m, 14.5f); ReportPlan.Fit(b, 28 + face, rh / 2 + 0.5f, iw - face - 44, why, 13, ink);
        }
        if (!r.Next.Is) return; var n = t.Add(new Bx { Y = h - 2 - foot, W = iw, H = foot, Fill = Dark, FillA = 0.45f, Round = 7 }); Hair(n, 0, 0, iw, 0.12f);
        n.Add(new Bx { X = 18, Y = (foot - 44) / 2, W = 44, H = 44, Badge = r.Next }); T(n, 78, 15, iw - 94, "Next: " + r.Next.Name, 15, White, true); ReportPlan.Fit(n, 78, 38, iw - 94, MatchDayPlan.Joined(r.NextWhen, r.NextWhere), 13.5f, Soft);
    }

    // ---- under the questions of the interview after the match ------------------------------------------------------------------------------------------------

    // What they ask about: the match in figures, who stood out, what it leaves behind, the table
    internal static void Behind4(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var n = r.Now; bool leaves = r.After.Count > 0 || r.Next.Is, table = r.Stage.Table.Count > 0; int count = 2 + (leaves ? 1 : 0) + (table ? 1 : 0); const float gap = 12; float cw = R((w - (count - 1) * gap) / count), at = x;
        Figures(page, r.Stage, at, y, cw, h, 5); at += cw + gap; Best(page, r.Stage, at, y, cw, h); at += cw + gap;
        if (leaves) { Leaves(page, r, at, y, cw, h); at += cw + gap; }
        if (table) { var t = TileAt(page, "table", at, y, x + w - at, h, "The table now"); HomePlan.Aside(t, x + w - at, "The table now", r.Stage.League.Name); MatchDayPlan.LeagueRows(t, League(r.Stage), 0, HeadH, x + w - at - 2, h - 2 - HeadH, false); }
        foreach (var t in page.Kids) Still(t);
    }
    // Where a side stands with this match counted: FM's own word for it is still that of before the match (0.22.0: 3rd in the band, 2nd in the table under it)
    internal static void Stood(StageFacts f) { foreach (var s in new[] { f.Home, f.Away }) s.Place = Standing(f, s.Team, s.Place); }
    // The card of a player is a page of the match, which is over: nobody is pressed here (his hover icon stays)
    private static void Still(Bx b) { if (b.Do?.StartsWith("man:") == true) { b.Do = null; b.Lit = false; } if (b.Kids != null) foreach (var k in b.Kids) Still(k); }
}
