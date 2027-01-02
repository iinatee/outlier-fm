using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What FM says of one of the staff, for their pop-up. Empty: FM doesn't say, and nothing stands there
internal sealed class StaffFacts
{
    public Named P = new(), Club = new(), Nation = new(); public string Code = "", Job = "", Age = "", Born = "", Caps = "", Wage = "", Until = "", Reputation = "", Badge = "", Personality = "", Media = "", Formation = "", Style = "";
    // every attribute of theirs, whatever their job (the owner 1 Jan 2027, on 0.54: "Staff pop ups should show all staff attributes"). Own: the coaching ones
    public List<ManagerPlan.Attr> Own = new(), Mental = new(), Knowledge = new(), Analysis = new(), Medical = new(), Jobs = new(); public List<string> Tends = new();
    // The owner 1 Jan 2027, on 0.55: "You should be able to change the staff role the attributes are highlighted for". Role: the one pressed in the list of jobs, "" for
    // the job they have; Needs: what counts for it, null while FM hasn't said (then what counts for their job stays lit); Kind: of which kind the jobs are listed, "" for that of their job
    public string Role = "", Kind = ""; public HashSet<string> Needs;
    internal bool Key(ManagerPlan.Attr a) => Role != "" && Needs != null ? Needs.Contains(a.Name) : a.Key;
    public int Count; public List<(string Area, int N)> Areas = new();
    // On another page than Responsibilities (StaffOffers): the career where the responsibilities would be
    public bool Whole; public List<StaffSpell> Career = new();
    // FM lists the attributes of a director too, all of them 0 (they go from 1 to 20): they have none
    internal static bool None(ManagerPlan.Attr a) => !(a.Value > 0) && a.Text is "" or "0" or "-";
    public bool Plain => Own.Concat(Mental).Concat(Knowledge).Concat(Analysis).Concat(Medical).All(None);
    public bool Any => Own.Count + Mental.Count + Knowledge.Count + Analysis.Count + Medical.Count + Jobs.Count > 0;
}

internal sealed class StaffSpell { public string Club = "", Job = "", Years = ""; }

// The pop-up of one of the staff, in the style of a player's (drawing screens/staff-responsibilities/popup-v1). No Unity or FM types here (StaffCardTests.cs)
internal static class StaffCardPlan
{
    internal const float Pad = 14, Gap = 12, OwnW = 242, MindW = 224, KnowW = 252, InfoW = 182, SideW = 250, BannerH = 118, RowH = 26, HeadH = 36, In = 14;
    internal const float Left = OwnW + MindW + KnowW + InfoW + In;
    private const uint Ground = Olr.Bar, Panel = Olr.Lifted, Dark = Olr.Bar, Lit = Olr.Picked;

    // FM's words for a reputation, by its figure up to 10,000 (its ManagersPersonaReputationDataCollection: the most each word goes to). The number of the text
    internal static int Standing(double n) { if (!(n > 0)) return -1; int[] most = { 0, 3249, 4499, 5999, 7999, 8999, 10000 }; for (int i = 1; i < most.Length; i++) if (n <= most[i]) return 27109 + i; return -1; }

    // Someone without attributes (owner 26 Dec, on 0.40: "Directors have no attributes - account for that"): who they are, what is said of them and what they do.
    // No qualification and style of play either: FM has a coach's for them, and they don't coach
    internal const float PlainW = 640;
    private static Bx Plain(StaffFacts f)
    {
        var info = new[] { ("Reputation", f.Reputation), ("Personality", f.Personality), ("Media handling", f.Media) }.Where(i => i.Item2 != "").ToList(); var areas = Sorted(f);
        float infoH = info.Count == 0 ? 0 : HeadH + 58, side = f.Whole ? CareerH(f) : HeadH + Math.Max(1, Math.Min(areas.Count, 9)) * 24 + 12, high = Math.Max(BannerH + (infoH > 0 ? Gap + infoH : 0), side), bannerH = infoH > 0 ? BannerH : high;
        var c = new Bx { Key = "card", W = Pad * 2 + PlainW + Gap + (f.Whole ? CareerW : SideW), H = high + 2 * Pad, Fill = Ground, Edge = Olr.EdgeStrong, Round = Olr.Panel }; Banner(c, f, PlainW, bannerH);
        if (info.Count > 0)
        {
            var t = Box(c, Pad, Pad + BannerH + Gap, PlainW, high - BannerH - Gap); Heading(t, In, PlainW - 2 * In - 2, "Info"); float w = (PlainW - 2 * In - 2) / 3, x = In;
            foreach (var (what, said) in info) { Sheet.T(t, x, HeadH + 2, w - 12, what, 12, Sheet.Soft); Sheet.T(t, x, HeadH + 20, w - 12, Fit(said, w - 12, 15), 15); x += w; }
        }
        if (f.Whole) Career(c, f, Pad + PlainW + Gap, Pad, high); else Duties(c, f, areas, Pad + PlainW + Gap, Pad, high); return c;
    }
    private static List<(string Area, int N)> Sorted(StaffFacts f) => f.Areas.Where(a => a.N > 0).OrderByDescending(a => a.N).ToList();

    internal static bool Figure(string s) => s.Any(char.IsDigit);

    // The card FM's own pages have since 0.48 (drawing popup/staff-v1, "Build it as drawn"; builder/staffpopup.py), the same in the same places: every attribute, those
    // that count for their job lit in the quiet colour it has there; the jobs that suit them; the career, or on Responsibilities what they do. What FM doesn't know is said, as there
    internal const float CareerW = 288, W = Pad * 2 + Left + Gap + CareerW; internal const int Spells = 4; private const int MostJobs = 7; private const float SpellH = 44;
    private static float CareerH(StaffFacts f) => HeadH + (f.Career.Count == 0 ? 24 : Math.Min(f.Career.Count, Spells) * SpellH) + 8;
    private static float DutiesH(List<(string Area, int N)> areas) => HeadH + Math.Max(1, Math.Min(areas.Count, 4)) * 24 + 12;
    internal static Bx Card(StaffFacts f)
    {
        if (f.Plain) return Plain(f); var areas = Sorted(f);
        static string Or(string s, string none) => s == "" ? none : s; var more = f.Analysis.Concat(f.Medical).ToList();
        var info = new[] { ("Reputation", Or(f.Reputation, "Not known")), ("Qualification", Or(f.Badge, "None")), ("Personality", Or(f.Personality, "Not known")), ("Media handling", Or(f.Media, "Not known")), ("Formation", f.Formation), ("Style", f.Style) }.Where(i => i.Item2 != "").ToList();
        var kinds = ManagerPlan.Kinds.Where(k => f.Jobs.Any(j => j.Kind == k && j.Name != "")).ToList(); var jobs = Listed(f); int most = kinds.Count == 0 ? jobs.Count : Math.Min(MostJobs, kinds.Max(k => f.Jobs.Count(j => j.Kind == k))); var tends = f.Tends.Take(5).ToList(); float Rows(int n) => HeadH + Math.Max(1, n) * RowH; float under = Math.Max(Rows(f.Mental.Count), Rows(f.Knowledge.Count)) + 4;
        float rows = Math.Max(Math.Max(Rows(f.Own.Count), under + Rows(more.Count)), Math.Max(under + HeadH + Math.Max(1, tends.Count) * 24, HeadH + info.Count * 45)) + 12, jobsH = most == 0 ? 0 : Rows(most) + 10 + (kinds.Count > 1 ? KindH : 0);
        float high = Math.Max(BannerH + Gap + rows, jobsH + (jobsH > 0 ? Gap : 0) + (f.Whole ? CareerH(f) : DutiesH(areas))); rows = high - BannerH - Gap;
        var c = new Bx { Key = "card", W = W, H = high + 2 * Pad, Fill = Ground, Edge = Olr.EdgeStrong, Round = Olr.Panel }; Banner(c, f, Left, BannerH);
        var t = Box(c, Pad, Pad + BannerH + Gap, Left, rows); float x = In, mx = x + OwnW, kx = mx + MindW, ix = kx + KnowW, iw = InfoW - 8;
        Attributes(t, f, x, OwnW, f.Own, "Coaching"); Attributes(t, f, mx, MindW, f.Mental, "Mental"); Attributes(t, f, kx, KnowW, f.Knowledge, "Knowledge");
        Attributes(t, f, mx, MindW, more, "Analysis and medical", under); Heading(t, kx, KnowW - 18, "Tendencies", under); float y = under + HeadH;
        if (tends.Count == 0) Sheet.T(t, kx, y, KnowW - 18, "None known", 14, Sheet.Soft); foreach (string s in tends) { Sheet.T(t, kx, y, KnowW - 18, Fit(s, KnowW - 18, 13.5f), 13.5f); y += 24; }
        foreach (float at in new[] { mx, kx, ix }) t.Add(new Bx { X = at - 9, Y = 12, W = 1, H = rows - 26, Fill = Olr.Edge });
        Heading(t, ix, iw, "Info"); y = HeadH; foreach (var (what, said) in info) { Sheet.T(t, ix, y, iw, what, 12, Sheet.Soft); float z = 14; while (z > 11 && Sheet.Wide(said, z) > iw * 1.08f) z -= 0.5f; Sheet.T(t, ix, y + 17 + (14 - z) * 0.7f, iw, Fit(said, iw, z), z, said is "None" or "Not known" ? Sheet.Soft : Sheet.Txt); y += 45; }
        float sx = Pad + Left + Gap, sy = Pad; if (jobsH > 0) { Jobs(c, f, jobs, kinds, sx, sy, jobsH); sy += jobsH + Gap; }
        if (f.Whole) Career(c, f, sx, sy, Pad + high - sy); else Duties(c, f, areas, sx, sy, Pad + high - sy, CareerW); return c;
    }

    // The jobs of one kind, the one that suits them best first: that of the button pressed, else of the job they have
    internal static List<ManagerPlan.Attr> Listed(StaffFacts f)
    {
        string kind = f.Kind != "" ? f.Kind : Now(f.Jobs, f.Job) is >= 0 and var at ? f.Jobs[at].Kind : "";
        return f.Jobs.Where(j => j.Name != "" && j.Kind == kind).GroupBy(j => j.Name).Select(g => g.First()).OrderByDescending(j => double.IsNaN(j.Value) ? 0 : j.Value).Take(MostJobs).ToList();
    }

    // A press on one lights the attributes that count for it, and a press on a button over the list has the jobs of that kind (StaffCard.Pressed)
    internal const string Press = "staffcard:role:", Turn = "staffcard:kind:"; private const float KindH = 28;
    private static void Jobs(Bx c, StaffFacts f, List<ManagerPlan.Attr> jobs, List<string> kinds, float x, float top, float high)
    {
        var b = Box(c, x, top, CareerW, high); float y = HeadH; string title = f.Role == "" ? "Preferred jobs" : "ROLE: " + f.Role.ToUpperInvariant(); const float tw = CareerW - 2 * In; float size = 16; while (size > 11 && Sheet.Wide(title, size, true) * 0.81f > tw) size--; Title(b, title, tw, size);
        if (kinds.Count > 1)
        {
            // Plain words, the open one with a line under it, heading and tabs one with a line under both, as on FM's card (builder/staffpopup.py). The owner 2 Jan 2027, of four
            // boxes that had no room round their words: "Can these headers also be cleaner."
            string on = jobs.Count > 0 ? jobs[0].Kind : f.Kind; const float side = 6, tall = 26; float kx = In - side, gap = Math.Min(22, (tw - kinds.Sum(k => Sheet.Wide(k, 11))) / (kinds.Count - 1)); y -= 3;
            b.Add(new Bx { X = In, Y = y + tall - 1, W = tw, H = 1, Fill = Olr.Edge });
            foreach (string k in kinds)
            {
                float w = Sheet.Wide(k, 11); var t = b.Add(new Bx { X = kx, Y = y, W = w + 2 * side, H = tall, Round = 3, Do = Turn + k, Lit = k != on }); Sheet.T(t, 0, 4, w + 2 * side, k, 11, k == on ? Sheet.White : Sheet.Soft, false, 0);
                if (k == on) t.Add(new Bx { X = side, Y = tall - 2, W = w, H = 2, Fill = Olr.Accent }); kx += w + gap;
            }
            y += 3;
            y += KindH;
        }
        foreach (var j in jobs)
        {
            bool picked = j.Name == f.Role; var row = b.Add(new Bx { X = 2, Y = y, W = CareerW - 6, H = RowH - 1, Fill = picked ? Lit : null, Do = Press + j.Name, Lit = !picked }); if (picked) row.Add(new Bx { W = 2, H = RowH - 1, Fill = Sheet.Head });
            float part = ManagerPlan.Ring(j.Value); row.Add(new Bx { X = In - 2, Y = 5, W = 16, H = 16, Draw = p => Wheel(p, 8, part), Sig = "ring " + part }); bool his = Now(jobs, f.Job) is >= 0 and var at && jobs[at] == j && f.Job.Contains(j.Name, StringComparison.OrdinalIgnoreCase);
            Sheet.T(row, In + 24, 3, CareerW - 2 * In - 22, Fit(j.Name, CareerW - 2 * In - 26, 13.5f, his), 13.5f, Sheet.Txt, his); y += RowH;
        }
    }

    // The club, under it the job and the years, the latest first as FM has them
    private static void Career(Bx c, StaffFacts f, float x, float top, float high)
    {
        var d = Box(c, x, top, CareerW, high); Title(d, "Career"); float y = HeadH, w = CareerW - 2 - In - 8; if (f.Career.Count == 0) Sheet.T(d, In, y, w, "None known", 14, Sheet.Soft);
        foreach (var s in f.Career.Take(Spells))
        {
            // "Head of Youth Development" whole beside its years: both in smaller letters where they need it, as on FM's card
            float Years(float z) => s.Years == "" ? 0 : Sheet.Wide(s.Years, z) + 9; float size = Sheet.Wide(s.Job, 12) + 8 + Years(12) > w ? 11 : 12, yw = Years(size), jw = w - yw;
            Sheet.T(d, In, y, w, Fit(s.Club, w, 14), 14); Sheet.T(d, In, y + 19, jw, Fit(s.Job, jw, size), size, Sheet.Soft);
            if (yw > 0) Sheet.T(d, In + jw, y + 19, yw, s.Years, size, Sheet.Soft, false, 1); y += SpellH;
        }
    }

    private static void Duties(Bx c, StaffFacts f, List<(string Area, int N)> areas, float x, float top, float high, float wide = SideW)
    {
        var d = Box(c, x, top, wide, high);
        Title(d, "Responsibilities"); Sheet.T(d, wide - 2 - In - 60, 7, 60, Sheet.N(f.Count), 16, Sheet.Txt, true, 1); float y = HeadH;
        if (areas.Count == 0) Sheet.T(d, In, y, wide - 2 * In, "None", 14, Sheet.Soft);
        int fit = Math.Max(1, (int)((high - HeadH - 8) / 24)), show = areas.Count > fit ? fit - 1 : areas.Count;
        foreach (var (area, n) in areas.Take(show).Append(("Other areas", areas.Skip(show).Sum(a => a.N))).Where(a => a.Item2 > 0)) { Sheet.T(d, In, y, 180, area, 14, Sheet.Soft); Sheet.T(d, wide - 2 - In - 40, y, 40, Sheet.N(n), 14, Sheet.Txt, false, 1); y += 24; }
    }

    // Which of the jobs they have now, by its name: the longest that is part of what FM calls it ("Under 19s Assistant Manager"), else the one that suits them best
    internal static int Now(List<ManagerPlan.Attr> jobs, string job)
    {
        int best = -1; for (int i = 0; i < jobs.Count; i++) if (jobs[i].Name != "" && job.Contains(jobs[i].Name, StringComparison.OrdinalIgnoreCase) && (best < 0 || jobs[i].Name.Length > jobs[best].Name.Length)) best = i;
        if (best < 0) for (int i = 0; i < jobs.Count; i++) if (jobs[i].Value > 0 && (best < 0 || jobs[i].Value > jobs[best].Value)) best = i; return best;
    }

    private static Bx Box(Bx c, float x, float y, float w, float h) => c.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Panel, Edge = Olr.Edge, Round = Olr.Panel });
    private static void Title(Bx b, string s, float w = 180, float size = 16) => b.Add(new Bx { X = In, Y = 7, W = w, H = 23, Text = s.ToUpperInvariant(), Size = size, Ink = Sheet.Head, Bold = true, Narrow = true });
    private static void Heading(Bx b, float x, float w, string s, float y = 0) { b.Add(new Bx { X = x, Y = y + 9, W = w, H = 19, Text = s.ToUpperInvariant(), Size = 13.5f, Ink = Sheet.Head, Narrow = true }); b.Add(new Bx { X = x, Y = y + 31, W = w, H = 1, Fill = Olr.Edge }); }

    private static void Banner(Bx c, StaffFacts f, float wide, float tall)
    {
        var b = Box(c, Pad, Pad, wide, tall); uint us = Sheet.UsMark; float w = wide - 2, h = tall - 2;
        b.Add(new Bx { X = 1, Y = 1, W = w - 2, H = h - 2, Draw = p => { for (int i = 0; i < 40; i++) p.Rect(i * (w - 2) / 40, 0, (w - 2) / 40, h - 2, us, 0.2f * (1 - i / 40f)); }, Sig = "wash " + us });
        b.Add(new Bx { X = 12, Y = 8, W = 100, H = 100, Face = f.P });
        // who, then the club, then the contract: a line between, and none for what FM doesn't say
        // ("N/A": they have no contract)
        string[] terms = { Figure(f.Wage) ? f.Wage : "", Figure(f.Until) ? "Until " + f.Until : "" }; bool paid = terms.Any(s => s != ""); float right = w - 16;
        if (paid) { float tw = Math.Max(110, terms.Max(s => Sheet.Wide(s, 14)) + 4); int n = 0; foreach (var s in terms.Where(s => s != "")) Sheet.T(b, right - tw, (terms.Count(q => q != "") > 1 ? 34 : 46) + 25 * n++, tw, s, 14); right -= tw + 18; b.Add(new Bx { X = right, Y = 24, W = 1, H = h - 48, Fill = Olr.EdgeStrong }); right -= 18; }
        if (f.Club.Is) { float cw = Math.Min(190, Sheet.Wide(f.Club.Name, 14) + 32); b.Add(new Bx { X = right - cw, Y = 46, W = 22, H = 22, Badge = f.Club }); Sheet.T(b, right - cw + 30, 47, cw - 30, Fit(f.Club.Name, cw - 30, 14), 14); right -= cw + 18; b.Add(new Bx { X = right, Y = 24, W = 1, H = h - 48, Fill = Olr.EdgeStrong }); right -= 14; }
        else if (f.Whole && !paid) { float nw = Sheet.Wide("No club", 14) + 4; Sheet.T(b, right - nw, 47, nw, "No club", 14, Sheet.Soft); right -= nw + 18; b.Add(new Bx { X = right, Y = 24, W = 1, H = h - 48, Fill = Olr.EdgeStrong }); right -= 14; }
        float x = 128, room = right - x; Sheet.T(b, x, 20, room, Fit(f.P.Name, room, 20, true), 20, Sheet.White, true); Sheet.T(b, x, 49, room, Fit(f.Job, room, 14.5f), 14.5f);
        string born = string.Join("  ", new[] { f.Age == "" ? "" : f.Age + " years old", f.Born == "" ? "" : $"({f.Born})" }.Where(s => s != "")); float nx = x;
        if (f.Nation.Is) { b.Add(new Bx { X = nx, Y = 75, W = 18, H = 18, Badge = f.Nation }); float nw = Sheet.Wide(f.Nation.Name, 14) + 4; Sheet.T(b, nx + 25, 74, nw, f.Nation.Name, 14); nx += 25 + nw + 12; }
        Sheet.T(b, nx, 74, right - nx, Fit(born, right - nx, 14), 14, Olr.Second);
    }

    private static void Attributes(Bx t, StaffFacts f, float x, float col, List<ManagerPlan.Attr> all, string name, float y = 0)
    {
        float w = col - 18; Heading(t, x, w, name, y); if (all.Count == 0) Sheet.T(t, x, y + HeadH, w, "Not known", 14, Sheet.Soft); int i = 0;
        foreach (var a in all)
        {
            bool key = f.Key(a); var r = t.Add(new Bx { X = x, Y = y + HeadH + i * RowH, W = w, H = RowH - 1, Fill = key ? Lit : i % 2 == 0 ? Dark : null }); i++; if (key) r.Add(new Bx { W = 2, H = RowH - 1, Fill = Sheet.Head });
            bool none = StaffFacts.None(a); string said = none ? "-" : a.Text != "" ? a.Text : double.IsNaN(a.Value) ? "-" : ((int)Math.Round(a.Value)).ToString(Sheet.Inv); float vw = Math.Max(26, Sheet.Wide(said, 15, true));
            Sheet.T(r, 9, 2, w - vw - 16, Fit(a.Name, w - vw - 16, 13.5f), 13.5f); Sheet.T(r, w - vw - 7, 1, vw, said, 15, none || double.IsNaN(a.Value) ? Sheet.Soft : Scale.Attr((float)a.Value), true, 1);
        }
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
