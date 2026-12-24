using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Nathan 24 Dec 2026 18:44, on 0.23.0 ("Graphs ... should be smoothly expandable when selected", "The mid-highlight popups are really poor", "the whole tactic screen is a bit hard to
// read. and I think needs clearer separation"), and 19:25 on the drawings: "Build all as drawn" (Fm Skin/screens/matchday-overhaul/v8). A side's pitch opened large, the rail beside a
// highlight that never moves, and Tactics in three blocks
internal static partial class MatchGrid
{
    // ---- one of a side's pitches, opened: exactly over that side's columns, as a player's page lies ----------------------------------------------------------------
    internal static readonly (string Key, string Name)[] Views = { ("shape", "Formation"), ("net", "Passes"), ("shots", "Shots"), ("heat", "Heat map") };
    internal static Bx Opened(StageFacts f, bool home, string on, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var s = f.Now.Of(home); string side = home ? "h:" : "a:"; var t = Panel(page, "opened", 0, 0, w, h); t.FillA = 1; t.Do = "side"; float iw = w - 2, ih = h - 2; float x = iw - 40; var tabs = Views.Select(v => Wide(v.Name, 13.5f) + 20).ToArray(); float room = x - tabs.Sum() - 78;
        Block(t, f, home, 58, 40, 31); var (name, z) = HomePlan.Name(s.Team, room, 20); HomePlan.Big(t, 70, 20 - z * 0.7f, room, name, z); Hr(t, 0, 40, iw);
        for (int i = Views.Length - 1; i >= 0; i--) { var (k, n) = Views[i]; float tw = tabs[i]; x -= tw; bool lit = k == on; var b = t.Add(new Bx { X = x, W = tw, H = 40, Do = "wide:" + side + k, Lit = true, Fill = lit ? Field : Back, FillA = lit ? 0.5f : 0 }); if (lit) b.Add(new Bx { Y = 38, W = tw, H = 2, Fill = 0x7FA9D6 }); T(b, 0, 10.5f, tw, n, 13.5f, lit ? White : Soft, false, 0); }
        var c = t.Add(new Bx { X = iw - 33, Y = 7, W = 25, H = 25, Fill = 0x1F2B39, Edge = 0x42556B, Round = 4, Do = "wide:" + side, Lit = true }); c.Add(new Bx { X = 7, Y = 7, W = 10, H = 10, Sig = "x", Draw = p => { p.Line(0, 0, 9, 9, Ink, 1, 1.6f); p.Line(0, 9, 9, 0, Ink, 1, 1.6f); } });
        float gw = iw - 24, gh = R(Math.Min(gw / 1.6f, ih - 52 - HeadH - 6 - 6 * 26)); var g = Lawn(t, 12, 52, gw, gh); float y = 52 + gh + 4, half = iw / 2; int show = Math.Clamp((int)((ih - y - HeadH - 6) / 34), 5, 8); float rh = Math.Min(38, (ih - y - HeadH - 6) / show); var men = s.Men;
        string More(NowMan m, int at, char how) => NowRule.Write(m.V[at], how); List<NowMan> By(int at) => men.Where(m => m.V[at] > 0).OrderByDescending(m => m.V[at]).ThenByDescending(m => m.Rating).Take(show).ToList();
        void Rows(bool right, string title, List<NowMan> l, Func<NowMan, string> said, string none) { float bx = right ? half : 0; Titled(t, bx, y, half, title); if (l.Count == 0) { T(t, bx + 12, y + HeadH + 6, half - 24, none, Body, Grey); return; } for (int i = 0; i < l.Count; i++) { var m = l[i]; string v = said(m); float vw = Room(v, 13.5f); var r = Line(bx, i, "man:" + m.Id); Portrait(r, 0, rh / 2, FaceD, m.P, s.One); Called(r, 32, rh / 2, half - 24 - 32 - vw - 8, m.Says, 13.5f); T(r, half - 24 - vw, rh / 2 - 9.5f, vw, v, 13.5f, White, false, 1).Live = (right ? "r" : "l") + i; } }
        Bx Line(float bx, int i, string act) { var r = t.Add(new Bx { X = bx + 12, Y = y + HeadH + 2 + i * rh, W = half - 24, H = rh, Do = act, Lit = act != null }); if (i > 0) Hr(r, 0, 0, half - 24); return r; }
        switch (on)
        {
            case "shape":
                Lined(g, s, gw, gh, 40, 14.5f, 104); Rows(false, "Highest rated", men.Where(m => m.Rating > 0).OrderByDescending(m => m.Rating).Take(show).ToList(), m => Mark(m.Rating), "The first marks come after a few minutes"); Rows(true, "Most ground covered", By(NowRule.Km), m => More(m, NowRule.Km, 'k') + " km", "Comes after a few minutes"); break;
            case "net":
            {
                Rows(true, "Most on the ball", By(NowRule.PassOf), m => $"{m.V[NowRule.Pass]:0} of {m.V[NowRule.PassOf]:0} passes", "Comes after a few minutes"); Titled(t, 0, y, half, "Found each other most"); var net = s.Net;
                if (net == null || net.Men.Count == 0) { Later(g, gw, gh, "Comes after a few minutes"); T(t, 12, y + HeadH + 6, half - 24, "Comes after a few minutes", Body, Grey); break; }
                NowMan Man(int i) => men.Find(q => q.No == net.Men[i].No) ?? s.Rest.Find(q => q.No == net.Men[i].No); int n = net.Men.Count; const float d = 40; var px = net.Men.Select(q => Math.Clamp(q.X * gw, 52, gw - 52)).ToArray(); var py = net.Men.Select(q => Math.Clamp(q.Y * gh, 24, gh - 40)).ToArray(); MatchNowPlan.Apart(px, py, Enumerable.Repeat(34f, n).ToArray(), gw, gh); for (int i = 0; i < n; i++) { px[i] = Math.Clamp(px[i], 52, gw - 52); py[i] = Math.Clamp(py[i], 24, gh - 40); }
                // only the ones that say something, thin to thick by their place among them, however long the match has gone on
                uint ink = Tint(f.Now, home); var links = net.Links.Where(l => l.A < n && l.B < n && Man(l.A) != null && Man(l.B) != null).OrderByDescending(l => l.Level).Take(14).ToList(); int hi = links.Count == 0 ? 1 : links.Max(l => l.Level), lo = links.Count == 0 ? 0 : links.Min(l => l.Level); float Much(LastMatchPlan.Link l) => hi == lo ? 1 : (l.Level - lo) / (float)(hi - lo);
                g.Add(new Bx { W = gw, H = gh, Sig = string.Join(";", links.Select(l => $"{l.A}-{l.B}-{l.Level}")) + string.Join(";", px.Concat(py).Select(v => v.ToString("0", Inv))) + ink, Draw = p => { foreach (var l in links) p.Line(px[l.A], py[l.A], px[l.B], py[l.B], ink, 0.35f + 0.6f * Much(l), 1.5f + 5f * Much(l)); } });
                for (int i = 0; i < n; i++) { if (Man(i) is not { } man) continue; var q = g.Add(new Bx { X = R(px[i] - d / 2), Y = R(py[i] - d / 2), W = d, H = d, Do = "man:" + man.Id, Lit = true, Round = d / 2 }); Portrait(q, 0, d / 2, d, man.P, s.One); string nm = man.Says; float nz = 14.5f; if (HomePlan.Slim(nm, 12.5f) > 90) nm = MatchStage.Brief(nm); while (nz > 9 && HomePlan.Slim(nm, nz) * 1.03f > 92) nz -= 0.5f; float nw = Math.Min(104, HomePlan.Slim(nm, nz) * 1.03f + 12); var b = g.Add(new Bx { X = px[i] - nw / 2, Y = R(py[i] + d / 2 - 3), W = nw, H = 19, Fill = 0x0B1118, FillA = 0.85f, Round = 3 }); b.Add(new Bx { W = nw, H = 19, Text = nm, Size = nz, Ink = White, Bold = true, Narrow = true, Align = 0 }); }
                // FM says how often two found each other by the width of its line, not as a number: so does this
                int k = 0; foreach (var l in links.Take(show)) { var r = Line(0, k++, null); Portrait(r, 0, rh / 2, FaceD, Man(l.A).P, s.One); Portrait(r, 18, rh / 2, FaceD, Man(l.B).P, s.One); float bw = 54; Called(r, 48, rh / 2, half - 24 - 48 - bw - 10, $"{Man(l.A).Says} and {Man(l.B).Says}", 13.5f); r.Add(new Bx { X = half - 24 - bw, Y = rh / 2 - 2, W = bw, H = 4, Fill = 0x2B3846, Round = 2 }); r.Add(new Bx { X = half - 24 - bw, Y = rh / 2 - 2, W = bw * (0.3f + 0.7f * Much(l)), H = 4, Fill = ink, Round = 2 }); } break;
            }
            case "shots":
                var zones = NowRule.Zones(s.Shots); if (zones.Sum(q => q.N) == 0) Later(g, gw, gh, "None yet"); else Boxed(g, f, home, zones, gw, gh, 1.35f); Rows(false, "Shots", By(NowRule.Shot), m => m.V[NowRule.OnGoal] > 0 ? $"{m.V[NowRule.Shot]:0}, {m.V[NowRule.OnGoal]:0} on target" : $"{m.V[NowRule.Shot]:0}", "None yet"); Rows(true, "Expected goals", By(NowRule.Xg), m => More(m, NowRule.Xg, 'g'), "None yet"); break;
            default:
                Warm(g, f, home, gw, gh); Titled(t, 0, y, half, "Where they had the ball"); int j = 0; if (s.Heat.Thirds is { } thirds) foreach (string what in new[] { "Own third", "Middle third", "Final third" }) { var r = Line(0, j, null); T(r, 0, rh / 2 - 9.5f, 90, what, 13.5f, Ink); float bw = half - 24 - 96 - 48; r.Add(new Bx { X = 96, Y = rh / 2 - 2, W = bw, H = 4, Fill = 0x2B3846, Round = 2 }); r.Add(new Bx { X = 96, Y = rh / 2 - 2, W = bw * Math.Clamp((float)thirds[j] / 100, 0, 1), H = 4, Fill = Tint(f.Now, home), Round = 2 }); T(r, half - 24 - 44, rh / 2 - 9.5f, 44, thirds[j] + "%", 13.5f, White, false, 1); j++; } else T(t, 12, y + HeadH + 6, half - 24, "Comes after a few minutes", Body, Grey);
                Rows(true, "Most sprints", By(NowRule.Sprint), m => More(m, NowRule.Sprint, 'n'), "Comes after a few minutes"); break;
        }
        return page;
    }
    private static void Titled(Bx t, float x, float y, float w, string s) { var b = t.Add(new Bx { X = x, Y = y, W = w, H = HeadH }); Head(b, 0, w, s); }

    // ---- beside a highlight: a rail at each edge, always there, always in the same place; the panel opens next to it and is as high as what it says ----------------------
    internal const float RailW = 78, RailB = 54, RailGap = 6;
    internal static float RailH(bool left) => (left ? LeftTabs : RightTabs).Length * RailB + 2;
    internal static Bx Rail(StageFacts f, bool left, string on)
    {
        var l = left ? new[] { ("shape", "Shape"), ("set", "Instructions"), ("them", "") } : new[] { ("match", "Match"), ("us", ""), ("maps", "Maps"), ("table", "Table"), ("scores", "Scores") }; var t = new Bx { Key = left ? "lrail" : "rrail", W = RailW, H = l.Length * RailB + 2, Fill = Back, FillA = 0.90f, Edge = Edging, EdgeA = 0.24f, Round = 6 };
        for (int i = 0; i < l.Length; i++)
        {
            var (k, n) = l[i]; bool lit = k == on; var b = t.Add(new Bx { Y = i * RailB, W = RailW - 2, H = RailB, Do = "tab:" + k, Lit = true, Fill = lit ? Field : Back, FillA = lit ? 0.7f : 0, Round = 5 }); if (lit) b.Add(new Bx { X = left ? 0 : RailW - 5, Y = 8, W = 3, H = RailB - 16, Fill = 0x9CC3EE, Round = 1.5f }); if (i > 0 && !lit) Hr(b, 10, 0, RailW - 22);
            float cx = (RailW - 2) / 2; if (k is "them" or "us") { var team = f.Now.Of((k == "us") == f.Now.OursHome).Team; b.Add(new Bx { X = cx - 12, Y = 6, W = 24, H = 24, Badge = team }); n = team.Brief != "" && Wide(team.Name, 11.5f) > RailW - 8 ? team.Brief : f.Now.Of((k == "us") == f.Now.OursHome).Short; } else { uint c = lit ? White : 0xC2CCD8; b.Add(new Bx { X = cx - 12, Y = 6, W = 24, H = 24, Sig = k, Draw = p => RailSign(p, k, c) }); }
            T(b, 0, 31.5f, RailW - 2, n, 11.5f, lit ? White : Soft, false, 0);
        }
        return t;
    }
    private static void RailSign(IPen p, string k, uint c)
    {
        void Box(float x, float y, float w, float h) => p.Path(new[] { x, y, x + w, y, x + w, y + h, x, y + h, x, y }, c, 1, 1.6f);
        switch (k)
        {
            case "shape": Box(4, 1.5f, 16, 21); p.Disc(12, 6.5f, 1.9f, c, 1); p.Disc(8, 12, 1.9f, c, 1); p.Disc(16, 12, 1.9f, c, 1); p.Disc(12, 17.5f, 1.9f, c, 1); break;
            case "set": foreach (var (y, x) in new[] { (5f, 15f), (12f, 8f), (19f, 17f) }) { p.Line(2, y, 22, y, c, 1, 1.6f); p.Disc(x, y, 3f, c, 1); } break;
            case "match": p.Rect(3, 12, 4, 10, c, 1); p.Rect(10, 5, 4, 17, c, 1); p.Rect(17, 9, 4, 13, c, 1); break;
            case "maps": Box(1.5f, 4, 21, 16); p.Disc(9, 12, 4.2f, c, 0.45f); p.Disc(9, 12, 2f, c, 1); p.Disc(17, 9, 1.6f, c, 0.8f); break;
            case "table": foreach (float y in new[] { 4f, 10f, 16f }) { p.Rect(2, y, 4, 4, c, 1); p.Rect(9, y, 13, 4, c, 0.75f); } break;
            default: Box(1.5f, 5, 9, 14); Box(13.5f, 5, 9, 14); p.Line(6, 9, 6, 15, c, 1, 1.8f); p.Line(18, 9, 18, 15, c, 1, 1.8f); break;
        }
    }
    // ---- Tactics: three blocks with room between them. The bench stands at the pitch, then what you ask of them, then how it goes -------------------------------------------
    internal const float BenchW = 270, OrdersW = 660, Aisle = 20, WorthH = 126; private const float OrderTop = 44, GroupH = 24, GroupPad = 4, GroupGap = 6;
    internal static bool Blocks(float w) => w >= 1560;
    private static int Many(bool ball, bool groups) => groups ? SetRule.All.Where(q => q.In == ball).Select(q => q.Group).Distinct().Count() : SetRule.All.Count(q => q.In == ball);
    private static float OrderRow(float h) => Math.Clamp((h - 2 - OrderTop - Many(true, true) * (GroupH + GroupPad + GroupGap)) / Many(true, false), 19, 26);
    private static (float X, float Y, float W, float H)? BlocksAt(string key, float w, float h)
    {
        float a = BenchW + Aisle, o = a + OrdersW + Aisle, ow = w - o, half = OrdersW / 2, out_ = R(OrderTop + Many(false, true) * (GroupH + GroupPad + GroupGap) + Many(false, false) * OrderRow(h)), workH = HeadH + 3 * 23 + 8, th = R(Math.Min(338, h * 0.506f)), y = th + Gap, ph = h - y, pw = (ow - 2 * Gap) / 3, up = R((ph - Gap) / 2);
        return key switch
        {
            "seats" => (0, 0, BenchW, h - WorthH - Gap), "worth" => (0, h - WorthH, BenchW, WorthH), "orders" => (a, 0, OrdersW, h), "in" => (a, 0, half, h), "out" => (a + half, 0, half, out_), "dugout" => (a + half, out_, half, h - out_ - workH), "work" => (a + half, h - workH, half, workH),
            "own" => (o, 0, ow, th), "stats" => (o, y, pw, ph), "mom" => (o + pw + Gap, y, pw, up), "events" => (o + pw + Gap, y + up + Gap, pw, ph - up - Gap), "net" => (o + 2 * (pw + Gap), y, pw, up), "heat" => (o + 2 * (pw + Gap), y + up + Gap, pw, ph - up - Gap), "menu" => (0, 0, w, h), _ => null
        };
    }
    // One side of the game: each group on a ground of its own under its name
    private static void Orders(Bx page, StageFacts f, bool ball, float x, float y, float w, float h, float all)
    {
        var t = page.Add(new Bx { Key = ball ? "in" : "out", X = x, Y = y, W = w, H = h }); t.Add(new Bx { X = 8, Y = 8, W = w - 16, H = 28, Fill = ball ? InFill : OutFill, Round = 4 }); T(t, 14, 12.6f, 143, ball ? "In Possession" : "Out of Possession", 13.5f, White, true); Leaning(t, f, ball, w - 14, 22); Grouped(t, f, ball, OrderTop, w, OrderRow(all));
    }
    // Towards their goal or towards ours, in a colour and in a mark: one point for a little, two for much
    internal const uint Attack = 0xF08A6C, Defend = 0x6FB4F2;
    private static uint Told(string said, int way, bool fresh) => said == "" ? Nought : way > 0 ? Attack : way < 0 ? Defend : fresh ? White : SetRule.Plain(said) ? Grey : Ink;
    internal static void Lean(Bx b, float x, float mid, int way, uint? ink = null)
    {
        int n = Math.Abs(way); bool up = way > 0; uint c = ink ?? (up ? Attack : Defend); float h = n == 2 ? 13 : 7;
        b.Add(new Bx { X = x, Y = R(mid - h / 2), W = 10, H = h, Sig = "lean" + way + c, Draw = p => { for (int i = 0; i < n; i++) { float o = i * 6; if (up) p.Area(new[] { 0.5f, o + 6, 5, o + 0.5f, 9.5f, o + 6 }, c, 1); else p.Area(new[] { 0.5f, o + 1, 9.5f, o + 1, 5, o + 6.5f }, c, 1); } } });
    }
    // How many of them lean which way, which says too what the marks mean
    private static void Leaning(Bx t, StageFacts f, bool ball, float right, float mid)
    {
        if (f.Set.Count != SetRule.All.Length) return; int up = 0, down = 0;
        for (int i = 0; i < f.Set.Count; i++) if (SetRule.All[i].In == ball) { int way = SetRule.Intent(i, SetRule.Said(i, f.Set[i])); if (way > 0) up++; else if (way < 0) down++; }
        float x = right; foreach (var (n, what, way) in new[] { (down, "defend", -1), (up, "attack", 1) }) { string s = $"{n} {what}"; float sw = Room(s, 11.5f); x -= sw; T(t, x, mid - 8.6f, sw, s, 11.5f, White).Live = (ball ? "in" : "out") + way; x -= 13; Lean(t, x, mid, way, White); x -= 7; }
    }
    private static float OrderW(float w) => w > 380 ? 196 : 148;
    internal static void Grouped(Bx t, StageFacts f, bool ball, float y, float w, float rh)
    {
        float at = y; bool any = f.Set.Count == SetRule.All.Length; string group = ""; Bx b = null; int n = 0;
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var a = SetRule.All[i]; if (a.In != ball) continue;
            if (a.Group != group) { group = a.Group; float gh = GroupH + SetRule.All.Count(q => q.In == ball && q.Group == group) * rh + GroupPad; b = t.Add(new Bx { X = 8, Y = at, W = w - 16, H = gh, Fill = 0x1A2532, FillA = 0.75f, Round = 4 }); T(b, 10, 3, w - 40, group, 14, Title, true); at += gh + GroupGap; n = 0; }
            var l = any ? f.Set[i] : null; string said = l == null ? "" : SetRule.Said(i, l); var (fx, _, fw, fh) = Order(i, y, w, rh); float mid = GroupH + n++ * rh + rh / 2; bool can = l is { Can: true }, fresh = l is { New: true }; ReportPlan.Fit(b, 10, mid - 9.2f, (fx - 8 - 14) * 0.97f, a.Name, 12.5f, Ink);
            var v = b.Add(new Bx { X = fx - 8, Y = R(mid - fh / 2), W = fw, H = fh, Fill = fresh ? Field : 0x223041, Edge = fresh ? 0x9CC3EEu : 0x3B4E63, Round = 4, Do = can ? "ins:" + i : null, Lit = can }); int way = SetRule.Intent(i, said); if (way != 0) Lean(v, 7, fh / 2 - 1, way); float vx = way != 0 ? 21 : 8; var word = ReportPlan.Fit(v, vx, fh / 2 - 9.9f, (fw - vx - 21) * (said.Contains('-') ? 0.88f : 0.95f), said == "" ? "-" : said, 12.5f, Told(said, way, fresh)); word.W = fw - vx - 20; word.Live = "ins" + i; Chevron(v, fw - 19, fh / 2 - 4, can ? Ink : Nought);
        }
    }
    // Where the field of an instruction stands in its column: FM's list is opened under it
    internal static (float X, float Y, float W, float H) Order(int i, float y, float w, float rh)
    {
        float at = y, fw = OrderW(w), fh = Math.Min(22, rh - 2); string group = ""; int n = 0; for (int k = 0; k <= i; k++) { var a = SetRule.All[k]; if (a.In != SetRule.All[i].In) continue; if (a.Group != group) { if (group != "") at += GroupH + n * rh + GroupPad + GroupGap; group = a.Group; n = 0; } n++; }
        return (w - 16 - fw, R(at + GroupH + (n - 1) * rh + (rh - fh) / 2), fw, fh);
    }
    // How high all of a side's groups are, and how high a row of them is where there is that much room
    internal static float GroupsH(bool ball, float rh) => Many(ball, true) * (GroupH + GroupPad + GroupGap) + Many(ball, false) * rh;
    internal static float GroupsRow(bool ball, float room) => Math.Clamp((room - Many(ball, true) * (GroupH + GroupPad + GroupGap)) / Many(ball, false), 19, 26);

    // The bench as a list at the edge of the pitch, so that a drag is a short way: face, name and what he plays, condition and how he feels
    private static List<ShapeMan> Seating(ShapeFacts s) => ShapeRule.Bench(s).OrderBy(m => m.M.Hurt ? 1 : 0).ToList();
    private static float SeatH(int men, float h) => Math.Min(46, (h - 2 - HeadH - 2) / Math.Max(1, men));
    private static void Benched(Bx page, ShapeFacts s, StageFacts f, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "seats", x, y, w, h, "Bench", s.Subs < 0 ? "" : s.Subs == 1 ? "1 change left" : s.Subs + " changes left"); float iw = w - 2; var l = Seating(s); if (l.Count == 0) { Nothing(t, w, h, s.Known ? "No substitutes" : ""); return; } float rh = SeatH(l.Count, h), mid = rh / 2; bool two = rh >= 34; var swaps = ShapeRule.Changes(s); bool choose = picked is { On: true };
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var m = q.M; bool good = swaps.Any(c => c.On == q) || picked == q || choose && !q.Out && ShapeRule.Fits(q, picked), open = f.Grid.Open == "man:" + m.Id; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = choose ? $"swap:{picked.No}:{m.No}" : "man:" + m.Id, Lit = true, Fill = good ? 0x2FBF71u : open ? Field : Back, FillA = good ? 0.26f : open ? 0.55f : 0, Live = "cell" + i }); Hr(r, 10, 0, iw - 20);
            r.Add(new Bx { X = 0, Y = 3, W = 3, H = rh - 6, Fill = Kind(m) }); Portrait(r, 10, mid, Math.Min(34, rh - 6), m.P); string v = m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : "", mood = m.Hurt ? "Injured" : m.Mood, plays = m.Plays != "" ? m.Plays : m.Pos != 0 ? NowRule.Place(m.Pos) : ""; float vw = Room(v, 13), nx = 52; uint mc = m.Hurt ? 0xEE9440u : Mind(m);
            T(r, iw - 10 - vw, two ? mid - 18.5f : mid - 9, vw, v, 13, m.Fit > 0 && m.Fit < 88 ? Condition(m.Fit) : Ink, false, 1).Live = "v" + i;
            if (!two) { Icon(r, nx - 2, mid, m.P); NameOf(r, nx + 17, mid + 0.5f, 87, m, 15); float at = nx + 110; ReportPlan.Fit(r, at, mid - 9, iw - 10 - vw - 8 - at, m.Hurt ? "Injured" : plays, 12, m.Hurt ? 0xEE9440u : Soft); continue; }
            Icon(r, nx - 2, mid - 9, m.P); NameOf(r, nx + 17, mid - 9, iw - nx - 33 - vw, m, 16); float mw = mood == "" ? 0 : Room(mood, 12.5f); if (mood != "") T(r, iw - 10 - mw, mid, mw, mood, 12.5f, mc, false, 1).Live = "mood" + i; float room = iw - nx - 18 - mw, z = 12.5f; string all = plays; while (z > 10.5f && Room(plays, z) > room) z -= 0.5f;
            while (Room(plays, z) > room && plays.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) plays = plays[..cut]; if (Room(plays, z) > room && plays.IndexOf(" (", StringComparison.Ordinal) is > 0 and var side) plays = plays[..side]; if (Room(plays, z) <= room) T(r, nx, mid + 9 - z * 0.7f, room, plays, z, Soft); if (plays != all) { r.TipTitle = m.Says; r.Tip = new() { ("Plays", all) }; }
        }
    }
    private static uint Kind(NowMan m) => m.Pos != 0 ? Tone(m.Pos) : m.Plays is { Length: > 1 } p ? p.StartsWith("GK", StringComparison.Ordinal) ? 0x7B5488u : p.StartsWith("DM", StringComparison.Ordinal) || p.StartsWith("M (", StringComparison.Ordinal) ? 0x4B7F47u : p.StartsWith("D", StringComparison.Ordinal) ? 0x3A6FA8u : p.StartsWith("S", StringComparison.Ordinal) ? 0xA5563Au : 0x8A6A24u : 0x2D3A4A;
    private static void WorthIt(Bx page, ShapeFacts s, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "worth", x, y, w, h, picked != null ? "Change" : "Suggested changes"); float iw = w - 2; void Say(string text, uint c) => t.Add(new Bx { X = 12, Y = HeadH + 2, W = iw - 24, H = h - HeadH - 10, Text = text, Size = 13, Ink = c, Wrap = true });
        if (picked != null) { Say(picked.On ? $"Select who comes on for {picked.M.Says}, in the list above" : $"Select who goes off for {picked.M.Says}, in your team's table", White); return; } var l = ShapeRule.Worth(s, 2);
        if (l.Count == 0) { Say(!s.Known ? "" : s.Subs == 0 ? "No changes left" : s.Men.Find(m => m.On && m.M.Hurt) is { } hurt ? $"{hurt.M.Says} is injured, no substitutes available" : "No suggestions. Drag a bench player onto the pitch to substitute", Soft); return; }
        float ry = HeadH; foreach (var q in l) { foreach (var (m, how, c, o, why) in new[] { (q.On, "On", Good, 0f, ShapeRule.Offer(q.On, q.Off)), (q.Off, "Off", 0xEE7A7Eu, 20f, ShapeRule.Why(q.Off)) }) { T(t, 12, ry + o, 26, how, 12.5f, c); var b = Called(t, 40, ry + o + 9.5f, iw - 40 - 76, m.M.Says, 13.5f, White); if (why != "") { b.TipTitle = m.M.Says; b.Tip = new() { ("", why) }; } } if (q.Waits) T(t, iw - 74, ry + 11, 62, "Waiting", 13, Good, false, 0); else Press(t, iw - 66, ry + 7, "Swap", $"swap:{q.Off.No}:{q.On.No}", true, 28, 54); ry += 45; }
    }
    // The heat map or the shots, in one place
    private static void Maps(Bx page, StageFacts f, string side, float x, float y, float w, float h)
    {
        bool shots = f.Grid.Map == "shots"; Draw(page, f, side + (shots ? "shots" : "heat"), x, y, w, h); var t = page.Kids[^1]; t.Kids.RemoveAll(k => k.Y < HeadH && k.Text != null); float at = 8; foreach (var (k, n) in new[] { ("heat", "Heat map"), ("shots", "Shots") }) { float tw = Wide(n, 13) + 18; bool lit = shots == (k == "shots"); var b = t.Add(new Bx { X = at, Y = 2, W = tw, H = 21, Round = 4, Fill = lit ? Field : 0x1F2B39, Do = "map:" + k, Lit = true }); T(b, 0, 1, tw, n, 13, lit ? White : Soft, false, 0); at += tw + 4; }
    }
}
