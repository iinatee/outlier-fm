using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, the Compare tab: up to three players beside one of our own, line by line, the best of each line in bold (FindPlan.cs)
internal static partial class FindPlan
{
    private const float LineR = 25, LabelW = 168, CardH = 126;

    // One line of a table: what it is, a figure for each (Low: the lowest is the best), and how each is drawn
    private sealed class Row_ { public string What = ""; public double[] Of; public bool Low; public Action<Bx, int, float, float, float, bool> Cell; public float H = LineR; public string Head; }

    private static void Compare(Bx page, Recruiting f, RecruitView v, float w, float y, float h)
    {
        var q = v.Find; var with = With(f, q).Take(FindRule.MostWith).ToList(); var n = with.Count == 0 ? null : f.NeedOf(with[0]) ?? f.Of(v.Pos);
        if (n == null)
        {
            var e = Panel(page, "compare", Left, y, w - Left * 2, h, null); T(e, 0, h / 2 - 62, e.W - 2, "Nobody to compare yet", 18, White, true, 0); T(e, 0, h / 2 - 30, e.W - 2, "Add up to three players with Add to Compare.", 14, Soft, false, 0); Button(e, e.W / 2 - 80, h / 2 + 4, 160, "Find Players", "tab:find", true); return;
        }
        var s = new FindRule.Seek(f, n, q); var here = RecruitRule.Here(n); var own = here.Count == 0 ? null : here[((q.Mine % here.Count) + here.Count) % here.Count]; var all = own == null ? with : with.Prepend(own).ToList(); var cases = all.Select(s.Of).ToList(); int k = all.Count; float iw = w - Left * 2 - 2; const float px = 16; float half = (iw - 2 * px - 28 - 8) / 2;
        var (left, right) = (Facts1(f, s, cases), Facts2(f, v, s, cases, half / k - LabelW / k - 14)); var best = left.Concat(right).ToDictionary(r => r, r => Best(r, k)); int lines = best.Values.Count(b => b.Any(x => x)); var wins = Enumerable.Range(0, k).Select(i => best.Values.Count(b => b[i])).ToArray();

        // who they are: their cards stay while the tables below are scrolled
        var t = Panel(page, "compare", Left, y, w - Left * 2, h, null); float tw = Wide(n.At.Title, 22, true) + 6; T(t, px, 10, tw, n.At.Title, 22, White, true); T(t, px + tw + 12, 17, 300, FindRule.Wants[(int)q.Want].Name, 14, Soft);
        float gap = 12, cw = (iw - 2 * px - (k - 1) * gap) / k;
        for (int i = 0; i < k; i++)
        {
            var c = cases[i]; var p = c.P; bool us = p.Ours; var b = t.Add(new Bx { X = px + i * (cw + gap), Y = 50, W = cw, H = CardH, Fill = Olr.Bar, Edge = us ? 0x8A7B49u : Olr.Rule, Round = 6 }); float nx = 14 + 64 + 14, nw = cw - 2 - 14 - 54 - 12 - nx;
            b.Add(new Bx { X = 14, Y = 12, W = 64, H = 64, Face = p.P }); Name(b, nx, 23, nw, p, 17, f); if (us) T(b, nx, 36, nw, ReferenceEquals(p, s.Best) ? "Your first choice" : "Your player", 13.5f, Soft); else ClubOf(b, nx, 45, nw, p);
            string say = string.Join(", ", new[] { double.IsNaN(p.Age) ? "" : $"{p.Age:0} years old", wins[i] > 0 ? $"best in {wins[i]} of {lines}" : "" }.Where(x => x != "")); T(b, nx, 58, nw, RecruitRule.Upper(say), 13, Soft); Ring(b, cw - 2 - 14 - 54, 17, 54, c.Total, 19, Made(s, c));
            if (us) { if (here.Count > 1) Button(b, 14, 86, 190, "Choose Another of Yours", "mine", h: 28); continue; }
            Fm(b, 14, 86, 120, Do.Offer, p.Tag, "Make Offer", true, 28); Button(b, p.Tag == null ? 14 : 142, 86, 90, "Remove", "with:" + p.Id, h: 28);
        }
        float top = 50 + CardH + 10, room = h - 2 - top - 8, lh = High(left), rh = High(right);
        var into = page.Add(new Bx { Key = "lines", X = Left + 1 + px, Y = y + 1 + top, W = iw - 2 * px, H = room }); var list = into.Add(new Bx { W = iw - 2 * px, H = room, Scrolls = Math.Max(lh, rh) > room });
        Table(list, 0, half, all, left, best); Table(list, half + 28, half, all, right, best);
    }
    private static float High(List<Row_> rows) => 30 + rows.Sum(r => r.H);
    // Whose figure is the best: nobody's where all are the same, or only one is known
    private static bool[] Best(Row_ r, int k)
    {
        var none = new bool[k]; if (r.Of == null) return none; var has = r.Of.Where(x => !double.IsNaN(x)).ToList(); if (has.Count < 2) return none; double b = r.Low ? has.Min() : has.Max(); if (has.All(x => x == b)) return none; return r.Of.Select(x => x == b).ToArray();
    }
    private static void Table(Bx t, float x, float w, List<Prospect> all, List<Row_> rows, Dictionary<Row_, bool[]> best)
    {
        int k = all.Count; float cw = (w - LabelW) / k; for (int i = 0; i < k; i++) { t.Add(new Bx { X = x + LabelW + i * cw, Y = 3, W = 22, H = 22, Face = all[i].P }); T(t, x + LabelW + i * cw + 29, 4, cw - 33, Fit(all[i].P.Name, cw - 33, 14), 14, Soft); } float y = 30;
        foreach (var r in rows)
        {
            if (r.Head != null) { Head3(t, x, y + 12, w, r.Head); t.Add(new Bx { X = x, Y = y + r.H - 1, W = w, H = 1, Fill = Olr.Edge }); y += r.H; continue; }
            bool tall = r.H > LineR; T(t, x, tall ? y + 5 : y + r.H / 2 - 10, LabelW - 10, r.What, 13.5f, Soft); for (int i = 0; i < k; i++) r.Cell(t, i, x + LabelW + i * cw, tall ? y + 5 : y + r.H / 2, cw - 14, best[r][i]); y += r.H; t.Add(new Bx { X = x, Y = y - 1, W = w, H = 1, Fill = Olr.Lifted });
        }
    }

    // A figure and a bar as long as it is of the most there can be
    private static void Bar_(Bx t, float x, float m, float w, double v, double most, string s, uint ink, bool best, string none = "Not known")
    {
        if (double.IsNaN(v)) { Unknown(t, x, m, w, -1, none); return; }
        T(t, x, m - 10, 38, s, 14, best ? White : Olr.Second, best); float bw = Math.Min(160, w - 46); t.Add(new Bx { X = x + 44, Y = m - 3.5f, W = bw, H = 7, Fill = Olr.Lifted, Round = 3.5f }); float on = (float)(Math.Clamp(v / most, 0, 1) * bw); if (on > 1) t.Add(new Bx { X = x + 44, Y = m - 3.5f, W = Math.Max(7, on), H = 7, Fill = ink, Round = 3.5f });
    }
    private static Row_ HeadOf(string s) => new() { Head = s, H = 38 };
    private static List<Row_> Facts1(Recruiting f, FindRule.Seek s, List<FindRule.Case> cs)
    {
        var l = new List<Row_> { HeadOf("Ability") }; double[] Of(Func<FindRule.Case, double> of) => cs.Select(of).ToArray();
        l.Add(new Row_ { What = "Now", Of = Of(c => c.P.Now.Known ? c.P.Now.Value : double.NaN), Cell = (t, i, x, m, w, b) => { if (cs[i].P.Now.Known) Stars(t, x, m, cs[i].P.Now); else Unknown(t, x, m, w, -1); } });
        l.Add(new Row_ { What = "Could become", Of = Of(c => c.P.Could.Known ? c.P.Could.Value : double.NaN), Cell = (t, i, x, m, w, b) => { if (cs[i].P.Could.Known) Stars(t, x, m, cs[i].P.Could); else Unknown(t, x, m, w, -1); } });
        var (a, o) = FindRule.Roles(s.N, s.V); l.Add(HeadOf(a == null && o == null ? "What the Position Needs" : a != null && o != null && a.Name != o.Name ? $"{a.Name}, {o.Name}" : (a ?? o).Name));
        l.Add(new Row_ { What = "Role average", Of = Of(c => c.Role), Cell = (t, i, x, m, w, b) => Bar_(t, x, m, w, cs[i].Role, 20, cs[i].Role.ToString("0.0", Inv), RoleInk(cs[i].Role), b) });
        foreach (string key in s.Keys) { var of = Of(c => FindRule.Sure(c.P.More, key, out double q) ? Math.Round(q) : double.NaN); l.Add(new Row_ { What = key, Of = of, Cell = (t, i, x, m, w, b) => Bar_(t, x, m, w, of[i], 20, of[i].ToString("0", Inv), RoleInk(of[i]), b) }); }
        l.Add(HeadOf("Statistics in Their League")); var score = Of(c => c.P.HasData ? c.P.Score : double.NaN);
        l.Add(new Row_ { What = "Data score", Of = score, Cell = (t, i, x, m, w, b) => Bar_(t, x, m, w, score[i], 100, score[i].ToString("0", Inv), Scale.Band((int)(double.IsNaN(score[i]) ? 0 : score[i])), b, RecruitRule.ScoreCell(cs[i].P).Text) });
        var by = cs.Select(c => c.P).FirstOrDefault(p => p.HasData && p.W.Length > 0);
        if (by != null) foreach (int k in Enumerable.Range(0, Math.Min(by.W.Length, f.Measures.Length)).Where(i => by.W[i] > 0).OrderByDescending(i => by.W[i]).ThenBy(i => i))
        {
            var of = Of(c => k < c.P.Pct.Length && c.P.Pct[k] >= 0 ? c.P.Pct[k] : double.NaN); if (of.All(double.IsNaN)) continue; l.Add(new Row_ { What = f.Measures[k], Of = of, Cell = (t, i, x, m, w, b) => Bar_(t, x, m, w, of[i], 100, of[i].ToString("0", Inv), Scale.Band((int)(double.IsNaN(of[i]) ? 0 : of[i])), b, "-") });
        }
        return l;
    }
    private static List<Row_> Facts2(Recruiting f, RecruitView v, FindRule.Seek s, List<FindRule.Case> cs, float cell)
    {
        var l = new List<Row_> { HeadOf("Cost") }; double[] Of(Func<FindRule.Case, double> of) => cs.Select(of).ToArray(); var told = f.Told;
        void Say(string what, Func<FindRule.Case, string> text, Func<FindRule.Case, double> of = null, bool low = false, Func<FindRule.Case, uint?> ink = null) =>
            l.Add(new Row_ { What = what, Of = of == null ? null : Of(of), Low = low, Cell = (t, i, x, m, w, b) => { string q = text(cs[i]); if (q == "") Unknown(t, x, m, w, -1); else { float z = 14; while (z > 12 && Wide(q, z, b) > w) z -= 0.5f; T(t, x, m - 10, w, z > 12 ? q : Brief2(q, w, z), z, ink?.Invoke(cs[i]) ?? (b ? White : Txt), b); } } });
        Say("Value", c => Worth(c.P), c => c.P.Ours ? double.NaN : FindRule.Fee(c.P), true, c => Dear(c.P, f, v.Find) ? Olr.BadText : null); Say($"Wage {f.Purse.Per}".Trim(), c => Pay(c.P, f), c => c.P.Wage, true);
        Say("Contract to", c => c.P.Free ? "No contract" : RecruitRule.MonthYear(c.P.End)); if ((told & Told.Joins) != 0) Say("Would join you", c => c.P.Ours ? "Your player" : c.P.More.Joins switch { 1 => "Yes", 0 => "Not sure", -1 => "No", _ => "" }, ink: c => c.P.Ours ? null : c.P.More.Joins switch { 1 => Olr.GoodText, -1 => Olr.BadText, _ => null });
        if ((told & Told.Permit) != 0) Say("Work permit", c => c.P.Ours ? "Has one" : c.P.More.Permit, ink: c => !c.P.Ours && c.P.More.Allowed < 0 ? Olr.BadText : null);
        l.Add(HeadOf("Reliability")); if ((told & Told.Missed) != 0) Say("Matches missed", c => double.IsNaN(c.P.More.Missed) ? "" : $"{c.P.More.Missed:0}%", c => c.P.More.Missed, true, c => c.P.More.Missed >= 20 ? Olr.BadText : null);
        Say("Out now", c => !c.P.Injured ? "No" : c.P.More.Back > 0 ? $"Injured, {FindRule.For(c.P.More.Back)}" : "Injured", ink: c => c.P.Injured ? Olr.BadText : null); Say("League minutes", c => c.P.Mins >= 0 ? N(c.P.Mins) : "", c => c.P.Mins >= 0 ? c.P.Mins : double.NaN);
        Say("League", c => c.P.Free ? "None" : c.P.League); if ((told & Told.Person) != 0) Say("Personality", c => c.P.More.Person); Say("Found by", c => c.P.Ours ? "Your player" : Short(FindRule.FoundBy(c.P))); Say("Known to your scouts", c => c.P.Ours ? "Your player" : double.IsNaN(c.Known) ? "" : $"{c.Known:0}%", c => c.P.Ours ? double.NaN : c.Known, ink: c => c.Known < FindRule.Little ? Olr.Gold : null);
        l.Add(HeadOf("Reasons")); foreach (var (what, sign) in new[] { ("For", '+'), ("Against", '-') })
        {
            var of = cs.Select(c => c.P.Ours ? new List<string>() : (sign == '+' ? c.For : c.Against).Take(3).ToList()).ToList();
            l.Add(new Row_ { What = what, H = Math.Max(LineR + 1, 10 + of.Max(q => q.Sum(x => Needs(x, cell, 13.5f)))), Cell = (t, i, x, y, w, b) => { if (cs[i].P.Ours) { Unknown(t, x, y + 9.5f, w, -1, "Your player"); return; } float ry = y; foreach (string q in of[i]) ry += Reason(t, x, ry, w, sign, q, 13.5f); if (of[i].Count == 0) T(t, x, y, w, sign == '+' ? "Nothing yet" : cs[i].Dim ? "Too little known to say" : "Nothing found", 13.5f, Soft); } });
        }
        return l;
        static string Short(string by) { int c = by.IndexOf(','); by = c > 0 ? by.Substring(0, c) : by; return RecruitRule.Upper(by.Replace("Found by ", "").Replace("On ", "").Replace("From ", "")); }
    }
}
