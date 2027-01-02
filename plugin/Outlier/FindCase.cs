using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, what stands beside the list: the one who was pressed, line by line against our own, what is good and what there is to consider, and the
// buttons. Somebody nobody has scouted has what is known. Hide Details puts it away, and the list has its room (FindPlan.cs)
internal static partial class FindPlan
{
    internal const int KeysShown = 7;

    private static void Case(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, float x, float y, float w, float h)
    {
        var t = Panel(page, "case", x, y, w, h, null); const float px = 18, headH = 105, foot = 12 + 42 + 8 + 36 + 12; float iw = w - 2, inner = iw - 2 * px;
        if (c == null) { T(t, px, h / 2 - 24, inner, !f.FoundIn && !f.Done || !s.N.Read && !f.Done ? "Reading\u2026" : f.Found.Count == 0 || s.Count(v.Find.Show) == 0 ? "Who you press in the list shows here" : "Press a player to see more", 15, Soft, false, 0); return; }
        var p = c.P; var o = s.Best; bool unseen = c.Level < 0;
        t.Add(new Bx { W = iw, H = headH - 1, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = iw, H = headH - 13, Fill = Olr.Bar }); t.Add(new Bx { Y = headH - 1, W = iw, H = 1, Fill = Olr.Edge }); t.Add(new Bx { X = px, Y = 14, W = 76, H = 76, Face = p.P });
        float nx = px + 76 + 16, nw = iw - px - nx; Name(t, nx, 28, nw, p, 22, f); Home(t, nx, 53, nw, p, 14.5f); T(t, nx, 69, nw, Verdict(s, c, nw, 15.5f), 15.5f, unseen ? White : VerdictInk(c), true);
        t.Add(new Bx { Y = h - 2 - foot, W = iw, H = 1, Fill = Olr.Edge }); Deeds(page, f, v, c, x + 1, y + h - 1 - foot + 1, iw, foot - 1); float end = h - 2 - foot, at = headH + 6; if (unseen) { Unscouted(t, f, p, px, at, inner, end); return; }

        // beside our own who plays there
        var rows = Beside(f, s, c, false); float rh = (float)Math.Clamp(Math.Floor((end - at - 30 - 212) / rows.Count), 23, 30); Names(t, px, at, inner, 30, p, o); at += 30; foreach (var r in rows) { Pair(t, px, at, inner, rh, r); at += rh; }
        // what is good, and under it what there is to consider
        t.Add(new Bx { X = px, Y = at, W = inner, H = 1, Fill = Olr.Rule }); at += 9;
        void Say(string head, uint ink, List<(char Sign, string Words)> l, int most, string none, float keep)
        {
            Head3(t, px, at, inner, head); t.Kids[^1].Ink = ink; at += 24; int n = 0; foreach (var (sign, q) in l) { float rn = Needs(q, inner, 15); if (n == most || at + rn > end - keep) break; at += Reason(t, px, at, inner, sign, q, 15); n++; } if (n == 0) { T(t, px, at, inner, none, 14.5f, Soft); at += 26; }
        }
        Say("Good", Olr.GoodText, c.For.Select(q => ('+', q)).ToList(), 3, c.Read ? "Nothing stands out" : "Reading\u2026", 24 + 26 + 6); at += 6; if (at + 50 > end) return; Say("To Consider", Olr.BadText, Doubts(c, 2), 2, c.Read ? "Nothing found" : "Reading\u2026", 2);
    }
    // What speaks against the player; and where the scouts don't know enough yet, that
    private static List<(char Sign, string Words)> Doubts(FindRule.Case c, int most)
    {
        var l = c.Against.Take(most).Select(q => ('-', q)).ToList(); if (c.Read && !c.P.Ours && c.Known < FindRule.Enough) l.Insert(Math.Min(l.Count, most - 1), ('?', $"Your scouts know {c.Known:0}% of this player")); return l;
    }
    // The club with its badge, and the age
    private static void Home(Bx t, float x, float mid, float w, Prospect p, float size, string more = "")
    {
        string age = double.IsNaN(p.Age) ? "" : $", {p.Age:0} years old", club = p.Free ? "Free agent" : !p.Club.Is ? "Club not known" : p.Club.Name; bool badge = !p.Free && p.Club.Is; float bx = badge ? 26 : 0;
        string line = club + age + more; if (Wide(line, size) * 0.96f > w - bx) line = club + age; if (Wide(line, size) * 0.96f > w - bx) line = club; if (badge) t.Add(new Bx { X = x, Y = mid - 9.5f, W = 19, H = 19, Badge = p.Club }); T(t, x + bx, mid - 10.5f, w - bx, line, size, Soft);
    }

    // What can be done with the one who is pressed: FM's own buttons, in a tile of their own, so that they stay while more comes in of the player
    private static void Deeds(Bx page, Recruiting f, RecruitView v, FindRule.Case c, float x, float y, float w, float h)
    {
        var p = c.P; var t = page.Add(new Bx { Key = "deeds", X = x, Y = y, W = w, H = h }); const float px = 18, gap = 8, big = 42, small = 36; float inner = w - 2 * px, third = (float)Math.Floor((inner - 2 * gap) / 3), y1 = 12, y2 = y1 + big + gap; bool no = v.Find.No(p.Id), with = v.Find.With.Contains(p.Id), full = v.Find.With.Count >= FindRule.MostWith;
        void Listing(float bx) { if (p.Listed) RecruitDraw.Fm(t, bx, y2, third, Do.OffShortlist, p.Tag, "Off Shortlist", false, small, size: 14); else Ruled(t, bx, y2, third, small, "Shortlist", Fate.Short, v, ReportRule.ToDo(f, Fate.Short, new[] { p.Id }), p.Id, false, 14); }
        void Refuse(float bx) => Button(t, bx, y2, third, no ? "Look Again" : "Not Interested", no ? "no:" + p.Id : "rule:n:" + p.Id, h: small, size: 14);
        if (c.Level < 0)
        {
            if (p.Scouted) RecruitDraw.Fm(t, px, y1, inner, Do.StopScout, p.Tag, "Stop Scouting", false, big, size: 15); else Ruled(t, px, y1, inner, big, "Send a Scout", Fate.Watch, v, ReportRule.ToDo(f, Fate.Watch, new[] { p.Id }), p.Id, true, 15);
            Listing(px); RecruitDraw.Fm(t, px + third + gap, y2, third, Do.Offer, p.Tag, "Make Offer", false, small, size: 14); Refuse(px + 2 * (third + gap)); return;
        }
        RecruitDraw.Fm(t, px, y1, inner, Do.Offer, p.Tag, "Make Offer", true, big, size: 15); Listing(px); Refuse(px + 2 * (third + gap));
        if (with || !full) Button(t, px + third + gap, y2, third, with ? "Stop Comparing" : "Compare", "with:" + p.Id, h: small, size: 14); else Button(t, px + third + gap, y2, third, "Compare Is Full", "tab:compare", h: small, size: 14);
    }

    // What is known of somebody without a scout
    private static void Unscouted(Bx t, Recruiting f, Prospect p, float px, float at, float w, float end)
    {
        Head3(t, px, at + 3, w, "What You Know"); at += 28; var r = p.More.Rep; string by = FoundIn(p);
        foreach (var (what, value) in new[] { ("Position", p.Words), ("Value", Worth(p)), ("Wage", Pay(p, f, true)), ("Contract to", p.Free ? "" : p.End.Year > 0 ? RecruitRule.MonthYear(p.End) : ""), ("Would join", FindRule.Joining(p.More.Joins)), ("Found by", by), ("Data score", p.HasData ? $"{p.Score}" : RecruitRule.ScoreCell(p).Text), ("Appearances", r?.Apps ?? ""), ("Average rating", r != null && r.Av > 0 ? r.Av.ToString("0.00", Inv) : ""), ("Scouting", p.Scouted ? "A scout is on it now" : "") })
        {
            if (value == "") continue; if (at + 30 > end) break; Fact(t, px, at, w, 30, what, value); at += 30;
        }
    }
    // A line: what it is at the left, what it says at the right
    private static void Fact(Bx t, float x, float y, float w, float h, string what, string value, uint ink = White, float size = 15)
    {
        t.Add(new Bx { X = x, Y = y, W = w, H = 1, Fill = Olr.Rule }); float ww = Wide(what, size) + 4, vw = w - ww - 8, z = size; while (z > 12 && Wide(value, z, true) * 0.96f > vw) z -= 0.5f; T(t, x, y + h / 2 - size * 0.7f, ww, what, size, Soft); T(t, x + ww + 8, y + h / 2 - z * 0.7f, vw, value, z, ink, true, 1);
    }

    // ---- two players line by line -----------------------------------------------------------------------------------------------------------

    private sealed class Duel { public string What = ""; public Action<Bx, float, float, float> Left, Right; }
    // The three parts of such a line, in a width
    private static (float Side, float Mid) Parts(float w) { float side = w < 300 ? 72 : (float)Math.Floor(w / 3.35f); return (side, w - 2 * side); }
    private static void Names(Bx t, float x, float y, float w, float h, Prospect p, Prospect o)
    {
        var (side, mid) = Parts(w); float more = Math.Min(mid * 0.14f, x - 4); void One(float bx, string s, uint ink) { float z = 15; while (z > 12 && Wide(s, z, true) * 0.96f > side + 2 * more) z -= 0.5f; T(t, bx - more, y + h / 2 - z * 0.7f, side + 2 * more, s, z, ink, true, 0); }
        One(x, Last(p, side, 15), White); One(x + side + mid, o == null ? "Nobody picked" : Last(o, side, 15), o == null ? Mute : White);
    }
    private static void Pair(Bx t, float x, float y, float w, float h, Duel d)
    {
        var (side, mid) = Parts(w); var b = t.Add(new Bx { X = x, Y = y, W = w, H = h }); b.Add(new Bx { W = w, H = 1, Fill = Olr.Rule }); d.Left(b, 0, h / 2, side); d.Right?.Invoke(b, side + mid, h / 2, side);
        const float over = 10; float z = 14, room = mid + 2 * over; while (z > 12 && Wide(d.What, z) > room - 2) z -= 0.5f; T(b, side - over, h / 2 - z * 0.7f, room, d.What, z, Soft, false, 0);      // (the figures leave that much at either side)
    }
    // whole: on Scout Reports, with the role's average and how both have done this season
    private static List<Duel> Beside(Recruiting f, FindRule.Seek s, FindRule.Case c, bool whole, bool brief = false)
    {
        var l = new List<Duel>(); var p = c.P; var o = s.Best; const float size = 15;
        static Action<Bx, float, float, float> Text(string q, uint ink, bool bold) => (b, x, m, w) => { if (q == "") T(b, x, m - 9.5f, w, "-", 13, Mute, false, 0); else { float z = size; while (z > 12 && Wide(q, z, bold) * 0.95f > w) z -= 0.5f; T(b, x, m - z * 0.7f, w, q, z, ink, bold, 0); } };
        static Action<Bx, float, float, float> Able(Prospect q) => (b, x, m, w) => { if (q.Now.Known) Stars(b, x + (w - 72) / 2, m, q.Now, q.Could); else T(b, x, m - 9.5f, w, "-", 13, Mute, false, 0); };
        void Both(string what, double his, double mine, Func<double, string> say, bool low = false) => l.Add(new Duel { What = what, Left = Text(double.IsNaN(his) ? "" : say(his), !double.IsNaN(mine) && (low ? his < mine : his > mine) ? Olr.GoodText : White, !double.IsNaN(mine) && (low ? his < mine : his > mine)), Right = o == null ? null : Text(double.IsNaN(mine) ? "" : say(mine), Olr.Second, false) });
        l.Add(new Duel { What = "Ability", Left = Able(p), Right = o == null ? null : Able(o) }); if (whole) Both(brief ? "For the role" : "Average for the role", Tenth(c.Role), Tenth(s.BestRole), x => x.ToString("0.0", Inv));
        foreach (string key in s.Keys.Take(KeysShown))
        {
            // known from one number to another: both are said, and only one known well enough is called better
            (double At, string Say) A(Prospect q) => q != null && q.More.At.TryGetValue(key, out var r) && PlayerCols.Attribute(r.Lo, r.Hi) is { Any: true } a ? (FindRule.Sure(q.More, key, out double mid) ? Math.Round(mid) : double.NaN, a.Text) : (double.NaN, "");
            var (his, say) = A(p); var (mine, ours) = A(o); bool up = his > mine; l.Add(new Duel { What = key, Left = Text(say, up ? Olr.GoodText : White, up), Right = o == null ? null : Text(ours, Olr.Second, false) });
        }
        if (whole) { static double D(Prospect q) => q is { HasData: true } ? q.Score : double.NaN; static double R(Prospect q) => q?.More.Rep is { Av: > 0 } r ? r.Av : double.NaN; Both("Data score", D(p), D(o), x => x.ToString("0", Inv)); Both("Average rating", R(p), R(o), x => x.ToString("0.00", Inv)); }
        Both("Wage", p.Wage, o?.Wage ?? double.NaN, x => OfferFigures.Short(x, f.Purse.Sign), true); return l;
        static double Tenth(double v) => double.IsNaN(v) ? v : Math.Round(v, 1);
    }
}
