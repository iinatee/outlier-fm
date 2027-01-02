using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Your squad and your bench along the foot of the match (owner 24 Dec 2026 15:42: "Redesign the player strip along the bottom"; 15:00: "what are the bench
// figures?"). It lies where FM's own squad bar is and shows what that shows: every man's place, mark, condition, body language and what he did; how many changes
// and stoppages are left; and the whole bench at once, where FM has pages of it. A press opens his page, the right button FM's own menu of him, "Squad" makes
// the strip low and high again as FM's own button does. MatchNowStrip.cs puts it there.
internal static partial class MatchGrid
{
    internal static readonly string[] StripParts = { "squad", "bench" };
    internal const float StripH = 94, LowH = 40;                              // what it is drawn for; under 64 it is one line of names
    private const float SquadW = 1066;                                        // on a narrow screen: eleven men of about 88, five places of the bench beside them

    internal static Bx Strip(StageFacts f, float w, float h) { var p = new Bx { W = w, H = h }; foreach (string k in StripParts) p.Add(StripPart(f, k, w, h)); return p; }
    // still: at a break FM's own bar isn't there, which makes it low and high
    internal static Bx StripPart(StageFacts f, string key, float w, float h, bool still = false)
    {
        var page = new Bx { W = w, H = h }; float c = Col(w), cut = R(Slim(w) ? Side + SquadW + Gap : Side + 4 * (c + Gap)); float x = key == "squad" ? Side : cut, y = 0, sw = key == "squad" ? cut - Gap - Side : w - Side - cut, sh = h; bool low = h < 64;
        var t = Panel(page, key, x, y, sw, sh); if (key == "squad") Squad(t, f, sw - 2, sh - 2, low, still); else Bench(t, f, sw - 2, sh - 2, low); return t;
    }
    private static void Up(Bx t, float x, float h) => t.Add(new Bx { X = x, W = 1, H = h, Fill = Rule });

    private const float FootIcon = FaceIcon + 3;      // the hover of a player at the foot of his cell
    private static void Squad(Bx t, StageFacts f, float w, float h, bool low, bool still)
    {
        var n = f.Now; var s = n.Of(n.OursHome); const float lab = 102; var b = t.Add(new Bx { W = lab, H = h }); if (!still) { b.Do = "strip"; b.Lit = true; b.TipTitle = low ? "Show conditions and body language" : "Show less"; b.Tip = new(); }
        b.Add(new Bx { X = 12, Y = low ? h / 2 - 11.5f : 8, W = 58, H = 23, Text = "SQUAD", Size = Olr.HeadSize, Ink = Title, Bold = true, Narrow = true }); if (!still) Chevron(b, lab - 21, low ? h / 2 - 3 : 17);
        if (!low) { Allowed(b, 12, 35, lab - 21, "Changes", n.Subs, n.SubsOf); Allowed(b, 12, 61.5f, lab - 21, "Stoppages", n.Stops, n.StopsOf); }
        int count = Math.Max(11, s.Men.Count); float cw = (w - lab) / count;
        // their names in letters of one size, as large as the longest of them has room for
        float called = 15.5f; foreach (var m in s.Men) while (called > 13 && HomePlan.Slim(m.Says, called) * 1.03f + 2 > MathF.Floor(cw) - 46) called -= 0.5f;
        for (int i = 0; i < s.Men.Count; i++)
        {
            var m = s.Men[i]; float x = R(lab + i * cw), mw = R(lab + (i + 1) * cw) - x; bool open = f.Grid.Open == "man:" + m.Id; var c = t.Add(new Bx { X = x, W = mw, H = h, Do = "man:" + m.Id, Lit = true, Fill = open ? Field : Bad(m) ? Olr.Harm : Back, FillA = open ? 0.55f : Bad(m) ? HarmA : 0, Live = "cell" + i }); Up(c, 0, h); uint tone = m.Hurt ? HarmLine(m.Knock) : Tone(m.Pos);
            c.Add(new Bx { X = 1, W = mw - 1, H = 3, Fill = tone, Live = "line" + i });
            if (low) { float r = 28; var few = new List<Bx>(); foreach (float z in new[] { 13.5f, 12, 11 }) { float spare = mw - r - 17 - HomePlan.Slim(m.Says, z) * 1.03f; for (float large = 17; few.Count == 0 && large >= 12; large--) few = Deeds(m, large, spare); if (few.Count > 0) break; } float fw = Long(few); foreach (var q in few) { q.X += mw - r - 6 - fw; q.Y += R(h / 2 - 7); c.Add(q); } float nx = 7, nw = mw - r - 12 - (fw > 0 ? fw + 3 : 0); if (HomePlan.Slim(m.Says, 13.5f) * 1.03f + 2 + FootIcon <= nw) { Icon(c, 5, h / 2, m.P); nx += FootIcon; nw -= FootIcon; } NameOf(c, nx, h / 2 + 1, nw, m, 15); T(c, mw - r - 4, h / 2 - 8.5f, r, Mark(m.Rating), 13, MarkInk(m.Rating), true, 1).Live = "mark" + i; continue; }
            if (mw < LeanW) { Leaner(c, f, m, mw, i); Injured(c, m); continue; }
            Portrait(c, 5, 25, 32, m.P); Feels(c, m, 24, 26, 18); ReportPlan.Fit(c, 39, 8.5f, mw - 73, m.Role != "" ? m.Role : NowRule.Place(m.Pos), 11.5f, Soft).Live = "pos" + i; Rating(c, mw - 4, 16.5f, m.Rating, "mark" + i, 31); NameOf(c, 44, 36.5f, mw - 46, m, called); bool goes = f.Coming.Find(q => q.Off == m) is { On: not null };
            // a card or an injury ends the line of his condition: the name has the whole of its own
            var signs = new List<Bx>(); if (m.Red || m.Yellow) signs.Add(new Bx { W = 8, H = 12, Fill = m.Red ? Olr.Card : Olr.Gold, Round = 1.5f }); if (m.Hurt && goes) signs.Add(Inj(m)); float sx = mw - 8; foreach (var q in signs) { sx -= q.W; q.X = sx; q.Y = R(61 - q.H / 2); c.Add(q); sx -= 5; }
            if (m.Fit > 0) { float v = (float)Math.Min(100, m.Fit), bw = sx - 45; T(c, 8, 51.5f, 38, $"{v:0}%", 12.5f, Ink).Live = "fits" + i; c.Add(new Bx { X = 45, Y = 59, W = bw, H = 4, Fill = Olr.Rule, Round = 2 }); c.Add(new Bx { X = 45, Y = 59, W = bw * v / 100, H = 4, Fill = Condition(v), Round = 2, Live = "fit" + i }); }
            // the foot: his own of FM under the mouse, since when he is on, and at the right what he did; for a few seconds all of it gives way to a reaction that is new
            const float foot = 8 + FootIcon; if (f.Coming.Find(c => c.Off == m) is { On: { } next }) { Icon(c, 6, Math.Min(78, h - 11), m.P); c.TipTitle = m.Says; c.Tip = new() { ("Goes off at the next stoppage", "for " + next.Says) }; T(c, foot, 69.5f, mw - foot - 8, "Going off", 12.5f, Olr.BadText); Injured(c, m); continue; }
            Minded(c, m); if (Fresh(c, m, mw, h)) { Injured(c, m); continue; } Icon(c, 6, Math.Min(78, h - 11), m.P); float from = foot; if (m.Hurt) { bool alone = m.On <= 0 && m.Goals + m.Assists == 0; var j = Inj(m, alone); j.X = foot - 1; j.Y = R(78 - j.H / 2); c.Add(j); from = j.X + j.W + 4; }
            float end = mw - 5; string at = m.On > 0 ? m.On + "'" : ""; float aw = at == "" ? 0 : Room(at, 12.5f), least = aw > 0 ? 16 + aw : 0; var did = new List<Bx>(); float deed = 21; while (deed > 13 && m.Goals + m.Assists > 0 && did.Count < Math.Min(2, m.Goals + m.Assists)) did = Deeds(m, --deed, end - from - least + 2); if (did.Count == 0) for (deed = 21; deed > 13 && did.Count == 0;) did = Deeds(m, --deed, end - from);
            if (did.Count > 0) { end -= Long(did); foreach (var q in did) { q.X += end; q.Y += R(78 - deed / 2); c.Add(q); } }
            if (aw > 0 && from + 16 + aw <= end + 2) { var up = SwapIcon(true, 13); up.X = from; up.Y = 71.5f; c.Add(up); T(c, from + 16, 69.5f, aw, at, 12.5f, White).Live = "on" + i; } Injured(c, m);
        }
        if (s.Men.Count == 0) T(t, lab + 12, h / 2 - 9.5f, w - lab - 24, "Loading", Body, Grey);
    }
    // On a narrow screen: his role over his name, then how fit he is with his mark at the end, then his mood or what he did
    private const float LeanW = 96;
    private static void Leaner(Bx c, StageFacts f, NowMan m, float w, int i)
    {
        Portrait(c, 4, 25, 30, m.P); Feels(c, m, 20, 26, 17); float end = w - 5; if (m.Red || m.Yellow) { c.Add(new Bx { X = end - 8, Y = 10, W = 8, H = 12, Fill = m.Red ? Olr.Card : Olr.Gold, Round = 1.5f }); end -= 12; } const float from = 6 + FootIcon; float foot = w - 5 - from;
        ReportPlan.Fit(c, 37, 8.5f, end - 37, m.Role != "" ? m.Role : NowRule.Place(m.Pos), 11.5f, Soft).Live = "pos" + i; NameOf(c, 37, 34, w - 40, m, 15.5f, Leanest(m.Says, w - 40));
        if (m.Fit > 0) { float v = (float)Math.Min(100, m.Fit); T(c, 7, 49, 40, $"{v:0}%", 13, Condition(v)).Live = "fits" + i; } Rating(c, w - 5, 57.5f, m.Rating, "mark" + i, 34);
        bool goes = f.Coming.Find(q => q.Off == m) is { On: not null }; var did = goes ? new() : Deeds(m, 19, foot - (m.Hurt ? InjW + 3 : 0)); string said = goes ? "Going off" : did.Count > 0 || m.Hurt ? "" : m.On > 0 ? $"On {m.On}'" : ""; Minded(c, m); if (!goes && Fresh(c, m, w, c.H)) return; Icon(c, 4, Math.Min(77, c.H - 11), m.P); foreach (var q in did) { q.X += from; q.Y += 67.5f; c.Add(q); } if (m.Hurt) { var j = Inj(m, said == "" && did.Count == 0); j.X = said == "" && did.Count == 0 ? from - 1 : w - 5 - j.W; j.Y = R(77 - j.H / 2); c.Add(j); foot -= j.W + 3; } if (said == "") return; float z = 12.5f; while (z > 9.5f && Room(said, z) > foot) z -= 0.5f; if (Room(said, z) <= foot) T(c, from, 77 - z * 0.7f, foot, said, z, goes ? Olr.BadText : White).Live = "did" + i;
    }
    // How he is: one of the five faces of a team talk at the foot of his own, and none where he is as always; FM's word for it is under the mouse (owner 2 Jan 2027, of 0.59.1: "Can we
    // have a better way of displaying player reactions. They get cut off & it's too busy anyway."; drawing v20)
    private static void Feels(Bx c, NowMan m, float x, float y, float d)
    {
        int way = Felt(m.MoodLevel); if (m.Mood == "" || way == 2) return; var q = c.Add(new Bx { X = x, Y = y, W = d, H = d, Fill = Olr.Deep, Round = d / 2 }); float r = (d - 3) / 2; q.Add(new Bx { X = 1.5f, Y = 1.5f, W = 2 * r, H = 2 * r, Sig = "way" + way, Draw = p => WayFace(p, way, r) });
    }
    private static void Minded(Bx c, NowMan m) { if (m.Mood == "") return; c.TipTitle = m.Says; (c.Tip ??= new()).Add(("Body language", m.Mood)); }
    // The word itself, over the whole foot, in the seconds after it has changed; FM's sentences ("Delighted to make debut") as the kind they belong to
    private static bool Fresh(Bx c, NowMan m, float w, float h)
    {
        int way = Felt(m.MoodLevel); if (!m.Stirred || m.Hurt || m.Mood == "" || way == 2) return false; uint ink = WayInk(way); var b = c.Add(new Bx { X = 5, Y = Math.Min(69, h - 21), W = w - 9, H = 20, Fill = Theme.Blend(Olr.Tile, ink, 0.3), Edge = ink, EdgeA = 0.8f, Round = 10 });
        float z = 13; string s = m.Mood; float Need() => Wide(s, z, true) * 1.02f; while (z > 11 && Need() > w - 17) z -= 0.5f; if (Need() > w - 17) { s = Ways[way]; z = 13; while (z > 9 && Need() > w - 17) z -= 0.5f; } T(b, 0, 9 - z * 0.71f, w - 11, s, z, White, true, 0); return true;
    }
    // The whole name where it can be read, then without the first names, then what follows a hyphen; "Bruno G." is never "G."
    internal static string Leanest(string s, float w)
    {
        bool Fits(string q) => HomePlan.Slim(q, 10.5f) * 1.03f + 2 <= w;
        if (Fits(s)) return s; string b = s.EndsWith('.') ? s : MatchStage.Brief(s); if (Fits(b)) return b;
        if (s.EndsWith('.') && s.IndexOf(' ') is > 0 and var j) return s[..j]; return b.LastIndexOf('-') is > 0 and var i ? b[(i + 1)..] : b;
    }
    // the condensed letters of FM's own markers, smaller for a long one
    private static void NameOf(Bx p, float x, float mid, float w, NowMan m, float size, string said = null)
    {
        string s = said ?? m.Says; float Need(string q, float z) => HomePlan.Slim(q, z) * 1.03f + 2; if (said == null && Need(s, size - 3) > w) s = MatchStage.Brief(s); if (said == null && Need(s, size - 3) > w && s.LastIndexOf('-') is > 0 and var i) s = s[(i + 1)..]; float z = size; while (z > 8 && Need(s, z) > w) z -= 0.5f;
        p.Add(new Bx { X = x, Y = R(mid - z * 0.68f), W = w, H = R(z * 1.4f), Text = s, Size = z, Ink = White, Bold = true, Narrow = true });
    }
    internal static uint Condition(double v) => v >= 88 ? Olr.Good : v >= 78 ? Scale.Attributes.At(5) : v >= 70 ? Scale.Attributes.At(4) : Scale.Attributes.At(2);
    // FM's number of a man's body language is none of how good it is: 2 Frustrated, 3 Agitated, 12 Normal, 13 Calm, 14 Uninterested, 18 Confident, 19 Assured, 21 Motivated, 22 Fired up
    // (its logs; "Uninterested" stood there in green, 2 Jan 2027). One of the five of a team talk (Ways); what hasn't been seen yet between two kinds counts as no reaction
    internal static int Felt(int level) => level < 0 || level is 12 or 13 or (> 14 and < 18) ? 2 : level >= 21 ? 0 : level >= 18 ? 1 : level >= 8 ? 3 : 4;
    internal static uint Mind(NowMan m) => Felt(m.MoodLevel) switch { 2 => Grey, < 2 => Good, 3 => Olr.Amber, _ => Olr.Bad };

    // How the bench stands: so many next to each other in so many rows, each as wide as that, from there
    internal const float BenchLab = 104; private const float NarrowBench = 600;      // beside the eleven on a 16:9 screen: two rows, also when the strip is one line of names
    internal static (int Cols, int Rows, float W, float H) Seats(int men, float w, float h) { bool low = h < 62; int rows = low && w >= NarrowBench ? 1 : 2, cols = Math.Clamp((men + rows - 1) / rows, 5, low && rows == 1 ? 12 : Math.Max(5, (int)((w - BenchLab) / (w < NarrowBench ? 70 : 118)))); return (cols, rows, (w - BenchLab) / cols, h / rows); }
    // list, act, tint: on Tactics (MatchGridShape.cs), where a press or a drag brings him on
    internal static void Bench(Bx t, StageFacts f, float w, float h, bool low, List<NowMan> list = null, Func<NowMan, string> act = null, Func<NowMan, uint?> tint = null)
    {
        var n = f.Now; var s = n.Of(n.OursHome); const float lab = BenchLab; t.Add(new Bx { X = 12, Y = low ? h / 2 - 11.5f : 8, W = 58, H = 23, Text = "BENCH", Size = Olr.HeadSize, Ink = Title, Bold = true, Narrow = true });
        // who may still come on, then those who went off
        var men = list ?? s.Rest.OrderBy(m => m.Off > 0 ? 1 : 0).ToList(); int hurt = men.Count(m => m.Hurt), fit = men.Count(m => !m.Hurt && !(m.Off > 0) && !m.Red);
        if (men.Count == 0) { T(t, lab + 12, h / 2 - 9.5f, w - lab - 24, n.Known ? "No substitutes" : "", Body, Grey); return; }
        if (!low && h < 86) T(t, 12, 34, 84, hurt > 0 ? $"{fit} fit, {hurt} inj" : $"{fit} fit", 12.5f, Soft).Live = "fit"; else if (!low) { T(t, 12, 38, 54, "Fit", 12.5f, Soft); T(t, 60, 38, 30, fit.ToString(Inv), 13, White, true, 1).Live = "fit"; T(t, 12, 60, 54, "Injured", 12.5f, Soft); T(t, 60, 60, 30, hurt.ToString(Inv), 13, hurt > 0 ? Olr.Amber : White, true, 1).Live = "hurt"; }
        var (cols, rows, cw, rh) = Seats(men.Count, w, h); int most = cols * rows; bool more = men.Count > most;
        // in one line of many a sign would take the name's room: then an orange line along the foot of his place says it, for all of them alike
        bool edge = (low || w < NarrowBench) && men.Any(m => m.Hurt && HomePlan.Slim(m.Says, 10) * 1.03f + 2 > cw - 15 - InjW - 3 - (low && SharpStep(m.Sharp) > 0 ? 9 : 0));
        for (int i = 0; i < Math.Min(men.Count, most); i++)
        {
            float x = R(lab + i % cols * cw), mw = R(lab + (i % cols + 1) * cw) - x, y = i / cols * rh;
            if (more && i == most - 1) { var a = t.Add(new Bx { X = x, Y = y, W = mw, H = rh, Do = "tactics", Lit = true }); Up(a, 0, rh); T(a, 8, rh / 2 - 9.5f, mw - 14, $"{men.Count - i} more", 12.5f, Title); break; }
            var m = men[i]; bool open = f.Grid.Open == "man:" + m.Id, off = m.Off > 0; uint? tone = tint?.Invoke(m); var c = t.Add(new Bx { X = x, Y = y, W = mw, H = rh, Do = act?.Invoke(m) ?? "man:" + m.Id, Lit = true, Fill = tone ?? (open ? Field : Back), FillA = tone != null ? 0.26f : open ? 0.55f : 0, Live = "cell" + i }); Up(c, 0, rh); if (i >= cols) c.Add(new Bx { W = mw, H = 1, Fill = Rule });
            if (rh < 40 && !low) { Lean(c, s, m, mw, rh, i, off); continue; }
            bool lean = !low && mw < LeanW; float nx = 8; if (lean) { if (m.P.Ref != null) { Icon(c, 4, 14.5f, m.P); nx = 20; } } else if (!low) { Portrait(c, 6, rh / 2, 34, m.P); nx = 45; if (m.P.Ref != null) { Icon(c, 42, 14.5f, m.P); nx = 58.5f; } }
            float mid = low ? rows > 1 ? rh / 2 : rh / 2 + 1 : 14, tag = m.Hurt && !edge ? InjW + 1 : 0; float sign = low && !off && SharpStep(m.Sharp) > 0 ? rows > 1 ? 11 : 12 : 0; if (sign > 0) { nx = 5; float least = HomePlan.Slim(m.Says.EndsWith('.') ? MatchStage.Brief(m.Says) : m.Says, 8) * 1.03f + 3; while (sign > 9 && mw - nx - 5 - tag - sign < least) sign--; if (mw - nx - 5 - tag - sign < least) nx = 3; var g = SharpSign(m.Sharp, sign); g.X = mw - 3 - sign; g.Y = R(mid - sign / 2); c.Add(g); tag += sign - 1; } string v0 = low ? "" : off ? $"Off {m.Off}'" : m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : ""; float vr = v0 == "" ? 0 : Room(v0, 12.5f) + 4; 
            // his condition stands beside his name where the name keeps letters one can read, else on the line under it
            if (!low && !lean && !off && SharpStep(m.Sharp) > 0) { var g = SharpSign(m.Sharp, 16); g.X = 27; g.Y = R(rh / 2 + 4); g.Edge = Olr.Deep; c.Add(g); }
            float seen = low ? 0 : Math.Min(HomePlan.Slim(m.Says, 12.5f), HomePlan.Slim(MatchStage.Brief(m.Says), 12.5f)) * 1.03f + 2; bool under = lean || !low && mw - nx - 6 - tag - vr < seen; if (under) vr = 0; NameOf(c, nx, mid, mw - nx - (lean ? 3 : 6) - tag - vr, m, low && rows > 1 ? 13 : 15); if (m.Hurt && edge) c.Add(new Bx { X = 1, Y = rh - 3, W = mw - 1, H = 3, Fill = HarmLine(m.Knock) }); else if (m.Hurt) { var j = Inj(m); j.X = mw - 4 - j.W - vr - (sign > 0 ? sign + 1 : 0); j.Y = R(mid - InjW / 2); c.Add(j); }
            if (low) { Injured(c, m); continue; }
            // his positions and how fit; how he feels is under the mouse and on his card (owner 26 Dec 2026, of 0.36: "Body language next to positions doesn't work": there was room for it with one or two)
            string v = off ? $"Off {m.Off}'" : m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : ""; float vw = Room(v, 12.5f), at = mw - 6 - vw; bool comes = f.Coming.Any(q => q.On == m); if (!(comes && under)) T(c, at, under ? 24.5f : 5.5f, vw, v, 12.5f, off ? Grey : m.Fit > 0 && m.Fit < 88 ? Condition(m.Fit) : Ink, false, 1).Live = "v" + i; string all = m.Plays != "" ? m.Plays : m.Pos != 0 ? NowRule.Place(m.Pos) : "", plays = all; float left = mw - 52 + (lean ? 38 : 0), begin = lean ? 7 : 45; at = mw - 2; if (under && !comes) { left -= vw + 7; at -= vw + 7; }
            if (comes) { T(c, begin, 24.5f, lean ? mw - 12 : left, "Coming on", 12.5f, Good); c.TipTitle = m.Says; c.Tip = new() { ("Plays", all), ("Condition", v), ("Comes on at the next stoppage", "") }; Injured(c, m); continue; }
            if (lean && !off && SharpStep(m.Sharp) > 0) { var g = SharpSign(m.Sharp, 12); g.X = 4; g.Y = 28; c.Add(g); begin += 11; left = at - begin + 3; } float z = 12.5f; bool Fits(string p) { for (z = 12.5f; z >= (lean ? 10 : 10.5f); z -= 0.5f) if (p == "" || Room(p, z) <= left) return true; return false; }
            // all of them smaller, then fewer, then without the side he plays on
            var ways = new List<string> { all }; while (ways[^1].LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) ways.Add(ways[^1][..cut]); if (ways[^1].IndexOf(" (", StringComparison.Ordinal) is > 0 and var side) ways.Add(ways[^1][..side]); if (lean && ways[^1].IndexOf('/') is > 0 and var or) ways.Add(ways[^1][..or]);
            plays = ways.Find(Fits) ?? ""; Fits(plays); if (plays != "") T(c, begin, 33 - z * 0.68f, Room(plays, z), plays, z, Grey); c.TipTitle = m.Says; c.Tip = new() { ("Plays", all) }; if (m.Mood != "" && !off) c.Tip.Add(("Body language", m.Mood));
            Injured(c, m);
        }
    }
    private static void Injured(Bx c, NowMan m) { if (SharpStep(m.Sharp) > 0 && !(m.Off > 0) && m.On <= 0 && m.Role == "") { c.TipTitle = m.Says; (c.Tip ??= new()).Add(SharpTold(m)); } if (m.Hurt) { c.TipTitle = m.Says; (c.Tip ??= new()).Add((m.Harmed, HarmMeans(m))); } }
    // on one line, where two rows have to stand close
    private static void Lean(Bx c, NowSide s, NowMan m, float w, float h, int i, bool off)
    {
        float mid = h / 2; c.Add(new Bx { X = 7, Y = R(mid - 10), W = 19, H = 19, Shirt = new Kit { Back = s.One, Fore = s.Two } }); T(c, 6, mid - 6, 21, m.No.ToString(Inv), 8.5f, s.Two, true, 0); string v = off ? $"Off {m.Off}'" : m.Fit > 0 ? $"{Math.Min(100, m.Fit):0}%" : ""; float vw = Room(v, 12.5f), right = w - 7 - vw; T(c, right, mid - 9, vw, v, 12.5f, off ? Grey : m.Fit > 0 && m.Fit < 88 ? Condition(m.Fit) : Ink, false, 1).Live = "v" + i;
        if (m.Hurt) { var j = Inj(m); right -= j.W + 6; j.X = right; j.Y = R(mid - InjW / 2); c.Add(j); } string all = m.Plays != "" ? m.Plays : m.Pos != 0 ? NowRule.Place(m.Pos) : "", plays = all; float nw = Math.Min((right - 30) * 0.62f, HomePlan.Slim(m.Says, 15) * 1.03f + 4); NameOf(c, 30, mid + 0.5f, nw, m, 15); float at = 30 + nw + 6, room = right - at - 6;
        while (Room(plays, 12) > room && plays.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) plays = plays[..cut]; if (Room(plays, 12) > room && plays.IndexOf(" (", StringComparison.Ordinal) is > 0 and var side) plays = plays[..side];
        if (plays != "" && Room(plays, 12) <= room) T(c, at, mid - 8.5f, room, plays, 12, Grey); c.TipTitle = m.Says; c.Tip = new() { ("Plays", all), ("Body language", m.Mood) }; Injured(c, m);
    }

    // What stands beside FM's own group on top, in the same frame (matchbars.py): the pages FM shows only from Tactics
    // slim: on a 16:9 screen, where the score grows to the left with the minutes of stoppage time (0.47.1: "90:00 (+8)" began under "Opposition")
    internal const float PagesW = 268, PagesSlim = 248;
    internal static Bx Pages(float h, bool slim = false)
    {
        float all = slim ? PagesSlim : PagesW, less = (PagesW - PagesSlim) / 3; if (!slim) less = 0;
        var page = new Bx { W = all, H = h }; var t = page.Add(new Bx { Key = "pages", W = all, H = h, Fill = Olr.Well, FillA = 0.96f, Edge = Olr.Edge, Round = 7 }); float x = 0;
        foreach (var (name, to, wide) in new[] { ("Set Pieces", "SetPieces", 92f), ("Penalties", "Penalties", 82f), ("Opposition", "OppositionInstructions", 92f) })
        {
            float w = wide - less;
            var b = t.Add(new Bx { X = x, W = w, H = h - 2, Do = "page:" + to, Lit = true }); T(b, 0, h / 2 - (slim ? 10 : 11), w, name, slim ? 13 : 14, White, false, 0); x += w; if (to != "OppositionInstructions") t.Add(new Bx { X = x - 1, W = 1.5f, H = h - 2, Fill = Olr.Lifted });
        }
        return page;
    }
}
