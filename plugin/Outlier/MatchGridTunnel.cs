using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The interview in the tunnel, before the match and after it (owner 1 Jan 2027, of 0.57.0: "Maybe there's a bit too much going on here - can it feel more like a tunnel interview in a
// similar manner to the dressing room team talk"). The one who asks at the left and you at the right, large; the question over the one and your last answer over the other, each pointing
// down at who said it; between you what can be said. What stood round it until now, and what was said before, are a press away.
// No Unity or FM types (pictures: tools/club-preview, "day-u-").
internal static partial class MatchGrid
{
    internal const string SaidOpen = "said";
    internal static Bx Tunnelled(DayFacts f, float w, float h, bool still = false)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; uint one = f.Us.H.One ?? Olr.EdgeStrong, two = f.Us.H.Two ?? White; var (side, mid) = StageRule.Wall(one); bool late = f.Over;
        float pw = R(Math.Clamp(w * 0.46f, 890, 1040)), px = R((w - pw) / 2), d = R(Math.Min(380, Math.Min(px - 24, h * 0.43f))), a = Math.Min(290, w * 0.135f), cy = h * 0.2f, ty = R(h * (w < LeastScreen ? 0.44f : 0.475f));
        page.Add(new Bx { Key = "ground", W = w, H = h, Sig = $"tunnel,{one},{two},{late}", Draw = p => Tunnel(p, w, h, w / 2, cy, a, h * 0.145f, h * 0.1f, one, two, side, mid, late) });

        // the two of you; who it is stands under him
        float ax = R(px - 14 - d), yx = R(px + pw + 14); if (f.Asker.Is) page.Add(new Bx { Key = "asker", X = ax, Y = h - d, W = d, H = d }).Add(new Bx { W = d, H = d, Face = f.Asker, Cut = true });
        if (f.You.Is) page.Add(new Bx { Key = "you", X = yx, Y = h - d, W = d, H = d }).Add(new Bx { W = d, H = d, Face = f.You, Cut = true });
        if (f.Asker.Is)
        {
            const float ph = 62; bool mood = !Unmoved.Contains(f.AskerSaid); float mw = mood ? Room(f.AskerSaid, 14) + 44 : 0, tw = Math.Max(Room(f.Asker.Name, 19) + 24, Room(f.Paper, 13.5f)), bw = Math.Min(d, tw + mw + 40); var b = page.Add(new Bx { Key = "who", X = R(ax + (d - bw) / 2), Y = h - ph - 14, W = bw, H = ph, Fill = Olr.Well, FillA = 0.94f, Edge = Rim, Round = 8 });
            Called(b, 14, 21, bw - 28 - mw, f.Asker.Name, 19, White); if (f.Paper != "") ReportPlan.Fit(b, 14, 34, bw - 24 - mw, f.Paper, 13.5f, Soft);
            if (mood) { int tone = DayRule.Tone(f.AskerSaid, f.AskerLevel, false); uint ink = Moody(tone); var c = page.Add(new Bx { Key = "mood", X = b.X + bw - mw - 12, Y = b.Y + ph / 2 - 13, W = mw, H = 26, Fill = tone == 0 ? Olr.Bar : Theme.Blend(Olr.Tile, ink, 0.24), Edge = ink, EdgeA = 0.6f, Round = 13 }); if (tone != 0) c.Add(new Bx { X = 10, Y = 5.5f, W = 13, H = 13, Sig = $"{tone}", Draw = p => Smile(p, tone, ink) }); T(c, tone != 0 ? 28 : 8, 12 - 9.8f, mw - (tone != 0 ? 36 : 16), f.AskerSaid, 14, White, false, tone != 0 ? (sbyte)-1 : (sbyte)0); }
        }

        // what was asked, and what you said last
        string words = f.Question != "" ? f.Question : f.Done ? "No more questions" : "", last = f.Said != "" ? f.Said : f.Past.Count > 0 ? f.Past[^1].Said : ""; const float tail = 18; float foot = ty - 12 - tail, qx = Math.Max(24, px - Math.Min(d * 0.62f, 210)), split = R(px + pw * 0.68f), high = h * 0.19f;
        void Bubble(string key, string over, string said, float x, float room, float most, bool mine)
        {
            const float ix = 20; float z = most, head = over != "" ? 20 : 0; while (z > 13 && ReportPlan.High(ReportPlan.Lines(said, z, (room - 2 * ix) * 0.97f), z) + head > high - 24) z -= 0.5f; int n = Math.Max(1, ReportPlan.Lines(said, z, (room - 2 * ix) * 0.97f)); float bw = n == 1 ? Math.Min(room, Math.Max(Room(said, z) + 8, over != "" ? 90 : 220) + 2 * ix) : room, th = ReportPlan.High(n, z), bh = R(th + head + 22);
            float bx = mine ? R(Math.Max(x, Math.Min(yx + d * 0.5f - 60, x + room - bw))) : x, at = mine ? Math.Clamp(yx + d * 0.42f - bx, 26, bw - 50) : Math.Clamp(ax + d * 0.62f - bx, 26, bw - 50); uint fill = mine ? Olr.Picked : Olr.Lifted; var b = page.Add(new Bx { Key = key, X = bx, Y = R(foot - bh), W = bw, H = bh + tail });
            b.Add(new Bx { W = bw, H = bh, Fill = fill, FillA = 0.97f, Round = 12 }); b.Add(new Bx { X = at, Y = bh - 1, W = 30, H = tail + 1, Sig = mine ? "m" : "a", Draw = p => p.Area(mine ? new[] { 0f, 0, 26, 0, 24, tail } : new[] { 2f, 0, 28, 0, 4, tail }, fill, 0.97f) });
            if (over != "") T(b, ix, 8, 120, over, 13, mine ? Title : Soft); b.Add(new Bx { X = ix, Y = 11 + head - (head > 0 ? 3 : 0), W = bw - 2 * ix, H = th, Text = said, Size = z, Ink = White, Wrap = true, Mid = true });
            if (mine && f.Past.Count > 0) { b.TipTitle = "Conversation so far"; b.Tip = f.Past.AsEnumerable().Reverse().SelectMany(q => new[] { ("You", q.Said), (Or(f.Asker.Name, "Question"), q.Asked) }).ToList(); }
        }
        if (words != "") Bubble("question", "", words, qx, split - 16 - qx, w < LeastScreen ? 20 : 23, false); if (last != "") Bubble("yours", "You said", last, split, Math.Min(w - 24, yx + d * 0.9f) - split, 17, true);

        // between you: what can be said
        float pt = ty, phh = h - 14 - pt; const float top = 46, bar = 48; var s = page.Add(new Bx { Key = "say", X = px, Y = pt, W = pw, H = phh, Fill = Olr.Well, FillA = 0.93f, Edge = Rim, Round = 9 }); HomePlan.Big(s, 16, 11, pw * 0.5f, f.Over ? Ended(f) : "Before the match", 19);
        if (f.Of > 0)
        {
            int now = Math.Clamp(f.Asked, 1, f.Of); float bw = Math.Min(40, (200 - 4 * (f.Of - 1)) / f.Of); float all = f.Of * (bw + 4) - 4, qw = 130; T(s, pw - 18 - all - 12 - qw, 13, qw, $"Question {now} of {f.Of}", 14, White, false, 1).Live = "of"; for (int i = 0; i < f.Of; i++) s.Add(new Bx { X = pw - 18 - all + i * (bw + 4), Y = 21, W = bw, H = 4, Fill = i + 1 < now || f.Done ? BlueRim : i + 1 == now ? White : Olr.EdgeStrong, Round = 2, Live = "q" + i });
        }
        Hr(s, 0, top - 6, pw - 2); Hr(s, 0, phh - bar, pw - 2);
        if (f.Done) { Talked(page, f, px + 8, pt + top - 2, pw - 16, phh - top - bar - LeaveRoom); Leaves(page, f, "Leave Interview", px, pt + phh - bar - LeaveH - 8, pw); }
        else Questioned(page, f, px + 16, pt + top - 4, pw - 32, phh - top - bar, true);
        // at its foot: what is known, what was said, and FM's further actions
        float by = pt + phh - bar + 9, bxx = px + 14; void Press(string key, string said, string act) { float bw = Room(said, 14) + 32; var b = page.Add(new Bx { Key = key, X = bxx, Y = by, W = bw, H = ActH, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "menu:" + act, Lit = true, Hot = Olr.Rule }); T(b, 0, ActH / 2 - 10.8f, bw - 2, said, 14, Ink, false, 0); bxx += bw + 8; }
        if (!f.Bare || f.Us.Eleven.Count > 0) Press("factsb", "Match facts", FactsOpen); if (f.Past.Count > 0 && !f.Done) Press("saidb", "Previous answers", SaidOpen); if (f.Acts) Action(page, f, px + pw - 14, by);

        if (f.Open is FactsOpen or SaidOpen)
        {
            page.Add(new Bx { Key = "shade", W = w, H = h, Fill = Olr.Deep, FillA = 0.86f, Do = "menu:" }); float right;
            if (f.Open == FactsOpen)
            {
                float col = Col(Math.Max(w, LeastW)), two2 = 2 * col + Gap; bool facts = !f.Bare; float all = (facts ? two2 + 12 : 0) + two2, x = R((w - all) / 2); var t = new Trio(col, x, x + (facts ? two2 + 12 : 0), 0, 0, facts, true); int from = page.Kids.Count;
                if (facts) { if (f.Report != null) Behind(page, f, false, t, h); else Ahead(page, f, t, h); } for (int i = from; i < page.Kids.Count; i++) Calm(page.Kids[i]); People(page, f, false, true, Cell(t, t.Px, h, 0, 0, 2, 3)); People(page, f, false, false, Cell(t, t.Px, h, 0, 3, 2, 2)); right = x + all;
            }
            else { float bw = Math.Min(900, w - 120), bh = Math.Min(h * 0.7f, 50 + f.Past.Count * 142), x = R((w - bw) / 2); var b = Panel(page, "told", x, R((h - bh) / 2), bw, bh, "Previous answers", f.Past.Count == 1 ? "1 question" : $"{f.Past.Count} questions"); Spoken(b, f.Past.SelectMany(q => new[] { (f.Asker, q.Asked, false), (f.You, q.Said, true) }).ToList(), f.You, bw - 2, bh - 2); right = x + bw; }
            Shut(page.Add(new Bx { Key = "shut", X = right + 10, Y = f.Open == FactsOpen ? 10 : R((h - Math.Min(h * 0.7f, 50 + f.Past.Count * 142)) / 2), W = 34, H = 34, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 5 }), 1, 1, "menu:", 30);
        }
        Calmly(page, still, f.Brisk); if (f.Open != "" && f.Open is not (FactsOpen or SaidOpen) && f.More.Count > 0) page.Add(Acts(f, w, h, default, (px, 0, pw + 2, by - 4 + 14 + ActH + 6)));
        return page;
    }
    // When it is over: all of it, as it was said
    private static void Talked(Bx page, DayFacts f, float x, float y, float w, float h) { if (f.Past.Count == 0) return; var t = page.Add(new Bx { Key = "asks", X = x, Y = y - HeadH, W = w, H = h + HeadH }); Spoken(t, f.Past.SelectMany(q => new[] { (f.Asker, q.Asked, false), (f.You, q.Said, true) }).ToList(), f.You, w, h + HeadH); }
}
