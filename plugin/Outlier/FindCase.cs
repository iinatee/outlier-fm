using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, what stands beside the list: at the left our own player in the place, the role and what it needs, and the team small, for another
// place (21:9 only); at the right the one who was pressed, line by line against our own, what is good and what there is to consider, and the buttons.
// Somebody nobody has scouted has what is known and what a scout would find out there (FindPlan.cs)
internal static partial class FindPlan
{
    private const int KeysShown = 6;

    private static void Now(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, float x, float y, float w, float h)
    {
        var n = s.N; var p = n.Man; var t = Panel(page, "now", x, y, w, h, n.Open && p != null ? "Your Best Player Here" : "Your Player Now"); const float px = 16; float iw = w - 2, inner = iw - 2 * px, at = HeadH + 14; void Rule_() => t.Add(new Bx { Y = at, W = iw, H = 1, Fill = Olr.Rule });
        t.Add(new Bx { X = px, Y = at, W = 66, H = 66, Face = p?.P ?? new Named() }); float nx = px + 66 + 14, nw = iw - px - nx; uint ink = n.State >= 2 ? Olr.Gold : Soft;
        if (p == null) { T(t, nx, at + 10, nw, "Nobody yet", 17, White, true); T(t, nx, at + 36, nw, n.Name, 14, Soft); }
        else { Name(t, nx, at + 11, nw, p, 17, f); Stars(t, nx, at + 34, p.Now, p.Could, "Not known"); T(t, nx, at + 46, nw, n.Why, 14, ink); }
        at += 66 + 14; Rule_(); at += 11; Head3(t, px, at, inner, "Role"); at += 25;
        foreach (var (what, r) in new[] { ("IP", n.With.Find(r => r.Own)), ("OOP", n.Without.Find(r => r.Own)) }) { T(t, px, at + 2, 38, what, 13, Mute); T(t, px + 42, at, inner - 42, r == null ? "Not known" : RoleFit(r.Name, inner - 42, 15), 15, r == null ? Mute : Txt); at += 26; }
        at += 9; Rule_(); at += 11; Head3(t, px, at, inner, "What the Role Needs"); at += 24; int rows = Math.Min(KeysShown, s.Keys.Length); float rh = h > 700 ? 27 : 24;
        for (int i = 0; i < rows; i++) { if (i > 0) t.Add(new Bx { X = px, Y = at, W = inner, H = 1, Fill = Olr.Lifted }); T(t, px, at + rh / 2 - 10.5f, inner - 40, s.Keys[i], 15, Txt); bool sure = p != null && FindRule.Sure(p.More, s.Keys[i], out _); double a = double.NaN; if (sure) FindRule.Sure(p.More, s.Keys[i], out a); T(t, iw - px - 40, at + rh / 2 - 10.5f, 40, sure ? a.ToString("0", Inv) : p == null ? "" : "?", 15, sure ? White : Mute, true, 1); at += rh; }
        at += 10; Rule_(); at += 11; if (h - 2 - at < 150) return; Head3(t, px, at, inner, "Change Position"); at += 27; Mini(t, f, n, px, at, inner, h - 2 - 14 - at);
    }

    private static void Case(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, float x, float y, float w, float h)
    {
        var t = Panel(page, "case", x, y, w, h, null); const float px = 18, headH = 114, big = 44, small = 38; float iw = w - 2, inner = iw - 2 * px;
        if (c == null) { T(t, px, h / 2 - 24, inner, !f.FoundIn && !f.Done || !s.N.Read && !f.Done ? "Reading\u2026" : f.Found.Count == 0 || s.Count(v.Find.Show) == 0 ? "Who you press in the list shows here" : "Press a player to see more", 15, Soft, false, 0); return; }
        var p = c.P; var o = s.Best; bool unseen = c.Level < 0;
        t.Add(new Bx { W = iw, H = headH - 1, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = iw, H = headH - 13, Fill = Olr.Bar }); t.Add(new Bx { Y = headH - 1, W = iw, H = 1, Fill = Olr.Edge }); t.Add(new Bx { X = px, Y = 15, W = 84, H = 84, Face = p.P });
        float nx = px + 84 + 16, nw = iw - px - nx; Name(t, nx, 32, nw, p, 21, f); string age = double.IsNaN(p.Age) ? "" : $"{p.Age:0} years old", club = p.Free || !p.Club.Is ? p.Free ? "Free agent" : "Club not known" : p.Club.Name, line = age == "" ? club : $"{club}, {age}"; if (Wide(line, 14) * 0.94f > nw - 26) line = club;
        if (!p.Free && p.Club.Is) { t.Add(new Bx { X = nx, Y = 50, W = 19, H = 19, Badge = p.Club }); T(t, nx + 26, 49.5f, nw - 26, line, 14, Soft); } else T(t, nx, 49.5f, nw, line, 14, Soft); T(t, nx, 73, nw, Verdict(s, c, nw, 15), 15, VerdictInk(c), true);

        // the buttons, at the foot
        float foot = h - 2 - 14 - small - 10 - big - 14, by1 = foot + 14, by2 = by1 + big + 10, gap = 10; t.Add(new Bx { Y = foot, W = iw, H = 1, Fill = Olr.Rule }); bool no = v.Find.No(p.Id), with = v.Find.With.Contains(p.Id), full = v.Find.With.Count >= FindRule.MostWith, scout = p.Tag != null && !p.Ours && !double.IsNaN(c.Known) && c.Known < FindRule.Enough;
        string listed = Wide("Remove from Shortlist", 13) + 10 <= (inner - 2 * gap) / 3 ? "Remove from Shortlist" : "Off Shortlist"; float half = (inner - gap) / 2, third = (inner - 2 * gap) / 3;
        void Scout(float bx, float bw, bool main) => RecruitDraw.Fm(t, bx, by1, bw, p.Scouted ? Do.StopScout : Do.Scout, p.Tag, p.Scouted ? "Stop Scouting" : "Send a Scout", main && !p.Scouted, big); void Listing(float bx, float bw) => RecruitDraw.Fm(t, bx, by2, bw, p.Listed ? Do.OffShortlist : Do.Shortlist, p.Tag, p.Listed ? listed : "Shortlist", false, small);
        if (unseen) { Scout(px, half + 20, true); RecruitDraw.Fm(t, px + half + 20 + gap, by1, half - 20, Do.Offer, p.Tag, "Make Offer", false, big); Listing(px, half); Button(t, px + half + gap, by2, half, no ? "Look Again" : "Not Interested", "no:" + p.Id, h: small); }
        else
        {
            RecruitDraw.Fm(t, px, by1, scout ? half + 20 : inner, Do.Offer, p.Tag, "Make Offer", true, big); if (scout) Scout(px + half + 20 + gap, half - 20, false);
            Listing(px, third); if (with || !full) Button(t, px + third + gap, by2, third, with ? "Stop Comparing" : "Compare", "with:" + p.Id, h: small); else Button(t, px + third + gap, by2, third, "Compare Is Full", "tab:compare", h: small); Button(t, px + 2 * (third + gap), by2, third, no ? "Look Again" : "Not Interested", "no:" + p.Id, h: small);
        }
        float at = headH; if (unseen) { Unscouted(t, f, s, c, px, at, inner, foot); return; }

        // beside our own who plays there
        var rows = Beside(f, s, c); float rh = h > 700 ? 27 : 25, mid = 124, side = (inner - mid) / 2; at += 8; T(t, px, at + 4, side - 12, Last(p, side - 12, 14), 14, White, true, 1); if (o != null) T(t, px + side + mid + 12, at + 4, side - 12, Last(o, side - 12, 14), 14, White, true); at += 30;
        while (rows.Count > 4 && at + rows.Count * rh + 10 + 24 + 3 * 26 > foot) { int k = rows.FindLastIndex(r => r.Key); if (k < 0) break; rows.RemoveAt(k); }      // the reasons have room for three lines at the least
        foreach (var r in rows) { var b = t.Add(new Bx { X = px, Y = at, W = inner, H = rh }); b.Add(new Bx { W = inner, H = 1, Fill = Olr.Rule }); r.Left(b, 0, rh / 2, side - 12, 1); T(b, side, rh / 2 - 10, mid, r.What, 14, Soft, false, 0); r.Right?.Invoke(b, side + mid + 12, rh / 2, side - 12, -1); at += rh; }

        // what is good, and what there is to consider
        at += 10; t.Add(new Bx { Y = at, W = iw, H = 1, Fill = Olr.Rule }); at += 11; float colw = (inner - 20) / 2, room = foot - 6 - at - 24;
        void Say(float bx, string head, uint ink, IEnumerable<(char Sign, string Words)> l, string none)
        {
            t.Add(new Bx { X = bx, Y = at, W = colw, H = 20, Text = head.ToUpperInvariant(), Size = Olr.SubSize, Ink = ink, Bold = true, Narrow = true }); float ry = 0; foreach (var (sign, q) in l) { float rn = Needs(q, colw); if (ry + rn > room + 7) continue; ry += Reason(t, bx, at + 24 + ry, colw, sign, q); } if (ry == 0) T(t, bx, at + 24, colw, none, 14, Soft);
        }
        Say(px, "Good", Olr.GoodText, c.For.Take(7).Select(q => ('+', q)), c.Read ? "Nothing stands out" : "Reading\u2026");
        var other = c.Against.Take(6).Select(q => ('-', q)).ToList(); if (c.Read && !p.Ours && c.Known < FindRule.Enough) other.Insert(Math.Min(other.Count, 3), ('?', $"Your scouts know {c.Known:0}% of this player")); Say(px + colw + 20, "To Consider", Olr.BadText, other, c.Read ? "Nothing found" : "Reading\u2026");
    }

    // What is known of somebody without a scout, and what one would find out
    private static void Unscouted(Bx t, Recruiting f, FindRule.Seek s, FindRule.Case c, float px, float at, float w, float foot)
    {
        var p = c.P; at += 12; Head3(t, px, at, w, "What You Know"); at += 25; string by = FindRule.FoundBy(p); if (Wide(by, 14, true) * 0.94f > w - 120 && by.IndexOf(',') is > 0 and var cut) by = by.Substring(0, cut); bool first = true;
        foreach (var (what, value) in new[] { ("Position", p.Words), ("Value", Worth(p)), ("Wage", Pay(p, f, true)), ("Contract to", p.Free ? "" : p.End.Year > 0 ? p.End.Year.ToString(Inv) : ""), ("Would join", FindRule.Joining(p.More.Joins)), ("Statistics", p.HasData ? $"{p.Score} of 100" : ""), ("Found by", by.Replace("Found by your scouts", "Your scouts").Replace("Found by scouts", "Your scouts").Replace("On your shortlist", "Your shortlist").Replace("From your leagues", "Your leagues")) })
        {
            if (value == "") continue; if (!first) t.Add(new Bx { X = px, Y = at, W = w, H = 1, Fill = Olr.Rule }); first = false; T(t, px, at + 6, 110, what, 14, Soft); T(t, px + 110, at + 6, w - 110, value, 14, White, true, 1); at += 32; if (at + 130 > foot) break;
        }
        at += 10; t.Add(new Bx { Y = at, W = w + 2 * px, H = 1, Fill = Olr.Rule }); at += 12; Head3(t, px, at, w, "What a Scout Finds Out"); at += 26; string say = "Ability, attributes and whether the role suits." + (s.Best == null ? "" : $" Until then there is nothing to compare with {s.Best.Last}."); int n = Lines(say, w, 15); t.Add(new Bx { X = px, Y = at, W = w, H = n * 21 + 2, Text = say, Size = 15, Wrap = true }); at += n * 21 + 10;
        int free = f.ScoutsIn ? FindRule.Free(f) : -1; if (free >= 0 && f.Scouts.Count > 0 && at + 22 < foot) T(t, px, at, w, p.Scouted ? "A scout is watching already." : free == 0 ? $"All {f.Scouts.Count} of your scouts are busy; the next one free goes." : $"{free} of your {f.Scouts.Count} scouts {(free == 1 ? "is" : "are")} free.", 14, Soft);
    }

    private sealed class Duel { public string What = ""; public bool Key; public Action<Bx, float, float, float, sbyte> Left, Right; }
    private static List<Duel> Beside(Recruiting f, FindRule.Seek s, FindRule.Case c)
    {
        var l = new List<Duel>(); var p = c.P; var o = s.Best;
        Action<Bx, float, float, float, sbyte> Text(string q, uint ink = Txt, bool bold = false, float size = 14) => (b, x, m, w, a) => { if (q == "") Unknown(b, x, m, w, a); else { float z = size; while (z > 12 && Wide(q, z, bold) * 0.92f > w) z -= 0.5f; T(b, x, m - 10.5f, w, q, z, ink, bold, a); } };
        void Both(string what, Func<Prospect, bool, Action<Bx, float, float, float, sbyte>> of, bool key = false) => l.Add(new Duel { What = what, Key = key, Left = of(p, false), Right = o == null ? null : of(o, true) });
        Both("Ability", (q, _) => (b, x, m, w, a) => { if (q.Now.Known) Stars(b, a > 0 ? x + w - 72 : x, m, q.Now, q.Could); else Unknown(b, x, m, w, a); });
        foreach (string key in s.Keys.Take(KeysShown))
        {
            double A(Prospect q) => q != null && FindRule.Sure(q.More, key, out double a) ? Math.Round(a) : double.NaN; double his = A(p), mine = A(o);
            Both(key, (q, ours) => (ours ? mine : his) is var a && double.IsNaN(a) ? Text("") : Text(a.ToString("0", Inv), !ours && his > mine ? Olr.GoodText : ours ? Txt : White, !ours, 15), true);
        }
        Both("Value", (q, ours) => Text(Worth(q), ours ? Txt : Dear(q, f) ? Olr.BadText : White, !ours)); Both("Wage", (q, ours) => Text(Pay(q, f, true), ours ? Txt : White, !ours)); return l;
    }
}
