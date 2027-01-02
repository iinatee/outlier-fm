using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The match's pages on a 16:9 screen, 1,680 units across: each side in one column (MatchGrid.Slim). Pages "slim-"
internal static class Slims
{
    internal const float W = 1680, H = 786;
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("slim-match", Whole(MatchGrids.Roled(MatchGrids.Late())));
        { var f = MatchGrids.Roled(MatchGrids.Late()); f.Grid.Second[0] = "shots"; f.Grid.Second[1] = "heat"; yield return ("slim-match-other", Whole(f)); }
        { var f = MatchGrids.Roled(MatchGrids.Late()); yield return ("slim-man", Whole(f, f.Now.Away.Men.Find(q => q.No == 10))); }
        { var f = MatchReports.Facts(false); f.Grid2("shots", "net"); yield return ("slim-half", Half(f)); }
        { var f = MatchReports.Facts(true); f.Grid2("shots", "heat"); yield return ("slim-full", Half(f)); }
    }
    // the pages of a match that are one arrangement at every size, smaller here
    internal static IEnumerable<(string, Bx)> Smaller()
    {
        foreach (var (name, minW, minH, less, of) in new (string, float, float, float, System.Func<float, float, IEnumerable<(string, Bx)>>)[] { ("oppo-full", MatchOppoPlan.MinW, MatchOppoPlan.NeedH, 160, MatchOpposition.Pages), ("pens-full", 1900, 640, 160, MatchPenalties.Pages) })
            if (PageScale.Fit(W, 945 - less, minW, minH, out float w, out float h, out float k)) foreach (var (n, q) in of(w, h).Where(q => q.Item1 == name)) yield return ("slim-" + n, PageScale.Shrink(q, k)); else throw new System.Exception(name + k);
        { const float pitch = 508, w = W - pitch, full = 1180; float k = w / full; var p = PageScale.Shrink(MatchGrids.ShapePage(full, 690 / k), k); var page = new Bx { W = W, H = 945, Fill = 0x16202A }; foreach (var t in p.Kids) { t.X += pitch - 8; t.Y += 150; page.Add(t); } yield return ("slim-tactics", page); }
    }
    private static void Grid2(this BreakFacts r, string home, string away) { r.Stage.Grid.Second[0] = home; r.Stage.Grid.Second[1] = away; }
    internal static Bx Whole(StageFacts f, NowMan open = null) => Bar(Live(f, MatchGrids.Whole(f, open, false, "", W)), 8, false, "31:24", "2", "0");
    private static Bx Half(BreakFacts r) { var p = MatchReports.Whole(r, 883, W); foreach (var k in p.Kids) k.Y += 62; p.H = 945; return Bar(p, 16, true, r.Over ? "90:00" : "45:00", "0", r.Over ? "2" : "1"); }
    // FM's own small pitch, which the page leaves open, as a stand-in
    private static Bx Live(StageFacts f, Bx page)
    {
        var (x, y, w, h) = MatchGrid.Hole(W, H); var b = MatchGrid.Lawn(new Bx { Kids = new() }, x, y + 48, w, h); b.Fill = Olr.Deep; page.Kids.Insert(1, b); int i = 0; float[] at = { .06f, .5f, .3f, .2f, .28f, .42f, .27f, .62f, .32f, .82f, .44f, .5f, .5f, .3f, .52f, .7f, .56f, .44f, .66f, .24f, .68f, .62f, .95f, .5f, .6f, .16f, .57f, .4f, .62f, .58f, .58f, .84f, .48f, .36f, .47f, .66f, .4f, .2f, .37f, .5f, .34f, .56f, .41f, .8f };
        foreach (var s in new[] { f.Now.Home, f.Now.Away }) foreach (var m in s.Men) { const float d = 17; var c = b.Add(new Bx { X = at[2 * i] * w - d / 2, Y = at[2 * i + 1] * h - d / 2, W = d, H = d, Fill = s.One, Edge = Olr.Deep, Round = d / 2 }); Sheet.T(c, -3, 1, d + 4, m.No.ToString(), 9.5f, MatchDayPlan.Ink(s.One, s.Two), true, 0); i++; }
        return page;
    }
    // FM's bar on top, as a stand-in: the menus at the left close to each other, so that the three pages have room before the score
    private static Bx Bar(Bx page, float y, bool still, string time, string home, string away)
    {
        const float h = 36; void Group(float x, params (string Name, float W, bool Down)[] all)
        {
            var t = page.Add(new Bx { X = x, Y = y, W = all.Sum(a => a.W), H = h, Fill = Olr.Well, FillA = 0.96f, Edge = Olr.Edge, Round = 7 }); float at = 0;
            foreach (var (name, w, down) in all) { Sheet.T(t, at + 12, 7, w - 14, name, 14, Olr.White, false, down ? (sbyte)-1 : (sbyte)0).X = down ? at + 12 : at + 7; if (down) MatchGrid.Chevron(t, at + w - 20, 15); at += w; if (at < t.W - 2) t.Add(new Bx { X = at - 1, W = 1, H = h - 2, Fill = Olr.Lifted }); }
        }
        Group(14, ("Tactics", 78, false), ("Attacking", 114, true), ("Shouts", 94, true), ("Tweaks", 94, true)); if (!still) Group(402, ("Set Pieces", 98, false), ("Penalties", 92, false), ("Opposition", 98, false));
        float x = 712; var clock = page.Add(new Bx { X = x, Y = y + 5, W = 48, H = 26, Fill = 0x37003C, Round = 2 }); Sheet.T(clock, 0, 4, 48, time, 13, Olr.White, true, 0);
        void Side(float sx, string s, uint fill, uint ink) { var b = page.Add(new Bx { X = sx, Y = y + 5, W = 62, H = 26, Fill = fill }); HomePlan.Big(b, 0, -1, 62, s, 20, ink, 0); }
        Side(x + 52, "GRO", 0x1B7A43, Olr.White); var m = page.Add(new Bx { X = x + 114, Y = y + 2, W = 76, H = 32, Fill = Olr.Deep, Round = 3 }); HomePlan.Big(m, 0, 0, 76, $"{home} - {away}", 23, Olr.White, 0); Side(x + 190, "ROD", 0xF8D000, 0x111111);
        if (still) MatchGrid.Press(page, W - 14 - 170, y, "Address the Team", "talk", true, 36, 170); else Group(W - 14 - 114, ("", 38, false), ("", 38, false), ("", 38, false));
        if (!still) { float gx = W - 128; page.Add(new Bx { X = gx + 12, Y = y + 10, W = 16, H = 16, Draw = p => { p.Ring(7, 7, 5, Olr.White, 1, 2.4f); p.Ring(7, 7, 1.6f, Olr.White, 1, 1.4f); } }); page.Add(new Bx { X = gx + 48, Y = y + 10, W = 18, H = 16, Draw = p => { foreach (int i in new[] { 2, 8, 14 }) p.Disc(i, 7.5f, 1.5f, Olr.White, 1); } }); page.Add(new Bx { X = gx + 88, Y = y + 10, W = 14, H = 16, Draw = p => { for (int i = 0; i < 6; i++) p.Line(3 + i, 2.5f + i, 3 + i, 12.5f - i, Olr.White, 1, 1.5f); } }); }
        return page;
    }
}
