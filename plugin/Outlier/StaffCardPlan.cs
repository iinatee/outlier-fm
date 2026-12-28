using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What FM says of one of the staff, for their pop-up. Empty: FM doesn't say, and nothing stands there
internal sealed class StaffFacts
{
    public Named P = new(), Club = new(), Nation = new(); public string Code = "", Job = "", Age = "", Born = "", Caps = "", Wage = "", Until = "", Reputation = "", Badge = "", Personality = "", Media = "", Formation = "", Style = "";
    // the attributes of the job's own kind (Kind: "Coaching", "Scouting" or "Medical"), and those every one of the staff has
    public string Kind = "Coaching"; public List<ManagerPlan.Attr> Own = new(), Mental = new(), Knowledge = new(), Jobs = new(); public List<string> Tends = new();
    public int Count; public List<(string Area, int N)> Areas = new();
    // On another page than Responsibilities (StaffOffers): what stands in the place of those, under a heading of its own; null: the responsibilities
    public string Aside; public List<(string What, string Said)> Lines = new();
    // FM lists the attributes of a director too, all of them 0 (they go from 1 to 20): they have none
    internal static bool None(ManagerPlan.Attr a) => !(a.Value > 0) && a.Text is "" or "0" or "-";
    public bool Plain => Own.Concat(Mental).Concat(Knowledge).All(None);
    public bool Any => Own.Count + Mental.Count + Knowledge.Count + Jobs.Count > 0;
}

// The pop-up of one of the staff, in the style of a player's (drawing screens/staff-responsibilities/popup-v1). No Unity or FM types here (StaffCardTests.cs)
internal static class StaffCardPlan
{
    internal const float Pad = 14, Gap = 12, OwnW = 242, MindW = 224, KnowW = 252, InfoW = 152, SideW = 250, BannerH = 118, RowH = 26, HeadH = 36, In = 14;
    internal const float Left = OwnW + MindW + KnowW + InfoW + In, W = Pad * 2 + Left + Gap + SideW;
    private const uint Ground = Olr.Bar, Panel = Olr.Lifted, Dark = Olr.Bar, Lit = Olr.Action;

    // FM's words for a reputation, by its figure up to 10,000 (its ManagersPersonaReputationDataCollection: the most each word goes to). The number of the text
    internal static int Standing(double n) { if (!(n > 0)) return -1; int[] most = { 0, 3249, 4499, 5999, 7999, 8999, 10000 }; for (int i = 1; i < most.Length; i++) if (n <= most[i]) return 27109 + i; return -1; }

    // Someone without attributes (owner 26 Dec, on 0.40: "Directors have no attributes - account for that"): who they are, what is said of them and what they do.
    // No qualification and style of play either: FM has a coach's for them, and they don't coach
    internal const float PlainW = 640;
    private static Bx Plain(StaffFacts f)
    {
        var info = new[] { ("Reputation", f.Reputation), ("Personality", f.Personality), ("Media handling", f.Media) }.Where(i => i.Item2 != "").ToList(); var areas = Sorted(f);
        float infoH = info.Count == 0 ? 0 : HeadH + 58, side = HeadH + Math.Max(1, Math.Min(Under(f, areas), 9)) * 24 + 12, high = Math.Max(BannerH + (infoH > 0 ? Gap + infoH : 0), side), bannerH = infoH > 0 ? BannerH : high;
        var c = new Bx { Key = "card", W = Pad * 2 + PlainW + Gap + SideW, H = high + 2 * Pad, Fill = Ground, Edge = Olr.EdgeStrong, Round = Olr.Panel }; Banner(c, f, PlainW, bannerH);
        if (info.Count > 0)
        {
            var t = Box(c, Pad, Pad + BannerH + Gap, PlainW, high - BannerH - Gap); Heading(t, In, PlainW - 2 * In - 2, "Info"); float w = (PlainW - 2 * In - 2) / 3, x = In;
            foreach (var (what, said) in info) { Sheet.T(t, x, HeadH + 2, w - 12, what, 12, Sheet.Soft); Sheet.T(t, x, HeadH + 20, w - 12, Fit(said, w - 12, 15), 15); x += w; }
        }
        Duties(c, f, areas, Pad + PlainW + Gap, Pad, high); return c;
    }
    private static int Under(StaffFacts f, List<(string Area, int N)> areas) => f.Aside == null ? areas.Count : f.Lines.Count;
    private static List<(string Area, int N)> Sorted(StaffFacts f) => f.Areas.Where(a => a.N > 0).OrderByDescending(a => a.N).ToList();

    internal static Bx Card(StaffFacts f)
    {
        if (f.Plain) return Plain(f);
        var info = new[] { ("Reputation", f.Reputation), ("Qualification", f.Badge), ("Personality", f.Personality), ("Media handling", f.Media) }.Where(i => i.Item2 != "").ToList();
        var jobs = ManagerPlan.Best(f.Jobs, 6); var areas = Sorted(f); int most = Math.Max(f.Own.Count, Math.Max(f.Mental.Count, f.Knowledge.Count));
        float rows = HeadH + Math.Max(most * RowH, info.Count * 45) + 12, jobsH = jobs.Count == 0 ? 0 : HeadH + jobs.Count * RowH + 10, dutiesH = HeadH + Math.Max(1, Math.Min(Under(f, areas), 4)) * 24 + 12;
        // both sides end on one line
        float side = jobsH + (jobsH > 0 ? Gap : 0) + dutiesH, high = Math.Max(BannerH + Gap + rows, side); rows = high - BannerH - Gap;
        var c = new Bx { Key = "card", W = W, H = high + 2 * Pad, Fill = Ground, Edge = Olr.EdgeStrong, Round = Olr.Panel };
        Banner(c, f, Left, BannerH);
        var t = Box(c, Pad, Pad + BannerH + Gap, Left, rows); float x = In;
        float mx = x + OwnW, kx = mx + MindW, ix = kx + KnowW;
        Attributes(t, x, OwnW, f.Own, f.Kind); Attributes(t, mx, MindW, f.Mental, "Mental"); Attributes(t, kx, KnowW, f.Knowledge, "Knowledge");
        // under the shorter columns, only where there is room for it
        Under(t, mx, MindW, f.Mental.Count, rows, "Tendencies", f.Tends.Take(4).Select(s => ("", s)).ToList());
        Under(t, kx, KnowW, f.Knowledge.Count, rows, "Style of play", new[] { ("Formation", f.Formation), ("Style", f.Style) }.Where(i => i.Item2 != "").ToList());
        foreach (float at in new[] { mx, kx, ix }) t.Add(new Bx { X = at - 9, Y = 12, W = 1, H = rows - 26, Fill = Olr.Edge });
        float iw = InfoW - 8; Heading(t, ix, iw, "Info"); float y = HeadH;
        foreach (var (what, said) in info) { Sheet.T(t, ix, y, iw, what, 12, Sheet.Soft); Sheet.T(t, ix, y + 17, iw, Fit(said, iw, 14), 14); y += 45; }

        float sx = Pad + Left + Gap, sy = Pad;
        if (jobs.Count > 0)
        {
            var b = Box(c, sx, sy, SideW, jobsH); Title(b, "Preferred jobs"); y = HeadH;
            foreach (var j in jobs)
            {
                float part = ManagerPlan.Ring(j.Value); b.Add(new Bx { X = In, Y = y + 5, W = 16, H = 16, Draw = p => Wheel(p, 8, part), Sig = "ring " + part }); bool his = Now(jobs, f.Job) is >= 0 and var at && jobs[at] == j && f.Job.Contains(j.Name, StringComparison.OrdinalIgnoreCase);
                Sheet.T(b, In + 26, y + 3, SideW - 2 * In - 22, Fit(j.Name, SideW - 2 * In - 26, 13.5f, his), 13.5f, Sheet.Txt, his); y += RowH;
            }
            sy += jobsH + Gap;
        }
        Duties(c, f, areas, sx, sy, Pad + high - sy); return c;
    }

    private static void Duties(Bx c, StaffFacts f, List<(string Area, int N)> areas, float x, float top, float high)
    {
        var d = Box(c, x, top, SideW, high);
        if (f.Aside != null)
        {
            Title(d, f.Aside); float at = HeadH;
            foreach (var (what, said) in f.Lines) { float left = Sheet.Wide(what, 14) + 8, room = SideW - 2 - 2 * In - left; Sheet.T(d, In, at, left, what, 14, Sheet.Soft); Sheet.T(d, In + left, at, room, Fit(said, room, 14), 14, Sheet.Txt, false, 1); at += 24; }
            return;
        }
        Title(d, "Responsibilities"); Sheet.T(d, SideW - 2 - In - 60, 7, 60, Sheet.N(f.Count), 16, Sheet.Txt, true, 1); float y = HeadH;
        if (areas.Count == 0) Sheet.T(d, In, y, SideW - 2 * In, "None", 14, Sheet.Soft);
        int fit = Math.Max(1, (int)((high - HeadH - 8) / 24)), show = areas.Count > fit ? fit - 1 : areas.Count;
        foreach (var (area, n) in areas.Take(show).Append(("Other areas", areas.Skip(show).Sum(a => a.N))).Where(a => a.Item2 > 0)) { Sheet.T(d, In, y, 180, area, 14, Sheet.Soft); Sheet.T(d, SideW - 2 - In - 40, y, 40, Sheet.N(n), 14, Sheet.Txt, false, 1); y += 24; }
    }

    // Which of the jobs they have now, by its name: the longest that is part of what FM calls it ("Under 19s Assistant Manager"), else the one that suits them best
    internal static int Now(List<ManagerPlan.Attr> jobs, string job)
    {
        int best = -1; for (int i = 0; i < jobs.Count; i++) if (jobs[i].Name != "" && job.Contains(jobs[i].Name, StringComparison.OrdinalIgnoreCase) && (best < 0 || jobs[i].Name.Length > jobs[best].Name.Length)) best = i;
        if (best < 0) for (int i = 0; i < jobs.Count; i++) if (jobs[i].Value > 0 && (best < 0 || jobs[i].Value > jobs[best].Value)) best = i; return best;
    }

    private static Bx Box(Bx c, float x, float y, float w, float h) => c.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Panel, Edge = Olr.Edge, Round = Olr.Panel });
    private static void Title(Bx b, string s) => b.Add(new Bx { X = In, Y = 7, W = 180, H = 23, Text = s.ToUpperInvariant(), Size = 16, Ink = Sheet.Head, Bold = true, Narrow = true });
    private static void Heading(Bx b, float x, float w, string s, float y = 0) { b.Add(new Bx { X = x, Y = y + 9, W = w, H = 19, Text = s.ToUpperInvariant(), Size = 13.5f, Ink = Sheet.Head, Narrow = true }); b.Add(new Bx { X = x, Y = y + 31, W = w, H = 1, Fill = Olr.Edge }); }

    private static void Banner(Bx c, StaffFacts f, float wide, float tall)
    {
        var b = Box(c, Pad, Pad, wide, tall); uint us = Sheet.UsMark; float w = wide - 2, h = tall - 2;
        b.Add(new Bx { X = 1, Y = 1, W = w - 2, H = h - 2, Draw = p => { for (int i = 0; i < 40; i++) p.Rect(i * (w - 2) / 40, 0, (w - 2) / 40, h - 2, us, 0.2f * (1 - i / 40f)); }, Sig = "wash " + us });
        b.Add(new Bx { X = 12, Y = 8, W = 100, H = 100, Face = f.P });
        // who, then the club, then the contract: a line between, and none for what FM doesn't say
        // ("N/A": they have no contract)
        static bool Figure(string s) => s.Any(char.IsDigit);
        string[] terms = { Figure(f.Wage) ? f.Wage : "", Figure(f.Until) ? "Until " + f.Until : "" }; bool paid = terms.Any(s => s != ""); float right = w - 16;
        if (paid) { float tw = Math.Max(110, terms.Max(s => Sheet.Wide(s, 14)) + 4); int n = 0; foreach (var s in terms.Where(s => s != "")) Sheet.T(b, right - tw, (terms.Count(q => q != "") > 1 ? 34 : 46) + 25 * n++, tw, s, 14); right -= tw + 18; b.Add(new Bx { X = right, Y = 24, W = 1, H = h - 48, Fill = Olr.EdgeStrong }); right -= 18; }
        if (f.Club.Is) { float cw = Math.Min(190, Sheet.Wide(f.Club.Name, 14) + 32); b.Add(new Bx { X = right - cw, Y = 46, W = 22, H = 22, Badge = f.Club }); Sheet.T(b, right - cw + 30, 47, cw - 30, Fit(f.Club.Name, cw - 30, 14), 14); right -= cw + 18; b.Add(new Bx { X = right, Y = 24, W = 1, H = h - 48, Fill = Olr.EdgeStrong }); right -= 14; }
        float x = 128, room = right - x; Sheet.T(b, x, 20, room, Fit(f.P.Name, room, 20, true), 20, Sheet.White, true); Sheet.T(b, x, 49, room, Fit(f.Job, room, 14.5f), 14.5f);
        string born = string.Join("  ", new[] { f.Age == "" ? "" : f.Age + " years old", f.Born == "" ? "" : $"({f.Born})" }.Where(s => s != "")); float nx = x;
        if (f.Nation.Is) { b.Add(new Bx { X = nx, Y = 75, W = 18, H = 18, Badge = f.Nation }); float nw = Sheet.Wide(f.Nation.Name, 14) + 4; Sheet.T(b, nx + 25, 74, nw, f.Nation.Name, 14); nx += 25 + nw + 12; }
        Sheet.T(b, nx, 74, right - nx, Fit(born, right - nx, 14), 14, Olr.Second);
    }

    private static void Attributes(Bx t, float x, float col, List<ManagerPlan.Attr> all, string name)
    {
        float w = col - 18; Heading(t, x, w, name); if (all.Count == 0) Sheet.T(t, x, HeadH, w, "Not known", 14, Sheet.Soft); int i = 0;
        foreach (var a in all)
        {
            var r = t.Add(new Bx { X = x, Y = HeadH + i * RowH, W = w, H = RowH - 1, Fill = a.Key ? Lit : i % 2 == 0 ? Dark : null }); i++; if (a.Key) r.Add(new Bx { W = 2, H = RowH - 1, Fill = Sheet.Head });
            bool none = StaffFacts.None(a); string said = none ? "-" : a.Text != "" ? a.Text : double.IsNaN(a.Value) ? "-" : ((int)Math.Round(a.Value)).ToString(Sheet.Inv); float vw = Math.Max(26, Sheet.Wide(said, 15, true));
            Sheet.T(r, 9, 2, w - vw - 16, Fit(a.Name, w - vw - 16, 13.5f), 13.5f); Sheet.T(r, w - vw - 7, 1, vw, said, 15, none || double.IsNaN(a.Value) ? Sheet.Soft : Scale.Attr((float)a.Value), true, 1);
        }
    }

    private static void Under(Bx t, float x, float col, int above, float high, string name, List<(string What, string Said)> rows)
    {
        float y = HeadH + above * RowH + 4, w = col - 18; int fit = (int)((high - y - HeadH - 6) / 24); if (rows.Count == 0 || fit < 1) return; Heading(t, x, w, name, y); y += HeadH;
        foreach (var (what, said) in rows.Take(fit)) { float at = what == "" ? 0 : Sheet.Wide(what, 13) + 10; if (at > 0) Sheet.T(t, x, y + 1, at, what, 13, Sheet.Soft); Sheet.T(t, x + at, y, w - at, Fit(said, w - at, 13.5f), 13.5f, Sheet.Txt, false, (sbyte)(at > 0 ? 1 : -1)); y += 24; }
    }

    // The guess at a width is up to a tenth too wide: what fits in the game isn't cut for it
    private static string Fit(string s, float w, float size, bool bold = false) => StaffDutiesPlan.Cut(s, w * 1.08f, size, bold);

    // How well a job suits them: FM's figure for it as a part of a full wheel
    private static void Wheel(IPen p, float r, float part)
    {
        p.Disc(r, r, r, Olr.EdgeStrong, 1); if (part <= 0) return; if (part > 0.995f) { p.Disc(r, r, r, Sheet.Win, 1); return; }
        int n = Math.Max(2, (int)Math.Ceiling(part * 32)); var xy = new float[(n + 2) * 2]; xy[0] = xy[1] = r;
        for (int i = 0; i <= n; i++) { double a = 2 * Math.PI * part * i / n; xy[2 + i * 2] = r + r * (float)Math.Sin(a); xy[3 + i * 2] = r - r * (float)Math.Cos(a); } p.Area(xy, Sheet.Win, 1);
    }
}
