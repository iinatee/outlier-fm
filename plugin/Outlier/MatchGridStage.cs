using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// In the room (owner 28 Dec 2026, 14:33, on 0.48.2: "Press conferences and player interactions need to have more life to them."; 14:43, of two drawings: "A: In the room",
// Fm Skin/screens/player-interactions/v2-life, and "Short interactions/interviews can stay pop ups. Meetings and press conferences can take up the full screen."). What a press
// conference, a meeting and the two windows have in common: the club's wall with the one who speaks on the left and you on the right, both large; under it the press or
// the squad as faces; under that what can be said.
//
//  * Everything on it is FM's: who speaks, what is said, how each of them takes it. A ring is round those whose mood is another one since your last answer.
//  * What you said stays beside you while the next question comes.
//  * A press lights the answer in the same frame. The rest comes on calmly over what it replaces, each part by itself: your words, those whose mood changed one after
//    another, then the next question. Nothing waits for it, and nothing of the page is made again for it.
// No Unity or FM types. The pages: PressRoomPlan.cs, MeetingPlan.cs.

// One of the faces under the wall. From: the mood before your last answer, where it was another one
internal sealed class Seen { public Named P = new(); public string Under = "", Mood = "", From = ""; public int Tone; public bool Speaks; public string Tip = ""; public List<(string, string)> Of; }

internal static class StageRule
{
    // The mood somebody had before the last answer: kept while the same answer is read again, and the one shown until now with a new one
    internal static string From(string was, string from, int then, int now) => then == now ? from : was;
    internal static bool Moved(string from, string mood) => !string.IsNullOrEmpty(from) && !string.IsNullOrEmpty(mood) && from != mood;

    // Who has another mood, those with the same change together: "Saliba, Eze and Rice from Neutral to Pleased"
    internal static List<string> Changes(IEnumerable<(string Name, string From, string Mood)> all, int most = 3) => all.Where(q => Moved(q.From, q.Mood) && !string.IsNullOrEmpty(q.Name)).GroupBy(q => (q.From, q.Mood)).OrderByDescending(g => g.Count())
        .Select(g => { var l = g.Select(q => q.Name).ToList(); int over = l.Count - most; if (over == 1) over = 0; var show = over > 0 ? l.Take(most).Append($"{over} more").ToList() : l; return (show.Count == 1 ? show[0] : string.Join(", ", show.Take(show.Count - 1)) + " and " + show[^1]) + $" from {g.Key.From} to {g.Key.Mood}"; }).ToList();

    // How the faces stand: in as few rows as leave each its room
    internal static (int Rows, int Cols) Rows(int n, float w)
    {
        int rows = 1; while (rows < 4 && n > 0 && w / Math.Ceiling(n / (double)rows) < (rows == 1 ? 112 : rows == 2 ? 92 : 74)) rows++; return (rows, Math.Max(1, (int)Math.Ceiling(n / (double)rows)));
    }

    // The wall behind them: the club's colour, darkened as on its other pages, a little lighter in the middle and never so light that white can't be read on it
    internal static (uint Side, uint Mid) Wall(uint ink)
    {
        bool dull = HomePlan.Dull(ink); double t = dull ? 0.34 : 0.62; while (t > 0.12 && ClubInk.Contrast(Theme.Blend(Olr.Well, ink, t), Olr.White) < 7) t -= 0.04; return (Sheet.Mix(HomePlan.Ground, ink, t * 0.55), Sheet.Mix(HomePlan.Ground, ink, t));
    }
}

internal static partial class MatchGrid
{
    private const float CalmIn = 0.24f, SaidIn = 0.2f, MoodStep = 0.07f;

    // What stands on the wall. Low: how high it is; Many: small crests all over it, as behind a press conference, else one large one
    private sealed class Stage
    {
        public Named Club = new(), You = new(), Beside = new(); public uint? Ink; public bool Many; public float H, Cut, Mine, At, Said, Cross;
        public string Under = "", Air = "", Words = "", Yours = ""; public List<(string, string)> Before;
    }

    private static void Wall(Bx page, DayFacts f, Stage s, float x, float y, float w)
    {
        float h = s.H; var (side, mid) = StageRule.Wall(s.Ink ?? Olr.EdgeStrong); var wall = page.Add(new Bx { Key = "wall", X = x, Y = y, W = w, H = h });
        wall.Add(new Bx { W = w, H = h, Sig = $"wall,{side},{mid}", Draw = p =>
        {
            const int n = 40; float r = Olr.Panel - 1; p.Area(HomePlan.Crown(w, h, r), side, 1); float step = (w - 2 * r) / n;
            for (int i = 0; i < n; i++) { double a = Math.Sin(Math.PI * (i + 0.5) / n); p.Rect(r + i * step, 0, step + 0.5f, h, Theme.Blend(side, mid, a), 1); }
        } });
        if (s.Club.Is)
        {
            var marks = wall.Add(new Bx { W = w, H = h, Clip = true });
            if (s.Many)
            {
                const float d = 46, dx = 172, dy = 88; marks.Faint = 0.1f; for (int r = 0; r * dy < h; r++) for (float at = r % 2 == 0 ? 22 : 22 + dx / 2; at < w - d / 2; at += dx) marks.Add(new Bx { X = R(at), Y = 14 + r * dy, W = d, H = d, Badge = s.Club });
            }
            else { float d = R(h * 1.9f); marks.Add(new Bx { X = R(w * 0.56f - d / 2), Y = R((h - d) / 2), W = d, H = d, Badge = s.Club, Faint = 0.14f }); }
        }
        wall.Add(new Bx { W = w, H = h, Sig = "shade", Draw = p => { const int n = 24; float from = h * 0.42f, step = (h - from) / n; for (int i = 0; i < n; i++) p.Rect(0, from + i * step, w, step, Olr.Deep, 0.72f * (i + 1) / n); } });

        // the one who speaks; beside an agent, a step back, the player
        bool you = s.You.Is && f.Asker.Name == s.You.Name; float cut = s.Cut, low = y + h;
        if (s.Beside.Is && f.Asker.Is) page.Add(new Bx { Key = "beside", X = x + s.At + cut * 0.72f, Y = low - cut * 0.9f, W = cut * 0.9f, H = cut * 0.9f }).Add(new Bx { W = cut * 0.9f, H = cut * 0.9f, Face = s.Beside, Cut = true, Faint = 0.6f });
        if (f.Asker.Is) page.Add(new Bx { Key = "asker", X = x + s.At, Y = low - cut, W = cut, H = cut }).Add(new Bx { W = cut, H = cut, Face = f.Asker, Cut = true });
        float qx = s.At + cut * (s.Beside.Is ? 1.62f : 1) + 20, mine = s.You.Is && !you ? s.Mine + 10 : 0, right = w - 12 - mine, top = h > 300 ? 20 : 14, qw = right - s.Said - 16 - qx;
        if (f.Asker.Is)
        {
            float nz = h > 300 ? 23 : 21, chip = Unmoved.Contains(f.AskerSaid) ? 0 : Room(f.AskerSaid, 14) + 48, room = w - qx - s.Cross - chip - (f.Of > 0 || s.Air != "" ? 244 : 0); float nw = Math.Min(room, Room(f.Asker.Name, nz));
            var who = page.Add(new Bx { Key = "who", X = x + qx, Y = y + top, W = nw, H = nz * 1.5f }); Called(who, 0, nz * 0.75f, nw, f.Asker.Name, nz, White);
            if (s.Under != "") { float uw = w - qx - s.Cross - (f.Of > 0 || s.Air != "" ? 244 : 12); ReportPlan.Fit(page.Add(new Bx { Key = "under", X = x + qx, Y = y + top + nz * 1.5f, W = uw, H = 22 }), 0, 1, uw, s.Under, 14.5f, Txt); }
            if (chip > 0)
            {
                int tone = f.Meets ? MeetRule.Tone(f.AskerSaid, f.AskerLevel) : DayRule.Tone(f.AskerSaid, f.AskerLevel, false); bool face = tone != 0; float cw = Room(f.AskerSaid, 14) + (face ? 42 : 24); var c = page.Add(new Bx { Key = "mood", X = x + qx + nw + 12, Y = y + top + nz * 0.75f - 13, W = cw, H = 26, Fill = Olr.Deep, FillA = 0.72f, Round = 13 });
                uint ink = Moody(tone); if (face) c.Add(new Bx { X = 11, Y = 6.5f, W = 13, H = 13, Sig = $"{tone}", Draw = p => Smile(p, tone, ink) }); T(c, face ? 30 : 12, 13 - 9.8f, cw - (face ? 42 : 24), f.AskerSaid, 14, ink);
            }
        }
        // what is said, as large as it has room for
        float qy = top + (f.Asker.Is ? h > 300 ? 76 : 66 : 0), qh = h - qy - 10;
        if (s.Words != "") { float z = h > 300 ? 25 : 22; while (z > 13 && ReportPlan.High(ReportPlan.Lines(s.Words, z, qw * 0.98f), z) > qh) z -= 1; page.Add(new Bx { Key = "question", X = x + qx, Y = y + qy, W = qw, H = qh }).Add(new Bx { W = qw, H = qh, Text = s.Words, Size = z, Ink = White, Wrap = true }); }

        // you, and what you said last
        if (mine > 0) page.Add(new Bx { Key = "you", X = x + w - 12 - s.Mine, Y = low - s.Mine, W = s.Mine, H = s.Mine }).Add(new Bx { W = s.Mine, H = s.Mine, Face = s.You, Cut = true });
        if (s.Yours != "")
        {
            const float px = 14, over = 25; float bw = s.Said - 2 * px, z = 16, most = h - (h > 300 ? 100 : 60) - 14 - over - 10; while (z > 12 && ReportPlan.High(ReportPlan.Lines(s.Yours, z, bw * 0.98f), z) > most) z -= 1; int fit = (int)((most - 1) / (z * 1.5f)); string words = ReportPlan.Within(s.Yours, z, bw * 0.98f, Math.Max(1, fit)); int lines = ReportPlan.Lines(words, z, bw * 0.98f); float th = ReportPlan.High(lines, z);
            float wide = lines == 1 ? Math.Min(bw, Room(words, z) + 4) : bw; bool more = s.Before is { Count: > 0 } || words != s.Yours; var b = page.Add(new Bx { Key = "yours", X = x + right - wide - 2 * px, Y = low - 14 - over - th - 8, W = wide + 2 * px, H = over + th + 8, Fill = Olr.Deep, FillA = 0.74f, Round = 10, TipTitle = more ? "Conversation so far" : null, Tip = more ? s.Before is { Count: > 0 } ? s.Before : new() { ("You", s.Yours) } : null });
            T(b, px, 7, 60, "You", 12.5f, Soft); b.Add(new Bx { X = px, Y = over, W = wide, H = th, Text = words, Size = z, Ink = White, Wrap = true });
        }
        if (f.Of > 0 || s.Air != "")
        {
            const float cw = 216; var c = page.Add(new Bx { Key = "count", X = x + w - 16 - cw - s.Cross, Y = y + top, W = cw, H = 58 }); float at = 0;
            if (f.Of > 0)
            {
                int now = Math.Clamp(f.Asked, 1, f.Of); T(c, 0, 0, cw, $"Question {now} of {f.Of}", 14, White, false, 1).Live = "of"; float bw = (cw - 4 * (f.Of - 1)) / f.Of; if (bw < 4) bw = 0; else bw = Math.Min(bw, 40);
                if (bw > 0) for (int i = 0; i < f.Of; i++) c.Add(new Bx { X = cw - (f.Of - i) * (bw + 4) + 4, Y = 25, W = bw, H = 4, Fill = i + 1 < now || f.Done ? BlueRim : i + 1 == now ? White : Olr.EdgeStrong, Round = 2, Live = "q" + i }); at = 36;
            }
            if (s.Air != "") ReportPlan.Fit(c, 0, at, cw, "Atmosphere: " + s.Air, 14, Txt, false, 1);
        }
    }
    private static uint Moody(int tone) => tone > 0 ? Olr.GoodText : tone == -1 ? Olr.BadText : tone < 0 ? Uneasy : Olr.Soft;

    // The faces, on a ground of their own. Each is a part of its own: only the one whose mood changes, or who speaks now, is drawn again
    private static float FacesH(int n, float w) { var (rows, _) = StageRule.Rows(n, w - 16); return n == 0 ? 0 : rows == 1 ? 154 : rows == 2 ? 252 : rows == 3 ? 306 : 340; }
    private static void Crowd(Bx page, List<Seen> l, float x, float y, float w, float h)
    {
        var strip = page.Add(new Bx { Key = "strip", X = x, Y = y, W = w, H = h, Fill = Olr.Well }); Hr(strip, 0, 0, w); Hr(strip, 0, h - 1, w); if (l.Count == 0) return;
        var (rows, cols) = StageRule.Rows(l.Count, w - 16); float cw = (w - 16) / cols, ch = (h - 10) / rows; bool under = rows == 1 && l.Any(q => q.Under != ""); float words = 19 + (under ? 18 : 0) + 19, d = Math.Min(rows == 1 ? 66 : 62, Math.Min(cw - 14, ch - words - 12)); int moved = 0;
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; int row = i / cols, here = Math.Min(cols, l.Count - row * cols); float left = (w - here * cw) / 2; bool other = StageRule.Moved(q.From, q.Mood);
            var c = page.Add(new Bx { Key = "f" + i, X = R(x + left + (i % cols) * cw) + 2, Y = R(y + 5 + row * ch), W = R(cw) - 4, H = R(ch) - 2, Fill = Olr.Picked, FillA = q.Speaks ? 1 : 0, Round = 6, TipTitle = q.Of is { Count: > 0 } ? q.Tip : null, Tip = q.Of is { Count: > 0 } ? q.Of : null, Late = other ? moved++ * MoodStep : 0 });
            float iw = c.W, top = Math.Max(4, (c.H - d - words - 5) / 2); HomePlan.Ringed(c, (iw - d) / 2, top, d, q.P, other ? q.Tone == 0 ? Olr.Mute : Moody(q.Tone) : Olr.Rule, other ? 3 : 1); float at = top + d + 5;
            float z = rows > 2 ? 12.5f : 14; Called(c, 3, at + 9.5f, iw - 6, q.P.Name, z, White, 0); at += 19; if (under) { ReportPlan.Fit(c, 3, at, iw - 6, q.Under, 12.5f, q.Speaks ? Txt : Soft, false, 0); at += 18; }
            if (Unmoved.Contains(q.Mood)) continue; uint ink = q.Speaks ? White : Moody(q.Tone); float mz = rows > 2 ? 12 : 13; bool face = q.Tone != 0 && Room(q.Mood, mz) * (other ? 1.06f : 1) + 18 <= iw - 6; while (mz > 10 && Room(q.Mood, mz) * (other ? 1.06f : 1) > iw - 6) mz -= 0.5f;
            float mw = Math.Min(iw - 6 - (face ? 18 : 0), Room(q.Mood, mz) * (other ? 1.06f : 1)), mx = (iw - mw - (face ? 18 : 0)) / 2; int tone = q.Tone; if (face) c.Add(new Bx { X = mx, Y = at + 3, W = 13, H = 13, Sig = $"{tone}", Draw = p => Smile(p, tone, ink) }); T(c, mx + (face ? 18 : 0), at + 9.5f - mz * 0.7f, mw, q.Mood, mz, ink, other);
        }
    }

    // A part of the room under a heading, without a panel of its own: the room is one
    private static Bx Plain(Bx page, string key, float x, float y, float w, float h, string title, string aside = null, string act = null)
    {
        var t = page.Add(new Bx { Key = key, X = x, Y = y, W = w, H = h }); Head(t, 1, w - 2, title, aside); return t;
    }
    // What was said until now, the latest first: a grey line, and under it a white one
    private static void Told(Bx page, string key, float x, float y, float w, float h, string title, string aside, string none, IReadOnlyList<(string Over, string Said)> l)
    {
        var t = Plain(page, key, x, y, w, h, title, aside); if (l.Count == 0) { if (none != "") T(t, 12, HeadH + 4, w - 24, none, Body, Soft); return; }
        float ih = h - HeadH - 2, room = w - 24; float High(string s, float z) => s == "" ? 0 : ReportPlan.High(ReportPlan.Lines(s, z, room * 0.96f), z); float all = l.Sum(q => 7 + High(q.Over, Body) + High(q.Said, 14) + 7); var into = t.Add(new Bx { Y = HeadH + 1, W = w, H = ih, Scrolls = all > ih, Sig = key }); float at = 0;
        foreach (var (over, said) in l)
        {
            float oh = High(over, Body), sh = High(said, 14); if (oh + sh <= 0) continue; var k = into.Add(new Bx { Y = at, W = w, H = 14 + oh + sh }); if (at > 0) Hr(k, 12, 0, w - 24); if (oh > 0) k.Add(new Bx { X = 12, Y = 7, W = room, H = oh, Text = over, Size = Body, Wrap = true, Ink = Soft }); if (sh > 0) k.Add(new Bx { X = 12, Y = 7 + oh, W = room, H = sh, Text = said, Size = 14, Wrap = true, Ink = White }); at += k.H;
        }
    }

    // How everything comes on: what was pressed first, then who takes it how, then what is asked next
    private static Bx Calmly(Bx page, bool still)
    {
        foreach (var k in page.Kids)
        {
            k.Fade = !still && k.Key is not ("ground" or "wall" or "strip" or "rule" or "close" or "aside" or "menu"); if (!k.Fade) { k.Late = 0; continue; }
            k.Slow = k.Key == "yours" ? SaidIn : CalmIn;
        }
        return page;
    }
}
