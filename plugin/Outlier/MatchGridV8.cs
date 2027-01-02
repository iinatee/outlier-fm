using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The owner 24 Dec 2026 18:44, on 0.23.0 ("Graphs ... should be smoothly expandable when selected", "The mid-highlight popups are really poor", "the whole tactic screen is a bit hard to
// read. and I think needs clearer separation"), and 19:25 on the drawings: "Build all as drawn" (Fm Skin/screens/matchday-overhaul/v8). The rail beside a
// highlight that never moves, and Tactics in three blocks
internal static partial class MatchGrid
{
    // a side's pitches; opened large: MatchWide.cs
    internal static readonly (string Key, string Name)[] Views = { ("shape", "Formation"), ("net", "Passes"), ("shots", "Shots"), ("heat", "Heat map") };

    // ---- beside a highlight: a rail at each edge, always there, always in the same place; the panel opens next to it and is as high as what it says ----------------------
    internal const float RailW = 78, RailB = 54, RailGap = 6;
    internal static float RailH(bool left) => (left ? LeftTabs : RightTabs).Length * RailB + 2;
    internal static Bx Rail(StageFacts f, bool left, string on)
    {
        var l = left ? new[] { ("shape", "Shape"), ("set", "Instructions"), ("them", "") } : new[] { ("match", "Match"), ("us", ""), ("maps", "Maps"), ("table", "Table"), ("scores", "Scores") }; var t = new Bx { Key = left ? "lrail" : "rrail", W = RailW, H = l.Length * RailB + 2, Fill = Back, FillA = 0.90f, Edge = Edging, EdgeA = 0.24f, Round = 6 };
        for (int i = 0; i < l.Length; i++)
        {
            var (k, n) = l[i]; bool lit = k == on; var b = t.Add(new Bx { Y = i * RailB, W = RailW - 2, H = RailB, Do = "tab:" + k, Lit = true, Fill = lit ? Field : Back, FillA = lit ? 0.7f : 0, Round = 6 }); if (lit) b.Add(new Bx { X = left ? 0 : RailW - 5, Y = 8, W = 3, H = RailB - 16, Fill = Olr.Accent, Round = 1.5f }); if (i > 0 && !lit) Hr(b, 10, 0, RailW - 22);
            float cx = (RailW - 2) / 2; if (k is "them" or "us") { var team = f.Now.Of((k == "us") == f.Now.OursHome).Team; b.Add(new Bx { X = cx - 12, Y = 6, W = 24, H = 24, Badge = team }); RailName(b, team, lit ? White : Soft); continue; } else { uint c = lit ? White : Olr.Second; b.Add(new Bx { X = cx - 12, Y = 6, W = 24, H = 24, Sig = k, Draw = p => RailSign(p, k, c) }); }
            T(b, 0, 31.5f, RailW - 2, n, 11.5f, lit ? White : Soft, false, 0);
        }
        return t;
    }
    // A club's name under its badge: whole, else as FM shortens it, in the wide letters and then in the narrow ones; then without its last words, then smaller: never cut within one
    private static void RailName(Bx b, Named team, uint ink)
    {
        const float w = RailW - 2, room = w - 4; var names = new[] { team.Name, team.Brief }.Where(s => !string.IsNullOrEmpty(s)).ToArray();
        foreach (float z in new[] { 11.5f, 11, 10.5f }) foreach (string s in names) if (Room(s, z) <= room) { T(b, 0, 31.5f + (11.5f - z) * 0.7f, w, s, z, ink, false, 0); return; }
        foreach (float z in new[] { 13f, 12.5f, 12, 11.5f, 11 }) foreach (string s in names) if (HomePlan.Slim(s, z) * 1.04f + 2 <= room) { HomePlan.Big(b, 0, 30.5f + (13 - z) * 0.7f, w, s, z, ink, 0); return; }
        string last = names.Length == 0 ? "" : names.OrderBy(s => s.Length).First(); while (HomePlan.Slim(last, 11) + 2 > room && last.LastIndexOf(' ') is > 0 and var cut) last = last[..cut].TrimEnd(' ', '&'); float q = 11; while (q > 8 && HomePlan.Slim(last, q) + 2 > room) q -= 0.5f; HomePlan.Big(b, 0, 32, w, last, q, ink, 0);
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
    private static float OrderRow(float h) => Math.Clamp((h - 2 - OrderTop - Many(true, true) * (GroupH + GroupPad + GroupGap)) / Many(true, false), 19, 30);
    private static (float X, float Y, float W, float H)? BlocksAt(string key, float w, float h)
    {
        float a = BenchW + Aisle, o = a + OrdersW + Aisle, ow = w - o, half = OrdersW / 2, out_ = R(OrderTop + Many(false, true) * (GroupH + GroupPad + GroupGap) + Many(false, false) * OrderRow(h)), workH = HeadH + 4 * 23 + 8, th = R(Math.Min(338, h * 0.506f)), y = th + Gap, ph = h - y, pw = (ow - 2 * Gap) / 3, up = R((ph - Gap) / 2);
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
    // What raises the intensity and what lowers it, in a colour and in a mark: one point for a little, two for much
    internal const uint Raise = 0xF08A6C, Lower = 0x6FD08C;
    private static uint Told(string said, int way, bool fresh) => said == "" ? Nought : way > 0 ? Raise : way < 0 ? Lower : White;
    internal static void Lean(Bx b, float x, float mid, int way, uint? ink = null)
    {
        int n = Math.Abs(way); bool up = way > 0; uint c = ink ?? (up ? Raise : Lower); float h = n == 2 ? 13 : 7;
        b.Add(new Bx { X = x, Y = R(mid - h / 2), W = 10, H = h, Sig = "lean" + way + c, Draw = p => { for (int i = 0; i < n; i++) { float o = i * 6; if (up) p.Area(new[] { 0.5f, o + 6, 5, o + 0.5f, 9.5f, o + 6 }, c, 1); else p.Area(new[] { 0.5f, o + 1, 9.5f, o + 1, 5, o + 6.5f }, c, 1); } } });
    }
    // Which of its choices is set: one step for each along the foot of the field, the set one lit. The same on every instruction, whether it does anything to the intensity or not
    // (owner 1 Jan 2027, of 0.55.0: "I think it's just not quite clear what is selected somehow?")
    internal const float StepHi = 3;
    internal static void Steps(Bx field, float w, float h, SetLine l, string live)
    {
        int n = l?.Words.Length ?? 0; if (n < 2 || l.At < 0 || l.At >= n) return; const float gap = 2; float all = w - 12, one = (all - (n - 1) * gap) / n;
        for (int i = 0; i < n; i++) field.Add(new Bx { X = 6 + i * (one + gap), Y = h - StepHi - 2, W = one, H = StepHi, Fill = i == l.At ? White : Grey, FillA = i == l.At ? 1 : 0.28f, Round = 1, Live = live + i });
    }
    // How many of them raise it and how many lower it, which says too what the marks mean
    private static void Leaning(Bx t, StageFacts f, bool ball, float right, float mid)
    {
        if (f.Set.Count != SetRule.All.Length) return; int up = 0, down = 0;
        for (int i = 0; i < f.Set.Count; i++) if (SetRule.All[i].In == ball) { int way = SetRule.Load(i, SetRule.Said(i, f.Set[i])); if (way > 0) up++; else if (way < 0) down++; }
        float x = right; foreach (var (n, way) in new[] { (down, -1), (up, 1) }) { string s = n.ToString(Inv); float sw = Room(s, 11.5f); x -= sw; T(t, x, mid - 8.6f, sw, s, 11.5f, White).Live = (ball ? "in" : "out") + way; x -= 13; Lean(t, x, mid, way, White); x -= 9; } float iw = Room("Intensity", 11.5f); T(t, x - iw, mid - 8.6f, iw, "Intensity", 11.5f, White);
    }
    private static float OrderW(float w) => w > 380 ? 196 : 148;
    internal static void Grouped(Bx t, StageFacts f, bool ball, float y, float w, float rh)
    {
        float at = y; bool any = f.Set.Count == SetRule.All.Length; string group = ""; Bx b = null; int n = 0;
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var a = SetRule.All[i]; if (a.In != ball) continue;
            if (a.Group != group) { group = a.Group; float gh = GroupH + SetRule.All.Count(q => q.In == ball && q.Group == group) * rh + GroupPad; b = t.Add(new Bx { X = 8, Y = at, W = w - 16, H = gh, Fill = Olr.Bar, FillA = 0.75f, Round = 4 }); T(b, 10, 3, w - 40, group, 14, Title, true); at += gh + GroupGap; n = 0; }
            var l = any ? f.Set[i] : null; string said = l == null ? "" : SetRule.Said(i, l); var (fx, _, fw, fh) = Order(i, y, w, rh); float mid = GroupH + n++ * rh + rh / 2; bool can = l is { Can: true }, fresh = l is { New: true }; ReportPlan.Fit(b, 10, mid - 9.2f, (fx - 8 - 14) * 0.97f, a.Name, 12.5f, Ink);
            var v = b.Add(new Bx { X = fx - 8, Y = R(mid - fh / 2), W = fw, H = fh, Fill = fresh ? Field : Olr.Lifted, Edge = fresh ? Olr.Accent : Olr.Action, Round = 4, Do = can ? "ins:" + i : null, Lit = can }); int way = SetRule.Load(i, said); if (way != 0) Lean(v, 7, fh / 2 - 3, way); Steps(v, fw, fh, l, "step" + i + "-"); float vx = way != 0 ? 21 : 8; var word = ReportPlan.Fit(v, vx, fh / 2 - 11.9f, (fw - vx - 21) * (said.Contains('-') ? 0.88f : 0.95f), said == "" ? "-" : said, 12.5f, Told(said, way, fresh)); word.W = fw - vx - 20; word.Live = "ins" + i; Chevron(v, fw - 19, fh / 2 - 6, can ? Ink : Nought);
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
    internal static float GroupsRow(bool ball, float room) => Math.Clamp((room - Many(ball, true) * (GroupH + GroupPad + GroupGap)) / Many(ball, false), 19, 30);

    // The bench as a list at the edge of the pitch, so that a drag is a short way: face, name and what he plays, condition, and how he feels under the mouse (owner 26 Dec 2026, of 0.36: "Body language next to positions doesn't work")
    private static List<ShapeMan> Seating(ShapeFacts s) => ShapeRule.Bench(s).OrderBy(m => m.M.Hurt ? 1 : 0).ToList();
    private const float LeftH = 36;             // how many changes and stoppages are left, over the seats
    private static float SeatH(int men, float h) => Math.Min(52, (h - 2 - HeadH - LeftH - 2) / Math.Max(1, men));
    private static void Benched(Bx page, ShapeFacts s, StageFacts f, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "seats", x, y, w, h, "Bench"); float iw = w - 2, half = (iw - 24 - 20) / 2, begin = HeadH + LeftH; Allowed(t, 12, HeadH + 6, half, "Changes left", s.Subs, s.SubsOf); Allowed(t, 12 + half + 20, HeadH + 6, half, "Stoppages left", s.Stops, s.StopsOf); var l = Seating(s); if (l.Count == 0) { Nothing(t, w, h, s.Known ? "No substitutes" : ""); return; } float rh = SeatH(l.Count, h), mid = rh / 2; bool two = rh >= 34; var swaps = ShapeRule.Changes(s); bool choose = picked is { On: true };
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var m = q.M; bool good = swaps.Any(c => c.On == q) || picked == q || choose && !q.Out && ShapeRule.Fits(q, picked), open = f.Grid.Open == "man:" + m.Id; var r = t.Add(new Bx { Y = begin + i * rh, W = iw, H = rh, Do = choose ? $"swap:{picked.No}:{m.No}" : "man:" + m.Id, Lit = true, Fill = good ? Olr.Good : open ? Field : Back, FillA = good ? 0.26f : open ? 0.55f : 0, Live = "cell" + i }); Hr(r, 10, 0, iw - 20);
            r.Add(new Bx { X = 0, Y = 3, W = 3, H = rh - 6, Fill = Kind(m) }); Portrait(r, 10, mid, Math.Min(34, rh - 6), m.P); string v = m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : "", plays = m.Plays != "" ? m.Plays : m.Pos != 0 ? NowRule.Place(m.Pos) : ""; float vw = Room(v, 13), nx = 52; 
            if (!two && SharpStep(m.Sharp) > 0) { var g = SharpSign(m.Sharp, 14); g.X = iw - 10 - vw - 19; g.Y = R(mid - 7); r.Add(g); } T(r, iw - 10 - vw, two ? mid - 18.5f : mid - 9, vw, v, 13, m.Fit > 0 && m.Fit < 88 ? Condition(m.Fit) : Ink, false, 1).Live = "v" + i;
            if (!two) { Icon(r, nx - 2, mid, m.P); NameOf(r, nx + 17, mid + 0.5f, 87, m, 15); float at = nx + 110; ReportPlan.Fit(r, at, mid - 9, iw - 10 - vw - 8 - (SharpStep(m.Sharp) > 0 ? 19 : 0) - at, m.Hurt ? m.Harmed : plays, 12, m.Hurt ? HarmWord(m.Knock) : Soft); continue; }
            Icon(r, nx - 2, mid - 9, m.P); NameOf(r, nx + 17, mid - 9, iw - nx - 33 - vw, m, 16); float mw = 0; if (m.Hurt) { var j = Inj(m, true); mw = j.W; j.X = iw - 10 - mw; j.Y = R(mid + 1); r.Add(j); } if (SharpW(m) is > 0 and var sw && !(m.Hurt && !m.Knock)) { Sharp(r, iw - 10 - (mw > 0 ? mw + 8 : 0), mid + 9.5f, m, "sh" + i); mw += sw + (mw > 0 ? 8 : 0); } float room = iw - nx - 18 - mw, z = 12.5f; string all = plays; while (z > 10.5f && Room(plays, z) > room) z -= 0.5f;
            while (Room(plays, z) > room && plays.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) plays = plays[..cut]; if (Room(plays, z) > room && plays.IndexOf(" (", StringComparison.Ordinal) is > 0 and var side) plays = plays[..side]; if (Room(plays, z) <= room) T(r, nx, mid + 9 - z * 0.7f, room, plays, z, Soft); r.TipTitle = m.Says; r.Tip = new() { ("Plays", all) }; if (v != "") r.Tip.Add(("Condition", v)); if (SharpStep(m.Sharp) > 0) r.Tip.Add(SharpTold(m)); if (m.Mood != "") r.Tip.Add(("Body language", m.Mood));
        }
    }
    private static uint Kind(NowMan m) => m.Pos != 0 ? Tone(m.Pos) : m.Plays is { Length: > 1 } p ? p.StartsWith("GK", StringComparison.Ordinal) ? Olr.Keeper : p.StartsWith("DM", StringComparison.Ordinal) || p.StartsWith("M (", StringComparison.Ordinal) ? Olr.Midfield : p.StartsWith("D", StringComparison.Ordinal) ? Olr.Defence : p.StartsWith("S", StringComparison.Ordinal) ? Olr.Forward : Olr.Attacking : Olr.Rule;
    private static void WorthIt(Bx page, ShapeFacts s, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "worth", x, y, w, h, picked != null ? "Change" : "Suggested changes"); float iw = w - 2; void Say(string text, uint c) => t.Add(new Bx { X = 12, Y = HeadH + 2, W = iw - 24, H = h - HeadH - 10, Text = text, Size = 13, Ink = c, Wrap = true });
        if (picked != null) { Say(picked.On ? $"Select who comes on for {picked.M.Says}, in the list above" : $"Select who goes off for {picked.M.Says}, in your team's table", White); return; } var l = ShapeRule.Worth(s, 2);
        if (l.Count == 0) { Say(!s.Known ? "" : s.Subs == 0 ? "No changes left" : s.Men.Find(m => m.On && m.M.Hurt) is { } hurt ? $"{hurt.M.Says} is injured, no substitutes available" : "No suggestions. Drag a player onto the bench, or from it, to substitute", Soft); return; }
        float ry = HeadH; foreach (var q in l) { foreach (var (m, how, c, o, why) in new[] { (q.On, "On", Good, 0f, ShapeRule.Offer(q.On, q.Off)), (q.Off, "Off", Olr.BadText, 20f, ShapeRule.Why(q.Off)) }) { T(t, 12, ry + o, 26, how, 12.5f, c); var b = Called(t, 40, ry + o + 9.5f, iw - 40 - 76, m.M.Says, 13.5f, White); if (why != "") { b.TipTitle = m.M.Says; b.Tip = new() { ("", why) }; } } if (q.Waits) T(t, iw - 74, ry + 11, 62, "Waiting", 13, Good, false, 0); else Press(t, iw - 66, ry + 7, "Swap", $"swap:{q.Off.No}:{q.On.No}", true, 28, 54); ry += 45; }
    }
    // The heat map or the shots, in one place
    private static void Maps(Bx page, StageFacts f, string side, float x, float y, float w, float h)
    {
        bool shots = f.Grid.Map == "shots"; Draw(page, f, side + (shots ? "shots" : "heat"), x, y, w, h); var t = page.Kids[^1]; t.Kids.RemoveAll(k => k.Y < HeadH && k.Text != null); float at = 8; foreach (var (k, n) in new[] { ("heat", "Heat map"), ("shots", "Shots") }) { float tw = Wide(n, 13) + 18; bool lit = shots == (k == "shots"); var b = t.Add(new Bx { X = at, Y = 2, W = tw, H = 21, Round = 4, Fill = lit ? Field : Olr.Bar, Do = "map:" + k, Lit = true }); T(b, 0, 1, tw, n, 13, lit ? White : Soft, false, 0); at += tw + 4; }
    }
}
