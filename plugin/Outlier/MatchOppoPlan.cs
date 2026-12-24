using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Where everything stands on Opposition Instructions in a match, as drawn (Fm Skin/screens/matchday-overhaul/v2, drawing 6): at the left their side
// as it stands now, in the middle each of them with his figures of today and the four things your team can be told about him, at the right the
// advice and their best this season. In the menus' units; MatchOppo draws it 1.434 times as large (Bx.Zoom). The bar under it is FM's.
internal static class MatchOppoPlan
{
    internal const float MinW = 2000, NeedH = 720;
    private const uint Soft = MatchNowPlan.Soft, Mute = MatchNowPlan.Mute, Text = MatchNowPlan.Text, Line = 0x24303D, Even = 0x17202B, Dim = 0x5C6875, SetFill = 0x243A52, SetEdge = 0x4B6F97, Tag = 0xA9C6EA;
    private const float PitchX = 20, Top = 47, Foot = 12, RowTop = 67, BenchHead = 58, SeasonH = 142, ButtonsH = 54;
    internal static readonly string[] Parts = { "ground", "pitch", "now", "bench", "tips", "season" };

    internal static bool Fits(float w, float h) => w >= MinW && h >= NeedH;

    internal static Bx Build(OppoFacts f, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in Parts) page.Add(Part(f, k, w, h)); return page; }
    internal static Bx Part(OppoFacts f, string key, float w, float h) => key switch { "ground" => Ground(f, w, h), "pitch" => Pitch(f, w, h), "now" => Now(f, w, h), "bench" => Bench(f, w, h), "tips" => Tips(f, w, h), _ => Season(f, w, h) };

    // The three columns: as drawn at 2258, the two at the sides narrower on a narrower page
    private readonly struct Frame
    {
        public readonly float PitchW, MidX, MidW, RightX, RightW, RowH, BenchH; public readonly int Ons, Lines;
        public Frame(OppoFacts f, float w, float h)
        {
            float k = Math.Clamp((w - MinW) / (2258 - MinW), 0, 1); PitchW = 410 + 92 * k; RightW = 400 + 68 * k; RightX = w - 20 - RightW; MidX = PitchX + PitchW + 36; MidW = RightX - 32 - MidX;
            Ons = Math.Max(1, f.On.Count()); Lines = (f.Bench.Count() + 1) / 2; float room = h - RowTop - Foot - (Lines > 0 ? BenchHead + 14 : 0), z = Math.Min(1, room / (Ons * 41f + Lines * 38f)); RowH = 41 * z; BenchH = 38 * z;
        }
        public float BenchY => RowTop + Ons * RowH + 14;
    }

    // Where the columns of the table begin (words) or end (figures)
    private readonly struct Cols
    {
        public readonly float Name, NameW, Rate, Xg, Key, Lost, Out, OutW, Set, SetW;
        public Cols(float mid) { float k = mid / 1180; SetW = Math.Clamp(118 * k, 92, 130); Set = mid - 4 * (SetW + 6) + 6; Name = 128; Lost = (Set - Name) * 0.565f + Name; Key = Lost - 44 * Math.Min(1.1f, Math.Max(0.86f, k)); Xg = Key - 40 * Math.Min(1.1f, Math.Max(0.86f, k)); Rate = Xg - 50 * Math.Min(1.1f, Math.Max(0.86f, k)); NameW = Rate - 40 - Name; Out = Lost + 20; OutW = Set - 12 - Out; }
    }
    // The bench stands in two columns
    private static (float X, float W, float Name, float SetX, float SetW) Half(float mid, int i) { float w = (mid - 22) / 2, s = Math.Min(96, (w - 156) / 4 - 6); return (i % 2 * (w + 22), w, w - 4 * (s + 6) + 6 - 28, w - 4 * (s + 6) + 6, s); }

    // One of the four fields of one of them, on the page: FM's own list is opened there
    internal static (float X, float Y, float W, float H)? FieldAt(OppoFacts f, OppoMan m, int kind, float w, float h)
    {
        var g = new Frame(f, w, h); int i = f.On.ToList().IndexOf(m), b = f.Bench.ToList().IndexOf(m);
        if (i >= 0) { var c = new Cols(g.MidW); float fh = FieldH(g.RowH); return (g.MidX + c.Set + kind * (c.SetW + 6), RowTop + i * g.RowH + (g.RowH - fh) / 2, c.SetW, fh); }
        if (b >= 0) { var c = Half(g.MidW, b); float fh = FieldH(g.BenchH); return (g.MidX + c.X + c.SetX + kind * (c.SetW + 6), g.BenchY + BenchHead + b / 2 * g.BenchH + (g.BenchH - fh) / 2, c.SetW, fh); }
        return null;
    }
    private static float FieldH(float row) => Math.Min(28, row - 4);

    private static float Shrunk(string s, float w, float size, bool bold = false) { while (size > 6.5f && Sheet.Wide(s, size, bold) * 1.03f > w) size -= 0.5f; return size; }
    private static uint One(OppoFacts f) => f.Match?.Of(f.Home).One ?? 0x1D2632;
    private static string Their(OppoFacts f) => f.Match?.Of(f.Home) is { } s && s.Team.Name != "" ? s.Team.Name : "Their side";

    private static Bx Ground(OppoFacts f, float w, float h)
    {
        var g = new Frame(f, w, h); var t = new Bx { Key = "ground", W = w, H = h, Fill = MatchNowPlan.Ground }; t.Add(new Bx { W = w / 2, H = Math.Min(200, h), Pic = MatchNowPlan.Wash(One(f), true) });
        t.Add(new Bx { X = g.MidX - 18, Y = 12, W = 1, H = h - 24, Fill = MatchNowPlan.Rule }); t.Add(new Bx { X = g.RightX - 16, Y = 12, W = 1, H = h - 24, Fill = MatchNowPlan.Rule }); return t;
    }

    // ---- their side ----------------------------------------------------------------------------------------------------------------------------------------------

    private const float Up = 40, Words = 43, Tags = 18, Gap = Up + Words + Tags + 3;           // a man from the top of his face to his words, those, and what is set under them

    // Where each of them stands, the middle of his face's foot: they attack down the page, so their left is at the right. Each line has the room its men
    // need; what is over goes between the lines as far apart as they are on a pitch
    internal static (float X, float Y, float W)[] Places(IReadOnlyList<int> masks, float w, float h)
    {
        var at = Spots.Place(masks); var o = new (float X, float Y, float W)[masks.Count]; var rows = masks.Select(m => Math.Max(0, Spots.Line(m).Row)).ToArray(); float room = h - 16; int Lines() => rows.Distinct().Count();
        // five at the back: the two outside a line further on, where there is room for one more, and in the same line where there is none
        if (rows.Count(r => r == 1) >= 5 && !rows.Contains(2) && (Lines() + 1) * Gap <= room) for (int i = 0; i < rows.Length; i++) if (rows[i] != 1) continue; else if (Spots.Line(masks[i]).Side != 0) rows[i] = 2; else at[i].X = 0.5f + (at[i].X - 0.5f) * 1.35f;
        if (Lines() * Gap > room && rows.Contains(1) && rows.Count(r => r is 1 or 2) <= 5) for (int i = 0; i < rows.Length; i++) if (rows[i] == 2) rows[i] = 1;
        var used = rows.Distinct().OrderBy(r => r).ToList();
        float[] deep = { 0.02f, 0.17f, 0.27f, 0.39f, 0.5f, 0.62f, 0.82f }; var y = new Dictionary<int, float>(); float last = float.NegativeInfinity, step = Math.Min(Gap, used.Count > 1 ? (room - Gap) / (used.Count - 1) : Gap);
        foreach (int r in used) y[r] = last = Math.Max(8 + deep[r] * room, last + step);
        float over = last + Gap - (h - 8); if (over > 0) { float next = h - 8 - Gap; foreach (int r in Enumerable.Reverse(used)) { y[r] = Math.Min(y[r], next); next = y[r] - step; } }
        foreach (int r in used)
        {
            // as wide as their neighbours leave them; five abreast stand evenly
            var l = Enumerable.Range(0, o.Length).Where(i => rows[i] == r).OrderByDescending(i => at[i].X).ToList(); int n = l.Count; float wide = Math.Min(116, (w - 6) / n - 3); if (n < 5) for (int i = 1; i < n; i++) wide = Math.Min(wide, Math.Max(70, (at[l[i - 1]].X - at[l[i]].X) * w - 3));
            for (int i = 0; i < n; i++) o[l[i]] = (Math.Clamp(n < 5 ? (1 - at[l[i]].X) * w : 3 + (w - 6) * (i + 0.5f) / n, wide / 2 + 3, w - wide / 2 - 3), y[r] + Up, wide);
        }
        return o;
    }

    private static Bx Pitch(OppoFacts f, float w, float h)
    {
        var g = new Frame(f, w, h); float pw = g.PitchW, ph = h - Top - Foot; var t = new Bx { Key = "pitch", X = PitchX, W = pw, H = h - Foot }; var l = f.On.ToList(); string shape = NowRule.Shape(l.Select(OppoRule.Pos)), title = Their(f) + " now";
        string said = shape == "" ? "Attacking down" : shape + ", attacking down"; MatchNowPlan.Head(t, 0, 14, pw, title, MatchNowPlan.Caps(title) + Sheet.Wide(said, 13) * 1.04f + 30 < pw ? said : shape, "shape");
        var p = t.Add(new Bx { Y = Top, W = pw, H = ph, Fill = 0x0E5539, Round = 4 }); for (int i = 0; i < 12; i += 2) p.Add(new Bx { Y = i * ph / 12, W = pw, H = ph / 12, Fill = 0x0C4D34 });
        p.Add(new Bx { W = pw, H = ph, Sig = "lines", Draw = q => Chalk(q, pw, ph) }); var at = Places(l.Select(OppoRule.Pos).ToList(), pw, ph); for (int i = 0; i < l.Count; i++) Man(p, f, l[i], at[i], i);
        return t;
    }

    // A pitch standing up, seven units inside its box
    private static void Chalk(IPen p, float w, float h)
    {
        const uint c = 0xFFFFFF; const float a = 0.4f, t = 1.4f, e = 7; float k = (h - 2 * e) / 105, u = (w - 2 * e) / 68, m = w / 2; p.Path(new[] { e, e, w - e, e, w - e, h - e, e, h - e }, c, a, t, true); p.Line(e, h / 2, w - e, h / 2, c, a, t); p.Ring(m, h / 2, 9.15f * (k + u) / 2, c, a, t);
        foreach (int d in new[] { 1, -1 })
        {
            float y = d > 0 ? e : h - e; foreach (var (half, deep) in new[] { (20.16f, 16.5f), (9.16f, 5.5f) }) p.Path(new[] { m - half * u, y, m - half * u, y + d * deep * k, m + half * u, y + d * deep * k, m + half * u, y }, c, a, t);
            var arc = new float[18]; for (int i = 0; i < 9; i++) { double q = (i / 8.0 - 0.5) * 2 * 0.924; arc[2 * i] = m + 9.15f * (float)Math.Sin(q) * u; arc[2 * i + 1] = y + d * (11 + 9.15f * (float)Math.Cos(q)) * k; } p.Path(arc, c, a, t);
        }
    }

    // His face in a ring of their colour, his mark beside it, his place and name under it, and under those what your team is told to do about him
    private static void Man(Bx p, OppoFacts f, OppoMan m, (float X, float Y, float W) at, int i)
    {
        float w = at.W, x = at.X - w / 2; string id = m.M?.Id; int pos = OppoRule.Pos(m); var b = p.Add(new Bx { X = x, Y = at.Y - Up, W = w, H = Up + Words + Tags, Do = id != null ? "man:" + id : null, Lit = false }); float mid = w / 2;
        b.Add(new Bx { X = mid - 23, Y = -2, W = 46, H = 46, Fill = ClubInk.Lift(One(f), ClubInk.MarkRatio), Round = 23 }); b.Add(new Bx { X = mid - 21, Y = 0, W = 42, H = 42, Fill = 0x1B2530, Round = 21 }); b.Add(new Bx { X = mid - 21, Y = 0, W = 42, H = 42, Face = m.Who });
        if (m.M is { Rating: > 0 } q) { string s = q.Rating.ToString("0.0", Sheet.Inv); float rw = Math.Min(35, w + 4 - mid - 22); b.Add(new Bx { X = mid + 22, Y = 9, W = rw, H = 21, Fill = 0x0B1016, FillA = 0.82f, Round = 4 }); b.Add(new Bx { X = mid + 22, Y = 8, W = rw, H = 22, Text = s, Size = Shrunk(s, rw - 3, 15.5f, true), Ink = Sheet.RatingInk(q.Rating), Bold = true, Align = 0, Live = "r" + i }); }
        var c = b.Add(new Bx { Y = Up, W = w, H = Words, Fill = 0x0B1016, Round = 4 }); string place = NowRule.Place(pos); if (place != "") { c.Add(new Bx { W = w, H = 18, Fill = Spots.Colour(pos), Round = 3 }); c.Add(new Bx { Y = -1, W = w, H = 20, Text = place, Size = 12.5f, Ink = Sheet.White, Bold = true, Align = 0 }); }
        bool icon = m.Who.Ref != null; float head = icon ? Sheet.FaceIcon - 1 : 0, room = w - (w < 100 ? 4 : 8) - head; string name = m.Says; float size = Shrunk(name, room, 14, true), wide = Math.Min(room, Sheet.Wide(name, size, true) * 1.03f + 2), left = (w - wide - head) / 2;
        if (icon) c.Add(new Bx { X = left - 1, Y = 20, W = Sheet.FaceIcon, H = 22, Icon = m.Who }); c.Add(new Bx { X = left + head, Y = 20, W = w - left - head, H = 22, Text = name, Size = size, Ink = Sheet.White, Bold = true });
        var set = Enumerable.Range(0, 4).Where(k => m.Set[k] > 0).Select(k => OppoRule.Tag(m, k)).ToList(); if (set.Count == 0) return; float z = 10.5f; float Need(float z) => set.Sum(s => Sheet.Wide(s.Word, z, true) * 1.03f + 8) + 3 * (set.Count - 1); while (z > 9 && Need(z) > w) z -= 0.5f; if (Need(z) > w) { set = set.Select(s => (s.Word.StartsWith("No ") ? s.Word[3..4].ToUpperInvariant() : s.Word[..1], s.Against)).ToList(); z = 10.5f; }
        float tx = (w - Need(z)) / 2; foreach (var (s, against) in set) { float tw = Sheet.Wide(s, z, true) * 1.03f + 8; var g = b.Add(new Bx { X = tx, Y = Up + Words + 2, W = tw, H = 15, Fill = against ? 0xB4BDC8 : Tag, Round = 3 }); g.Add(new Bx { X = 0, Y = -2, W = tw, H = 18, Text = s, Size = z, Ink = 0x10171F, Bold = true, Align = 0 }); tx += tw + 3; }
    }

    // ---- on the pitch ----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Head(Bx t, string s, float x, float w, sbyte align = -1, float y = 43) => t.Add(new Bx { X = align > 0 ? x - w : x, Y = y, W = w, H = 19, Text = s, Size = Shrunk(s, w, 12.5f), Ink = Mute, Align = align });

    // One of the four: what is set in it, and that a list opens there. A press opens FM's own
    private static void Field(Bx r, float x, float mid, float w, float h, OppoMan m, int kind, string does)
    {
        bool set = m.Set[kind] > 0, can = m.Set[kind] >= 0; string s = can ? OppoRule.Value(m, kind) : ""; var b = r.Add(new Bx { X = x, Y = mid - h / 2, W = w, H = h, Fill = set ? SetFill : 0x141C26, Edge = set ? SetEdge : 0x2B3745u, Round = 4, Do = can ? does : null, Lit = can });
        b.Add(new Bx { X = 8, Y = h / 2 - 12, W = w - 26, H = 22, Text = s, Size = Shrunk(s, w - 28, Math.Min(14, h * 0.55f), set), Ink = set ? Sheet.White : 0x728092u, Bold = set });
        b.Add(new Bx { X = w - 18, Y = h / 2 - 4, W = 10, H = 7, Sig = "v", Draw = p => p.Path(new[] { 1f, 1, 5, 5, 9, 1 }, Mute, 1, 1.5f) });
    }

    private static Bx Now(OppoFacts f, float w, float h)
    {
        var g = new Frame(f, w, h); var c = new Cols(g.MidW); var l = f.On.ToList(); var t = new Bx { Key = "now", X = g.MidX, W = g.MidW, H = RowTop + g.Ons * g.RowH + 2 }; MatchNowPlan.Head(t, 0, 14, g.MidW, "On the pitch");
        Head(t, "Player", 68, 60); Head(t, "Rating", c.Rate, 60, 1); Head(t, "xG", c.Xg, 40, 1); Head(t, "Key", c.Key, 36, 1); Head(t, "Lost", c.Lost, 38, 1); Head(t, "What stands out", c.Out, c.OutW); for (int k = 0; k < 4; k++) Head(t, OppoRule.Kinds[k].Head, c.Set + k * (c.SetW + 6), c.SetW);
        if (l.Count == 0) { Sheet.T(t, 0, RowTop, 300, "Reading their side", 14, Mute); return t; }
        var says = OppoRule.Stands(f); float rh = g.RowH, mid = rh / 2, face = Math.Min(31, rh - 5), z = Math.Min(15.5f, rh * 0.42f);
        for (int i = 0; i < l.Count; i++)
        {
            var m = l[i]; var q = m.M; int pos = OppoRule.Pos(m); string id = q?.Id, no = "" + i; var r = t.Add(new Bx { X = -6, Y = RowTop + i * rh, W = g.MidW + 12, H = rh, Do = id != null ? "man:" + id : null, Lit = id != null }); r.Add(new Bx { W = r.W, H = rh, Fill = Even, FillA = i % 2 == 1 ? 0.85f : 0 });
            var a = r.Add(new Bx { X = 6, W = g.MidW, H = rh }); Sheet.Pill(a, 0, mid, 58, Math.Min(23, rh - 7), NowRule.Place(pos), Spots.Colour(pos), Math.Min(13, rh * 0.4f), Sheet.White); a.Add(new Bx { X = 84 - face / 2, Y = mid - face / 2, W = face, H = face, Face = m.Who });
            if (m.Who.Ref != null) a.Add(new Bx { X = 107, Y = mid - 11, W = Sheet.FaceIcon, H = 22, Icon = m.Who }); a.Add(new Bx { X = c.Name, Y = mid - 11, W = c.NameW + 4, H = 22, Text = m.Says, Size = Shrunk(m.Says, c.NameW, z, true), Ink = Sheet.White, Bold = true });
            void Fig(float to, string s, uint ink, string live, bool bold = false, float size = 14.5f) => a.Add(new Bx { X = to - 44, Y = mid - 11, W = 44, H = 22, Text = s, Size = Math.Min(size, rh * 0.44f), Ink = ink, Bold = bold, Align = 1, Live = no + live });
            string N(int k, string how) => q == null || double.IsNaN(q.V[k]) ? "" : q.V[k].ToString(how, Sheet.Inv);
            Fig(c.Rate, q is { Rating: > 0 } ? q.Rating.ToString("0.0", Sheet.Inv) : "", Sheet.RatingInk(q?.Rating ?? double.NaN), "r", true, 16.5f); Fig(c.Xg, N(NowRule.Xg, "0.00"), Text, "x"); Fig(c.Key, N(NowRule.Key, "0"), Text, "k"); Fig(c.Lost, N(NowRule.Lost, "0"), Text, "l");
            string s = OppoRule.Said(says.GetValueOrDefault(m), c.OutW, Math.Min(14, rh * 0.42f)); a.Add(new Bx { X = c.Out, Y = mid - 11, W = c.OutW + 4, H = 22, Text = s == "" ? "\u2013" : s, Size = Shrunk(s, c.OutW, Math.Min(14, rh * 0.42f)), Ink = s == "" ? Dim : Tag, Live = no + "o" });
            for (int k = 0; k < 4; k++) Field(a, c.Set + k * (c.SetW + 6), mid, c.SetW, FieldH(rh), m, k, $"set:{f.Men.IndexOf(m)}:{k}");
        }
        return t;
    }

    // ---- on their bench ------------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Bench(OppoFacts f, float w, float h)
    {
        var g = new Frame(f, w, h); var l = f.Bench.ToList(); var t = new Bx { Key = "bench", X = g.MidX, Y = g.BenchY, W = g.MidW, H = l.Count == 0 ? 0 : BenchHead + g.Lines * g.BenchH }; if (l.Count == 0) return t;
        t.Add(new Bx { W = g.MidW, H = 1, Fill = Line }); MatchNowPlan.Head(t, 0, 10, g.MidW, "On their bench", "Set now for when one comes on"); float rh = g.BenchH, mid = rh / 2;
        for (int i = 0; i < Math.Min(2, l.Count); i++) { var c = Half(g.MidW, i); for (int k = 0; k < 4; k++) { string s = k == 0 ? "Marking" : OppoRule.Kinds[k].Head; Head(t, s, c.X + c.SetX + k * (c.SetW + 6), c.SetW, -1, BenchHead - 21); } }
        for (int i = 0; i < l.Count; i++)
        {
            var m = l[i]; var c = Half(g.MidW, i); string id = m.M?.Id; var r = t.Add(new Bx { X = c.X - 4, Y = BenchHead + i / 2 * rh, W = c.W + 8, H = rh, Do = id != null ? "man:" + id : null, Lit = id != null }); r.Add(new Bx { W = r.W, H = rh - 1, Fill = Even, FillA = i / 2 % 2 == 0 ? 0.85f : 0 });
            if (m.Who.Ref != null) r.Add(new Bx { X = 6, Y = mid - 11, W = Sheet.FaceIcon, H = 22, Icon = m.Who }); float room = c.Name - 2; r.Add(new Bx { X = 28, Y = mid - 11, W = room + 4, H = 22, Text = m.Says, Size = Shrunk(m.Says, room, Math.Min(15, rh * 0.45f), true), Ink = Text, Bold = true });
            for (int k = 0; k < 4; k++) Field(r, 4 + c.SetX + k * (c.SetW + 6), mid, c.SetW, FieldH(rh), m, k, $"set:{f.Men.IndexOf(m)}:{k}");
        }
        return t;
    }

    // ---- the advice -----------------------------------------------------------------------------------------------------------------------------------------------------

    private static float TipsH(float h) => h - Foot - SeasonH;

    private static Bx Tips(OppoFacts f, float w, float h)
    {
        var g = new Frame(f, w, h); float rw = g.RightW, all = TipsH(h) - 8; var t = new Bx { Key = "tips", X = g.RightX, W = rw, H = all }; int n = f.Tips.Count, open = OppoRule.Open(f); string who = f.Adviser == "" ? "" : n == 0 ? "From " + f.Adviser : $"{n} from {f.Adviser}"; MatchNowPlan.Head(t, 0, 14, rw, "Advice", MatchNowPlan.Caps("Advice") + Sheet.Wide(who, 13) * 1.04f + 30 < rw ? who : "", "who");
        bool some = f.Men.Exists(m => m.Any); float room = all - Top - ButtonsH, foot = Top;
        if (n == 0) { foot = Top + 30; t.Add(new Bx { Y = Top + 2, W = rw, H = 24, Text = f.Told ? "No advice on these players at the moment." : "", Size = 14, Ink = Mute }); }
        else
        {
            const float say = 45; float free = rw - say - 74, sure = free * 0.95f, even = Math.Min(50, room / n), row = 0; var texts = f.Tips.Select(x => OppoRule.Short(x.Said, x.Man?.Says ?? "")).ToList(); float Fits(string s, float high) { float z = 15; while (z > 11 && ReportPlan.High(ReportPlan.Lines(s, z, sure), z) > high) z -= 0.5f; return z; }
            // in the largest print they all have room in; the list scrolls only where the smallest is too large
            for (float z = 15; z >= 11; z -= 0.5f) { row = Math.Max(Math.Max(34, even), texts.Max(s => ReportPlan.High(ReportPlan.Lines(s, z, sure), z)) + 4); if (row * n <= room + 1 && row <= 66) break; }
            bool scrolls = row * n > room + 1; foot = Top + (scrolls ? room : row * n);
            var into = scrolls ? t.Add(new Bx { Y = Top, W = rw, H = room, Scrolls = true, Sig = "tips" }) : t; float y0 = scrolls ? 0 : Top, wide = scrolls ? rw - 14 : rw, face = Math.Min(34, row - 6);
            for (int i = 0; i < n; i++)
            {
                var x = f.Tips[i]; string id = x.Man?.M?.Id; bool done = x.Done; var r = into.Add(new Bx { Y = y0 + i * row, W = wide, H = row, Do = id != null ? "man:" + id : null, Lit = id != null }); if (i < n - 1 || !scrolls) r.Add(new Bx { Y = row - 1, W = wide, H = 1, Fill = Line });
                r.Add(new Bx { X = 17 - face / 2, Y = (row - face) / 2, W = face, H = face, Face = x.Man?.Who ?? x.P }); float z = Fits(texts[i], row - 2), high = ReportPlan.High(ReportPlan.Lines(texts[i], z, sure), z);
                r.Add(new Bx { X = say, Y = (row - high) / 2, W = free, H = high, Text = texts[i], Size = z, Ink = done ? Soft : Sheet.White, Wrap = true });
                if (done) r.Add(new Bx { X = wide - 38, Y = row / 2 - 7, W = 17, H = 14, Sig = "ok", Draw = p => p.Path(new[] { 1.5f, 7, 6.5f, 12, 15.5f, 2 }, MatchNowPlan.Up, 1, 2.2f) });
                else MatchNowPlan.Button(r, wide - 60, row / 2 - 15, "Do it", x.Left ? null : "tip:" + i, false, 58);
            }
        }
        string left = open == 0 ? "Do all of it" : open == n ? open == 1 ? "Do it" : $"Do all {open}" : open == 1 ? "Do the one that is left" : $"Do all {open} that are left"; float at = n == 0 ? 0 : MatchNowPlan.Button(t, 0, foot + 14, left, open > 0 ? "tips" : null, true) + 10;
        MatchNowPlan.Button(t, at, foot + 14, "Clear all instructions", some ? "clear" : null); return t;
    }

    private static Bx Season(OppoFacts f, float w, float h)
    {
        var g = new Frame(f, w, h); float rw = g.RightW; var t = new Bx { Key = "season", X = g.RightX, Y = TipsH(h), W = rw, H = SeasonH }; t.Add(new Bx { W = rw, H = 1, Fill = Line }); string team = Their(f); MatchNowPlan.Head(t, 0, 12, rw, "This season", MatchNowPlan.Caps("This season") + Sheet.Wide(team, 13) * 1.04f + 30 < rw ? team : "", "team");
        for (int k = 0; k < 3; k++)
        {
            string s = !f.BestIn[k] ? "" : f.Best[k].Count == 0 ? "Nobody yet" : string.Join(", ", f.Best[k].Take(3).Select(x => $"{x.Who} {x.Of}")); float y = 44 + k * 32, room = rw - 142; s = ShapeRule.Within(s, room - 4, 11.5f); t.Add(new Bx { Y = y, W = 140, H = 24, Text = OppoRule.Bests[k].Name, Size = 14.5f, Ink = Mute });
            t.Add(new Bx { X = 142, Y = y, W = room, H = 24, Text = s, Size = Shrunk(s, room - 4, 14.5f), Ink = f.Best[k].Count == 0 ? Mute : Text });
        }
        return t;
    }
}
