using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Your squad and your bench along the foot of the match (Nathan 24 Dec 2026 15:42: "Redesign the player strip along the bottom"; 15:00: "what are the bench
// figures?"). It lies where FM's own squad bar is and shows what that shows: every man's place, mark, condition, body language and what he did; how many changes
// and stoppages are left; and the whole bench at once, where FM has pages of it. A press opens his page, the right button FM's own menu of him, "Squad" makes
// the strip low and high again as FM's own button does. MatchNowStrip.cs puts it there.
internal static partial class MatchGrid
{
    internal static readonly string[] StripParts = { "squad", "bench" };
    internal const float StripH = 94, LowH = 40;                              // what it is drawn for; under 64 it is one line of names

    internal static Bx Strip(StageFacts f, float w, float h) { var p = new Bx { W = w, H = h }; foreach (string k in StripParts) p.Add(StripPart(f, k, w, h)); return p; }
    // still: at a break FM's own bar isn't there, which makes it low and high
    internal static Bx StripPart(StageFacts f, string key, float w, float h, bool still = false)
    {
        var page = new Bx { W = w, H = h }; float c = Col(w), cut = R(Side + 4 * (c + Gap)); float x = key == "squad" ? Side : cut, y = 0, sw = key == "squad" ? cut - Gap - Side : w - Side - cut, sh = h; bool low = h < 64;
        var t = Panel(page, key, x, y, sw, sh); if (key == "squad") Squad(t, f, sw - 2, sh - 2, low, still, still || Faces); else Bench(t, f, sw - 2, sh - 2, low, faces: still || Faces); return t;
    }
    private static void Up(Bx t, float x, float h) => t.Add(new Bx { X = x, W = 1, H = h, Fill = Rule });

    private static void Squad(Bx t, StageFacts f, float w, float h, bool low, bool still, bool faces)
    {
        var n = f.Now; var s = n.Of(n.OursHome); const float lab = 102; var b = t.Add(new Bx { W = lab, H = h }); if (!still) { b.Do = "strip"; b.Lit = true; b.TipTitle = low ? "Show conditions and body language" : "Show less"; b.Tip = new(); }
        b.Add(new Bx { X = 12, Y = low ? h / 2 - 11.5f : 8, W = 58, H = 23, Text = "SQUAD", Size = 17, Ink = Title, Bold = true, Narrow = true }); if (!still) Chevron(b, lab - 21, low ? h / 2 - 3 : 17);
        if (!low) { Count(b, 38, "Changes", n.Subs); Count(b, 60, "Stoppages", n.Stops); }
        void Count(Bx q, float y, string what, int left) { T(q, 12, y, 68, what, 11.5f, Soft); T(q, lab - 25, y - 1, 18, left < 0 ? "" : left.ToString(Inv), 13, White, true, 1); }
        int count = Math.Max(11, s.Men.Count); float cw = (w - lab) / count;
        for (int i = 0; i < s.Men.Count; i++)
        {
            var m = s.Men[i]; float x = R(lab + i * cw), mw = R(lab + (i + 1) * cw) - x; bool open = f.Grid.Open == "man:" + m.Id; var c = t.Add(new Bx { X = x, W = mw, H = h, Do = "man:" + m.Id, Lit = true, Fill = open ? Field : Back, FillA = open ? 0.55f : 0, Live = "cell" + i }); Up(c, 0, h); uint tone = Tone(m.Pos);
            c.Add(new Bx { X = 1, W = mw - 1, H = 3, Fill = tone, Live = "line" + i });
            if (low) { float r = 28; NameOf(c, 7, h / 2 + 1, mw - r - 12, m, 15); T(c, mw - r - 4, h / 2 - 8.5f, r, Mark(m.Rating), 13, MarkInk(m.Rating), true, 1).Live = "mark" + i; continue; }
            // with his face his mark stands in the list alone (24 Dec 15:00: "doesn't work when there's another rating in the table")
            if (faces) { Faced(c, 7, 6, 28, m, n, 1.5f, 0x3A4757); ReportPlan.Fit(c, 42, 11, mw - 47, NowRule.Place(m.Pos), 12.5f, Soft).Live = "pos" + i; }
            else { ReportPlan.Fit(c, 7, 9, mw - 51, NowRule.Place(m.Pos), 12, Soft).Live = "pos" + i; Rating(c, mw - 5, 18, m.Rating, "mark" + i, 38); c.Add(new Bx { X = 7, Y = 30, W = 20, H = 20, Shirt = new Kit { Back = s.One, Fore = s.Two } }); T(c, 7, 34, 20, m.No.ToString(Inv), 9, s.Two, true, 0); }
            var signs = new List<Bx>(); if (m.Red || m.Yellow) signs.Add(new Bx { W = 8, H = 12, Fill = m.Red ? 0xEE5A5Fu : 0xF2C230, Round = 1.5f }); if (m.Hurt) signs.Add(Inj()); if (faces) NameOf(c, 8, 44.5f, mw - 13, m, 15.5f); else NameOf(c, 31, 40, mw - 35, m, 15.5f);
            // a card or an injury ends the line of his condition: the name has the whole of its own
            float sx = mw - 8; foreach (var q in signs) { sx -= q.W; q.X = sx; q.Y = R(61 - q.H / 2); c.Add(q); sx -= 5; }
            if (m.Fit > 0) { float v = (float)Math.Min(100, m.Fit), bw = sx - 45; T(c, 8, 51.5f, 38, $"{v:0}%", 12.5f, Ink).Live = "fits" + i; c.Add(new Bx { X = 45, Y = 59, W = bw, H = 4, Fill = 0x2B3846, Round = 2 }); c.Add(new Bx { X = 45, Y = 59, W = bw * v / 100, H = 4, Fill = Condition(v), Round = 2, Live = "fit" + i }); }
            // how he is at the left, what he did at the right: a goal is what one looks for, and the mood gives way to it
            string did = Did(m); float dw = did == "" ? 0 : Room(did, 12.5f), room = mw - 16 - (dw > 0 ? dw + 5 : 0); if (did != "") T(c, mw - 8 - dw, 69.5f, dw, did, 12.5f, White, false, 1).Live = "did" + i;
            if (m.Mood != "") { float z = 12.5f; while (z > 9.5f && Room(m.Mood, z) > room) z -= 0.5f; if (Room(m.Mood, z) <= room) T(c, 8, 78 - z * 0.7f, room, m.Mood, z, Mind(m)).Live = "mood" + i; else { c.TipTitle = m.Says; c.Tip = new() { ("Body language", m.Mood) }; } } Injured(c, m);
        }
        if (s.Men.Count == 0) T(t, lab + 12, h / 2 - 9.5f, w - lab - 24, "Reading the match", Body, Grey);
    }
    // the condensed letters of FM's own markers, smaller for a long one
    private static void NameOf(Bx p, float x, float mid, float w, NowMan m, float size)
    {
        string s = m.Says; float Need(string q, float z) => HomePlan.Slim(q, z) * 1.03f + 2; if (Need(s, size - 3) > w) s = MatchStage.Brief(s); if (Need(s, size - 3) > w && s.LastIndexOf('-') is > 0 and var i) s = s[(i + 1)..]; float z = size; while (z > 8 && Need(s, z) > w) z -= 0.5f;
        p.Add(new Bx { X = x, Y = R(mid - z * 0.68f), W = w, H = R(z * 1.4f), Text = s, Size = z, Ink = White, Bold = true, Narrow = true });
    }
    internal static uint Condition(double v) => v >= 88 ? 0x22C873u : v >= 78 ? 0x9CCB3Cu : v >= 70 ? 0xE0C23Cu : 0xEE9440u;
    internal static uint Mind(NowMan m) => m.MoodLevel < 0 || m.MoodLevel is 12 or 13 ? Grey : m.MoodLevel > 13 ? Good : m.MoodLevel >= 8 ? 0xEE9440u : 0xEE5A5Fu;
    internal static string Did(NowMan m)
    {
        var l = new List<string>(); if (m.Goals > 0) l.Add(m.Goals > 1 ? m.Goals + " goals" : "Goal"); if (m.Assists > 0) l.Add(m.Assists > 1 ? m.Assists + " assists" : "Assist"); if (l.Count == 0 && m.On > 0) l.Add($"On {m.On}'"); return l.Count == 0 ? "" : l.Count == 1 ? l[0] : m.Goals > 0 && m.Assists > 0 ? $"{m.Goals} G, {m.Assists} A" : l[0];
    }

    // How the bench stands: so many next to each other in so many rows, each as wide as that, from there
    internal const float BenchLab = 104;
    internal static (int Cols, int Rows, float W, float H) Seats(int men, float w, float h) { bool low = h < 62; int rows = low ? 1 : 2, cols = Math.Clamp((men + rows - 1) / rows, 5, low ? 12 : Math.Max(5, (int)((w - BenchLab) / 118))); return (cols, rows, (w - BenchLab) / cols, h / rows); }
    // list, act, tint: on Tactics (MatchGridShape.cs), where a press or a drag brings him on
    internal static void Bench(Bx t, StageFacts f, float w, float h, bool low, List<NowMan> list = null, Func<NowMan, string> act = null, Func<NowMan, uint?> tint = null, bool faces = Faces)
    {
        var n = f.Now; var s = n.Of(n.OursHome); const float lab = BenchLab; t.Add(new Bx { X = 12, Y = low ? h / 2 - 11.5f : 8, W = 58, H = 23, Text = "BENCH", Size = 17, Ink = Title, Bold = true, Narrow = true });
        // who may still come on, then those who went off
        var men = list ?? s.Rest.OrderBy(m => m.Off > 0 ? 1 : 0).ToList(); int hurt = men.Count(m => m.Hurt), fit = men.Count(m => !m.Hurt && !(m.Off > 0) && !m.Red);
        if (men.Count == 0) { T(t, lab + 12, h / 2 - 9.5f, w - lab - 24, n.Known ? "Nobody on the bench" : "", Body, Grey); return; }
        if (!low && h < 86) T(t, 12, 34, 84, hurt > 0 ? $"{fit} fit, {hurt} inj" : $"{fit} fit", 12.5f, Soft).Live = "fit"; else if (!low) { T(t, 12, 38, 54, "Fit", 12.5f, Soft); T(t, 60, 38, 30, fit.ToString(Inv), 13, White, true, 1).Live = "fit"; T(t, 12, 60, 54, "Injured", 12.5f, Soft); T(t, 60, 60, 30, hurt.ToString(Inv), 13, hurt > 0 ? 0xE8862Bu : White, true, 1).Live = "hurt"; }
        var (cols, rows, cw, rh) = Seats(men.Count, w, h); int most = cols * rows; bool more = men.Count > most;
        // in one line of many a sign would take the name's room: then an orange line along the foot of his place says it, for all of them alike
        bool edge = low && men.Any(m => m.Hurt && HomePlan.Slim(m.Says, 10) * 1.03f + 2 > cw - 15 - InjW - 3);
        for (int i = 0; i < Math.Min(men.Count, most); i++)
        {
            float x = R(lab + i % cols * cw), mw = R(lab + (i % cols + 1) * cw) - x, y = i / cols * rh;
            if (more && i == most - 1) { var a = t.Add(new Bx { X = x, Y = y, W = mw, H = rh, Do = "tactics", Lit = true }); Up(a, 0, rh); T(a, 8, rh / 2 - 9.5f, mw - 14, $"{men.Count - i} more", 12.5f, Title); break; }
            var m = men[i]; bool open = f.Grid.Open == "man:" + m.Id, off = m.Off > 0; uint? tone = tint?.Invoke(m); var c = t.Add(new Bx { X = x, Y = y, W = mw, H = rh, Do = act?.Invoke(m) ?? "man:" + m.Id, Lit = true, Fill = tone ?? (open ? Field : Back), FillA = tone != null ? 0.26f : open ? 0.55f : 0, Live = "cell" + i }); Up(c, 0, rh); if (i >= cols) c.Add(new Bx { W = mw, H = 1, Fill = Rule });
            if (rh < 40 && !low) { Lean(c, s, m, mw, rh, i, off); continue; }
            bool face = faces && !low; float nx = 8; if (face) { Faced(c, 7, rh / 2 - 14, 28, m, n, 1.5f, 0x3A4757); nx = 42; } else if (!low) { c.Add(new Bx { X = 7, Y = 4, W = 19, H = 19, Shirt = new Kit { Back = s.One, Fore = s.Two } }); T(c, 6, 7.5f, 21, m.No.ToString(Inv), 8.5f, s.Two, true, 0); nx = 30; }
            float mid = low ? rh / 2 + 1 : 14, tag = m.Hurt && !edge ? InjW + 3 : 0; NameOf(c, nx, mid, mw - nx - 6 - tag, m, 15); if (m.Hurt && edge) c.Add(new Bx { X = 1, Y = rh - 3, W = mw - 1, H = 3, Fill = 0xE8862B }); else if (m.Hurt) { var j = Inj(); j.X = mw - 6 - j.W; j.Y = R(mid - InjW / 2); c.Add(j); }
            if (low) { Injured(c, m); continue; }
            // his positions, how he feels, how fit: the positions give way first, whole under the mouse
            float lx = face ? nx : 8; string v = off ? $"Off {m.Off}'" : m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : ""; float vw = Room(v, 12.5f), at = mw - 7 - vw; T(c, at, 24.5f, vw, v, 12.5f, off ? Grey : m.Fit > 0 && m.Fit < 88 ? Condition(m.Fit) : Ink, false, 1).Live = "v" + i; string all = m.Plays != "" ? m.Plays : m.Pos != 0 ? NowRule.Place(m.Pos) : "", plays = all; float left = at - lx - 5;
            string mood = off ? "" : m.Mood; float z = 12.5f; bool Fits(string p, string q) { for (z = 12.5f; z >= 10.5f; z -= 0.5f) if ((p == "" ? 0 : Room(p, z)) + (q == "" ? 0 : Room(q, z) + (p == "" ? 0 : 5)) <= left) return true; return false; }
            // all of them smaller, then fewer, then without the side he plays on, then without how he feels
            var ways = new List<string> { all }; while (ways[^1].LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) ways.Add(ways[^1][..cut]); if (ways[^1].IndexOf(" (", StringComparison.Ordinal) is > 0 and var side) ways.Add(ways[^1][..side]);
            bool found = false; foreach (string q in new[] { mood, "" }) { foreach (string p in ways) if (Fits(p, q)) { (plays, mood) = (p, q); found = true; break; } if (found) break; } if (!found) (plays, mood) = ("", ""); Fits(plays, mood);
            if (plays != "") T(c, lx, 33 - z * 0.68f, Room(plays, z), plays, z, Grey); if (plays != all || mood != m.Mood && !off) { c.TipTitle = m.Says; c.Tip = new() { ("Plays", all), ("Body language", m.Mood) }; }
            if (mood != "") { float mw2 = Room(mood, z); T(c, at - 5 - mw2, 33 - z * 0.68f, mw2, mood, z, Mind(m), false, 1).Live = "mood" + i; }
            Injured(c, m);
        }
    }
    private static void Injured(Bx c, NowMan m) { if (m.Hurt) { c.TipTitle = m.Says; (c.Tip ??= new()).Add(("Injured", "")); } }
    // on one line, where two rows have to stand close
    private static void Lean(Bx c, NowSide s, NowMan m, float w, float h, int i, bool off)
    {
        float mid = h / 2; c.Add(new Bx { X = 7, Y = R(mid - 10), W = 19, H = 19, Shirt = new Kit { Back = s.One, Fore = s.Two } }); T(c, 6, mid - 6, 21, m.No.ToString(Inv), 8.5f, s.Two, true, 0); string v = off ? $"Off {m.Off}'" : m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : ""; float vw = Room(v, 12.5f), right = w - 7 - vw; T(c, right, mid - 9, vw, v, 12.5f, off ? Grey : m.Fit > 0 && m.Fit < 88 ? Condition(m.Fit) : Ink, false, 1).Live = "v" + i;
        if (m.Hurt) { var j = Inj(); right -= j.W + 6; j.X = right; j.Y = R(mid - InjW / 2); c.Add(j); } string all = m.Plays != "" ? m.Plays : m.Pos != 0 ? NowRule.Place(m.Pos) : "", plays = all; float nw = Math.Min((right - 30) * 0.62f, HomePlan.Slim(m.Says, 15) * 1.03f + 4); NameOf(c, 30, mid + 0.5f, nw, m, 15); float at = 30 + nw + 6, room = right - at - 6, mw = m.Mood == "" || off ? 0 : Room(m.Mood, 12);
        if (mw > 0 && mw + 34 <= room) { T(c, right - 6 - mw, mid - 8.5f, mw, m.Mood, 12, Mind(m), false, 1).Live = "mood" + i; room -= mw + 6; }
        while (Room(plays, 12) > room && plays.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) plays = plays[..cut]; if (Room(plays, 12) > room && plays.IndexOf(" (", StringComparison.Ordinal) is > 0 and var side) plays = plays[..side];
        if (plays != "" && Room(plays, 12) <= room) T(c, at, mid - 8.5f, room, plays, 12, Grey); c.TipTitle = m.Says; c.Tip = new() { ("Plays", all), ("Body language", m.Mood) }; Injured(c, m);
    }

    // What stands beside FM's own group on top, in the same frame (matchbars.py): the pages FM shows only from Tactics
    internal const float PagesW = 268;
    internal static Bx Pages(float h)
    {
        var page = new Bx { W = PagesW, H = h }; var t = page.Add(new Bx { Key = "pages", W = PagesW, H = h, Fill = 0x121922, FillA = 0.96f, Edge = 0x3A4757, Round = 7 }); float x = 0;
        foreach (var (name, to, w) in new[] { ("Set Pieces", "SetPieces", 92f), ("Penalties", "Penalties", 82f), ("Opposition", "OppositionInstructions", 92f) })
        {
            var b = t.Add(new Bx { X = x, W = w, H = h - 2, Do = "page:" + to, Lit = true }); T(b, 0, h / 2 - 11, w, name, 14, White, false, 0); x += w; if (to != "OppositionInstructions") t.Add(new Bx { X = x - 1, W = 1.5f, H = h - 2, Fill = 0x2A3442 });
        }
        return page;
    }
}
