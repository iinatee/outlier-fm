using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The match page on one grid (owner 24 Dec 2026 15:00, on 0.22.0: "too far from the feel of the game ... overly cartoonish", "so zoomed in in comparison
// with the rest of the game", "I don't want to have to constantly change between windows"; 15:42: all of FM's own information and more, more of it at once;
// 15:52 "Build it as drawn": Fm Skin/screens/matchday-overhaul/v7). Seven columns, four rows: each side's table and four pitches at its own end, the match
// between them. Every panel has the same head, the same letters and the same lines, and stands by itself over the ground: no band across the top.
// The panels are drawn into any place given, so the same ones stand beside a highlight (MatchGridSide.cs) and beside Tactics (MatchGridShape.cs).
// The strip at the foot: MatchGridStrip.cs; one player: MatchGridMan.cs. MatchNow asks FM and puts it on the screen; [Views] MatchGrid = false: the page of 0.22.
// No Unity or FM types (pictures: tools/club-preview/MatchGrids.cs, pages "grid-").

// What has been chosen on it
internal sealed class GridState
{
    public readonly int[] Set = { 0, 0 };                                     // which figures each side's table shows (MatchGrid.Sets)
    // Another match: what was opened is shut, and a table left on the season is on the match again (owner 28 Dec 2026); the other choices stay
    internal void Begins() { Large = Stats = Scene = false; On = Full = 0; HideLeft = HideRight = true; Menu = Open = ""; Array.Clear(Pick); Array.Clear(Phase); for (int i = 0; i < Set.Length; i++) if (MatchGrid.Sets[Set[i]].Name == MatchGrid.OfSeason) Set[i] = 0; }
    public bool Scene, Drawn;       // the live match from the side of the stand (MatchGridLive.cs) is open; Drawn: what it needs of FM can be read, else Large stands in for it
    public bool Large, Stats; public float On, Full; public string Menu = "", Open = "", Left = "shape", Right = "match", Map = "heat"; public bool HideLeft = true, HideRight = true, Out, Roles; public readonly string[] Wide = { "", "" }; public readonly int[] Pick = { 0, 0 }, Phase = { 0, 0 }; public readonly string[] Second = { "net", "net" };      // Large: the live match over the three beside and under it; On: how far it has grown there, 0 to 1; Stats, Full: the same of the match stats, over those and the live match; HideLeft, HideRight: the panels beside a highlight are shut until he opens one (owner 26 Dec 2026, of 0.36: "These tables shouldn't appear by default"); Open: whose match is open ("man:0:9"); Wide: which of a side's pitches is opened large ("net"), nothing: none; Pick: who is chosen on it, by his number, 0 the whole team; Phase: which heat map (MatchWide.Phases); Out: the instructions beside a highlight: those out of possession; Roles: your table on Tactics shows roles, condition and mood
}

internal static partial class MatchGrid
{
    internal const float Side = 14, Gap = 10, Top = 8, Foot = 4, HeadH = 32, LeastW = 2100, LeastH = 700;
    // The least room across, in menu units, for any of the grid's pages over FM's screen. 21:9 has about 2,250 and seven columns; 16:9 has 1,680 and five (Slim). A wide screen whose
    // menus are set larger has fewer units, not another shape: it keeps the older page, as before there were five columns
    internal const float LeastScreen = 1900, LeastSlim = 1600; internal static bool Broad(float w, float h) => w >= LeastScreen || w >= LeastSlim && h > 0 && w / h < 2;
    // What the page is laid out in at the least, and how much smaller it may be drawn: five columns made smaller than this would count as a wide screen's
    internal static float NeedW(float wide) => Slim(wide) ? 1640 : LeastW; internal static float LeastK(float wide) => Slim(wide) ? 0.89f : 0.8f;
    internal const uint Back = Olr.Well, Edging = Olr.MainEdge, Rule = Olr.Lifted, Grey = Olr.Mute, Title = Olr.Accent, Ink = Olr.Text, Nought = Olr.Dim, Field = Olr.Main, Good = Olr.Good;
    internal const float BackA = 0.90f, Body = 13.5f;
    internal static float R(float v) => MathF.Round(v);

    internal static readonly string[] Parts = { "ground", "hteam", "ateam", "mom", "stats", "table", "hshape", "hnet", "live", "events", "ashape", "anet", "hshots", "hheat", "advice", "best", "scores", "ashots", "aheat", "said", "full" };

    // ---- the grid -----------------------------------------------------------------------------------------------------------------------------------------------

    // Small faces in front of the names, in the lists, on the formation pitch, among those who stand out and in the strip at the foot (owner 24 Dec 2026 18:44: "I need player
    // faces along the bottom ... player faces in squad lists an standing out, even small"). The reports at the breaks and the match page have them
    internal const bool Faces = true;

    internal static float Col(float w) => (w - 2 * Side - 6 * Gap) / 7;
    // A 16:9 screen has 1,680 units across: the middle keeps its three columns and each side has one instead of two, a little wider than those, with its table over its formation and one of
    // the other three pitches, chosen in that one's heading. Everything is asked for by the seven columns' numbers all the same
    internal const float SlimW = 364; internal static bool Slim(float w) => w < LeastScreen;
    private static (float X, float W) Across(float w, float col, int cols)
    {
        if (!Slim(w)) { float c = Col(w), x = R(Side + col * (c + Gap)); return (x, R(Side + (col + cols) * (c + Gap) - Gap) - x); }
        if (col < 2) return (Side, SlimW); if (col >= 5) return (w - Side - SlimW, SlimW);
        float from = Side + SlimW + Gap, mid = (w - 2 * from - 2 * Gap) / 3, at = R(from + (col - 2) * (mid + Gap)); return (at, R(from + (col - 2 + cols) * (mid + Gap) - Gap) - at);
    }
    internal static readonly string[] Seconds = { "net", "shots", "heat" };
    // Over a side's own column and as far into the middle as the two columns of a wide screen reach: one player, or a pitch opened large
    private static (float X, float Y, float W, float H) Over((float X, float Y, float W, float H) a, float w, bool home) { if (!Slim(w)) return a; var (x, mid) = Across(w, home ? 2 : 4, 1); return home ? (a.X, a.Y, x + mid - a.X, a.H) : (x, a.Y, a.X + a.W - x, a.H); }
    private static readonly float[] Rows = { 162, 162, 192, 192 };
    // The match page's own: it reaches from FM's bar on top down to the squad's (owner 26 Dec 2026, of 0.38: "I don't love the blank strip above and below"), and what it won
    // goes to the graphs. The three columns in the middle end over the commentary, whose place is a panel of the page too: while FM shows none, the last line stands there
    private static readonly float[] Mine = { 160, 160, 212, 212 }; internal const float SaidH = 35;
    internal static (float X, float Y, float W, float H) On(float w, float h, float col, int row, int cols, int rows)
    {
        var a = At(w, h, col, row, cols, rows, Mine); if (col is >= 2 and < 5 && row + rows == Mine.Length) a.H -= SaidH + Gap; return a;
    }
    internal static (float X, float Y, float W, float H) SaidAt(float w, float h) { var a = At(w, h, 2, 0, 3, 4, Mine); return (a.X, a.Y + a.H - SaidH, a.W, SaidH); }
    // col and row of its upper left corner, how many of each it takes
    internal static (float X, float Y, float W, float H) At(float w, float h, float col, int row, int cols, int rows, float[] high = null)
    {
        high ??= Rows; var (x, wide) = Across(w, col, cols); float k = (h - Top - Foot - (high.Length - 1) * Gap) / high.Sum(); float Y(int r) => R(Top + high.Take(r).Sum() * k + r * Gap);
        float y = Y(row); return (x, y, wide, R(Y(row + rows) - Gap) - y);
    }
    private static (float Col, int Row, int Cols, int Rows) Of(string key, bool slim) => key switch
    {
        "hnet" or "hshots" or "hheat" when slim => (0, 3, 1, 1), "anet" or "ashots" or "aheat" when slim => (5, 3, 1, 1), _ => Of(key)
    };
    private static (float Col, int Row, int Cols, int Rows) Of(string key) => key switch
    {
        "hteam" => (0, 0, 2, 2), "hshape" => (0, 2, 1, 1), "hnet" => (1, 2, 1, 1), "hshots" => (0, 3, 1, 1), "hheat" => (1, 3, 1, 1),
        "ateam" => (5, 0, 2, 2), "ashape" => (5, 2, 1, 1), "anet" => (6, 2, 1, 1), "ashots" => (5, 3, 1, 1), "aheat" => (6, 3, 1, 1),
        "mom" => (2, 0, 2, 1), "stats" => (2, 1, 2, 1), "live" => (2, 2, 1, 1), "events" => (3, 2, 1, 1), "advice" => (2, 3, 1, 1), "best" => (3, 3, 1, 1), "table" => (4, 0, 1, 3), "scores" => (4, 3, 1, 1), _ => (0, 0, 7, 4)
    };
    internal static (float X, float Y, float W, float H) Place(string key, float w, float h) { if (key == "said") return SaidAt(w, h); var (c, r, cs, rs) = Of(key, Slim(w)); return On(w, h, c, r, cs, rs); }

    // Without a league there is neither a table nor other grounds' scores: who stands out and what happened have their room
    internal static Bx Build(StageFacts f, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in Parts) page.Add(Part(f, k, w, h)); if (Menu(f, w, h) is { } m) page.Add(m); return page; }

    internal static Bx Part(StageFacts f, string key, float w, float h)
    {
        var page = new Bx { W = w, H = h }; if (key == "ground") { Ground(page, w, h, Hole(w, h, f.Grid.On)); return Moves(page.Kids[0]); }
        // under the live match or the match stats once they are large: nothing is taken off the page, so that they are back at once
        if (f.Grid.Large && f.Grid.On >= 1 && Under.Contains(key) || f.Grid.Stats && f.Grid.Full >= 1 && Beneath.Contains(key)) return new Bx { Key = key };
        if (Slim(w) && Unseen(f, key)) return new Bx { Key = key };
        if (key == "full") return f.Grid.Stats || f.Grid.Full > 0 ? Moves(Full(f, w, h)) : new Bx { Key = key };
        var (x, y, a, b) = key == "live" ? LiveAt(w, h, f.Grid.On) : Place(key, w, h); Draw(page, f, key, x, y, a, b); var t = page.Kids[^1];
        // the live match grows and shrinks by a press anywhere on it (owner 25 Dec 2026, of 0.35: "just click the tile and it expands"), its parts moving with it
        if (key == "live") { t.Do = f.Grid.Large ? "live:small" : "live:large"; return Moves(t); }
        // and so do the match stats, over the four under them (owner 26 Dec 2026, of 0.36: "'view stats' is what happens when the match stats graph is selected, and then expands over these 4 tiles")
        if (key == "stats") t.Do = "stats:large";
        // a side's pitch is opened by a press anywhere on it, on a player too ("Clicking a player icon on a graph should bring up the graph, not the player info"), and shows that by the hand alone
        if (key.Length > 1 && Views.Any(v => v.Key == key[1..])) { Quiet(t, true); t.Do = $"wide:{key[0]}:{key[1..]}"; if (Slim(w)) Choose(t, key); } return t;
    }
    // On a narrow screen a side has room for its formation and one pitch more: which one its heading says, and the other two beside it
    private static bool Unseen(StageFacts f, string key) => key.Length > 1 && key[0] is 'h' or 'a' && Seconds.Contains(key[1..]) && f.Grid.Second[key[0] == 'h' ? 0 : 1] != key[1..];
    private static void Choose(Bx t, string key)
    {
        if (!Seconds.Contains(key[1..])) return; string on = key[1..]; int at = t.Kids.FindIndex(k => k.Size == Olr.SubSize && k.Bold && k.Text != null && k.Y < 3); if (at < 0) return; t.Kids.RemoveAt(at); float x = 0;
        foreach (string s in Seconds)
        {
            string said = Views.First(v => v.Key == s).Name.ToUpperInvariant(); float bw = HomePlan.Slim(said, 14) + 20; var b = t.Add(new Bx { X = x, W = bw, H = GraphH - 2, Do = s == on ? null : $"second:{key[0]}:{s}", Lit = s != on });
            b.Add(new Bx { X = 8, Y = 1.5f, W = bw - 12, H = 20, Text = said, Size = Olr.SubSize, Ink = s == on ? Title : Grey, Bold = true, Narrow = true }); x += bw; t.Add(new Bx { X = x, Y = 6, W = 1, H = GraphH - 14, Fill = Olr.EdgeStrong });
        }
    }
    // Every box of it can be put elsewhere without being made again (ClubView.Fresh)
    private static Bx Moves(Bx t) { int n = 0; void Go(Bx b) { b.Live ??= "m" + n++; if (b.Kids != null) foreach (var k in b.Kids) Go(k); } Go(t); return t; }
    // A small graph says nothing under the mouse ("Take away the tooltips from the small graphs"); presses: and leaves what is pressed on it to the whole of it
    private static void Quiet(Bx b, bool presses) { b.Tip = null; b.TipTitle = null; if (presses) { b.Do = null; b.Lit = false; } if (b.Kids != null) foreach (var k in b.Kids) Quiet(k, presses); }

    // One panel in the place it is given
    internal static void Draw(Bx page, StageFacts f, string key, float x, float y, float w, float h)
    {
        bool home = key[0] == 'h';
        switch (key)
        {
            case "hteam": case "ateam": Team(page, f, key, home, x, y, w, h); break;
            case "hshape": case "ashape": Shape(page, f, key, home, x, y, w, h); break;
            case "hnet": case "anet": Net(page, f, key, home, x, y, w, h); break;
            case "hshots": case "ashots": Shots(page, f, key, home, x, y, w, h); break;
            case "hheat": case "aheat": Heat(page, f, key, home, x, y, w, h); break;
            case "mom": Momentum(page, f, x, y, w, h); break;
            case "stats": Stats(page, f, x, y, w, h); break;
            case "live": Live(page, f, x, y, w, h); break;
            case "events": Events(page, f, x, y, w, h); break;
            case "advice": Advice(page, f, x, y, w, h); break;
            case "best": Best(page, f, x, y, w, h); break;
            case "said": Commented(page, f, x, y, w, h); break;
            case "table": Table(page, f, x, y, w, h); break;
            default: Scores(page, f, x, y, w, h); break;
        }
        if (key.Length > 1 && Views.Any(v => v.Key == key[1..])) Quiet(page.Kids[^1], false);
    }

    // What lies behind the panels: the match, darkened, all but the place of FM's small pitch. It begins with nothing at the top, where the stadium goes on behind FM's bar, and is gone before the ticker, without an edge
    // anywhere (owner 26 Dec 2026, of 0.36: "I don't like the faint darkening behind the tiles. That should fade smoother")
    internal const uint Shade = Olr.Deep; internal const float ShadeTop = 0f, ShadeA = 0.34f; private const float ShadeIn = 0.24f, ShadeOut = 0.42f;
    // How dark it is so far down the page, 0 to 1
    internal static float Shaded(float at)
    {
        static float Soft(float v) { v = Math.Clamp(v, 0, 1); return v * v * v * (v * (6 * v - 15) + 10); }
        return at < ShadeIn ? ShadeTop + (ShadeA - ShadeTop) * Soft(at / ShadeIn) : at < 1 - ShadeOut ? ShadeA : ShadeA * (1 - Soft((at - 1 + ShadeOut) / ShadeOut));
    }
    // As a picture, a dot wide and drawn as large as the page: the lowest row first
    internal static readonly Dots Dark = Shades(256);
    private static Dots Shades(int rows)
    {
        const int across = 2; var d = new Dots { W = across, H = rows, Rgba = new byte[across * rows * 4], Key = "shade" };
        for (int j = 0; j < rows; j++) for (int i = 0; i < across; i++) { int n = (j * across + i) * 4; d.Rgba[n] = (byte)(Shade >> 16); d.Rgba[n + 1] = (byte)(Shade >> 8 & 255); d.Rgba[n + 2] = (byte)(Shade & 255); d.Rgba[n + 3] = (byte)Math.Round(255 * Shaded(1 - (j + 0.5f) / rows)); }
        return d;
    }
    private static void Ground(Bx page, float w, float h, (float X, float Y, float W, float H) o)
    {
        var t = page.Add(new Bx { Key = "ground", W = w, H = h });
        foreach (var (gx, gy, gw, gh) in new[] { (0f, 0f, w, o.Y), (0f, o.Y + o.H, w, h - o.Y - o.H), (0f, o.Y, o.X, o.H), (o.X + o.W, o.Y, w - o.X - o.W, o.H) }) t.Add(new Bx { X = gx, Y = gy, W = gw, H = gh, Clip = true }).Add(new Bx { X = -gx, Y = -gy, W = w, H = h, Pic = Dark });
    }
    // FM's own small pitch with the men moving on it: in the middle of its panel, in the shape FM draws it
    internal static (float X, float Y, float W, float H) Hole(float w, float h, float on = 0) { var (x, y, a, b) = LiveAt(w, h, on); return Hole(x, y, a, b); }
    // The grass round the lines, within that place: room for who stands on a line, and for the ball in a corner or in the goal
    internal static (float X, float Y) Edge(float w, float h) => (Math.Max(5, R(w * 0.035f)), Math.Max(4, R(h * 0.035f)));
    // The live match in its own place, or over the events, the dugout and the notable players as well (owner 24 Dec 22:22: "Can live match be able to expand to fill the panels")
    internal static readonly string[] Under = { "events", "advice", "best" }, Beneath = { "stats", "live", "events", "advice", "best" };
    // The match stats in their own place, or down over the four under them as well
    internal static (float X, float Y, float W, float H) StatsAt(float w, float h, float on) { var a = Place("stats", w, h); var b = On(w, h, 2, 1, 2, 3); return (a.X, a.Y, a.W, a.H + (b.H - a.H) * Eased(Math.Clamp(on, 0, 1))); }
    internal static (float X, float Y, float W, float H) LiveAt(float w, float h, float on)
    {
        var a = Place("live", w, h); if (on <= 0) return a; var b = On(w, h, 2, 2, 2, 2); if (on >= 1) return b; float e = Eased(on); float Of(float p, float q) => p + (q - p) * e; return (Of(a.X, b.X), Of(a.Y, b.Y), Of(a.W, b.W), Of(a.H, b.H));
    }
    // Quick off the mark and slow at the end, both ways
    internal static float Eased(float on) => 1 - (1 - on) * (1 - on) * (1 - on);
    // How much of the three can be seen while it grows over them: gone before it is halfway
    internal static float UnderAt(float on) => Math.Clamp(1 - Eased(on) / 0.6f, 0, 1);
    internal static (float X, float Y, float W, float H) Hole(float x, float y, float w, float h)
    {
        float ph = h - 2 - GraphH - GraphPad, pw = Math.Min(R(ph * 418 / 271), w - 2 - 2 * GraphPad); ph = Math.Min(ph, R(pw * 271 / 418)); return (R(x + (w - pw) / 2), R(y + 1 + GraphH + (h - 2 - GraphH - GraphPad - ph) / 2), pw, ph);
    }

    // ---- what every panel has -----------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Panel(Bx page, string key, float x, float y, float w, float h, string title = null, string aside = null, string act = null)
    {
        var t = page.Add(new Bx { Key = key, X = x, Y = y, W = w, H = h, Fill = Back, FillA = BackA, Edge = Olr.Edge, Round = Olr.Panel });
        if (title != null) Head(t, 0, w - 2, title, aside, act); return t;
    }
    // The heading, and in one grey line at its right what the panel is about at the moment
    internal static void Head(Bx t, float y, float w, string title, string aside = null, string act = null)
    {
        if (y == 0) Band(t, t.W - 2, HeadH);
        float tw = HomePlan.Slim(title.ToUpperInvariant(), 16) + 4; t.Add(new Bx { X = 12, Y = y + 4, W = tw, H = 23, Text = title.ToUpperInvariant(), Size = Olr.HeadSize, Ink = Title, Bold = true, Narrow = true });
        if (string.IsNullOrEmpty(aside)) return;
        float room = w - 12 - tw - 26, z = 13; while (z > 11 && Wide(aside, z) > room) z -= 0.5f; if (Wide(aside, z) > room) aside = ReportPlan.Within(aside, z, room * 0.96f, 1);
        float aw = act != null ? Wide(aside, z) + 4 : room; var b = T(t, w - 12 - aw, y + 16.5f - z * 0.7f, aw, aside, z, act != null ? Title : Grey, false, 1); if (act != null) { b.Do = act; b.Lit = true; } else b.Live = "aside " + title;
    }
    // A graph's own: small, and what there is to say of it right behind its name in white, a figure first
    internal static Bx Graph(Bx page, string key, float x, float y, float w, float h, string title, string says)
    {
        var t = Panel(page, key, x, y, w, h); Band(t, w - 2, GraphH); float tw = HomePlan.Slim(title.ToUpperInvariant(), 14) + 4; t.Add(new Bx { X = 8, Y = 2, W = tw, H = 20, Text = title.ToUpperInvariant(), Size = Olr.SubSize, Ink = Title, Bold = true, Narrow = true });
        if (!string.IsNullOrEmpty(says)) { float at = 8 + tw + 7; ReportPlan.Fit(t, at, 3.6f, w - 2 - at - 8, says, 13, Ink).Live = "aside " + title; } return t;
    }
    // One side's: its name on a heading like any other and a line in the club's colour under it, nothing else (owner 25 Dec 2026, of 0.35: "Just show the graph name"; 26 Dec, of 0.36:
    // "I only wanted the bright yellow strip under Roda graphs. The actual graph header containing 'Formation' etc should be the colour of the theme"); the figures are on the graph opened large
    internal static Bx Graph(Bx page, StageFacts f, bool home, string key, float x, float y, float w, float h, string title)
    {
        var t = Panel(page, key, x, y, w, h); Band(t, w - 2, GraphH); if (f.Side(home) is { One: not null, Two: not null } s) t.Add(new Bx { Y = GraphH - 2, W = w - 2, H = 2, Fill = HomePlan.Colours(s).Item1 });
        t.Add(new Bx { X = 8, Y = 1.5f, W = HomePlan.Slim(title.ToUpperInvariant(), 14) + 4, H = 20, Text = title.ToUpperInvariant(), Size = Olr.SubSize, Ink = Title, Bold = true, Narrow = true }); return t;
    }
    internal static void Hr(Bx t, float x, float y, float w) => t.Add(new Bx { X = x, Y = y, W = w, H = 1, Fill = Rule });
    internal static void Nothing(Bx t, float w, float h, string s) => T(t, 12, h / 2, w - 26, s, Body, Grey, false, 0);
    // His face in a ring: in his side's colour where men of both sides stand together
    internal static void Portrait(Bx t, float x, float mid, float d, Named p, uint? ring = null) { var b = t.Add(new Bx { X = x, Y = R(mid - d / 2), W = d, H = d, Fill = Olr.Rule, Edge = ring ?? Olr.Edge, Round = d / 2 }); b.Add(new Bx { X = 0, Y = 0, W = d - 2, H = d - 2, Face = p }); }
    internal const float FaceD = 23;
    internal static void Icon(Bx t, float x, float mid, Named p) { if (p?.Ref != null) t.Add(new Bx { X = x, Y = mid - 11, W = FaceIcon, H = 22, Icon = p }); }

    // A name in the room it has: whole, then without what goes before the family's name, then smaller; never cut
    internal static Bx Called(Bx p, float x, float mid, float w, string name, float size, uint ink = Ink, sbyte align = -1)
    {
        float Need(string s) => Room(s, size - 2); string s = Need(name) <= w ? name : MatchStage.Brief(name); if (Need(s) > w && s.LastIndexOf('-') is > 0 and var i) s = s[(i + 1)..];
        float z = size; while (z > 9.5f && Room(s, z) > w) z -= 0.5f; if (Room(s, z) > w) s = ReportPlan.Within(s, z, w - 2, 1); return T(p, x, mid - z * 0.7f, w, s, z, ink, false, align);
    }
    // whether Called has it whole in that room, or without what goes before the family's name
    private static bool Whole(string name, float w) { string s = MatchStage.Brief(name); if (Room(s, 11.5f) > w && s.LastIndexOf('-') is > 0 and var i) s = s[(i + 1)..]; return Math.Min(Room(s, 9.5f), Room(name, 9.5f)) <= w; }
    // a club's: whole, then as FM shortens it, then smaller
    internal static Bx Club(Bx p, float x, float mid, float w, Named t, float size, uint ink = Ink, sbyte align = -1)
    {
        string s = Room(t.Name, size - 1.5f) <= w || t.Brief == "" ? t.Name : t.Brief; float z = size; while (z > 9 && Room(s, z) > w) z -= 0.5f; if (Room(s, z) > w) s = ReportPlan.Within(s, z, w - 2, 1); return T(p, x, mid - z * 0.7f, w, s, z, ink, false, align);
    }
    // what words need so that no letter is ever cut, wherever FM's font runs a little wider than reckoned
    internal static float Room(string s, float size) => Wide(s, size) * 1.04f + 2;

    // How good a mark is, in the same five steps wherever one stands
    internal static uint MarkInk(double v) => !(v > 0) ? Nought : v >= 7.25 ? Olr.Good : v >= 6.95 ? Scale.Attributes.At(5) : v >= 6.65 ? Scale.Attributes.At(4) : v >= 6.35 ? Scale.Attributes.At(2) : Olr.Bad;
    internal static string Mark(double v) => v > 0 ? v.ToString("0.0", Inv) : "-";
    internal static void Rating(Bx p, float right, float mid, double v, string live, float w = MarkW) => Framed(p, right, mid, v, Mark(v), live, w);
    internal const float MarkW = 42, MarkLeast = 28; private static float AvgW(float column) => Math.Clamp(column - 4, MarkLeast, MarkW);
    // any average mark, however it is written: in the same frame wherever one stands
    internal static void Framed(Bx p, float right, float mid, double v, string said, string live, float w = MarkW)
    {
        uint c = MarkInk(v); var b = p.Add(new Bx { X = right - w, Y = mid - 9.5f, W = w, H = 19, Fill = c, FillA = 0.12f, Edge = c, EdgeA = 0.55f, Round = 9.5f }); T(b, 0, w < 36 ? 0.2f : -0.5f, w - 2, said, w < 36 ? 12 : 13, v > 0 ? c : Grey, false, 0).Live = live;
    }
    internal static void Spot(Bx p, float x, float mid, float w, int mask, float h = 20)
    {
        var b = p.Add(new Bx { X = x, Y = mid - h / 2, W = w, H = h, Fill = Tone(mask), Round = 4 }); string s = NowRule.Place(mask); float z = 13; while (z > 10 && Room(s, z) > w - 3) z -= 0.5f; T(b, 0, h / 2 - z * 0.7f, w, s, z, White, false, 0);
    }
    internal static uint Tone(int mask) => Spots.Line(mask).Row switch { 0 => Olr.Keeper, 1 => Olr.Defence, 2 or 3 or 4 => Olr.Midfield, 5 => Olr.Attacking, 6 => Olr.Forward, _ => Olr.Rule };

    // A field that opens a list under it
    internal static void Pick(Bx p, float x, float y, float w, float h, string s, string act, float size = Body)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = act, Lit = act != null }); ReportPlan.Fit(b, 9, h / 2 - 1 - size * 0.7f, w - 32, s, size, act == null ? Nought : Ink); Chevron(b, w - 20, h / 2 - 4);
    }
    internal static void Chevron(Bx b, float x, float y, uint c = Olr.Text) => b.Add(new Bx { X = x, Y = y, W = 9, H = 6, Sig = "v", Draw = p => p.Path(new[] { 1f, 1f, 4.5f, 4.5f, 8f, 1f }, c, 1, 1.5f) });
    // A button; without an act it can't be pressed now
    internal static float Press(Bx p, float x, float y, string s, string act, bool main = false, float h = 28, float w = 0)
    {
        if (w == 0) w = Wide(s, 14) + 22; bool can = act != null;
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = can && main ? Field : Olr.Bar, FillA = can ? 1 : 0.5f, Edge = can && main ? Olr.MainEdge : Olr.EdgeStrong, EdgeA = can ? 1 : 0.5f, Round = 4, Do = act, Lit = can }); T(b, 0, h / 2 - 10.8f, w - 2, s, 14, !can ? Nought : main ? White : Ink, false, 0); return x + w + 6;
    }

    // The club's field over the whole of a heading (owner 25 Dec 2026, of 0.35: "Can the colour be expanded, and added to each analysis graph"), its badge in front; what is pressed on it
    // has a ground of its own. mark: how far in the large badge lies, past the name
    internal static void Block(Bx t, StageFacts f, bool home, float w, float h, float badge, float mark)
    {
        HomePlan.Across(t, t.W - 2, h, f.Side(home), Olr.InPanel, mark);
        t.Add(new Bx { X = R((w - 5 - badge) / 2), Y = R((h - 3 - badge) / 2), W = badge, H = badge, Badge = f.Now.Of(home).Team });
    }
    // a man's face in a ring of his side's colour
    internal static void Faced(Bx t, float x, float y, float d, NowMan m, NowFacts n, float rim = 1.5f, uint? ring = null) => HomePlan.Ringed(t, x, R(y), d, m.P, ring ?? MatchNowPlan.Mark(n, m.Home), rim);
    internal static void Crest(Bx t, float x, float mid, float s, Named team) => t.Add(new Bx { X = x, Y = mid - s / 2, W = s, H = s, Badge = team });

    // ---- a side's table ------------------------------------------------------------------------------------------------------------------------------------------

    // What a table can show: a heading, the figure, what it is out of, how it is written ('t' a part of a hundred of the two)
    internal readonly record struct Line(string Name, int At, int Of, char How);
    internal const int Goals = -2, Assists = -3, Fit = -4, Year = -10;                 // Year: NowMan.Year begins there, one figure each further down
    internal const string OfSeason = "Season";
    internal static readonly (string Name, Line[] Lines)[] Sets = {
        ("Key statistics", new Line[] { new("Km", NowRule.Km, -1, 'k'), new("Sprints", NowRule.Sprint, -1, 'n'), new("Passes", NowRule.Pass, NowRule.PassOf, 'n'), new("Key", NowRule.Key, -1, 'n'), new("OP key", NowRule.OpenKey, -1, 'n'), new("Gls", Goals, -1, 'n'), new("Ast", Assists, -1, 'n'), new("xG", NowRule.Xg, -1, 'g') }),
        ("Passing", new Line[] { new("Passes", NowRule.Pass, NowRule.PassOf, 'n'), new("Pass %", NowRule.Pass, NowRule.PassOf, 't'), new("Forward", NowRule.Forward, -1, 'n'), new("Long", NowRule.Long, NowRule.LongOf, 'n'), new("Crosses", NowRule.Cross, NowRule.CrossOf, 'n'), new("Key", NowRule.Key, -1, 'n'), new("xA", NowRule.Xa, -1, 'g'), new("Lost", NowRule.Lost, -1, 'n') }),
        ("Attacking", new Line[] { new("Gls", Goals, -1, 'n'), new("Ast", Assists, -1, 'n'), new("Shots", NowRule.Shot, -1, 'n'), new("On target", NowRule.OnGoal, -1, 'n'), new("xG", NowRule.Xg, -1, 'g'), new("xA", NowRule.Xa, -1, 'g'), new("Dribbles", NowRule.Past, -1, 'n'), new("Key", NowRule.Key, -1, 'n') }),
        ("Defending", new Line[] { new("Tackles", NowRule.Tackle, NowRule.TackleOf, 'n'), new("Cut out", NowRule.Cut, -1, 'n'), new("Headers", NowRule.Air, NowRule.AirOf, 'n'), new("Cleared", NowRule.Clear, -1, 'n'), new("Blocks", NowRule.Block, -1, 'n'), new("Won", NowRule.Won, -1, 'n'), new("Presses", NowRule.Press, -1, 'n'), new("Fouls", NowRule.Foul, -1, 'n') }),
        ("Goalkeeping", new Line[] { new("Saves", NowRule.Saves, NowRule.Faced, 'n'), new("Passes", NowRule.Pass, NowRule.PassOf, 'n'), new("Long", NowRule.Long, NowRule.LongOf, 'n'), new("Cleared", NowRule.Clear, -1, 'n'), new("Won", NowRule.Won, -1, 'n'), new("Lost", NowRule.Lost, -1, 'n'), new("Km", NowRule.Km, -1, 'k') }),
        // what they had done this season before this match (owner 24 Dec 21:04: "Can I have a 'season' option here")
        (OfSeason, new Line[] { new("Apps", Year, -1, 'm'), new("Gls", Year - 1, -1, 'n'), new("Ast", Year - 2, -1, 'n'), new("PoM", Year - 3, -1, 'n'), new("Avg", Year - 4, -1, 'a') }) };
    // The figures only some of the tables show: asked of FM only while one does
    internal static bool Wants(GridState g, int k) => k < NowRule.Known || g.Set.Any(s => Sets[s].Lines.Any(l => l.At == k || l.Of == k));

    internal static double Value(NowMan m, int at) => at switch { Goals => m.Goals, Assists => m.Assists, Fit => m.Fit, <= Year => m.Year[Year - at], _ => m.V[at] };
    internal static string Said(NowMan m, Line l)
    {
        double v = Value(m, l.At); if (double.IsNaN(v)) return ""; if (l.How == 'm') return m.Year[5] > 0 ? $"{v:0} ({m.Year[5]:0})" : $"{v:0}"; if (l.How == 'a') return v > 0 ? v.ToString("0.00", Inv) : "-"; if (v == 0 && l.Of < 0) return "0"; if (l.Of < 0) return NowRule.Write(v, l.How); double of = Value(m, l.Of);
        return l.How == 't' ? of > 0 ? $"{100 * v / of:0}%" : "" : double.IsNaN(of) ? NowRule.Write(v, l.How) : $"{v:0}/{of:0}";
    }

    // Where the names begin and the rows stand: MatchGridShape.cs asks it too, for a man dragged out of his row
    // The bar with the club's badge and name, the same on the team's panel and on a graph opened over it
    internal const float ClubH = 40, ClubMid = 18.5f, ClubX = 70, ClubZ = 20, ClubBadge = 31, ClubPick = 152;
    internal static float ClubRoom(float iw, float spare = 0) => iw - 58 - 24 - ClubPick - spare; internal static float ClubMark(float iw, float spare = 0) => iw - ClubPick - 8 - spare - 62;
    internal const float TeamTop = 63; internal static float TeamRow(float h) => (h - 2 - TeamTop - 3) / 11;
    internal static void Team(Bx page, StageFacts f, string key, bool home, float x, float y, float w, float h, Func<NowMan, string> act = null, Func<NowMan, uint?> tint = null, IReadOnlyList<NowMan> list = null, bool faces = Faces, float spare = 0)
    {
        // list: other men than those on the pitch, the ones who went off among them
        bool slim = w < SlimT; float RoleIn = slim ? 2 : MatchGrid.RoleIn; var s = f.Now.Of(home); var all = list ?? s.Men; var t = Panel(page, key, x, y, w, h); float iw = w - 2, ih = h - 2; const float hh = ClubH, th = 23; int side = home ? 0 : 1; var (called, lines) = Sets[f.Grid.Set[side]];
        float pw = ClubPick; Block(t, f, home, 58, hh, ClubBadge, ClubMark(iw, spare)); var (name, z) = HomePlan.Name(s.Team, ClubRoom(iw, spare), ClubZ); HomePlan.Big(t, ClubX, ClubMid - z * 0.7f, ClubRoom(iw, spare), name, z); Pick(t, iw - pw - 8 - spare, 5.5f, pw, 26, called, "menu:" + key);
        const float mark = 42; float right = iw - 8, px = slim ? 6 : 8, spot = slim ? 46 : faces ? 48 : 53, rx = px + spot + 6;
        // Position, player, role and rating stand where they stand whichever figures are chosen and whatever is known of the men (owner 24 Dec 18:44: "Why do some show role and some
        // others not?"; 18:59: "Some in match squad views had it, others didn't"): the player's column is as wide as every one of the views leaves it, the role at its end, the figures share the rest
        float nx = rx + (faces ? FaceIn : 0), start = nx + FaceIcon + 7 + WhoW(iw, faces), at = start; lines = Shown(lines, iw, faces); var words = lines.Select(l => Need(l, s)).ToArray(); float gap = lines.Length == 0 ? 0 : Math.Max(0, (right - mark - 6 - start - words.Sum()) / lines.Length); var ws = words.Select(v => v + gap).ToArray(); var ends = new float[lines.Length]; for (int i = 0; i < lines.Length; i++) { at += ws[i]; ends[i] = at; } at = start;
        T(t, right - mark - 6, hh + 3, mark + 12, "Rating", 12.5f, Grey, false, 0); T(t, nx, hh + 3, 80, "Player", 12.5f, Grey); if (!slim && (home == f.Now.OursHome || all.Any(m => m.Role != ""))) T(t, at - RoleIn, hh + 3, RoleIn, "Role", 12.5f, Grey, false, 1); for (int i = 0; i < lines.Length; i++) if (lines[i].How == 'a') T(t, ends[i] - AvgW(ws[i]), hh + 3, AvgW(ws[i]), lines[i].Name, 12, Grey, false, 0); else T(t, ends[i] - ws[i], hh + 3, ws[i], lines[i].Name, 12, Grey, false, 1);
        if (all.Count == 0) { Nothing(t, w, h, "Loading"); return; }
        int rows = Math.Max(11, all.Count); float rh = list == null ? TeamRow(h) : (h - 2 - TeamTop - 3) / rows;
        for (int i = 0; i < all.Count && i < rows; i++)
        {
            var m = all[i]; bool chosen = f.Grid.Open == "man:" + m.Id, gone = list != null && m.Off > 0, harm = Bad(m) && !gone; uint? tone = tint?.Invoke(m); var r = t.Add(new Bx { Y = hh + th + i * rh, W = iw, H = rh, Do = act?.Invoke(m) ?? "man:" + m.Id, Lit = true, Fill = tone ?? (chosen ? Field : harm ? Olr.Harm : White), FillA = tone != null ? 0.24f : chosen ? 0.34f : harm ? HarmA : i % 2 == 0 ? 0.022f : 0, Live = "row" + i }); float mid = rh / 2;
            Spot(r, px, mid, spot, m.Pos, Math.Min(20, rh - 4)); if (faces) { float d = Math.Min(FaceIn - 4, rh - 1); Faced(r, rx + (FaceIn - 4 - d) / 2, mid - d / 2, d, m, f.Now, 1, Ring); } if (list != null && i > 0 && (m.On > 0 || m.Came) && all[i - 1] is { On: <= 0, Came: false }) r.Add(new Bx { X = 8, W = iw - 16, H = 1, Fill = Olr.Edge }); Icon(r, nx, mid, m.P); float mx = nx + FaceIcon + 5, room = at - mx - 2 - RoleIn; if (m.Role != "" && !slim) T(r, at - RoleIn, mid - 9, RoleIn, m.Role, 12.5f, Soft, false, 1); var marks = Signs(m); if (gone) marks.Insert(0, Minute(m.Off, Olr.BadText)); Leave(marks, m, gone ? 1 : 0, had => faces ? Whole(m.Says, room - had) : room - had >= Math.Min(74, Room(m.Says, Body - 2))); float need = marks.Sum(k => k.W + 4);
            float nw = Math.Min(room - need, Room(m.Says, Body)); Called(r, mx, mid, nw, m.Says, Body, gone ? Soft : Ink); mx += nw + 4; foreach (var k in marks) { k.X = mx; k.Y = mid - k.H / 2; r.Add(k); mx += k.W + 4; }
            for (int j = 0; j < lines.Length; j++) { string v = Said(m, lines[j]); if (lines[j].How == 'a') { Framed(r, ends[j], mid, Value(m, lines[j].At) is > 0 and var avg ? avg : 0, v, $"v{i}-{j}", AvgW(ws[j])); continue; } T(r, ends[j] - ws[j], mid - 9.5f, ws[j], v, 13, Value(m, lines[j].At) > 0 ? Ink : Nought, false, 1).Live = $"v{i}-{j}"; }
            Rating(r, right, mid, m.Rating, "mark" + i);
        }
    }
    // the room of a role in letters, and of the least a name has before it
    internal const float RoleIn = 36, NameIn = 90, FaceIn = 27, SlimT = 380;    // SlimT: a table narrower than this has no roles, which the strip at the foot shows of his own, and two or three figures
    internal const uint Ring = Olr.Edge;                                       // round a face among his own; where men of both sides stand together it has his club's colour
    private static float Need(Line l, NowSide s) => l.How == 'a' ? MarkLeast : Math.Max(Wide(l.Name, 12), Wide(s == null ? l.How switch { 'g' => "0.00", 't' => "100%", 'k' => "10.0", 'm' => "38 (38)", 'a' => "8.88", _ => l.Of == NowRule.PassOf ? "888/888" : l.Of >= 0 ? "88/88" : "88" } : Widest(s, l), 13)) + (l.How == 'g' ? 4 : 0);      // apart from the whole figure before it: 1 and 0.03 are not 10.03
    private static float Figures(float iw, bool faces) => iw - 8 - 42 - 6 - 67 - (faces ? FaceIn - 5 : 0) - FaceIcon - 7;          // what the names and the figures share in a table that wide
    private static readonly int[] Least = { NowRule.Km, NowRule.OpenKey, NowRule.Sprint, NowRule.Forward, NowRule.Lost, NowRule.Block, NowRule.Won, NowRule.Past, NowRule.Clear, NowRule.Xa, Assists, NowRule.Long, NowRule.OnGoal, NowRule.Cross, NowRule.Foul, NowRule.Key, NowRule.Cut };
    // The figures there is room for: beside a highlight not all of them, and what matters least goes first
    internal static Line[] Shown(Line[] l, float iw, bool faces = Faces) { foreach (int least in Least) if (l.Length > (iw < SlimT ? 2 : iw < 500 ? 3 : 4) && Figures(iw, faces) - l.Sum(q => Need(q, null) + 4) < (iw < SlimT ? NameIn : NameIn + RoleIn)) l = l.Where(q => q.At != least).ToArray(); while (iw < SlimT && l.Length > 2 && Figures(iw, faces) - l.Sum(q => Need(q, null) + 4) < NameIn) l = l[..^1]; return l; }
    // How wide the player's column is, role and all: the same in every view
    internal static float WhoW(float iw, bool faces = Faces) => R(Math.Clamp(Sets.Min(q => Figures(iw, faces) - Shown(q.Lines, iw, faces).Sum(l => Need(l, null) + 4)), iw < SlimT ? NameIn - 10 : NameIn - (iw < 500 ? 26 : 14) + RoleIn, 200));
    // What stands beside a name: a card, an injury, the minute he came on. Goals and assists have a column
    internal static List<Bx> Signs(NowMan m)
    {
        var l = new List<Bx>(); if (m.Red || m.Yellow) l.Add(new Bx { W = 8, H = 12, Fill = m.Red ? Olr.Card : Olr.Gold, Round = 1.5f }); if (m.Hurt) l.Add(Inj(m, true));
        if (m.On > 0) l.Add(Minute(m.On, Good)); return l;
    }
    // As many of them as leave his name its room: an injury first gives up its word, and is the last to go
    internal static void Leave(List<Bx> marks, NowMan m, int least, Func<float, bool> fits)
    {
        bool Fits() => fits(marks.Sum(k => k.W + 4)); int At() => marks.FindIndex(k => k.Sig == Hurts); if (!Fits() && At() is >= 0 and var i) marks[i] = Inj(m);
        while (marks.Count > least && !Fits()) { int k = marks.Count - 1; if (k > least && marks[k].Sig == Hurts) k--; marks.RemoveAt(k); }
    }
    private static Bx Minute(int at, uint ink) { string s = at + "'"; return new Bx { W = Wide(s, 12) + 2, H = 17, Text = s, Size = 12, Ink = ink }; }
    // Hurt: a cross, in white on red where he has to come off, in orange within a line where he can play on, with the word beside it where there is room (owner 29 Dec 2026:
    // "It's really unclear when a player is injured"; Fm Skin/screens/matchday-overhaul/v12-injury-intensity, "Build both as drawn")
    internal const float InjW = 16; private const string Hurts = "hurt";
    internal const float HarmA = 0.2f;      // the ground of the row of one who has to come off
    internal static bool Bad(NowMan m) => m.Hurt && m.Harm > 1;
    internal static uint HarmLine(bool knock) => knock ? Olr.Still : Olr.Harm;
    internal static uint HarmWord(bool knock) => knock ? Olr.Still : Olr.BadText;
    // what it means for the match; nothing once he is off, or while FM hasn't said how bad it is
    internal static string HarmMeans(NowMan m) => m.Off > 0 || m.Harm == 0 ? "" : m.Knock ? "Can play on" : "Has to come off";
    internal static Bx Inj(NowMan m, bool word = false) => Inj(m.Knock, word, HarmMeans(m));
    internal static Bx Inj(bool knock, bool word = false, string means = "")
    {
        string s = NowRule.Harmed(knock); uint ink = knock ? Olr.Still : White; float w = word ? InjW + 1 + Wide(s, 11.5f) + 6 : InjW;
        var b = new Bx { W = w, H = InjW, Fill = knock ? Olr.Knock : Olr.Harm, Edge = knock ? Olr.Still : null, Round = 3, Sig = Hurts, TipTitle = s, Tip = means == "" ? new() : new() { ("", means) } };
        float o = knock ? -1 : 0; b.Add(new Bx { X = 6 + o, Y = 3 + o, W = 4, H = 10, Fill = ink }); b.Add(new Bx { X = 3 + o, Y = 6 + o, W = 10, H = 4, Fill = ink }); if (word) T(b, InjW + 1 + o, InjW / 2 - 8.1f + o, w - InjW - 2, s, 11.5f, ink, true); return b;
    }
    // The widest that may stand in a column; from a hundred on it is a figure wider, for all eleven alike
    private static string Widest(NowSide s, Line l)
    {
        bool Three(int at) => at >= 0 && s.Men.Any(m => m.V[at] >= 100); return l.How switch { 'g' => "0.00", 't' => "100%", 'k' => "10.0", 'm' => "38 (38)", 'a' => "8.88", _ => l.Of >= 0 ? (Three(l.At) ? "888/" : "88/") + (Three(l.Of) ? "888" : "88") : Three(l.At) ? "888" : "88" };
    }

    // The list of what a table can show, open under its field
    internal static Bx Menu(StageFacts f, float w, float h)
    {
        string on = f.Grid.Menu; if (on is not ("hteam" or "ateam")) return null; bool home = on == "hteam"; var (x, y, pw, _) = Place(on, w, h); return Lists(w, h, x + pw - 189, y + 36, 180, Sets.Select(s => s.Name).ToList(), f.Grid.Set[home ? 0 : 1], $"set:{(home ? 0 : 1)}:");
    }
    // A list under the field it belongs to, or over it where there is no room under it; a press beside it closes it. high: the field's
    internal static Bx Lists(float w, float h, float x, float y, float lw, IReadOnlyList<string> l, int now, string act, float high = 28, int[] ways = null)
    {
        const float rh = 28; float all = l.Count * rh + 10; if (y + all > h - 2) y = Math.Max(2, y - high - 4 - all); x = Math.Clamp(x, 2, Math.Max(2, w - lw - 2));
        var page = new Bx { Key = "menu", W = w, H = h, Do = "menu:" }; var b = page.Add(new Bx { X = x, Y = y, W = lw, H = all, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6, Do = "menu:stay" });
        for (int i = 0; i < l.Count; i++) { var r = b.Add(new Bx { X = 4, Y = 4 + i * rh, W = lw - 10, H = rh, Round = 4, Do = act + i, Lit = true, Fill = i == now ? Field : Back, FillA = i == now ? 0.6f : 0 }); int way = ways != null && i < ways.Length ? ways[i] : 0; float lx = ways?.Any(q => q != 0) == true ? 25 : 9; if (way != 0) Lean(r, 9, rh / 2 - 1, way); ReportPlan.Fit(r, lx, rh / 2 - 9.5f, lw - lx - 19, l[i], Body, way > 0 ? Raise : way < 0 ? Lower : i == now ? White : Ink); }
        return page;
    }

    // ---- a side's four pitches: always with its attack to the right -------------------------------------------------------------------------------------------------

    // as large as the panel: from edge to edge under a small heading (owner 24 Dec 21:07 to 21:09: "The graphs themselves should take up more of the space with a smaller, detailed header", "it would allow for less cluttered formations")
    internal const float GraphH = 25, GraphPad = 4;
    internal static (float X, float Y, float W, float H) Grass(float w, float h) { float ph = h - 2 - GraphH - GraphPad, pw = Math.Min(w - 2 - 2 * GraphPad, R(ph * 2.3f)); return (R((w - 2 - pw) / 2), GraphH, pw, ph); }
    internal static Bx Lawn(Bx t, float x, float y, float w, float h, float line = 0.4f)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Sig = "lawn" }); b.Draw = p => { const int n = 10; for (int i = 0; i < n; i++) p.Rect(w * i / n, 0, w / n + 0.6f, h, i % 2 == 0 ? 0x1C4236u : 0x1A3E33u, 1); MatchNowPlan.Lines(p, w, h, Olr.White, line, 1.1f); }; return b;
    }
    private static void Disc(Bx b, float x, float y, float d, NowSide s, NowMan m, string act)
    {
        string no = m.No.ToString(Inv); var c = b.Add(new Bx { X = R(x - d / 2), Y = R(y - d / 2), W = d, H = d, Fill = s.One, Edge = Olr.Deep, EdgeA = 0.6f, Round = d / 2, Do = act + m.Id, Lit = true, TipTitle = m.P.Is ? m.P.Name : m.Says, Tip = new() { (NowRule.Place(m.Pos) is { Length: > 0 } p ? p : "Player", m.Rating > 0 ? "Rating " + Mark(m.Rating) : "") } });
        T(c, -3, d / 2 - 1 - d * 0.38f, d + 4, no, d * 0.54f, MatchDayPlan.Ink(s.One, s.Two), true, 0);
    }

    internal static void Shape(Bx page, StageFacts f, string key, bool home, float x, float y, float w, float h, string title = "Formation")
    {
        var s = f.Now.Of(home); var t = Graph(page, f, home, key, x, y, w, h, title); var (gx, gy, gw, gh) = Grass(w, h); var b = Lawn(t, gx, gy, gw, gh, 0.22f); var men = s.Men.Where(m => Spots.Line(m.Pos).Row >= 0).ToList(); Portraits(b, f, men, gw, gh);
    }
    // The eleven with faces, the name under each (owner 1 Jan 2027, of 0.55.0: "Small formations need to be cleaner when positions are tight."). Everyone stands where the large formation has
    // him (MatchWide.Places; owner 2 Jan 2027, of 0.59.1: "This small formation is just incorrect.": since 0.56 the men of a line were shared out evenly over the width, so one alone on the
    // right stood in the middle, and wing-backs were level with the defensive midfielders). Only where names would touch do lines move apart along the pitch, each as a whole, in their order.
    // A name with no room gets smaller, then a surname stands for two: never cut off. The names have no plates
    // Where they stand is worked out once for an eleven and its names: with long names that takes some milliseconds, and the page is drawn anew with every new figure
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (float[] X, float[] Y, string[] Said, float D, float Clear, float Size)> Placings = new();
    private static void Portraits(Bx b, StageFacts f, List<NowMan> men, float gw, float gh)
    {
        int count = men.Count; if (count == 0) return; var n = f.Now; var at = MatchWide.Places(men); var line = men.Select((m, i) => at[i].Along).ToArray(); var px = new float[count]; var py = new float[count]; var said = men.Select(m => m.Says).ToArray();
        float near = gh; for (int i = 0; i < count; i++) for (int j = 0; j < i; j++) if (Math.Abs(line[i] - line[j]) * gw < 20) near = Math.Min(near, Math.Abs(at[i].Across - at[j].Across) * gh);
        float d = Math.Clamp(MathF.Floor(near - 14), 17, 26), clear = 0; void Stand() { clear = d + 13; for (int i = 0; i < count; i++) py[i] = Math.Clamp(at[i].Across * gh, (d + 14) / 2 + 1, gh - (d + 14) / 2 - 1); } Stand();
        var known = new Dictionary<(string, float), float>(); float Wide(int i, float z) => known.TryGetValue((said[i], z), out float q) ? q : known[(said[i], z)] = HomePlan.Slim(said[i], z) * 1.03f + 2;
        float Room(int i, int j, float z) { float dy = Math.Abs(py[i] - py[j]); return dy < 12.5f ? (Wide(i, z) + Wide(j, z)) / 2 + 3 : dy < clear ? ((clear > d ? Wide(py[i] < py[j] ? i : j, z) : Math.Max(Wide(i, z), Wide(j, z))) + d) / 2 + 2 : 0; }
        // false: there are names that touch however the lines stand
        bool Lie(float z)
        {
            for (int i = 0; i < count; i++) px[i] = line[i] * gw; bool fits = false;
            for (int go = 0; go < 300 && !fits; go++)
            {
                fits = true; void Shift(float of, float by) { for (int q = 0; q < count; q++) if (line[q] == of) px[q] += by; }
                for (int i = 0; i < count; i++) for (int j = 0; j < count; j++) if (line[i] < line[j] && Room(i, j, z) - (px[j] - px[i]) is > 0.25f and var less) { fits = false; Shift(line[i], -less / 2); Shift(line[j], less / 2); }
                for (int i = 0; i < count; i++) { float half = Math.Max(d, Wide(i, z)) / 2 + 1, by = Math.Clamp(px[i], half, gw - half) - px[i]; if (Math.Abs(by) > 0.25f) { fits = false; Shift(line[i], by); } }
            }
            return fits;
        }
        // as large as all of them have room for: to the next one at about the same height, and to the edge
        float Free(int i, float z) { float free = 2 * Math.Min(px[i], gw - px[i]) - 2; for (int j = 0; j < count; j++) if (j != i && Math.Abs(px[i] - px[j]) > 4 && Math.Abs(py[i] - py[j]) < clear) free = Math.Min(free, 2 * Math.Abs(px[i] - px[j]) - (Math.Abs(py[i] - py[j]) < 12.5f ? Math.Min(Wide(j, z), 1.1f * Math.Abs(px[i] - px[j])) : d) - 5); return free; }
        // no name on a face either: smaller faces where that helps; with very long names the lower half of a face may be touched
        float size = 12.5f; string key = $"{gw} {gh} {string.Join("|", men.Select(m => $"{m.Pos} {m.No} {m.Says}"))}"; if (Placings.TryGetValue(key, out var laid)) { (px, py, said, d, clear, size) = laid; known.Clear(); } else Settle();
        void Settle()
        {
            float whole = d; bool lies = Lie(12); while (!lies && d > 20) { d--; Stand(); lies = Lie(12); } if (!lies) { d = whole; Stand(); clear = d / 2 + 14; lies = Lie(12); } if (!lies) { for (int i = 0; i < count; i++) if (Wide(i, 12) > gw * 0.14f && MatchStage.Brief(said[i]) is var brief && brief != "") said[i] = brief; float z = 12; while (!Lie(z) && z > 10) z -= 0.5f; }
            while (size > 10 && Enumerable.Range(0, count).Any(i => Wide(i, size) > Free(i, size))) size -= 0.5f;
            // a team of very long names: who still has no room at the smallest size shows the shirt's number, and the one beside him too where that isn't enough, the name is under the mouse
            float Least(int i) { float z = size; while (z > 9 && Wide(i, z) > Free(i, z)) z -= 0.5f; return Wide(i, z); }
            for (int go = 0; go < 2; go++) for (int i = 0; i < count; i++) for (int j = 0; j < i; j++) if (Math.Abs(py[i] - py[j]) < 12.5f && Math.Abs(px[i] - px[j]) < (Least(i) + Least(j)) / 2 - 2) { int q = Least(i) >= Least(j) ? i : j; said[q] = men[q].No.ToString(Inv); }
            if (Placings.Count > 40) Placings.Clear(); Placings[key] = (px, py, said, d, clear, size);
        }
        for (int i = 0; i < count; i++)
        {
            var m = men[i]; float z = size, top = R(py[i] - (d + 14) / 2); while (z > 9 && Wide(i, z) > Free(i, z)) z -= 0.5f; float w = R(Wide(i, z)), x = R(px[i] - d / 2); Faced(b, x, top, d, m, n);
            b.Add(new Bx { X = R(px[i] - w / 2), Y = top + d + R(7 - z * 0.62f), W = w, H = R(z * 1.25f), Text = said[i], Size = z, Ink = White, Bold = true, Narrow = true, Align = 0 });
            b.Add(new Bx { X = x, Y = top, W = d, H = d, Do = "man:" + m.Id, Lit = true, Round = d / 2, TipTitle = m.P.Is ? m.P.Name : m.Says, Tip = new() { (NowRule.Place(m.Pos), m.Rating > 0 ? "Rating " + Mark(m.Rating) : "") } });
        }
    }

    private static void Net(Bx page, StageFacts f, string key, bool home, float x, float y, float w, float h)
    {
        var s = f.Now.Of(home); var t = Graph(page, f, home, key, x, y, w, h, "Passes"); var (gx, gy, gw, gh) = Grass(w, h); var b = Lawn(t, gx, gy, gw, gh); var n = s.Net;
        if (n == null || n.Men.Count == 0) { Later(b, gw, gh, f.Now.Wait ?? "Comes after a few minutes"); return; }
        Passing(b, f, home, gw, gh, Math.Clamp(R(gh * 0.13f), 16, 27), null);
    }
    private static void Later(Bx b, float w, float h, string s) { float z = Body; while (z > 10 && Room(s, z) > w - 8) z -= 0.5f; float bw = Math.Min(w, Room(s, z) + 16); b.Add(new Bx { X = (w - bw) / 2, Y = h / 2 - 13, W = bw, H = 26, Fill = Back, FillA = 0.7f, Round = 4 }); T(b, 0, h / 2 - z * 0.7f, w, s, z, Ink, false, 0); }
    // Where each stood as he passed, a line between those who found each other often. only: the one it is about
    internal static void Passing(Bx b, StageFacts f, bool home, float w, float h, float d, NowMan only)
    {
        var s = f.Now.Of(home); var n = s.Net; int m = n.Men.Count, me = only == null ? -1 : n.Men.FindIndex(q => q.No == only.No); float[] px = new float[m], py = new float[m], pr = new float[m]; for (int i = 0; i < m; i++) { pr[i] = d / 2; px[i] = Math.Clamp(n.Men[i].X * w, d / 2 + 2, w - d / 2 - 2); py[i] = Math.Clamp(n.Men[i].Y * h, d / 2 + 2, h - d / 2 - 2); }
        MatchNowPlan.Apart(px, py, pr, w, h); uint c = MatchNowPlan.Mark(f.Now, home); var links = n.Links.Where(l => me < 0 ? l.Level >= 2 : l.A == me || l.B == me).ToList();
        b.Add(new Bx { W = w, H = h, Sig = string.Join(";", links.Select(l => $"{l.A}-{l.B}-{l.Level}")) + string.Join(";", px.Concat(py).Select(v => v.ToString("0", Inv))) + c, Draw = p => { foreach (var l in links) p.Line(px[l.A], py[l.A], px[l.B], py[l.B], c, 0.3f + 0.14f * Math.Min(5, l.Level), 0.8f + 0.9f * l.Level); } });
        for (int i = 0; i < m; i++) { var q = n.Men[i]; if ((s.Men.Find(z => z.No == q.No) ?? s.Rest.Find(z => z.No == q.No)) is { } man) Disc(b, px[i], py[i], d, s, man, "man:"); }
    }

    // FM's places for shots as boxes on the pitch, each with how many and how good. Metres: out from the goal line, across from their left
    private static readonly (float Out, float To, float From, float Till)[] Zone = { (0, 16.5f, 11, 25), (0, 16.5f, 25, 43), (0, 16.5f, 43, 57), (16.5f, 32, 6, 34), (16.5f, 32, 34, 62), (32, 48, 14, 54) };
    private static void Shots(Bx page, StageFacts f, string key, bool home, float x, float y, float w, float h, string title = "Shots")
    {
        var s = f.Now.Of(home); var z = NowRule.Zones(s.Shots); var t = Graph(page, f, home, key, x, y, w, h, title); var (gx, gy, gw, gh) = Grass(w, h); Boxed(Lawn(t, gx, gy, gw, gh), f, home, z, gw, gh, 1);
    }
    private static void Boxed(Bx b, StageFacts f, bool home, (int N, double Xg)[] z, float gw, float gh, float k1)
    {
        uint c = MatchNowPlan.Mark(f.Now, home); double most = Math.Max(0.15, z.Max(q => q.Xg)); float k = gw / 105, v = gh / 68;
        for (int i = 0; i < z.Length; i++)
        {
            if (z[i].N == 0) continue; var q = Zone[i]; float a = 0.3f + 0.65f * (float)Math.Min(1, z[i].Xg / most), bx = gw - q.To * k, bw = (q.To - q.Out) * k, by = q.From * v, bh = (q.Till - q.From) * v; uint ink = MatchDayPlan.Ink(Mix(0x1C4236, c, a), White);
            var r = b.Add(new Bx { X = bx, Y = by, W = bw, H = bh, Fill = c, FillA = a, TipTitle = z[i].N == 1 ? "1 shot from here" : $"{z[i].N} shots from here", Tip = new() { ("Expected goals", z[i].Xg.ToString("0.00", Inv)) } }); bool two = bh > 27 * k1; T(r, 0, bh / 2 - (two ? 16 : 9.5f) * k1, bw, z[i].N.ToString(Inv), 13.5f * k1, ink, true, 0); if (two) T(r, -4, bh / 2 - 1, bw + 8, z[i].Xg.ToString("0.00", Inv), 11 * k1, ink, false, 0);
        }
    }

    private static void Heat(Bx page, StageFacts f, string key, bool home, float x, float y, float w, float h)
    {
        var t = Graph(page, f, home, key, x, y, w, h, "Heat map"); var (gx, gy, gw, gh) = Grass(w, h); Warm(Lawn(t, gx, gy, gw, gh), f, home, gw, gh);
    }
    private static void Warm(Bx b, StageFacts f, bool home, float gw, float gh)
    {
        var s = f.Now.Of(home).Heat; if ((s.Right ?? (home ? s.Pic : null)) is { } pic) b.Add(new Bx { W = gw, H = gh, Pic = pic }); else { Later(b, gw, gh, s.None ? "No data for this match" : f.Now.Wait is { } wait ? wait : f.Now.Minute > 3 ? "Loading" : "Comes after a few minutes"); return; }
        b.TipTitle = "Heat map"; b.Tip = s.Thirds is { } p ? new() { ("Own third", p[0] + "%"), ("Middle third", p[1] + "%"), ("Final third", p[2] + "%") } : new();
    }
}
