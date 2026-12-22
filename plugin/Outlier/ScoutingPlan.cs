using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Transfers > Scouting: do the scouts find who you need, position by position; the focuses, the reports that came in, who is free,
// and how long the money lasts. A report opens on Targets, beside your own players. Boxes only.
internal static class ScoutingPlan
{
    private const float CoverH = 170, LeftW = 400, RightW = 486;

    internal static Bx Build(Recruiting f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        Money(page, f, w, "FM\u2019s Scout Reports");
        float y = Top + StripH + Space;
        Cover(page, f, Left, y, w - Left * 2, CoverH);
        y += CoverH + Space;
        float body = h - y - Top, mid = w - Left * 2 - LeftW - RightW - Space * 2;
        Focuses(page, f, Left, y, LeftW, body);
        Reports(page, f, Left + LeftW + Space, y, mid, body);
        Scouts(page, f, Left + LeftW + mid + Space * 2, y, RightW, body);
        return page;
    }

    private static List<Prospect> Of(Need n) => n.Targets.Where(t => t.Grade != "").OrderByDescending(t => t.GradeAt()).ToList();

    // ---- by position -------------------------------------------------------------------------------------------------------------------

    private static void Cover(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "cover", x, y, w, h, "Are the Scouts Finding Who You Need?", "reports by position, most urgent first");
        if (f.Needs.Count == 0) { T(t, Pad, 80, w - Pad * 2, f.OwnIn ? "No positions to go by yet" : Wait(f, "Reading your squad\u2026"), 13.5f, Mute, false, 0); return; }
        int n = f.Needs.Count; const float gap = 10;
        float iw = w - 2 - 12 * 2, bw = (float)Math.Floor((iw - gap * (n - 1)) / n), at = 12, bh = h - 2 - 50 - 12;
        foreach (var q in f.Needs)
        {
            var r = Of(q); bool bad = r.Count == 0 && q.State >= 2 && f.FoundIn;
            var b = t.Add(new Bx { X = at, Y = 50, W = bw, H = bh, Fill = bad ? 0x2A1B22u : 0x1F2935u, Edge = bad ? 0xB5474Eu : 0x313E4Du, Round = 6, Do = "need:" + q.At.Key, Lit = true });
            Pos(b, 10, 20, q.At);
            if (!double.IsNaN(q.Stars)) Stars(b, bw - 2 - 10 - 72, 20, new DealRule.Stars(q.Stars * 2, q.Stars * 2));
            int room = Math.Max(1, (int)((bw - 22) / 31)), show = r.Count <= room ? r.Count : room - 1;
            for (int i = 0; i < show; i++) Grade(b, 10 + i * 31, 53, r[i].Grade);
            if (r.Count > show) T(b, 10 + show * 31, 44, 34, $"+{r.Count - show}", 13, Soft);
            if (r.Count == 0) T(b, 10, 43.5f, bw - 22, f.FoundIn ? "No reports" : f.Done ? "Not known" : "Reading\u2026", 13, Mute);
            string s = bad ? "Needed, and nobody found" : q.State == 3 ? "Needed most" : q.State == 2 ? "Needed" : q.State == 1 ? "Could be stronger" : "Well covered";
            if (Wide(s, 13) > bw - 22) s = bad ? "Nobody found" : s;
            T(b, 10, bh - 28, bw - 22, s, 13, bad ? Loss : q.State >= 2 ? 0xF0C674u : Soft);
            at += bw + gap;
        }
    }

    // ---- focuses -------------------------------------------------------------------------------------------------------------------------

    private static void Focuses(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "focus", x, y, w, h, "Focuses", null, f.HuntsIn ? f.Hunts.Count : -1);
        Fm(t, w - 2 - 12 - 150, 9, 150, Do.Focus, f.TeamRef, "Create a Focus", true, 32);
        const float top = 52, rh = 62; float iw = w - 2 - Pad * 2;
        // a word on the positions nobody looks for
        var bare = f.Needs.Where(n => n.State >= 2 && Of(n).Count == 0).Take(2).ToList();
        if (bare.Count == 0) bare = f.Needs.Where(n => n.State >= 2).Take(2).ToList();
        bool any = f.HuntsIn && f.Hunts.All(q => q.Mask == 0) && bare.Count > 0;
        float tip = any ? 92 : 0, room = h - 2 - top - 10 - (any ? tip + 10 : 0);
        if (f.Hunts.Count == 0) T(t, Pad, top + 18, iw, f.HuntsIn ? "No focus is set. The scouts bring you nobody new." : Wait(f, "Reading the focuses\u2026"), 13.5f, f.HuntsIn ? Amber : Mute);
        var into = t; float at = top, ax = Pad;
        if (f.Hunts.Count * rh > room) { into = t.Add(new Bx { X = Pad, Y = top, W = iw + 8, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var q in f.Hunts)
        {
            var r = into.Add(new Bx { X = ax, Y = at, W = iw, H = rh });
            T(r, 0, 9, iw - 70, q.Name, 14, White, true);
            T(r, 0, 32, iw - 70, string.Join(" \u00b7 ", new[] { q.Where, q.Who, q.State }.Where(s => s != "")), 13, q.Struggling ? 0xF0C674u : Soft);
            if (q.Found >= 0) { T(r, iw - 60, 7, 60, q.Found.ToString(Inv), 18, q.Found > 0 ? White : Mute, true, 1); T(r, iw - 60, 33, 60, "found", 12.5f, Soft, false, 1); }
            if (q.Near > 0) { r.TipTitle = q.Name; r.Tip = new() { ("Found", q.Found.ToString(Inv)), ("Nearly fit", q.Near.ToString(Inv)) }; }
            r.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin });
            at += rh;
        }
        if (!any) return;
        var b = t.Add(new Bx { X = Pad, Y = Math.Min(h - 2 - 10 - tip, (ReferenceEquals(into, t) ? at : top + room) + (f.Hunts.Count == 0 ? 56 : 14)), W = iw, H = tip, Fill = 0x1F2935, Edge = 0x313E4D, Round = 6 });
        T(b, 14, 10, iw - 30, "No focus is set for a position", 14, Txt, true);
        string who = bare.Count == 2 ? $"{RecruitRule.Aone(bare[0].At.One)} and {RecruitRule.Aone(bare[1].At.One)}" : RecruitRule.Aone(bare[0].At.One);
        b.Add(new Bx { X = 14, Y = 33, W = iw - 30, H = 54, Text = $"You need {who}. A focus on {(bare.Count == 2 ? "each position" : "that position")} sends the scouts after one.", Size = 13, Ink = Soft, Wrap = true });
    }

    // ---- the reports ----------------------------------------------------------------------------------------------------------------------

    private static readonly (string Name, sbyte Align)[] Heads = { ("Grade", 0), ("For", -1), ("Player", -1), ("Age", 1), ("Club", -1), ("Ability", -1), ("Value", 1), ("Wage", 1), ("Report", 1) };

    private static void Reports(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var all = f.Needs.SelectMany((n, i) => n.Targets.Where(p => p.Grade != "").Select(p => (N: n, P: p, I: i))).OrderBy(q => q.I).ThenBy(q => q.P.Days < 0 ? int.MaxValue : q.P.Days).ThenByDescending(q => q.P.GradeAt()).ToList();
        var t = Panel(page, "reports", x, y, w, h, "Reports", all.Count > 0 ? "click one to judge it beside your own players" : null, f.FoundIn ? all.Count : -1);
        Fm(t, w - 2 - 12 - 180, 9, 180, Do.Range, f.TeamRef, "Edit Scouting Range", false, 32);
        const float px = 12, top = 78, rh = 38; float iw = w - 2 - px * 2;
        var c = Columns(iw - 8, 10, 44, 58, 216, 32, -1, 88, 142, 60, 96);
        for (int i = 0; i < c.Length; i++) Label(t, px + c[i].X, 55, c[i].W, Heads[i].Name, Heads[i].Align);
        t.Add(new Bx { X = px, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });
        if (all.Count == 0)
        {
            T(t, px, top + (h - top) / 2 - 40, iw, f.FoundIn ? "No reports yet" : Wait(f, "Reading the reports\u2026"), 15, f.FoundIn ? White : Mute, true, 0);
            if (f.FoundIn) T(t, px, top + (h - top) / 2 - 14, iw, "Set a focus, or send a scout to a player, and the reports land here.", 13.5f, Soft, false, 0);
            return;
        }
        float room = h - 2 - top - 8, at = top, ax = px; var into = t;
        if (all.Count * rh > room) { into = t.Add(new Bx { X = px, Y = top, W = iw + 8, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var (n, p, _) in all)
        {
            var r = into.Add(new Bx { X = ax, Y = at, W = iw, H = rh, Do = "judge:" + p.Id, Lit = true });
            const float m = (rh - 1) / 2;
            Grade(r, c[0].X + (c[0].W - 27) / 2, m, p.Grade);
            Pos(r, c[1].X, m, n.At);
            Who(r, c[2].X, m, c[2].W, p.P, 24, 13.5f, true);
            T(r, c[3].X, m - 9.5f, c[3].W, double.IsNaN(p.Age) ? "-" : N(p.Age), 13, Txt, false, 1);
            ClubAt(r, c[4].X, m, c[4].W, p.Club);
            Stars(r, c[5].X, m, p.Now, p.Could, "-", c[5].W);
            bool can = !double.IsNaN(p.Value) && !double.IsNaN(f.Purse.Transfer) && (double.IsNaN(p.Lo) ? p.Hi : p.Lo) <= f.Purse.Transfer;
            T(r, c[6].X, m - 9.5f, c[6].W, Or(p.ValueText), 12.5f, can ? Ink(DealRule.Tone.Good) : Txt, false, 1);
            T(r, c[7].X, m - 9.5f, c[7].W, double.IsNaN(p.Wage) ? "-" : OfferFigures.Short(p.Wage, f.Purse.Sign), 13, Txt, false, 1);
            T(r, c[8].X, m - 9.5f, c[8].W, Or(RecruitRule.Ago(p.Days)), 13, p.Days is >= 0 and <= 1 ? Txt : Soft, false, 1);
            r.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin });
            at += rh;
        }
    }

    // ---- who scouts, and the money for it ---------------------------------------------------------------------------------------------------

    private static void Scouts(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        int free = f.Scouts.Count(s => s.Tasks == 0);
        var t = Panel(page, "scouts", x, y, w, h, "Your Scouts", !f.ScoutsIn || f.Scouts.Count == 0 ? null : free == 0 ? "nobody is free" : free == 1 ? "1 is free" : $"{free} are free", f.ScoutsIn ? f.Scouts.Count : -1);
        float iw = w - 2 - Pad * 2;
        var p = f.Purse;
        bool money = !double.IsNaN(p.Scouting);
        float mh = money ? 158 : 0, top = 78, rh = 32, room = h - 2 - top - mh - 12;
        var c = Columns(iw, 8, 196, 34, 34, -1);
        string[] heads = { "Name", "Abi", "Pot", "Working on" };
        for (int i = 0; i < 4; i++) Label(t, Pad + c[i].X, 55, c[i].W, heads[i], (sbyte)(i is 1 or 2 ? 1 : -1));
        t.Add(new Bx { X = Pad, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });
        if (f.Scouts.Count == 0) T(t, Pad, top + 14, iw, f.ScoutsIn ? "You have no scouts" : Wait(f, "Reading your scouts\u2026"), 13.5f, f.ScoutsIn ? Amber : Mute);
        float at = top, ax = Pad; var into = t;
        if (f.Scouts.Count * rh > room) { into = t.Add(new Bx { X = Pad, Y = top, W = iw + 8, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var s in f.Scouts)
        {
            var r = into.Add(new Bx { X = ax, Y = at, W = iw, H = rh });
            const float m = 15.5f;
            if (s.P.Is) { r.Add(new Bx { X = 0, Y = m - 11, W = 22, H = 22, Face = s.P }); string nm = Fit(s.P.Name, c[0].W - 30, 13.5f); T(r, 30, m - 9.5f, c[0].W - 30, nm, 13.5f, Txt, false, -1, As(s.P, nm)); }
            if (!double.IsNaN(s.Ability)) T(r, c[1].X, m - 9.5f, c[1].W, N(s.Ability), 13.5f, Scale.Band((int)(s.Ability * 5)), true, 1);
            if (!double.IsNaN(s.Potential)) T(r, c[2].X, m - 9.5f, c[2].W, N(s.Potential), 13.5f, Scale.Band((int)(s.Potential * 5)), true, 1);
            T(r, c[3].X + 6, m - 9.5f, c[3].W - 6, s.Tasks == 0 ? "Free" : s.On != "" ? s.On : s.Tasks > 0 ? s.Tasks == 1 ? "1 assignment" : $"{s.Tasks} assignments" : "-", 13, s.Tasks == 0 ? Amber : Soft);
            r.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin });
            at += rh;
        }
        if (!money) return;
        var b = t.Add(new Bx { X = Pad, Y = h - 2 - 12 - mh, W = iw, H = mh, Fill = 0x1F2935, Edge = 0x313E4D, Round = 6 });
        float bw = iw - 2 - 28;
        Head3(b, 14, 9, bw, "The scouting budget");
        double all = p.Scouting + (double.IsNaN(p.ScoutedThisSeason) ? 0 : p.ScoutedThisSeason);
        bool share = !double.IsNaN(p.ScoutedThisSeason) && all > 0;
        Meter(b, 14, 42, bw, all > 0 ? p.Scouting / all : 0, Accented);
        T(b, 14, 52, bw, RecruitRule.Money(p.Scouting, p.Sign) + " left" + (share ? $" of {RecruitRule.Money(all, p.Sign)} this season" : ""), 13, Soft);
        if (p.Range != "") Pair(b, 14, 74, bw, "Range", p.Range, Txt, 26);
        var (rate, months, until) = RecruitRule.Lasts(p, f.Today);
        if (!double.IsNaN(rate)) { Pair(b, 14, 100, bw, "Spent a month so far", RecruitRule.Money(rate, p.Sign), Txt, 26); Pair(b, 14, 126, bw, "At that rate it lasts", until, months < 6 ? Amber : Txt, 26); }
    }
}
