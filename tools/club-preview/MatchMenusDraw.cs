using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.MatchGrid;
using static Outlier.Sheet;

namespace Outlier;

// Shouts and Tweaks of a match as they are to look (Nathan 26 Dec 2026, of 0.37: "It should contain Tactics, Mentality, Shouts (reworked) and Tweaks (reworked)"). FM's own
// templates are changed to it (matchmenus.py): this is the drawing only
internal static class MatchMenusDraw
{
    private const float HeadHigh = 36, Row = 30;
    private static readonly (string, string)[] Shouts =
    {
        ("Well Done", "Praises the team's performance and encourages them to keep it up."), ("Up Your Game", "Tells the team that more is expected of them."),
        ("Calm Down", "Asks the team to settle and keep their heads."), ("No Pressure", "Takes the pressure off and lets the team play freely."),
        ("Dig Deeper", "Asks the team for one more effort when they tire."), ("Wake Up", "Shakes the team up when they look half asleep."),
    };
    private static readonly (string Head, string[] L)[] Tweaks =
    {
        ("With the ball", new[] { "Go Long", "Play Out From the Back", "Play With More Urgency", "Play With More Patience", "Exploit the Width", "Go Narrower", "Swap Wings" }),
        ("Without the ball", new[] { "Press Aggressively", "Press Less Aggressively", "Get Physical", "Disrupt", "Take a Breather" }),
        ("Late in the match", new[] { "Throw the Kitchen Sink", "Shut Up Shop", "GK To Go Up For Set Pieces" }),
    };

    private static Bx Menu(Bx p, float x, float y, float w, float h, string title, bool team, string aside = null)
    {
        var t = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Deep, Edge = Olr.EdgeStrong, Round = 6, Clip = true }); Band(t, w - 2, HeadHigh);
        float tw = HomePlan.Slim(title.ToUpperInvariant(), 17) + 6; t.Add(new Bx { X = 13, Y = 6, W = tw, H = 24, Text = title.ToUpperInvariant(), Size = Olr.HeadSize, Ink = Title, Bold = true, Narrow = true });
        float sx = w - 2 - 12 - 160; var s = t.Add(new Bx { X = sx, Y = 6, W = 160, H = 24, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4 });
        foreach (bool q in new[] { true, false }) { var o = s.Add(new Bx { X = q ? 0 : 66, W = q ? 66 : 92, H = 22, Round = 4, Fill = q == team ? Field : null }); T(o, 0, 1.2f, q ? 66 : 92, q ? "Team" : "Individual", 13, q == team ? White : Soft, false, 0); }
        if (aside != null) { Press(t, sx - 84, 5, aside, "x", false, 26, 72); } return t;
    }
    private static void Sub(Bx t, float x, float y, float w, string s, string right = null) { t.Add(new Bx { X = x, Y = y, W = w, H = 26, Fill = Olr.Bar }); t.Add(new Bx { X = x + 13, Y = y + 3, W = w - 26, H = 20, Text = s.ToUpperInvariant(), Size = Olr.SubSize, Ink = Title, Bold = true, Narrow = true }); if (right != null) T(t, x + w - 113, y + 4, 100, right, 13, Grey, false, 1); }
    private static void On(Bx r, float w, bool lit, bool set) { if (lit || set) { r.Fill = Olr.Picked; r.FillA = lit ? 0.75f : 1; } if (set) { r.Add(new Bx { W = 3, H = r.H, Fill = Olr.MainEdge }); r.Add(new Bx { X = w - 26, Y = r.H / 2 - 6, W = 14, H = 12, Sig = "ok", Draw = p => p.Path(new[] { 1f, 6f, 5f, 10f, 12f, 1f }, Olr.Good, 1, 2) }); } }

    internal static Bx TeamShouts(Bx p, float x, float y)
    {
        const float w = 640, rh = 62; var t = Menu(p, x, y, w, HeadHigh + 3 * rh + 2, "Shouts", true); float cw = (w - 2) / 2;
        for (int i = 0; i < Shouts.Length; i++)
        {
            int c = i % 2, r = i / 2; var b = t.Add(new Bx { X = c * cw, Y = HeadHigh + r * rh, W = cw, H = rh }); On(b, cw, i == 0, false); if (r > 0) Hr(b, 0, 0, cw); if (c > 0) b.Add(new Bx { W = 1, H = rh, Fill = Olr.Rule });
            T(b, 13, 6, cw - 26, Shouts[i].Item1, 15, White); b.Add(new Bx { X = 13, Y = 26, W = cw - 26, H = 34, Text = Shouts[i].Item2, Size = 12.5f, Ink = Soft, Wrap = true });
        }
        return t;
    }
    internal static Bx TeamTweaks(Bx p, float x, float y)
    {
        float[] cols = { 244, 234, 258 }; float w = cols.Sum() + 2, h = HeadHigh + 26 + 7 * Row + 8; var t = Menu(p, x, y, w, h, "Tweaks", true, "Reset"); float cx = 0;
        for (int g = 0; g < 3; g++)
        {
            float cw = cols[g]; Sub(t, cx, HeadHigh, cw, Tweaks[g].Head); if (g > 0) t.Add(new Bx { X = cx, Y = HeadHigh, W = 1, H = h - HeadHigh, Fill = Olr.Edge });
            for (int i = 0; i < Tweaks[g].L.Length; i++) { var r = t.Add(new Bx { X = cx + 1, Y = HeadHigh + 28 + i * Row, W = cw - 1, H = Row }); On(r, cw - 1, g == 1 && i == 0, g == 0 && i == 4); T(r, 12, 5, cw - 34, Tweaks[g].L[i], 14.5f, White); }
            cx += cw;
        }
        Says(t, w - 2 - cols[2] + 1, HeadHigh + 28 + 3 * Row + 6, cols[2] - 1, h - 2 - (HeadHigh + 28 + 3 * Row + 6), "Press Aggressively", "Closes the other side down sooner and higher up the pitch. Costs condition."); return t;
    }
    // what the one under the mouse does, in the room the shortest column leaves
    private static void Says(Bx t, float x, float y, float w, float h, string name, string what)
    {
        var b = t.Add(new Bx { X = x + 9, Y = y, W = w - 18, H = h - 9, Fill = Olr.Bar, Edge = Olr.Edge, Round = 5 }); T(b, 11, 7, w - 40, name, 14, White, true); b.Add(new Bx { X = 11, Y = 29, W = w - 42, H = h - 44, Text = what, Size = 13, Ink = Soft, Wrap = true });
    }
    private static float Men(Bx t, StageFacts f, float y, float w, Func<int, bool> on, Func<int, string> right, bool boxes)
    {
        var us = f.Now.Of(f.Now.OursHome); int i = 0;
        foreach (var m in us.Men)
        {
            var r = t.Add(new Bx { Y = y, W = w, H = 27 }); if (i > 0) Hr(r, 0, 0, w); On(r, w, false, false); if (on(i)) { r.Fill = Olr.Picked; r.FillA = 1; r.Add(new Bx { W = 3, H = 27, Fill = Olr.MainEdge }); } float nx = 13;
            if (boxes) { var b = r.Add(new Bx { X = 13, Y = 6.5f, W = 14, H = 14, Fill = on(i) ? Olr.Main : Olr.Bar, Edge = Olr.EdgeStrong, Round = 3 }); if (on(i)) b.Add(new Bx { X = 0, Y = 1, W = 13, H = 12, Sig = "k", Draw = p => p.Path(new[] { 2f, 5f, 5f, 8.5f, 10f, 2f }, White, 1, 1.8f) }); nx = 37; }
            Spot(r, nx, 13.5f, 56, m.Pos, 19); T(r, nx + 66, 3.5f, 150, m.Says, 14, White); if (right(i) is { } s) T(r, w - 143, 4, 130, s, 13, s == "" ? Grey : Soft, false, 1); if (boxes) { T(r, w - 60, 4, 47, $"{m.Fit:0}%", 13, Condition(m.Fit), false, 1); T(r, w - 190, 4, 124, m.Mood, 13, m.Mood == "Motivated" || m.Mood == "Fired up" ? Olr.Good : Soft, false, 1); } y += 27; i++;
        }
        return y;
    }
    internal static Bx OneShouts(Bx p, StageFacts f, float x, float y)
    {
        const float w = 640, lw = 420; float h = HeadHigh + 26 + 11 * 27 + 2; var t = Menu(p, x, y, w, h, "Shouts", false); Sub(t, 0, HeadHigh, lw, "Players", "Select all"); var l = t.Add(new Bx { Y = HeadHigh + 26, W = lw, H = h - HeadHigh - 28 }); Men(l, f, 0, lw, i => i is 3 or 9, _ => null, true);
        t.Add(new Bx { X = lw, Y = HeadHigh, W = 1, H = h - HeadHigh, Fill = Olr.Edge }); Sub(t, lw + 1, HeadHigh, w - 3 - lw, "Say to 2 players"); float ry = HeadHigh + 28; int k = 0; foreach (var s in new[] { "Encourage", "Demand More", "Praise", "Calm Down", "Criticise" }) { var r = t.Add(new Bx { X = lw + 1, Y = ry, W = w - 3 - lw, H = Row }); On(r, w - 3 - lw, k == 1, false); T(r, 12, 5, 180, s, 14.5f, White); ry += Row; k++; } return t;
    }
    internal static Bx OneTweaks(Bx p, StageFacts f, float x, float y)
    {
        const float w = 738, lw = 420; float h = HeadHigh + 26 + 11 * 27 + 2; var t = Menu(p, x, y, w, h, "Tweaks", false, "Reset"); Sub(t, 0, HeadHigh, lw, "Players", "Tweaks set"); var l = t.Add(new Bx { Y = HeadHigh + 26, W = lw, H = h - HeadHigh - 28 }); Men(l, f, 0, lw, i => i == 9, i => i == 9 ? "1" : i == 4 ? "2" : "", false);
        t.Add(new Bx { X = lw, Y = HeadHigh, W = 1, H = h - HeadHigh, Fill = Olr.Edge }); float rw = w - 3 - lw; Sub(t, lw + 1, HeadHigh, rw, "Tweaks for Paul"); float ry = HeadHigh + 28; int k = 0; foreach (var s in new[] { "Make Something Happen", "Run At Defence", "Shoot On Sight", "Hold Position", "Stay Wider" }) { var r = t.Add(new Bx { X = lw + 1, Y = ry, W = rw, H = Row }); On(r, rw, k == 1, k == 0); T(r, 12, 5, 240, s, 14.5f, White); ry += Row; k++; }
        Says(t, lw + 1, ry + 8, rw, h - 2 - ry - 8, "Run At Defence", "Takes the ball at the defenders instead of passing it on."); return t;
    }
    internal static IEnumerable<(string, Bx)> Pages(Func<StageFacts> late)
    {
        var f = late(); MatchGrids.Bench(f); var d = new Bx { W = 2258, H = 945, Kids = new() };
        // FM's bar with four parts in place of five
        var bar = d.Add(new Bx { X = 14, Y = 3, W = 560, H = 40, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 7 }); float x = 0; foreach (var (s, w, open) in new[] { ("Tactics", 110f, false), ("Mentality  Positive", 200, false), ("Shouts", 124, true), ("Tweaks", 124, false) }) { var b = bar.Add(new Bx { X = x, W = w, H = 38, Fill = open ? Olr.Picked : null }); if (s.StartsWith("Mentality")) { T(b, 16, 9, 80, "Mentality", 15, Soft); T(b, 98, 9, 80, "Positive", 15, White); } else T(b, 18, 9, w - 30, s, 15, White); if (s != "Tactics") Chevron(b, w - 24, 17); if (s != "Tweaks") bar.Add(new Bx { X = x + w - 1, W = 1.5f, H = 38, Fill = Olr.Edge }); x += w; }
        TeamShouts(d, 14, 64); TeamTweaks(d, 760, 64); OneShouts(d, f, 14, 400); OneTweaks(d, f, 760, 400); d.H = 800; d.W = 1530; yield return ("draw-menus", d);
    }
}
