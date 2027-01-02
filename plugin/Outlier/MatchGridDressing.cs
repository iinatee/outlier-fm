using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The team talk in the dressing room: before the match, at half-time and after it (owner 1 Jan 2027, of 0.55.0: "Player reactions need to be clearer what the reaction is and in a
// standardised layout."; of another skin's talk: "Really gets you into the match."; "I like the dressing room touch in the background and the reaction animation."; 16:37 "Build as
// drawn", Fm Skin/screens/matchday-overhaul/v16-team-talk, pictures 3 to 5).
//
//  * The room is drawn, in the club's colours: one tile that is made once. Before it a locker for each of the eleven, the talk in the middle with a board at each side, the count of
//    the reactions, and the bench.
//  * A reaction is one of five, always in the same place, as wide for everybody; FM's own words are under the mouse. They come on one man after the other (Bx.Pop, Late) and the count goes
//    up with them (Bx.Steps). Nothing waits for that: whatever can be pressed can be pressed at once.
//  * What was beside the talk until now is a press on "Match facts" away: the same panels, over the room.
// No Unity or FM types (pictures: tools/club-preview, "day-t-").
internal static partial class MatchGrid
{
    internal const string FactsOpen = "facts"; private const float PopFor = 0.26f, PopStep = 0.055f, PopBrisk = 0.018f;
    internal static readonly string[] Ways = { "Very positive", "Positive", "No reaction", "Uneasy", "Negative" };
    private static uint WayInk(int way) => way switch { 0 => Olr.Good, 1 => Scale.Attributes.At(5), 2 => Olr.Mute, 3 => Olr.Amber, _ => Olr.Bad };
    internal static bool Told(DayMan m) => !Unmoved.Contains(m.Took);
    internal static int Way(DayMan m)
    {
        int tone = m.Doubts ? -2 : DayRule.Tone(m.Took, m.TookLevel, true); string s = m.Took; if (tone == 0) return 2; if (tone == -2) return 3; if (tone < 0) return 4;
        return m.TookLevel is 7 or 8 or >= 22 || s.Contains("fired", StringComparison.OrdinalIgnoreCase) || s.Contains("inspired", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
    }
    private static void WayFace(IPen p, int way, float r, float a = 1)
    {
        uint c = WayInk(way); const uint ink = Olr.Deep; p.Disc(r, r, r, c, a); float k = r / 8; float[] Of(float[] q) => q.Select(v => v * k).ToArray(); void L(params float[] q) => p.Path(Of(q), ink, a, 1.5f * k); p.Disc(5.4f * k, 6.2f * k, 1.1f * k, ink, a); p.Disc(10.6f * k, 6.2f * k, 1.1f * k, ink, a);
        switch (way) { case 0: p.Area(Of(new[] { 4f, 9, 12, 9, 11, 11.6f, 9.2f, 12.8f, 6.8f, 12.8f, 5, 11.6f }), ink, a); break; case 1: L(4.6f, 9.6f, 6, 11.1f, 8, 11.7f, 10, 11.1f, 11.4f, 9.6f); break; case 2: L(5, 10.8f, 11, 10.8f); break; case 3: L(4.8f, 11.2f, 6.4f, 10, 8, 11.2f, 9.6f, 10, 11.2f, 11.2f); break; default: L(4.6f, 12, 6, 10.5f, 8, 9.9f, 10, 10.5f, 11.4f, 12); break; }
    }
    // the same place, the same width and the same five answers for everybody
    private static void WayPill(Bx page, string key, float x, float y, float w, float h, DayMan m, int turn, bool brisk) => Pill(page, key, x, y, w, h, Way(m), m.Shirt != "" ? m.Shirt : m.P.Name, new() { ("Reaction", m.Took) }, Math.Max(0, turn) * (brisk ? PopBrisk : PopStep));
    // where it is too narrow for the words the face stands alone in it
    private static void Pill(Bx page, string key, float x, float y, float w, float h, int way, string who, List<(string, string)> tip, float late)
    {
        uint ink = WayInk(way); bool none = way == 2, tight = w < 120; float d = h - 8, lx = d + (tight ? 8 : 11), lw = w - lx - (tight ? 5 : 8), z = h > 26 ? 15 : 13.5f; while (z > 9.5f && Ways.Max(s => Wide(s, z, true)) * 1.02f > lw) z -= 0.5f; bool bare = tight && Ways.Max(s => Wide(s, z, true)) / 1.04f > lw;
        var b = page.Add(new Bx { Key = key, X = R(x), Y = R(y), W = R(w), H = h, Fill = Theme.Blend(Olr.Tile, ink, none ? 0.1 : 0.26), Edge = none ? null : ink, EdgeA = 0.7f, Round = h / 2, TipTitle = who, Tip = tip, Pop = true, Slow = PopFor, Late = late });
        float e = none ? 0 : 1; b.Add(new Bx { X = (bare ? R((w - d) / 2) : 5) - e, Y = 4 - e, W = d, H = d, Sig = "way" + way, Draw = p => WayFace(p, way, d / 2) }); if (!bare) T(b, lx - e, h / 2 - e - z * 0.7f, lw, Ways[way], z, none ? Soft : White, !none, 0);
    }
    // the club's colour as a ground for white words
    private static uint ClubGround(uint one, double a) { while (a > 0.14 && ClubInk.Contrast(Theme.Blend(Olr.Well, one, a), White) < 4.2) a -= 0.04; return Theme.Blend(Olr.Well, one, a); }
    // which of the three groups somebody belongs to: where he plays today, or for the bench the first he can
    private static int GroupOf(DayMan m, int pos)
    {
        int r = Spots.Line(pos).Row; if (r < 0) { string s = m.Plays; return s == "" ? -1 : s.StartsWith("GK") || s.StartsWith("D ") || s.StartsWith("D(") || s.StartsWith("D/") || s.StartsWith("WB") ? 0 : s.StartsWith("AM") || s.StartsWith("ST") || s.StartsWith("F") ? 2 : 1; } return r <= 2 ? 0 : r <= 4 ? 1 : 2;
    }

    private static Bx Dressed(DayFacts f, float w, float h, bool still)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; uint one = f.Us.Back ?? f.Us.H.One ?? Olr.Mute, two = f.Us.Fore ?? f.Us.H.Two ?? White, team = f.Us.H.One ?? one; var (side, mid) = StageRule.Wall(team); var eleven = f.Ready ? f.Us.Eleven : new(); var bench = f.Ready ? f.Us.Bench : new();
        // at a break: where he stands now, as the report had it
        var stood = new Dictionary<string, int>(); if (f.Report != null) foreach (var m in f.Report.Now.Of(f.Report.Now.OursHome).Men) stood[m.P.Name] = (m.Pos & (Spots.LeftOf | Spots.RightOf)) != 0 ? m.Pos : m.Pos | (m.Lies is < 0 ? Spots.LeftOf : m.Lies is > 0 ? Spots.RightOf : 0);
        int Pos(DayMan m) => stood.TryGetValue(m.P.Name, out int q) && Spots.Plain(q) != 0 && Spots.Plain(q) != Spots.Plain(m.Pos) ? q : m.Pos;   // in the same place still: the tactic knows which side of it he has
        int group = f.GroupKey switch { "Defenders" => 0, "Midfielders" => 1, "Attackers" => 2, _ => -1 }; bool nobody = f.Group < 0 && f.Groups.Length > 0; bool Heard(DayMan m) => f.Alone ? m.Picked : nobody || group < 0 || GroupOf(m, Pos(m)) == group; var all = eleven.Concat(bench).ToList(); var turn = new Dictionary<DayMan, int>(); foreach (var m in all) if (Told(m) && Heard(m)) turn[m] = turn.Count;
        // where everything stands
        float tw = R(Math.Clamp(w * 0.443f, 820, 1000)), cx = Math.Clamp((w - tw) / 2 - 28 - 372, 128, 232), bw0 = R((w - tw) / 2 - cx - 28), high = R(318 - Math.Max(0, 883 - h) * 0.6f), cab = high - 168, foot = h - 271; const float top = 12, subH = 128; float ty = top + high + 14, sy = h - 180, by = top + high + 16, bh0 = R(foot - 38 - by);
        var wall = page.Add(new Bx { Key = "ground", W = w, H = h, Clip = true }); { float mx = cx + 14 + bw0 / 2; wall.Add(new Bx { W = w, H = h, Sig = $"room{team:X}/{f.Us.H.Two ?? White:X}", Draw = p => Dressing(p, w, h, cx, top + high + 22, foot, h - 141, mx, team, f.Us.H.Two ?? White, side, mid) }); }
        if (f.Us.H.Team.Is) wall.Add(new Bx { X = w / 2 - 235, Y = high - 30, W = 470, H = 470, Badge = f.Us.H.Team, Faint = 0.12f });

        // a locker for each of the eleven; until they are known the lockers stand empty
        const float gap = 9; int n = Math.Max(11, eleven.Count); if (f.Ready && f.Settled && eleven.Count == 0) n = 0; float cw = n == 0 ? 0 : MathF.Floor((w - 2 * Side - (n - 1) * gap) / n), left = R((w - n * cw - (n - 1) * gap) / 2); bool slim = cw < 165;
        for (int i = 0; i < n; i++)
        {
            float x = left + i * (cw + gap); var c = page.Add(new Bx { Key = "m" + i, X = x, Y = top, W = cw, H = high, Fill = Olr.Tile, Round = 7 }); if (i >= eleven.Count) { c.Add(new Bx { W = cw, H = high, Edge = Rim, Round = 7 }); continue; }
            var m = eleven[i]; bool on = Heard(m), keeper = Spots.Line(Pos(m)).Row == 0, pick = f.Alone && !m.Off && m.Row >= 0, took = Told(m); uint back = keeper ? 0x3E8F5A : one, fore = keeper ? 0x0D1A12 : two; var inside = c.Add(new Bx { X = 1, Y = 1, W = cw - 2, H = cab, Clip = true }); float iw = cw - 2, sz = R(Math.Min(114, Math.Min(cab * 0.78f, iw * 0.66f))), fz = R(Math.Min(112, Math.Min(cab * 0.76f, iw * 0.66f)));
            inside.Add(new Bx { W = iw, H = cab, Sig = "cab" + back, Draw = p => Locker(p, iw, cab, sz, back) });
            inside.Add(new Bx { X = -12, Y = 20, W = sz, H = sz, Shirt = new Kit { Back = back, Fore = fore } }); if (m.No > 0) { float nz = R(sz * 0.27f); T(inside, -12, 20 + sz * 0.5f - nz * 0.72f, sz, m.No.ToString(Inv), nz, fore, true, 0); }
            inside.Add(new Bx { X = iw - fz, Y = cab - fz, W = fz, H = fz, Face = m.P, Cut = true }); if (m.Captain) { var cap = inside.Add(new Bx { X = iw - 26, Y = 22, W = 20, H = 20, Fill = Olr.Gold, Round = 3 }); T(cap, 0, 0.8f, 20, "C", 13, Olr.OnFill, true, 0); }
            string says = m.Shirt != "" ? m.Shirt : OfferFigures.Surname(m.P.Name); float y = cab + 13, mark = m.Rating > 0 ? 50 : 0;
            void Name(float at) { float wide = cw - at - 27, z = Sized(says, wide, 19); Icon(c, at, y + 11, m.P); HomePlan.Big(c, at + 20, y + 11 - z * 0.7f, wide, says, z); }
            void Where(float at, float mid2, float wide) { if (Pos(m) != 0) Spot(c, at, mid2, wide, Pos(m)); else if (m.Plays != "") { var s = c.Add(new Bx { X = at, Y = mid2 - 10, W = wide, H = 20, Fill = Olr.Rule, Round = 4 }); string q = Plays(m.Plays); float z = 12.5f; while (z > 9 && Room(q, z) > wide - 4) z -= 0.5f; T(s, 0, 10 - z * 0.7f, wide, q, z, Olr.Second, false, 0); } }
            if (slim) { Name(9); Where(9, y + 35, cw - 18 - mark); if (mark > 0) Rating(c, cw - 9, y + 35, m.Rating, null); }
            else { Where(9, y + 11, 62); Name(77); Lately(c, 12, y + 43, m.Last); if (mark > 0) Rating(c, cw - 10, y + 43, m.Rating, null); }
            string mood = m.Hurt ? m.Knock ? "Knock" : "Injured" : DayRule.Mood(m.Mood), stands = m.Weight > 0 && m.Standing != "" ? Stood(m.Standing) : ""; float ym = y + (slim ? 52 : 60);
            if (mood != "") { c.Add(new Bx { X = 12, Y = ym + 6, W = 8, H = 8, Fill = m.Hurt ? m.Knock ? Olr.Amber : Badly : DayRule.MoodInk(m.Mood), Round = 4 }); ReportPlan.Fit(c, 26, ym, cw - 34, mood, 13, Soft); } if (stands != "") ReportPlan.Fit(c, 12, ym + 18, cw - 20, stands, 12.5f, Grey);
            c.Add(new Bx { X = 1, Y = 1 + cab, W = iw, H = 3, Fill = on ? team : Rim, Live = "l" }); c.Add(new Bx { X = 9, Y = high - 39, W = cw - 18, H = 30, Fill = White, FillA = took ? 0 : 0.05f, Round = 15, Live = "s" });
            c.Add(new Bx { W = on ? 0 : cw, H = on ? 0 : high, Fill = Olr.Deep, FillA = 0.5f, Round = 7, Live = "v" }); c.Add(new Bx { W = cw, H = high, Edge = on ? team : Rim, Round = 7, Live = "e" }); Chosen(c, f, m, pick, 8, cab - 23, cw, high);
            if (took) WayPill(page, "r" + i, x + 9, top + high - 39, cw - 18, 30, m, turn.GetValueOrDefault(m), f.Brisk);
        }

        // two boards: how you line up, and how both have done lately; from a break on how the match stands
        if (bh0 >= 150)
        {
            Bx Board(string key, float x, string head, string aside) { var b = page.Add(new Bx { Key = key, X = R(x), Y = by, W = bw0, H = bh0, Fill = Olr.Well, FillA = 0.94f, Edge = Olr.Dim, Round = 5 }); float hw = HomePlan.Slim(head, 18) * 1.04f + 4, room = bw0 - 2 * 14 - hw - 10; HomePlan.Big(b, 14, 7, hw, head, 18); if (room > 60) ReportPlan.Fit(b, bw0 - 14 - room, 10, room, aside, 13.5f, Soft); if (b.Kids.Count > 1) b.Kids[^1].Align = 1; Hr(b, 0, 39, bw0 - 2); return b; }
            var how = Board("board1", cx + 14, "Formation", f.Ready ? f.Us.Shape : ""); var l = eleven.Where(m => Spots.Line(Pos(m)).Row >= 0).ToList();
            {
                float fw = bw0 - 28, fh = bh0 - 62; var g = how.Add(new Bx { X = 13, Y = 49, W = fw, H = fh, Sig = "board", Draw = p => { uint c = Olr.Soft; const float a = 0.35f; void Q(float x, float y, float ww, float hh) => p.Path(new[] { x, y, x + ww, y, x + ww, y + hh, x, y + hh }, c, a, 1.3f, true); float box = fw * 0.15f; Q(1, 1, fw - 2, fh - 2); p.Line(fw / 2, 1, fw / 2, fh - 1, c, a, 1.3f); p.Ring(fw / 2, fh / 2, fh * 0.18f, c, a, 1.3f); Q(1, fh * 0.24f, box, fh * 0.52f); Q(fw - 1 - box, fh * 0.24f, box, fh * 0.52f); } });
                var at = Spots.Place(l.Select(Pos).ToList()); float d = Math.Min(22, fh / 6.2f), z = d * 0.56f; for (int i = 0; i < at.Length; i++) { bool on = Heard(l[i]); float px = Math.Clamp((1 - at[i].Y) * fw * 0.96f - 2, d / 2 + 2, fw - d / 2 - 2), py = Math.Clamp(at[i].X * fh, d / 2 + 2, fh - d / 2 - 2); g.Add(new Bx { X = R(px - d / 2), Y = R(py - d / 2), W = d, H = d, Fill = on ? team : Olr.EdgeStrong, Round = d / 2, Live = "d" + i }); T(g, R(px - d / 2) - 4, R(py - d / 2) + d / 2 - z * 0.72f, d + 8, l[i].No > 0 ? l[i].No.ToString(Inv) : "", z, on ? MatchDayPlan.Ink(team, f.Us.H.Two ?? White) : Soft, true, 0).Live = "n" + i; }
            }
            float rx = w - cx - 14 - bw0, mine = bh0 - 46; static string Short(Named t) => t.Brief != "" ? t.Brief : t.Name;
            if (f.Report is { } r)
            {
                var s = r.Now; var b = Board("board2", rx, "Match stats", f.Score); int rows = mine >= 150 ? 5 : 4; float rh = mine / rows; for (int i = 0; i < rows; i++)
                {
                    var (k, name) = Figure[i]; var style = NowRule.Stats[k].How; double p = s.Home.Figure(k) is > 0 and var p_ ? p_ : 0, q = s.Away.Figure(k) is > 0 and var q_ ? q_ : 0, sum = p + q; bool said = !double.IsNaN(s.Home.S[k] + s.Away.S[k]); float yy = 40 + i * rh + Math.Max(0, (rh - 25) / 2), lw = bw0 - 30, part = sum > 0 ? (float)(p / sum) * (lw - 3) : lw / 2 - 1.5f;
                    T(b, 14, yy, 48, said ? NowRule.Write(p, style) : "", 13.5f, p >= q ? White : Soft); T(b, 62, yy, lw - 96, name, 13, Soft, false, 0); T(b, 14 + lw - 48, yy, 48, said ? NowRule.Write(q, style) : "", 13.5f, q >= p ? White : Soft, false, 1); b.Add(new Bx { X = 14, Y = yy + 21, W = part, H = 3, Fill = sum > 0 ? Tint(s, true) : Rule }); b.Add(new Bx { X = 17 + part, Y = yy + 21, W = lw - 3 - part, H = 3, Fill = sum > 0 ? Tint(s, false) : Rule });
                }
            }
            else
            {
                var b = Board("board2", rx, "Form", f.Ready ? "Last five" : ""); if (f.Ready)
                {
                    string ours = Short(f.Us.H.Team), theirs = Short(f.Them.H.Team); var notes = new List<string>(); if (f.Them.Scorer != "") notes.Add("Their top scorer: " + f.Them.Scorer); string Place(DaySide s) => s.H.Place.Split(',')[0]; if (f.Us.H.Place != "" && f.Them.H.Place != "") notes.Add($"{ours} {Place(f.Us)}, {theirs} {Place(f.Them)}"); if (mine < 166) notes = notes.Take(1).ToList();
                    float rh = Math.Min(42, (mine - notes.Count * 19) / 3), yy = 40; const float q = 25, step = 29; foreach (var (t, l5) in new[] { (f.Us.H.Team, f.Us.H.Form), (f.Them.H.Team, f.Them.H.Form), (null, f.Meetings.Where(g => g.Result != 2).Take(5).Select(g => g.Result).ToList()) })
                    {
                        float m2 = yy + rh / 2, lx = t == null ? 14 : 50, room = bw0 - 16 - 5 * step - lx - 6; if (t is { Is: true }) Crest(b, 14, m2, 28, t); string word = t == null ? "Against each other" : Room(t.Name, 15) <= room ? t.Name : Short(t); if (t == null && Room(word, 15) > room) word = "Meetings"; if (t != null && Room(word, 9) > room) word = t == f.Us.H.Team ? "Yours" : "Theirs"; Whole(b, lx, m2, room, word, 15, Ink);
                        for (int i = 0; i < l5.Count && i < 5; i++) { int v = l5[i]; var c = b.Add(new Bx { X = bw0 - 14 - (5 - i) * step, Y = m2 - q / 2, W = q, H = q, Fill = v > 0 ? 0x2F8F57u : v < 0 ? 0xB5453Fu : Olr.Dim, Round = 5 }); T(c, 0, q / 2 - 10, q, v > 0 ? "W" : v < 0 ? "L" : "D", 14, White, true, 0); }
                        if (l5.Count == 0 && f.Settled) ReportPlan.Fit(b, bw0 - 14 - 5 * step, m2 - 9.5f, 5 * step, "None", 13.5f, Grey);
                        yy += rh; if (t != null) Hr(b, 14, yy, bw0 - 30);
                    }
                    foreach (string s in notes) { ReportPlan.Fit(b, 14, yy, bw0 - 30, s, 13.5f, Soft); yy += 19; }
                }
            }
        }

        // the talk
        float tx = R((w - tw) / 2), th = sy - 2 - ty; var talk = page.Add(new Bx { Key = "talk", X = tx, Y = ty, W = tw, H = th, Fill = Olr.Well, FillA = 0.86f, Round = 8 }); if (f.Us.H.Team.Is) talk.Add(new Bx { X = 16, Y = 10, W = 40, H = 40, Badge = f.Us.H.Team });
        float bx = tx + tw - 16, by2 = ty + 15, taken = f.More.Count > 0 ? ActW(f) + 8 : 0; if (f.Acts) { Action(page, f, bx, by2); if (OutW(f) is > 0 and var ow) taken += ow + 8; }
        { const float fw = 116; var b = page.Add(new Bx { Key = "factsb", X = bx - taken - fw, Y = by2, W = fw, H = ActH, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "menu:" + FactsOpen, Lit = true, Hot = Olr.Rule }); T(b, 0, ActH / 2 - 10.8f, fw - 2, "Match facts", 14, Ink, false, 0); taken += fw + 12; }
        HomePlan.Big(talk, 68, 8, tw - 84 - taken, f.Score != "" ? f.Stage + ", " + f.Score : f.Ready ? "Before the match" : "", 21); T(talk, 68, 33, tw - 84 - taken, Listening(f), 13, Soft).Live = "who";
        Lines(page, f, tx + 16, ty + 62, tw - 32, th - 62 - 8, ClubGround(team, 0.5), team, ClubGround(team, 0.75));

        // how all took it: the five always in the same order and places
        var sum2 = page.Add(new Bx { Key = "sum", X = tx, Y = sy, W = tw, H = 34, Fill = Olr.Well, FillA = 0.94f, Edge = Rim, Round = 17 }); float fifth = tw / 5;
        for (int i = 0; i < 5; i++)
        {
            int way = i, k = all.Count(m => Told(m) && Way(m) == way); float z = 14; while (z > 11 && Ways.Max(s => Room(s, z)) > fifth - 74) z -= 0.5f; float ww = Room(Ways[i], z), sx = R(i * fifth + (fifth - 25 - 26 - 6 - ww) / 2); bool some = k > 0; sum2.Add(new Bx { X = sx - 1, Y = 7, W = 18, H = 18, Live = "f" + i, Sig = some ? "on" : "off", Draw = p => WayFace(p, way, 9, some ? 1 : 0.35f) }); T(sum2, sx + 25 + 26 + 5, 16 - z * 0.72f, ww + 2, Ways[i], z, some ? White : Nought).Live = "w" + i; if (i > 0) sum2.Add(new Bx { X = i * fifth, Y = 8, W = 1, H = 17, Fill = Rim });
            var c = page.Add(new Bx { Key = "c" + i, X = tx + sx + 22, Y = sy + 4, W = 30, H = 26 }); HomePlan.Big(c, 0, 13 - 18 * 0.7f, 30, k.ToString(Inv), 18); var t = c.Kids[^1]; t.Align = 0; t.Ink = some ? White : Nought; var turns = all.Where(m => turn.ContainsKey(m) && Way(m) == way).Select(m => 0.1f + turn[m] * (f.Brisk ? PopBrisk : PopStep)).OrderBy(v => v).ToArray(); if (turns.Length > 0) { t.Steps = turns; c.Counts = true; }
        }

        // the bench: in two rows where one is too narrow for them
        int subs = bench.Count, rows2 = subs > 0 && (w - 2 * Side - (subs - 1) * 7) / subs < 128 ? 2 : 1, per = (subs + rows2 - 1) / rows2; float sw = per == 0 ? 0 : Math.Min(200, MathF.Floor((w - 2 * Side - (per - 1) * 7) / per)), sh = rows2 == 2 ? 61 : subH;
        for (int i = 0; i < subs; i++)
        {
            int row = i / per, inRow = Math.Min(per, subs - row * per); float x = R((w - inRow * sw - (inRow - 1) * 7) / 2) + i % per * (sw + 7), y = h - 8 - subH + row * (sh + 6); var m = bench[i]; bool on = Heard(m), took = Told(m), pick = f.Alone && !m.Off && m.Row >= 0, low = rows2 == 2, tight = sw < 170; var c = page.Add(new Bx { Key = "s" + i, X = x, Y = y, W = sw, H = sh, Fill = Olr.Tile, Round = 7 });
            float face = low ? 49 : tight ? 46 : 72, fx = 6, nx = fx + face + 8, room = sw - nx - 6; string says = m.Shirt != "" ? m.Shirt : OfferFigures.Surname(m.P.Name), plays = m.Plays != "" ? Plays(m.Plays) : ""; c.Add(new Bx { X = fx, Y = 6, W = face, H = face, Clip = true }).Add(new Bx { W = face, H = face, Face = m.P, Cut = true });
            void Name(float at, float yy, float wide, float most) { float z = Sized(says, wide, most); HomePlan.Big(c, at, yy + 11 - z * 0.7f, wide, says, z); }
            float px, py, pw, ph; string hurt = m.Hurt ? m.Knock ? "Knock" : "Injured" : ""; uint hc = m.Knock ? Olr.Amber : Badly;
            if (low) { Icon(c, nx, 15, m.P); bool mark = m.Rating > 0 && room > 110; Name(nx + 20, 4, room - 20 - (mark ? 42 : 0), 16); if (mark) Rating(c, sw - 6, 15, m.Rating, null, 38); px = nx; py = 30; pw = room; ph = 25; }
            else
            {
                Name(nx, 7, room, 17); if (plays != "") Whole(c, nx, 38.5f, room, plays, 12, Soft); float my = tight ? 66 : 64, ix = tight ? 8 : nx - 2; Icon(c, ix, my, m.P); bool mark = m.Rating > 0 && (hurt == "" || m.Live); if (mark) Rating(c, sw - 8, my, m.Rating, null, 38); if (hurt != "") { if (mark) { var j = Inj(m.Knock); j.X = ix + 20; j.Y = my - InjW / 2; if (m.Injury != "") j.Tip = new() { ("", m.Injury) }; c.Add(j); } else ReportPlan.Fit(c, ix + 20, my - 9, sw - ix - 28, hurt, 12.5f, hc); } c.Add(new Bx { X = 1, Y = 80, W = sw - 2, H = 1, Fill = Rim }); px = 8; py = subH - 38; pw = sw - 16; ph = 28;
            }
            c.Add(new Bx { X = px, Y = py, W = pw, H = ph, Fill = White, FillA = took ? 0 : 0.05f, Round = ph / 2, Live = "s" }); c.Add(new Bx { W = on ? 0 : sw, H = on ? 0 : sh, Fill = Olr.Deep, FillA = 0.5f, Round = 7, Live = "v" }); c.Add(new Bx { W = sw, H = sh, Edge = f.Alone && m.Picked ? team : Rim, Round = 7, Live = "e" }); Chosen(c, f, m, pick, 5, 5, sw, sh);
            if (took) WayPill(page, "q" + i, x + px, y + py, pw, ph, m, turn.GetValueOrDefault(m), f.Brisk);
        }

        // what was beside the talk until now, over the room
        if (f.Open == FactsOpen)
        {
            page.Add(new Bx { Key = "shade", W = w, H = h, Fill = Olr.Deep, FillA = 0.86f, Do = "menu:" }); float col = Col(Math.Max(w, LeastW)), wide = 2 * col + Gap, x = R((w - wide) / 2); var t = new Trio(col, x, 0, 0, 0, true, false); int from = page.Kids.Count; if (f.Report != null) Behind(page, f, true, t, h); else Ahead(page, f, t, h); for (int i = from; i < page.Kids.Count; i++) Calm(page.Kids[i]);
            var shut = page.Add(new Bx { Key = "shut", X = x + wide + 10, Y = 10, W = 34, H = 34, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 5 }); Shut(shut, 1, 1, "menu:", 30);
        }
        foreach (var b in page.Kids) b.Fade = !still && b.Key != "ground";
        if (f.Open != "" && f.Open != FactsOpen && f.More.Count > 0) { float all2 = f.More.Count * 32 + 10; page.Add(Acts(f, w, h, default, (tx, by2 + ActH + 6 - 30, tw, all2 + 80))); }
        return page;
    }
    // One by one: the whole card takes the press, and a tick says who is chosen
    // not in use it has no fill either: an edge has a width of its own, which left a dark dot
    private static void Chosen(Bx c, DayFacts f, DayMan m, bool pick, float x, float y, float w, float h)
    {
        bool on = f.Alone && m.Picked; c.Add(new Bx { X = x, Y = y, W = f.Alone ? 18 : 0, H = f.Alone ? 18 : 0, Fill = on ? Olr.Action : Olr.Well, FillA = f.Alone ? 1 : 0, Edge = on ? Olr.Accent : Olr.EdgeStrong, EdgeA = f.Alone ? 1 : 0, Round = 4, Live = "k", Sig = on ? "on" : "", Draw = on ? p => p.Path(new[] { 4f, 8.2f, 7f, 11.2f, 12f, 5f }, White, 1, 1.8f) : _ => { } });
        c.Add(new Bx { W = pick ? w : 0, H = pick ? h : 0, Round = 7, Live = "p", Do = "pick:" + m.Row, Lit = true, Hot = White, HotA = 0.05f });
    }
    // as large as all of it has room for
    private static void Whole(Bx b, float x, float mid, float w, string s, float z, uint c) { while (z > 8.5f && Room(s, z) > w) z -= 0.5f; T(b, x, mid - z * 0.7f, w, s, z, c); }
    private static float Sized(string s, float w, float z) { while (z > 8 && HomePlan.Slim(s, z) * 1.02f > w) z -= 0.5f; return z; }
    // Who listens, in a line
    internal static string Listening(DayFacts f)
    {
        if (f.Groups.Length == 0) return ""; int all = f.Us.Eleven.Count + f.Us.Bench.Count, n = f.Us.Eleven.Concat(f.Us.Bench).Count(m => m.Picked); if (f.Alone) return n == 0 ? "No players selected" : n == 1 ? "1 player selected" : $"{n} players selected"; string g = f.Group >= 0 && f.Group < f.Groups.Length ? f.Groups[f.Group] : ""; return g == "" ? "" : f.GroupKey == DayRule.Everybody ? all > 0 ? $"{all} players listening" : "" : g + " listening";
    }

    // Who is spoken to, and what can be said to them: each line on one row of its own as long as there is room, and smaller before it scrolls
    private static void Lines(Bx page, DayFacts f, float x, float y, float w, float h, uint said, uint edge, uint chosen)
    {
        float top = 0; bool past = f.Said != "";
        if (f.Groups.Length > 1)
        {
            var bar = page.Add(new Bx { Key = "groups", X = x, Y = y, W = w, H = 34, Fill = Olr.Tile, Edge = Rim, Round = 6 }); float gw = (w - 2) / f.Groups.Length, z = 14.5f; while (z > 10 && f.Groups.Any(g => Room(g, z) > gw - 10)) z -= 0.5f;
            for (int i = 0; i < f.Groups.Length; i++)
            {
                bool on = i == f.Group, shut = i < f.Closed.Length && f.Closed[i]; var b = bar.Add(new Bx { X = i * gw, W = gw, H = 32, Round = i == 0 || i == f.Groups.Length - 1 ? 5 : 0, Fill = chosen, FillA = on ? 1 : 0, Live = "g" + i }); T(b, 0, 16 - z * 0.7f, gw, f.Groups[i], z, on ? White : shut ? Nought : Olr.Soft, false, 0).Live = "n" + i;
                if (i > 0) bar.Add(new Bx { X = i * gw, W = 1, H = 32, Fill = Rim }); bool can = !on && !shut; b.Add(new Bx { W = can ? gw : 0, H = can ? 32 : 0, Do = "grp:" + i, Lit = true, Live = "h" + i });
            }
            top = 34 + 12;
        }
        var l = f.Says; float room = h - top; if (l.Count == 0) { string none = Unsaid(f); if (none != "") T(page.Add(new Bx { Key = "says", X = x, Y = y + top, W = w, H = 62 }), 0, 20, w, none, 15, Soft); return; }
        const float gap = 4; float zs = 15, least = 46, rw = w; float One(Say s) => Math.Max(least, ReportPlan.High(ReportPlan.Lines(s.Text, zs, rw - 2 * SayAir - Aside(s, true, true) - 8), zs) + (s.Sub != "" ? 18 : 0) + 2); float Sum() => l.Sum(One) + gap * (l.Count - 1); while (Sum() > room && (least > 24 || zs > 13)) { if (least > 24) least--; else zs -= 0.5f; } bool over = Sum() > room; if (over) { rw = w - 14; zs = 15; least = 32; }
        var t = page.Add(new Bx { Key = "says", X = x, Y = y + top, W = w, H = over ? room : Sum(), Scrolls = over, Sig = over ? "says" : null }); float put = 0;
        for (int i = 0; i < l.Count; i++) { float sh = One(l[i]); Saying(t, l[i], i.ToString(Inv), 0, put, rw, sh, zs, past && l[i].Text == f.Said, past, f.Done || f.Turning, true, fresh: f.Fresh, club: (said, edge)); put += sh + gap; }
    }


}
