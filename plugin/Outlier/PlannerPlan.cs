using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// What was chosen on the Squad Planner, and where things stand in it as it was drawn last
internal sealed class PlannerView
{
    public string Mode = "pitch", From = "squad", Menu = "", Man = "", Said = "", Sort = ""; public int Season, Seat = -1, Filter, Undo, Tray, Side; public bool Form, Sending, Theirs;
    public string Drag = "", DragFrom = ""; public int DragSeason;              // who is being carried, and from which place of the page
    public ColumnBook Cols = new(); public ColPick Pick = new(); public Func<string, string, ColVal> Of; public Func<string, string, bool> Known;
    public readonly List<PlanSpot> Spots = new();
    public readonly List<(string Key, Bx B, float X, float Y)> Moves = new();       // what goes to its new place when it stands somewhere else than before: its name, its box, where it is on the page
}
// Kind: "card" a place on the pitch, "cell" one of All Seasons, "side" the list of the chosen place, "tray" those without a place, "man" a player's row in one of them
internal sealed class PlanSpot { public string Kind = "", Man = "", In = ""; public int Season, Seat = -1, K; public float X, Y, W, H; internal bool Has(float x, float y) => x >= X && x < X + W && y >= Y && y < Y + H; }

// Recruitment > Squad Planner, drawn (Fm Skin/screens/squad-planner/v1; "Build it as drawn", 1 Jan 2027). PlannerPages shows it, PlannerRule says what it says
internal static partial class PlannerPlan
{
    internal const float MinW = 1400, MinH = 800, Left = 14, Top = 12, Gap = 12, TopH = 62, TrayH = 62, ColumnW = 246; private const uint In = 0x6FB6FF, OutInk = 0xFF8A8D;
    internal static bool Wide_(float w) => w >= 1900;
    internal static float SideW(float w) => Wide_(w) ? 560 : 432;
    private static float R(float v) => (float)Math.Round(v);
    private static uint Ink(PlannerRule.Tone t) => t switch { PlannerRule.Tone.Warn => Olr.Gold, PlannerRule.Tone.Bad => Olr.BadText, _ => Soft };

    internal static Bx Build(PlanFacts f, PlannerView v, float w, float h)
    {
        v.Spots.Clear(); v.Moves.Clear(); bool big = Wide_(w); if (v.Seat >= f.Seats.Count) v.Seat = -1; if (v.Seat < 0 && f.Seats.Count > 0) v.Seat = First(f, v.Season);
        var page = new Bx { W = w, H = h, Pick = "" }; TopBar(page, f, v, w, big); float y = Top + TopH + Gap, bh = h - y - Top, pw = w - 2 * Left;
        if (v.Mode == "list") List(page, f, v, w, h, y, pw, bh);
        else if (v.Mode == "all") { All(page, f, v, Left, y, pw, bh - TrayH, big); Tray(page, f, v, Left, y + bh - TrayH, pw, big); }
        else { float sw = SideW(w); pw -= sw + Gap; if (big) { Column(page, f, v, Left, y, ColumnW, bh); Pitch(page, f, v, Left + ColumnW + Gap, y, pw - ColumnW - Gap, bh, big); } else { Pitch(page, f, v, Left, y, pw, bh - TrayH, big); Tray(page, f, v, Left, y + bh - TrayH, pw, big); } Side(page, f, v, Left + pw + Gap, y, sw, bh, big); }
        if (v.Drag != "") Aims(page, f, v); Menu(page, f, v, w, h, big); return page;
    }
    // The place looked at first: one that lacks somebody
    private static int First(PlanFacts f, int season) { int i = f.PlansIn ? f.Seats.FindIndex(s => PlannerRule.Gap(f, season, s) is "Nobody for this place" or "No cover") : -1; return Math.Max(0, i); }

    // ---- the bar on top -------------------------------------------------------------------------------------------------------------------------------------------------------

    private static string GapWords(int n) => n == 0 ? "no gaps" : n == 1 ? "1 gap" : $"{n} gaps";
    private static void TopBar(Bx page, PlanFacts f, PlannerView v, float w, bool big)
    {
        float iw = w - 2 * Left, sw = big ? 196 : 158; var t = page.Add(new Bx { Key = "top", X = Left, Y = Top, W = iw, H = TopH, Fill = Tile, Edge = Edge, Round = 8 });
        var on = t.Add(new Bx { X = v.Season * sw, W = sw, H = TopH - 2, Fill = Olr.Picked, Round = Olr.InPanel }); on.Add(new Bx { X = 1, Y = TopH - 5, W = sw - 2, H = 3, Fill = Olr.Accent }); v.Moves.Add(("season", on, Left + v.Season * sw, Top));
        for (int i = 0; i < PlannerRule.Seasons; i++)
        {
            var b = t.Add(new Bx { X = i * sw, W = sw - 1, H = TopH - 2, Do = i == v.Season && v.Mode != "all" ? null : $"season:{i}", Lit = i != v.Season }); T(b, 18, 9, sw - 24, PlannerRule.Names[i], big ? 16 : 15, i == v.Season ? White : Soft, true); string y = PlannerRule.Years(f, i); int n = PlannerRule.Gaps(f, i);
            float yw = Wide(y + ", ", 13) * 0.9f; T(b, 18, 31, yw + 6, y == "" ? "" : y + ",", 13, Soft); if (f.PlansIn) T(b, 18 + (y == "" ? 0 : yw + 4), 31, sw - 24 - yw, GapWords(n), 13, n > 0 ? Olr.Gold : Soft); t.Add(new Bx { X = (i + 1) * sw - 1, W = 1, H = TopH - 2, Fill = Olr.Rule });
        }
        float x = 3 * sw + 14; x = Switch(t, x, 13, 34, 14, new[] { ("pitch", "Pitch"), ("all", "All Seasons"), ("list", "List") }, v.Mode, "mode:");
        float right = iw - 2 - 14; string copy = big ? $"Copy {PlannerRule.Names[v.Season]} plan to" : "Copy plan to"; right = Drop(t, right, 13, copy, "copy", v) - 10; string tac = f.Tactics.Find(q => q.No == f.Tactic).Name ?? ""; if (tac != "") right = Drop(t, right, 13, TrainingPlan.Fitted(tac, big ? 230 : v.Theirs && v.Said != "" ? 100 : 200, 13), "tactic", v) - 10;
        const float uw = 64; right -= uw; if (v.Undo > 0 && !v.Sending) RecruitDraw.Button(t, right, 13, uw, "Undo", "undo"); else { var b = t.Add(new Bx { X = right, Y = 13, W = uw, H = 34, Edge = Olr.Edge, Round = 4 }); T(b, 0, 7, uw - 2, "Undo", 13, Olr.Dim, false, 0); } right -= 18;
        if (v.Said != "") { if (v.Theirs) { const float fw = 92; right -= fw; RecruitDraw.Button(t, right, 13, fw, "FM's Page", "theirs"); right -= 12; } float room = right - x - 14; T(t, right - room, 20, room, v.Theirs && Wide(v.Said, 13.5f) > room ? "Refused by FM" : TrainingPlan.Fitted(v.Said, room, 13.5f), 13.5f, Olr.Amber, false, 1); return; }
        if (big && PlannerRule.Average(f, v.Season) is { Known: true } a) { RecruitDraw.Stars(t, right - 74, 30, a); const string s = "Team average ability"; T(t, right - 84 - Wide(s, 13.5f), 20, Wide(s, 13.5f), s, 13.5f, Soft, false, 1); }
    }
    // Choices in one piece; returns where it ends
    private static float Switch(Bx p, float x, float y, float h, float size, (string Key, string Name)[] all, string on, string act)
    {
        var w = all.Select(q => R(Wide(q.Name, size) * 0.94f + (size > 13 ? 30 : 22))).ToArray(); var b = p.Add(new Bx { X = x, Y = y, W = w.Sum() + 2, H = h, Edge = Olr.ActionEdge, Round = 5, Clip = true }); float at = 0;
        for (int i = 0; i < all.Length; i++) { bool me = all[i].Key == on; var q = b.Add(new Bx { X = at, W = w[i], H = h - 2, Fill = me ? Olr.Main : null, Do = me ? null : act + all[i].Key, Lit = !me }); T(q, 0, R((h - 2 - size * 1.4f) / 2), w[i], all[i].Name, size, me ? White : Txt, me, 0); at += w[i]; if (i < all.Length - 1) b.Add(new Bx { X = at - 1, W = 1, H = h - 2, Fill = Olr.ActionEdge }); }
        return x + w.Sum() + 2;
    }
    private static float Drop(Bx p, float right, float y, string s, string menu, PlannerView v, float h = 34)
    {
        float w = Wide(s, 13) + 50; var b = p.Add(new Bx { X = right - w, Y = y, W = w, H = h, Fill = v.Menu == menu ? Olr.Lifted : Olr.Bar, Edge = Olr.ActionEdge, Round = 4, Do = "menu:" + menu, Lit = true }); T(b, 13, R((h - 2) / 2 - 9), w - 38, s, 13);
        b.Add(new Bx { X = w - 25, Y = R(h / 2 - 5), W = 11, H = 8, Draw = d => d.Path(new float[] { 1, 1, 5.5f, 6, 10, 1 }, Olr.Text, 1, 1.5f) }); return right - w;
    }
    private static void Menu(Bx page, PlanFacts f, PlannerView v, float w, float h, bool big)
    {
        if (v.Menu == "") return; List<(string, string, bool)> l; float x, y;
        switch (v.Menu)
        {
            case "tactic": l = f.Tactics.Select(t => (t.Name, "tactic:" + t.No, t.No == f.Tactic)).ToList(); x = w - Left - 14 - Wide(big ? $"Copy {PlannerRule.Names[v.Season]} plan to" : "Copy plan to", 13) - 54; y = Top + 52; break;
            case "copy": l = Enumerable.Range(0, 3).Where(i => i != v.Season).Select(i => (PlannerRule.Names[i], $"copy:{i}", false)).Append(("Both", "copy:both", false)).ToList(); x = w - Left - 14; y = Top + 52; break;
            case "filter": l = PlannerRule.Filters.Select((s, i) => (s, $"filter:{i}", i == v.Filter)).ToList(); x = w - Left - 14; y = v.Spots.Find(s => s.Kind == "filter") is { } at ? at.Y : 400; break;
            default: return;
        }
        float mw = Math.Max(190, l.Max(q => Wide(q.Item1, 13.5f)) + 34), mh = l.Count * 34 + 12; x = Math.Max(8, x - mw); if (y + mh > h - 8) y = h - 8 - mh;
        var m = page.Add(new Bx { Key = "menu", W = w, H = h, Do = "menu:" }); var b = m.Add(new Bx { X = x, Y = y, W = mw, H = mh, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 6, Do = "menu:stay" });
        for (int i = 0; i < l.Count; i++) { var q = b.Add(new Bx { X = 5, Y = 5 + i * 34, W = mw - 12, H = 34, Round = 4, Do = l[i].Item2, Lit = true, Fill = l[i].Item3 ? Olr.Picked : null }); T(q, 11, 7, mw - 26, l[i].Item1, 13.5f, l[i].Item3 ? White : Txt); }
    }

    // ---- a player's row ---------------------------------------------------------------------------------------------------------------------------------------------------------

    // the whole name, a little smaller where it has to be, before it is shortened
    private static string Short(string name, float w, ref float size, bool bold) { float z = size; while (z > 13 && Full(name, z, bold) > w) z -= 0.5f; if (Full(name, z, bold) <= w) { size = z; return name; } string s = Fitted(name, w, size, bold); if (Full(s, size, bold) > w) size = Math.Max(9.5f, size * w / Full(s, size, bold) - 0.1f); return s; }
    // A role where there is little room for it: smaller, then without what the position beside it says already
    private static void RoleAt(Bx p, float x, float y, float w, string s, uint ink, float size = 13)
    {
        float z = size; string q = s; while (z > 11f && Wide(q, z) > w) z -= 0.5f; if (Wide(q, z) > w) { z = size; foreach (string end in new[] { " Centre-Back", " Full-Back", " Wing-Back", " Goalkeeper", " Midfielder", " Forward" }) if (q.EndsWith(end, StringComparison.Ordinal)) { q = q.Substring(0, q.Length - end.Length); break; } while (z > 11f && Wide(q, z) > w) z -= 0.5f; q = TrainingPlan.Fitted(q, w, z); }
        var t = T(p, x, y + (size - z) * 0.6f, w, q, z, ink); if (q != s) { t.TipTitle = "In possession"; t.Tip = new() { ("", s) }; }
    }
    // f0: how large the face is; under: a line of words under the name; one: a number and one star in the place of five
    private static void Row(Bx p, PlanFacts f, PlannerView v, string id, int season, PlanSeat s, int seat, int k, string kind, float x, float y, float w, float h, float face, float size, bool bold, bool under, bool one, float px, float py)
    {
        var m = f.Man(id); bool gone = m != null && PlannerRule.Gone(f, m, season), carried = v.Drag == id && v.DragSeason == season && v.DragFrom == $"{kind}{seat}"; var r = p.Add(new Bx { X = x, Y = y, W = w, H = h, Round = 5, Lit = true, Hand = true, Do = $"man:{season}:{seat}:{id}", Faint = carried ? 0.3f : gone ? 0.62f : 1 });
        v.Spots.Add(new PlanSpot { Kind = "man", In = kind, Man = id, Season = season, Seat = seat, K = k, X = px + x, Y = py + y, W = w, H = h }); v.Moves.Add(($"{kind switch { "side" => "s", _ => "p" }}{(kind == "cell" ? season.ToString() : "")}{id}", r, px + x, py + y)); if (v.Man == id && kind != "cell") r.Fill = Olr.Lifted;
        r.Add(new Bx { X = 5, Y = R((h - face) / 2), W = face, H = face, Face = m?.P ?? new Named() }); if (m is { Own: false }) r.Add(new Bx { X = 3, Y = R((h - face) / 2) - 2, W = face + 4, H = face + 4, Edge = Olr.Accent, Round = (face + 4) / 2 });
        var word = PlannerRule.Word(f, m, season); float right = w - 5, nx = 5 + face + 6; DealRule.Stars a = s == null ? m?.Now ?? default : f.At(id, season, s.List); if (s == null || !a.Known && m is { } q0 && season == 0 && !PlannerRule.Plays(q0, s)) a = s == null ? a : default;
        if (one) { right -= 30; if (a.Known) { T(r, right - 8, R(h / 2) - 9.5f, 26, a.Value.ToString("0.#", Inv), 13, White, true, 1); r.Add(new Bx { X = right + 19, Y = R(h / 2) - 7, W = 12, H = 12, Clip = true, Draw = StarOne }); } right -= 9; }
        else { right -= 72; if (a.Known) r.Add(new Bx { X = right, Y = R(h / 2) - 8, W = 72, H = 16, Stars = DealRule.Stars.Halves(Math.Round(a.Value * 2), Math.Round(a.Value * 2)) }); else if (m is { Own: false }) T(r, right - 4, R(h / 2) - 9, 76, "Not scouted", 12, Mute, false, 1); right -= 6; }
        if (!under && m != null && word.Tone != PlannerRule.Tone.Plain) { string e = gone ? m.End.Year.ToString(Inv) : $"\u2019{m.End.Year % 100:00}"; float ew = Wide(e, 12) + 8; var t = r.Add(new Bx { X = right - ew, Y = R(h / 2) - 9, W = ew, H = 18, Fill = Ink(word.Tone), FillA = 0.18f, Round = 3, TipTitle = m.P.Name, Tip = new() { ("", word.Words) } }); T(t, 0, 0.5f, ew, e, 12, Ink(word.Tone), false, 0); right -= ew + 4; }
        uint ink = m is { Out: true } && season == 0 ? OutInk : m is { In: true } ? In : bold ? White : Txt; string name = m == null || !m.P.Is ? "" : Short(m.P.Name, right - nx, ref size, bold); float ny = under ? R(h / 2 - size * 1.4f + 3) : R((h - size * 1.4f) / 2); T(r, nx, ny, right - nx, name, size, ink, bold);
        if (gone && name != "") r.Add(new Bx { X = nx, Y = ny + R(size * 0.75f), W = Math.Min(right - nx, Wide(name, size, bold) * 0.86f), H = 1, Fill = Olr.Bad }); if (under) T(r, nx, ny + size * 1.4f - 1, right - nx, TrainingPlan.Fitted(word.Words, right - nx, 12), 12, Ink(word.Tone));
    }
    private static void StarOne(IPen d) { var p = new float[20]; for (int i = 0; i < 10; i++) { double a = Math.PI * (i / 5.0 - 0.5), r = i % 2 == 0 ? 6 : 2.7; p[2 * i] = 6 + (float)(r * Math.Cos(a)); p[2 * i + 1] = 6.3f + (float)(r * Math.Sin(a)); } d.Area(p, Olr.Amber, 1); }

    // ---- the pitch --------------------------------------------------------------------------------------------------------------------------------------------------------------

    // Upright, as on Tactics: our goal at the bottom. Cards stand a row each; where the formation has six rows they are a little lower
    internal static float CardW(float w) => Math.Min(236, (float)Math.Floor(w * (PlannerRule.Room - 0.2f) / 100));
    private static void Ground(IPen d, float w, float h)
    {
        const float a = 0.22f, t = 1.3f; const uint c = Olr.White; float m = w / 2; d.Path(new[] { 0.6f, 0.6f, w - 0.6f, 0.6f, w - 0.6f, h - 0.6f, 0.6f, h - 0.6f }, c, a, t, true); d.Line(0, h / 2, w, h / 2, c, a, t); d.Ring(m, h / 2, h * 0.12f, c, a, t);
        foreach (int s in new[] { 0, 1 })
        {
            float Y(float y) => s == 0 ? y : h - y; void Box(float bw, float bh) => d.Path(new[] { m - bw, Y(0.6f), m - bw, Y(bh), m + bw, Y(bh), m + bw, Y(0.6f) }, c, a, t); Box(h * 0.36f, h * 0.15f); Box(h * 0.16f, h * 0.05f);
            var arc = new float[22]; for (int i = 0; i < 11; i++) { double g = Math.PI * (0.21 + 0.058 * i); arc[2 * i] = m + (float)Math.Cos(g) * h * 0.1f; arc[2 * i + 1] = Y(h * 0.15f + ((float)Math.Sin(g) - 0.613f) * h * 0.1f); } d.Path(arc, c, a, t);
        }
    }
    private static void Pitch(Bx page, PlanFacts f, PlannerView v, float x, float y, float w, float h, bool big)
    {
        var g = page.Add(new Bx { Key = "ground", X = x, Y = y, W = w, H = h, Fill = Olr.Pitch, Edge = Edge, Round = 8, Clip = true }); for (int i = 1; i < 10; i += 2) g.Add(new Bx { Y = R(i * h / 10), W = w, H = R(h / 10), Fill = Olr.PitchMown, FillA = 0.55f }); g.Add(new Bx { X = 14, Y = 12, W = w - 30, H = h - 26, Sig = $"{w}x{h}", Draw = d => Ground(d, w - 30, h - 26) });
        if (!f.PlansIn || f.Seats.Count == 0) { g.Add(new Bx { X = 0, Y = h / 2 - 12, W = w, H = 24, Text = f.PlansIn ? "FM has no plan for this tactic" : "Reading your plans\u2026", Size = 15, Align = 0, Ink = White }); return; }
        float cw = CardW(w), rows = f.Seats.Max(s => s.Y) + 1, step = (h - 8) / rows, most = step - 8; bool low = most < 126; float headR = low ? 24 : 29, oneH = low ? 38 : 47, lineH = low ? 20 : 25, face = low ? 32 : 38;
        // how high each card is: no higher than its row
        (float H, int Fit, bool Cut, bool None) Size(PlanSeat s)
        {
            int n = PlannerRule.Of(f, v.Season, s).Count, more = Math.Max(0, n - 1); bool none = PlannerRule.Live(f, v.Season, s).Count <= 1; float ch = headR + 7 + (n > 0 ? oneH : 0) + (none ? 34 : 0); if (none && ch > most) { none = false; ch -= 34; } int fit = Math.Max(0, (int)((most - ch) / lineH)); bool cut = more > fit; if (cut) fit = Math.Max(0, fit - 1);
            return (ch + (cut ? fit + 1 : more) * lineH, fit, cut, none);
        }
        for (int i = 0; i < f.Seats.Count; i++)
        {
            var s = f.Seats[i]; var l = PlannerRule.Of(f, v.Season, s); string gap = PlannerRule.Gap(f, v.Season, s); var (ch, fit, cut, none) = Size(s);
            float cx = R(Math.Clamp(x + w * s.X / 100 - cw / 2, x + 6, x + w - cw - 6)), cy = R(Math.Clamp(y + h - 4 - step * (s.Y + 0.5f) - ch / 2, y + 5, y + h - ch - 5)); bool on = i == v.Seat; uint edge = on ? gap != "" ? Olr.Gold : Olr.White : gap != "" ? Olr.Gold : Olr.EdgeStrong;
            var c = page.Add(new Bx { Key = "card" + i, X = cx, Y = cy, W = cw, H = ch, Fill = Olr.Well, FillA = 0.96f, Edge = edge, EdgeA = on ? 1 : gap != "" ? 0.7f : 1, Round = 7, Do = $"seat:{i}" }); v.Spots.Add(new PlanSpot { Kind = "card", Season = v.Season, Seat = i, X = cx, Y = cy, W = cw, H = ch });
            if (on) c.Add(new Bx { X = 0, Y = 0, W = cw - 2, H = ch - 2, Edge = edge, Round = 6 }); float pw = PillW(s.At), up = low ? 2.5f : 0; RecruitDraw.Pos(c, 5, 15 - up, s.At, pw); string role = PlannerRule.Role(s.Role); if (role == "") role = s.At.Title; RoleAt(c, pw + 13, 5.5f - up, cw - pw - 20, gap != "" ? gap : role, gap != "" ? Olr.Gold : Olr.Second);
            c.Add(new Bx { Y = headR, W = cw - 2, H = 1, Fill = Olr.Rule }); float ry = headR + 3; for (int k = 0; k < l.Count && k <= fit; k++) { bool first = k == 0; float rh = first ? oneH : lineH; Row(c, f, v, l[k], v.Season, s, i, k, "card", 4, ry, cw - 10, rh, first ? face : low ? 18 : 20, first ? big ? 15 : 14 : 13.5f, first, first, true, cx + 1, cy + 1); ry += rh; }
            if (cut) { T(c, 36, ry + (lineH - 19) / 2, cw - 46, $"{l.Count - 1 - fit} more", 13, Soft); ry += lineH; } if (none) { var b = c.Add(new Bx { X = 6, Y = ry + 1, W = cw - 14, H = 29, Edge = Olr.ActionEdge, Round = 5, Do = $"find:{i}", Lit = true }); T(b, 0, 4.5f, cw - 16, "Find Players", 13, Soft, false, 0); }
        }
    }
    private static float PillW(Posn.Spot s) => s.Pill.Length > 5 ? 50 : s.Pill.Length > 2 ? 46 : 34;

    // While somebody is carried: how good they would be at each place, the best of them in green, and those they can't play at put back
    private static void Aims(Bx page, PlanFacts f, PlannerView v)
    {
        var at = v.Spots.Where(s => s.Kind is "card" or "cell").ToList(); var m = f.Man(v.Drag); double best = 0; DealRule.Stars Of(PlanSpot s) => f.At(v.Drag, s.Season, f.Seats[s.Seat].List); foreach (var s in at) if (Of(s) is { Known: true, Youth: false } a) best = Math.Max(best, Math.Round(a.Value * 2));
        for (int i = 0; i < at.Count; i++)
        {
            var s = at[i]; var a = Of(s); double n = a.Known ? Math.Round(a.Value * 2) : double.NaN; bool far = a.Known && !a.Youth ? n < 2 : !PlannerRule.Plays(m, f.Seats[s.Seat]), top = !far && n == best && best > 0; if (!far && !top && (!a.Known || s.Kind == "cell")) continue;
            var t = page.Add(new Bx { Key = "aim" + i, X = s.X - 1, Y = s.Y - (s.Kind == "card" ? 21 : 0), W = s.W + 2, H = s.H + (s.Kind == "card" ? 22 : 2) }); float oy = s.Kind == "card" ? 20 : 0; t.Add(new Bx { Y = oy, W = s.W + 2, H = s.H + 2, Round = s.Kind == "card" ? 8 : 2, Fill = far ? Olr.Deep : null, FillA = 0.6f, Edge = top ? Olr.Good : null });
            if (top) t.Add(new Bx { X = 1, Y = oy + 1, W = s.W, H = s.H, Edge = Olr.Good, Round = s.Kind == "card" ? 7 : 2 }); if (s.Kind != "card" || far || !a.Known) continue; var c = t.Add(new Bx { X = s.W - 92, W = 94, H = 26, Fill = Olr.Deep, Edge = top ? Olr.Good : Olr.Accent, Round = 13 }); c.Add(new Bx { X = 10, Y = 4, W = 72, H = 16, Stars = DealRule.Stars.Halves(n, n) });
        }
    }

    // ---- those without a place ---------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Tray(Bx page, PlanFacts f, PlannerView v, float x, float y, float w, bool big)
    {
        var t = page.Add(new Bx { Key = "tray", X = x, Y = y + 4, W = w, H = TrayH - 4, Fill = Tile, Edge = Edge, Round = 8 }); v.Spots.Add(new PlanSpot { Kind = "tray", Season = v.Season, X = x, Y = y, W = w, H = TrayH }); const string head = "Not in the plan"; RecruitDraw.Head3(t, 14, 17, 130, head); float at = 138, end = w - 14;
        var l = f.PlansIn && f.MenIn ? PlannerRule.Out(f, v.Season) : new(); if (l.Count == 0) { T(t, at, 17, w - at - 20, !f.PlansIn || !f.MenIn ? "Reading your players\u2026" : "Everyone has a place", 14, Soft); return; }
        float[] Of(PlanMan m) { string n = Fitted(m.P.Name, 170, 13.5f); return new[] { Math.Max(Wide(n, 13.5f), Wide((m.Out && v.Season == 0 ? "Out on loan, " : "") + m.Words.Split(',')[0], 12)) + 50 + (big ? 84 : 46) }; } float all = l.Sum(m => Of(m)[0] + 7); bool pages = at + all > end; if (pages) end -= 74; if (v.Tray >= l.Count) v.Tray = Math.Max(0, l.Count - 1); int i = pages ? v.Tray : 0, from = i;
        for (; i < l.Count; i++)
        {
            float cw = Of(l[i])[0]; if (at + cw > end && i > from) break; var m = l[i]; var c = t.Add(new Bx { X = at, Y = 6, W = cw, H = 43, Fill = Olr.Bar, Edge = Olr.Rule, Round = 5 }); bool carried = v.Drag == m.Id && v.DragFrom == "tray-1"; if (carried) c.Faint = 0.3f; else c.Lit = c.Hand = true; c.Do = $"man:{v.Season}:-1:{m.Id}";
            v.Spots.Add(new PlanSpot { Kind = "man", In = "tray", Man = m.Id, Season = v.Season, X = x + at, Y = y + 11, W = cw, H = 43 }); v.Moves.Add(("p" + (v.Mode == "all" ? v.Season.ToString() : "") + m.Id, c, x + at, y + 11)); if (v.Man == m.Id) c.Fill = Olr.Picked; c.Add(new Bx { X = 6, Y = 6, W = 28, H = 28, Face = m.P }); string n = Fitted(m.P.Name, 170, 13.5f);
            T(c, 40, 2, cw - 46 - (big ? 78 : 44), n, 13.5f, m.Out && v.Season == 0 ? OutInk : m.In ? In : Txt); T(c, 40, 20, cw - 46 - (big ? 78 : 44), TrainingPlan.Fitted((m.Out && v.Season == 0 ? "Out on loan, " : "") + m.Words.Split(',')[0], cw - 46 - (big ? 78 : 44), 12), 12, Soft);
            if (m.Now.Known) { if (big) c.Add(new Bx { X = cw - 82, Y = 12.5f, W = 72, H = 16, Stars = RecruitDraw.Both(m.Now, default) }); else { T(c, cw - 50, 11, 26, m.Now.Value.ToString("0.#", Inv), 13, White, true, 1); c.Add(new Bx { X = cw - 20, Y = 13.5f, W = 12, H = 12, Draw = StarOne }); } } at += cw + 7;
        }
        if (!pages) return; void Arrow(float ax, string s, bool can, string act) { if (can) RecruitDraw.Button(t, ax, 12, 32, s, act, h: 31); else { var b = t.Add(new Bx { X = ax, Y = 12, W = 32, H = 31, Edge = Olr.Edge, Round = 4 }); T(b, 0, 5, 30, s, 13, Olr.Dim, false, 0); } } Arrow(w - 80, "<", from > 0, "tray:-"); Arrow(w - 44, ">", i < l.Count, $"tray:{i}");
    }

    // The same beside the pitch, where the screen is wide: all of them one under the other
    private static void Column(Bx page, PlanFacts f, PlannerView v, float x, float y, float w, float h)
    {
        const float rh = 46, head = 42; var t = page.Add(new Bx { Key = "tray", X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 }); float iw = w - 2; Band(t, iw, head); v.Spots.Add(new PlanSpot { Kind = "tray", Season = v.Season, X = x, Y = y, W = w, H = h }); RecruitDraw.Head3(t, 14, 12, 150, "Not in the plan");
        var l = f.PlansIn && f.MenIn ? PlannerRule.Out(f, v.Season) : new(); if (l.Count == 0) { T(t, 14, head + 12, iw - 28, !f.PlansIn || !f.MenIn ? "Reading your players\u2026" : "Everyone has a place", 14, Soft); return; }
        int fits = (int)((h - 2 - head) / rh); bool pages = l.Count > fits; if (v.Tray >= l.Count) v.Tray = Math.Max(0, l.Count - 1); int from = pages ? Math.Min(v.Tray, l.Count - fits) : 0; T(t, iw - 14 - (pages ? 66 : 0) - 40, 11.5f, 40, l.Count.ToString(Inv), 13, Soft, false, 1);
        if (pages) { void Arrow(float ax, string s, int to) { bool can = to != from; var b = t.Add(new Bx { X = ax, Y = 9, W = 28, H = 24, Fill = Olr.Bar, Edge = can ? Olr.ActionEdge : Olr.Edge, Round = 4, Do = can ? $"tray:{to}" : null, Lit = can }); T(b, 0, 2, 26, s, 12, can ? Txt : Olr.Dim, false, 0); } Arrow(iw - 72, "<", Math.Max(0, from - fits)); Arrow(iw - 40, ">", Math.Min(l.Count - fits, from + fits)); }
        for (int i = from; i < l.Count && i < from + fits; i++)
        {
            var m = l[i]; float ry = head + (i - from) * rh; bool carried = v.Drag == m.Id && v.DragFrom == "tray-1", on = v.Man == m.Id; var c = t.Add(new Bx { Y = ry, W = iw, H = rh, Fill = on ? Olr.Picked : null, Lit = !on && !carried, Hand = true, Faint = carried ? 0.3f : 1, Do = $"man:{v.Season}:-1:{m.Id}" }); Hair(c, 0, rh - 1, iw, 0.08f);
            v.Spots.Add(new PlanSpot { Kind = "man", In = "tray", Man = m.Id, Season = v.Season, X = x + 1, Y = y + 1 + ry, W = iw, H = rh }); v.Moves.Add(("p" + m.Id, c, x + 1, y + 1 + ry)); c.Add(new Bx { X = 10, Y = 7, W = 32, H = 32, Face = m.P }); float end = iw - 14 - (m.Now.Known ? 42 : 0), size = 14; uint ink = m.Out && v.Season == 0 ? OutInk : m.In ? In : White; string n = Short(m.P.Name, end - 50, ref size, false); T(c, 50, 4, end - 50, n, size, ink);
            T(c, 50, 23, end - 50, TrainingPlan.Fitted((m.Out && v.Season == 0 ? "Out on loan, " : "") + m.Words.Split(',')[0], end - 50, 12), 12, Soft); if (m.Now.Known) { T(c, iw - 56, 13.5f, 26, m.Now.Value.ToString("0.#", Inv), 13, White, true, 1); c.Add(new Bx { X = iw - 26, Y = 16, W = 12, H = 12, Draw = StarOne }); }
        }
    }

    // ---- the chosen place, beside the pitch -----------------------------------------------------------------------------------------------------------------------------------------

    private const float RowH = 46;
    private static void Side(Bx page, PlanFacts f, PlannerView v, float x, float y, float w, float h, bool big)
    {
        var t = page.Add(new Bx { Key = "side", X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 }); float iw = w - 2; Band(t, iw, 72); if (v.Seat < 0 || v.Seat >= f.Seats.Count) { T(t, 16, 24, iw - 32, f.PlansIn ? "Choose a place" : "Reading your plans\u2026", 15, Soft); return; }
        var s = f.Seats[v.Seat]; var l = PlannerRule.Of(f, v.Season, s); float pw = PillW(s.At); RecruitDraw.Pos(t, 16, 25, s.At, pw); T(t, 16 + pw + 10, 12, iw - pw - 40, s.At.Title, 19, White, true); string role = PlannerRule.Role(s.Role); if (role != "") T(t, 16, 42, iw - 30, "In possession: " + role, 14, Soft);
        // the place in each season
        float sw = (float)Math.Floor((iw - 28 - 16) / 3), sy = 84; const float sh = 112;
        for (int i = 0; i < 3; i++)
        {
            string gap = PlannerRule.Gap(f, i, s); var live = PlannerRule.Live(f, i, s); bool on = i == v.Season; var c = t.Add(new Bx { X = 14 + i * (sw + 8), Y = sy, W = sw, H = sh, Fill = on ? Olr.Picked : Olr.Bar, Edge = on ? Olr.Accent : Olr.Rule, Round = 6, Do = on ? null : $"season:{i}", Lit = !on }); T(c, 11, 6, sw - 16, PlannerRule.Names[i], 13, on ? White : Soft);
            c.Add(new Bx { X = 11, Y = 28, W = 30, H = 30, Fill = Olr.Rule, Round = 15 }); if (live.Count > 0) { c.Add(new Bx { X = 11, Y = 28, W = 30, H = 30, Face = f.Man(live[0])?.P ?? new Named() }); if (f.At(live[0], i, s.List) is { Known: true } a) c.Add(new Bx { X = 11, Y = 64, W = 72, H = 16, Stars = RecruitDraw.Both(a, default) }); if (f.Man(live[0]) is { P.Is: true } one) { float z = 13; string n = Short(OfferFigures.Surname(one.P.Name), sw - 54, ref z, false); T(c, 47, 33, sw - 54, n, z, Txt); } }
            T(c, 11, 85, sw - 14, TrainingPlan.Fitted(gap != "" ? gap : $"{live.Count} players", sw - 14, 13), 13, gap != "" ? Olr.Gold : Mute);
        }
        float top = sy + sh + 10; RecruitDraw.Head3(t, 16, top, 200, PlannerRule.Names[v.Season]); var (sx, ex, gx) = Cols(iw, big); if (big) { T(t, sx, top + 1, 72, "Ability", 12, Mute); T(t, ex, top + 1, 46, "Ends", 12, Mute, false, 1); T(t, gx, top + 1, 62, "Wage", 12, Mute, false, 1); }
        float foot = h - 2 - 58, addHead = 46, room = foot - top - 24 - addHead, lh = Math.Min(Math.Max(1, l.Count) * RowH, Math.Max(RowH * 3, (float)Math.Floor(room * 0.6f / RowH) * RowH)); float ly = top + 24;
        v.Spots.Add(new PlanSpot { Kind = "side", Season = v.Season, Seat = v.Seat, X = x, Y = y + ly, W = w, H = lh + 20 }); if (l.Count == 0) T(t, 16, ly + 12, iw - 32, "No players in this position", 14, Soft);
        int fits = (int)(lh / RowH), from = Math.Clamp(v.Side, 0, Math.Max(0, l.Count - fits));
        for (int k = from; k < l.Count && k - from < fits; k++) SideRow(t, f, v, l[k], s, k, l.Count, ly + (k - from) * RowH, iw, big, false, x, y); if (l.Count > fits)
        {
            void Go(float gx0, string s0, int to) { bool can = to != from; var b = t.Add(new Bx { X = gx0, Y = top - 2, W = 24, H = 22, Fill = Olr.Bar, Edge = can ? Olr.ActionEdge : Olr.Edge, Round = 4, Do = can ? $"side:{to}" : null, Lit = can }); T(b, 0, 1, 22, s0, 12, can ? Txt : Olr.Dim, false, 0); } Go(146, "<", Math.Max(0, from - fits)); string many = $"{from + 1} to {from + fits} of {l.Count}"; T(t, 174, top + 1, 84, many, 12, Mute, false, 0); Go(262, ">", Math.Min(l.Count - fits, from + fits));
        }
        // who could come in
        float ay = ly + lh + 10; t.Add(new Bx { Y = ay, W = iw, H = 1, Fill = Olr.Rule }); RecruitDraw.Head3(t, 16, ay + 14, 50, "Add"); Switch(t, 64, ay + 10, 28, 13, new[] { ("squad", "Squad"), ("short", "Shortlist"), ("ask", "Suggest") }, v.From, "from:"); if (v.From != "ask") { Drop(t, iw - 14, ay + 10, "Filter", "filter", v, 28); v.Spots.Add(new PlanSpot { Kind = "filter", X = x + iw - 90, Y = y + ay + 42, W = 0, H = 0 }); }
        float by = ay + addHead, bh = (float)Math.Floor((foot - by) / RowH) * RowH; if (v.From == "ask") Asks(t, f, by, iw); else if (v.From == "short" && !f.ShortIn || v.From == "squad" && !f.MenIn) T(t, 16, by + 12, iw - 32, v.From == "short" ? "Reading your shortlist\u2026" : "Reading your players\u2026", 14, Soft);
        else
        {
            var all = PlannerRule.Others(f, v.Season, s, v.From == "squad", v.Filter); if (all.Count == 0) T(t, 16, by + 12, iw - 32, v.From == "short" ? "Nobody on your shortlist plays here" : "Nobody else to add", 14, Soft);
            else
            {
                var li = page.Add(new Bx { Key = "others", X = x + 1, Y = y + 1 + by, W = iw, H = bh }); int season = v.Season, seat = v.Seat; v.Spots.Add(new PlanSpot { Kind = "others", Season = season, Seat = seat, X = x + 1, Y = y + 1 + by, W = iw, H = bh });
                li.Add(new Bx { W = iw, H = bh, Scrolls = true, Sig = $"planner {v.From} {seat} {season} {v.Filter}", Rows = all.Count, RowH = RowH, Holds = TrainingPeople.Said(all.Select(m => $"{m.Id}|{m.P.Name}|{m.Now.Key}|{m.Could.Key}|{f.At(m.Id, season, s.List).Key}|{PlannerRule.Word(f, m, season).Words}|{m.WageText}|{v.Man == m.Id}|{v.Drag == m.Id}")), Row = k => { var b = new Bx { Y = k * RowH, W = iw - 8, H = RowH }; SideRow(b, f, v, all[k].Id, s, k, 0, 0, iw - 8, big, true, 0, 0); return b; } });
            }
        }
        t.Add(new Bx { Y = foot, W = iw, H = 1, Fill = Olr.Rule }); float fw = (float)Math.Floor((iw - 28 - 16) / 3); RecruitDraw.Button(t, 14, foot + 12, fw, "Find Players", $"find:{v.Seat}", true); if (f.Team != null) RecruitDraw.Fm(t, 14 + fw + 8, foot + 12, fw, RecruitDraw.Do.Focus, f.Team, "Create a Focus"); float ox = 14 + 2 * (fw + 8);
        if (f.Man(v.Man) is { Own: true, Src: not null } who) RecruitDraw.Fm(t, ox, foot + 12, fw, RecruitDraw.Do.ToClubs, who.Src, "Offer to Clubs"); else { var b = t.Add(new Bx { X = ox, Y = foot + 12, W = fw, H = 34, Edge = Olr.Edge, Round = 4, TipTitle = "Offer to Clubs", Tip = new() { ("", "Choose one of your players first") } }); T(b, 0, 7, fw - 2, "Offer to Clubs", 13, Olr.Dim, false, 0); }
    }
    private static (float Stars, float Ends, float Wage) Cols(float w, bool big) => big ? (w - 12 - 26 - 8 - 62 - 6 - 46 - 10 - 72, w - 12 - 26 - 8 - 62 - 6 - 46, w - 12 - 26 - 8 - 62) : (w - 12 - 26 - 10 - 72, 0, 0);
    private static void SideRow(Bx t, PlanFacts f, PlannerView v, string id, PlanSeat s, int k, int of, float y, float w, bool big, bool add, float px, float py)
    {
        var m = f.Man(id); bool on = v.Man == id, gone = m != null && PlannerRule.Gone(f, m, v.Season), carried = v.Drag == id && v.DragFrom == (add ? "others" : "side") + v.Seat; var r = t.Add(new Bx { X = 0, Y = y, W = w, H = RowH, Fill = on ? Olr.Picked : null, Lit = !on, Hand = true, Do = $"man:{v.Season}:{v.Seat}:{id}", Faint = carried ? 0.3f : gone ? 0.62f : 1 }); if (!add) { v.Spots.Add(new PlanSpot { Kind = "man", In = "side", Man = id, Season = v.Season, Seat = v.Seat, K = k, X = px, Y = py + 1 + y, W = w, H = RowH }); v.Moves.Add(("s" + id, r, px + 1, py + 1 + y)); }
        Hair(r, 0, RowH - 1, w, 0.08f); float x = 10; if (!add) { T(r, x, 13, 18, (k + 1).ToString(Inv), 13.5f, Soft); x += 24; } r.Add(new Bx { X = x, Y = 7, W = 32, H = 32, Face = m?.P ?? new Named() }); if (m is { Own: false }) r.Add(new Bx { X = x - 2, Y = 5, W = 36, H = 36, Edge = Olr.Accent, Round = 18 }); x += 40; var (sx, ex, gx) = Cols(w + (add ? 8 : 0), big); if (add) { sx -= 8; ex -= 8; gx -= 8; }
        float arrows = add || of < 2 ? 0 : 50, end = sx - 8 - arrows; if (m?.P.Ref != null) { r.Add(new Bx { X = x, Y = 5, W = FaceIcon, H = 22, Icon = m.P }); } float nx = x + FaceIcon + 4; uint ink = m is { Out: true } && v.Season == 0 ? OutInk : m is { In: true } ? In : White; T(r, nx, 4, end - nx, m == null ? "" : Fitted(m.P.Name, end - nx, 14, true), 14, ink, true);
        var (words, tone) = PlannerRule.Word(f, m, v.Season); if (tone == PlannerRule.Tone.Plain && m is { Own: true, Playing: not "" } && !m.Out) words = double.IsNaN(m.Age) ? m.Playing : $"{m.Playing}, age {m.Age + v.Season:0}"; T(r, nx, 23, end - nx, TrainingPlan.Fitted(words, end - nx, 12), 12, Ink(tone));
        if (arrows > 0) { void Ar(float ax, bool up, bool can) { var b = r.Add(new Bx { X = ax, Y = 11, W = 22, H = 24, Fill = Olr.Bar, Edge = can ? Olr.ActionEdge : Olr.Edge, Round = 4, Do = can ? $"order:{(up ? k - 1 : k + 1)}:{id}" : "stay", Lit = can, FillA = can ? 1 : 0.4f, TipTitle = m?.P.Name, Tip = can ? new() { ("", up ? "Move up" : "Move down") } : null }); uint c = can ? Olr.Text : Olr.Dim; b.Add(new Bx { X = 5, Y = 7, W = 10, H = 8, Sig = $"{up}{can}", Draw = d => d.Area(up ? new float[] { 0, 8, 5, 1, 10, 8 } : new float[] { 0, 0, 5, 7, 10, 0 }, c, 1) }); } Ar(sx - 52, true, k > 0); Ar(sx - 27, false, k < of - 1); }
        var a = f.At(id, v.Season, s.List); if (a.Known) r.Add(new Bx { X = sx, Y = 15, W = 72, H = 16, Stars = RecruitDraw.Both(a, default) }); else if (m is { Own: false, Now.Known: false }) T(r, sx - 2, 14, 78, "Not scouted", 12, Mute);
        if (big && m is { Own: true }) { T(r, ex, 13, 46, m.End.Year > 0 ? m.End.Year.ToString(Inv) : "-", 13, Soft, false, 1); T(r, gx, 13, 62, m.WageText != "" ? MoneyOf(m.WageText) : "-", 13, Soft, false, 1); }
        var p = r.Add(new Bx { X = w - 12 - 26, Y = 10, W = 26, H = 26, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 4, Do = $"{(add ? "add" : "drop")}:{id}", Lit = true, TipTitle = m?.P.Name, Tip = new() { ("", add ? "Add to this place" : "Take out of this place") } }); p.Add(new Bx { X = 7, Y = 11, W = 10, H = 2, Fill = Olr.Text }); if (add) p.Add(new Bx { X = 11, Y = 7, W = 2, H = 10, Fill = Olr.Text });
    }
    private static string MoneyOf(string s) => (s ?? "").Split(' ')[0];

    // What FM's assistant can be asked to do with the plan, in FM's words
    private static void Asks(Bx t, PlanFacts f, float y, float w)
    {
        if (f.Asks.Count == 0) { T(t, 16, y + 12, w - 32, f.AsksIn ? "Your assistant has nothing to suggest here" : "Reading\u2026", 14, Soft); return; } T(t, 16, y + 6, w - 32, f.Tactics.Count > 1 ? "Undo takes back this tactic's plan only." : "Your assistant fills in the plan. Undo takes it back.", 13, Soft); y += 32;
        for (int i = 0; i < f.Asks.Count && i < 6; i++) RecruitDraw.Button(t, 14, y + i * 42, w - 28, TrainingPlan.Fitted(f.Asks[i].Name, w - 50, 13), $"ask:{i}");
    }

    // ---- all three seasons ------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void All(Bx page, PlanFacts f, PlannerView v, float x, float y, float w, float h, bool big)
    {
        float lw = big ? 200 : 64, iw = w - 2, cw0 = (float)Math.Floor((iw - lw) / 3), head = 38; int n = Math.Max(1, f.Seats.Count); var t = page.Add(new Bx { Key = "heads", X = x, Y = y, W = w, H = head, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, iw, head);
        for (int i = 0; i < 3; i++) { float cw = cw0, cx = lw + i * cw + 12; T(t, cx, 8, 200, PlannerRule.Names[i], 15, White, true); if (!f.PlansIn) continue; int men = f.Seats.SelectMany(s => PlannerRule.Live(f, i, s)).Distinct().Count(); T(t, cx + cw - 124, 9, 100, $"{men} players", 13, Soft, false, 1); }
        if (!f.PlansIn || f.Seats.Count == 0) { var q = page.Add(new Bx { Key = "row0", X = x, Y = y + head, W = w, H = h - head, Fill = Tile, Edge = Edge, Round = 8 }); T(q, 0, h / 2 - 30, iw, f.PlansIn ? "FM has no plan for this tactic" : "Reading your plans\u2026", 15, Soft, false, 0); return; }
        float rh = (float)Math.Floor((h - head) / n);
        for (int i = 0; i < n; i++)
        {
            var s = f.Seats[i]; float ry = y + head + i * rh; var r = page.Add(new Bx { Key = "row" + i, X = x, Y = ry, W = w, H = rh, Fill = Tile }); r.Add(new Bx { W = 1, H = rh, Fill = Edge }); r.Add(new Bx { X = w - 1, W = 1, H = rh, Fill = Edge }); r.Add(new Bx { Y = rh - 1, W = w, H = 1, Fill = Olr.Rule }); float pw = PillW(s.At);
            var g = r.Add(new Bx { X = 1, Y = 0, W = lw, H = rh - 1, Do = $"open:{i}:{v.Season}", Lit = true, Fill = i == v.Seat ? Olr.Picked : null }); bool two = big && rh >= 46; RecruitDraw.Pos(g, big ? 9 : 7, two ? R(rh / 2) - 11 : rh / 2, s.At, pw); string role = PlannerRule.Role(s.Role); if (role == "") role = s.At.Title; if (two) RoleAt(g, 9, R(rh / 2) + 1, lw - 14, role, Olr.Second); else { g.TipTitle = s.At.Title; g.Tip = new() { ("", role) }; }
            for (int k = 0; k < 3; k++)
            {
                string gap = PlannerRule.Gap(f, k, s); float cx = 1 + lw + k * cw0, cw = k == 2 ? iw - lw - 2 * cw0 : cw0; var c = r.Add(new Bx { X = cx, Y = 0, W = cw, H = rh - 1, Fill = gap != "" ? Olr.Gold : null, FillA = 0.1f, Do = $"open:{i}:{k}", Lit = true, Hot = gap != "" ? Olr.Gold : null, HotA = 0.18f }); c.Add(new Bx { W = 1, H = rh - 1, Fill = Olr.Rule });
                v.Spots.Add(new PlanSpot { Kind = "cell", Season = k, Seat = i, X = x + cx, Y = ry, W = cw, H = rh - 1 }); var l = PlannerRule.Of(f, k, s); float half = (float)Math.Floor((cw0 - 16) / 2), lh = 26; int lines = Math.Max(1, (int)((rh - 3) / lh)), most = lines * 2, show = Math.Min(l.Count, most); bool cut = l.Count > most; if (cut) show--; int cells = show + (cut || gap != "" && show < most ? 1 : 0), used = (cells + 1) / 2; float y0 = R((rh - 1 - used * lh) / 2);
                for (int q = 0; q < show; q++) Row(c, f, v, l[q], k, s, i, q, "cell", 6 + q % 2 * (half + 4), y0 + q / 2 * lh, half, lh, 20, 13.5f, q == 0, false, !big || half < 210, x + cx, ry); float wx = 6 + show % 2 * (half + 4) + 8, wy = y0 + show / 2 * lh + 4; if (cut) T(c, wx, wy, half - 12, $"{l.Count - show} more", 13, Soft); else if (gap != "" && show < most) T(c, wx, wy, half - 12, TrainingPlan.Fitted(gap, half - 12, 13), 13, Olr.Gold);
            }
        }
    }

    // What is carried: the player, as under the mouse
    internal static Bx Tag(PlanMan m)
    {
        float w = Math.Clamp(Wide(m.P.Name, 14, true), 76, 210) + 58; var p = new Bx { W = w, H = 46, Pick = "" }; var b = p.Add(new Bx { Key = "tag", W = w, H = 46, Fill = Olr.Picked, Edge = Olr.Accent, Round = 7 }); b.Add(new Bx { X = 6, Y = 6, W = 32, H = 32, Face = m.P }); T(b, 46, 3, w - 54, Fitted(m.P.Name, w - 54, 14, true), 14, White, true); T(b, 46, 22, w - 54, TrainingPlan.Fitted(m.Words, w - 54, 12), 12, Soft); return p;
    }

    // ---- where something that is carried would land ---------------------------------------------------------------------------------------------------------------------------------------

    // On: the place under the mouse; Seat -1 the tray; K: which in order; the line that shows it, in the page (none for the tray)
    internal readonly record struct Landing(PlanSpot On, int K, float X, float Y, float W);
    internal static Landing? Lands(PlannerView v, float x, float y, string man)
    {
        var on = v.Spots.LastOrDefault(s => s.Kind is "card" or "cell" or "tray" or "side" && s.Has(x, y)); if (on == null) return null; if (on.Kind == "tray") return new(on, -1, 0, 0, 0);
        var men = v.Spots.Where(s => s.Kind == "man" && s.In == on.Kind && s.Season == on.Season && s.Seat == on.Seat && s.Man != man).OrderBy(s => s.K).ToList(); if (men.Count == 0) return new(on, 0, on.X + 8, on.Kind == "card" ? on.Y + 32 : on.Kind == "cell" ? on.Y + 4 : on.Y + 2, on.W - 16);
        int i = men.FindIndex(s => on.Kind == "cell" ? y < s.Y + s.H && (x < s.X + s.W / 2 || y < s.Y) : y < s.Y + s.H / 2); int past = v.Spots.Count(s => s.Kind == "man" && s.In == on.Kind && s.Season == on.Season && s.Seat == on.Seat && s.Man == man);
        var at = i < 0 ? men[^1] : men[i]; return new(on, i < 0 ? men[^1].K + 1 - (past > 0 && men[^1].K > Own() ? 1 : 0) : at.K - (past > 0 && at.K > Own() ? 1 : 0), at.X, (i < 0 && on.Kind != "cell" ? at.Y + at.H : at.Y) - 1.5f, at.W); int Own() => v.Spots.First(s => s.Kind == "man" && s.In == on.Kind && s.Season == on.Season && s.Seat == on.Seat && s.Man == man).K;
    }
}
