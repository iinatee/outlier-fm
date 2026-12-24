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

internal sealed class BreakFacts
{
    public StageFacts Stage = new();
    public bool Over;                                                          // false: half-time
    public string Score = "", When = "", Ground = "";                                       // "0 – 2"; "Eredivisie at Euroborg, Sunday 9 October"
    public string View = "ratings"; public bool CanSwap;                       // marks, heat, passes; CanSwap: a change can be made from here
    public readonly List<(float Minute, double Home, double Away)> Chances = new();      // expected goals added up, whenever they grow
    public NowMan Star; public double StarMark = double.NaN;                   // FM's player of the match; none: the best mark
    public readonly List<(NowMan M, string Why, bool Out)> After = new();      // who comes out of it hurt, suspended or tired
    public Named Next = new(); public string NextWhen = "", NextWhere = "";
    public readonly List<(Named Home, Named Away, string Score)> Others = new();
    public readonly List<(NowMan Off, NowMan On, string Why, string Offer, string State)> Changes = new();      // State: "", or what has become of it ("Set", "Waiting")
    public NowFacts Now => Stage.Now;
    // FM has the same report before extra time and in the middle of it
    public (int Home, int Away)? Pens;                                         // the shoot-out, where there was one
    private string Shot => Pens is { } p && p.Home != p.Away ? $", {(p.Home > p.Away ? Now.Home : Now.Away).Short} won {Math.Max(p.Home, p.Away)} \u2013 {Math.Min(p.Home, p.Away)} on penalties" : "";
    public string Called => Over ? (Now.Minute > 105 ? "After extra time" : "Full time") + Shot : Now.Minute > 100 ? "Half-time in extra time" : Now.Minute > 60 ? "Before extra time" : "Half-time";
    public bool Early => !Over && Now.Minute <= 60;
    public NowMan Best => Star ?? MatchStage.On(Now).Concat(Now.Home.Rest).Concat(Now.Away.Rest).Where(m => m.Rating > 0).OrderByDescending(m => m.Rating).FirstOrDefault();
}

internal static partial class MatchStage
{
    internal const float ReportH = 894; private const float WideW = 924, UnderH = 282;

    internal static Bx Report(BreakFacts r, float w, float h)
    {
        var page = new Bx { W = w, H = h }; foreach (string k in ReportParts) page.Add(ReportPart(r, k, w, h)); return page;
    }
    // Each tile by a name that stays, whatever it holds: a page that is up is changed one tile at a time (MatchBreak)
    internal static readonly string[] ReportParts = { "band", "story", "stats", "star", "table", "marks", "shots", "left", "right" };
    internal const float ReportLeastW = 2180, ReportLeastH = 800;

    internal static Bx ReportPart(BreakFacts r, string key, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var f = r.Stage;
        float y = Top + BandH + Gap, low = h - Foot - UnderH, over = low - Gap - y, cw = R((w - 2 * Side - WideW - 3 * Gap) / 3), x1 = Side + WideW + Gap, x2 = x1 + cw + Gap, x3 = x2 + cw + Gap, w3 = w - Side - x3;
        // the break's own two; where FM has nothing for one, who stood out and the last meetings
        bool left = r.Over ? r.After.Count > 0 || r.Next.Is : r.Changes.Count > 0, right = r.Over ? r.Others.Count > 0 : f.Advice != ""; float both = w - Side - x2;
        switch (key)
        {
            case "band": Scored(page, r, w - 2 * Side); break; case "story": Story(page, r, Side, y, WideW, over); break; case "stats": Sums(page, f.Now, x1, y, cw, over); break; case "star": Star(page, r, x2, y, cw, over); break;
            case "table": if (f.Now.NoTable && f.Meetings.Count > 0) Met(page, "table", f, x3, y, w3, over); else Table(page, f, x3, y, w3, over); break;
            case "marks": Marks(page, r, Side, low, WideW, UnderH); break; case "shots": Shots(page, f, x1, low, cw, UnderH); break;
            case "left": Left(); break; case "right": Right(); break;
        }
        if (page.Kids == null || page.Kids.Count == 0) page.Add(new Bx());     // nothing for this place: the other one has it
        page.Kids[0].Key = key; return page.Kids[0];

        void Left() { float all = right || f.Meetings.Count > 0 ? cw : both; if (!left) Best(page, f, x2, low, all, UnderH, r.Best); else if (r.Over) Leaves(page, r, x2, low, all, UnderH); else Changes(page, r, x2, low, all, UnderH); }
        void Right() { if (!right) { if (f.Meetings.Count > 0) Met(page, "others", f, x3, low, w3, UnderH); } else if (r.Over) Others(page, r, x3, low, w3, UnderH); else Advice(page, f, x3, low, w3, UnderH); }
    }

    // ---- the band: the score between the clubs ---------------------------------------------------------------------------------------------------------------

    private static void Scored(Bx page, BreakFacts r, float w)
    {
        var f = r.Stage; var t = page.Add(new Bx { Key = "band", X = Side, Y = Top, W = w, H = BandH, Fill = Ground, Edge = Edge, Round = 8 }); float iw = w - 2, ih = BandH - 2, mid = 560, x = R((iw - mid) / 2);
        HomePlan.Blocks(t, iw, ih, ClubBlock, f.Home, f.Away, 7, true); Club(t, f, true, x - 14, iw, ih); Club(t, f, false, x - 14, iw, ih);
        HomePlan.Big(t, x, 10, mid, r.Score, 74, White, 0); T(t, x, 109, mid, r.Called, 15, White, true, 0); ReportPlan.Fit(t, x, 131, mid, r.When, 13.5f, Soft, false, 0);
    }

    // ---- how it went ------------------------------------------------------------------------------------------------------------------------------------------

    // Five minutes to a bar, and on the same minutes the chances added up: a goal goes through both
    private static void Story(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        const string title = "How the match went"; var n = r.Now; var t = TileAt(page, "story", x, y, w, h, title); float iw = w - 2; const float pad = 20, axis = 26; HomePlan.Aside(t, w, title, Told(r));
        bool race = r.Chances.Count > 1; float gw = iw - 2 * pad - (race ? 78 : 0);
        int to = NowRule.Length(n.Minute, n.Extra, n.Momentum.Count); if (r.Early) to = 45; float At(float m) => pad + Math.Clamp(m / to, 0, 1) * gw;
        // who scored stands beside his ball, or a line higher where others are close: those lines come out of the bars' room
        var goals = n.Events.Where(e => e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen).OrderBy(e => e.Minute).ToList(); var said = goals.Select(e => $"{e.Who} {e.Minute}'" + (e.Kind == NowKind.Own ? " (own goal)" : "")).ToList();
        var (balls, names) = Beside(goals.Select(e => At(e.Minute)).ToList(), said.Select(s => Wide(s, 13, true) + 3).ToList(), pad - 8, pad + gw); int lines = names.Select(q => q.Line).DefaultIfEmpty(0).Max();
        float top = HeadH + 34 + 18 * lines, all = h - 2 - axis - top, barH = race ? R(all * 0.44f) : all, y2 = top + barH + 36, raceH = h - 2 - axis - y2;
        const string sum = "Expected goals, added up";
        for (int m = 0; m <= to; m += 15) { t.Add(new Bx { X = At(m), Y = top, W = 1, H = h - 2 - axis - top, Fill = Line, FillA = m == 45 && to > 45 ? 0.32f : 0.1f }); T(t, At(m) - 40, h - axis + 1, 80, m == 45 ? "Half-time" : m + "'", 12, Soft, false, 0); }
        double most = Math.Max(0.35, n.Momentum.Select(v => Math.Abs((double)v)).DefaultIfEmpty(0).Max()); float mid = top + barH / 2;
        for (int i = 0; i < n.Momentum.Count; i++)
        {
            float v = n.Momentum[i], tall = Math.Max(2, (float)(Math.Abs(v) / most) * (barH / 2 - 4)), from = At(NowRule.Begins(n.MomentumAt, i)), till = At(NowRule.Begins(n.MomentumAt, i + 1)); bool up = v >= 0;
            t.Add(new Bx { X = from + 2, Y = up ? mid - tall : mid + 1, W = Math.Max(2, till - from - 4), H = tall, Fill = Mark(n, up), Round = 3 });
        }
        t.Add(new Bx { X = pad, Y = mid, W = gw, H = 1, Fill = Line, FillA = 0.45f });
        if (race) Race(t, r, At, y2, raceH, pad + gw, to);
        // goals: a line through both, the ball and the scorer over it
        for (int i = 0; i < goals.Count; i++)
        {
            t.Add(new Bx { X = At(goals[i].Minute), Y = top - 6, W = 1.5f, H = h - 2 - axis - top + 6, Fill = Mark(n, goals[i].Home), FillA = 0.75f }); t.Add(new Bx { X = balls[i] - 7.5f, Y = top - 20, W = 15, H = 15, Sig = "ball", Draw = p => MatchNowPlan.Ball(p, 7.5f, 7.5f, 7.2f) });
            if (names[i].Line >= 0) T(t, names[i].X, top - 22 - 18 * names[i].Line, Wide(said[i], 13, true) + 3, said[i], 13, White, true);
        }
        if (race) { var label = t.Add(new Bx { X = pad + 1, Y = top + barH + 9, W = Wide(sum, 13.5f, true) + 10, H = 23, Fill = Tile }); T(label, 0, 2, label.W, sum, 13.5f, Head, true); }
    }

    // Where balls and names stand between two ends: no ball on another or on a name, no name on a name. Line 0 is beside the ball, each other one higher;
    // -1: there is no room for it in three lines more
    internal static (List<float> Balls, List<(float X, int Line)> Names) Beside(List<float> at, List<float> wide, float from, float to)
    {
        var x = at.ToList(); for (int i = 1; i < x.Count; i++) x[i] = Math.Max(x[i], x[i - 1] + 17); for (int i = x.Count - 1; i >= 0; i--) x[i] = Math.Min(x[i], i == x.Count - 1 ? to : x[i + 1] - 17);
        var taken = new List<(float From, float To, int Line)>(); foreach (float b in x) taken.Add((b - 9, b + 9, 0)); var names = new List<(float, int)>();
        for (int i = 0; i < x.Count; i++)
        {
            float w = wide[i]; (float X, int Line) hit = (0, -1);
            for (int line = 0; line < 4 && hit.Line < 0; line++)
                foreach (float a in line == 0 ? new[] { x[i] + 12, x[i] - 12 - w } : new[] { x[i] - w / 2, x[i] - 8, Math.Min(x[i] + 8, to) - w })
                    if (a >= from && a + w <= to && !taken.Exists(q => q.Line == line && a < q.To && a + w > q.From)) { hit = (a, line); break; }
            if (hit.Line >= 0) taken.Add((hit.X - (hit.Line == 0 ? 2 : 6), hit.X + w + (hit.Line == 0 ? 2 : 6), hit.Line)); names.Add(hit);
        }
        return (x, names);
    }

    // Who had the most of it, in words: of the five-minute spells, those nobody had left out
    private static string Told(BreakFacts r)
    {
        var n = r.Now; int home = n.Momentum.Count(v => v > 0.05f), away = n.Momentum.Count(v => v < -0.05f); if (home + away == 0) return "";
        if (home == away) return "Shared equally"; return $"{(home > away ? n.Home : n.Away).Short} on top in {Math.Max(home, away)} of {n.Momentum.Count} spells";
    }

    private static void Race(Bx t, BreakFacts r, Func<float, float> at, float y, float h, float end, int to)
    {
        var l = r.Chances; var n = r.Now; double most = Math.Max(0.5, l.Max(q => Math.Max(q.Home, q.Away)) * 1.08); float Y(double v) => h - (float)(v / most) * h; float x0 = at(0), w = end - x0;
        var b = t.Add(new Bx { X = x0, Y = y, W = w, H = h, Sig = string.Join(";", l) }); float last = Math.Max(l[^1].Minute, Math.Min(n.Minute, to));
        float[] Steps(Func<(float Minute, double Home, double Away), double> v) { var o = new List<float> { 0, h }; double was = 0; foreach (var q in l) { float x = at(q.Minute) - x0; o.Add(x); o.Add(Y(was)); was = v(q); o.Add(x); o.Add(Y(was)); } o.Add(at(last) - x0); o.Add(Y(was)); return o.ToArray(); }
        var home = Steps(q => q.Home); var away = Steps(q => q.Away); uint hc = Mark(n, true), ac = Mark(n, false); double hv = l[^1].Home, av = l[^1].Away;
        b.Draw = p =>
        {
            for (int i = 0; i <= 2; i++) p.Line(0, h * i / 2, w, h * i / 2, 0x8FA3BA, 0.12f, 1);
            // the one who had more is filled to the ground, a strip a step: an area can't be drawn hollow
            var big = hv >= av ? home : away; for (int i = 0; i + 3 < big.Length; i += 2) if (big[i + 2] > big[i]) p.Rect(big[i], big[i + 1], big[i + 2] - big[i], h - big[i + 1], hv >= av ? hc : ac, 0.13f);
            p.Path(home, hc, 1, 2.5f); p.Path(away, ac, 1, 2.5f);
        };
        // what they come to, beside the ends
        float hy = Y(hv), ay = Y(av); if (Math.Abs(hy - ay) < 30) { float m = (hy + ay) / 2; if (hy <= ay) { hy = m - 15; ay = m + 15; } else { hy = m + 15; ay = m - 15; } }
        float lift = Math.Max(0, 14 - Math.Min(hy, ay)); hy += lift; ay += lift; float drop = Math.Max(0, Math.Max(hy, ay) + 12 - h); hy -= drop; ay -= drop;
        HomePlan.Big(t, end + 12, y + hy - 16, 66, hv.ToString("0.00", Inv), 23, hc); HomePlan.Big(t, end + 12, y + ay - 16, 66, av.ToString("0.00", Inv), 23, ac);
    }

    // ---- figures ----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Sums(Bx page, NowFacts n, float x, float y, float w, float h) { var f = new StageFacts { Now = n }; Figures(page, f, x, y, w, h, 9); }

    // The best of both sides: picture, mark, and what he did against the others as a pizza
    private static void Star(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var n = r.Now; var m = r.Best; var t = TileAt(page, "star", x, y, w, h, !r.Over ? "Best so far" : r.Star == m && m != null ? "Player of the match" : "Best rating"); float iw = w - 2; if (m == null) { T(t, 16, h / 2, iw - 32, "No marks yet", 14, Soft, false, 0); return; }
        var all = On(n).Concat(n.Home.Rest).Concat(n.Away.Rest).Where(q => q.Rating > 0).ToList(); const float bh = 112, d = 88; var side = r.Stage.Side(m.Home); var b = t.Add(new Bx { Y = HeadH, W = iw, H = bh, Fill = Tint(side.One, 0.26) });
        double mark = r.Star == m && r.StarMark > 0 ? r.StarMark : m.Rating; string said = mark.ToString("0.0", Inv); float mw = HomePlan.Slim(said, 50) + 8, tw = iw - 118 - mw - 20; HomePlan.Ringed(b, 16, (bh - d) / 2, d, m.P, Mark(n, m.Home), 3);
        MatchDayPlan.Who(b, 118, 41, tw, m.P, 0, 16); string did = Did(m); ReportPlan.Fit(b, 118, 57, tw, ShapeRule.Within(did == "" ? side.Team.Name : did, tw, 11.5f), 14, Soft); HomePlan.Big(b, iw - 16 - mw, 21, mw, said, 50, RatingInk(mark), 1); b.Add(new Bx { W = iw, H = bh, Do = "man:" + m.Id, Lit = true });
        // eight slices at most: this tile is smaller than the card's
        var l = MatchNowCard.Lines(m).Where(q => q.At is not (NowRule.Foul or NowRule.Km) && !double.IsNaN(m.V[q.At])).Take(8).Select(q => (q.Name, Told(m, q), Pct(all, m, q.At, q.Less))).ToList(); if (l.Count % 2 == 1) l.RemoveAt(l.Count - 1); if (l.Count < 4) return;
        float top = HeadH + bh, room = h - 2 - top, wheel = Math.Min(room - 92, 170); Slices(t, l, iw / 2, top + room / 2 + 2, wheel, iw, top + 22, h - 24, false);
    }

    // Why he is the best: only what speaks for him, the two that count most
    internal static string Did(NowMan m)
    {
        string N(double v, string one, string many) => v == 1 ? one : $"{v:0} {many}"; var l = new List<string>();
        if (m.Goals > 0) l.Add(N(m.Goals, "goal", "goals")); if (m.Assists > 0) l.Add(N(m.Assists, "assist", "assists"));
        foreach (var (at, least, one, many) in new[] { (NowRule.Saves, 2, "save", "saves"), (NowRule.Key, 2, "key pass", "key passes"), (NowRule.Tackle, 3, "tackle won", "tackles won"), (NowRule.Cut, 3, "interception", "interceptions"), (NowRule.Past, 3, "dribble", "dribbles") }) if (m.V[at] >= least) l.Add(N(m.V[at], one, many));
        string s = string.Join(", ", l.Take(2)); return s == "" ? "" : char.ToUpperInvariant(s[0]) + s[1..];
    }

    // ---- everybody's marks --------------------------------------------------------------------------------------------------------------------------------------

    // Both sides in the order they stand, those who came on or went off with the minute: two columns a side
    private static void Marks(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var n = r.Now; bool heat = n.Home.Heat.Pic != null && n.Away.Heat.Pic != null, pass = n.Home.Net?.Men.Count >= 8 && n.Away.Net?.Men.Count >= 8; string view = r.View == "heat" && heat ? "heat" : r.View == "passes" && pass ? "passes" : "ratings"; uint ours = Mark(n, n.OursHome);
        var t = TileAt(page, "marks", x, y, w, h, view == "ratings" ? "Everybody's mark" : view == "heat" ? "Where they played" : "How they passed"); float iw = w - 2, right = iw - 6;
        if (heat || pass) foreach (var (key, name, there) in new[] { ("heat", "Heat maps", heat), ("passes", "Passes", pass), ("ratings", "Ratings", true) }) if (there) right = Tab(t, right, name, view == key, "view:" + key, ours);
        float half = (iw - 1) / 2, ih = h - 2 - HeadH; if (view == "ratings") t.Add(new Bx { X = half, Y = HeadH, W = 1, H = ih, Fill = Line, FillA = 0.18f });
        var names = new List<(Bx In, float Mid, float W, NowMan M, bool Off)>();
        foreach (bool home in new[] { true, false })
        {
            var s = n.Of(home); float hx = home ? 0 : half + 1;
            if (view != "ratings")
            {
                float fh = ih - 20, fw = Math.Min(half - 110, R(fh / 0.64f)), fx = hx + (home ? half - fw - 8 : 8), sx = home ? 14 : fx + fw + 12, sw = half - fw - 28;
                if (view == "heat") MatchNowPlan.Field(t, fx, HeadH + 10, fw, fh, s.Heat.Pic); else MatchNowPlan.Net(t, fx, HeadH + 10, fw, fh, n, home, null, 9);
                if (view == "heat" && s.Heat.Thirds is { } q) for (int i = 0; i < 3; i++) { float ty = HeadH + 14 + i * (fh / 3); HomePlan.Big(t, sx, ty + 4, sw, q[2 - i] + "%", 25, q[2 - i] == q.Max() ? White : Soft, 0); T(t, sx, ty + 40, sw, new[] { "Final third", "Middle", "Own third" }[i], 13, Soft, false, 0); }
                continue;
            }
            var men = s.Men.Select(m => (M: m, Off: false)).Concat(s.Rest.Where(m => m.Rating > 0).Select(m => (M: m, Off: true))).ToList(); int rows = Math.Max(7, (men.Count + 1) / 2); float rh = (ih - 8) / rows, cw = (half - 12) / 2;
            for (int i = 0; i < men.Count; i++)
            {
                var (m, off) = men[i]; var b = t.Add(new Bx { X = hx + 6 + i / rows * cw, Y = HeadH + 4 + i % rows * rh, W = cw, H = rh, Round = 5, Do = "man:" + m.Id, Lit = true, FillA = 1 }); if (i % rows > 0) Hair(b, 8, 0, cw - 16, 0.08f); float mid = rh / 2;
                b.Add(new Bx { X = 6, Y = mid - 13, W = 26, H = 26, Face = m.P }); float mw = Wide("10.0", 15, true) + 2, end = cw - 7 - mw; T(b, end, mid - 10.5f, mw, m.Rating > 0 ? m.Rating.ToString("0.0", Inv) : "-", 15, RatingInk(m.Rating), true, 1);
                end -= 4; int came = m.On; if (off) m.On = -1; var signs = MatchNowPlan.Marks(m); m.On = came; if (off && m.Off > 0) { string z = m.Off + "'"; signs.Add(new Bx { W = Wide(z, 13, true) + 2, H = 20, Text = z, Size = 13, Ink = Loss, Bold = true }); } foreach (var k in signs) { end -= k.W; k.X = end; k.Y = mid - k.H / 2; if (k.Text?.EndsWith("'") == true) { k.Narrow = true; k.Size = 15; float nw = HomePlan.Slim(k.Text, 15); k.X += k.W - nw; end += k.W - nw; k.W = nw; k.H = 21; k.Y = mid - 10.5f; } b.Add(k); end -= 4; }
                b.Add(new Bx { X = 36, Y = mid - 11, W = FaceIcon, H = 22, Icon = m.P }); names.Add((b, mid, end - 40 - FaceIcon, m, off));
            }
        }
        // whole: where one is too long for his place, all of them stand in the narrow letters
        bool slim = names.Any(q => Wide(q.M.Says, 12.5f, true) > q.W);
        foreach (var (b, mid, room, m, off) in names)
        {
            if (!slim) { ReportPlan.Fit(b, 39 + FaceIcon, mid - 10, room, m.Says, 14, off ? Soft : White, true); continue; }
            float z = 17; string who = m.Says; while (z > 12 && HomePlan.Slim(who, z) > room) z -= 0.5f; if (HomePlan.Slim(who, z) > room) { who = Brief(who); while (z > 9 && HomePlan.Slim(who, z) > room) z -= 0.5f; }
            HomePlan.Big(b, 39 + FaceIcon, mid - z * 0.7f, room, who, z, off ? Soft : White);
        }
    }

    // ---- what the break is for ---------------------------------------------------------------------------------------------------------------------------------

    private static void Changes(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        string title = r.Early ? "For the second half" : "For extra time"; var t = TileAt(page, "changes", x, y, w, h, title); float iw = w - 2; HomePlan.Aside(t, w, title, "Worth a change");
        if (r.Changes.Count == 0) { T(t, 16, HeadH + 20, iw - 32, "Nobody is hurt, booked or tired", 14, Soft); return; }
        float rh = Math.Min(82, (h - 2 - HeadH) / Math.Min(3, r.Changes.Count)), bw = 64, half = (iw - bw - 28 - 24) / 2;
        for (int i = 0; i < r.Changes.Count && i < 3; i++)
        {
            var (off, on, why, offer, state) = r.Changes[i]; var b = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh }); if (i > 0) Hair(b, 0, 0, iw, 0.09f); float mid = rh / 2;
            foreach (var (m, words, at, rim) in new[] { (off, why, 12f, 0xF0686Bu), (on, offer, 12 + half + 24, 0x2FBF71u) }) { HomePlan.Ringed(b, at, mid - 20, 40, m.P, rim, 2); Name(b, at + 46, mid - 20, half - 48, m, 14); ReportPlan.Fit(b, at + 46, mid + 0.5f, half - 48, ShapeRule.Within(words, half - 48, 11.5f), 12.5f, Soft); }
            b.Add(new Bx { X = 12 + half + 3, Y = mid - 6, W = 16, H = 12, Sig = ">", Draw = z => { z.Line(0, 6, 14, 6, Soft, 1, 1.6f); z.Path(new[] { 9f, 1.5f, 14f, 6f, 9f, 10.5f }, Soft, 1, 1.6f); } });
            if (state != "") T(b, iw - bw - 12, mid - 9, bw, state, 14, state == "Set" ? 0x2FBF71 : Amber, true, 0); else if (r.CanSwap) MatchDayPlan.Press(b, iw - bw - 12, mid - 16, bw, 32, "Swap", $"swap:{off.No}:{on.No}", true);
        }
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

    private static void Others(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        const string title = "The other matches"; var t = TileAt(page, "others", x, y, w, h, title); float iw = w - 2, room = h - 2 - HeadH - 8; HomePlan.Aside(t, w, title, r.Stage.League.Name); var l = r.Others.Take(8).ToList(); float rh = Math.Min(34, room / Math.Max(1, l.Count)), mw = 52, nw = (iw - mw) / 2 - 16 - 28 - 8;
        for (int i = 0; i < l.Count; i++)
        {
            var (a, c, s) = l[i]; var b = t.Add(new Bx { Y = HeadH + 4 + i * rh, W = iw, H = rh }); if (i > 0) Hair(b, 16, 0, iw - 32, 0.08f); float mid = rh / 2, bx = (iw - mw) / 2; var goals = s.Split('-', '–').Select(q => int.TryParse(q.Trim(), out int g) ? g : 0).ToArray(); int won = goals.Length == 2 ? goals[0].CompareTo(goals[1]) : 0;
            var p = b.Add(new Bx { X = bx, Y = mid - 12, W = mw, H = 24, Fill = Dark, Round = 5 }); T(p, 0, 1.5f, mw, s, 14.5f, White, true, 0);
            CompSitePlan.Badge(b, bx - 32, mid, 22, a); CompSitePlan.Badge(b, bx + mw + 10, mid, 22, c);
            foreach (var (team, at, side, up) in new[] { (a, 16f, (sbyte)1, won > 0), (c, bx + mw + 40, (sbyte)-1, won < 0) }) { var (name, z) = CompSitePlan.NameFor(team, nw, 13.5f, up); T(b, at, mid - z * 0.7f, nw, name, z, up ? White : Soft, up, side, team); }
        }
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
