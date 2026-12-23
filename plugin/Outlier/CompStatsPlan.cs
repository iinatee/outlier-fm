using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.CompStatsRule;
using static Outlier.Sheet;

namespace Outlier;

// A competition's Stats pages as drawn (CompStatsRule has the why): Teams, Players, All figures. What stands where, for any size from 21:9 up. No Unity or
// FM types here (tests: CompStatsTests.cs; pictures: tools/club-preview, names beginning "stats-").

// What is chosen on the page: kept for the session, whichever competition is opened
internal sealed class CsPick
{
    public int Page;                           // 0 teams, 1 players, 2 all figures
    public bool ByXg; public string Play = "", Boxes = "", Graph = "";
    public string Pos = ""; public int Minutes = 1; public bool Total;   // Minutes: 0 anybody, 1 a third of the games or more, 2 half
    public bool FigTeams; public string Tab = Attack, Sort = ""; public bool Up;
    public string Menu = "";                   // the drop-down that is open: "minutes", "stage"
}

internal sealed class CsFacts
{
    public Named Comp = new() { Kind = 2 };
    public readonly List<CsTeam> Teams = new(); public readonly List<CsPlayer> Players = new();
    public CsBook TeamBook = new(), ManBook = new();
    public bool Table;                         // the teams have places and points of this stage
    public bool TeamsIn, PlayersIn, Settled;   // FM has said which there are; Settled: nothing more is coming
    public readonly HashSet<string> TeamGot = new(), ManGot = new();   // figures that are in
    public readonly List<(string Name, int Index)> Stages = new(); public int Stage;
    public bool Has(bool teams, string key) => key == "tck+int" ? Has(false, "tck") && Has(false, "int")
        : key == "conv" && !Book(teams).Has(key) ? Has(teams, "goals") && Has(teams, "shots") : key == "sotp" && !Book(teams).Has(key) ? Has(teams, "sot") && Has(teams, "shots")
        : Book(teams).Has(key) || teams && Sums(key) && ManBook.Has(key);
    public CsBook Book(bool teams) => teams ? TeamBook : ManBook;
    public bool Timed => ClocksIn(ManBook).Length > 0 && (Players.Count == 0 || Players.Any(p => p.Minutes > 0));
}

internal static class CompStatsPlan
{
    internal const float MinW = 1980, MinH = 760, Left = 14, Right = 16, Top = 60, Low = 12, Gap = 12, FootH = 34, HeadsH = 62;
    internal const uint OurTeam = 0xEE6A35, OurMan = 0xF2E30F, Dot = 0xFFE252, For = 0x3F97F0, Against = 0xD9772B, Bar_ = 0x5F7895, On = 0x33475F, Under = 0xE9C31B;
    internal const int OneTable = 24, Most = 48;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;

    internal static readonly CsFig TackInt = new() { Key = "tck+int", Name = "Tackles and interceptions", Long = "Tackles won and interceptions" };
    internal static CsFig Fig(CsFacts f, bool teams, string key) => key == "tck+int" ? TackInt : f.Book(teams).Figs.TryGetValue(key, out var g) ? g : Of(key);

    // ---- graphs: which figures, in which order the first that FM has is taken -------------------------------------------------------------------------------------

    internal sealed class Pair { public string Tab, X, Y, XName, YName; public bool Diag, Totals, Up; public string[] Corners = { "", "", "", "" }; }   // Up: less of Y is at the top. Corners: top left, top right, bottom left, bottom right
    private static Pair G(string tab, string x, string y, string xn, string yn, params string[] corners) => new() { Tab = tab, X = x, Y = y, XName = xn, YName = yn, Corners = corners.Length == 4 ? corners : new[] { "", "", "", "" } };

    internal static readonly Pair[] Plays_ =
    {
        new() { Tab = "Territory and press", X = "f3", Y = "ppda", Up = true, XName = "Passes in the final third per game", YName = "Presses harder (fewer passes let through per tackle, interception or foul)", Corners = new[] { "Presses, pinned back", "Presses, high up the pitch", "Stands off, pinned back", "Stands off, high up the pitch" } },
        G("Possession", "poss", "won", "Possession", "Possession won per game", "Wins it back often", "Keeps it, wins it back", "Lets them have it", "Keeps it"),
        G("Passing", "pass", "passp", "Passes per game", "Passes completed", "Few passes, safe ones", "Many passes, safe ones", "Few passes, many lost", "Many passes, many lost"),
        G("Going forward", "prog", "kp", "Progressive passes per game", "Key passes per game", "Few forward, many to a shot", "Forward and to a shot", "Little of either", "Forward, few to a shot"),
        G("In the air", "headp", "head", "Headers won, share of all", "Headers won per game", "In the air often", "Strong in the air", "Seldom in the air", "Seldom, but wins them"),
    };
    internal static readonly Pair[] Boxes_ =
    {
        G("Finishing and saving", "=fin", "=sav", "Goals scored above expected", "Goals kept out above expected", "Wasteful, well kept", "Clinical, well kept", "Wasteful, leaky", "Clinical, leaky"),
        G("Shots", "shots", "=xgs", "Shots per game", "Expected goals per shot", "Few shots, good ones", "Many shots, good ones", "Few shots, poor ones", "Many shots, poor ones"),
        new() { Tab = "Discipline", X = "foul", Y = "yel", Up = true, XName = "Fouls per game", YName = "Fewer yellow cards per game", Corners = new[] { "Few fouls, few cards", "Many fouls, few cards", "Few fouls, many cards", "Many fouls, many cards" } },
        new() { Tab = "Discipline", X = "red", Y = "yel", Up = true, XName = "Red cards per game", YName = "Fewer yellow cards per game", Corners = new[] { "", "", "", "" } },
    };
    internal static readonly Pair[] Graphs =
    {
        new() { Tab = "Finishing", X = "xg", Y = "goals", Diag = true, Totals = true, XName = "Expected goals", YName = "Goals", Corners = new[] { "Scoring more than the chances", "", "", "Scoring fewer" } },
        G("Creating", "kp", "xa", "Key passes", "Expected assists", "Few, but good ones", "Many, and good ones", "", "Many, from far out"),
        G("Passing", "passp", "prog", "Passes completed", "Progressive passes", "Forward, at a risk", "Forward and safe", "", "Safe"),
        G("Winning it back", "tck+int", "won", "Tackles won and interceptions", "Possession won"), G("Winning it back", "tck", "won", "Tackles won", "Possession won"), G("Winning it back", "tck", "int", "Tackles won", "Interceptions"),
        G("In the air", "headp", "head", "Headers won, share of all", "Headers won", "Often, but loses many", "Strong in the air", "", "Seldom, but wins them"),
        G("Keepers", "savep", "xgp", "Saves, share of the shots on target", "Goals kept out above expected"), G("Keepers", "savep", "conc", "Saves, share of the shots on target", "Goals conceded"), G("Keepers", "conc", "cs", "Goals conceded", "Clean sheets"),
    };
    private static bool There(CsFacts f, bool teams, string k) => k switch { "=fin" => f.Has(teams, "goals") && f.Has(teams, "xg"), "=sav" => f.Has(teams, "conc") && f.Has(teams, "xga"), "=xgs" => f.Has(teams, "xg") && f.Has(teams, "shots"), _ => f.Has(teams, k) };
    internal static List<Pair> Offered(CsFacts f, bool teams, Pair[] all) => all.Where(p => There(f, teams, p.X) && There(f, teams, p.Y)).GroupBy(p => p.Tab).Select(g => g.First()).ToList();
    internal static Pair Chosen(CsFacts f, bool teams, Pair[] all, string tab) { var l = Offered(f, teams, all); return l.FirstOrDefault(p => p.Tab == tab) ?? l.FirstOrDefault(); }

    // The figures a page needs of FM, the ones seen first first
    internal static IEnumerable<string> Parts(string k) => k switch { "=fin" => new[] { "goals", "xg" }, "=sav" => new[] { "conc", "xga" }, "=xgs" => new[] { "xg", "shots" }, "tck+int" => new[] { "tck", "int" }, _ => new[] { k } };
    internal static List<string> Needs(CsFacts f, CsPick v, bool teams)
    {
        IEnumerable<string> l = Array.Empty<string>();
        if (v.Page == 0 && teams) l = new[] { "xg", "xga", "goals", "conc" }.Concat(new[] { Chosen(f, true, Plays_, v.Play), Chosen(f, true, Boxes_, v.Boxes) }.Where(p => p != null).SelectMany(p => new[] { p.X, p.Y }));
        else if (v.Page == 1 && !teams) l = (Chosen(f, false, Graphs, v.Graph) is { } g ? new[] { g.X, g.Y } : Array.Empty<string>()).Concat(Lists(f).Select(x => x.Key));
        else if (v.Page == 2 && teams == v.FigTeams) l = Columns(f, v).Select(c => c.F.Key);
        return l.SelectMany(Parts).SelectMany(k => k == "conv" && !f.Book(teams).Has(k) ? new[] { "goals", "shots" } : k == "sotp" && !f.Book(teams).Has(k) ? new[] { "sot", "shots" } : new[] { k }).Distinct().ToList();
    }

    // ---- from FM's answers -------------------------------------------------------------------------------------------------------------------------------------------------------

    // "17.42", "67%", "1,204", "10.4km"
    internal static double Number(string s)
    {
        var m = System.Text.RegularExpressions.Regex.Match((s ?? "").Replace('\u2212', '-').Replace(",", ""), @"^\s*(-?\d+(\.\d+)?)\s*(%|km|mi|m)?\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success ? double.Parse(m.Groups[1].Value, Inv) : double.NaN;
    }
    // What FM's plain numbers are to be multiplied by to be what it writes: 1, or 100 where a share is one of 1. NaN: neither, so they are not the same thing
    internal static double Unit(IReadOnlyList<(double Text, double Plain)> pairs)
    {
        var l = pairs.Where(p => !double.IsNaN(p.Text) && Math.Abs(p.Plain) > 1e-9 && Math.Abs(p.Text) > 1e-9).ToList();
        if (l.Count == 0) return 1;
        bool By(double k) => l.All(p => Math.Abs(p.Plain * k - p.Text) <= Math.Max(0.51, Math.Abs(p.Text) * 0.02));
        bool Close(double k) => l.All(p => Math.Abs(p.Plain * k / p.Text - 1) < 0.5);
        return By(1) && (Close(1) || !By(100)) ? 1 : By(100) ? 100 : double.NaN;
    }
    // The stage shown first, by FM's number: the one with the table, the only one, else all of them
    internal static int StageOf(IReadOnlyList<(string Name, int Index)> stages, string current, bool table)
    {
        if (table) foreach (var s in stages) if (s.Name == current && s.Index != -1) return s.Index;
        return stages.Count == 1 ? stages[0].Index : -1;
    }
    // The table's places, points and games to the teams of the same names. False: it is not these teams' table (a cup's qualifying rounds are among them)
    internal static bool Join(CsFacts f, List<CompRow> table)
    {
        var by = table.Where(r => r.Team.Is).GroupBy(r => r.Team.Name).ToDictionary(g => g.Key, g => g.First());
        if (by.Count < 2 || f.Teams.Count < 2 || !CompTablePlan.SameTeams(by.Keys, f.Teams.Select(t => t.Who.Name))) return false;
        foreach (var t in f.Teams)
        {
            var r = by[t.Who.Name];
            t.Pos = r.Pos; t.Points = Number(r.Points); t.Games = Number(r.Played);
            if (!double.IsNaN(Number(r.For)) && !t.V.ContainsKey("goals")) t.V["goals"] = Number(r.For);
            if (!double.IsNaN(Number(r.Against)) && !t.V.ContainsKey("conc")) t.V["conc"] = Number(r.Against);
        }
        return f.Teams.All(t => t.Pos > 0);
    }
    // Teams' figures FM has of their players only
    internal static void Sum(CsFacts f)
    {
        foreach (string k in f.ManGot.Where(k => Sums(k) && !f.TeamBook.Has(k)))
        {
            var by = f.Players.Where(p => p.Team != null).GroupBy(p => p.Team).ToDictionary(g => g.Key, g => g.Select(p => Total(p, k)).Where(v => !double.IsNaN(v)).DefaultIfEmpty(double.NaN).Sum());
            foreach (var t in f.Teams) if (by.TryGetValue(t, out double v)) t.V[k] = v;
            f.TeamGot.Add(k);
        }
    }

    // ---- the page -----------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Build(CsFacts f, CsPick v, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float top = Top, high = h - Top - Low, wide = w - Left - Right;
        Bar(page, f, v, w);
        if (v.Page == 0)
        {
            bool two = f.Teams.Count > OneTable;
            float a = (float)Math.Round(wide * (two ? 0.655f : 0.497f)), x = Left + a + Gap, b = wide - a - Gap, half = (float)Math.Floor((high - Gap) / 2);
            Results(page, f, v, Left, top, a, high, two);
            Map(page, f, "play", "How they play", Plays_, v.Play, x, top, b, half);
            Map(page, f, "boxes", "Both boxes", Boxes_, v.Boxes, x, top + half + Gap, b, high - half - Gap);
        }
        else if (v.Page == 1)
        {
            float a = (float)Math.Round(wide * 0.4626f);
            var men = Men(f, v);
            Graph(page, f, v, men, Left, top, a, high);
            Leaders(page, f, v, men, Left + a + Gap, top, wide - a - Gap, high);
        }
        else Figures(page, f, v, Left, top, wide, high);
        Menu(page, f, v, w, h);
        return page;
    }

    internal static List<CsPlayer> Men(CsFacts f, CsPick v)
    {
        double most = f.Players.Where(p => !double.IsNaN(p.Minutes)).Select(p => p.Minutes).DefaultIfEmpty(0).Max();
        bool timed = f.Timed;
        if (!f.PlayersIn) return new();
        return f.Players.Where(p => p.Who.Is && (v.Pos == "" || p.Pos == v.Pos) && (!timed || Plays(p, v.Minutes, most))).ToList();
    }

    // ---- the bar over it ------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static string Games(CsFacts f)
    {
        var g = f.Teams.Where(t => t.Games > 0).Select(t => (int)t.Games).ToList();
        if (g.Count == 0) return "";
        int lo = g.Min(), hi = g.Max();
        return lo == hi ? $"{lo} {(lo == 1 ? "game" : "games")} each" : hi == lo + 1 ? $"{lo} or {hi} games each" : $"{lo} to {hi} games each";
    }
    internal static string Caption(CsFacts f, CsPick v)
    {
        string name = f.Comp.Is ? f.Comp.Name + " only" : "This competition only", games = v.Page == 0 ? Games(f) : "";
        var g = f.Teams.Where(t => t.Games > 0).Select(t => t.Games).ToList();
        if (v.Page == 0 && g.Count > 0 && g.Average() < 4) return $"{name}. {games}: too few to judge a team by, so read it as what has happened";
        string what = v.Page == 1 && f.Timed ? ", " + (v.Total ? "totals" : "per 90 minutes") : "";
        return name + ", this season" + (games == "" ? "" : ", " + games) + what;
    }
    private static readonly string[] MinSaid = { "Anybody", "A third or more", "Half or more" };

    private static float Seg(Bx t, float x, IReadOnlyList<(string Text, bool On, string Do)> all, float pad, float size)
    {
        float[] ws = all.Select(a => Wide(a.Text, size, true) + pad * 2).ToArray();
        float sum = ws.Sum(), at = 0;
        var b = t.Add(new Bx { X = x, Y = 0, W = sum + 2, H = 36, Fill = Tile, Edge = Edge, Round = 6 });
        for (int i = 0; i < ws.Length; i++)
        {
            var (s, on, act) = all[i];
            var c = b.Add(new Bx { X = at, W = ws[i], H = 34, Do = on ? null : act, Lit = !on });
            if (on) { c.Fill = On; c.Round = 5; }
            if (i > 0) b.Add(new Bx { X = at, W = 1, H = 34, Fill = 0x2A3543 });
            c.Add(new Bx { W = ws[i], H = 34, Text = s, Size = size, Ink = on ? White : Soft, Bold = on, Align = 0 });
            at += ws[i];
        }
        return x + sum + 2;
    }
    private static float SegW(IEnumerable<string> all, float pad, float size) => all.Sum(s => Wide(s, size, true) + pad * 2) + 2;

    private static float DropW(string k, string v) => Free(k, 13) + Free(v, 13) + 12 + 8 + 10 + 12 + 12;
    private static void Drop(Bx t, float x, string k, string v, string act)
    {
        float w = DropW(k, v), a = Free(k, 13), b = Free(v, 13);
        var d = t.Add(new Bx { X = x, W = w, H = 36, Fill = Bar_1, Edge = Edge, Round = 6, Do = act, Lit = true });
        d.Add(new Bx { X = 12, W = a, H = 34, Text = k, Size = 13, Ink = Soft });
        d.Add(new Bx { X = 12 + a + 8, W = b, H = 34, Text = v, Size = 13, Ink = White, Bold = true });
        d.Add(new Bx { X = w - 26, Y = 13, W = 12, H = 8, Draw = p => p.Path(new float[] { 1, 1, 6, 6, 11, 1 }, 0xC9D2DC, 1, 1.8f) });
    }
    private const uint Bar_1 = 0x1E2733;

    private static float _menuX, _menuW;
    private static void Bar(Bx page, CsFacts f, CsPick v, float w)
    {
        float W = w - Left - Right;
        var t = page.Add(new Bx { Key = "bar", X = Left, Y = 12, W = W, H = 36 });
        float x = Seg(t, 0, new[] { "Teams", "Players", "All figures" }.Select((s, i) => (s, v.Page == i, "page:" + i)).ToList(), 16, 13.5f) + 14, r = W;
        if (v.Page == 2) x = Seg(t, x, new[] { ("Players", !v.FigTeams, "of:men"), ("Teams", v.FigTeams, "of:teams") }, 16, 13.5f) + 14;
        bool men = v.Page == 1 || v.Page == 2 && !v.FigTeams;
        _menuW = 0;
        if (v.Page == 1 && f.Timed)
        {
            r -= SegW(new[] { "Per 90", "Total" }, 13, 12.75f);
            Seg(t, r, new[] { ("Per 90", !v.Total, "total:0"), ("Total", v.Total, "total:1") }, 13, 12.75f);
            r -= 14;
        }
        if (men && f.Timed)
        {
            float dw = DropW("Minutes", MinSaid[v.Minutes]);
            r -= dw; Drop(t, r, "Minutes", MinSaid[v.Minutes], v.Menu == "minutes" ? "menu:" : "menu:minutes");
            if (v.Menu == "minutes") { _menuX = Left + r; _menuW = dw; }
            r -= 14;
        }
        if (f.Stages.Count > 1)
        {
            string s = f.Stages[Math.Clamp(f.Stage, 0, f.Stages.Count - 1)].Name; if (Wide(s, 13, true) > 260) s = ReportPlan.Within(s, 13, 260, 1, true);
            float dw = DropW("Stage", s);
            r -= dw; Drop(t, r, "Stage", s, v.Menu == "stage" ? "menu:" : "menu:stage");
            if (v.Menu == "stage") { _menuX = Left + r; _menuW = dw; }
            r -= 14;
        }
        if (men)
        {
            var all = new[] { "" }.Concat(Places).ToList();
            r -= SegW(all.Select(p => p == "" ? "All" : p), 12, 12.75f);
            Seg(t, r, all.Select(p => (p == "" ? "All" : p, v.Pos == p, "pos:" + p)).ToList(), 12, 12.75f);
            r -= 14;
        }
        string cap = Caption(f, v);
        if (Wide(cap, 12.75f) > r - x) cap = cap.Contains(". ") ? cap.Substring(0, cap.IndexOf(':')) : cap;
        if (Wide(cap, 12.75f) > r - x) cap = f.Comp.Name + " only";
        if (r - x > 40) t.Add(new Bx { X = x, W = r - x, H = 36, Text = Wide(cap, 12.75f) > r - x ? "This competition only" : cap, Size = 12.75f, Ink = Mute });
    }

    // An open drop-down: over the page, with the rest of the page to press it away
    private static void Menu(Bx page, CsFacts f, CsPick v, float w, float h)
    {
        if (v.Menu == "" || _menuW <= 0) return;
        var rows = v.Menu == "minutes" ? MinSaid.Select((s, i) => (s, i == v.Minutes, "min:" + i)).ToList() : f.Stages.Select((s, i) => (s.Name, i == f.Stage, "stage:" + i)).ToList();
        float mw = Math.Max(_menuW, rows.Max(r => Wide(r.Item1, 13, true)) + 40), x = Math.Min(_menuX, w - Right - mw);
        var all = page.Add(new Bx { Key = "menu", W = w, H = h, Do = "menu:" });
        float mh = Math.Min(rows.Count * 34 + 12, h - 80);
        var m = all.Add(new Bx { X = x, Y = 52, W = mw, H = mh, Fill = 0x1B2531, Edge = Edge, Round = 6 });
        var into = rows.Count * 34 + 12 > mh + 0.5f ? m.Add(new Bx { W = mw - 2, H = mh - 2, Scrolls = true }) : m;
        for (int i = 0; i < rows.Count; i++)
        {
            var (s, on, act) = rows[i];
            var r = into.Add(new Bx { X = 4, Y = 5 + i * 34, W = mw - 10, H = 34, Do = act, Lit = true, Round = 4 });
            if (on) r.Fill = On;
            r.Add(new Bx { X = 12, W = mw - 34, H = 34, Text = s, Size = 13, Ink = on ? White : Txt, Bold = on });
        }
    }

    // What a click does to what is chosen; false: nothing of the page's (another stage is the reading's to change)
    internal static bool Press(CsFacts f, CsPick v, string what)
    {
        int c = what.IndexOf(':'); if (c < 0) return false;
        string k = what.Substring(0, c), a = what.Substring(c + 1); int n = int.TryParse(a, out int i) ? i : -1; bool menu = k == "menu";
        switch (k)
        {
            case "page": if (n is < 0 or > 2) return false; v.Page = n; break;
            case "of": v.FigTeams = a == "teams"; v.Sort = ""; v.Up = false; break;
            case "total": v.Total = n == 1; break;
            case "menu": v.Menu = a; break;
            case "min": if (n is < 0 or > 2) return false; v.Minutes = n; break;
            case "pos": v.Pos = a; break;
            case "order": v.ByXg = a == "xg"; break;
            case "play": v.Play = a; break;
            case "boxes": v.Boxes = a; break;
            case "graph": v.Graph = a; break;
            case "tab": v.Tab = a; v.Sort = ""; v.Up = false; break;
            case "sort": v.Up = Sorted(Columns(f, v), v)?.Id == a && !v.Up; v.Sort = a; break;
            case "list":
                if (Of(a == "tck+int" ? "tck" : a) is not { } g) return false;
                v.Page = 2; v.FigTeams = false; v.Up = false; v.Tab = Front.Contains(g.Key) ? Attack : g.Tab;
                var cols = Columns(f, v).Where(q => q.F.Key == g.Key).ToList();
                v.Sort = (cols.FirstOrDefault(q => q.Band == (v.Total ? 0 : 1)) ?? cols.FirstOrDefault())?.Id ?? "";
                break;
            default: return false;
        }
        if (!menu) v.Menu = "";
        return true;
    }

    private static void Tabs_(Bx t, float w, IEnumerable<(string Text, bool On, string Do)> tabs, string beside = "")
    {
        var l = tabs.ToList(); float head = beside == "" ? 0 : 16 + Wide(beside.ToUpperInvariant(), 15) * 0.82f + 12;
        while (l.Count > 1 && head + 10 + l.Sum(q => Wide(q.Text, 13, true) + 20) > w) l.RemoveAt(l.FindLastIndex(q => !q.On));
        float r = w - 10; foreach (var (s, on, act) in Enumerable.Reverse(l)) r = Tab(t, r, s, on, act, Under);
    }
    // A box for a text on one line, with room to spare: FM's own letters are not quite the ones measured
    private static float Free(string s, float size) => (float)Math.Ceiling(Wide(s, size, true)) + 4;
    private static void Say_(Bx t, float w, float y, string s) => t.Add(new Bx { X = 16, Y = y, W = w - 34, H = 24, Text = s, Size = 13, Ink = Mute, Align = 0 });
    private static void Key(Bx t, ref float x, float y, uint c, string s, bool round = false)
    {
        float tw = Free(s, 12.25f);
        t.Add(new Bx { X = x, Y = y + 5, W = 11, H = 11, Fill = c, Round = round ? 5.5f : 3 });
        t.Add(new Bx { X = x + 18, Y = y, W = tw, H = 21, Text = s, Size = 12.25f, Ink = Soft });
        x += 18 + tw + 14;
    }
    private static void Aside(Bx t, float right, float left, float y, string s)
    {
        float tw = Free(s, 12.25f);
        if (tw <= right - left) t.Add(new Bx { X = right - tw, Y = y, W = tw, H = 21, Text = s, Size = 12.25f, Ink = Soft, Align = 1 });
    }

    // ---- results against chances --------------------------------------------------------------------------------------------------------------------------------------------------

    private static string TeamName(Named n, float w, float size, bool bold)
    {
        float k = 1.06f;     // FM's text of a link is a little wider than a plain one
        return Wide(n.Name, size, bold) * k <= w || n.Brief == "" ? Wide(n.Name, size, bold) * k <= w ? n.Name : ReportPlan.Within(n.Name, size, w / k, 1, bold) : Wide(n.Brief, size, bold) * k <= w ? n.Brief : ReportPlan.Within(n.Brief, size, w / k, 1, bold);
    }

    private static void Results(Bx page, CsFacts f, CsPick v, float x, float y, float w, float h, bool two)
    {
        var t = TileAt(page, "results", x, y, w, h, "Results against chances");
        var place = ByChances(f.Teams.Where(q => q.Who.Is && q.Games != 0));
        if (place.Count < 2) { Say_(t, w, h / 2 - 12, f.Settled || f.TeamsIn && f.TeamGot.Contains("xg") && f.TeamGot.Contains("xga") ? "FM has no expected goals of this competition" : "Reading the teams"); return; }
        bool table = f.Table, byXg = v.ByXg || !table, each = f.Teams.All(q => !place.ContainsKey(q) || q.Games > 0);
        if (table) Tabs_(t, w - 2, new[] { ("Table order", !v.ByXg, "order:table"), ("xG order", v.ByXg, "order:xg") });
        string said = each ? "Per game" : "In all";
        float tabsW = table ? Wide("Table order", 13, true) + Wide("xG order", 13, true) + 60 : 16;
        t.Add(new Bx { X = w - 2 - tabsW - 90, Y = 0, W = 80, H = 37, Text = said, Size = 13, Ink = Soft, Align = 1 });

        // who has not played yet is in the table too, with nothing beside the name
        var rows = f.Teams.Where(q => q.Who.Is && (place.ContainsKey(q) || q.Games == 0)).OrderBy(q => byXg ? place.GetValueOrDefault(q, 999) : q.Pos).ThenBy(q => q.Pos).Take(Most).ToList();
        int cols = two ? 2 : 1, per = (rows.Count + cols - 1) / cols;
        double most = Math.Max(0.5, rows.Where(place.ContainsKey).Max(q => Math.Max(Get(q.V, "xg"), Get(q.V, "xga")) / (each ? q.Games : 1)));
        float cw = (w - 2) / cols, y0 = HeadH + 2, headH = 32, rh = Math.Min(44, (h - 2 - y0 - headH - FootH - 6) / Math.Max(per, 12));
        for (int k = 0; k < cols; k++)
        {
            float cx = k * cw, r = cx + cw - 14;
            if (k > 0) t.Add(new Bx { X = cx, Y = HeadH, W = 1, H = h - 2 - HeadH - FootH, Fill = Line, FillA = 0.12f });
            float gapW = !table ? 0 : two ? 44 : 104, plW = two || !table ? 0 : 92, dfW = 66, posW = 34, crest = 24, ptW = 40;
            float left = cx + 8, nameX = left + posW + 8 + crest + 8, nameW = two ? 158 : 188, ptX = nameX + nameW + 4;
            float barX = ptX + ptW + 10, gapX = r - gapW, plX = gapX - plW - (plW > 0 ? 6 : 0), dfX = plX - dfW - 6, barW = dfX - barX - 4, mid = barX + barW / 2, room = barW / 2 - 46;
            void H(float hx, float hw, string s, sbyte al) => t.Add(new Bx { X = hx, Y = y0, W = hw, H = headH, Text = s, Size = 12, Ink = Mute, Align = al });
            H(left, posW, byXg ? "#" : "Pos", 1); H(nameX, nameW, "Team", -1); if (table) H(ptX - 6, ptW + 6, "Pts", 1);
            H(mid - barW / 2, barW / 2 - 9, "xG against", 1); H(mid + 9, barW / 2 - 9, "xG for", -1); H(dfX - 8, dfW + 8, "xG diff.", 1);
            if (table && !two) { H(plX, plW, byXg ? "Table place" : "Place by xG", 1); H(gapX, gapW, "In the table", 1); } else if (table) H(gapX, gapW, "Gap", 1);
            for (int i = 0; i < per && k * per + i < rows.Count; i++)
            {
                var q = rows[k * per + i]; float ry = y0 + headH + i * rh, my = rh / 2;
                var b = t.Add(new Bx { X = cx + 4, Y = ry, W = cw - 10, H = rh });
                if (q.Ours) { b.Fill = OurTeam; b.FillA = 0.12f; b.Round = 4; }
                Hair(b, 0, 0, cw - 10, 0.06f);
                float o = -(cx + 4), th = 22;
                void T_(float tx, float tw, string s, sbyte al, uint ink, bool bold = false, float size = 13.25f) => b.Add(new Bx { X = tx + o, Y = my - th / 2, W = tw, H = th, Text = s, Size = size, Ink = ink, Bold = bold, Align = al });
                bool played = place.TryGetValue(q, out int at);
                T_(left, posW, byXg && !played ? "-" : (byXg ? at : q.Pos).ToString(), 1, Txt, true);
                b.Add(new Bx { X = left + posW + 8 + o, Y = my - crest / 2, W = crest, H = crest, Badge = q.Who });
                string name = TeamName(q.Who, nameW, 13.5f, q.Ours);
                b.Add(new Bx { X = nameX + o, Y = my - th / 2, W = nameW, H = th, Text = name, Size = 13.5f, Ink = q.Ours ? OurTeam : Txt, Bold = q.Ours, Link = q.Who });
                if (table) T_(ptX, ptW, N(q.Points), 1, White, true);
                if (!played)
                {
                    b.Add(new Bx { X = mid + o, Y = 0, W = 1, H = rh, Fill = 0x55637A });
                    T_(mid + 9, 130, "Not played yet", -1, Mute, false, 12.5f);
                    continue;
                }
                double g = each ? q.Games : 1, a = Get(q.V, "xga") / g, c = Get(q.V, "xg") / g;
                float wa = (float)Math.Round(room * a / most), wc = (float)Math.Round(room * c / most), bh = Math.Min(15, rh - 10);
                b.Add(new Bx { X = mid + o, Y = 0, W = 1, H = rh, Fill = 0x55637A });
                if (wa >= 1) b.Add(new Bx { X = mid - wa + o, Y = my - bh / 2, W = wa, H = bh, Fill = Against, Round = Math.Min(3, wa / 2) });
                if (wc >= 1) b.Add(new Bx { X = mid + 1 + o, Y = my - bh / 2, W = wc, H = bh, Fill = For, Round = Math.Min(3, wc / 2) });
                string way = each ? "0.00" : "0.0";
                T_(mid - wa - 48, 42, a.ToString(way, Inv), 1, 0xC9D2DC, false, 12.5f); T_(mid + wc + 8, 42, c.ToString(way, Inv), -1, 0xC9D2DC, false, 12.5f);
                T_(dfX - 4, dfW + 4, Signed(c - a, each ? 2 : 1), 1, White, true);
                if (table)
                {
                    int d = at - q.Pos;
                    if (!two) { T_(plX, plW, OppLeague.Ordinal(byXg ? q.Pos : at), 1, Txt); T_(gapX, gapW, Gap(d), 1, Math.Abs(d) <= 1 ? Mute : Txt); }
                    else T_(gapX, gapW, d == 0 ? "0" : Signed(d, 0), 1, Math.Abs(d) <= 1 ? Mute : Txt);
                }
                b.TipTitle = q.Who.Name; b.Tip = new()
                {
                    ("Expected goals", $"{Get(q.V, "xg"):0.0} for, {Get(q.V, "xga"):0.0} against"),
                    ("Goals", double.IsNaN(Get(q.V, "goals")) || double.IsNaN(Get(q.V, "conc")) ? "-" : $"{N(Get(q.V, "goals"))} for, {N(Get(q.V, "conc"))} against"),
                };
                if (q.Games > 0) b.Tip.Add(("Games", N(q.Games)));
            }
        }
        float kx = 16, ky = h - 2 - FootH + 6;
        Key(t, ref kx, ky, Against, "Expected goals against"); Key(t, ref kx, ky, For, "Expected goals for");
        if (table) Aside(t, w - 18, kx, ky, two ? "Gap: places the table is above (+) or below (\u2212) the chances" : "Above: more points than the chances earned. Below: fewer.");
    }

    // ---- a graph ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal sealed class Pt { public double X, Y; public Named Who; public Named Crest; public bool Ours; public string Title = ""; public List<(string, string)> Rows = new(); public double Far; public float PX, PY; }

    internal static double TeamAt(CsTeam t, string k)
    {
        double G_(string key) => Get(t.V, key);
        return k switch { "=fin" => G_("goals") - G_("xg"), "=sav" => G_("xga") - G_("conc"), "=xgs" => G_("shots") > 0 ? G_("xg") / G_("shots") : double.NaN, _ => Value(t, Of(k), true) };
    }
    private static bool Pct(string k) => Of(k) is { } g && (g.Kind == CsKind.Share || k == "poss");
    private static bool Whole(double v) => Math.Abs(v - Math.Round(v)) < 1e-6;
    private static string Mark(double v, string k, double step)
    {
        if (k is "=fin" or "=sav") return Signed(v, Whole(step) ? 0 : Whole(step * 10) ? 1 : 2);
        string s = v.ToString(Whole(step) ? "0" : Whole(step * 10) ? "0.0" : "0.00", Inv).Replace('-', '\u2212');
        return Pct(k) ? s + "%" : s;
    }

    private static void Map(Bx page, CsFacts f, string key, string title, Pair[] all, string tab, float x, float y, float w, float h)
    {
        var t = TileAt(page, key, x, y, w, h, title);
        var on = Chosen(f, true, all, tab);
        if (on == null) { Say_(t, w, h / 2 - 12, f.Settled ? "FM has no such figures of this competition" : "Reading the teams"); return; }
        Tabs_(t, w - 2, Offered(f, true, all).Select(p => (p.Tab, p == on, key + ":" + p.Tab)), title);
        var pts = f.Teams.Where(q => q.Games != 0).Select(q => new Pt { X = TeamAt(q, on.X), Y = TeamAt(q, on.Y), Who = q.Who, Crest = q.Who, Ours = q.Ours, Title = q.Who.Name }).Where(p => !double.IsNaN(p.X) && !double.IsNaN(p.Y) && p.Who.Is).ToList();
        if (pts.Count < 2)
        {
            bool in_ = f.TeamsIn && Parts(on.X).Concat(Parts(on.Y)).All(k => f.TeamGot.Contains(k));
            Say_(t, w, h / 2 - 12, f.Settled || in_ ? "FM has no such figures of this competition" : "Reading the teams"); return;
        }
        foreach (var p in pts) p.Rows = new() { (Row(on.XName), Fine(p.X, on.X)), (Row(on.YName.StartsWith("Presses") ? "Passes let through per defensive action" : on.YName.Replace("Fewer y", "Y")), Fine(p.Y, on.Y)) };
        Scene(t, 0, HeadH, w - 2, h - 2 - HeadH, pts, on, on.XName, on.YName, pts.Count > OneTable ? 13 : 99, on.X[0] == '=' && on.Y != "=xgs" || on.X == "=fin");
        static string Row(string s) => s;
    }
    private static string Fine(double v, string k) => k is "=fin" or "=sav" ? Signed(v, 1) : Pct(k) ? v.ToString("0.0", Inv) + "%" : v.ToString(v >= 100 ? "0" : v >= 10 ? "0.0" : "0.00", Inv);

    // named: how many of the others have their name beside them. zero: the middle lines are nought, not the average
    internal static void Scene(Bx t, float x, float y, float w, float h, List<Pt> pts, Pair on, string xName, string yName, int named, bool zero)
    {
        var s = t.Add(new Bx { X = x, Y = y, W = w, H = h });
        float L = 62, R = w - 22, T0 = 20, B = h - 48;
        double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
        if (zero) { double a = Math.Max(1, Math.Max(Math.Abs(x0), Math.Abs(x1))) * 1.08, b = Math.Max(1, Math.Max(Math.Abs(y0), Math.Abs(y1))) * 1.12; x0 = -a; x1 = a; y0 = -b; y1 = b; }
        else
        {
            double dx = Math.Max(x1 - x0, Math.Max(1e-3, Math.Abs(x1) * 0.05)), dy = Math.Max(y1 - y0, Math.Max(1e-3, Math.Abs(y1) * 0.05)); bool nx = x0 >= 0, ny = y0 >= 0;
            x0 -= dx * (on.Diag ? 0.02 : 0.06); x1 += dx * 0.06; y0 -= dy * (on.Diag ? 0.05 : 0.09); y1 += dy * 0.09;
            if (Pct(on.X)) x1 = Math.Min(x1, 103); if (Pct(on.Y)) y1 = Math.Min(y1, 103);
            if (on.Diag) { x0 = -(x1) * 0.02; y0 = -(y1) * 0.05; } else { if (nx) x0 = Math.Max(x0, -dx * 0.03); if (ny) y0 = Math.Max(y0, -dy * 0.05); }
        }
        float X(double v) => (float)(L + (v - x0) / (x1 - x0) * (R - L));
        float Y(double v) => (float)(on.Up ? T0 + (v - y0) / (y1 - y0) * (B - T0) : B - (v - y0) / (y1 - y0) * (B - T0));
        bool teams = pts.Any(p => p.Crest != null);
        var mx = Marks(x0, x1, w > 700 ? 7 : 5); var my = Marks(y0, y1, h > 500 ? 8 : 5);
        double sx = mx.Count > 1 ? mx[1] - mx[0] : 1, sy = my.Count > 1 ? my[1] - my[0] : 1;
        foreach (var p in pts) { p.PX = X(p.X); p.PY = Y(p.Y); }
        double ax = zero ? 0 : pts.Average(p => p.X), ay = zero ? 0 : pts.Average(p => p.Y);
        double rx = Math.Max(1e-9, pts.Max(p => Math.Abs(p.X - ax))), ry = Math.Max(1e-9, pts.Max(p => Math.Abs(p.Y - ay)));
        // who stands out: the farthest from the middle; on a graph of players, those with much of either
        foreach (var p in pts) p.Far = teams ? Math.Sqrt(Math.Pow((p.X - ax) / rx, 2) + Math.Pow((p.Y - ay) / ry, 2)) : Math.Max(0, (p.X - ax) / rx) + 1.15 * Math.Max(0, (p.Y - ay) / ry);
        var order = pts.OrderByDescending(p => p.Ours).ThenByDescending(p => p.Far).ToList();
        var tell = new HashSet<Pt>(order.Where(p => p.Ours).Concat(order.Where(p => !p.Ours).Take(named)));
        float crest = pts.Count > OneTable ? 22 : 24;
        s.Sig = string.Join(";", pts.Select(p => $"{p.PX:0.0},{p.PY:0.0}{(p.Ours ? "!" : tell.Contains(p) ? "+" : "")}"));
        s.Draw = p =>
        {
            foreach (double v in mx) p.Line(X(v), T0, X(v), B, Line, 0.06f, 1);
            foreach (double v in my) p.Line(L, Y(v), R, Y(v), Line, 0.06f, 1);
            if (on.Diag) { double m = Math.Min(x1, y1); p.Line(X(0), Y(0), X(m), Y(m), Mute, 1, 1.2f, true); }
            else { p.Line(X(ax), T0, X(ax), B, Mute, 0.8f, 1.2f, true); p.Line(L, Y(ay), R, Y(ay), Mute, 0.8f, 1.2f, true); }
            if (teams) foreach (var q in pts.Where(q => q.Ours)) { p.Disc(q.PX, q.PY, crest / 2 + 5, OurTeam, 0.25f); p.Ring(q.PX, q.PY, crest / 2 + 5, OurTeam, 1, 2); }
            else foreach (var q in pts.OrderBy(q => q.Ours).ThenBy(q => tell.Contains(q))) { p.Disc(q.PX, q.PY, q.Ours ? 7.5f : 6.5f, Tile, 1); p.Disc(q.PX, q.PY, q.Ours ? 6 : 5, q.Ours ? Dot : tell.Contains(q) ? 0x8FA0B5u : 0x5C6B7F, 1); }
        };
        foreach (double v in mx) s.Add(new Bx { X = X(v) - 40, Y = B + 5, W = 80, H = 19, Text = Mark(v, on.X, sx), Size = 12, Ink = Mute, Align = 0 });
        foreach (double v in my) if (Y(v) > T0 - 4 && Y(v) < B + 4) s.Add(new Bx { X = 0, Y = Y(v) - 10, W = L - 9, H = 20, Text = Mark(v, on.Y, sy), Size = 12, Ink = Mute, Align = 1 });
        float half = (R - L) * 0.6f; string xs = xName + " \u2192", ys = "\u2191 " + yName;
        float xw = Free(xs, 12.25f), yw = Free(ys, 12.25f);
        if (xw + yw > R - L) { ys = "\u2191 " + (yName.IndexOf(" (") is > 0 and var c ? yName.Substring(0, c) : yName); yw = Free(ys, 12.25f); }
        s.Add(new Bx { X = R - xw, Y = h - 24, W = xw, H = 20, Text = xs, Size = 12.25f, Ink = Soft, Align = 1 });
        s.Add(new Bx { X = L, Y = h - 24, W = yw, H = 20, Text = ys, Size = 12.25f, Ink = Soft });
        // everybody to be pointed at: the nearest within reach
        s.Spots = pts.Select(p => new TipSpot { X = p.PX, Y = p.PY, Title = p.Title, Rows = p.Rows }).ToList();

        var taken = new List<(float L, float T, float R, float B)>();
        foreach (var p in pts) { float r = teams ? crest / 2 + (p.Ours ? 6 : 1) : 6; taken.Add((p.PX - r, p.PY - r, p.PX + r, p.PY + r)); }
        for (int i = 0; i < 4; i++)
        {
            string c_ = on.Corners[i]; if (c_ == "") continue;
            float cw = Free(c_, 12.25f), cx = i % 2 == 0 ? L + 8 : R - 8 - cw, cy = i < 2 ? T0 + 2 : B - 21;
            // where somebody stands in the corner its words go a line or two further in; where that is taken too, they are left out
            int k = 0; while (k < 4 && Taken(taken, (cx, cy, cx + cw, cy + 19))) { k++; cy += i < 2 ? 14 : -14; }
            if (k == 4) continue;
            taken.Add((cx, cy, cx + cw, cy + 19));
            s.Add(new Bx { X = cx, Y = cy, W = cw, H = 19, Text = c_, Size = 12.25f, Ink = Soft, Align = (sbyte)(i % 2 == 0 ? -1 : 1) });
        }
        if (teams) foreach (var p in pts.OrderBy(p => p.Ours)) s.Add(new Bx { X = p.PX - crest / 2, Y = p.PY - crest / 2, W = crest, H = crest, Badge = p.Crest });
        foreach (var p in order.Where(tell.Contains))
        {
            const float z = 12.5f; float hh = 19; string name = p.Who.Brief != "" && p.Who.Name.Length > 18 ? p.Who.Brief : p.Who.Name;
            float nw = (float)Math.Ceiling(Wide(name, z, p.Ours) * 1.08f) + 2, r = teams ? crest / 2 + (p.Ours ? 8 : 4) : 10;
            (float X, float Y)? at = null;
            foreach (var (qx, qy) in new[] { (p.PX + r, p.PY - hh / 2), (p.PX - r - nw, p.PY - hh / 2), (p.PX - nw / 2, p.PY - r - hh), (p.PX - nw / 2, p.PY + r), (p.PX + r - 4, p.PY - hh - 1), (p.PX + r - 4, p.PY + 1), (p.PX - r - nw + 4, p.PY - hh - 1), (p.PX - r - nw + 4, p.PY + 1), (p.PX - 8, p.PY + r), (p.PX - nw + 8, p.PY + r), (p.PX - 8, p.PY - r - hh), (p.PX - nw + 8, p.PY - r - hh) })
            {
                var box = (qx, qy + 1, qx + nw, qy + hh - 1);
                if (qx < L + 2 || qx + nw > R + 16 || qy < 0 || qy + hh > B || Taken(taken, box)) continue;
                at = (qx, qy); break;
            }
            bool plate = false;
            if (at == null) { if (!p.Ours || !teams) continue; at = (Math.Clamp(p.PX - nw / 2, L, R - nw), Math.Clamp(p.PY + r, 0, B - hh)); plate = true; }
            var (nx, ny) = at.Value;
            taken.Add((nx, ny + 1, nx + nw, ny + hh - 1));
            if (plate) s.Add(new Bx { X = nx - 4, Y = ny, W = nw + 8, H = hh, Fill = Tile, FillA = 0.85f, Round = 3 });
            s.Add(new Bx { X = nx, Y = ny, W = nw, H = hh, Text = name, Size = z, Ink = p.Ours ? teams ? OurTeam : OurMan : 0xD6DDE5, Bold = p.Ours, Link = p.Who, Align = (sbyte)(nx + nw / 2 < p.PX - 6 ? 1 : nx + nw / 2 > p.PX + 6 ? -1 : 0) });
        }
    }
    private static bool Taken(List<(float L, float T, float R, float B)> all, (float L, float T, float R, float B) b) { for (int i = all.Count - 1; i >= 0; i--) if (Hit(all[i], b)) return true; return false; }
    private static bool Hit((float L, float T, float R, float B) a, (float L, float T, float R, float B) b) => a.L < b.R && a.R > b.L && a.T < b.B && a.B > b.T;

    // ---- players ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Graph(Bx page, CsFacts f, CsPick v, List<CsPlayer> men, float x, float y, float w, float h)
    {
        var on = Chosen(f, false, Graphs, v.Graph);
        var t = TileAt(page, "graph", x, y, w, h, on?.Tab ?? "Players");
        if (on == null) { Say_(t, w, h / 2 - 12, f.Settled ? "FM has no such figures of this competition" : "Reading the players"); return; }
        Tabs_(t, w - 2, Offered(f, false, Graphs).Select(p => (p.Tab, p == on, "graph:" + p.Tab)));
        bool per = !v.Total && !on.Totals && f.Timed; var fx = Fig(f, false, on.X); var fy = Fig(f, false, on.Y);
        bool keepers = on.Tab == "Keepers";
        var pts = men.Where(p => keepers ? p.Pos == "GK" : p.Pos != "GK" || v.Pos == "GK").Select(p => new Pt { X = Value(p, fx, per), Y = Value(p, fy, per), Who = p.Who, Ours = p.Ours, Title = p.Who.Name + (p.Team?.Who.Is == true ? ", " + p.Team.Who.Name : "") }).Where(p => !double.IsNaN(p.X) && !double.IsNaN(p.Y)).ToList();
        bool got = f.PlayersIn && Parts(on.X).Concat(Parts(on.Y)).All(k => f.ManGot.Contains(k));
        if (pts.Count < 2) { Say_(t, w, h / 2 - 12, f.Settled || got ? keepers || v.Pos != "" ? "Too few of these players to compare" : "Nobody has played enough yet" : "Reading the players"); return; }
        foreach (var p in pts) p.Rows = new() { (fx.Long + Way(fx, per), Say(p.X, fx, per)), (fy.Long + Way(fy, per), Say(p.Y, fy, per)) };
        Scene(t, 0, HeadH, w - 2, h - 2 - HeadH - FootH, pts, on, on.XName + Way(fx, per), on.YName + Way(fy, per), 14, false);
        float kx = 16, ky = h - 2 - FootH + 6;
        Key(t, ref kx, ky, Dot, "Your players", true); Key(t, ref kx, ky, 0x8FA0B5, "Others in the competition", true);
        Aside(t, w - 18, kx, ky, on.Diag ? "On the dashed line: as many goals as the chances were worth" : "Dashed lines: the average of those shown");
    }
    internal static string Way(CsFig g, bool per90) => g.Kind != CsKind.Count ? "" : per90 ? ", per 90" : ", total";

    private static readonly (string Title, string Key)[] Lists_ =
    {
        ("Expected goals", "xg"), ("Expected assists", "xa"), ("Key passes", "kp"), ("Dribbles", "drib"), ("Progressive passes", "prog"), ("Possession won", "won"), ("Tackles and interceptions", "tck+int"), ("Goals kept out by keepers", "xgp"),
        ("Saves", "saves"), ("Goals", "goals"), ("Assists", "assists"), ("Average rating", "rat"), ("Headers won", "head"), ("Shots", "shots"), ("Player of the match", "pom"), ("Clean sheets", "cs"),
    };
    internal static List<(string Title, string Key)> Lists(CsFacts f) => Lists_.Where(l => f.Has(false, l.Key) && !(l.Key == "saves" && f.Has(false, "xgp"))).Take(8).ToList();

    private static void Leaders(Bx page, CsFacts f, CsPick v, List<CsPlayer> men, float x, float y, float w, float h)
    {
        var t = TileAt(page, "leaders", x, y, w, h, "Leaders");
        const string more = "Press a heading for the whole list"; float mw = Free(more, 12.5f);
        var lists = Lists(f);
        if (lists.Count > 0) t.Add(new Bx { X = w - 18 - mw, Y = 0, W = mw, H = 37, Text = more, Size = 12.5f, Ink = Soft, Align = 1 });
        if (lists.Count == 0) { Say_(t, w, h / 2 - 12, f.Settled ? "FM has no figures of players in this competition" : "Reading the players"); return; }
        bool per = !v.Total && f.Timed; float half = (w - 2) / 2, y0 = HeadH + 4; int down = (lists.Count + 1) / 2;
        float lh = (h - 2 - y0 - 6) / Math.Max(down, 3); int n = Math.Clamp((int)((lh - 40) / 29), 3, 8); if (n > 5 && down >= 4) n = 5; float rh = Math.Min(38, (lh - 38) / n);
        t.Add(new Bx { X = half, Y = HeadH, W = 1, H = h - 2 - HeadH, Fill = Line, FillA = 0.12f });
        for (int i = 0; i < lists.Count; i++)
        {
            var (title, key) = lists[i]; var g = Fig(f, false, key);
            float lx = i % 2 * half + 16, ly = y0 + i / 2 * lh, lw = half - 32;
            t.Add(new Bx { X = lx, Y = ly + 6, W = Wide(title.ToUpperInvariant(), 11.5f, true) + 6, H = 20, Text = title.ToUpperInvariant(), Size = 11.5f, Ink = 0xC4D6EA, Bold = true, Do = "list:" + key, Lit = true });
            t.Add(new Bx { X = lx + lw - 90, Y = ly + 6, W = 90, H = 20, Text = g.Kind != CsKind.Count ? "" : per ? "per 90" : "total", Size = 12, Ink = Mute, Align = 1 });
            var top = men.Where(p => key != "xgp" && key != "saves" || p.Pos == "GK").Select(p => (P: p, V: Value(p, g, per))).Where(q => !double.IsNaN(q.V) && q.V > 0).OrderByDescending(q => q.V).ThenBy(q => q.P.Who.Name, StringComparer.Ordinal).Take(n).ToList();
            if (top.Count == 0) { t.Add(new Bx { X = lx, Y = ly + 34, W = lw, H = 22, Text = f.Settled || f.PlayersIn && Parts(key).All(f.ManGot.Contains) ? "Nobody yet" : "Reading", Size = 12.5f, Ink = Mute }); continue; }
            double most = top[0].V;
            for (int k = 0; k < top.Count; k++)
            {
                var (p, val) = top[k]; var r = t.Add(new Bx { X = lx, Y = ly + 31 + k * rh, W = lw, H = rh });
                Hair(r, 0, 0, lw, 0.06f);
                float bar = Math.Max(90, lw - 330), bx = lw - 58 - bar, cx = bx - 34;
                Man(r, 0, rh / 2, cx - 6, p.Who, 24, 13, p.Ours);
                if (p.Team != null) r.Add(new Bx { X = cx, Y = rh / 2 - 10, W = 20, H = 20, Badge = p.Team.Who, TipTitle = p.Team.Who.Name, Tip = new() });
                r.Add(new Bx { X = bx, Y = rh / 2 - 3, W = bar, H = 6, Fill = 0x263240, Round = 3 });
                r.Add(new Bx { X = bx, Y = rh / 2 - 3, W = Math.Max(6, (float)(bar * val / most)), H = 6, Fill = p.Ours ? Dot : Bar_, Round = 3 });
                r.Add(new Bx { X = lw - 54, Y = rh / 2 - 11, W = 54, H = 22, Text = Say(val, g, per), Size = 13, Ink = White, Bold = true, Align = 1 });
            }
        }
    }

    // Picture, hover icon and name, the name never cut: whole, or with an initial
    private static void Man(Bx row, float x, float mid, float w, Named p, float face, float size, bool ours)
    {
        row.Add(new Bx { X = x, Y = mid - face / 2, W = face, H = face, Face = p }); x += face + 8; w -= face + 8;
        if (p.Ref != null) row.Add(new Bx { X = x, Y = mid - 11, W = FaceIcon, H = 22, Icon = p });
        x += FaceIcon + 6; w -= FaceIcon + 6;
        row.Add(new Bx { X = x, Y = mid - 11, W = w, H = 22, Text = Fitted(p.Name, w / 1.06f, size), Size = size, Ink = ours ? OurMan : Txt, Link = p });
    }

    // ---- all figures ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal sealed class Col { public CsFig F; public byte Band; public string Id => Band + F.Key; }   // Band: 0 total, 1 per 90 (per game), 2 share or average
    private static readonly string[] Front = { "goals", "xg", "shots", "assists", "xa", "kp", "ch", "drib", "prog" };
    internal const int MostCols = 16;

    private static List<CsFig> AllOf(CsFacts f, bool teams)
    {
        var b = f.Book(teams); var o = new List<CsFig>();
        foreach (var g in Known) if (f.Has(teams, g.Key)) o.Add(g);
        o.AddRange(b.Figs.Values.Where(g => g.Key.StartsWith("fm:")).OrderBy(g => g.Name, StringComparer.Ordinal));
        return o;
    }
    private static List<Col> Of_(CsFacts f, bool teams, string tab, out List<CsFig> left)
    {
        var all = AllOf(f, teams); bool rates = teams ? f.Teams.Any(t => t.Games > 0) : f.Timed; left = new();
        var o = new List<Col>();
        void Put(CsFig g, byte band) { if (g != null && all.Contains(g) && !o.Any(c => c.F == g && c.Band == band)) o.Add(new Col { F = g, Band = band }); }
        if (tab == Attack)
        {
            Put(Of("goals"), 0); Put(Of("xg"), 0);
            foreach (string k in Front) Put(Of(k), rates ? (byte)1 : (byte)0);
            Put(Of("sotp"), 2); Put(Of("conv"), 2); Put(Of("passp"), 2);
        }
        foreach (var g in all.Where(g => g.Tab == tab))
        {
            byte band = g.Kind != CsKind.Count ? (byte)2 : rates && tab != Record ? (byte)1 : (byte)0;
            if (o.Any(c => c.F == g)) continue;
            if (o.Count < MostCols) Put(g, band); else left.Add(g);
        }
        return o.OrderBy(c => c.Band).ToList();
    }
    internal static List<string> TabsOf(CsFacts f, CsPick v) => Tabs.Where(t => ColumnsOf(f, v.FigTeams, t).Count > 0).ToList();
    private static List<Col> ColumnsOf(CsFacts f, bool teams, string tab)
    {
        if (tab != More) return Of_(f, teams, tab, out _);
        bool rates = teams ? f.Teams.Any(t => t.Games > 0) : f.Timed; var o = new List<Col>();
        foreach (string t in Tabs) if (t != More) { Of_(f, teams, t, out var left); foreach (var g in left) o.Add(new Col { F = g, Band = g.Kind != CsKind.Count ? (byte)2 : rates && t != Record ? (byte)1 : (byte)0 }); }
        return o.OrderBy(c => c.Band).Take(MostCols).ToList();
    }
    internal static List<Col> Columns(CsFacts f, CsPick v)
    {
        var c = ColumnsOf(f, v.FigTeams, v.Tab);
        return c.Count > 0 ? c : TabsOf(f, v) is { Count: > 0 } t ? ColumnsOf(f, v.FigTeams, t[0]) : c;
    }
    internal static bool Better(Col c) => !c.F.Low;
    // The column sorted by: the one chosen, else as drawn, else the first
    internal static Col Sorted(List<Col> cols, CsPick v) => cols.FirstOrDefault(c => c.Id == v.Sort) ?? cols.FirstOrDefault(c => c.Id == "1xg") ?? cols.FirstOrDefault(c => c.Band == 1) ?? cols.FirstOrDefault();

    private static void Figures(Bx page, CsFacts f, CsPick v, float x, float y, float w, float h)
    {
        var cols = Columns(f, v); bool teams = v.FigTeams;
        var men = teams ? null : Men(f, v); int count = teams ? f.Teams.Count(q => q.Who.Is) : men.Count;
        string noun = teams ? count == 1 ? "team" : "teams" : v.Pos == "" ? count == 1 ? "player" : "players" : Guards.Group(v.Pos, count);
        var t = TileAt(page, "figures", x, y, w, h, count == 0 ? teams ? "Teams" : "Players" : $"{count} {noun}");
        if (cols.Count == 0) { Say_(t, w, h / 2 - 12, f.Settled ? "FM has no figures of this competition" : teams ? "Reading the teams" : "Reading the players"); return; }
        var tabs = TabsOf(f, v); string tab = tabs.Contains(v.Tab) ? v.Tab : tabs[0];
        Tabs_(t, w - 2, tabs.Select(s => (s, s == tab, "tab:" + s)));
        if (count == 0) { Say_(t, w, h / 2 - 12, f.Settled || (teams ? f.TeamsIn : f.PlayersIn) ? "Nobody has played enough yet" : teams ? "Reading the teams" : "Reading the players"); return; }

        // the places of the fixed columns
        bool apps = !teams && !f.Timed && f.Has(false, "apps");
        float left = 10, face = left + 42, team = teams ? 0 : face + 26 + 8 + FaceIcon + 6 + 226 + 8, pos = team + 26 + 8 + 176 + 6, first = teams ? left + 42 + 26 + 8 + 250 + 70 : pos + 40 + (f.Timed || apps ? 66 : 0);
        float end = w - 2 - 24, bandGap = 16; int bands = cols.Select(c => c.Band).Distinct().Count();
        float cw = Math.Min(150, (end - first - bandGap * bands) / cols.Count);
        var at = new float[cols.Count]; float cx = first; int was = -1;
        for (int i = 0; i < cols.Count; i++) { if (cols[i].Band != was) { cx += bandGap; was = cols[i].Band; } at[i] = cx; cx += cw; }
        for (int b = 0; b < 3; b++)
        {
            int a = cols.FindIndex(c => c.Band == b), z = cols.FindLastIndex(c => c.Band == b);
            if (a < 0) continue;
            string said = b == 0 ? "Total" : b == 1 ? teams ? "Per game" : "Per 90" : cols.Where(c => c.Band == 2).All(c => c.F.Kind == CsKind.Share) ? "Share" : cols.Where(c => c.Band == 2).All(c => c.F.Kind == CsKind.Mean) ? "Average" : z - a > 1 ? "Share or average" : "";
            float bw = at[z] + cw - at[a];
            if (Wide(said, 12) <= bw) t.Add(new Bx { X = at[a], Y = HeadH + 3, W = bw, H = 20, Text = said, Size = 12, Ink = Soft, Align = 0 });
            t.Add(new Bx { X = at[a], Y = HeadH + 25, W = bw, H = 1, Fill = Edge });
        }
        var by = Sorted(cols, v); float hy = HeadH + 27, hh = 34;
        void H(float hx, float hw, string s, sbyte al) => t.Add(new Bx { X = hx, Y = hy, W = hw, H = hh, Text = s, Size = 12, Ink = Mute, Align = al });
        H(left, 32, "#", 1); H(teams ? left + 42 + 34 : face + 26 + 8 + FaceIcon + 6, 200, teams ? "Team" : "Player", -1);
        if (teams) H(first - 74, 60, "Games", 1); else { H(team + 34, 170, "Team", -1); H(pos, 40, "Pos", -1); if (f.Timed || apps) H(pos + 40, 62, f.Timed ? "Mins" : "Apps", 1); }
        for (int i = 0; i < cols.Count; i++)
        {
            var c = cols[i]; bool on = c == by;
            var b = t.Add(new Bx { X = at[i], Y = hy, W = cw, H = hh, Do = "sort:" + c.Id, Lit = true, TipTitle = c.F.Long, Tip = new() { ("Shown", c.Band == 0 ? "In all" : c.Band == 1 ? teams ? "Per game" : "Per 90 minutes" : c.F.Kind == CsKind.Share ? "Per cent" : "Average"), ("Press", on ? "To turn the order round" : "To sort by it") } });
            float room = cw - (on ? 16 : 6); string s = c.F.Name; bool two = Wide(s, 12, on) > room;
            if (two && Wide(s, 11, on) > (room - 8) * 1.7f) s = ReportPlan.Within(s, 11, room - 8, 2, on);
            b.Add(new Bx { X = two ? 8 : 0, W = cw - (on ? 14 : 4) - (two ? 8 : 0), H = hh, Text = s, Size = two ? 11 : 12, Ink = on ? White : Mute, Bold = on, Align = 1, Wrap = two, Mid = true });
            if (on) b.Add(new Bx { X = cw - 11, Y = hh / 2 - 3, W = 9, H = 7, Sig = v.Up ? "up" : "down", Draw = p => p.Area(v.Up ? new float[] { 0, 6, 4, 0, 8, 6 } : new float[] { 0, 0, 4, 6, 8, 0 }, White, 1) });
        }

        // the rows, in order; colours by percentile
        float y0 = HeadH + HeadsH, room_ = h - 2 - y0 - FootH; const float rh = 33;
        var got = teams ? f.TeamGot : f.ManGot; int n = cols.Count;
        string which = $"{by.Id} {v.Up} {tab} {v.Pos} {v.Minutes} {teams}"; ulong holds = 14695981039346656037;
        void Mix(ulong x) { holds = (holds ^ x) * 1099511628211; holds ^= holds >> 29; }
        void MixD(double x) => Mix((ulong)BitConverter.DoubleToInt64Bits(x));
        void MixW(Named x) { Mix((ulong)(x?.Name.GetHashCode() ?? 0)); Mix((ulong)((x?.Raw.Length ?? 0) * 2 + (x?.Ref != null ? 1 : 0))); }
        for (int k = 0; k < n; k++) Mix(Missing(cols[k], got) ? 1u : 0u);
        // what everybody has in each column, once: the order, the colours and the cells are all of these
        double[] Of1<T>(T q, Func<T, CsFig, bool, double> value) { var o = new double[n]; for (int k = 0; k < n; k++) MixD(o[k] = value(q, cols[k].F, cols[k].Band == 1)); return o; }
        static double[] Rising(IEnumerable<double> all) { var o = all.Where(d => !double.IsNaN(d)).ToArray(); Array.Sort(o); return o; }
        int at_ = cols.IndexOf(by), count_; Func<int, Bx> row;
        if (teams)
        {
            var val = f.Teams.Where(q => q.Who.Is).Select(q => (Q: q, V: Of1(q, Value))).ToList();
            var rows = Order(val, q => q.V[at_], q => q.Q.Who.Name, v.Up, by.F.Low);
            foreach (var (q, _) in rows) { MixW(q.Who); MixD(q.Games); Mix(q.Ours ? 1u : 0u); }
            var pool = new double[n][];
            count_ = rows.Count;
            row = i =>
            {
                var (q, d) = rows[i]; var r = RowOf(i, w - 2, rh, q.Ours, OurTeam);
                r.Add(new Bx { X = left - 6, Y = 6, W = 38, H = 22, Text = (i + 1).ToString(), Size = 12.5f, Ink = Mute, Align = 1 });
                r.Add(new Bx { X = left + 42, Y = rh / 2 - 12, W = 24, H = 24, Badge = q.Who });
                r.Add(new Bx { X = left + 42 + 34, Y = 6, W = 240, H = 22, Text = TeamName(q.Who, 240, 13.25f, q.Ours), Size = 13.25f, Ink = q.Ours ? OurTeam : Txt, Bold = q.Ours, Link = q.Who });
                r.Add(new Bx { X = first - 74, Y = 6, W = 60, H = 22, Text = q.Games > 0 ? N(q.Games) : "-", Size = 13, Align = 1 });
                Cells(r, cols, at, cw, d, k => pool[k] ??= Rising(val.Select(x => x.V[k])), got);
                return r;
            };
        }
        else
        {
            // against those of the same position who have played a third of the games: whoever is shown
            double most = f.Players.Where(p => !double.IsNaN(p.Minutes)).Select(p => p.Minutes).DefaultIfEmpty(0).Max(); bool timed = f.Timed;
            var val = new Dictionary<CsPlayer, double[]>(f.Players.Count); var peers = new Dictionary<string, List<double[]>>();
            foreach (var p in f.Players)
            {
                if (!p.Who.Is) continue;
                var d = val[p] = Of1(p, Value);
                if (p.Pos == "" || timed && !Plays(p, 1, most)) { Mix(0); continue; }
                if (!peers.TryGetValue(p.Pos, out var g)) peers[p.Pos] = g = new();
                g.Add(d); Mix((ulong)p.Pos.GetHashCode());
            }
            var rows = Order(men, q => val[q][at_], q => q.Who.Name, v.Up, by.F.Low); var pool = new Dictionary<(string, int), double[]>();
            foreach (var q in rows) { MixW(q.Who); MixW(q.Team?.Who); MixD(q.Minutes); Mix((ulong)q.Pos.GetHashCode() * 2 + (q.Ours ? 1u : 0u)); if (apps) MixD(Get(q.V, "apps")); }
            count_ = rows.Count;
            row = i =>
            {
                var q = rows[i]; var r = RowOf(i, w - 2, rh, q.Ours, Dot);
                r.Add(new Bx { X = left - 6, Y = 6, W = 38, H = 22, Text = (i + 1).ToString(), Size = 12.5f, Ink = Mute, Align = 1 });
                Man(r, face, rh / 2, 26 + 8 + FaceIcon + 6 + 226, q.Who, 26, 13.25f, q.Ours);
                if (q.Team != null)
                {
                    r.Add(new Bx { X = team, Y = rh / 2 - 11, W = 22, H = 22, Badge = q.Team.Who });
                    if (q.Team.Who.Is) r.Add(new Bx { X = team + 34, Y = 6, W = 176, H = 22, Text = TeamName(q.Team.Who, 176, 13, q.Ours), Size = 13, Ink = q.Ours ? OurTeam : Txt, Bold = q.Ours, Link = q.Team.Who });
                }
                r.Add(new Bx { X = pos, Y = 6, W = 40, H = 22, Text = q.Pos, Size = 12.5f, Ink = Mute });
                if (timed || apps) r.Add(new Bx { X = pos + 40, Y = 6, W = 62, H = 22, Text = timed ? N(q.Minutes) : N(Get(q.V, "apps")), Size = 13, Align = 1 });
                Cells(r, cols, at, cw, val[q], k => pool.TryGetValue((q.Pos, k), out var g) ? g : pool[(q.Pos, k)] = peers.TryGetValue(q.Pos, out var l) ? Rising(l.Select(d => d[k])) : Array.Empty<double>(), got);
                return r;
            };
        }
        t.Add(new Bx { X = 0, Y = y0, W = w - 2, H = room_, Scrolls = true, Sig = which, Row = row, Rows = count_, RowH = rh, Holds = holds });
        float kx = w - 18, ky = h - 2 - FootH + 7; string[] names = Scale.Percentiles.Names;
        for (int i = Scale.Steps - 1; i >= 0; i--) { float tw = Free(names[i], 12); kx -= tw; t.Add(new Bx { X = kx, Y = ky, W = tw, H = 21, Text = names[i], Size = 12, Ink = Soft }); kx -= 17; t.Add(new Bx { X = kx, Y = ky + 5, W = 11, H = 11, Fill = Scale.Percentiles.At(i), Round = 3 }); kx -= 14; }
        string key = teams ? "Colour: the share of the other teams it does better than. White: neither more nor less is better" : "Colour: the share of others in the same position in this competition the player does better than";
        t.Add(new Bx { X = 16, Y = ky, W = Math.Min(kx - 24, Free(key, 12.25f)), H = 21, Text = key, Size = 12.25f, Ink = Soft });
    }
    private static Bx RowOf(int i, float w, float rh, bool ours, uint tint)
    {
        var r = new Bx { X = 0, Y = i * rh, W = w - 8, H = rh };
        if (ours) { r.Fill = tint; r.FillA = tint == Dot ? 0.07f : 0.12f; } else if (i % 2 == 1) { r.Fill = Line; r.FillA = 0.018f; }
        Hair(r, 0, 0, w - 8, 0.06f);
        return r;
    }
    // not in yet: nothing is said, rather than "-"
    private static bool Missing(Col c, HashSet<string> got) => c.F.Key is not ("conv" or "sotp") && !Parts(c.F.Key).All(got.Contains);
    private static void Cells(Bx r, List<Col> cols, float[] at, float cw, double[] value, Func<int, double[]> group, HashSet<string> got)
    {
        for (int k = 0; k < cols.Count; k++)
        {
            var c = cols[k]; double d = value[k]; int? pct = c.Band == 0 || c.F.Plain ? null : Percentile(d, group(k), c.F.Low);
            r.Add(new Bx { X = at[k], Y = 6, W = cw - 4, H = 22, Text = double.IsNaN(d) && Missing(c, got) ? "" : Say(d, c.F, c.Band == 1), Size = 13, Ink = double.IsNaN(d) ? Mute : pct is { } p ? Scale.Band(p) : Txt, Bold = pct != null, Align = 1 });
        }
    }
    // Best first (the least where less is better), those without a figure last whichever way round
    internal static List<T> Order<T>(IEnumerable<T> all, Func<T, double> value, Func<T, string> name, bool up, bool low)
    {
        var l = all.Select(q => (Q: q, V: value(q), N: name(q))).ToList(); int k = up ^ low ? 1 : -1;
        l.Sort((a, b) =>
        {
            bool x = double.IsNaN(a.V), y = double.IsNaN(b.V);
            if (x || y) return x && y ? string.CompareOrdinal(a.N, b.N) : x ? 1 : -1;
            int c = a.V.CompareTo(b.V); return c != 0 ? c * k : string.CompareOrdinal(a.N, b.N);
        });
        return l.Select(q => q.Q).ToList();
    }

    // Run once at the start screen on a thread of its own (Warm): a small made-up competition through every page, so that the first real one finds the
    // code compiled. Returns the rows made
    internal static int Exercise()
    {
        var f = new CsFacts { Comp = new Named("-") { Kind = 2 }, Table = true, TeamsIn = true, PlayersIn = true, Settled = true }; int n = 1;
        foreach (string s in new[] { "Goals", "Expected Goals", "Shots", "Shots On Target %", "Key Passes", "Expected Assists", "Pass Completion %", "Progressive Passes", "Tackles Won", "Interceptions", "Possession Won", "Distance Covered" }) { f.ManBook.Add(n++, s); if (!s.Contains('%')) f.ManBook.Add(n++, s + " per 90"); f.TeamBook.Add(n++, s); }
        f.TeamBook.Add(n++, "Conceded"); f.TeamBook.Add(n++, "Expected Goals Against"); f.TeamBook.Add(n, "Average Possession");
        f.TeamGot.UnionWith(f.TeamBook.Figs.Keys); f.ManGot.UnionWith(f.ManBook.Figs.Keys);
        for (int i = 0; i < 6; i++)
        {
            var t = new CsTeam { Who = new Named("Team " + i), Ours = i == 1, Pos = i + 1, Points = 9 - i, Games = 5 }; int k = 1;
            foreach (string key in f.TeamBook.Figs.Keys) t.V[key] = 10 + (i * 7 + k++) % 11;
            f.Teams.Add(t);
            for (int j = 0; j < 8; j++)
            {
                var p = new CsPlayer { Who = new Named($"Player {i}{j}"), Team = t, Pos = Places[j], Minutes = 200 + 30 * j }; int q = 1;
                foreach (string key in f.ManBook.Figs.Keys) p.V[key] = (i * 5 + j * 3 + q++) % 13;
                f.Players.Add(p);
            }
        }
        int made = 0;
        for (int page = 0; page < 4; page++)
        {
            var v = new CsPick { Page = Math.Min(page, 2), FigTeams = page == 3 };
            Needs(f, v, true); Needs(f, v, false);
            foreach (var t in Build(f, v, 2061, 889).Kids) if (t.Kids != null) foreach (var l in t.Kids) for (int i = 0; l.Row != null && i < Math.Min(12, l.Rows); i++) { l.Row(i); made++; }
        }
        return made;
    }
}
