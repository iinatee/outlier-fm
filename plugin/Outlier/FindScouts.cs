using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, the Scouts tab: who looks where and what came of it, the new reports to decide on, who is being watched, and the money
// for it (FindPlan.cs)
internal static partial class FindPlan
{
    private const float CardR = 262, FootLine = 40;

    private static void ScoutsTab(Bx page, Recruiting f, RecruitView v, float w, float y, float h)
    {
        var news = NewsOf(f, v.Find); float lw = Roomy(w) ? 430 : 412, cw = Roomy(w) ? 470 : 440, x = Left + lw + Space, mw = w - Left * 2 - lw - cw - Space * 2;
        Looking(page, f, v, Left, y, lw, h); Reports(page, f, v, news, x, y, mw, h); Watched(page, f, v, x + mw + Space, y, cw, h);
    }
    // Best first, each judged for the position it belongs to
    private static List<FindRule.Case> NewsOf(Recruiting f, FindView v) { var of = f.Kinds.ToDictionary(n => n, n => new FindRule.Seek(f, n, v)); return FindRule.News(f, v).Select(q => of[q.N].Of(q.P)).OrderByDescending(c => c.Total).ThenBy(c => c.P.P.Name, StringComparer.Ordinal).ToList(); }

    private static void Looking(Bx page, Recruiting f, RecruitView v, float x, float y, float w, float h)
    {
        var t = Panel(page, "looking", x, y, w, h, "Who Is Looking Where"); float iw = w - 2; const float px = 16, rh = 64; Words(t, iw - 14, 9, "All Focuses", "act:" + Do.Focus);
        // where one is needed most, nobody better found yet first
        int free = FindRule.Free(f); bool known = f.ScoutsIn && f.Scouts.Count > 0; var gaps = f.Kinds.Where(n => n.State >= 1).Select(n => (N: n, K: FindRule.Better(f, n, v.Find))).OrderByDescending(q => q.N.State).ThenBy(q => q.K).Take(3).ToList(); if (gaps.Count == 0) gaps = f.Kinds.Take(2).Select(n => (n, FindRule.Better(f, n, v.Find))).ToList();
        float foot = known && gaps.Count > 0 ? 46 + gaps.Count * FootLine + 8 : 0, room = h - 2 - HeadH - foot; var hunts = f.Hunts.OrderBy(q => q.Done).ToList();
        if (hunts.Count == 0) T(t, px, HeadH + 26, iw - 2 * px, f.HuntsIn ? "Your scouts have nowhere set to look." : Wait(f, "Reading where your scouts look\u2026"), 14, Soft, false, 0);
        else
        {
            var seen = new Dictionary<Hunt, (int All, int Better)>(); foreach (var n in f.Kinds) { var s = new FindRule.Seek(f, n, v.Find); foreach (var p in n.Targets.Where(p => p.Hunts.Count > 0)) { var c = s.Of(p); foreach (var q in p.Hunts) { var (a, b) = seen.GetValueOrDefault(q); seen[q] = (a + 1, b + (c.Better && (c.Out & v.Find.Cuts) == 0 ? 1 : 0)); } } }
            bool roll = hunts.Count * rh > room - 4; var l = t.Add(new Bx { X = 0, Y = HeadH, W = iw, H = room, Scrolls = roll, Sig = "find focuses" }); float at = 0;
            foreach (var q in hunts)
            {
                var r = l.Add(new Bx { X = 0, Y = at, W = iw - (roll ? 8 : 0), H = rh }); float right = r.W - px; var on = f.Scouts.Where(s => s.On.Contains(q.Name)).Take(4).ToList();
                for (int i = 0; i < on.Count; i++) r.Add(new Bx { X = right - 26 - (on.Count - 1 - i) * 20, Y = 8, W = 26, H = 26, Face = on[i].P, TipTitle = on[i].P.Name, Tip = new() { ("Scout", "") } }); if (on.Count > 0) right -= 26 + (on.Count - 1) * 20 + 10; else if (q.Who != "") { float ww = Math.Min(150, Wide(q.Who, 13) + 4); T(r, right - ww, 12, ww, q.Who, 13, Soft, false, 1); right -= ww + 10; }
                T(r, px, 10, right - px, Brief2(q.Name, right - px, 15), 15, q.Done ? Soft : White, true); seen.TryGetValue(q, out var n); int found = Math.Max(q.Found, n.All); bool linked = n.All > 0;
                string what = q.Done ? "Finished" : found < 0 ? q.State : found == 0 ? "Nobody found yet" : linked ? $"{found} found, {(n.Better == 0 ? "none" : n.Better.ToString(Inv))} better than yours" : $"{found} found"; float fw = Wide(what, 13.5f) + 4; T(r, r.W - px - fw, 35, fw, what, 13.5f, q.Done ? Mute : n.Better > 0 ? Olr.GoodText : found == 0 ? Olr.Gold : Soft, false, 1);
                string where = q.Mask > 0 && Posn.Of(q.Mask) is { } s ? s.Title : q.Mask == 0 ? "Any position" : q.Where; T(r, px, 35, r.W - 2 * px - fw - 10, Brief2(where, r.W - 2 * px - fw - 10, 13.5f), 13.5f, Soft); r.Add(new Bx { Y = rh - 1, W = r.W, H = 1, Fill = Olr.Lifted }); at += rh;
            }
        }
        if (foot == 0) return;
        t.Add(new Bx { X = 0, Y = h - 2 - foot, W = iw, H = foot, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { X = 0, Y = h - 2 - foot, W = iw, H = 1, Fill = Olr.Rule }); float fy = h - 2 - foot + 12;
        Head3(t, px - 2, fy, iw - 2 * px, free == 0 ? "All Your Scouts Are Busy" : free == 1 ? "1 Scout Is Free" : $"{free} Scouts Are Free"); fy += 28;
        foreach (var (n, k) in gaps) { float m = fy + FootLine / 2; Pos(t, px - 2, m, n.At, 58); T(t, px + 66, m - 10, iw - px - 66 - 150, k == 0 ? "Nobody better yet" : $"{k} better than yours", 14, k == 0 && n.State >= 2 ? Olr.Gold : Txt); if (f.TeamRef != null) Fm(t, iw - 14 - 126, m - 15, 126, Do.Focus, f.TeamRef, "Send a Scout", k == 0 && free > 0, 30); fy += FootLine; }
    }

    private static void Reports(Bx page, Recruiting f, RecruitView v, List<FindRule.Case> news, float x, float y, float w, float h)
    {
        var t = Panel(page, "news", x, y, w, h, null); float iw = w - 2, tw = Wide("New Reports", 22, true) + 6; T(t, Pad, 12, tw, "New Reports", 22, White, true); if (news.Count > 0) T(t, Pad + tw + 12, 19, 200, $"{news.Count} to decide on", 14, Soft); const float top = 54; float room = h - 2 - top - 8;
        if (news.Count == 0) { Nothing(t, f.FoundIn ? "No new reports" : Wait(f, "Reading the reports\u2026"), f.FoundIn ? "The next ones come when your scouts are done watching." : ""); return; }
        int a = w > 1040 ? 3 : 2, rows = (news.Count + a - 1) / a; const float gap = 12; float inner = iw - 2 * Pad, cw = (float)Math.Floor((inner - (a - 1) * gap) / a);
        t.Add(new Bx { X = Pad, Y = top, W = inner + 8, H = room, Scrolls = true, Sig = "find reports", Rows = rows, RowH = CardR + gap, Holds = TrainingPeople.Said(news.Select(c => string.Join("|", c.P.Id, c.Total, c.P.ValueText, c.P.Now.Key, string.Join(",", c.For), string.Join(",", c.Against), Dear(c.P, f)))), Row = i =>
        {
            var r = new Bx { Y = i * (CardR + gap), W = inner, H = CardR }; for (int k = 0; k < a && i * a + k < news.Count; k++) Card(r, f, v, news[i * a + k], k * (cw + gap), cw); return r;
        } });
    }
    private static void Card(Bx into, Recruiting f, RecruitView v, FindRule.Case c, float x, float w)
    {
        var p = c.P; var b = into.Add(new Bx { X = x, W = w, H = CardR, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 }); const float px = 14; float iw = w - 2, nx = px + 56 + 12, nw = iw - px - 50 - 10 - nx; string id = p.Id;
        b.Add(new Bx { X = px, Y = 12, W = 56, H = 56, Face = p.P }); Name(b, nx, 28, nw, p, 16, f); Pos(b, nx, 54, c.N.At, 52); if (!double.IsNaN(p.Age)) T(b, nx + 61, 44, nw - 61, $"{p.Age:0} years old", 13.5f, Soft); Ring(b, iw - px - 50, 15, 50, c.Total, 18);
        if (p.Now.Known) Stars(b, px, 90, p.Now, p.Could); else Unknown(b, px, 90, 130, -1, "Ability not known"); string worth = Worth(p); if (worth != "") { float z = 14; while (z > 12 && Wide(worth, z, true) > iw - 2 * px - 110) z -= 0.5f; T(b, px + 110, 80, iw - 2 * px - 110, worth, z, Dear(p, f) ? Olr.BadText : White, true, 1); }
        // three reasons: one of them against, where there is one
        int bad = Math.Min(c.Against.Count, c.For.Count == 0 ? 3 : c.For.Count == 1 ? 2 : 1), good = Math.Min(c.For.Count, 3 - bad); float ry = 110; const float foot = CardR - 2 - 12 - 30;
        foreach (var (sign, s) in c.For.Take(good).Select(q => ('+', q)).Concat(c.Against.Take(bad).Select(q => ('-', q)))) { float n = Needs(s, iw - 2 * px); if (ry + n > foot - 4) continue; ry += Reason(b, px, ry, iw - 2 * px, sign, s); } if (good + bad == 0) T(b, px, ry, iw - 2 * px, "Too little known to say", 14, Soft);
        float bw = (float)Math.Floor((iw - 2 * px - 16) / 3), b1 = bw - 24, b2 = bw + 14; Fm(b, px, foot, b1, Do.Shortlist, p.Tag, "Shortlist", true, 30, "settle:" + id); Fm(b, px + b1 + 8, foot, b2, p.Scouted ? Do.StopScout : Do.Scout, p.Tag, p.Scouted ? "Stop Watching" : "Keep Watching", false, 30, "settle:" + id); Button(b, px + b1 + b2 + 16, foot, iw - 2 * px - b1 - b2 - 16, "Not Interested", "no:" + id, h: 30);
    }

    private static void Watched(Bx page, Recruiting f, RecruitView v, float x, float y, float w, float h)
    {
        var l = FindRule.Watched(f); var t = Panel(page, "watched", x, y, w, h, "Being Watched"); float iw = w - 2; const float px = 16, rh = 66; var m = f.Purse; bool money = !double.IsNaN(m.Scouting); float foot = money ? 100 : m.Range != "" ? 42 : 0, room = h - 2 - HeadH - foot; if (l.Count > 0) T(t, iw - px - 60, 9, 60, l.Count.ToString(Inv), 14, Soft, false, 1);
        if (l.Count == 0) { string say = f.FoundIn ? "No scout is watching a player. Send a Scout on a player\u2019s page here starts one." : Wait(f, "Reading\u2026"); t.Add(new Bx { X = px, Y = HeadH + 22, W = iw - 2 * px, H = 44, Text = say, Size = 14, Ink = Soft, Wrap = true, Align = 0 }); }
        else t.Add(new Bx { X = px, Y = HeadH, W = iw - px - 4, H = room, Scrolls = true, Sig = "find watched", Rows = l.Count, RowH = rh, Holds = TrainingPeople.Said(l.Select(q => $"{q.P.Id}|{q.P.More.Known:0}|{q.P.Days}|{q.P.More.In}")), Row = i =>
        {
            var (n, p) = l[i]; float rw = iw - 2 * px; var r = new Bx { Y = i * rh, W = rw, H = rh }; r.Add(new Bx { X = 0, Y = 13, W = 40, H = 40, Face = p.P }); const float dw = 106; Name(r, 52, 22, rw - 52 - dw - 62, p, 14.5f, f); Pos(r, rw - dw - 56, 22, n.At, 52); double k = FindRule.KnownOf(p, Array.Empty<string>()); bool sure = !double.IsNaN(k) && (p.More.In || !double.IsNaN(p.More.Known));
            if (sure) { Known(r, 52, 42, 140, k); T(r, 202, 36, rw - 202 - dw, $"{k:0}% known", 13, Soft); } else T(r, 52, 36, rw - 52 - dw, p.Club.Name, 13, Soft); if (p.Days >= 0) { T(r, rw - dw, 12, dw, p.Days == 0 ? "Today" : p.Days == 1 ? "1 day" : $"{p.Days} days", 14, Txt, true, 1); T(r, rw - dw, 35, dw, p.Days == 0 ? "last report" : "since a report", 13, Soft, false, 1); } else { T(r, rw - dw, 12, dw, "First look", 14, Txt, true, 1); T(r, rw - dw, 35, dw, "no report yet", 13, Soft, false, 1); }
            r.Add(new Bx { Y = rh - 1, W = rw, H = 1, Fill = Olr.Lifted }); return r;
        } });
        if (foot == 0) return;
        t.Add(new Bx { X = 0, Y = h - 2 - foot, W = iw, H = foot, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { X = 0, Y = h - 2 - foot, W = iw, H = 1, Fill = Olr.Rule }); float fy = h - 2 - foot + 12;
        if (money)
        {
            string left = $"{Money(m.Scouting, m.Sign)} left"; T(t, px, fy, 200, "Scouting budget", 14, Txt); T(t, px + 200, fy, iw - 2 * px - 200, left, 14, White, true, 1); double all = m.Scouting + (double.IsNaN(m.ScoutedThisSeason) ? 0 : m.ScoutedThisSeason); Known(t, px, fy + 30, iw - 2 * px, all > 0 ? m.Scouting / all * 100 : 0); fy += 46;
            var (rate, _, until) = RecruitRule.Lasts(m, f.Today); if (!double.IsNaN(rate)) T(t, px, fy, iw - 2 * px - 190, until.IndexOf(", to ", StringComparison.Ordinal) is > 0 and var cut ? $"Lasts {until.Substring(cut + 2)} at this rate" : $"Lasts {until.Substring(0, 1).ToLowerInvariant()}{until.Substring(1)}", 13, Soft);
        }
        if (m.Range != "") Words(t, iw - px, fy, $"Scouting range: {m.Range}", "act:" + Do.Range);
    }
}
