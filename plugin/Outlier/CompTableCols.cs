using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.CompSitePlan;
using static Outlier.Sheet;

namespace Outlier;

// Own columns in a competition's table (Competition > Stages), by a right click. Until something is chosen the table stands as CompTablePlan.Where has it; with a choice the columns stand side by side
// here. Place and team always stay. No Unity or FM types (ColumnTests)
internal sealed class TableLook { public ColumnBook Cols = new(); public readonly ColPick Pick = new(); }

internal static partial class CompTablePlan
{
    internal const string First_ = "team"; private const string Of_ = "Table", Per = "Per game", Play = "Matches", Stat = "Figures"; private const float From = 106, ColGap = 12;
    // FM's numbers for what is asked only when it is chosen
    internal static readonly (string Key, int Type)[] Asked = { ("clean", 41), ("yellow", 24), ("red", 25) };

    private static ListCol C(string key, string name, string head, string group, float want, sbyte align = 1, float least = 0) => new() { Key = key, Name = name, Head = head, Group = group, Align = align, Want = Math.Max(want, Wide(head, 12) * 1.04f + 4), Least = Math.Max(least > 0 ? least : want, Wide(head, 12) * 1.04f + 4) };
    internal static readonly ColList OfTable = new("league-table", new[] { First_, "nation", "played", "won", "drawn", "lost", "for", "against", "diff", "points", "form", "xg", "xga", "xgd", "ball" }, new[]
    {
        new ListCol { Key = First_, Name = "Team", Group = Of_, Want = 220, Least = 170, Grows = 1, Most = 320 },
        C("played", "Played", "Pld", Of_, 36, 1, 26), C("won", "Won", "W", Of_, 36, 1, 26), C("drawn", "Drawn", "D", Of_, 36, 1, 26), C("lost", "Lost", "L", Of_, 36, 1, 26), C("for", "Goals scored", "For", Of_, 38, 1, 28), C("against", "Goals conceded", "Ag", Of_, 38, 1, 28),
        C("diff", "Goal difference", "GD", Of_, 42, 1, 34), C("points", "Points", "Pts", Of_, 40, 1, 32), C("nation", "Nation", "Nation", Of_, 70, -1),
        C("ppg", "Points per game", "Pts/game", Per, 52), C("win", "Matches won", "Won %", Per, 48), C("gfg", "Goals scored per game", "For/game", Per, 52), C("gag", "Goals conceded per game", "Ag/game", Per, 52),
        C("xgg", "xG per game", "xG/game", Per, 52), C("xgag", "xG against per game", "xGA/game", Per, 52),
        C("form", "Form, last five", "Form", Play, 118, -1), C("last", "Last match", "Last match", Play, 226, -1, 186), C("next", "Next match", "Next match", Play, 184, -1, 146),
        C("xg", "xG", "xG", Stat, 52, 1, 40), C("xga", "xG against", "xG against", Stat, 56), C("xgd", "xG difference", "xG diff.", Stat, 56), C("ball", "Possession", "Possession", Stat, 56),
        C("clean", "Clean sheets", "Clean sheets", Stat, 48), C("yellow", "Yellow cards", "Yellow", Stat, 44), C("red", "Red cards", "Red", Stat, 40),
    });

    // What the table has without a choice, for what FM could say of it
    internal static List<string> Comes(TableFacts t)
    {
        var l = new List<string> { First_ }; if (t.Nations) l.Add("nation"); l.AddRange(new[] { "played", "won", "drawn", "lost", "for", "against", "diff", "points" }); if (t.Form) l.Add("form");
        l.AddRange(t.Data ? new[] { "xg", "xga", "xgd", "ball" } : t.Near ? new[] { "last", "next" } : new string[0]); return l;
    }
    // FM has these for the whole table of this season alone: in another view of it (home, away, a season before) they would stand empty
    private static bool Can(TableFacts t, string key) => key switch { "xg" or "xga" or "xgd" or "xgg" or "xgag" or "ball" or "clean" or "yellow" or "red" => !t.NoFigures, "form" => t.Form, "last" or "next" => !t.NoMatches, _ => true };
    internal static List<ColAt> Own(TableFacts t, TableLook v, float w)
    {
        if (v == null) return null; v.Cols.Comes(OfTable, Comes(t)); if (!v.Cols.Own(OfTable)) return null;
        return ColumnRule.Fit(v.Cols.Shown(OfTable).Where(c => Can(t, c.Key)), w - From - 16, ColGap, false).Select(c => c with { X = c.X + From }).ToList();
    }

    // The column at a place in the table
    internal static string ColumnAt(TableFacts t, TableLook v, float w, float x)
    {
        if (Own(t, v, w) is { } own) return x < From ? First_ : ColumnRule.At(own, x);
        var c = Where(t, w); var l = new List<(string Key, float X)> { (First_, 0) }; if (t.Nations) l.Add(("nation", c.Nation));
        // a figure stands at its column's right edge: from the one before it on
        foreach (var (k, at) in new[] { ("played", c.Pld), ("won", c.W), ("drawn", c.D), ("lost", c.L), ("for", c.For), ("against", c.Ag), ("diff", c.Gd), ("points", c.Pts) }) l.Add((k, at - 4));
        if (t.Form) l.Add(("form", c.Form)); if (t.Data) l.AddRange(new[] { ("xg", c.Bar), ("xga", c.Xg + 58), ("xgd", c.Xga + 58), ("ball", c.Xgd + 58) }); else if (t.Near) l.AddRange(new[] { ("last", c.Last - 14), ("next", c.Next - 14) });
        return l.Last(q => q.X <= Math.Max(0, x)).Key;
    }

    // The same under the headings of the table as it comes
    private static void OwnGrounds(Bx top, TableFacts t, Columns c, float w)
    {
        foreach (var (key, x, gw, _) in Stand(t, c, w)) ColumnMenu.Ground(top, OfTable.Of(key), x, 4, gw, null, key == First_, false);
    }
    // Where the headings of the table as it comes stand, each over the middle of what is under it
    private static IEnumerable<(string Key, float X, float W, string Said)> Stand(TableFacts t, Columns c, float w)
    {
        yield return (First_, c.Name, c.NameW, "Team"); if (t.Nations) yield return ("nation", c.Nation - 4, 66, "Nation");
        foreach (var (k, x, s) in new[] { ("played", c.Pld, "Pld"), ("won", c.W, "W"), ("drawn", c.D, "D"), ("lost", c.L, "L"), ("for", c.For, "For"), ("against", c.Ag, "Ag"), ("diff", c.Gd + 2, "GD"), ("points", c.Pts, "Pts") }) yield return (k, x - 2, c.Step + 4, s);
        if (t.Form) yield return ("form", c.Form - 4, 124, "Form");
        if (t.Data) { float gw = Math.Min(76, c.Xgd - c.Xga - 3); foreach (var (k, x, s) in new[] { ("xg", c.Xg, "xG"), ("xga", c.Xga, "xG against"), ("xgd", c.Xgd, "xG diff."), ("ball", c.Ball, "Possession") }) yield return (k, x + 28 - gw / 2, gw, s); }
        else if (t.Near) { yield return ("last", c.Last - 4, c.Next - 20 - c.Last, "Last match"); yield return ("next", c.Next - 4, w - 10 - c.Next, "Next match"); }
    }
    private static void OwnHeads(Bx top, List<ColAt> cols)
    {
        foreach (var c in cols) ColumnMenu.Heading(top, c, c.X, 5, null, null, stays: c.C.Key == First_);
    }

    private static double Num_(string s) => double.TryParse(s, System.Globalization.NumberStyles.Float, Inv, out double d) ? d : double.NaN;
    private static double Each(double v, CompRow r) => Num_(r.Played) is > 0 and var n ? v / n : double.NaN;
    // The figure of a column that is coloured by its rank; less: the lowest is the best
    private static (Func<CompRow, double> Of, Func<double, string> Say, bool Less)? Ranked(string key) => key switch
    {
        "xg" => (r => r.Xg, v => One(v), false), "xga" => (r => r.Xga, v => One(v), true), "xgd" => (Diff, v => One(v, true), false), "ball" => (r => r.Ball, Share, false),
        "ppg" => (r => Each(Num_(r.Points), r), Two, false), "win" => (r => 100 * Each(Num_(r.Won), r), Share, false), "gfg" => (r => Each(Num_(r.For), r), Two, false), "gag" => (r => Each(Num_(r.Against), r), Two, true),
        "xgg" => (r => Each(r.Xg, r), Two, false), "xgag" => (r => Each(r.Xga, r), Two, true), "clean" => (r => r.Clean, Count, false), "yellow" => (r => r.Yellow, Count, true), "red" => (r => r.Red, Count, true), _ => null,
    };
    private static string Two(double v) => double.IsNaN(v) ? "-" : v.ToString("0.00", Inv); private static string Share(double v) => double.IsNaN(v) ? "-" : v.ToString("0", Inv) + "%"; private static string Count(double v) => double.IsNaN(v) ? "-" : v.ToString("0", Inv);
    internal static Dictionary<string, double[]> Ranks(TableFacts t, List<ColAt> cols) { var o = new Dictionary<string, double[]>(); foreach (var c in cols) if (Ranked(c.C.Key) is { } q) o[c.C.Key] = t.F.Table.Select(q.Of).ToArray(); return o; }

    private static void OwnCells(Bx b, TableFacts t, CompRow r, List<ColAt> cols, float row, float z, float badge, int n, Dictionary<string, double[]> by)
    {
        float mid = row / 2; void Cell(ColAt c, string s, uint ink, bool bold = false, float size = 0) { if (s != "") At(b, c.X, mid, c.W, s, size > 0 ? size : z, ink, bold, c.C.Stands); }
        foreach (var c in cols)
        {
            if (Ranked(c.C.Key) is { } q) { double v = q.Of(r); Cell(c, q.Say(v), Heat(v, by[c.C.Key], q.Less), true); continue; }
            switch (c.C.Key)
            {
                case First_: bool fate = t.F.Table.Any(x => x.Fate != ""); Club(b, c.X, mid, c.W - (fate ? 34 : 0), r.Team, Math.Min(z + 1, row * 0.7f), r.Ours); if (r.Fate != "") At(b, c.X + c.W - 30, mid, 28, r.Fate, 12, Soft, true, 1); break;
                case "nation": Country(b, r, c.X, mid, row, z); break;
                case "played": Cell(c, r.Played, Num); break; case "won": Cell(c, r.Won, Num); break; case "drawn": Cell(c, r.Drawn, Num); break; case "lost": Cell(c, r.Lost, Num); break;
                case "for": Cell(c, r.For, Num); break; case "against": Cell(c, r.Against, Num); break;
                case "diff": Cell(c, Signed(r.Diff), r.Diff is "" or "0" ? Soft : r.Diff[0] == '-' ? Down : Up); break;
                case "points": Cell(c, r.Points, White, true, Math.Min(z + 2, row * 0.72f)); break;
                case "form": Results(b, r, c.X, mid, row, n); break;
                case "last": Was(b, t, r, c.X, c.W, mid, row, z, badge); break;
                case "next": Coming(b, t, r, c.X, c.W, mid, z, badge); break;
            }
        }
    }

    // A right click on a heading or a row, but not on a team's name: FM's own menu of the team opens there
    private static void Hears(Bx b, TableLook v, float name, float nameW) { b.Alt = "cols:open"; b.AltAt = (x, _) => x < name || x > name + nameW; }
    internal static Bx ColMenu(TableFacts t, TableLook v, float w, float h)
    {
        ColumnSets.Lacks[OfTable.Id] = k => !Can(t, k);
        float end = Heads + t.F.Table.Count * RowOf(t, h); return ColumnMenu.Draw(w, h, v.Cols, OfTable, v.Pick, w - From - 16, ColGap, where: (_, y) => y < end);
    }
    private static float RowOf(TableFacts t, float h) => Math.Min(44, (h - Heads - Key) / t.F.Table.Count);
    private static float ColButton(Bx key, float w, TableLook v) => w - 4 - ColumnMenu.Buttons(key, v.Cols, OfTable, w - 12, 7, 0, key.Y, up: true);
}
