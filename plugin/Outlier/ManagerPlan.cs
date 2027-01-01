using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Outlier;

// What a manager's page says (ManagerPage.cs reads it from FM, ManagerDraw.cs draws it): the sections of its four columns
// and the words and figures in each, worked out from FM's answers. Free of Unity and FM types so Outlier.Tests checks it.
//
// The owner 22 Dec 2026 19:01: "Just completely overhaul the screen to display everything about a manager that I could want to
// know"; the drawing he approved at 19:13 is Fm Skin/screens/manager/v3-*.png.
internal static class ManagerPlan
{
    internal const uint Win = Olr.Good, Draw = Olr.Second, Loss = Olr.Bad, Green = Olr.Good, Red = Olr.Bad;

    internal sealed class Attr { public string Name = "", Text = "", Kind = ""; public double Value = double.NaN; public bool Key; }   // Kind: of a role, FM's word for where it belongs (Kinds)
    internal sealed class Job { public string Years = "", Club = "", Role = ""; public object Tag; public (int Year, int Month, int Day) From, To; }
    internal sealed class Season { public string Year = "", Club = "", League = "", Place = "", Trophies = "", Awards = ""; }
    internal sealed class Feat { public string Text = ""; public int Year, Category; }
    internal sealed class Tie { public string Name = "", Text = ""; public double Value = double.NaN; public object Tag; }

    // FM's answers, by the path each was asked for: as text and as a number.
    internal sealed class Facts
    {
        public bool Own;                  // your own profile
        public bool Settled, AllIn;       // the first figures, and the slower ones, are in: what is still missing won't come
        public readonly Dictionary<string, string> T = new();
        public readonly Dictionary<string, double> N = new();
        public List<Attr> Coaching = new(), Mental = new(), Knowledge = new(), Analysis = new(), Medical = new();
        public List<Attr> Roles = new();  // every job FM has for staff, and how well it suits them
        public string Role = "";          // the one their attributes are looked at for; "": the job they have
        public HashSet<string> Needs;     // the attributes that count for Role; null: as FM marks them for their job
        public List<Attr> Tends = new(), TendsNot = new();
        public List<Job> Career = new();
        public List<Season> Seasons = new();
        public List<Feat> Feats = new();
        public List<Tie> Ties = new();
        public List<object> Known = new();
        public List<char> Form = new();
        public (int Year, int Month, int Day) Today, Born;
        public bool Nation;               // the job is with a national team
        public List<Star> Eleven;         // the best of those they managed; null: not read yet
        public bool ElevenOpen;           // FM was asked for it and didn't answer
        public List<string> Led = new();  // the seasons it is from
        public bool LeagueAssists;        // their assists are those in the league
        public (int Year, int Month, int Day) JobFrom;   // the day the present job began (their history with FM)
        public (int Year, int Month, int Day) Began;   // the game's first day: FM's records start there

        public string Text(string path) => T.TryGetValue(path, out var s) ? s ?? "" : "";
        public double Num(string path) => N.TryGetValue(path, out var v) ? v : double.NaN;
        public string Contract => Nation ? "NationalTeamContract." : "FullContract.";
        public string Team => Text(Contract + "MainTeam.Name");
    }

    // ---- a reading that is not kept ------------------------------------------------------------------------------------------

    // What FM answers only with names beside the ask (you, your team, a gender, a job, a kind: Fm Skin/tools/fm-names/
    // reference-contexts.txt), and the players bought and sold, which stayed away with them. After a Continue FM left all of
    // these unanswered for 20 s and more, and answered the rest as ever (the owner's 0.12.0 session, 23 Dec 04:49:56): a profile
    // with a name and a job history, and no attributes, milestones, people, records or best eleven.
    internal static readonly string[] NeedNames =
    {
        "JobType", "JobString", "ShortTermPlanListCount", "LongTermPlanListCount", "NumberOfPlayersBought", "NumberOfPlayersSold", "NumberOfPlayersReleased",
        "AttributesCoaching", "AttributesCoachingMental", "AttributesCoachingKnowledge",
        "TotalTransferFeesIn", "TotalTransferFeesOut", "HighestFeeSpent", "HighestFeeReceived", "TotalAgentFees",
        "HighestNationalityRanking", "HighestNationRanking", "HighestContinentRanking", "HighestWorldRanking", "NumberOfClubsManaged", "NumberOfNationsManaged",
        "TotalGamesPlayed", "TotalGamesWon", "TotalGamesDrawn", "TotalGamesLost", "TotalGoalsFor", "TotalGoalsAgainst", "ClubTotalLeagueWins", "TotalCupsWins", "ClubTotalNoPromotions", "ClubTotalNoRelegations",
        "LongestTimeAtClub", "ClubManagedLongestPeriod", "CareerMilestones.MilestoneList", "HumanRelationshipPeopleCombinedList", "Division.CurrentStage.LeagueTable",
    };

    // FM left most of them open. A few always can be: FM has no figure for some managers.
    internal static bool Hollow(Answers a) => a.Of(NeedNames) is var (asked, open) && asked >= 4 && open * 2 > asked;

    // Most of what an earlier reading of the same manager had is not in this one: answered, but with nothing.
    internal static bool Lost(Facts was, Facts now)
    {
        var parts = new Func<Facts, bool>[]
        {
            f => f.Coaching.Count > 0, f => f.Mental.Count > 0, f => f.Knowledge.Count > 0, f => f.Feats.Count > 0, f => f.Ties.Count > 0, f => f.Career.Count > 0, f => f.Seasons.Count > 0,
            f => f.Num("TotalGamesPlayed") > 0, f => f.Num("NumberOfClubsManaged") > 0, f => f.Text("TotalTransferFeesIn") != "", f => f.Text("LongestTimeAtClub") != "",
        };
        var had = parts.Where(p => p(was)).ToList();
        return had.Count >= 4 && had.Count(p => !p(now)) * 2 > had.Count;
    }

    internal const float AgainAfter = 20f;   // seconds until such a manager is read again
    internal const int AgainMost = 3;        // times

    // ---- the parts of a column --------------------------------------------------------------------------------------------

    internal enum K { Head, Sub, Attrs, Rows, Pair, Figures, Pitches, Lines, Jobs, Feats, Ladder, Text, Known, Ties, Gap, Split, Eleven, Legend }

    internal sealed class Bit
    {
        public K Kind;
        public string A = "", B = "";
        public bool Big, Fill;                    // Fill: takes the room left and scrolls
        public uint Ink;
        public float Height;                      // Gap, Text
        public int Most;                          // rows shown before the list scrolls (0: all)
        public List<string[]> Rows = new();
        public List<object> Tags = new();
        public List<Attr> Attrs;
        public List<Bit> Left, Right;
        public float[] Shares;                    // Figures: how wide each is beside the others
        public Action Do;                         // Head: what a click on the one of its two views (Rows) that isn't shown does, or on the role (For)
        public Attr For;                          // Head: the role the attributes under it are looked at for, a button that opens the list of roles

        public void Write(StringBuilder s)
        {
            s.Append((int)Kind).Append('|').Append(A).Append('|').Append(B).Append('|').Append(Most).Append('|');
            foreach (var r in Rows) { foreach (var c in r) s.Append(c).Append('\t'); s.Append('\n'); }
            foreach (var t in Tags) s.Append(t == null ? '0' : '1');
            if (Attrs != null) foreach (var a in Attrs) s.Append(a.Name).Append(a.Text).Append(a.Value.ToString("0.#", CultureInfo.InvariantCulture)).Append(a.Key);
            if (For != null) s.Append(For.Name).Append(For.Value.ToString("0.#", CultureInfo.InvariantCulture));
            if (Left != null) foreach (var b in Left) b.Write(s);
            if (Right != null) foreach (var b in Right) b.Write(s);
        }
    }

    // Everything a column shows, as one text: it is drawn again only when this changed.
    internal static string Sign(List<Bit> column) { var s = new StringBuilder(512); foreach (var b in column) b.Write(s); return s.ToString(); }

    private static Bit Head(string a, string b = "") => new() { Kind = K.Head, A = a, B = b };
    private static Bit Gap(float h) => new() { Kind = K.Gap, Height = h };
    private static Bit Figures(bool big, params string[][] cells) => new() { Kind = K.Figures, Big = big, Rows = cells.ToList() };
    private static Bit Rows(IEnumerable<string[]> rows) => new() { Kind = K.Rows, Rows = rows.ToList() };
    private static Bit Split(List<Bit> a, List<Bit> b) => new() { Kind = K.Split, Left = a, Right = b };

    // The columns' widths in cells of FM's grid (27 across).
    internal const float LabelW = 110;   // the words before a fact; what is longer runs into the fact (0.48.1)

    internal static int[] Cells(bool own) => own ? new[] { 6, 8, 7, 6 } : new[] { 7, 7, 7, 6 };

    // eleven: the second panel shows the best eleven in place of how they play; turn: what the switch in its heading does; roles: opens the list of roles
    internal static List<Bit>[] Columns(Facts f, bool eleven = false, Action turn = null, Action roles = null)
    {
        var c = f.Own ? Own(f) : Other(f);
        if (roles != null && Looked(f) is { } role) { c[0][0].For = role; c[0][0].B = ""; c[0][0].Do = roles; }
        if (turn == null) return c;
        if (eleven) c[1] = Team(f);
        c[1][0].Rows = new() { new[] { "Tactics", eleven ? "" : "on" }, new[] { "Best XI", eleven ? "on" : "" } };
        c[1][0].Do = turn;
        return c;
    }

    private static List<Bit> Team(Facts f)
    {
        var l = new List<Bit> { Head("All-time best XI") };
        if (f.Eleven == null || f.Eleven.Count == 0)
        {
            l.Add(new Bit { Kind = K.Lines, A = f.ElevenOpen ? "FM hasn't answered about the best eleven yet" : f.Eleven == null ? "Reading the best eleven of each season" : "FM has no best eleven for the seasons they were in charge".Replace("they were", f.Own ? "you were" : "they were") });
            return l;
        }
        string whose = f.Own ? "Your best" : "Their best", since = (f.Led.FirstOrDefault() ?? "").Trim();
        // what each figure is, in their order, each with its sign (ManagerDraw.Legend); another manager's pitch is 75 units narrower
        var says = new List<string> { f.Own ? "Average rating" : "Rating", "games", "goals" };
        bool assists = f.Eleven.Any(s => s.Assists >= 0), league = assists && f.LeagueAssists;
        if (assists) says.Add(league ? "league assists" : "assists");
        l.Add(new Bit { Kind = K.Legend, A = league ? char.ToUpperInvariant((since + " ")[0]) + (since + " ")[1..].Trim() + (f.Led.Count > 1 ? " to " + f.Led[^1].Trim() : "") : f.Led.Count > 1 ? whose + ", " + since + " to " + f.Led[^1].Trim() : (whose + " players " + since).Trim(), Rows = says.Select(w => new[] { w }).ToList() });
        // nothing scored is said of those who could be expected to, not of the keeper
        string N(double v, bool zero) => v > 0 || zero && v == 0 ? v.ToString("0", CultureInfo.InvariantCulture) : "";
        l.Add(new Bit { Kind = K.Eleven, Fill = true, Rows = f.Eleven.Select(s => new[] { s.Name, s.Spot.ToString(CultureInfo.InvariantCulture), s.Rating > 0 ? s.Rating.ToString("0.00", CultureInfo.InvariantCulture) : "", N(s.Games, false), N(s.Goals, Spots.Plain(s.Spot) != 1), N(s.Assists, Spots.Plain(s.Spot) != 1) }).ToList(), Tags = f.Eleven.Select(s => s.Tag).ToList() });
        return l;
    }

    // ---- the best eleven of a manager's players -----------------------------------------------------------------------------------
    // FM keeps none for a manager. It keeps one for each season of a club, with each man's rating, games and goals in it: those of
    // the seasons they were in charge, put together. A player who was in no season's eleven can't be in it.

    internal sealed class Pick { public string Key = "", Name = "", Season = ""; public int Spot; public double Rating = double.NaN, Games = double.NaN, Goals = double.NaN; public object Tag; }
    internal sealed class Star { public string Name = ""; public int Spot; public double Rating, Games, Goals, Assists = double.NaN, League = double.NaN; public List<string> Seasons = new(); public object Tag; }

    internal static List<Star> BestEleven(List<Pick> picks)
    {
        picks = picks.Where(p => p.Key != "" && p.Name != "" && Spots.Plain(p.Spot) != 0).ToList();
        // the shape most of the seasons had, the latest of them where that is even
        var shape = picks.GroupBy(p => p.Season).Where(g => g.Count() == 11).Select(g => (Season: g.Key, Spots: g.Select(p => p.Spot).OrderBy(Spots.Order).ToList()))
            .GroupBy(x => string.Join(",", x.Spots.Select(Spots.Plain).OrderBy(v => v))).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Max(x => x.Season), StringComparer.Ordinal)
            .FirstOrDefault()?.OrderByDescending(x => x.Season, StringComparer.Ordinal).First().Spots;
        if (shape == null) return new();
        var men = picks.GroupBy(p => p.Key).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
        {
            double games = g.Sum(p => Or0(p.Games)), rated = g.Where(p => p.Rating > 0).Sum(p => Math.Max(1, Or0(p.Games)) * p.Rating), of = g.Where(p => p.Rating > 0).Sum(p => Math.Max(1, Or0(p.Games)));
            double rating = of > 0 ? rated / of : 0;
            // a handful of games is not a career: pulled to an ordinary 6.7 as if they had twenty more
            double worth = (rated + 6.7 * 20) / (of + 20) + .02 * Math.Min(8, g.Count());
            return (Of: g.OrderByDescending(p => p.Season, StringComparer.Ordinal).First(), Spots: g.Select(p => Spots.Plain(p.Spot)).ToHashSet(), Games: games, Goals: g.Sum(p => Or0(p.Goals)), Rating: rating, Worth: worth, Seasons: g.Select(p => p.Season).Where(s => s != "").ToList());
        }).ToList();
        // every place filled first, then the most worth: each player in one place he was picked in
        int n = shape.Count, all = 1 << n;
        var best = Enumerable.Repeat(double.NegativeInfinity, all).ToArray(); best[0] = 0;
        var took = new int[men.Count][];
        for (int m = 0; m < men.Count; m++)
        {
            var t = took[m] = new int[all]; Array.Fill(t, -1);
            for (int set = all - 1; set > 0; set--)
                for (int s = 0; s < n; s++)
                {
                    if ((set & 1 << s) == 0 || !men[m].Spots.Contains(Spots.Plain(shape[s]))) continue;
                    double v = best[set ^ 1 << s] + 100 + men[m].Worth;
                    if (v > best[set] + 1e-9) { best[set] = v; t[set] = s; }
                }
        }
        int at = Array.IndexOf(best, best.Max());
        var o = new List<Star>();
        for (int m = men.Count - 1; m >= 0 && at != 0; m--)
        {
            int s = took[m][at];
            if (s < 0) continue;
            var x = men[m];
            o.Add(new Star { Name = x.Of.Name, Tag = x.Of.Tag, Spot = shape[s], Rating = x.Rating, Games = x.Games, Goals = x.Goals, Seasons = x.Seasons });
            at ^= 1 << s;
        }
        return o.OrderBy(x => Spots.Order(x.Spot)).ToList();
    }

    // Season "" is all time at the club. whole: they had it for all of that.
    internal static (List<Star> Men, List<string> Led) Chosen(List<Pick> picks, bool whole, int began)
    {
        var ever = BestEleven(picks.Where(p => p.Season == "").ToList());
        string since = began > 1900 ? "since " + began.ToString(CultureInfo.InvariantCulture) : "";
        if (whole && ever.Count == 11) return (ever, new() { since });
        var seasons = picks.Where(p => p.Season != "").ToList();
        var men = BestEleven(seasons);
        if (men.Count > 0) return (men, seasons.Select(p => p.Season.Split('|')[0]).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList());
        return whole ? (ever, new() { since }) : (new(), new());
    }

    // ---- assists: FM's best elevens have none, each player's own career has -------------------------------------------------------

    // A season at the club, from the list on FM's own Career Stats page. The page's line counts league games only (its last line is
    // FM's "career league appearances"); the table under it has a row for each kind of competition. Games, Goals and Assists here
    // are of all of them together (Add), League... of the line. Year: the one the season began in; Sure: FM wrote it as two years.
    internal sealed class Spell
    {
        public int Year; public bool Sure;
        public double Games = double.NaN, Starts = double.NaN, Goals = double.NaN, Assists = double.NaN;
        public double LeagueGames = double.NaN, LeagueGoals = double.NaN, LeagueAssists = double.NaN;
        public readonly List<Comp> Rows = new();
    }

    internal sealed class Comp { public string Kind = ""; public double Starts = double.NaN, Subs = double.NaN, Goals = double.NaN, Assists = double.NaN; }

    // "2032/33", "32/33", "2033": the year a season began in; 0 where there is none
    internal static int SeasonStart(string s)
    {
        var m = Regex.Match(s ?? "", @"\d{4}|\d{2}(?=\s*/\s*\d{2}(?!\d))");
        if (!m.Success) return 0;
        int y = int.Parse(m.Value, CultureInfo.InvariantCulture);
        return y >= 100 ? y : y < 60 ? 2000 + y : 1900 + y;
    }

    // What each season's kinds of competition come to for the club. FM has a row of the club's games together among them ("Overall
    // (Club)": league, cups and continental, not the friendlies and the national team's games that have rows too), and where there
    // is one it is the answer. It is known by its name, else by its figures: in every season there is, they are the sum of the same
    // other rows. (0.11 and 0.12 looked for the sum of all other rows, found none, and counted nearly everything twice.) Without
    // such a row the others are added up, those for the club's own games.
    internal static void Add(List<Spell> seasons)
    {
        static double[] Of(Comp c) => c == null ? new double[4] : new[] { Or0(c.Starts), Or0(c.Subs), Or0(c.Goals), Or0(c.Assists) };
        static string Key(Spell s, int i) => s.Rows[i].Kind != "" ? s.Rows[i].Kind : "#" + i;   // FM lists the kinds in one order
        static Comp Row(Spell s, string key) { for (int i = 0; i < s.Rows.Count; i++) if (Key(s, i) == key) return s.Rows[i]; return null; }
        static bool Other(string kind) => new[] { "friendl", "non comp", "non-comp", "international" }.Any(w => kind.Contains(w, StringComparison.OrdinalIgnoreCase));
        var many = seasons.Where(s => s.Rows.Count > 1).ToList();
        var kinds = many.SelectMany(s => s.Rows.Select((_, i) => Key(s, i))).Distinct().Take(10).ToList();
        string all = kinds.FirstOrDefault(k => k.StartsWith("overall", StringComparison.OrdinalIgnoreCase));
        if (all == null)
        {
            var of = kinds.Select(k => many.Select(s => Of(Row(s, k))).ToList()).ToList();
            double Games(int k) => of[k].Sum(v => v[0] + v[1]);
            bool Sum(int k)
            {
                for (int some = 1; some < 1 << kinds.Count; some++)
                    if ((some & 1 << k) == 0 && Enumerable.Range(0, many.Count).All(y => Enumerable.Range(0, 4).All(j => of[k][y][j] == Enumerable.Range(0, kinds.Count).Sum(x => (some & 1 << x) != 0 ? of[x][y][j] : 0)))) return true;
                return false;
            }
            int most = Enumerable.Range(0, kinds.Count).Where(k => Games(k) > 0).OrderByDescending(Games).Take(3).Where(Sum).DefaultIfEmpty(-1).First();
            if (most >= 0) all = kinds[most];
        }
        foreach (var s in seasons)
        {
            var l = s.Rows.Where((r, i) => Key(s, i) == all && !double.IsNaN(r.Starts)).Take(1).ToList();
            if (l.Count == 0) l = s.Rows.Where((r, i) => Key(s, i) != all && !Other(r.Kind) && !double.IsNaN(r.Starts)).ToList();
            if (l.Count == 0) continue;
            s.Starts = l.Sum(r => r.Starts); s.Games = s.Starts + l.Sum(r => Or0(r.Subs)); s.Goals = l.Sum(r => Or0(r.Goals)); s.Assists = l.Sum(r => Or0(r.Assists));
        }
    }

    // Puts a man's assists beside the games and goals FM's best eleven gives him. lines: his seasons at the club; now: this season,
    // which FM may not have among them yet; began: the first year FM's best elevens know of. The seasons whose games and goals are
    // exactly FM's own are the ones it counted, and the assists are theirs: all since then, or some years in a row (FM doesn't keep
    // every club's from the start), or the seasons he was picked in. Where none are, all of his seasons since then: near FM's games,
    // or more than those, and then the three figures are all his career's, so that they belong together. With fewer games than FM's
    // something is missing, and he has no assists. League: his league assists in the same years. Returns what was found, for the log.
    internal static string Assist(Star man, List<Spell> lines, Spell now, int began)
    {
        var from = man.Seasons.Select(SeasonStart).Where(y => y > 0).ToHashSet();
        List<Spell> Of(int late)
        {
            var l = lines.Where(x => x.Year > 0 && (from.Count > 0 ? from.Contains(x.Year - late) : x.Year - late >= began)).OrderBy(x => x.Year).ToList();
            if (now?.Games > 0 && !lines.Any(x => x.Year - late == now.Year) && (from.Count == 0 || from.Contains(now.Year))) l.Add(now);
            return l;
        }
        // a single year may be the one a season began or ended in
        var ways = (lines.Any(x => x.Sure) ? new[] { 0 } : new[] { 0, 1 }).Select(Of).Where(l => l.Count > 0).ToList();
        man.Assists = man.League = double.NaN;
        string games = man.Games.ToString("0", CultureInfo.InvariantCulture);
        if (ways.Count == 0) return games + "/none";
        static bool Knows(IEnumerable<Spell> l, Func<Spell, double> of) => l.All(x => !double.IsNaN(of(x)));
        if (ways[0].Any(x => !double.IsNaN(x.LeagueAssists))) man.League = ways[0].Sum(x => Or0(x.LeagueAssists));

        foreach (var (count, goals, assists, what) in new (Func<Spell, double>, Func<Spell, double>, Func<Spell, double>, string)[]
            { (x => x.Games, x => x.Goals, x => x.Assists, "same"), (x => x.Starts, x => x.Goals, x => x.Assists, "same, starts only"), (x => x.LeagueGames, x => x.LeagueGoals, x => x.LeagueAssists, "same, league only") })
            foreach (var l in ways)
                for (int n = l.Count; n > 0; n--)
                    for (int i = l.Count - n; i >= 0; i--)
                    {
                        var some = l.GetRange(i, n);
                        if (!Knows(some, count) || !Knows(some, assists) || some.Sum(count) != man.Games) continue;
                        if (!double.IsNaN(man.Goals) && some.Sum(x => Or0(goals(x))) != man.Goals) continue;
                        man.Assists = some.Sum(assists);
                        return $"{games} {what}{(n < l.Count ? $", {some[0].Year} to {some[^1].Year}" : "")}";
                    }

        var full = ways.Where(l => Knows(l, x => x.Games) && Knows(l, x => x.Assists)).OrderBy(l => Math.Abs(l.Sum(x => x.Games) - man.Games)).FirstOrDefault();
        if (full == null) return $"{games}/league {ways[0].Sum(x => Or0(x.LeagueGames)):0} only";
        double sum = full.Sum(x => x.Games), scored = full.Sum(x => Or0(x.Goals));
        string said = $"{games}/{sum:0}";
        if (Math.Abs(sum - man.Games) <= man.Games * .1 + 3 && !(Math.Abs(scored - man.Goals) > man.Goals * .1 + 2)) { man.Assists = full.Sum(x => x.Assists); return said + " near"; }
        if (sum < man.Games) return said + " fewer";
        man.Assists = full.Sum(x => x.Assists); man.Games = sum; man.Goals = scored;
        return said + " his career's";
    }

    // His league assists at the club from the short list on his profile, which has a line for each stay there ("30-34"): for a man
    // whose seasons FM didn't give. Only where every stay began when FM's best elevens did, or later.
    internal static double Stays(List<(string Years, double Assists)> stays, int began)
    {
        if (stays.Count == 0) return double.NaN;
        foreach (var (years, n) in stays)
        {
            var m = Regex.Match(years ?? "", @"^\s*(\d{4}|\d{2})(?!\d)");
            int y = m.Success ? int.Parse(m.Value, CultureInfo.InvariantCulture) : 0;
            if (y is > 0 and < 100) y += y < 60 ? 2000 : 1900;
            if (y < began || double.IsNaN(n)) return double.NaN;
        }
        return stays.Sum(x => x.Assists);
    }

    // One count for the whole eleven: assists in all competitions, or, where FM has those of too few of them, everyone's in the
    // league, and the word over the pitch says so. games, goals: FM's own, which stand beside league assists.
    internal static bool LeagueOnly(List<Star> men, Func<Star, (double Games, double Goals)> own)
    {
        int know = men.Count(m => !double.IsNaN(m.Assists));
        if (know * 4 >= men.Count * 3 || men.Count(m => !double.IsNaN(m.League)) <= know) return false;
        foreach (var m in men) { (m.Games, m.Goals) = own(m); m.Assists = m.League; }
        return true;
    }

    // ---- where the eleven stand -----------------------------------------------------------------------------------------------------

    internal const float Disc = 44, NameH = 17, FiguresH = 15, ManH = Disc + 2 + NameH + FiguresH;   // a player: picture, name, figures

    // X: the middle of the picture; Y: its top; At: the middle of his words under it; Name: as it is written; Fit: its size, of
    // NameSize; PillX, PillY: the left and the top of his rating, on a corner of the picture
    internal const float NameSize = 12.5f, LeastFit = .84f, PillW = 34, PillH = 16;
    internal readonly record struct Stood(float X, float Y, float At, string Name, float Fit, float PillX, float PillY);

    // Any formation on a pitch w by h, attacking up. Only the lines that have players in the middle take room, spread evenly, so
    // six lines fit as well as four; wing-backs, and wingers with no one between them, stand between two lines. The wide men of
    // a line stand forward of it by the height of the words, and the middle one of three behind it, so neighbours' names and
    // figures are not beside each other. No name is ever cut (owner 23 Dec 00:32; his 0.13 picture had "Christopher Bonsu B..." at the
    // touchline): the words move aside under the picture into the room there is (ClubPlan.Write), then the names of that height
    // are written a little smaller, and only then has the longest an initial. figures: how wide each man's are.
    internal static Stood[] Stand(IReadOnlyList<int> spots, IReadOnlyList<string> names, IReadOnlyList<float> figures, float w, float h)
    {
        int n = spots.Count;
        var at = spots.Select(Spots.Line).Select(l => l.Row < 0 ? (Row: 4, Side: 0) : l).ToArray();
        const float words = NameH + FiguresH + 2, low = 8;
        bool Middle(int row) => at.Any(a => a.Row == row && (a.Side == 0 || row == 6));
        bool Wings(int row) => at.Any(a => a.Row == row && a.Side != 0 && row != 6);
        var rows = at.Select(a => a.Row).Where(r => r != 2).Append(0).Append(1).Distinct().OrderBy(r => r).ToList();
        // wide men with no one between them share the space of the lines around them, unless those have wide men too
        bool Between(int r, int k) => r > 1 && k < rows.Count - 1 && !Middle(r) && !Wings(2) && Middle(rows[k - 1]) && Middle(rows[k + 1]) && !(rows[k - 1] > 1 && Wings(rows[k - 1])) && !Wings(rows[k + 1]);
        var lines = rows.Where((r, k) => !Between(r, k)).ToList();
        int last = lines[^1];
        float top = last != 6 && at.Any(a => a.Row == last && a.Side != 0) ? 10 + words : 10;
        float gap = (h - top - low - ManH) / Math.Max(1, lines.Count - 1), step = Math.Max(0, Math.Min(words, gap - ManH - 1));
        float Down(int row)
        {
            int k = lines.IndexOf(row), under = lines.Count(r => r < row) - 1;
            return h - low - ManH - (k >= 0 ? k * gap : under * gap + Math.Max(gap / 2, ManH + 1));
        }
        var x = new float[n]; var y = new float[n];
        foreach (var line in Enumerable.Range(0, n).GroupBy(i => at[i].Row))
        {
            int row = line.Key;
            float SideOf(int i) => row == 6 && at[i].Side != 0 ? at[i].Side : (spots[i] & Spots.LeftOf) != 0 ? -1 : (spots[i] & Spots.RightOf) != 0 ? 1 : 0;
            var mid = line.Where(i => at[i].Side == 0 || row == 6).OrderBy(SideOf).ToList();
            var wing = line.Where(i => at[i].Side != 0 && row != 6).ToList();
            float across = mid.Count <= 1 ? 0 : mid.Count == 2 ? (wing.Count > 0 ? .27f : .32f) : mid.Count == 3 ? (wing.Count > 0 ? .17f : .26f) : .7f / (mid.Count - 1);
            for (int k = 0; k < mid.Count; k++)
            {
                int i = mid[k];
                x[i] = w * (.5f + (mid.Count == 1 ? SideOf(i) * .14f : (k - (mid.Count - 1) / 2f) * across));
                bool inner = mid.Count == 3 ? k == 1 : mid.Count > 3 && k % 2 == 1;
                // the middle one behind the two beside him; of three strikers ahead of them
                y[i] = Down(row) + (mid.Count > 2 && inner == (row != 6) ? step : 0);
            }
            foreach (int i in wing)
            {
                x[i] = w * (.5f + at[i].Side * (mid.Count > 2 ? .375f : .35f));
                y[i] = row == 2 ? Down(1) - Math.Max(ManH + 1, Math.Min(gap * .62f, ManH + 16)) : lines.Contains(row) ? Down(row) - words : Down(row);
            }
        }
        var o = Enumerable.Range(0, n).Select(i => new ClubPlan.Stood(x[i], y[i], x[i], 1)).ToArray();
        var said = names.ToArray(); var much = new int[n];
        while (true)
        {
            ClubPlan.Write(o, said, w, Disc, NameH + FiguresH, 0, figures, 0, NameSize);
            int longest = Enumerable.Range(0, n).Where(i => o[i].Fit < LeastFit - .001f && much[i] < 3 && Short(names[i], 0) != names[i]).OrderByDescending(i => ClubPlan.NameWide(said[i])).DefaultIfEmpty(-1).First();
            if (longest < 0) break;
            said[longest] = Short(names[longest], much[longest]++);
        }
        var pill = Pills(o, o.Select((a, i) => Math.Max(figures[i], ClubPlan.NameWide(said[i]) * a.Fit) / 2 + 3).ToArray(), w);
        return o.Select((a, i) => new Stood(a.X, a.Y, a.At, said[i], a.Fit, pill[i].X, pill[i].Y)).ToArray();
    }

    // Where each man's rating goes on his picture: its upper right corner, or the upper left, a little higher or lower, where a
    // neighbour's name, picture or rating is in the way of that. half: half the width of each man's words.
    private static (float X, float Y)[] Pills(ClubPlan.Stood[] at, float[] half, float w)
    {
        const float mid = 8;   // from the middle of the face, which stays clear
        float Shared(float l, float t, float r, float d, float l2, float t2, float r2, float d2) => Math.Max(0, Math.Min(r, r2) - Math.Max(l, l2)) * Math.Max(0, Math.Min(d, d2) - Math.Max(t, t2));
        var o = new (float X, float Y)[at.Length];
        for (int i = 0; i < at.Length; i++)
        {
            float least = float.MaxValue;
            foreach (float dy in new[] { -1f, -4f, 3f })
                foreach (float dx in new[] { mid, -mid - PillW, mid - 3, 3 - mid - PillW })
                {
                    float x = at[i].X + dx, y = at[i].Y + dy, r = x + PillW, d = y + PillH, over = Math.Max(0, 2 - x) * PillH + Math.Max(0, r - w + 2) * PillH;
                    for (int j = 0; j < at.Length; j++)
                    {
                        if (j == i) continue;
                        over += Shared(x, y, r, d, at[j].At - half[j], at[j].Y + Disc + 2, at[j].At + half[j], at[j].Y + ManH) + Shared(x, y, r, d, at[j].X - Disc / 2, at[j].Y, at[j].X + Disc / 2, at[j].Y + Disc);
                        if (j < i) over += Shared(x, y, r, d, o[j].X, o[j].Y, o[j].X + PillW, o[j].Y + PillH);
                    }
                    if (over < least - .01f) (least, o[i]) = (over, (x, y));
                }
        }
        return o;
    }

    // "Christopher Bonsu Baah": "C. Bonsu Baah", then "C. Baah", then "Baah". A name of one word stays.
    internal static string Short(string name, int much)
    {
        var p = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length < 2) return name ?? "";
        return (much == 2 ? "" : p[0].Substring(0, char.IsHighSurrogate(p[0][0]) ? 2 : 1) + ". ") + (much > 0 ? p[^1] : string.Join(" ", p.Skip(1)));
    }

    // In the job when FM's records start (the game's first day), or within its first months
    internal static bool Began((int Year, int Month, int Day) job, (int Year, int Month, int Day) game) =>
        job.Year > 1900 && game.Year > 1900 && job.Year * 12 + job.Month <= game.Year * 12 + game.Month + 2;

    // Whether they had the club for most of a season: "2033/34" from August to May, "2033" from March to October.
    internal static bool InCharge(string season, (int Year, int Month, int Day) from, (int Year, int Month, int Day) to)
    {
        var m = Regex.Match(season ?? "", @"(\d{4})(\s*[/-]\s*\d{2,4})?");
        if (!m.Success || from.Year < 1900) return false;
        int y = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        bool two = m.Groups[2].Success;
        int a = y * 12 + (two ? 8 : 3), b = a + (two ? 9 : 7), f = from.Year * 12 + from.Month, t = to.Year < 1900 ? int.MaxValue : to.Year * 12 + to.Month;
        return Math.Min(b, t) - Math.Max(a, f) >= (two ? 5 : 4);
    }

    // "7 U21 caps / 1 goal" under the word Caps: "7 U21, 1 goal"
    internal static string Capped(string s) => Regex.Replace(Regex.Replace(s ?? "", @"(?<=\d( U\d\d)?) caps?\b", ""), @"\s+/\s+", ", ").Trim();

    private static List<Bit>[] Other(Facts f)
    {
        var a = new List<Bit> { Head("Attributes", KeySaid(f)), Abilities(f) };
        a.Add(Gap(6)); a.Add(Head("Person")); a.Add(Rows(Person(f)));

        var b = new List<Bit> { Head("Playing style") };
        b.Add(new Bit { Kind = K.Pitches, A = f.Text("PreferredFormationString"), B = f.Text("PreferredOutOfPossessionFormationString") });
        b.Add(Gap(9));
        b.Add(Figures(false, Cell("Style", V(f, "MostLikelyTacticalStyle")), Cell("Mentality", V(f, "PreferredMentality")), Cell("Pressing", V(f, "PreferredPressing")), Cell("Marking", V(f, "PreferredMarking"))));
        b[^1].Shares = new[] { 1.5f, 1.25f, 1.38f, .58f };   // "Control Possession", "Much More Often"
        b.Add(Gap(15)); b.Add(Head("Tendencies"));
        b.Add(new Bit
        {
            Kind = K.Split, Fill = true,
            Left = new() { new Bit { Kind = K.Sub, A = "Preferred" }, Lines(f.Tends, Green, f) },
            Right = new() { new Bit { Kind = K.Sub, A = "Avoided" }, Lines(f.TendsNot, Red, f) },
        });

        var c = Deals(f, 15);
        var (left, right) = SetPieces(f);
        if (left.Count + right.Count > 0) { c.Add(Gap(15)); c.Add(Head("Set pieces")); c.Add(Split(new() { Rows(left) }, new() { Rows(right) })); }
        string bond = V(f, "RelationshipWithHuman.RelationshipString"), opinion = f.Text("RelationshipWithHuman.OpinionOfHuman");
        c.Add(Gap(15)); c.Add(Head("Relationship with you"));
        c.Add(Rows(new[] { new[] { "Relationship", bond } }.Concat(opinion == "" ? Array.Empty<string[]>() : new[] { new[] { "Opinion", opinion } })));
        Story(f, c, 15);

        var d = new List<Bit> { Head("Career", f.Career.Count == 0 ? "" : Count(f.Num("NumberOfClubsManaged"), "club managed", "clubs managed")) };
        d.Add(new Bit { Kind = K.Jobs, Most = 9, Rows = f.Career.Select(j => new[] { j.Years, j.Club, j.Role }).ToList(), Tags = f.Career.Select(j => j.Tag).ToList(), A = f.Settled ? "No data" : "" });
        Honours(f, d, 15);
        return new[] { a, b, c, d };
    }

    private static List<Bit>[] Own(Facts f)
    {
        var a = new List<Bit> { Head("Attributes", KeySaid(f)), Abilities(f) };
        a.Add(Gap(7)); a.Add(Head("Person")); a.Add(Rows(Person(f)));
        var far = new List<string[]>();
        void Far(string what, string v) { if (v != "" && v != "-") far.Add(new[] { what, v }); }
        Far("Longest spell", Days(First(f.Text("LongestTimeAtClub"), f.Text("ClubManagedLongestPeriod"))));
        Far("Nations led", Whole(f.Num("NumberOfNationsManaged")));
        Far("Earned", Cash(f, "HumanTotalCareerEarnings"));
        double days = f.Num("HumanTotalGameDays");
        Far("Days managed", days > 0 ? Count(days, "day", "days") : "");
        if (far.Count > 0) { a.Add(Gap(7)); a.Add(Head("Career totals")); a.Add(Rows(far)); }

        var b = new List<Bit> { Head("Playing style") };
        b.Add(Figures(false, Cell("Style", V(f, "MostLikelyTacticalStyle")), Cell("In possession", V(f, "PreferredFormationString")), Cell("Out of possession", V(f, "PreferredOutOfPossessionFormationString"))));
        b.Add(Gap(17)); b.Add(Head("Reputation", f.Known.Count > 0 ? f.Known.Count.ToString(CultureInfo.InvariantCulture) : ""));
        b.Add(new Bit { Kind = K.Known, Fill = true, Tags = f.Known.ToList(), A = f.Settled ? "Nothing yet" : "" });

        var c = Deals(f, 17);
        c.Add(Gap(17)); c.Add(Head("Closest relationships", f.Ties.Count > 7 ? $"{f.Ties.Count} people" : ""));
        c.Add(new Bit { Kind = K.Ties, Most = 7, Rows = f.Ties.Select(t => new[] { t.Name, t.Text }).ToList(), Tags = f.Ties.Select(t => t.Tag).ToList(), A = f.AllIn ? "None" : "" });
        Story(f, c, 17);

        var clubs = f.Seasons.Select(s => s.Club).Where(x => x != "").Distinct().ToList();
        var d = new List<Bit> { Head("Season history", clubs.Count == 1 ? clubs[0] : "") };
        d.Add(new Bit { Kind = K.Feats, Most = 9, Rows = f.Seasons.Select(s => new[] { s.Year, SeasonText(s, clubs.Count > 1), Ended(s, f.Today), Haul(s) }).ToList(), A = f.Settled ? "No season yet" : "" });
        Honours(f, d, 17);
        return new[] { a, b, c, d };
    }

    // ---- the roles -------------------------------------------------------------------------------------------------------------

    // FM's own staff page has the jobs in a list beside the attributes, and lights the attributes that count for the one picked. Outlier's page
    // of a manager had neither until the owner asked (1 Jan 2027, on 0.54.0: "Manager screens should show attributes, and be able to change
    // roles"). FM's words for the kinds, in the order of its buttons.
    internal static readonly string[] Kinds = { "Managerial", "Coaching", "Scouting", "Medical" };

    internal static List<Attr> RolesOf(Facts f) => f.Roles.Where(r => r.Name != "").GroupBy(r => r.Name).Select(g => g.First()).ToList();

    // Which of the roles is the job they have: the longest name that is part of what FM calls it ("Under 21s Manager" is "Manager"); null: none
    internal static Attr JobOf(Facts f)
    {
        string job = f.Text("JobString");
        return RolesOf(f).Where(r => job.Contains(r.Name, StringComparison.OrdinalIgnoreCase)).OrderByDescending(r => r.Name.Length).FirstOrDefault();
    }

    // The role the attributes are looked at for: the one picked, else their job. One who has none of FM's jobs (out of work) is looked at
    // for the first of the list, which is "Manager"
    internal static Attr Looked(Facts f) => RolesOf(f).FirstOrDefault(r => r.Name == f.Role) ?? JobOf(f) ?? RolesOf(f).FirstOrDefault();

    // Whether someone FM only says to manage a national team does: FM says so of its scouts, coaches and physios too (0.49.0: a scout of the
    // Netherlands had a manager's page). null: not known yet. FM's names for the roles come one by one, and "Manager" is part of "Assistant Manager"
    internal static bool? Manages(Facts f)
    {
        if (JobOf(f) is not { } job || job.Name != f.Text("JobString") && (f.Roles.Any(r => r.Name == "") || f.Roles.All(r => r.Kind != "Coaching"))) return null;
        return job.Kind == "Managerial";
    }

    // The list of roles in two columns, the kinds that belong together under each other
    internal static List<(string Kind, List<Attr> Roles)>[] RoleList(Facts f)
    {
        var all = RolesOf(f);
        var parts = Kinds.Select(k => (Kind: k, Roles: all.Where(r => r.Kind == k).ToList())).Where(p => p.Roles.Count > 0).ToList();
        int half = (all.Count + parts.Count + 1) / 2, n = 0, cut = 0;
        // as even as it goes without parting a kind
        while (cut < parts.Count && (cut == 0 || n + (parts[cut].Roles.Count + 1) / 2 < half)) n += parts[cut++].Roles.Count + 1;
        return new[] { parts.Take(cut).ToList(), parts.Skip(cut).ToList() };
    }

    private static string KeySaid(Facts f) => AllOf(f).Any(x => x.Key) ? "Edge line: key attribute for the job" : "";
    internal static IEnumerable<Attr> AllOf(Facts f) => new[] { f.Coaching, f.Mental, f.Knowledge, f.Analysis, f.Medical }.SelectMany(l => l);

    // FM gives who has no such attribute a 0 (they go from 1 to 20)
    private static bool Has(Attr a) => a.Value > 0 || a.Text is not ("" or "0" or "-");

    // Every attribute, under the names and in the order of the staff pop-up (StaffCardPlan), the ones that count for the role lit
    private static Bit Abilities(Facts f)
    {
        Bit Of(IEnumerable<Attr> l) => new() { Kind = K.Attrs, Attrs = f.Needs == null ? l.ToList() : l.Select(a => new Attr { Name = a.Name, Text = a.Text, Value = a.Value, Key = f.Needs.Contains(a.Name) }).ToList() };
        var left = new List<Bit> { new() { Kind = K.Sub, A = "Coaching" }, Of(f.Coaching) };
        var right = new List<Bit> { new() { Kind = K.Sub, A = "Mental" }, Of(f.Mental) };
        if (f.Knowledge.Count > 0) { right.Add(new() { Kind = K.Sub, A = "Knowledge" }); right.Add(Of(f.Knowledge)); }
        var more = f.Analysis.Concat(f.Medical).ToList();
        if (more.Any(Has)) { left.Add(new() { Kind = K.Sub, A = "Analysis and medical" }); left.Add(Of(more)); }
        string badge = f.Text("CoachingBadges.CoachingQualificationBadgeString");
        if (f.Own && badge != "")
        {
            int level = Ladder(badge);
            string study = f.Num("CoachingBadges.IsTakingCoachingCourse") > 0 ? f.Text("CoachingBadges.CoachingQualificationStudyString") : "";
            right.Add(Gap(4)); right.Add(new() { Kind = K.Sub, A = "Qualification" });
            right.Add(new() { Kind = K.Ladder, A = badge, B = study != "" ? study : level == Badges ? "Highest level" : "", Most = level });
        }
        return Split(left, right);
    }

    internal const int Badges = 7;   // FM's ladder: National C, B, A, Continental C, B, A, Pro
    // From the badge's name: FM's number for it does not rise with the badge (a Continental Pro Licence came as 1). -1: no ladder drawn
    internal static int Ladder(string badge)
    {
        var m = Regex.Match(badge ?? "", @"\b(National|Continental)\s+(Pro|A|B|C)\b", RegexOptions.IgnoreCase);
        if (!m.Success) return -1;
        int step = m.Groups[2].Value.ToUpperInvariant() switch { "PRO" => 4, "A" => 3, "B" => 2, _ => 1 };
        return step == 4 ? Badges : step + (m.Groups[1].Value.StartsWith("C", StringComparison.OrdinalIgnoreCase) ? 3 : 0);
    }

    private static List<string[]> Person(Facts f)
    {
        var l = new List<string[]>();
        void Add(string what, string v) { if (v != "") l.Add(new[] { what, v }); }
        Add("Personality", V(f, "Personality"));
        if (!f.Own) Add("Media handling", V(f, "MediaHandling"));      // the word the other staff cards have; "Media relationship" needs 122 of LabelW
        Add("Languages", Languages(V(f, "LanguagesSpokenText"), f.Own ? 40 : 52));
        // the header of your own has no room for them
        string caps = f.Text("InternationalCapsAndGoalsString");
        if (f.Own && caps.Any(char.IsDigit)) Add("Caps", caps);
        Add("Born", string.Join(", ", new[] { f.Text("CityOfBirth.Name"), f.Text("NationOfBirth.Name") }.Where(x => x != "")));
        if (!f.Own) Add("Qualification", V(f, "CoachingBadges.CoachingQualificationBadgeString"));
        string clubs = f.Text("FavouredClubs.FavouredClubsListString");
        Add(clubs.Contains(',') ? "Favoured clubs" : "Favoured club", clubs);
        if (!f.Own)
        {
            double soon = f.Num("ShortTermPlanListCount"), later = f.Num("LongTermPlanListCount");
            if (!double.IsNaN(soon) || !double.IsNaN(later)) Add("Plans", Plans(Math.Max(0, Or0(soon)), Math.Max(0, Or0(later))));
        }
        return l;
    }

    // Without how well each is spoken where the line has no room for it
    internal static string Languages(string s, int room) => s.Length <= room ? s : Regex.Replace(s, @"\s*\([^)]*\)", "");

    internal static string Plans(double soon, double later) =>
        soon + later <= 0 ? "No plans for the future" : string.Join(", ", new[] { soon > 0 ? $"{soon:0} short-term" : "", later > 0 ? $"{later:0} long-term" : "" }.Where(x => x != ""));

    private static List<Bit> Deals(Facts f, float gap) => new()
    {
        Head("Transfers", "Whole career"),
        // FM names a manager's sums from the seller's side: "In" is what was paid for the players bought
        Figures(true, Cell("Bought", W(f, "NumberOfPlayersBought")), Cell("Spent", M(f, "TotalTransferFeesIn")), Cell("Sold", W(f, "NumberOfPlayersSold")), Cell("Received", M(f, "TotalTransferFeesOut"))),
        Gap(8),
        Figures(false, Peak(f, true), Peak(f, false), Cell("Agent fees", M(f, "TotalAgentFees")), Cell("Released", W(f, "NumberOfPlayersReleased"))),
        Gap(gap),
        Head("Hall of fame", "Best place reached"),
        Figures(true, Cell("By nationality", R(f, "HighestNationalityRanking")), Cell("In the nation", R(f, "HighestNationRanking")), Cell("On the continent", R(f, "HighestContinentRanking")), Cell("In the world", R(f, "HighestWorldRanking"))),
    };

    // FM had no record signing or sale for either manager the owner opened (0.10.16, 22 Dec): what the totals say stands there then.
    private static string[] Peak(Facts f, bool bought)
    {
        if (!f.AllIn || Any(f, "HighestFeeSpent") || Any(f, "HighestFeeReceived")) return bought ? Cell("Record signing", M(f, "HighestFeeSpent")) : Cell("Record sale", M(f, "HighestFeeReceived"));
        double paid = Sum(f, "TotalTransferFeesIn"), got = Sum(f, "TotalTransferFeesOut"), n = f.Num("NumberOfPlayersBought");
        if (bought) return Cell("Average fee paid", paid >= 0 && n > 0 ? Shown(f, paid / n) : "-");
        return double.IsNaN(paid) || double.IsNaN(got) ? Cell("Net spend", "-") : Cell(got > paid ? "Net profit" : "Net spend", Shown(f, Math.Abs(paid - got)));
    }

    // A sum in the money shown: a bare one of FM's at its rate, or read from its text ("\u00a3614M", as 0.10.20 had them)
    private static double Sum(Facts f, string path)
    {
        double v = f.Num(path);
        if (!double.IsNaN(v)) return v * Exchange(f);
        return OfferFigures.Money(f.Text(path), out v, out _) ? v : double.NaN;
    }
    private static string Shown(Facts f, double v) => TransferPlan.Money(v, Symbol(f));
    private static string Symbol(Facts f) { string s = OfferFigures.Sign(f.Text(f.Contract + "Wage.DisplayValue")); return s == "" ? "\u00a3" : s; }
    private static double Exchange(Facts f) => OfferFigures.Money(f.Text(f.Contract + "Wage.DisplayValue"), out double shown, out _) ? Rate(f.Num(f.Contract + "Wage"), shown) : 1;
    private static bool Any(Facts f, string path) => f.Num(path) > 0 || double.IsNaN(f.Num(path)) && Sum(f, path) > 0;

    private static (List<string[]> Left, List<string[]> Right) SetPieces(Facts f)
    {
        List<string[]> Of(params (string What, string Path)[] l) => l.Select(x => new[] { x.What, f.Text(x.Path) }).Where(x => x[1] != "").ToList();
        if (f.Text("HasSetPiecePreferences") != "" && f.Num("HasSetPiecePreferences") == 0) return (new(), new());
        return (Of(("Delivery", "SetPieceDeliveryPreferenceString"), ("Aim for", "SetPieceAimForPreferenceString"), ("Attackers", "SetPieceAttackingNumbersPreferenceString"), ("Line", "SetPieceDefensiveLinePreferenceString")),
                Of(("Marking", "SetPieceMarkingPreferenceString"), ("Posts", "SetPiecePostDefencePreferenceString"), ("Defenders", "SetPieceDefensiveNumbersPreferenceString")));
    }

    private static void Story(Facts f, List<Bit> c, float gap)
    {
        string body = string.Join("\n", new[] { f.Text("PlayerBiographyDescriptionHeader"), f.Text("PlayerBiographyDescriptionBody") }.Where(x => x != "")).Trim();
        if (body == "" && f.AllIn) return;
        c.Add(Gap(gap)); c.Add(Head("Biography")); c.Add(new Bit { Kind = K.Text, A = body, Fill = true });
    }

    private static void Honours(Facts f, List<Bit> d, float gap)
    {
        d.Add(Gap(gap)); d.Add(Head("Honours", Tally(f)));
        d.Add(new Bit { Kind = K.Feats, Fill = true, Rows = Grouped(f.Feats).Select(x => new[] { x.Year > 0 ? x.Year.ToString(CultureInfo.InvariantCulture) : "", x.Text, x.Times > 1 ? "x" + x.Times : "", "" }).ToList(), A = f.AllIn ? "None" : "" });
    }

    // FM's texts carry their links inside: "\x01<data>\x02Arsenal\x01 legend \x01<data>\x02Mikel Arteta\x01 was born": the words, all of
    // them. (Fm.Text takes the first link's name alone, which is right for a name.)
    private static readonly Regex Tag = new(@"</?(?:b|i|u|color|size|link|sprite|nobr|style|font|material)(?:[ =][^>]*)?/?>", RegexOptions.IgnoreCase), Spaces = new(" {2,}");
    internal static string Prose(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.IndexOf('\x02') >= 0)
        {
            var o = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\x01') { if (s[i] != '\x02') o.Append(s[i]); continue; }
                int words = s.IndexOf('\x02', i + 1), next = s.IndexOf('\x01', i + 1);
                if (words < 0 || next >= 0 && next < words) continue;   // no link: the mark alone
                int end = s.IndexOf('\x01', words + 1);
                if (end < 0) end = s.Length;
                o.Append(s, words + 1, end - words - 1);
                i = end;
            }
            s = o.ToString();
        }
        return Spaces.Replace(Tag.Replace(s, ""), " ").Trim();
    }

    internal static string Tally(Facts f) => string.Join(", ", new[]
    {
        Count(f.Num("CareerMilestonesSummary.MilestoneAwardCount"), "award", "awards"),
        Count(f.Num("CareerMilestonesSummary.MilestoneHonoursCount"), "honour", "honours"),
        Count(f.Num("CareerMilestonesSummary.MilestoneLandmarksCount"), "landmark", "landmarks"),
    }.Where(x => x != ""));

    // The same honour once, with its last year and how often: "2032 Premier League winners x5". Transfers are no honour.
    internal const int Transfers = 2;
    internal static List<(int Year, string Text, int Times)> Grouped(IEnumerable<Feat> feats) => feats
        .Where(x => x.Category != Transfers && x.Text != "")
        .Select(x => (Text: Undated(x.Text, out int y), Year: x.Year > 0 ? x.Year : y))
        .Where(x => x.Text != "")
        .GroupBy(x => x.Text, StringComparer.OrdinalIgnoreCase)
        .Select(g => (Year: g.Max(x => x.Year), g.First().Text, Times: g.Count()))
        .OrderByDescending(x => x.Year).ThenByDescending(x => x.Times).ToList();

    // "2031/32 Premier League winners" and "Premier League winners (2032)": the words, and the year the season ended.
    private static readonly Regex Before = new(@"^\s*(\d{4})(?:\s*[/-]\s*(\d{2,4}))?\s*[:,-]?\s+"), After = new(@"[\s,(]+(\d{4})(?:\s*[/-]\s*(\d{2,4}))?\)?\s*$");
    internal static string Undated(string s, out int year)
    {
        year = 0;
        s = (s ?? "").Trim();
        foreach (var rx in new[] { Before, After })
        {
            var m = rx.Match(s);
            if (!m.Success || m.Length >= s.Length) continue;
            year = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            string to = m.Groups[2].Value;
            if (to.Length == 4) year = int.Parse(to, CultureInfo.InvariantCulture);
            else if (to.Length == 2) { int e = int.Parse(to, CultureInfo.InvariantCulture); year = year / 100 * 100 + e + (e < year % 100 ? 100 : 0); }
            return (s.Substring(0, m.Index) + s.Substring(m.Index + m.Length)).Trim();
        }
        return s;
    }

    private static Bit Lines(List<Attr> l, uint ink, Facts f) =>
        new() { Kind = K.Lines, Ink = ink, Rows = l.Where(x => x.Text != "").Select(x => new[] { x.Text }).ToList(), A = f.Settled ? "None" : "" };

    internal static List<Attr> Best(List<Attr> roles, int n) => roles.Where(r => r.Name != "" && r.Value > 0).GroupBy(r => r.Name).Select(g => g.First()).OrderByDescending(r => r.Value).Take(n).ToList();

    // How full a role's ring is: FM's figure for it is out of 20 as attributes are, or a share of a hundred.
    internal static float Ring(double v) => double.IsNaN(v) || v <= 0 ? 0f : (float)Math.Min(1, v <= 1 ? v : v <= 20 ? v / 20 : v / 100);

    private static string SeasonText(Season s, bool club) => club && s.Club != "" ? s.Club + (s.League == "" ? "" : ", " + s.League) : s.League;
    private static string Haul(Season s)
    {
        string t = s.Trophies.Trim();
        if (t == "" || t == "0" || t == "-") return "";
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? Count(n, "trophy", "trophies") : t;
    }
    // Where they finished; the season still being played has no place, and FM writes "-"
    internal static string Ended(Season s, (int Year, int Month, int Day) today)
    {
        string p = Place(s.Place).Trim();
        if (p != "" && p != "-") return p;
        int from = SeasonStart(s.Year), now = s.Year.Contains('/') && today.Month < 7 ? today.Year - 1 : today.Year;
        return from == 0 || from != now ? "" : Haul(s) != "" ? "so far" : "under way";
    }

    internal static string Place(string s) => int.TryParse((s ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n > 0 ? OppLeague.Ordinal(n) : "" : s ?? "";

    // ---- the header's boxes ------------------------------------------------------------------------------------------------

    internal sealed class Record { public string PerGame = ""; public string Games = "", Win = "", Draw = "", Loss = "", Rate = "", For = "", Against = "", Titles = "", Cups = "", Up = "", Down = ""; public double W, D, L; }

    // At this club (or with this nation), or in the whole career.
    // FM's "current club" figures start again (22 games for seven seasons at one club, 202 for eight: The owner's look at 0.10.16),
    // so the whole career is taken where there was only this club and it has more. The club's own list of its managers has the same.
    internal static Record RecordOf(Facts f, bool career)
    {
        string from = career ? "Total" : f.Nation ? "CurrentNationTotal" : "CurrentClubTotal";
        double Or(string what) => Or0(f.Num(from + what));
        if (!career && !f.Nation && f.Num("NumberOfClubsManaged") == 1 && !(f.Num("NumberOfNationsManaged") > 0) && f.Num("TotalGamesPlayed") > Or("GamesPlayed")) from = "Total";
        string Games(string what) => from + what;
        var r = new Record();
        double g = f.Num(Games("GamesPlayed")), w = f.Num(Games("GamesWon")), d = f.Num(Games("GamesDrawn")), l = f.Num(Games("GamesLost"));
        double gf = f.Num(Games("GoalsFor")), ga = f.Num(Games("GoalsAgainst"));
        r.Games = Fig(f, g); r.Win = Fig(f, w); r.Draw = Fig(f, d); r.Loss = Fig(f, l);
        r.W = Or0(w); r.D = Or0(d); r.L = Or0(l);
        double played = r.W + r.D + r.L;
        r.Rate = played > 0 ? Math.Round(r.W / played * 100).ToString("0", CultureInfo.InvariantCulture) + "%" : f.Settled ? "-" : "";
        r.For = Per(gf, g); r.Against = Per(ga, g);
        if (r.For == "-" && played > 0) r.PerGame = ((3 * r.W + r.D) / played).ToString("0.00", CultureInfo.InvariantCulture);
        r.Cups = Fig(f, f.Num(career ? "TotalCupsWins" : f.Nation ? "CurrentNationTotalCupWins" : "CurrentClubTotalCupWins"));
        string club = career ? "ClubTotal" : "CurrentClubTotal";
        if (career || !f.Nation)
        {
            r.Titles = Fig(f, f.Num(club + "LeagueWins")); r.Up = Fig(f, f.Num(club + "NoPromotions")); r.Down = Fig(f, f.Num(club + "NoRelegations"));
        }
        return r;
    }

    internal static string Per(double goals, double games) => goals >= 0 && games > 0 ? (goals / games).ToString("0.00", CultureInfo.InvariantCulture) : "-";

    // "Manager since 2019, 13 yrs 9 mths": counted back from today by the days in charge.
    internal static string Since(string role, (int Year, int Month, int Day) from, (int Year, int Month, int Day) today)
    {
        if (role == "") role = "Manager";
        if (from.Year < 1900 || today.Year == 0) return role;
        try
        {
            var a = new DateTime(from.Year, from.Month, from.Day); var b = new DateTime(today.Year, today.Month, today.Day);
            return a > b ? role : $"{role} since {a.Year}, {Span(a, b)}";
        }
        catch { return role; }
    }

    // A job's years in a history: "2019 on" while it lasts, "2016-19" after
    internal static string Years(string fm, int from, int to)
    {
        if (from < 1900) return fm;
        if (to < from) return from.ToString(CultureInfo.InvariantCulture) + " on";
        return to == from ? from.ToString(CultureInfo.InvariantCulture) : $"{from}-{to % 100:00}";
    }

    internal static string Since(string role, double days, (int Year, int Month, int Day) today)
    {
        if (role == "") role = "Manager";
        if (!(days >= 0) || today.Year == 0) return role;
        var now = new DateTime(today.Year, today.Month, today.Day);
        if (days > (now - new DateTime(1900, 1, 1)).TotalDays) return role;
        var from = now.AddDays(-Math.Round(days));
        return $"{role} since {from.Year}, {Span(from, now)}";
    }

    // "2650 days" as "7 yrs 3 mths"; anything else as FM has it
    internal static string Days(string s)
    {
        var m = Regex.Match(s ?? "", @"^\s*([\d,.]+)\s*days?\s*$", RegexOptions.IgnoreCase);
        if (!m.Success || !int.TryParse(Regex.Replace(m.Groups[1].Value, "[,.]", ""), NumberStyles.None, CultureInfo.InvariantCulture, out int d) || d > 40000) return s ?? "";
        var from = new DateTime(2001, 1, 1);
        return Span(from, from.AddDays(d));
    }

    internal static string Span(DateTime from, DateTime to)
    {
        int m = (to.Year - from.Year) * 12 + to.Month - from.Month - (to.Day < from.Day ? 1 : 0);
        if (m < 1) { int d = Math.Max(0, (int)(to - from).TotalDays); return d == 1 ? "1 day" : d + " days"; }
        string y = m >= 12 ? m / 12 == 1 ? "1 yr" : m / 12 + " yrs" : "", mm = m % 12 == 0 ? "" : m % 12 == 1 ? "1 mth" : m % 12 + " mths";
        return (y + " " + mm).Trim();
    }

    internal static string Date((int Year, int Month, int Day) d) => d.Year == 0 ? "" : $"{d.Day}/{d.Month}/{d.Year}";
    internal static string Diff(double v) => double.IsNaN(v) ? "-" : v > 0 ? "+" + Whole0(v) : Whole0(v);

    // ---- formations ------------------------------------------------------------------------------------------------------------

    // Where the ten stand, in shares of the pitch from their own goal (X) and from the left (Y), from FM's name for it:
    // "4-2-3-1 DM AM Wide", "4-4-2 2DM", "5-2-1-2 WB". None where the name has no lines that make ten ("Custom").
    private static readonly Regex Shape = new(@"(?<!\d)\d(?:\s*-\s*\d){2,5}(?!\d)");
    internal static List<(float X, float Y)> Pitch(string name)
    {
        var all = new List<(float, float)>();
        var m = Shape.Match(name ?? "");
        if (!m.Success) return all;
        var n = m.Value.Split('-').Select(x => int.Parse(x.Trim(), CultureInfo.InvariantCulture)).ToArray();
        if (n.Sum() != 10) return all;
        string words = " " + name.Substring(m.Index + m.Length).ToUpperInvariant() + " ";
        bool narrow = words.Contains("NARROW"), wide = words.Contains("WIDE"), wb = words.Contains(" WB");
        int two = words.Contains("2DM") || words.Contains("2 DM") ? 2 : words.Contains(" DM") ? 1 : 0;
        float[] x = n.Length switch { 3 => new[] { .22f, .53f, .84f }, 4 => new[] { .22f, .42f, .64f, .86f }, 5 => new[] { .20f, .37f, .53f, .70f, .87f }, _ => Enumerable.Range(0, n.Length).Select(i => .18f + i * .70f / (n.Length - 1)).ToArray() };
        for (int i = 0; i < n.Length; i++)
        {
            var ys = Across(n[i], i > 0 && i < n.Length - 1 && narrow, wide && n[i] == 3 && i >= n.Length - 2);
            for (int k = 0; k < ys.Length; k++)
            {
                float px = x[i];
                bool flank = k == 0 || k == ys.Length - 1;
                if (i == 0 && n[i] == 5 && flank) px += wb ? .14f : .07f;                    // wing backs ahead of the three
                if (i == 1 && n.Length == 3 && two > 0 && n[i] >= 3)                          // some of a flat midfield sit deep
                    px += two == 2 ? flank && n[i] > 2 ? .07f : -.11f : k == ys.Length / 2 && n[i] % 2 == 1 ? -.12f : .04f;
                all.Add((px, ys[k]));
            }
        }
        return all;
    }

    private static float[] Across(int n, bool narrow, bool wide) => n switch
    {
        1 => new[] { .5f },
        2 => new[] { .36f, .64f },
        3 => narrow ? new[] { .32f, .5f, .68f } : wide ? new[] { .15f, .5f, .85f } : new[] { .25f, .5f, .75f },
        4 => narrow ? new[] { .26f, .42f, .58f, .74f } : new[] { .13f, .38f, .62f, .87f },
        5 => new[] { .1f, .3f, .5f, .7f, .9f },
        _ => Enumerable.Range(0, n).Select(i => .08f + i * .84f / Math.Max(1, n - 1)).ToArray(),
    };

    // ---- words and figures -----------------------------------------------------------------------------------------------------

    private static string[] Cell(string what, string v) => new[] { what, v };
    private static string First(params string[] all) => all.FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "";
    private static double Or0(double v) => double.IsNaN(v) ? 0 : v;
    private static string Fig(Facts f, double v) => double.IsNaN(v) ? f.Settled ? "-" : "" : Whole0(v);
    private static string Whole0(double v) => Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture);
    internal static string Whole(double v) => double.IsNaN(v) ? "" : Whole0(v);
    internal static string Count(double v, string one, string many) => double.IsNaN(v) ? "" : Whole0(v) + " " + (Math.Round(v) == 1 ? one : many);

    // A text FM gives; "-" once it is clear that it gives none.
    internal static string V(Facts f, string path) => f.Text(path) is var s && s != "" ? s : f.Settled ? "-" : "";
    private static string Late(Facts f) => f.AllIn ? "-" : "";
    private static string W(Facts f, string path) => Whole(f.Num(path)) is var s && s != "" ? s : Late(f);
    private static string R(Facts f, string path)
    {
        double v = f.Num(path);
        if (v > 0) return OppLeague.Ordinal((int)Math.Round(v));
        string s = f.Text(path);
        return double.IsNaN(v) && s != "" ? s : Late(f);
    }
    private static string M(Facts f, string path) => Cash(f, path) is var s && s != "" ? s : Late(f);

    // FM hands these sums over bare or as it writes them. A bare one gets the sign of the manager's wage, and the rate
    // between FM's own money and the one shown.
    internal static string Cash(Facts f, string path)
    {
        string s = f.Text(path);
        double v = f.Num(path);
        return double.IsNaN(v) ? s.Any(char.IsDigit) ? s : "" : Money(f, v);
    }

    private static string Money(Facts f, double v) => Shown(f, v * Exchange(f));

    // The wage is shown a week, a month or a year, whichever FM keeps it in: that much of the difference is not the rate.
    internal static double Rate(double number, double shown)
    {
        if (!(number > 0) || !(shown > 0)) return 1;
        double best = 1, near = double.MaxValue;
        foreach (double p in new[] { 1, 52, 1 / 52.0, 12, 1 / 12.0, 52 / 12.0, 12 / 52.0 })
        {
            double x = shown / number / p, d = Math.Abs(Math.Log(x));
            if (d < near) { near = d; best = x; }
        }
        return near < 0.08 ? 1 : best;   // texts carry three figures
    }
}
