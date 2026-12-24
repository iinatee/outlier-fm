using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Beside a highlight (Nathan 24 Dec 2026 15:42, on the drawing: "Is the first during a highlight? ... then I like it"): one panel at each side of the match,
// each with tabs and a way to put it aside. They are the page's own panels (MatchGrid.Draw) drawn into a column, so a figure looks the same in both.
// Left: your shape, your instructions, the other side. Right: the match, your team, the maps, the table, the other grounds. MatchNow puts them there.
internal static partial class MatchGrid
{
    internal const float SideW = 470, TabH = 36, HidW = 40, HidH = 36;
    internal static readonly string[] LeftTabs = { "shape", "set", "them" }, RightTabs = { "match", "us", "maps", "table", "scores" };

    // Where it lies on the page: as high as the page, or put aside a small tab in the corner
    internal static (float X, float Y, float W, float H) SideAt(GridState g, bool left, float w, float h) { bool hid = left ? g.HideLeft : g.HideRight; float sw = hid ? HidW : SideW, sh = hid ? HidH : h - Top - Foot; return (left ? Side : w - Side - sw, Top, sw, sh); }

    internal static string Tab(StageFacts f, string tab) => tab switch { "shape" => "Shape", "set" => "Instructions", "them" => f.Now.Of(!f.Now.OursHome).Short, "match" => "Match", "us" => f.Now.Of(f.Now.OursHome).Short, "maps" => "Maps", "table" => "Table", _ => "Scores" };

    internal static Bx SidePage(StageFacts f, bool left, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var g = f.Grid; string key = left ? "left" : "right", on = left ? g.Left : g.Right; bool ours = f.Now.OursHome;
        if (left ? g.HideLeft : g.HideRight) { var s = Panel(page, key, 0, 0, w, h); s.Do = "hide:" + key; s.Lit = true; s.TipTitle = left ? "Show tactics" : "Show the match"; s.Tip = new(); Aside(s, (w - 2 - 20) / 2, (h - 2 - 16) / 2, left, false, Ink); return page; }
        var t = Panel(page, key, 0, 0, w, h); float iw = w - 2, ih = h - 2; t.Do = "side"; var tabs = left ? LeftTabs : RightTabs; float x = 0, room = iw - 42; var names = tabs.Select(q => Tab(f, q)).ToArray(); float z = 14.5f, pad = 26; while (z > 11.5f && names.Sum(n => Wide(n, z) + pad) > room) { z -= 0.5f; pad -= 2; }
        if (names.Sum(n => Wide(n, z) + pad) > room) for (int i = 0; i < names.Length; i++) if (tabs[i] is "us" or "them") names[i] = tabs[i] == "us" ? "Us" : "Them";
        for (int i = 0; i < tabs.Length; i++) { float tw = R(Wide(names[i], z) + pad); bool lit = tabs[i] == on; var b = t.Add(new Bx { X = x, W = tw, H = TabH, Do = "tab:" + tabs[i], Lit = true, Fill = lit ? Field : Back, FillA = lit ? 0.55f : 0 }); if (lit) b.Add(new Bx { Y = TabH - 2, W = tw, H = 2, Fill = 0x7FA9D6 }); T(b, 0, 17 - z * 0.72f, tw, names[i], z, lit ? White : Soft, false, 0); x += tw; }
        var hide = t.Add(new Bx { X = iw - 40, W = 40, H = TabH, Do = "hide:" + key, Lit = true, TipTitle = "Hide this panel", Tip = new() }); Aside(hide, 10, (TabH - 16) / 2, left, true, Soft); Hr(t, 0, TabH, iw);
        float top = TabH + 2, high = ih - top; if (g.Menu != "" && MenuIn(f, left, w, h) is { } menu) page.Add(menu);
        switch (on)
        {
            case "shape": Pitch(t, f, top, iw, high); break;
            case "set": Told(t, f, top, iw, high); break;
            case "them": Club(t, f, !ours, top, iw, high); break;
            case "us": Club(t, f, ours, top, iw, high); break;
            case "match": { float mom = R(high * 0.215f), st = R(high * 0.46f); Put(t, f, "mom", 0, top, iw, mom); Put(t, f, "stats", 0, top + mom, iw, st); Put(t, f, "events", 0, top + mom + st, iw, high - mom - st); break; }
            case "maps": { const float hh = 34; float cw = iw / 2, rh = (high - hh) / 3; foreach (bool home in new[] { true, false }) { float cx = home ? 0 : cw; var team = f.Now.Of(home).Team; Crest(t, cx + 12, top + hh / 2, 20, team); Club(t, cx + 40, top + hh / 2, cw - 50, team, 15, White); int i = 0; foreach (string q in new[] { "shots", "heat", "net" }) Put(t, f, (home ? "h" : "a") + q, cx, top + hh + rh * i++, cw, rh); } Hr(t, 0, top + hh - 1, iw); break; }
            case "table": Put(t, f, "table", 0, top, iw, high); break;
            default: { int n = Math.Max(3, f.Now.Scores.Count); float sh = Math.Min(high * 0.62f, HeadH + n * 26 + 10); Put(t, f, "scores", 0, top, iw, sh); Put(t, f, "best", 0, top + sh, iw, high - sh); break; }
        }
        return page;
    }

    // The sign that puts a panel aside and brings it back (Nathan 24 Dec 16:21, with a picture of it: "Use a variant of this icon instead of stating 'hide'"):
    // a window with its panel at the side this one is on, filled while the panel is there
    private static void Aside(Bx t, float x, float y, bool left, bool open, uint c)
    {
        t.Add(new Bx { X = x, Y = y, W = 20, H = 16, Sig = $"aside{left}{open}", Draw = p => { p.Path(new[] { 3.5f, 1f, 16.5f, 1f, 18.2f, 1.8f, 19f, 3.5f, 19f, 12.5f, 18.2f, 14.2f, 16.5f, 15f, 3.5f, 15f, 1.8f, 14.2f, 1f, 12.5f, 1f, 3.5f, 1.8f, 1.8f }, c, 1, 1.5f, true); if (open) p.Rect(left ? 3.5f : 12.5f, 3.5f, 4, 9, c, 1); else p.Line(left ? 6 : 14, 4, left ? 6 : 14, 12, c, 1, 1.5f); } });
    }

    // One of the page's panels as a part of this one: without its ground and edge, its names for what changes set apart from the others'
    private static void Put(Bx t, StageFacts f, string key, float x, float y, float w, float h)
    {
        var s = new Bx { W = w, H = h }; Draw(s, f, key, 0, 0, w, h); var p = s.Kids[^1]; p.Key = null; p.X = x; p.Y = y; p.Fill = p.Edge = null; Apart(p, key + " "); t.Add(p);
    }
    private static void Apart(Bx b, string pre) { if (b.Live != null) b.Live = pre + b.Live; if (b.Kids != null) foreach (var k in b.Kids) Apart(k, pre); }

    // One club: its table and its four pitches
    private static void Club(Bx t, StageFacts f, bool home, float y, float w, float h)
    {
        string c = home ? "h" : "a"; float th = R(h * 0.455f), ph = (h - th) / 2, pw = w / 2; Put(t, f, c + "team", 0, y, w, th); Hr(t, 0, y + th, w);
        int i = 0; foreach (string q in new[] { "shape", "net", "shots", "heat" }) { Put(t, f, c + q, i % 2 * pw, y + th + i / 2 * ph, pw, ph); i++; }
    }

    // ---- your shape: as the pitch on Tactics shows it --------------------------------------------------------------------------------------------------------------

    private static readonly float[] Down = { 0.925f, 0.785f, 0.64f, 0.59f, 0.45f, 0.275f, 0.10f };
    private static void Pitch(Bx t, StageFacts f, float y, float w, float h)
    {
        const float dug = 150, foot = 44; float gx = 10, gy = y + 6, gw = w - 20, gh = h - dug - foot - 8; var s = f.Now.Of(f.Now.OursHome);
        var b = t.Add(new Bx { X = gx, Y = gy, W = gw, H = gh, Sig = "upright" }); b.Draw = p => { const int n = 12; for (int i = 0; i < n; i++) p.Rect(0, gh * i / n, gw, gh / n + 0.6f, i % 2 == 0 ? 0x1C4236u : 0x1A3E33u, 1); Upright(p, gw, gh); };
        var men = s.Men.Where(m => Spots.Line(m.Pos).Row >= 0).ToList(); var at = Spots.Place(men.Select(m => m.Pos).ToList()); const float cw = 84, face = 34, high = 74;
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; bool open = f.Grid.Open == "man:" + m.Id; float cx = Math.Clamp(at[i].X * gw, cw / 2 + 1, gw - cw / 2 - 1), cy = Math.Clamp(Down[Spots.Line(m.Pos).Row] * gh, high / 2 + 1, gh - high / 2 - 1); var c = b.Add(new Bx { X = R(cx - cw / 2), Y = R(cy - high / 2), W = cw, H = high, Do = "man:" + m.Id, Lit = true, Round = 4 });
            c.Add(new Bx { X = (cw - face) / 2, W = face, H = face, Fill = 0x223041, Edge = 0x0B1016, Round = face / 2 }); c.Add(new Bx { X = (cw - face) / 2 + 2, Y = 1, W = face - 4, H = face - 3, Face = m.P });
            var l = c.Add(new Bx { Y = 30, W = cw, H = 19, Fill = Tone(m.Pos) }); T(l, 0, 0, cw, m.Role != "" ? m.Role : NowRule.Place(m.Pos), 13, White, false, 0).Live = "at" + m.No; var q = c.Add(new Bx { Y = 49, W = cw, H = 21, Fill = open ? Field : 0x0A0D11 }); string name = m.Says; if (HomePlan.Slim(name, 12) > cw - 8) name = MatchStage.Brief(name); float z = 15; while (z > 9 && HomePlan.Slim(name, z) * 1.03f + 2 > cw - 6) z -= 0.5f; q.Add(new Bx { X = 3, Y = R(10 - z * 0.68f), W = cw - 6, H = R(z * 1.4f), Text = name, Size = z, Ink = White, Bold = true, Narrow = true, Align = 0 });
            if (m.Fit > 0) { float v = (float)Math.Min(100, m.Fit); c.Add(new Bx { Y = 70, W = cw, H = 3, Fill = 0x2B3846 }); c.Add(new Bx { Y = 70, W = cw * v / 100, H = 3, Fill = Condition(v), Live = "fit" + m.No }); }
        }
        if (men.Count == 0) { b.Add(new Bx { X = gw / 2 - 96, Y = gh / 2 - 13, W = 192, H = 26, Fill = Back, FillA = 0.7f, Round = 4 }); T(b, 0, gh / 2 - 9.5f, gw, "Reading the match", Body, Ink, false, 0); }
        Put(t, f, "advice", 0, y + h - foot - dug, w, dug); float by = y + h - foot, bx = 12; Hr(t, 0, by, w); Waiting(t, f, bx, by + 8, w);
    }
    // Undo and Confirm while something waits, and the way to the whole page
    private static void Waiting(Bx t, StageFacts f, float x, float y, float w)
    {
        x = Press(t, x, y, "Undo", f.Waits ? "undo" : null); x = Press(t, x, y, "Confirm Changes", f.Waits ? "confirm" : null, true); float tw = Wide("Tactics", 14) + 22; Press(t, w - 12 - tw, y, "Tactics", "tactics", false, 28, tw); if (f.Waits && f.Waiting != "") ReportPlan.Fit(t, x + 4, y + 4, w - 12 - tw - x - 10, ShapeRule.Within(f.Waiting, w - 12 - tw - x - 10, 12), 13, Soft);
    }
    private static void Upright(IPen p, float w, float h)
    {
        const uint c = 0xFFFFFF; const float a = 0.4f, l = 1.1f; float X(float m) => m / 68 * w; float Y(float m) => m / 105 * h; void Box(float x, float y, float bw, float bh) => p.Path(new[] { x, y, x + bw, y, x + bw, y + bh, x, y + bh, x, y }, c, a, l);
        Box(2, 2, w - 4, h - 4); p.Line(2, h / 2, w - 2, h / 2, c, a, l); p.Ring(w / 2, h / 2, X(9.15f), c, a, l); foreach (bool up in new[] { true, false }) { float big = Y(16.5f), small = Y(5.5f); Box(X(13.84f), up ? 2 : h - 2 - big, X(40.3f), big); Box(X(24.84f), up ? 2 : h - 2 - small, X(18.3f), small); }
    }

    // ---- your instructions ----------------------------------------------------------------------------------------------------------------------------------------

    internal const uint InInk = 0x7FD6C6, OutInk = 0xE9B07F, InFill = 0x1F5F57, OutFill = 0x7A4E2C;
    private static float FieldW(float w) => Math.Clamp(R(w - 178), 130, 174);
    // Every instruction of one side of the game under the names of its groups, each with a field that opens its choices
    internal static void Column(Bx t, StageFacts f, bool ball, float y, float w, float rh)
    {
        string group = ""; float at = y; bool any = f.Set.Count == SetRule.All.Length; float pw = FieldW(w);
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var a = SetRule.All[i]; if (a.In != ball) continue; if (a.Group != group) { group = a.Group; T(t, 12, at + rh / 2 - 9.5f, w - 24, group, 14, ball ? InInk : OutInk); at += rh; }
            var l = any ? f.Set[i] : null; string said = l == null ? "" : SetRule.Said(i, l); ReportPlan.Fit(t, 12, at + rh / 2 - 9.5f, (w - pw - 26) * 0.96f, a.Name, Body, Ink); float fh = Math.Min(24, rh - 2);
            var b = t.Add(new Bx { X = w - 12 - pw, Y = R(at + (rh - fh) / 2), W = pw, H = fh, Fill = l is { New: true } ? Field : 0x1F2B39, Edge = l is { New: true } ? 0x9CC3EEu : 0x42556B, Round = 4, Do = l is { Can: true } ? "ins:" + i : null, Lit = l is { Can: true } });
            ReportPlan.Fit(b, 9, fh / 2 - 10.4f, pw - 38, said == "" ? "-" : said, Body, said == "" ? Nought : l.New ? White : SetRule.Plain(said) ? Soft : ball ? InInk : OutInk).Live = "ins" + i; Chevron(b, pw - 21, fh / 2 - 4, l is { Can: true } ? Ink : Nought); at += rh;
        }
    }
    private static readonly int Groups = SetRule.All.Where(a => a.In).Select(a => a.Group).Distinct().Count() + SetRule.All.Count(a => a.In);       // lines of the longer column
    internal static float RowOf(float room) => Math.Min(28, room / Groups);
    // where the field of an instruction stands in its column
    internal static (float X, float Y, float W, float H) FieldAt(int i, float y, float w, float rh)
    {
        string group = ""; float at = y, pw = FieldW(w); for (int k = 0; k <= i; k++) { var a = SetRule.All[k]; if (a.In != SetRule.All[i].In) continue; if (a.Group != group) { group = a.Group; at += rh; } if (k < i) at += rh; } return (w - 12 - pw, at, pw, rh);
    }
    private const float SegH = 42;
    private static void Told(Bx t, StageFacts f, float y, float w, float h)
    {
        const float foot = 44; float half = (w - 24) / 2; foreach (bool ball in new[] { true, false }) { bool on = f.Grid.Out != ball; var b = t.Add(new Bx { X = ball ? 12 : 12 + half, Y = y + 7, W = half, H = 28, Do = ball ? "phase:in" : "phase:out", Lit = true, Fill = on ? ball ? InFill : OutFill : 0x1F2B39, Round = 4 }); T(b, 0, 3.5f, half, ball ? "In Possession" : "Out of Possession", 14, on ? White : Soft, false, 0); }
        Column(t, f, !f.Grid.Out, y + SegH, w, RowOf(h - SegH - foot - 4)); float by = y + h - foot; Hr(t, 0, by, w); Waiting(t, f, 12, by + 8, w);
    }

    // The list that is open on one of them: a table's figures or an instruction's choices
    private static Bx MenuIn(StageFacts f, bool left, float w, float h)
    {
        var g = f.Grid; float top = TabH + 3, high = h - 2 - TabH - 2; bool ours = f.Now.OursHome, home = left ? !ours : ours; if (g.Menu == (home ? "hteam" : "ateam") && (left ? g.Left == "them" : g.Right == "us")) return Lists(w, h, w - 190, top + 36, 180, Sets.Select(s => s.Name).ToList(), g.Set[home ? 0 : 1], $"set:{(home ? 0 : 1)}:");
        if (!left || g.Left != "set" || Ins(f) is not { } i || SetRule.All[i].In == g.Out) return null; var (x, y, fw, fh) = FieldAt(i, top + SegH, w - 2, RowOf(high - SegH - 48)); return Lists(w, h, x, y + fh, fw, SetRule.Choices(i, f.Set[i]), f.Set[i].At, $"choose:{i}:", fh);
    }
    internal static int? Ins(StageFacts f) => f.Grid.Menu.StartsWith("ins:", StringComparison.Ordinal) && int.TryParse(f.Grid.Menu[4..], out int i) && i >= 0 && i < f.Set.Count ? i : null;
}
