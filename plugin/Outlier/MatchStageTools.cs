using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// What Tactics (MatchShapePlan), Penalties (MatchPensPlan) and Opposition Instructions (MatchOppoPlan) during a match have in common: the style and the size of the
// pages outside one (owner 24 Dec 2026 01:57: "Why is this so zoomed out, and untidy"; "The scale of the UI should be the same as the out of match menus"; 02:15
// "Build all as drawn": Fm Skin/screens/matchday-overhaul/v3, drawings 7 to 9). FM's own bar with Cancel, Undo and Confirm stands under each of them.
internal static partial class MatchStage
{
    internal static void Bar(Bx r, float x, float mid, float w, double v, double of, uint ink) { r.Add(new Bx { X = x, Y = mid - 3.5f, W = w, H = 7, Fill = Track, Round = 4 }); if (v > 0) r.Add(new Bx { X = x, Y = mid - 3.5f, W = Math.Max(7, w * (float)Math.Min(1, v / of)), H = 7, Fill = ink, Round = 4 }); }
    internal static void Fitness(Bx r, float x, float mid, double fit, string live = null) { if (!(fit > 0)) { T(r, x + 76, mid - 10, 46, "-", 14, Mute, false, 1); return; } uint ink = MatchShapePlan.FitInk(fit); Bar(r, x, mid, 70, fit, 100, ink); T(r, x + 76, mid - 10, 46, $"{fit:0}%", 14, ink, true, 1).Live = live; }
    internal static Bx Row(Bx t, float y, float w, float h, int i, uint? tint = null, string act = null) { var r = t.Add(new Bx { Y = y, W = w, H = h }); if (tint is { } c) { r.Fill = c; r.FillA = 0.2f; r.Add(new Bx { W = 3, H = h, Fill = c }); } else if (i % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } if (act != null) { r.Do = act; r.Lit = true; } return r; }
    // a field with a list behind it: FM's own list opens there
    internal static float Picker(Bx p, float x, float mid, float w, float h, string value, string act, bool set = true)
    {
        var b = p.Add(new Bx { X = x, Y = mid - h / 2, W = w, H = h, Fill = set ? Olr.Lifted : Olr.Bar, Edge = set ? Olr.Main : Olr.Edge, Round = 6, Do = act, Lit = act != null }); return Picked(b, value, set ? White : Soft, Soft, set);
    }
    // the same where most of them hold nothing: what is chosen stands out, and one with nothing chosen steps back to its outline (owner 25 Dec 2026, on Opposition
    // Instructions: "It should be clearer which instructions aren't selected. Fade them out more.")
    internal static float Choice(Bx p, float x, float mid, float w, float h, string value, string act, bool set)
    {
        var b = p.Add(new Bx { X = x, Y = mid - h / 2, W = w, H = h, Fill = set ? Olr.Action : null, Edge = set ? Olr.MainEdge : Olr.Rule, EdgeA = set ? 1 : 0.75f, Round = 6, Do = act, Lit = act != null }); return Picked(b, value, set ? White : Olr.Dim, set ? White : Olr.Dim, set);
    }
    private static float Picked(Bx b, string value, uint ink, uint arrow, bool bold)
    {
        float w = b.W, cy = b.H / 2 - 1; bool tight = w < 95; ReportPlan.Fit(b, tight ? 7 : 9, cy - 10, w - (tight ? 27 : 39), value, 13.5f, ink, bold);
        b.Add(new Bx { X = w - (tight ? 17 : 20), Y = cy - 3.5f, W = 10, H = 7, Sig = arrow == Soft ? "v" : "v" + bold, Draw = z => z.Path(new[] { 1f, 1f, 5f, 5.5f, 9f, 1f }, arrow, 1, 1.6f) }); return b.X + w + 8;
    }
    // a button, or without an act what it would be: nothing to be pressed now
    internal static void Button(Bx p, float x, float y, float w, float h, string s, string act, bool main)
    {
        if (act != null) { MatchDayPlan.Press(p, x, y, w, h, s, act, main); return; }
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 }); T(b, 0, (h - 22) / 2, w - 2, s, 14, Olr.Mute, true, 0);
    }
    internal static string Pos(NowMan m) => NowRule.Place(m.Pos);

    // An eleven standing on a pitch, attacking up or down: picture, mark, what stands under it and the name
    internal static void Standing(Bx b, IReadOnlyList<NowMan> all, float w, float h, bool down, Func<NowMan, (string A, string B)> roles, Func<NowMan, uint> rim, Func<NowMan, List<string>> tags, string act)
    {
        var men = all.Where(m => Spots.Line(m.Pos).Row >= 0).ToList(); var at = Spots.Place(men.Select(m => m.Pos).ToList()); const float roleH = 19, nameH = 23;
        // the lines as far apart as they need, the men in one beside each other; with many of either, both smaller
        var lines = Enumerable.Range(0, men.Count).GroupBy(i => Spots.Line(men[i].Pos).Row).OrderBy(g => g.Key).ToList(); float extra = tags == null ? 0 : 20, room = (h - 28) / Math.Max(1, lines.Count) - roleH - nameH + 4 - extra; if (extra > 0 && room < 34) { room += extra; extra = 0; tags = null; }          // six lines on a low pitch: the table says it
        float d = Math.Clamp(MathF.Floor(room), 26, 50), tall = d - 4 + roleH + nameH, lo = 14, hi = h - 14 - tall - extra;
        for (int l = 0; l < lines.Count; l++)
        {
            var row = lines[l].OrderBy(i => at[i].X).ToList(); int c = row.Count; float lw = R(Math.Min(116, (w - 12) / c - 3)), line = lines.Count == 1 ? lo : lo + (hi - lo) * l / (lines.Count - 1);
            // where he stands on the pitch, one alone on a side too (owner 2 Jan 2027, of a small formation with him in the middle); beside each other as far as they need
            var across = row.Select(i => Math.Clamp(at[i].X * w, 6 + lw / 2, w - 6 - lw / 2)).ToArray(); for (int j = 1; j < c; j++) across[j] = Math.Max(across[j], across[j - 1] + lw + 3); for (int j = c - 1; j >= 0; j--) across[j] = Math.Min(across[j], j == c - 1 ? w - 6 - lw / 2 : across[j + 1] - lw - 3);
            for (int j = 0; j < c; j++)
            {
                var m = men[row[j]]; float x = across[j], y = R(down ? line : hi + lo - line); if (down) x = w - x;
                HomePlan.Ringed(b, R(x - d / 2), y, d, m.P, rim(m), 2); if (m.Rating > 0) Rated(b, R(Math.Min(x + d / 2 + 2, w - Wide(m.Rating.ToString("0.0", Inv), 16, true) - 10)), y + d * 0.28f, m, 16);
                float px = R(x - d / 2 - 4); foreach (var k in MatchNowPlan.Marks(m)) { px -= k.W; if (px < 0) break; k.X = px; k.Y = y + d / 2 - 1 - k.H / 2; b.Add(k); px -= 4; }
                float ly = y + d - 4, lx = R(x - lw / 2); var (ra, rb) = roles(m); uint pos = Spots.Colour(m.Pos); var p = b.Add(new Bx { X = lx, Y = ly, W = lw, H = roleH + nameH, Fill = Dark, Round = 6 });
                p.Add(new Bx { W = lw, H = roleH, Fill = pos, Round = 6 }); p.Add(new Bx { Y = 6, W = lw, H = roleH - 6, Fill = pos });
                if (rb == "") T(p, 0, 1.5f, lw, ra, 12, White, true, 0); else { T(p, 0, 1.5f, lw / 2, ra, 12, White, true, 0); T(p, lw / 2, 1.5f, lw / 2, rb, 12, White, true, 0); p.Add(new Bx { X = lw / 2, Y = 3, W = 1, H = roleH - 6, Fill = Dark, FillA = 0.6f }); }
                string name = m.Says; float free = lw - FaceIcon - 9; if (Wide(name, 9.5f, true) > free) name = Brief(name); float z = 13; while (z > 8.5f && Wide(name, z, true) > free) z -= 0.5f; float nw = Math.Min(free, Wide(name, z, true)), nx = Math.Max(3, (lw - nw - FaceIcon - 4) / 2);
                p.Add(new Bx { X = nx, Y = roleH + 0.5f, W = FaceIcon, H = 22, Icon = m.P }); T(p, nx + FaceIcon + 4, roleH + nameH / 2 - z * 0.7f, nw + 3, name, z, White, true);
                b.Add(new Bx { X = lx, Y = y, W = lw, H = tall, Round = 6, Do = act + m.Id, Lit = true });
                if (tags?.Invoke(m) is { Count: > 0 } said)
                {
                    float z2 = 11; float All() => said.Sum(s => Wide(s, z2, true) + 8) + (said.Count - 1) * 3; while (z2 > 9 && All() > (c == 1 ? 200 : lw)) z2 -= 0.5f; if (All() > (c == 1 ? 200 : lw)) { said = new() { $"{said.Count} set" }; z2 = 11; } float tx = Math.Clamp(x - All() / 2, 2, Math.Max(2, w - All() - 2));
                    foreach (string s in said) { float q = Wide(s, z2, true) + 8; var g = b.Add(new Bx { X = tx, Y = y + tall + 3, W = q, H = 16, Fill = Olr.Accent, Round = 4 }); T(g, 0, 8 - z2 * 0.72f, q, s, z2, Dark, true, 0); tx += q + 3; }
                }
            }
        }
    }
    internal static Bx Grass(Bx t, float w, float h, float top) { var b = t.Add(new Bx { Y = top, W = w, H = h, Sig = "grass" }); b.Draw = p => MatchDayPlan.Grass(p, w, h, true); return b; }
}
