using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.CompSitePlan;
using static Outlier.Sheet;

namespace Outlier;

// For the build after 0.14 (owner 23 Dec 14:19: "League tables could use some outlier touch"; 14:26 he chose "Build as drawn": Fm Skin/
// screens/competitions/tables-v1): Competition > Stages. The table under FM's own drop-downs, every team in view, with each team's expected
// goals and possession where FM has them for this very stage; the matchday to come and the one just played beside it. CompTable asks FM and
// shows it. No Unity or FM types here (tests: CompTablePlanTests.cs; pictures: tools/club-preview).
internal sealed class TableFacts
{
    public readonly CompFacts F = new();       // the table, its zones, the matches, your team
    public bool Nations, Form, Data;           // the columns it has: whose table it is, and what FM could say
    public bool Near;                          // no figures, but each team's last and next match (its F.Games): they take that room
    public bool NoFigures, NoMatches;          // a view FM has no figures for, or no last and next match (CompTableCols)
    public bool Fixtures;                      // FM's own page of fixtures can be opened from here
}

internal static partial class CompTablePlan
{
    internal const float MinW = 1980, MinH = 760, Left = 14, Top = 8, Right = 16, Gap = 16, DrawnW = 1386, Heads = 26, Key = 40;
    internal const int Most = 40;              // teams: more than that can't be read without scrolling
    private const uint Num = Olr.Second, Up = Olr.GoodText, Down = Olr.BadText;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;
    internal static bool Can(CompFacts f) => f.Table.Count is > 1 and <= Most;

    // The page's two parts, for the width and height it has: FM's tile with the table in it, and the lists beside it
    internal static (float X, float Y, float W, float H) Tile(float w, float h) => (Left, Top, (float)Math.Round(DrawnW * w / 2061), h - 2 * Top);
    internal static (float X, float Y, float W, float H) Beside(float w, float h)
    {
        var t = Tile(w, h);
        return (t.X + t.W + Gap, Top, w - Right - (t.X + t.W + Gap), h - 2 * Top);
    }

    // ---- the table -----------------------------------------------------------------------------------------------------------------------------

    // Best first: how many are better, as a share of all the others. Five colours, the middle one plain
    internal static uint Heat(double v, IEnumerable<double> all, bool less)
    {
        var others = all.Where(x => !double.IsNaN(x)).ToList();
        if (double.IsNaN(v) || others.Count < 5) return Num;
        double q = 1 - (double)others.Count(x => less ? x < v : x > v) / (others.Count - 1);
        return q > 0.85 ? Scale.Attributes.At(7) : q > 0.65 ? Olr.GoodText : q > 0.35 ? Num : q > 0.15 ? Olr.Amber : Down;
    }
    internal static double Diff(CompRow r) => Math.Round(r.Xg, 1) - Math.Round(r.Xga, 1);
    private static string Signed(string s) => s != "" && s[0] is not ('-' or '+') && s != "0" ? "+" + s : s;
    internal static string One(double v, bool sign = false)
    {
        if (double.IsNaN(v)) return "-";
        string s = v.ToString("0.0", Inv);
        if (s == "-0.0") s = "0.0";
        return sign && s != "0.0" && v > 0 ? "+" + s : s;
    }

    // FM's figure as it writes it: "12.4", "12,4", "57%"
    internal static double Figure(string s)
    {
        s = (s ?? "").Replace("%", "").Trim().Replace(',', '.');
        return double.TryParse(s, System.Globalization.NumberStyles.Float, Inv, out double d) ? d : double.NaN;
    }

    // Are FM's figures those of this table's teams? One team more says they are of other rounds too (a cup's with its qualifying rounds)
    internal static bool SameTeams(IEnumerable<string> table, IEnumerable<string> figures)
    {
        var t = table.ToHashSet(); var f = figures.ToHashSet();
        return f.Count > 0 && f.IsSubsetOf(t) && f.Count * 2 >= t.Count;
    }

    // FM's number for the stage whose figures are wanted, by the name of the stage; -2 none. All of the competition's (-1) only where it has no
    // more than the one stage
    internal static int StageFor(string name, IReadOnlyList<(string Name, int Index)> all)
    {
        var some = all.Where(s => s.Index >= 0).ToList();
        if (some.Count == 0) return -1;
        if (some.Count == 1) return some[0].Index;
        var hit = some.Where(s => name != "" && s.Name == name).ToList();
        return hit.Count == 1 ? hit[0].Index : -2;
    }

    // The last five results, oldest first. FM's list has a cup's qualifying matches too, and its order is not known for certain: with five or
    // fewer played, the end of it that makes up the table's own won, drawn and lost is taken
    internal static string Last(string all, int won, int drawn, int lost)
    {
        int n = won + drawn + lost;
        bool Is(string s) => s.Count(c => c == 'W') == won && s.Count(c => c == 'D') == drawn && s.Count(c => c == 'L') == lost;
        if (n == 0) return "";
        if (all.Length > n && n <= 5)
        {
            string end = all.Substring(all.Length - n), start = all.Substring(0, n);
            if (Is(end)) return end;
            if (Is(start)) return new string(start.Reverse().ToArray());
        }
        return all.Length > 5 ? all.Substring(all.Length - 5) : all;
    }

    // Where each column stands, on a table as wide as drawn. Without a team's figures the others share the room
    internal sealed class Columns { public float Name, NameW, Fate, Nation, Pld, W, D, L, For, Ag, Gd, Pts, Form, Bar, Xg, Xga, Xgd, Ball, Step, Last, Next; }
    internal static Columns Where(TableFacts t, float w)
    {
        float k = w / DrawnW;
        if (t.Near && !t.Data)
        {
            bool kept = t.F.Table.Any(r => r.Fate != ""); float to = (t.Nations ? 314 : 404) * k;
            return new Columns
            {
                Name = 106, Fate = to - 30, NameW = to - 106 - (kept ? 34 : 0), Nation = 318 * k, Pld = 412 * k, W = 456 * k, D = 500 * k, L = 544 * k, For = 592 * k, Ag = 640 * k, Gd = 690 * k, Pts = 752 * k,
                Form = 822 * k, Step = 36, Last = 960 * k, Next = 1194 * k,
            };
        }
        float from = t.Nations ? 430 : 400, wide = t.Data ? 1 : 1.5f;
        float X(float x) => (from + (x - 430) * wide) * k;
        bool fate = t.F.Table.Any(r => r.Fate != "");
        float nation = 330 * k, end = (t.Nations ? 326 : from - 10) * k;
        return new Columns
        {
            Name = 106, Fate = end - 30, NameW = end - 106 - (fate ? 34 : 0), Nation = nation,
            Pld = X(430), W = X(480), D = X(525), L = X(570), For = X(625), Ag = X(675), Gd = X(728), Pts = X(790), Form = X(850), Step = 36,
            Bar = 1036 * k, Xg = 1050 * k, Xga = 1131 * k, Xgd = 1208 * k, Ball = 1290 * k,
        };
    }

    // The part under FM's drop-downs. Every row is a tile of its own: a late answer makes one row again, not the table
    internal static Bx Table(TableFacts t, float w, float h, TableLook v = null)
    {
        var f = t.F;
        var page = new Bx { W = w, H = h };
        if (f.Table.Count == 0) return page;
        var c = Where(t, w); var own = Own(t, v, w); var ranks = own == null ? null : Ranks(t, own);
        var top = page.Add(new Bx { Key = "heads", W = w, H = Heads });
        void Head(float x, float cw, string s, sbyte align = 1) => T(top, x, 5, cw, s, 12, Mute, false, align);
        float nameX = own?.Find(q => q.C.Key == First_).X ?? c.Name, nameW = own?.Find(q => q.C.Key == First_).W ?? c.NameW; if (v != null) Hears(top, v, 0, -1);
        Head(16, 40, "Pos", -1); if (own != null) { OwnHeads(top, own); goto rows; }
        if (v != null) OwnGrounds(top, t, c, w);
        Head(c.Name, 100, "Team", -1);
        if (t.Nations) Head(c.Nation, 70, "Nation", -1);
        foreach (var (x, s) in new[] { (c.Pld, "Pld"), (c.W, "W"), (c.D, "D"), (c.L, "L"), (c.For, "For"), (c.Ag, "Ag"), (c.Gd + 4, "GD"), (c.Pts, "Pts") }) Head(x - 4, c.Step + 4, s);
        if (t.Form) Head(c.Form, 60, "Form", -1);
        if (t.Data) foreach (var (x, s) in new[] { (c.Xg, "xG"), (c.Xga, "xG against"), (c.Xgd, "xG diff."), (c.Ball, "Possession") }) Head(x - 30, 86, s);
        bool near = t.Near && !t.Data;
        if (near)
        {
            Head(c.Last, 100, "Last match", -1); Head(c.Next, 100, "Next match", -1);
            foreach (float x in new[] { c.Last, c.Next }) top.Add(new Bx { X = x - 14, Y = 4, W = 1, H = Heads - 4, Fill = Edge });
        }
    rows:
        int n = f.Table.Count;
        float row = RowOf(t, h);
        var by = t.Data ? new[] { f.Table.Select(r => r.Xg).ToArray(), f.Table.Select(r => r.Xga).ToArray(), f.Table.Select(Diff).ToArray(), f.Table.Select(r => r.Ball).ToArray() } : null;
        for (int i = 0; i < n; i++) { var b = page.Add(new Bx { Key = "row" + i, Y = Heads + i * row, W = w, H = row }); Row(b, t, f.Table[i], c, i, row, n, by, own, ranks); if (v != null) Hears(b, v, nameX, nameW); }
        if (t.Data && own == null) top.Add(new Bx { X = c.Bar, Y = 4, W = 1, H = Heads - 4, Fill = Edge });
        var key = page.Add(new Bx { Key = "key", Y = h - Key, W = w, H = Key });
        float used = v == null ? 0 : ColButton(key, w, v); if (used > 0) Hair(key, w - used, 0, used, 0.12f);
        Legend(key, f, 0, w - used, Key);
        if (v != null && ColMenu(t, v, w, h) is { } menu) page.Add(menu);
        return page;
    }

    private static void Row(Bx b, TableFacts t, CompRow r, Columns c, int i, float row, int n, double[][] by, List<ColAt> own, Dictionary<string, double[]> ranks)
    {
        float z = Math.Min(n < 25 ? 14 : 13, row * 0.66f), badge = Math.Min(n < 25 ? 22 : 17, row - 3), mid = row / 2;
        if (r.Ours) { b.Fill = UsMark; b.FillA = UsWash; }
        if (i > 0) Hair(b, 0, 0, b.W, 0.06f);
        if (ZoneInk(r.Zone) is { } zone) b.Add(new Bx { W = 4, H = row, Fill = zone });
        At(b, 16, mid, 30, r.Pos > 0 ? r.Pos.ToString(Inv) : "", z, White, true);
        Moved(b, 51, mid, r.Move);
        Badge(b, 76, mid, badge, r.Team);
        if (own != null) { OwnCells(b, t, r, own, row, z, badge, n, ranks); return; }
        Club(b, c.Name, mid, c.NameW, r.Team, Math.Min(z + 1, row * 0.7f), r.Ours);
        if (r.Fate != "") At(b, c.Fate, mid, 28, r.Fate, 12, Soft, true, 1);
        if (t.Nations) Country(b, r, c.Nation, mid, row, z);
        void Cell(float x, float w, string s, uint ink, bool bold = false, float size = 0) { if (s != "") At(b, x, mid, w, s, size > 0 ? size : z, ink, bold, 1); }
        Cell(c.Pld, c.Step, r.Played, Num); Cell(c.W, c.Step, r.Won, Num); Cell(c.D, c.Step, r.Drawn, Num); Cell(c.L, c.Step, r.Lost, Num); Cell(c.For, c.Step, r.For, Num); Cell(c.Ag, c.Step, r.Against, Num);
        Cell(c.Gd, c.Step + 4, Signed(r.Diff), r.Diff is "" or "0" ? Soft : r.Diff[0] == '-' ? Down : Up);
        Cell(c.Pts, c.Step, r.Points, White, true, Math.Min(z + 2, row * 0.72f));
        if (t.Form) Results(b, r, c.Form, mid, row, n);
        if (t.Near && !t.Data)
        {
            foreach (float x in new[] { c.Last, c.Next }) b.Add(new Bx { X = x - 14, W = 1, H = row, Fill = Edge });
            Was(b, t, r, c.Last, c.Next - 24 - c.Last, mid, row, z, badge); Coming(b, t, r, c.Next, b.W - 14 - c.Next, mid, z, badge);
        }
        if (by == null) return;
        b.Add(new Bx { X = c.Bar, W = 1, H = row, Fill = Edge });
        Cell(c.Xg, 56, One(r.Xg), Heat(r.Xg, by[0], false), true);
        Cell(c.Xga, 56, One(r.Xga), Heat(r.Xga, by[1], true), true);
        Cell(c.Xgd, 56, One(Diff(r), true), Heat(Diff(r), by[2], false), true);
        Cell(c.Ball, 56, double.IsNaN(r.Ball) ? "-" : r.Ball.ToString("0", Inv) + "%", Heat(r.Ball, by[3], false), true);
    }

    private static void Country(Bx b, CompRow r, float x, float mid, float row, float z)
    {
        if (r.Code == "") return;
        if (r.Nation.Ref != null) Badge(b, x, mid, Math.Min(16, row - 4), r.Nation);
        At(b, x + 22, mid, 44, r.Code, Math.Min(12.5f, z), Soft);
    }
    private static void Results(Bx b, CompRow r, float x, float mid, float row, int n)
    {
        float d = n < 25 ? 20 : 17, dh = Math.Min(d - 1, row - 3);
        for (int k = 0; k < r.Form.Length && k < 5; k++)
            Result(b, x + k * (d + 4), mid - dh / 2, d, r.Form[k] switch { 'W' => 1, 'L' => -1, _ => 0 }, dh);
    }
    private static void Was(Bx b, TableFacts t, CompRow r, float x, float w, float mid, float row, float z, float badge)
    {
        if (Match(t.F, r.Team, true) is not { } was) return;
        bool home = was.Home.Name == r.Team.Name;
        MatchLinkRule.Score(b, x, mid, 40, Math.Min(24, row - 2), Theirs(was.Score, home), was.Link, z, White, true, -1);
        Against(b, t, x + 42, home ? was.Away : was.Home, home, w - 42, mid, z, badge);
    }
    private static void Coming(Bx b, TableFacts t, CompRow r, float x, float w, float mid, float z, float badge)
    {
        if (Match(t.F, r.Team, false) is { } next) { bool home = next.Home.Name == r.Team.Name; Against(b, t, x, home ? next.Away : next.Home, home, w, mid, z, badge); }
    }
    private static void Against(Bx b, TableFacts t, float x, Named who, bool home, float w, float mid, float z, float badge)
    {
        w = Math.Min(w, 184);
        Badge(b, x, mid, badge, who);
        Club(b, x + 24, mid, w - 24 - 20, who, z, t.F.IsUs(who), -1, Num);
        At(b, x + w - 16, mid, 16, home ? "H" : "A", 11.5f, Mute, false, 0);
    }

    // A team's latest match, or its next
    internal static CompGame Match(CompFacts f, Named team, bool over)
    {
        CompGame hit = null; int at = 0;
        foreach (var g in f.Games)
        {
            if (g.Over != over || g.Day == "" || !g.Home.Is || !g.Away.Is || g.Home.Name != team.Name && g.Away.Name != team.Name) continue;
            int day = Days(g.Day);
            if (hit == null || (over ? day > at : day < at)) { hit = g; at = day; }
        }
        return hit;
    }
    // Do the matches say enough to give them columns: the next or the last one of at least two teams in three
    internal static bool Nears(CompFacts f)
    {
        var all = f.Table.Where(r => r.Team.Is).ToList();
        return all.Count > 0 && new[] { true, false }.Any(over => all.Count(r => Match(f, r.Team, over) != null) * 3 >= all.Count * 2);
    }
    // "3 - 1" as the away side has it: "1 - 3"
    private static string Theirs(string score, bool home) { var p = (score ?? "").Split(" - "); return home || p.Length != 2 ? Or(score) : p[1] + " - " + p[0]; }

    // ---- the matches beside it -------------------------------------------------------------------------------------------------------------------

    // The next round to be played, or the last one that was: from its first match on (or its last one back) as long as the next is of the same
    // round and no more than Apart days away. What has been put off for weeks is not of it
    internal const int Apart = 3;
    internal static List<CompGame> Round(IEnumerable<CompGame> games, bool over)
    {
        var all = games.Where(g => g.Over == over && g.Home.Is && g.Away.Is && g.Day != "").OrderBy(g => ClubRead.DayNumber(g.Day)).ThenBy(g => g.Time, StringComparer.Ordinal).ToList();
        if (over) all.Reverse();
        var o = new List<CompGame>();
        foreach (var g in all)
        {
            if (o.Count > 0 && (g.No > 0 && o[0].No > 0 ? g.No != o[0].No : g.Round != o[0].Round)) continue;
            if (o.Count > 0 && Math.Abs(Days(g.Day) - Days(o[^1].Day)) > Apart) break;
            o.Add(g);
        }
        if (over) o.Reverse();
        return o;
    }

    // Days since the first of all, to tell how far two are apart; 0: no day
    internal static int Days(string day)
    {
        var (y, m, d) = TransferPlan.DateOf(day);
        try { return y == 0 ? 0 : (int)(new DateTime(y, m, d) - DateTime.MinValue).TotalDays; } catch { return 0; }
    }
    private static readonly string[] Week = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
    internal static string Weekday(string day)
    {
        var (y, m, d) = TransferPlan.DateOf(day);
        try { return y == 0 ? "" : Week[(int)new DateTime(y, m, d).DayOfWeek]; } catch { return ""; }
    }
    // "Matchday 8, 7 to 9 Oct"; "Tue 18 Oct"
    internal static string When(IReadOnlyList<CompGame> g)
    {
        if (g.Count == 0) return "";
        string a = Date(g[0].Day), b = Date(g[^1].Day), no = g[0].No > 0 ? $"Matchday {g[0].No}, " : "";
        if (a == b || b == "") return no + (Weekday(g[0].Day) + " " + a).Trim();
        string[] p = a.Split(' '), q = b.Split(' ');
        return no + (p.Length == 2 && q.Length == 2 && p[1] == q[1] ? p[0] : a) + " to " + b;
    }

    internal static Bx Lists(TableFacts t, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float one = (float)Math.Round((h - 12) / 2);
        List(page, t, "fixtures", 0, w, one, "Fixtures", false);
        List(page, t, "results", one + 12, w, h - one - 12, "Results", true);
        return page;
    }

    private static void List(Bx page, TableFacts t, string key, float y, float w, float h, string title, bool over)
    {
        var f = t.F; var games = Round(f.Games, over);
        var b = TileAt(page, key, 0, y, w, h, title, t.Fixtures ? "go:fixtures" : null);
        float iw = w - 2, room = h - 2 - HeadH - 12;
        if (games.Count == 0) { if (f.GamesIn) None(b, w, HeadH + room / 2, over ? "No match played yet" : "No fixture scheduled"); return; }
        At(b, iw - 14 - 300, 19, 300, When(games), 13, Soft, false, 1);
        bool days = games.Any(g => g.Day != games[0].Day);
        // a round of more matches than can be read: yours is always among those shown
        int most = Math.Max(1, (int)(room / 19));
        if (games.Count > most)
        {
            var mine = games.FirstOrDefault(g => f.IsUs(g.Home) || f.IsUs(g.Away));
            games = games.Take(most).ToList();
            if (mine != null && !games.Contains(mine)) games[^1] = mine;
        }
        float row = Math.Min(38, room / games.Count), z = Math.Min(14, row * 0.66f), d = Math.Min(22, row - 3), m = (iw - 24) / 2;
        for (int i = 0; i < games.Count; i++)
        {
            var g = games[i];
            var r = b.Add(new Bx { X = 12, Y = HeadH + 6 + i * row, W = iw - 24, H = row, TipTitle = $"{g.Home.Name} v {g.Away.Name}", Tip = new() { (g.Over ? "Played" : "Kick-off", string.Join(", ", new[] { (Weekday(g.Day) + " " + Date(g.Day)).Trim(), g.Over ? "" : g.Time }.Where(s => s != ""))) } });
            if (i > 0) Hair(r, 0, 0, iw - 24, 0.06f);
            Club(r, 0, row / 2, m - 78, g.Home, z, f.IsUs(g.Home), 1);
            Badge(r, m - 68 + (22 - d) / 2, row / 2, d, g.Home);
            MatchLinkRule.Score(r, m - 43, row / 2, 86, Math.Min(26, row - 2), over ? Or(g.Score) : ((days ? Weekday(g.Day) + " " : "") + g.Time).Trim(), g.Link, over ? z : Math.Min(z, 13.5f), White);
            Badge(r, m + 46 + (22 - d) / 2, row / 2, d, g.Away);
            Club(r, m + 78, row / 2, m - 78, g.Away, z, f.IsUs(g.Away));
        }
    }
}
