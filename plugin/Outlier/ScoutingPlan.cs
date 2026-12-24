using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Recruitment > Scouting: do the scouts find who you need, position by position; the focuses, everyone they found, who is free,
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
            if (!double.IsNaN(q.Stars)) Stars(b, bw - 2 - 10 - 72, 20, DealRule.Stars.Halves(q.Stars * 2, q.Stars * 2));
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
            T(r, 0, 32, iw - 70, About(q, iw - 70), 13, q.Struggling ? 0xF0C674u : Soft);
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

    // Where, who, how far; a place the focus is named after is said once
    private static string About(Hunt q, float w)
    {
        string where = q.Name.Contains(q.Where, StringComparison.OrdinalIgnoreCase) ? "" : q.Where;
        string S(params string[] l) => string.Join(" \u00b7 ", l.Where(s => s != ""));
        string all = S(where, q.Who, q.State);
        return Wide(all, 13) <= w ? all : S(q.Who, q.State);
    }

    // ---- the reports ----------------------------------------------------------------------------------------------------------------------

    // Everyone the scouts or a focus found, where we need someone most first; those they have yet to report on last
    internal static List<(Need N, Prospect P)> All(Recruiting f) => f.Needs.SelectMany((n, i) => n.Targets.Where(p => p.Grade != "" || (p.By & (By.Scouts | By.Focus)) != 0).Select(p => (N: n, P: p, I: i)))
        .OrderBy(q => q.P.Grade == "").ThenBy(q => q.I).ThenBy(q => q.P.Days < 0 ? int.MaxValue : q.P.Days).ThenByDescending(q => q.P.GradeAt()).ThenBy(q => q.P.P.Name, StringComparer.Ordinal).Select(q => (q.N, q.P)).ToList();

    // Those the data or the shortlist brought and no scout has seen: who to send one to, where we need someone most first
    internal static List<(Need N, Prospect P)> Unseen(Recruiting f) => f.Needs.SelectMany((n, i) => n.Targets.Where(p => p.Grade == "" && !p.Scouted && (p.By & (By.Scouts | By.Focus)) == 0).Select(p => (N: n, P: p, I: i)))
        .OrderBy(q => q.N.State >= 1 ? 0 : 1).ThenByDescending(q => q.P.Score).ThenBy(q => q.I).ThenBy(q => q.P.P.Name, StringComparer.Ordinal).Select(q => (q.N, q.P)).ToList();

    private static void Reports(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var all = All(f); int n = all.Count(q => q.P.Grade != ""), without = all.Count - n;
        string sub = all.Count == 0 ? null : without == 0 ? "click one to judge it beside your own players" : without == 1 ? "and 1 player found without one yet" : $"and {without} players found without one yet";
        var t = Panel(page, "reports", x, y, w, h, "Reports", sub, f.FoundIn ? n : -1);
        Fm(t, w - 2 - 12 - 180, 9, 180, Do.Range, f.TeamRef, "Edit Scouting Range", false, 32);
        const float px = 12, top = 78, rh = 38; float iw = w - 2 - px * 2;
        // how long ago, where FM says it; the place among ours, where a club's name keeps its room beside it
        bool days = all.Any(q => q.P.Days >= 0) || all.Count == 0;
        float[] set = { 44, 58, 216, 32, -1, 88, 142, 60 };
        float free = iw - 8 - 10 * 7 - set.Where(v => v > 0).Sum() - (days ? 106 : 0);
        bool among = free - 158 >= 170;
        var c = Columns(iw - 8, 10, set.Take(6).Concat(among ? new[] { 148f } : Array.Empty<float>()).Concat(set.Skip(6)).Concat(days ? new[] { 96f } : Array.Empty<float>()).ToArray());
        int va = among ? 7 : 6, wa = va + 1, da = va + 2;
        void Name(int i, string s, sbyte align) => Label(t, px + c[i].X, 55, c[i].W, s, align);
        Name(0, "Grade", 0); Name(1, "For", -1); Name(2, "Player", -1); Name(3, "Age", 1); Name(4, "Club", -1); Name(5, "Ability", -1); Name(va, "Value", 1); Name(wa, "Wage", 1);
        if (among) Name(6, "Among your players", -1);
        if (days) Name(da, "Report", 1);
        t.Add(new Bx { X = px, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });
        var unseen = Unseen(f);
        if (all.Count == 0 && unseen.Count == 0)
        {
            T(t, px, top + (h - top) / 2 - 40, iw, f.FoundIn ? "No reports yet" : Wait(f, "Reading the reports\u2026"), 15, f.FoundIn ? White : Mute, true, 0);
            if (f.FoundIn) T(t, px, top + (h - top) / 2 - 14, iw, "Set a focus, or send a scout to a player, and the reports land here.", 13.5f, Soft, false, 0);
            return;
        }
        float room = (float)Math.Floor((h - 2 - top - 6) / rh) * rh, at = top, ax = px; var into = t;      // whole rows
        if (all.Count * rh > room) { into = t.Add(new Bx { X = px, Y = top, W = iw + 8, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var (need, p) in all) Row(need, p);
        void Row(Need need, Prospect p)
        {
            var r = into.Add(new Bx { X = ax, Y = at, W = iw, H = rh, Do = "judge:" + p.Id, Lit = true });
            const float m = (rh - 1) / 2;
            Grade(r, c[0].X + (c[0].W - 27) / 2, m, p.Grade);
            Pos(r, c[1].X, m, need.At);
            Who(r, c[2].X, m, c[2].W, p.P, 24, 13.5f, true, facts: Facts(p, f.Purse.Sign));
            T(r, c[3].X, m - 9.5f, c[3].W, double.IsNaN(p.Age) ? "-" : N(p.Age), 13, Txt, false, 1);
            ClubAt(r, c[4].X, m, c[4].W, p.Club);
            Stars(r, c[5].X, m, p.Now, p.Could, "-", c[5].W);
            if (among && RecruitRule.Among(need, p) is { } a) { Strip(r, c[6].X, m, 74, a); T(r, c[6].X + 80, m - 9.5f, c[6].W - 80, Place(a), 12.5f, Txt); }
            bool can = !double.IsNaN(p.Value) && !double.IsNaN(f.Purse.Transfer) && (double.IsNaN(p.Lo) ? p.Hi : p.Lo) <= f.Purse.Transfer;
            T(r, c[va].X, m - 9.5f, c[va].W, Or(p.ValueText), 12.5f, can ? Ink(DealRule.Tone.Good) : Txt, false, 1);
            T(r, c[wa].X, m - 9.5f, c[wa].W, double.IsNaN(p.Wage) ? "-" : OfferFigures.Short(p.Wage, f.Purse.Sign), 13, Txt, false, 1);
            if (days) T(r, c[da].X, m - 9.5f, c[da].W, p.Grade == "" && p.Scouted ? "On it now" : Or(RecruitRule.Ago(p.Days)), 13, p.Days is >= 0 and <= 1 ? Txt : Soft, false, 1);
            r.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin });
            at += rh;
        }
        // a short list: what brings more, and who is worth a look
        float left = room - all.Count * rh;
        if (all.Count == 0) { T(t, px, at + 12, iw, "No reports yet. Set a focus, or send a scout to a player, and they land here.", 13.5f, Soft); at += 40; left -= 40; }
        if (unseen.Count > 0 && left >= 46 + 2 * rh)
        {
            T(t, px, at + 18, iw, "Worth Sending a Scout To", 14, White, true);
            T(t, px + Wide("Worth Sending a Scout To", 14, true) + 12, at + 19, 400, "in your data or on your shortlist, not scouted yet", 13, Soft);
            t.Add(new Bx { X = px, Y = at + 45, W = iw, H = 1, Fill = 0x3A4757 });
            at += 46;
            foreach (var (need, p) in unseen.Take((int)((left - 46) / rh))) Row(need, p);
            return;
        }
        if (all.Count > 5 || left < 80) return;
        var bare = f.Needs.Where(q => q.State >= 1 && Of(q).Count == 0).Take(3).ToList();
        var b = t.Add(new Bx { X = px, Y = at + 14, W = iw, H = 54, Fill = 0x1F2935, Edge = 0x313E4D, Round = 6 });
        T(b, 16, 8, iw - 34, all.Count == 1 ? "Only one so far" : $"Only {RecruitRule.Count(all.Count).ToLowerInvariant()} so far", 14, Txt, true);
        T(b, 16, 28, iw - 34, bare.Count == 0 ? "A focus on a position, or a wider scouting range, brings more." : $"Nobody yet for {string.Join(", ", bare.Select(q => q.At.Title.ToLowerInvariant()))}. A focus on the position, or a wider range, brings more.", 13, Soft);
    }

    // ---- who scouts, and the money for it ---------------------------------------------------------------------------------------------------

    private static void Scouts(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        // those at work first, then the best of those who are free
        var men = f.Scouts.Select(s => (S: s, Does: RecruitRule.Work(f, s))).OrderByDescending(m => m.Does.State > 0).ThenByDescending(m => m.Does.State)
            .ThenByDescending(m => (double.IsNaN(m.S.Ability) ? 0 : m.S.Ability) + (double.IsNaN(m.S.Potential) ? 0 : m.S.Potential)).ThenBy(m => m.S.P.Name, StringComparer.Ordinal).ToList();
        int free = men.Count(m => m.Does.State == 0), busy = men.Count(m => m.Does.State > 0);
        string sub = !f.ScoutsIn || men.Count == 0 || free + busy == 0 ? null : free == 0 ? "nobody is free" : busy == 0 ? "all are free" : $"{busy} at work, {free} free";
        var t = Panel(page, "scouts", x, y, w, h, "Your Scouts", sub, f.ScoutsIn ? f.Scouts.Count : -1);
        float iw = w - 2 - Pad * 2;
        var p = f.Purse;
        bool money = !double.IsNaN(p.Scouting);
        float mh = money ? 158 : 0, top = 78, rh = 32, room = (float)Math.Floor((h - 2 - top - mh - (money ? 24 : 8)) / rh) * rh;      // whole rows
        var c = Columns(iw, 8, 184, 30, 30, -1);
        string[] heads = { "Name", "Abi", "Pot", "Working on" };
        for (int i = 0; i < 4; i++) Label(t, Pad + c[i].X, 55, c[i].W, heads[i], (sbyte)(i is 1 or 2 ? 1 : -1));
        t.Add(new Bx { X = Pad, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });
        if (f.Scouts.Count == 0) T(t, Pad, top + 14, iw, f.ScoutsIn ? "You have no scouts" : Wait(f, "Reading your scouts\u2026"), 13.5f, f.ScoutsIn ? Amber : Mute);
        float at = top, ax = Pad; var into = t;
        if (f.Scouts.Count * rh > room) { into = t.Add(new Bx { X = Pad, Y = top, W = iw + 8, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var (s, does) in men)
        {
            var r = into.Add(new Bx { X = ax, Y = at, W = iw, H = rh });
            const float m = 15.5f;
            if (s.P.Is) { r.Add(new Bx { X = 0, Y = m - 11, W = 22, H = 22, Face = s.P }); string nm = Fit(s.P.Name, c[0].W - 30, 13.5f); T(r, 30, m - 9.5f, c[0].W - 30, nm, 13.5f, Txt, false, -1, As(s.P, nm)); }
            if (!double.IsNaN(s.Ability)) T(r, c[1].X, m - 9.5f, c[1].W, N(s.Ability), 13.5f, Scale.Band((int)(s.Ability * 5)), true, 1);
            if (!double.IsNaN(s.Potential)) T(r, c[2].X, m - 9.5f, c[2].W, N(s.Potential), 13.5f, Scale.Band((int)(s.Potential * 5)), true, 1);
            T(r, c[3].X + 6, m - 9.5f, c[3].W - 6, does.Text, 13, does.State == 2 ? Txt : does.State == 1 ? Soft : Mute);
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
