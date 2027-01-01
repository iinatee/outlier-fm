using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Beside a highlight (owner 24 Dec 2026 15:42, on the drawing: "Is the first during a highlight? ... then I like it"): one panel at each side of the match,
// each with tabs and a way to put it aside. They are the page's own panels (MatchGrid.Draw) drawn into a column, so a figure looks the same in both.
// Left: your shape, your instructions, the other side. Right: the match, your team, the maps, the table, the other grounds. MatchNow puts them there.
internal static partial class MatchGrid
{
    internal const float SideW = 436;
    internal static readonly string[] LeftTabs = { "shape", "set", "them" }, RightTabs = { "match", "us", "maps", "table", "scores" };

    // Where it lies on the page: its rail always in the same corner, the panel beside it as high as what it says
    internal static (float X, float Y, float W, float H) SideAt(StageFacts f, bool left, float w, float h) { bool hid = left ? f.Grid.HideLeft : f.Grid.HideRight; float sw = hid ? RailW : RailW + RailGap + SideW, sh = hid ? RailH(left) : Math.Max(RailH(left), Needed(f, left, h - Top - Foot)); return (left ? Side : w - Side - sw, Top, sw, sh); }
    private const float Foots = 44, SegH = 42, Dug = 150;
    private static float Needed(StageFacts f, bool left, float most)
    {
        var n = f.Now; return R(Math.Min(most, (left ? f.Grid.Left : f.Grid.Right) switch
        {
            "shape" => 738, "set" => 2 + SegH + GroupsH(!f.Grid.Out, GroupsRow(!f.Grid.Out, most - 2 - SegH - Foots)) + Foots, "match" => 2 + 148 + 290 + HeadH + Math.Max(2, n.Events.Count(e => e.Minute >= 0)) * 29 + 12, "table" => 2 + HeadH + 22 + Math.Max(4, n.Table.Count) * 28 + 6, "scores" => 2 + Grounds(f) + HeadH + 6 * 31 + 6, _ => most
        }));
    }
    private static float Grounds(StageFacts f) => HeadH + Math.Max(3, f.Now.Scores.Count) * 25 + 10;

    internal static Bx SidePage(StageFacts f, bool left, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var g = f.Grid; string on = left ? g.Left : g.Right; bool ours = f.Now.OursHome, hid = left ? g.HideLeft : g.HideRight; var rail = Rail(f, left, hid ? "" : on); rail.X = left ? 0 : w - RailW; page.Add(rail); if (hid) return page;
        float ph = Needed(f, left, Math.Max(h, 1)), iw = SideW - 2, high = ph - 2, off = left ? RailW + RailGap : 0; const float shut = 30; var side = new Bx { W = SideW, H = ph }; var t = Panel(side, "ground", 0, 0, SideW, ph); t.FillA = 0.92f; t.Do = "side"; if (g.Menu != "" && MenuIn(f, left, SideW, ph) is { } menu) side.Add(menu);
        switch (on)
        {
            case "shape": Head(t, 0, iw - shut, "Your formation", f.Now.Of(ours).Shape); Pitch(side, t, f, HeadH - 4, iw, high - HeadH + 4); break;
            case "set": Told(t, f, 0, iw, high, shut); break;
            case "them": Club(side, f, !ours, 0, iw, high, shut); break;
            case "us": Club(side, f, ours, 0, iw, high, shut); break;
            case "match": { Put(side, f, "mom", 0, 0, iw - shut, 148); Put(side, f, "stats", 0, 148, iw, 290); Put(side, f, "events", 0, 438, iw, high - 438); break; }
            case "maps": { const float hh = 34; float cw = iw / 2, rh = (high - hh) / 3; foreach (bool home in new[] { true, false }) { float cx = home ? 0 : cw; var team = f.Now.Of(home).Team; Crest(t, cx + 12, hh / 2, 20, team); Club(t, cx + 40, hh / 2, cw - 50 - (home ? 0 : shut - 4), team, 15, White); int i = 0; foreach (string q in new[] { "shots", "heat", "net" }) Put(side, f, (home ? "h" : "a") + q, cx, hh + rh * i++, cw, rh); } Hr(t, 0, hh - 1, iw); break; }
            case "table": Put(side, f, "table", 0, 0, iw, high); Clear(side.Kids[^1], shut); break;
            default: { float sh = Math.Min(high - HeadH - 90, Grounds(f)); Put(side, f, "scores", 0, 0, iw, sh); Clear(side.Kids[^1], shut); Put(side, f, "best", 0, sh, iw, high - sh); break; }
        }
        // the arrow that puts it away, always in its upper right corner; the rail does the same
        var c = side.Add(new Bx { Key = "shut", X = SideW - 34, Y = 5, W = 25, H = 25, Do = left ? "hide:left" : "hide:right", Lit = true, Round = 4, TipTitle = "Close", Tip = new() }); c.Add(new Bx { X = left ? 7 : 8, Y = 6, W = 10, H = 13, Sig = left ? "<" : ">", Draw = p => p.Path(left ? new[] { 8f, 1f, 2f, 6.5f, 8f, 12f } : new[] { 2f, 1f, 8f, 6.5f, 2f, 12f }, Soft, 1, 1.7f) });
        if (side.Kids.Find(k => k.Key == "menu") is { } m) { side.Kids.Remove(m); side.Kids.Add(m); } foreach (var k in side.Kids) { k.X += off; page.Add(k); } return page;
    }
    // The grey line at the right of a heading makes room for the arrow
    private static void Clear(Bx t, float by) { foreach (var k in t.Kids) if (k.Live?.StartsWith("aside ", StringComparison.Ordinal) == true) { k.W -= by; string s = k.Text; float z = k.Size; while (z > 10.5f && Wide(s, z) > k.W) z -= 0.5f; if (Wide(s, z) > k.W) s = ReportPlan.Within(s, z, k.W, 1); (k.Text, k.Size) = (s, z); } }

    // One of the page's panels in this one: a tile of its own without ground and edge, so that a new figure makes no more than it again
    private static void Put(Bx page, StageFacts f, string key, float x, float y, float w, float h)
    {
        Draw(page, f, key, x + 1, y + 1, w, h); var p = page.Kids[^1]; p.Key = "s-" + key; p.Fill = p.Edge = null;
    }

    // One club: its table and its four pitches
    private static void Club(Bx page, StageFacts f, bool home, float y, float w, float h, float spare)
    {
        string c = home ? "h" : "a"; float th = R(h * 0.455f), ph = (h - th) / 2, pw = w / 2; Team(page, f, c + "team", home, 1, y + 1, w, th, spare: spare); page.Kids[^1].Key = "s-" + c + "team"; page.Kids[^1].Fill = page.Kids[^1].Edge = null; page.Kids[^1].Add(new Bx { Y = th - 1, W = w, H = 1, Fill = Rule });
        int i = 0; foreach (string q in new[] { "shape", "net", "shots", "heat" }) { Put(page, f, c + q, i % 2 * pw, y + th + i / 2 * ph, pw, ph); i++; }
    }

    // ---- your shape: as the pitch on Tactics shows it --------------------------------------------------------------------------------------------------------------

    private static readonly float[] Down = { 0.925f, 0.785f, 0.64f, 0.59f, 0.45f, 0.275f, 0.10f };
    private static void Pitch(Bx page, Bx t, StageFacts f, float y, float w, float h)
    {
        const float dug = Dug, foot = Foots; float gx = 10, gy = y + 6, gw = w - 20, gh = h - dug - foot - 8; var s = f.Now.Of(f.Now.OursHome);
        var b = t.Add(new Bx { X = gx, Y = gy, W = gw, H = gh, Sig = "upright" }); b.Draw = p => { const int n = 12; for (int i = 0; i < n; i++) p.Rect(0, gh * i / n, gw, gh / n + 0.6f, i % 2 == 0 ? 0x1C4236u : 0x1A3E33u, 1); Upright(p, gw, gh); };
        var men = s.Men.Where(m => Spots.Line(m.Pos).Row >= 0).ToList(); var at = Spots.Place(men.Select(m => m.Pos).ToList()); const float cw = 84, face = 34, high = 74;
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; bool open = f.Grid.Open == "man:" + m.Id; float cx = Math.Clamp(at[i].X * gw, cw / 2 + 1, gw - cw / 2 - 1), cy = Math.Clamp(Down[Spots.Line(m.Pos).Row] * gh, high / 2 + 1, gh - high / 2 - 1); var c = b.Add(new Bx { X = R(cx - cw / 2), Y = R(cy - high / 2), W = cw, H = high, Do = "man:" + m.Id, Lit = true, Round = 4 });
            c.Add(new Bx { X = (cw - face) / 2, W = face, H = face, Fill = Olr.Lifted, Edge = Olr.Deep, Round = face / 2 }); c.Add(new Bx { X = (cw - face) / 2 + 2, Y = 1, W = face - 4, H = face - 3, Face = m.P });
            var l = c.Add(new Bx { Y = 30, W = cw, H = 19, Fill = Tone(m.Pos) }); T(l, 0, 0, cw, m.Role != "" ? m.Role : NowRule.Place(m.Pos), 13, White, false, 0).Live = "at" + m.No; var q = c.Add(new Bx { Y = 49, W = cw, H = 21, Fill = open ? Field : Olr.Deep }); string name = m.Says; if (HomePlan.Slim(name, 12) > cw - 8) name = MatchStage.Brief(name); float z = 15; while (z > 9 && HomePlan.Slim(name, z) * 1.03f + 2 > cw - 6) z -= 0.5f; q.Add(new Bx { X = 3, Y = R(10 - z * 0.68f), W = cw - 6, H = R(z * 1.4f), Text = name, Size = z, Ink = White, Bold = true, Narrow = true, Align = 0 });
            if (m.Fit > 0) { float v = (float)Math.Min(100, m.Fit); c.Add(new Bx { Y = 70, W = cw, H = 3, Fill = Olr.Rule }); c.Add(new Bx { Y = 70, W = cw * v / 100, H = 3, Fill = Condition(v), Live = "fit" + m.No }); }
        }
        if (men.Count == 0) { b.Add(new Bx { X = gw / 2 - 96, Y = gh / 2 - 13, W = 192, H = 26, Fill = Back, FillA = 0.7f, Round = 4 }); T(b, 0, gh / 2 - 9.5f, gw, "Loading", Body, Ink, false, 0); }
        Put(page, f, "advice", 0, y + h - foot - dug, w, dug); float by = y + h - foot, bx = 12; Hr(t, 0, by, w); Waiting(t, f, bx, by + 8, w);
    }
    // While the match runs FM takes every change by itself at the next break in play: there is nothing to confirm here, only to take back. And the way to the whole page
    private static void Waiting(Bx t, StageFacts f, float x, float y, float w)
    {
        x = Press(t, x, y, "Undo", f.Waits ? "undo" : null); float tw = Wide("Tactics", 14) + 22; Press(t, w - 12 - tw, y, "Tactics", "tactics", false, 28, tw); if (f.Waits) { float room = w - 12 - tw - x - 10; ReportPlan.Fit(t, x + 4, y + 4, room, f.Waiting != "" && Wide(f.Waiting, 12) <= room ? f.Waiting : "Applied at the next stoppage", 13, Soft); }
    }
    private static void Upright(IPen p, float w, float h)
    {
        const uint c = Olr.White; const float a = 0.4f, l = 1.1f; float X(float m) => m / 68 * w; float Y(float m) => m / 105 * h; void Box(float x, float y, float bw, float bh) => p.Path(new[] { x, y, x + bw, y, x + bw, y + bh, x, y + bh, x, y }, c, a, l);
        Box(2, 2, w - 4, h - 4); p.Line(2, h / 2, w - 2, h / 2, c, a, l); p.Ring(w / 2, h / 2, X(9.15f), c, a, l); foreach (bool up in new[] { true, false }) { float big = Y(16.5f), small = Y(5.5f); Box(X(13.84f), up ? 2 : h - 2 - big, X(40.3f), big); Box(X(24.84f), up ? 2 : h - 2 - small, X(18.3f), small); }
    }

    // ---- your instructions ----------------------------------------------------------------------------------------------------------------------------------------

    internal const uint InInk = 0x7FD6C6, OutInk = 0xE9B07F, InFill = 0x1F5F57, OutFill = 0x7A4E2C;
    private static float FieldW(float w) => Math.Clamp(R(w - 172), 136, 174);
    // Every instruction of one side of the game under the names of its groups, each with a field that opens its choices
    internal static void Column(Bx t, StageFacts f, bool ball, float y, float w, float rh)
    {
        string group = ""; float at = y; bool any = f.Set.Count == SetRule.All.Length; float pw = FieldW(w);
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var a = SetRule.All[i]; if (a.In != ball) continue; if (a.Group != group) { group = a.Group; T(t, 12, at + rh / 2 - 9.5f, w - 24, group, 14, Title); at += rh; }
            var l = any ? f.Set[i] : null; string said = l == null ? "" : SetRule.Said(i, l); ReportPlan.Fit(t, 12, at + rh / 2 - 9.5f, (w - pw - 26) * 0.96f, a.Name, Body, Ink); float fh = Math.Min(24, rh - 2);
            var b = t.Add(new Bx { X = w - 12 - pw, Y = R(at + (rh - fh) / 2), W = pw, H = fh, Fill = l is { New: true } ? Field : Olr.Bar, Edge = l is { New: true } ? Olr.Accent : Olr.EdgeStrong, Round = 4, Do = l is { Can: true } ? "ins:" + i : null, Lit = l is { Can: true } });
            int way = SetRule.Load(i, said); float vx = way != 0 ? 23 : 9; if (way != 0) Lean(b, 8, fh / 2 - 3, way); Steps(b, pw, fh, l, "step" + i + "-"); var v = ReportPlan.Fit(b, vx, fh / 2 - 12.4f, (pw - vx - 23) * 0.95f, said == "" ? "-" : said, Body, said == "" ? Nought : Told(said, way, l.New)); v.W = pw - vx - 23; v.Live = "ins" + i; Chevron(b, pw - 21, fh / 2 - 6, l is { Can: true } ? Ink : Nought); at += rh;
        }
    }
    private static readonly int Groups = SetRule.All.Where(a => a.In).Select(a => a.Group).Distinct().Count() + SetRule.All.Count(a => a.In);       // lines of the longer column
    internal static float RowOf(float room) => Math.Min(28, room / Groups);
    // where the field of an instruction stands in its column
    internal static (float X, float Y, float W, float H) FieldAt(int i, float y, float w, float rh)
    {
        string group = ""; float at = y, pw = FieldW(w); for (int k = 0; k <= i; k++) { var a = SetRule.All[k]; if (a.In != SetRule.All[i].In) continue; if (a.Group != group) { group = a.Group; at += rh; } if (k < i) at += rh; } return (w - 12 - pw, at, pw, rh);
    }
    private static void Told(Bx t, StageFacts f, float y, float w, float h, float spare)
    {
        float half = (w - 24 - spare) / 2; foreach (bool ball in new[] { true, false }) { bool on = f.Grid.Out != ball; var b = t.Add(new Bx { X = ball ? 8 : 8 + half, Y = y + 5, W = half, H = 28, Do = ball ? "phase:in" : "phase:out", Lit = true, Fill = on ? ball ? InFill : OutFill : Olr.Bar, Round = 4 }); T(b, 0, 3.5f, half, ball ? "In Possession" : "Out of Possession", 14, on ? White : Soft, false, 0); }
        Grouped(t, f, !f.Grid.Out, y + SegH, w, GroupsRow(!f.Grid.Out, h - SegH - Foots)); float by = y + h - Foots; Hr(t, 0, by, w); Waiting(t, f, 12, by + 8, w);
    }

    // The list that is open on one of them: a table's figures or an instruction's choices
    private static Bx MenuIn(StageFacts f, bool left, float w, float h)
    {
        var g = f.Grid; bool ours = f.Now.OursHome, home = left ? !ours : ours; if (g.Menu == (home ? "hteam" : "ateam") && (left ? g.Left == "them" : g.Right == "us")) return Lists(w, h, w - 220, 37, 180, Sets.Select(s => s.Name).ToList(), g.Set[home ? 0 : 1], $"set:{(home ? 0 : 1)}:");
        if (!left || g.Left != "set" || Ins(f) is not { } i || SetRule.All[i].In == g.Out) return null; var (x, y, fw, fh) = Order(i, SegH, w - 2, GroupsRow(!g.Out, h - 2 - SegH - Foots)); return Lists(w, h, x, y + fh + 2, fw, SetRule.Choices(i, f.Set[i]), f.Set[i].At, $"choose:{i}:", fh, SetRule.Loads(i, f.Set[i]));
    }
    internal static int? Ins(StageFacts f) => f.Grid.Menu.StartsWith("ins:", StringComparison.Ordinal) && int.TryParse(f.Grid.Menu[4..], out int i) && i >= 0 && i < f.Set.Count ? i : null;
}
