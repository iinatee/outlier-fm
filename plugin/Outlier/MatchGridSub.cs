using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// A substitute's own page on Tactics, and what is seen while somebody is dragged (owner 24 Dec 2026 21:04: "Subs menu needs to be clearer and cleaner. Have it hover
// over team instructions next to the bench"; 21:05: "Should be more apparent when dragging subs"). Plain numbers and boxes; MatchShape.cs puts them on the screen.
internal static partial class MatchGrid
{
    internal const uint Off = Olr.BadText; private const float ForH = 42;

    // Who he could come on for, each with a press that does it, and his season
    internal static Bx Substitute(ShapeFacts s, StageFacts f, ShapeMan q, StageMan k, float w, float h)
    {
        var m = q.M; var page = new Bx { W = w, H = h }; var t = Panel(page, "card", 0, 0, w, h); t.FillA = 1; t.Do = "card"; float iw = w - 2, ih = h - 2; const float hh = 76, foot = 46;
        Portrait(t, 14, hh / 2, 56, m.P); var x = t.Add(new Bx { X = iw - 34, Y = 9, W = 25, H = 25, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "close", Lit = true, TipTitle = "Close", Tip = new() }); x.Add(new Bx { X = 7, Y = 7, W = 10, H = 10, Sig = "x", Draw = p => { p.Line(0, 0, 9, 9, Ink, 1, 1.6f); p.Line(0, 9, 9, 0, Ink, 1, 1.6f); } });
        float right = iw - 50; void Fact(string what, string v, uint c, string live) { if (v == "") return; float fw = Math.Max(Room(what, 13), Room(v, 16)); T(t, right - fw, 14, fw, what, 13, Grey, false, 1); T(t, right - fw, 35, fw, v, 16, c, true, 1).Live = live; right -= fw + 26; }
        if (m.Hurt) Fact("Injury", m.Harmed + (HarmMeans(m) is { Length: > 0 } so ? ", " + char.ToLowerInvariant(so[0]) + so[1..] : ""), HarmWord(m.Knock), "hurt"); if (m.Mood != "") Fact("Body language", m.Mood, m.Mood is "Normal" ? Ink : Mind(m), "mood"); if (m.Fit > 0) Fact("Condition", $"{Math.Min(100, m.Fit):0}%", Condition(m.Fit), "fit"); if (SharpStep(m.Sharp) > 0) { float was = right; Fact("Match sharpness", SharpSaid(m.Sharp), SharpInk(m.Sharp), "sharp"); var g = SharpSign(m.Sharp, 16); g.X = R(was - Room(SharpSaid(m.Sharp), 16) - 22); g.Y = 38; t.Add(g); }
        string name = m.P.Is ? m.P.Name : m.Says; float room = right - 84, big = 25; while (big > 16 && HomePlan.Slim(name, big) + 6 > room) big -= 0.5f; HomePlan.Big(t, 84, 27 - big * 0.7f, room, name, big); ReportPlan.Fit(t, 84, 43, room, $"{(m.Plays != "" ? m.Plays : q.Plays)}, number {m.No}", 13.5f, Soft); Hr(t, 0, hh, iw);

        // the three it would suit, the one who asks for it most first. Always the room of three: what is under them stays where it is from one man to the next (owner 25 Dec
        // 2026, 94: "Statistics can be cut off if multiple positions. Needs to be locked in place")
        var men = q.Out ? new() : ShapeRule.For(s, q, 3); float y = hh + 1; Head(t, y, iw, "Replace", s.Subs < 0 ? "" : s.Subs == 1 ? "1 change left" : s.Subs + " changes left"); y += HeadH;
        if (men.Count == 0) { T(t, 12, y + 8, iw - 24, q.Out ? "Unavailable" : s.Subs == 0 ? "No changes left" : "No player in a matching position", 13.5f, Soft); }
        for (int i = 0; i < men.Count; i++)
        {
            var o = men[i].M; var r = t.Add(new Bx { X = 0, Y = y, W = iw, H = ForH, Live = "for" + i }); if (i > 0) Hr(r, 12, 0, iw - 24); float mid = ForH / 2; Spot(r, 12, mid, 54, o.Pos, 22); Portrait(r, 74, mid, 34, o.P); Icon(r, 116, mid, o.P); Called(r, 137, mid, 170, o.Says, 15, White); if (o.Role != "") T(r, 312, mid - 9.5f, 44, o.Role, 13, Soft);
            if (o.Fit > 0) { T(r, 366, mid - 9.5f, 40, $"{o.Fit:0}%", 13.5f, Condition(o.Fit), false, 1); } if (o.Rating > 0) Rating(r, 470, mid, o.Rating, "mark" + i, 44); string why = o.Hurt ? o.Harmed : o.Yellow ? "Booked" : ""; if (why != "") T(r, 480, mid - 9.5f, 62, why, 13, o.Hurt ? HarmWord(o.Knock) : Olr.Gold);
            Press(r, iw - 12 - 90, mid - 14, "Bring on", $"swap:{o.No}:{m.No}", i == 0, 28, 90); y += ForH;
        }
        y += (3 - men.Count) * ForH;
        Hr(t, 0, y, iw);

        // his season: the figures at the left, how they compare at the right
        float left = R(iw * 0.36f), end = ih - foot; Season(t, k, 0, y + 1, left, end - y - 1, false, "Season stats"); t.Add(new Bx { X = left, Y = y, W = 1, H = end - y, Fill = Rule }); var side = t.Add(new Bx { X = left + 1, Y = y + 1, W = iw - left - 1, H = end - y - 1 }); Head(side, 0, iw - left - 1, "Compared with position"); Pie(side, f, m, k, true, new List<NowMan>(), 0, HeadH, iw - left - 1, end - y - HeadH - 2);
        Hr(t, 0, end, iw); Press(t, 12, end + 9, "Other player", "pick:" + m.No, false, 28); float ax = iw - 12 - 53; foreach (bool back in new[] { true, false }) { var a = t.Add(new Bx { X = ax, Y = end + 9, W = 25, H = 28, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = back ? "man:back" : "man:next", Lit = true, TipTitle = back ? "Previous player" : "Next player", Tip = new() }); a.Add(new Bx { X = 7, Y = 7, W = 9, H = 13, Sig = back ? "<" : ">", Draw = p => p.Path(back ? new[] { 7f, 1f, 2f, 6.5f, 7f, 12f } : new[] { 2f, 1f, 7f, 6.5f, 2f, 12f }, Ink, 1, 1.6f) }); ax += 28; }
        return page;
    }

    // ---- somebody is dragged ----------------------------------------------------------------------------------------------------------------------------------------

    // Where a man stands on the screen: on FM's pitch, in our table, on our bench. Fits: he is one it can be done with, and whether it is a place the other one plays
    internal readonly record struct Target(int No, float X, float Y, float W, float H, bool Fits, bool Pitch);
    // over: the one under the mouse, null none; on: he comes from the bench
    internal static Bx Aims(ShapeMan man, bool on, IReadOnlyList<Target> all, ShapeMan over, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        foreach (var t in all.OrderBy(t => t.No == over?.No))
        {
            if (t.No == man.No) { page.Add(new Bx { X = t.X, Y = t.Y, W = t.W, H = t.H, Fill = Field, FillA = 0.35f, Edge = Olr.Accent, Round = 4 }); continue; }
            bool here = t.No == over?.No;
            if (!here) { page.Add(t.Fits ? new Bx { X = t.X, Y = t.Y, W = t.W, H = t.H, Fill = Good, FillA = 0.13f, Edge = Good, EdgeA = 0.8f, Round = t.Pitch ? 6 : 3 } : new Bx { X = t.X, Y = t.Y, W = t.W, H = t.H, Fill = Shade, FillA = 0.55f, Round = t.Pitch ? 6 : 0 }); continue; }
            uint c = on ? Off : Good; page.Add(new Bx { X = t.X - 3, Y = t.Y - 3, W = t.W + 6, H = t.H + 6, Fill = c, FillA = 0.2f, Edge = c, Round = 7 });
            if (t.Pitch) { string say = on ? "Comes off" : "Comes on"; float tw = Room(say, 13) + 16; var b = page.Add(new Bx { X = R(t.X + (t.W - tw) / 2), Y = t.Y + t.H + 5, W = tw, H = 21, Fill = on ? 0xB4383Eu : 0x1E7F50u, Round = 4 }); T(b, 0, 0.6f, tw, say, 13, White, true, 0); }
        }
        return page;
    }
    // The one who is dragged, at the mouse: who comes on and who goes off, with how fit each is, from the first moment on (owner 27 Dec 2026, of 0.44: "I'd prefer the on/off window
    // throughout, show the fitness % next to the player's name. If nobody is selected to come off, just have it display a faded "none selected"").
    // A sixth smaller since 29 Dec 2026 ("The drag box could also do with being slightly smaller")
    internal const string Nobody = "None selected";
    internal static Bx Ghost(ShapeMan man, bool on, ShapeMan over)
    {
        const float gh = 44, at = 48, word = 29, gap = 10; var (comes, goes) = on ? (man, over) : (over, man);
        static (string Says, uint Ink) Fitness(ShapeMan q) => q == null ? ("", Soft) : q.M.Hurt ? (q.M.Harmed, HarmWord(q.M.Knock)) : q.M.Fit > 0 ? ($"{Math.Min(100, q.M.Fit):0}%", Condition(q.M.Fit)) : ("", Soft);
        static float Long(ShapeMan q) => q == null ? Room(Nobody, 12.5f) : Room(q.M.Says, 12.5f) + (q.Sub && SharpW(q.M, 12) is > 0 and var sw ? gap + sw : 0) + (Fitness(q).Says is { Length: > 0 } f ? gap + Room(f, 12f) : 0);
        float gw = Math.Clamp(at + word + Math.Max(Long(comes), Long(goes)) + 12, 158, 360); var g = new Bx { W = gw, H = gh, Fill = Olr.Bar, Edge = over == null ? Olr.Accent : Good, Round = 7 }; Portrait(g, 7, gh / 2 - 1, 34, man.M.P);
        foreach (var (q, how, c, ty) in new[] { (comes, "On", Good, 3.5f), (goes, "Off", Off, 21f) })
        {
            T(g, at, ty, 26, how, 12.5f, c, true); if (q == null) { T(g, at + word, ty, gw - at - word - 10, Nobody, 12.5f, Olr.Mute); continue; }
            var (fit, ink) = Fitness(q); float fw = fit == "" ? 0 : Room(fit, 12f), sharp = q.Sub ? SharpW(q.M, 12) : 0, room = gw - at - word - 10 - (fw > 0 ? fw + gap : 0) - (sharp > 0 ? sharp + gap : 0), nw = Math.Min(room, Room(q.M.Says, 12.5f));
            ReportPlan.Fit(g, at + word, ty, room, q.M.Says, 12.5f, White); if (fw > 0) T(g, at + word + nw + gap, ty + 0.5f, fw, fit, 12f, ink); if (sharp > 0) Sharp(g, at + word + nw + (fw > 0 ? fw + gap : 0) + gap + sharp, ty + 9.5f, q.M, null, 12);
        }
        return g;
    }
    // Whether the two can change places: one who is on for one who can come on, as long as a change is left. One that waits for FM's Confirm can still be turned round
    internal static bool Leaves(ShapeFacts s, ShapeMan off) => off is { On: true } && !off.M.Red && (s.Subs != 0 || s.Waits);
    internal static bool Swaps(ShapeFacts s, ShapeMan sub, ShapeMan off) => Leaves(s, off) && sub is { On: false, Out: false, Went: false } && !sub.M.Red;
    // Anywhere on the bench, over somebody or not
    internal static bool OnSeats(ShapeFacts s, float x, float y, float w, float h) => ShapeAt(s, "seats", w, h) is { } b && x >= b.X && x < b.X + b.W && y >= b.Y && y < b.Y + b.H;
    // Where his card is: its middle at the mouse, all of it on the screen
    internal static (float Left, float Top) GhostAt(float x, float y, float w, float h, float allW, float allH) =>
        (Math.Clamp(x - w / 2, 4, Math.Max(4, allW - w - 4)), Math.Clamp(y - h / 2, 4, Math.Max(4, allH - h - 4)));
    // Everybody who can be dropped on, as he stands in our own table or on our bench. from the bench: the eleven
    internal static List<Target> Aimed(ShapeFacts s, StageFacts f, ShapeMan man, bool bench, float w, float h)
    {
        var l = new List<Target>(); var men = f.Now.Of(s.Home).Men;
        if (ShapeAt(s, "own", w, h) is { } o) { float rh = TeamRow(o.H); for (int i = 0; i < men.Count && i < 11; i++) if (s.Of(men[i].No) is { } q && (bench || q == man)) l.Add(new Target(q.No, o.X + 1, o.Y + 1 + TeamTop + i * rh, o.W - 2, rh, ShapeRule.Fits(man, q), false)); }
        if (Blocks(w) && ShapeAt(s, "seats", w, h) is { } b) { var seats = Seating(s); float rh = SeatH(seats.Count, b.H); for (int i = 0; i < seats.Count; i++) if (!bench || seats[i] == man) l.Add(new Target(seats[i].No, b.X + 1, b.Y + 1 + HeadH + LeftH + i * rh, b.W - 2, rh, !seats[i].Out && ShapeRule.Fits(seats[i], man), false)); }
        // beside the eleven on a 16:9 screen the bench stands along the foot
        else if (ShapeAt(s, "seats", w, h) is { } low) { var seats = ShapeRule.Bench(s); var (cols, rows, cw, rh) = Seats(seats.Count, low.W - 2, low.H - 2); for (int i = 0; i < seats.Count && i < cols * rows; i++) if (!bench || seats[i] == man) l.Add(new Target(seats[i].No, low.X + 1 + BenchLab + i % cols * cw, low.Y + 1 + i / cols * rh, cw, rh, !seats[i].Out && ShapeRule.Fits(seats[i], man), false)); }
        return l;
    }
}
