using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Drawn for Nathan (24 Dec 2026 18:44), not on the screen yet: a pitch opened large, the panels beside a highlight on a rail that never moves, and Tactics in three blocks
internal static partial class MatchGrid
{
    // ---- one of a side's pitches, opened: exactly over that side's columns, as a player's page lies ----------------------------------------------------------------
    private static readonly (string Key, string Name)[] Wide8 = { ("shape", "Formation"), ("net", "Passes"), ("shots", "Shots"), ("heat", "Heat map") };
    internal static Bx Opened(StageFacts f, bool home, string on, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var s = f.Now.Of(home); var t = Panel(page, "opened", 0, 0, w, h); t.FillA = 0.97f; float iw = w - 2, ih = h - 2; Block(t, f, home, 58, 40, 31); var (name, z) = HomePlan.Name(s.Team, 240, 20); HomePlan.Big(t, 70, 20 - z * 0.7f, 240, name, z); Hr(t, 0, 40, iw);
        float x = iw - 40; foreach (var (k, n) in Wide8.Reverse()) { float tw = Wide(n, 13.5f) + 20; x -= tw; bool lit = k == on; var b = t.Add(new Bx { X = x, W = tw, H = 40, Do = "wide:" + k, Lit = true, Fill = lit ? Field : Back, FillA = lit ? 0.5f : 0 }); if (lit) b.Add(new Bx { Y = 38, W = tw, H = 2, Fill = 0x7FA9D6 }); T(b, 0, 10.5f, tw, n, 13.5f, lit ? White : Soft, false, 0); }
        var c = t.Add(new Bx { X = iw - 33, Y = 7, W = 25, H = 25, Fill = 0x1F2B39, Edge = 0x42556B, Round = 4, Do = "wide:", Lit = true }); c.Add(new Bx { X = 7, Y = 7, W = 10, H = 10, Draw = p => { p.Line(0, 0, 9, 9, Ink, 1, 1.6f); p.Line(0, 9, 9, 0, Ink, 1, 1.6f); } });
        float gw = iw - 24, gh = R(gw / 1.6f), y = 52; var g = Lawn(t, 12, y, gw, gh); uint ink = MatchNowPlan.Mark(f.Now, home); var net = s.Net; int m = net.Men.Count; float d = 40; var px = net.Men.Select(q => Math.Clamp(q.X * gw, 40, gw - 40)).ToArray(); var py = net.Men.Select(q => Math.Clamp(q.Y * gh, 30, gh - 44)).ToArray(); MatchNowPlan.Apart(px, py, Enumerable.Repeat(34f, m).ToArray(), gw, gh);
        // only the ones that say something: the most frequent dozen, thin to thick by their place among them, however long the match has gone on
        var links = net.Links.OrderByDescending(l => l.Level).Take(14).ToList(); int hi = links.Max(l => l.Level), lo = links.Min(l => l.Level);
        g.Add(new Bx { W = gw, H = gh, Draw = p => { foreach (var l in links) { float q = hi == lo ? 1 : (l.Level - lo) / (float)(hi - lo); p.Line(px[l.A], py[l.A], px[l.B], py[l.B], ink, 0.35f + 0.6f * q, 1.5f + 5f * q); } } });
        for (int i = 0; i < m; i++) { if (s.Men.Find(q => q.No == net.Men[i].No) is not { } man) continue; Portrait(g, px[i] - d / 2, py[i], d, man.P, s.One); string n = man.Says; float nw = HomePlan.Slim(n, 14.5f) + 14; var b = g.Add(new Bx { X = px[i] - nw / 2, Y = py[i] + d / 2 - 3, W = nw, H = 19, Fill = 0x0B1118, FillA = 0.85f, Round = 3 }); b.Add(new Bx { W = nw, H = 19, Text = n, Size = 14.5f, Ink = White, Bold = true, Narrow = true, Align = 0 }); }
        y += gh + 4; Head(t, y, iw / 2, "Found each other most"); Head2(t, iw / 2, y, iw / 2, "Most on the ball"); y += HeadH + 2; string Of(int i) => s.Men.Find(q => q.No == net.Men[i].No)?.Says ?? ""; NowMan Man(int i) => s.Men.Find(q => q.No == net.Men[i].No); int show = 7; float rh = Math.Min(34, (ih - y - 6) / show); int[] times = { 14, 12, 11, 9, 8, 8, 7 };
        for (int i = 0; i < show && i < links.Count; i++) { var l = links[i]; float ry = y + i * rh, mid = ry + rh / 2; if (i > 0) { Hr(t, 12, ry, iw / 2 - 24); Hr(t, iw / 2 + 12, ry, iw / 2 - 24); } Portrait(t, 12, mid, FaceD, Man(l.A).P, s.One); Portrait(t, 30, mid, FaceD, Man(l.B).P, s.One); T(t, 60, mid - 9.5f, 202, Of(l.A) + " and " + Of(l.B), 13.5f, Ink); T(t, iw / 2 - 52, mid - 9.5f, 40, times[i] + "", 13.5f, White, true, 1); }
        int r = 0; foreach (var q in s.Men.OrderByDescending(q => q.V[NowRule.PassOf]).Take(show)) { float ry = y + r++ * rh, mid = ry + rh / 2, bx = iw / 2 + 12; Portrait(t, bx, mid, FaceD, q.P, s.One); T(t, bx + 32, mid - 9.5f, 130, q.Says, 13.5f, Ink); T(t, iw - 162, mid - 9.5f, 150, $"{q.V[NowRule.Pass]:0} of {q.V[NowRule.PassOf]:0} passes", 13.5f, White, false, 1); }
        return page;
    }
    private static void Head2(Bx t, float x, float y, float w, string s) { var b = t.Add(new Bx { X = x, Y = y, W = w, H = HeadH }); Head(b, 0, w, s); }

    // ---- beside a highlight: a rail at each edge, always there, always in the same place; the panel opens next to it and is as high as what it says ----------------------
    internal const float RailW = 78, RailB = 54, Side8 = 430;
    internal static Bx Rail8(StageFacts f, bool left, string on)
    {
        var l = left ? new[] { ("shape", "Shape"), ("set", "Instructions"), ("them", "") } : new[] { ("match", "Match"), ("us", ""), ("maps", "Maps"), ("table", "Table"), ("scores", "Scores") }; var t = new Bx { Key = left ? "lrail" : "rrail", W = RailW, H = l.Length * RailB + 2, Fill = Back, FillA = 0.90f, Edge = Edging, EdgeA = 0.24f, Round = 6 };
        for (int i = 0; i < l.Length; i++)
        {
            var (k, n) = l[i]; bool lit = k == on; var b = t.Add(new Bx { Y = i * RailB, W = RailW - 2, H = RailB, Do = "tab:" + k, Lit = true, Fill = lit ? Field : Back, FillA = lit ? 0.7f : 0, Round = 5 }); if (lit) b.Add(new Bx { X = left ? 0 : RailW - 5, Y = 8, W = 3, H = RailB - 16, Fill = 0x9CC3EE, Round = 1.5f }); if (i > 0 && !lit) Hr(b, 10, 0, RailW - 22);
            float cx = (RailW - 2) / 2; if (k is "them" or "us") { var team = f.Now.Of((k == "us") == f.Now.OursHome).Team; b.Add(new Bx { X = cx - 12, Y = 6, W = 24, H = 24, Badge = team }); n = team.Brief != "" && Wide(team.Name, 11.5f) > RailW - 8 ? team.Brief : f.Now.Of((k == "us") == f.Now.OursHome).Short; } else { uint c = lit ? White : 0xC2CCD8; b.Add(new Bx { X = cx - 12, Y = 6, W = 24, H = 24, Sig = k, Draw = p => Sign8(p, k, c) }); }
            T(b, 0, 31.5f, RailW - 2, n, 11.5f, lit ? White : Soft, false, 0);
        }
        return t;
    }
    private static void Sign8(IPen p, string k, uint c)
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
    internal static Bx Side8Page(StageFacts f, bool left)
    {
        var page = new Bx { W = Side8, H = 700 }; float iw = Side8 - 2; var t = Panel(page, "ground", 0, 0, Side8, 700); t.FillA = 0.92f; float y = 0;
        void Shut() { var c = t.Add(new Bx { X = iw - 33, Y = 4, W = 25, H = 25, Do = "hide", Lit = true, Round = 4 }); c.Add(new Bx { X = left ? 7 : 8, Y = 6, W = 10, H = 13, Draw = p => p.Path(left ? new[] { 8f, 1f, 2f, 6.5f, 8f, 12f } : new[] { 2f, 1f, 8f, 6.5f, 2f, 12f }, Soft, 1, 1.7f) }); }
        if (left)
        {
            Head(t, 0, iw - 32, "Your shape", f.Now.Of(f.Now.OursHome).Shape); Shut(); var q = new Bx { W = Side8, H = 700 }; Pitch(q, t, f, HeadH - 4, iw, 640); foreach (var k in q.Kids) { k.Key = null; k.X -= 1; k.Y -= 1; t.Add(k); } y = HeadH - 4 + 640;
        }
        else
        {
            var q = new Bx { W = Side8, H = 700 }; float at = 0; Put(q, f, "mom", 0, at, iw - 32, 148); at += 148; Put(q, f, "stats", 0, at, iw, 290); at += 290; int n = Math.Max(1, f.Now.Events.Count); Put(q, f, "events", 0, at, iw, HeadH + n * 29 + 12); at += HeadH + n * 29 + 12; foreach (var k in q.Kids) { k.X -= 1; k.Y -= 1; k.Key = null; t.Add(k); } Shut(); y = at;
        }
        t.H = page.H = y + 2; return page;
    }
    internal static Bx Highlight8(StageFacts f, float w, float h, string l, string r)
    {
        var p = new Bx { W = w, H = h }; var a = Rail8(f, true, l); a.X = Side; a.Y = Top; p.Add(a); var b = Rail8(f, false, r); b.X = w - Side - RailW; b.Y = Top; p.Add(b);
        if (l != "") { var s = Side8Page(f, true).Kids[0]; s.X = Side + RailW + 6; s.Y = Top; p.Add(s); } if (r != "") { var s = Side8Page(f, false).Kids[0]; s.X = w - Side - RailW - 6 - Side8; s.Y = Top; p.Add(s); } return p;
    }

    // ---- Tactics: three blocks with room between them. The bench stands at the pitch, then what you ask of them, then how it goes -------------------------------------------
    internal const float BenchW = 270, OrdersW = 660, Apart = 20, WorthH = 126; private const float OrderTop = 44, GroupH = 24, GroupPad = 4, GroupGap = 6;
    internal static bool Blocks(float w) => w >= 1560;
    private static int Many(bool ball, bool groups) => groups ? SetRule.All.Where(q => q.In == ball).Select(q => q.Group).Distinct().Count() : SetRule.All.Count(q => q.In == ball);
    private static float OrderRow(float h) => Math.Clamp((h - 2 - OrderTop - Many(true, true) * (GroupH + GroupPad + GroupGap)) / Many(true, false), 19, 26);
    private static (float X, float Y, float W, float H)? BlocksAt(string key, float w, float h)
    {
        float a = BenchW + Apart, o = a + OrdersW + Apart, ow = w - o, half = OrdersW / 2, out_ = R(OrderTop + Many(false, true) * (GroupH + GroupPad + GroupGap) + Many(false, false) * OrderRow(h)), workH = HeadH + 3 * 23 + 8, th = R(Math.Min(338, h * 0.506f)), y = th + Gap, ph = h - y, pw = (ow - 2 * Gap) / 3, up = R((ph - Gap) / 2);
        return key switch
        {
            "seats" => (0, 0, BenchW, h - WorthH - Gap), "worth" => (0, h - WorthH, BenchW, WorthH), "orders" => (a, 0, OrdersW, h), "in" => (a, 0, half, h), "out" => (a + half, 0, half, out_), "dugout" => (a + half, out_, half, h - out_ - workH), "work" => (a + half, h - workH, half, workH),
            "own" => (o, 0, ow, th), "stats" => (o, y, pw, ph), "mom" => (o + pw + Gap, y, pw, up), "events" => (o + pw + Gap, y + up + Gap, pw, ph - up - Gap), "net" => (o + 2 * (pw + Gap), y, pw, up), "heat" => (o + 2 * (pw + Gap), y + up + Gap, pw, ph - up - Gap), "menu" => (0, 0, w, h), _ => null
        };
    }
    // One side of the game: each group on a ground of its own under its name
    private static void Orders(Bx page, StageFacts f, bool ball, float x, float y, float w, float h, float all)
    {
        var t = page.Add(new Bx { Key = ball ? "in" : "out", X = x, Y = y, W = w, H = h }); t.Add(new Bx { X = 8, Y = 8, W = w - 16, H = 28, Fill = ball ? InFill : OutFill, Round = 4 }); T(t, 8, 11.8f, w - 16, ball ? "In Possession" : "Out of Possession", 14.5f, White, true, 0);
        float rh = OrderRow(all), at = OrderTop; bool any = f.Set.Count == SetRule.All.Length; string group = ""; Bx b = null; int n = 0;
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var a = SetRule.All[i]; if (a.In != ball) continue;
            if (a.Group != group) { group = a.Group; float gh = GroupH + SetRule.All.Count(q => q.In == ball && q.Group == group) * rh + GroupPad; b = t.Add(new Bx { X = 8, Y = at, W = w - 16, H = gh, Fill = 0x1A2532, FillA = 0.75f, Round = 4 }); T(b, 10, 3, w - 40, group, 14, ball ? InInk : OutInk, true); at += gh + GroupGap; n = 0; }
            var l = any ? f.Set[i] : null; string said = l == null ? "" : SetRule.Said(i, l); var (fx, fy, fw, fh) = Order(i, w, all); float mid = GroupH + n++ * rh + rh / 2; bool can = l is { Can: true }, fresh = l is { New: true }; T(b, 10, mid - 9.2f, fx - 8 - 14, a.Name, 12.5f, Ink);
            var v = b.Add(new Bx { X = fx - 8, Y = R(mid - fh / 2), W = fw, H = fh, Fill = fresh ? Field : 0x223041, Edge = fresh ? 0x9CC3EEu : 0x3B4E63, Round = 4, Do = can ? "ins:" + i : null, Lit = can }); T(v, 8, fh / 2 - 9.9f, fw - 26, said == "" ? "-" : said, 12.5f, said == "" ? Nought : fresh ? White : SetRule.Plain(said) ? Soft : ball ? InInk : OutInk).Live = "ins" + i; Chevron(v, fw - 19, fh / 2 - 4, can ? Ink : Nought);
        }
    }
    // Where the field of an instruction stands in its column: FM's list is opened under it
    private static (float X, float Y, float W, float H) Order(int i, float w, float all)
    {
        float rh = OrderRow(all), at = OrderTop, fw = 148, fh = Math.Min(22, rh - 2); string group = ""; int n = 0; for (int k = 0; k <= i; k++) { var a = SetRule.All[k]; if (a.In != SetRule.All[i].In) continue; if (a.Group != group) { if (group != "") at += GroupH + n * rh + GroupPad + GroupGap; group = a.Group; n = 0; } n++; }
        return (w - 16 - fw, R(at + GroupH + (n - 1) * rh + (rh - fh) / 2), fw, fh);
    }

    // The bench as a list at the edge of the pitch, so that a drag is a short way: face, name and what he plays, condition and how he feels
    private static List<ShapeMan> Row8(ShapeFacts s) => ShapeRule.Bench(s).OrderBy(m => m.M.Hurt ? 1 : 0).ToList();
    private static float SeatH(int men, float h) => Math.Min(46, (h - 2 - HeadH - 2) / Math.Max(1, men));
    private static void Seats8(Bx page, ShapeFacts s, StageFacts f, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "seats", x, y, w, h, "Bench", s.Subs < 0 ? "" : s.Subs == 1 ? "1 change left" : s.Subs + " changes left"); float iw = w - 2; var l = Row8(s); if (l.Count == 0) { Nothing(t, w, h, s.Known ? "Nobody on the bench" : ""); return; } float rh = SeatH(l.Count, h), mid = rh / 2; bool two = rh >= 34; var swaps = ShapeRule.Changes(s); bool choose = picked is { On: true };
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var m = q.M; bool good = swaps.Any(c => c.On == q) || picked == q || choose && !q.Out && ShapeRule.Fits(q, picked), open = f.Grid.Open == "man:" + m.Id; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = choose ? $"swap:{picked.No}:{m.No}" : "man:" + m.Id, Lit = true, Fill = good ? 0x2FBF71u : open ? Field : Back, FillA = good ? 0.26f : open ? 0.55f : 0, Live = "cell" + i }); Hr(r, 10, 0, iw - 20);
            r.Add(new Bx { X = 0, Y = 3, W = 3, H = rh - 6, Fill = Kind(m) }); Portrait(r, 10, mid, Math.Min(34, rh - 6), m.P); string v = m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : "", mood = m.Hurt ? "Injured" : m.Mood, plays = m.Plays != "" ? m.Plays : m.Pos != 0 ? NowRule.Place(m.Pos) : ""; float vw = Room(v, 13), nx = 52; uint mc = m.Hurt ? 0xEE9440u : Mind(m);
            T(r, iw - 10 - vw, two ? mid - 18.5f : mid - 9, vw, v, 13, m.Fit > 0 && m.Fit < 88 ? Condition(m.Fit) : Ink, false, 1).Live = "v" + i;
            if (!two) { NameOf(r, nx, mid + 0.5f, 104, m, 15); float at = nx + 110; ReportPlan.Fit(r, at, mid - 9, iw - 10 - vw - 8 - at, m.Hurt ? "Injured" : plays, 12, m.Hurt ? 0xEE9440u : Soft); continue; }
            NameOf(r, nx, mid - 9, iw - nx - 16 - vw, m, 16); float mw = mood == "" ? 0 : Room(mood, 12.5f); if (mood != "") T(r, iw - 10 - mw, mid, mw, mood, 12.5f, mc, false, 1).Live = "mood" + i; float room = iw - nx - 18 - mw, z = 12.5f; string all = plays; while (z > 10.5f && Room(plays, z) > room) z -= 0.5f;
            while (Room(plays, z) > room && plays.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) plays = plays[..cut]; if (Room(plays, z) > room && plays.IndexOf(" (", StringComparison.Ordinal) is > 0 and var side) plays = plays[..side]; if (Room(plays, z) <= room) T(r, nx, mid + 9 - z * 0.7f, room, plays, z, Soft); if (plays != all) { r.TipTitle = m.Says; r.Tip = new() { ("Plays", all) }; }
        }
    }
    private static uint Kind(NowMan m) => m.Pos != 0 ? Tone(m.Pos) : m.Plays is { Length: > 1 } p ? p.StartsWith("GK", StringComparison.Ordinal) ? 0x7B5488u : p.StartsWith("DM", StringComparison.Ordinal) || p.StartsWith("M (", StringComparison.Ordinal) ? 0x4B7F47u : p.StartsWith("D", StringComparison.Ordinal) ? 0x3A6FA8u : p.StartsWith("S", StringComparison.Ordinal) ? 0xA5563Au : 0x8A6A24u : 0x2D3A4A;
    private static void Worth8(Bx page, ShapeFacts s, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "worth", x, y, w, h, picked != null ? "Change" : "Worth a change"); float iw = w - 2; void Say(string text, uint c) => t.Add(new Bx { X = 12, Y = HeadH + 2, W = iw - 24, H = h - HeadH - 10, Text = text, Size = 13, Ink = c, Wrap = true });
        if (picked != null) { Say(picked.On ? $"Press who comes on for {picked.M.Says}, in the list above" : $"Press who goes off for {picked.M.Says}, in your team's table", White); return; } var l = ShapeRule.Worth(s, 2);
        if (l.Count == 0) { Say(!s.Known ? "" : s.Subs == 0 ? "No changes left" : s.Men.Find(m => m.On && m.M.Hurt) is { } hurt ? $"{hurt.M.Says} is hurt, and nobody on the bench can come on" : "Nobody asks to come off. Drag one of the bench onto the pitch to bring them on", Soft); return; }
        float ry = HeadH; foreach (var q in l) { foreach (var (m, how, c, o, why) in new[] { (q.On, "On", Good, 0f, ShapeRule.Offer(q.On, q.Off)), (q.Off, "Off", 0xEE7A7Eu, 20f, ShapeRule.Why(q.Off)) }) { T(t, 12, ry + o, 26, how, 12.5f, c); var b = Called(t, 40, ry + o + 9.5f, iw - 40 - 76, m.M.Says, 13.5f, White); if (why != "") { b.TipTitle = m.M.Says; b.Tip = new() { ("", why) }; } } if (q.Waits) T(t, iw - 74, ry + 11, 62, "Waiting", 13, Good, false, 0); else Press(t, iw - 66, ry + 7, "Swap", $"swap:{q.Off.No}:{q.On.No}", true, 28, 54); ry += 45; }
    }
    // The heat map or the shots, in one place
    private static void Maps8(Bx page, StageFacts f, string side, float x, float y, float w, float h)
    {
        bool shots = f.Grid.Map == "shots"; Draw(page, f, side + (shots ? "shots" : "heat"), x, y, w, h); var t = page.Kids[^1]; t.Kids.RemoveAll(k => k.Y < HeadH && k.Text != null); float at = 8; foreach (var (k, n) in new[] { ("heat", "Heat map"), ("shots", "Shots") }) { float tw = Wide(n, 13) + 18; bool lit = shots == (k == "shots"); var b = t.Add(new Bx { X = at, Y = 5, W = tw, H = 23, Round = 4, Fill = lit ? Field : 0x1F2B39, Do = "map:" + k, Lit = true }); T(b, 0, 2, tw, n, 13, lit ? White : Soft, false, 0); at += tw + 4; }
    }
}
