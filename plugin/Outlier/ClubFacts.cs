using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static Outlier.Sheet;

namespace Outlier;

// 0.10.16: what a club's page and its history show, as read from FM (ClubPage, ClubHistory), and the reading of FM's own texts and
// numbers. Anything FM doesn't say stays as it is here: NaN, 0 or "". No Unity or FM types (tests: ClubPlanTests.cs).

// Pic: FM's own picture of the shirt (its name, the three colours FM dyes it in, where it does, and what FM makes the picture from, where it
// makes one); without one it is Outlier's shirt
internal sealed class Kit
{
    public uint Back, Fore; public string Pic; public uint[] Dye; public object Made;

    // As its answers come, in any order: nothing before both colours are there, for Outlier's shirt needs them if FM's picture doesn't load
    internal static Kit Of(uint? back, uint? fore, uint? line, string pic, bool dyed, object made, ICollection<string> missing)
    {
        if (back is not { } b || fore is not { } g) return null;
        if (string.IsNullOrEmpty(pic) || missing.Contains(pic)) return new Kit { Back = b, Fore = g };
        return new Kit { Back = b, Fore = g, Pic = pic, Dye = dyed ? new[] { b, g, line ?? g } : null, Made = made };
    }
}

internal sealed class Game
{
    public Named Opp = new(), Comp = new();
    public string Day = "", Score = "";        // Score: ours first
    public string Time = "", Ground = "";      // when it kicks off and where, for one to come
    public bool Home, Neutral;
    // as FM gives a match: both sides; Side() makes the rest of it for one of them
    public Named One, Two;
    public double OneN = double.NaN, TwoN = double.NaN;
    public bool Over;
    public void Side(Func<string, bool> us)
    {
        if (One == null || !One.Is || !Two.Is) return;
        Home = us(One.Name) || !us(Two.Name);
        Opp = Home ? Two : One;
        if (!Over || double.IsNaN(OneN) || double.IsNaN(TwoN)) return;
        double a = Home ? OneN : TwoN, b = Home ? TwoN : OneN;
        Score = $"{a:0} - {b:0}"; Result = Math.Sign(a - b);
    }
    public int Result;                         // 1 won, 0 drawn, -1 lost, 2 not known
    // The home side stands first, as FM writes a match: true where that is the opponent
    public bool Away => !Home && !Neutral;
    public string Place => Neutral ? "N" : Home ? "H" : "A";
}

// One of an eleven. In, Out: FM's position with and without the ball (League's bits, and which side of the middle).
internal sealed class Man
{
    public Named P = new();
    public string Shirt = "";                  // the name on the shirt
    public int No, In, Out, Goals, Assists;
    public double Rating = double.NaN;
    public int Rates;                          // answers of FM's for his average
    // for the data tile: score of 100 for the position, the measure they stand out in and its percentile
    public int? Score, Pct;
    public string Best = "", Why = "";         // Why: said in place of a score
    // for the best eleven
    public double Games = double.NaN, Scored = double.NaN;
}

internal sealed class Eleven
{
    public bool Known;
    public string Said = "", InShape = "", OutShape = "";
    public readonly List<Man> Men = new();
    // Rating is each man's average this season, not his mark in one match (the expected eleven). The owner 23 Dec 04:45, on 0.12: "Expected
    // should show avg rating"
    public bool Average;
    // somebody stands elsewhere without the ball
    public bool Moves => Men.Any(m => m.Out != 0 && m.In != 0 && Spots.Plain(m.Out) != Spots.Plain(m.In)) || OutShape != "" && OutShape != InShape;
    // Shown with and without the ball. For the build after 0.11 (owner 23 Dec 03:22, on 0.11: "Expected under club overview should show
    // similar to last played, with an in and out of position"): wherever FM gave both sides, also when they are the same. Until then two
    // equal shapes were one pitch, as for his own Roda, and that read as a side missing.
    public bool Two => Moves || Men.Count(m => m.Out != 0) * 2 > Men.Count;
}

internal sealed class Person { public string Role = "", Line = "", Big = "", Small = ""; public Named P = new(); public bool Player = true; }
internal sealed class Leader { public string What = "", Value = ""; public Named P = new(); public uint? Ink; }
internal sealed class Story { public string Title = "", Age = ""; public bool Opens; }
internal sealed class Move { public Named P = new(), Club = new(); public double Fee = double.NaN; public bool Loan; public string Shown = ""; }

internal sealed class Trophy
{
    public Named Comp = new();
    public string Stage = "";
    public int Won, Second, Third;
    public List<int> WonIn = new(), SecondIn = new();
    public string WonText = "";
    public int Last => WonIn.Count > 0 ? WonIn.Max() : 0;
}

internal sealed class LeagueYear { public int Level, Place, Teams, Fate; public string Year = "", Comp = "", CompShort = ""; }

internal sealed class ClubFacts
{
    // the club
    public Named Club = new(), Nation = new();
    public string Founded = "", Status = "", Reputation = "", Finances = "", Mood = "", Ground = "", Holds = "";
    public Kit[] Kits = new Kit[3];
    public uint? Colour;
    public bool Ours, Home, Links = true;      // Home: on Club > Overview, with the way to FM's page; Links: FM's page behind has the links
    // the season
    public Named League = new();
    public string Place = "", Media = "";
    public double Points = double.NaN, Played = double.NaN;
    public readonly List<Game> Last = new(), Next = new();
    public readonly List<Person> People = new();
    public readonly List<Leader> Leaders = new();
    public Eleven Played11 = new(), Expected = new() { Average = true, Said = "Average ratings this season" };
    // Last played or Expected: as chosen, else the last played, or the expected one where only that is known
    public bool? Chosen;
    public bool ShowExpected => Chosen ?? (Played11.Men.Count == 0 && Expected.Known);
    public bool ExpectedIn;                    // FM has said who it expects, if only that it is nobody
    public string Peers = "";
    public readonly List<Story> News = new();
    public readonly List<Trophy> Honours = new();
    public bool HonoursIn;                     // FM has said what they won, if only that it is nothing
    public bool GamesIn, TableIn, NewsIn;      // the same of their matches, the league table and the news: until then none of them is "none"
    public string SeasonOf = "";
    public bool Older, Newer;                  // a season before or after the one shown
    public readonly List<Move> In = new(), Out = new();
    public int InN = -1, OutN = -1;
    public string InSum = "", OutSum = "";
    public readonly List<LeagueYear> Seasons = new();
    public string Crowd = "", Tickets = "", Owner = "", Training = "", Youth = "", Business = "";
    public BoardFacts Board;                   // his own club's alone
}

// What the board of his own club says and has been asked (ClubBoard draws it, ClubBoardRead fills it)
internal sealed class BoardFacts
{
    public int Grade;                                                        // as FeedbackRule.Board has it: 0 none, 1 F to 12 A+
    public string Says = "", Budget = "", Wages = "";
    public readonly List<(string Text, bool Good)> Points = new();           // what it praises and what it blames
    public readonly List<BoardAsk> Asked = new(); public bool AskedIn;       // the requests made, the newest first; whether FM has said which
    public int Advice = -1;                                                  // how many pieces of advice the staff have; -1: not known
    public FmAct Ask, Advise, Adjust;                                        // FM's own list of requests, its list of advice, its window for the budgets; null: not there
}
internal sealed class BoardAsk { public string Name = "", Said = "", Came = ""; public (int Year, int Month, int Day) Made, Over; public int Result; }      // Said: FM's word for how it stands; Came: what came of it; Result: 1 agreed, -1 refused, 0 open

// How FM numbers the state of a request (its words are 5845 to 5851, its pictures two clocks, a pause, a plan, two crosses and a tick)
internal static class BoardRule
{
    internal const int Words = 5845, States = 7;
    internal static int Result(double state) => state switch { 1 or 2 => -1, 5 => 1, _ => 0 };
    private static readonly string[] Months = { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    internal static string Day((int Year, int Month, int Day) d, bool year) => d.Month is < 1 or > 12 ? "" : $"{d.Day} {Months[d.Month]}{(year ? " " + d.Year.ToString(Sheet.Inv) : "")}";
    internal static int Number((int Year, int Month, int Day) d) => d.Year * 10000 + d.Month * 100 + d.Day;
    // FM's button says how many things are behind it: "Items (33)", "Insights (7)". -1: it says none
    internal static int Counted(string s) => Regex.Match(s ?? "", @"\((\d{1,3})\)") is { Success: true } m ? int.Parse(m.Groups[1].Value, Sheet.Inv) : -1;
    // What of it the page shows, to know whether a new reading says anything new
    internal static string Sign(BoardFacts f) => f == null ? "" : string.Join("\n", new[] { $"{f.Grade}|{f.Says}|{f.Budget}|{f.Wages}|{f.AskedIn}|{f.Ask != null}{f.Advise != null}{f.Adjust != null}" }
        .Concat(f.Points.Select(q => (q.Good ? "+" : "-") + q.Text)).Concat(f.Asked.Select(q => $"{q.Name}|{q.Said}|{q.Came}|{q.Made}|{q.Over}|{q.Result}")));
    // A new reading that lacks what the one on show has does not take its place
    internal static bool Less(BoardFacts now, BoardFacts was) => was != null && (was.Grade > 0 && now.Grade == 0 || was.AskedIn && !now.AskedIn || was.Budget != "" && now.Budget == "" || was.Wages != "" && now.Wages == "" || was.Ask != null && now.Ask == null || was.Advise != null && now.Advise == null);
}

internal sealed class Boss { public Named P = new(); public string From = "", To = ""; public double Pct = double.NaN; public int W = -1, D = -1, L = -1, Won = -1; public int Games => W < 0 ? -1 : W + Math.Max(0, D) + Math.Max(0, L); }
internal sealed class Mark { public string Icon = "", What = "", Value = "", Note = ""; public Named P; }

internal sealed class HistoryFacts
{
    public Named Club = new();
    public uint? Colour;
    public bool Ours;
    public int Founded, Now, Began;            // Began: the year you took charge (0: not yours)
    public bool Mine;                          // Trophies: your time only
    public readonly List<Trophy> Honours = new();
    public bool HonoursIn;
    public readonly List<LeagueYear> Seasons = new(), Other = new();
    public string OtherName = "";
    public bool CanCompare;
    public readonly List<Mark> Marks = new();
    public readonly List<Boss> Bosses = new();
    public string Since = "";                  // the day FM's own records of managers begin
    public Eleven Best = new();
    public string BestOf = "";                 // "": all time, else the season
    public bool Older, Newer, SeasonsKnown;
}

internal enum Behind { Unknown, Club, Team, You, Someone }

internal static class ClubRead
{
    // What a page was opened for, from the kind of FM's record behind it (FM.UI.DatabaseTableType, 27.2.1; -1: no such record).
    // Only a club, or a nation's sides, can be asked for a club's history. Anything else leads to its club, or to none.
    internal static Behind Record(int kind, bool you) => kind switch
    {
        3 or 9 => Behind.Club,
        24 => Behind.Team,
        1 => you ? Behind.You : Behind.Someone,
        _ => Behind.Unknown,
    };

    // Which club that is. itself, its (what FM says is its club) and ours: null while not known. mainTeam: it has one, as only a club does.
    internal static T Whose<T>(Behind b, T itself, T its, T ours, bool mainTeam) where T : class => b switch
    {
        Behind.Club => itself,
        Behind.You => ours,
        Behind.Unknown => its ?? (mainTeam ? itself : null),
        _ => its,
    };

    // A man's average this season: FM's row of all his club's matches (the total under Season Stats on his profile), else its row for the
    // competitions chosen there
    internal static void Rate(Man m, double all, double chosen)
    {
        double n = all > 0 ? all : chosen;
        m.Rating = n > 0 && n <= 10 ? n : double.NaN;
    }

    // A reading FM left without what it finds by the club's, team's and season's names (owner 23 Dec 12:46, on 0.13.0: Roda and FC Groningen
    // without a match, a table or a team on their match day). It is asked for again.
    internal static bool Thin(ClubFacts f) => !f.GamesIn && !f.TableIn && f.Played11.Men.Count == 0;

    internal static bool Thin(HistoryFacts f) => !f.HonoursIn && f.Seasons.Count == 0 && f.Bosses.Count == 0;

    // Whether a new reading lacks what the one on show has. It does not take its place then: until 0.13.0 the page of your own club, read
    // again behind the one shown, went empty that way.
    internal static bool Less(ClubFacts now, ClubFacts was) =>
        was.GamesIn && !now.GamesIn || was.TableIn && !now.TableIn || was.HonoursIn && !now.HonoursIn
        // a new last match may have no team to show; the same one keeps it
        || was.Played11.Men.Count > 0 && now.Played11.Men.Count == 0 && now.Last.Select(g => g.Day + g.Score).SequenceEqual(was.Last.Select(g => g.Day + g.Score))
        || was.Seasons.Count > 0 && now.Seasons.Count == 0;
    // last: it won't be asked for again, so what FM says no more is believed (no table between two seasons), but never an empty reading
    internal static bool Keep(ClubFacts now, ClubFacts was, bool last) => Less(now, was) && (!last || Thin(now));
    internal static bool Less(HistoryFacts now, HistoryFacts was) =>
        was.HonoursIn && !now.HonoursIn || was.Seasons.Count > 0 && now.Seasons.Count == 0 || was.Bosses.Count > 0 && now.Bosses.Count == 0;

    // FM's sentence under the heading "Media prediction": the place alone says the same ("Predicted to finish 2nd"), as drawn
    internal static string Foretold(string s) => Regex.Match((s ?? "").Trim(), @"^Predicted to finish (\d+(?:st|nd|rd|th))\.?$") is { Success: true } m ? m.Groups[1].Value : (s ?? "").Trim();

    // Where each stands without the ball, from FM's list for that side: matched by name, each man used once (two of a name keep their order)
    internal static void Turn(List<Man> men, IEnumerable<Man> without)
    {
        var left = men.ToList();
        foreach (var o in without)
        {
            if (o.Out == 0 || !o.P.Is) continue;
            int i = left.FindIndex(m => m.P.Name == o.P.Name);
            if (i < 0) continue;
            left[i].Out = o.Out; left.RemoveAt(i);
        }
    }

    private static readonly Regex YearRx = new(@"(?<!\d)(1[89]\d\d|20\d\d|21\d\d)(?:\s*/\s*(\d{4}|\d{2}))?(?!\d)");

    // "1956 (as Rapid JC Heerlen), 2027/28, 2033": the year each season ended in
    internal static List<int> Years(string s)
    {
        var o = new List<int>();
        foreach (Match m in YearRx.Matches(s ?? ""))
        {
            int y = int.Parse(m.Groups[1].Value, Inv);
            if (m.Groups[2].Success) y++;
            if (!o.Contains(y)) o.Add(y);
        }
        o.Sort();
        return o;
    }

    // "2032/33", "2033": the year it ended in; 0 where there is none
    internal static int YearOf(string s) { var y = Years(s); return y.Count > 0 ? y[^1] : 0; }

    // Seasons from the first to the last, where FM says which they are
    internal static void InOrder(List<LeagueYear> l)
    {
        if (l.Count < 2 || l.Any(s => YearOf(s.Year) == 0)) return;
        var o = l.OrderBy(s => YearOf(s.Year)).ToList();
        l.Clear(); l.AddRange(o);
    }

    // The season a day falls in ends in this year: from July on it is the next one's
    internal static int SeasonEnd(string day) { var (y, m, _) = TransferPlan.DateOf(day); return y == 0 ? 0 : m >= 7 ? y + 1 : y; }

    // Won from that season on
    internal static int WonSince(IEnumerable<Trophy> all, int season) => season <= 0 ? 0 : all.Sum(t => t.WonIn.Count(y => y >= season));

    // Which of Outlier's four trophies a competition gets, and its metal. FM has no pictures of the real ones.
    // leagues: the divisions this club has played in.
    internal static (string Shape, bool Gold) Art(string comp, ICollection<string> leagues)
    {
        string n = (comp ?? "").ToLowerInvariant();
        bool Has(params string[] w) => w.Any(n.Contains);
        if (leagues != null && leagues.Any(l => string.Equals(l, comp, StringComparison.OrdinalIgnoreCase))) return ("plate", true);
        if (Has("champions league", "european cup", "libertadores", "europa league", "conference league", "uefa cup", "afc champions", "club world cup", "intercontinental")) return ("tall", false);
        if (Has("super cup", "supercup", "supercopa", "supercoppa", "superta\u00e7a", "supercupa", "shield", "schaal", "troph\u00e9e des", "recopa", "super ")) return ("slim", false);
        if (Has("league", "liga", "ligue", "serie", "divisi", "division", "bundesliga", "premiership", "championship", "campeonato") && !Has("cup", "copa", "coppa", "coupe", "pokal", "ta\u00e7a", "beker", "trophy")) return ("plate", true);
        return ("bowl", true);
    }

    // The honours most worth a cabinet: FM's own order, the ones won first
    internal static List<Trophy> Cabinet(IEnumerable<Trophy> all, int since = 0) =>
        all.Where(t => since > 0 ? t.WonIn.Any(y => y >= since) : t.Won > 0).ToList();

    // "Superb training facilities": the heading says which
    internal static string Facility(string s) => s.Contains('{') ? "" : Regex.Replace(s, @"\s+((training|youth|corporate)\s+)?facilities$", "", RegexOptions.IgnoreCase);

    // "2 - 0", the club's own goals first
    internal static int Result(string ours)
    {
        var m = Regex.Match(ours ?? "", @"(\d+) - (\d+)");
        return m.Success ? Math.Sign(int.Parse(m.Groups[1].Value, Inv) - int.Parse(m.Groups[2].Value, Inv)) : 2;
    }

    // "9/10": a day without its year
    internal static string ShortDay(string s) { var (y, m, d) = TransferPlan.DateOf(s); return y == 0 ? s ?? "" : $"{d}/{m}"; }

    internal static string Day(string s) { var (y, m, d) = TransferPlan.DateOf(s); return y == 0 ? (s ?? "").Contains('{') ? "" : s ?? "" : $"{d}/{m}/{y}"; }
    internal static int DayNumber(string s) { var (y, m, d) = TransferPlan.DateOf(s); return y * 10000 + m * 100 + d; }

    // "Beat FC Utrecht 2 - 0, 18 Sep"
    private static readonly string[] Months = { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    internal static string Told(Game g)
    {
        if (g == null || !g.Opp.Is) return "";
        var (y, m, d) = TransferPlan.DateOf(g.Day);
        string how = g.Result switch { 1 => "Beat", 0 => "Drew with", -1 => "Lost to", _ => "Played" };
        return $"{how} {g.Opp.Name}{(g.Score == "" ? "" : " " + g.Score)}{(y == 0 ? "" : $", {d} {Months[m]}")}";
    }

    // A record as FM writes it ("1st in Premier League (2024/25)", "12-0 vs Bristol Rovers, 12/04/1936"): the figure or name,
    // and what goes under it.
    internal static (string Value, string Note) Record(string s)
    {
        s = Said(s).Replace("\n", " ").Replace("<br>", " ").Trim();
        if (s == "") return ("", "");
        int cut = -1, skip = 0;
        foreach (var (w, keep) in new[] { (" in ", 0), (" vs ", 0), (" v ", 0), (" against ", 0), (" - ", 0), (" by ", 0), (" for ", 0), (" from ", 0), (" to ", 0), (", ", 0), (" (", 1), (": ", 0) })
        {
            // the dash of a score ("2 - 0") is not the end of the figure
            int at = s.IndexOf(w, StringComparison.Ordinal);
            if (w == " - " && at > 0 && char.IsDigit(s[at - 1]) && at + 3 < s.Length && char.IsDigit(s[at + 3])) at = s.IndexOf(w, at + 3, StringComparison.Ordinal);
            if (at > 0 && (cut < 0 || at < cut)) { cut = at; skip = w.Length - keep; if (w is " vs " or " v " or " against " or " by " or " for " or " from " or " to ") skip = -1; }
        }
        if (cut < 0) return (s, "");
        string value = s.Substring(0, cut).Trim(), note = skip < 0 ? Regex.Replace(s.Substring(cut + 1), @"^(vs|against)\b", "v") : s.Substring(cut + skip);
        // "€157,154,000 (£135,000,000), José Amorim": the deal's own money first, then the same in the money shown, which every other sum
        // on these pages is in
        if (Regex.Match(note, @"^\((\D{1,3}\d[\d.,\u00a0 ]*[KMB]?)\)[\s,]*(.*)$") is { Success: true } sum) (value, note) = (sum.Groups[1].Value.Trim(), sum.Groups[2].Value);
        // all of it a remark, with one inside: "(vs Barcelona (H), UEFA Champions League)"
        if (note.Length > 2 && note[0] == '(' && note[^1] == ')' && note.IndexOf('(', 1) > 0) note = Regex.Replace(note.Substring(1, note.Length - 2), @"^(vs|against)\b", "v");
        // "Premier League (2024/25)" reads "Premier League, 2024/25"
        else note = Regex.Replace(note.Trim(), @"\s*\(([^()]*)\)$", m => (m.Index == 0 ? "" : ", ") + m.Groups[1].Value).Trim(' ', ',');
        return (value, note);
    }

    // Text FM shows for something it doesn't know
    internal static string Said(string s)
    {
        s = (s ?? "").Trim();
        return s is "" or "-" or "@@" || s.StartsWith("FM.", StringComparison.Ordinal) || s.StartsWith("SI.", StringComparison.Ordinal) || s.Contains("[%") ? "" : s;
    }
}

// Where an eleven stands on a pitch, from FM's positions alone.
internal static class Spots
{
    internal const int LeftOf = 1 << 20, RightOf = 1 << 21;
    private static readonly (int Bit, string Name, int Row, int Side)[] All =
    {
        (1, "GK", 0, 0), (4, "DR", 1, 1), (8, "DL", 1, -1), (16, "DC", 1, 0), (32, "WBR", 2, 1), (64, "WBL", 2, -1), (128, "DM", 3, 0),
        (256, "MR", 4, 1), (512, "ML", 4, -1), (1024, "MC", 4, 0), (2048, "AMR", 5, 1), (4096, "AML", 5, -1), (8192, "AMC", 5, 0), (16384, "ST", 6, 0), (32768, "ST", 6, 1), (65536, "ST", 6, -1),
    };
    private static readonly float[] Up = { 0.915f, 0.735f, 0.63f, 0.56f, 0.455f, 0.31f, 0.13f };   // the middle of each row, from their own end

    internal static int Plain(int mask) { foreach (var a in All) if ((mask & a.Bit) != 0) return a.Bit; return 0; }
    internal static string Name(int mask) { foreach (var a in All) if ((mask & a.Bit) != 0) return a.Name; return ""; }
    private static (int Row, int Side) At(int mask) { foreach (var a in All) if ((mask & a.Bit) != 0) return (a.Row, a.Side); return (-1, 0); }
    // the line (0 keeper ... 6 strikers) and side (-1 left, 0 middle, 1 right) a position stands in: -1 unknown (OppPlan.LineUp)
    internal static (int Row, int Side) Line(int mask) => At(mask);

    // A position as FM may write it: its number, or "DC"
    internal static int Mask(string s) { s = (s ?? "").Trim().ToUpperInvariant(); foreach (var a in All) if (a.Name == s) return a.Bit; return 0; }

    // "5-2-2-1": how many stand in each line in front of the keeper; "" unless all eleven are placed
    internal static string Shape(IEnumerable<int> masks)
    {
        var n = new int[5]; int all = 0;
        foreach (var m in masks) { all++; int r = At(m).Row; if (r < 0) return ""; if (r > 0) n[r <= 2 ? 0 : r - 2]++; }
        return all == 11 ? string.Join("-", n.Where(q => q > 0)) : "";
    }

    // The one order an eleven is listed in, everywhere: line by line from the keeper to the strikers, each from the right of the pitch to the left, the wing-backs in
    // one line with the defensive midfielders (owner 29 Dec 2026, of 0.52: "These would typically be listed from right to left, defensive to offensive").
    // side: where he stands among those in his place, left (-1) to right (1), when the position itself doesn't say
    internal static int Order(int mask) => Order(mask, null);
    internal static int Order(int mask, int? side)
    {
        var (r, s) = At(mask); if (r < 0) return 999; int within = s != 0 ? 0 : (mask & LeftOf) != 0 ? -1 : (mask & RightOf) != 0 ? 1 : side ?? 0; return (r is 2 or 3 ? 2 : r) * 10 + 5 - s * 3 - within;
    }

    internal static uint Colour(int mask) => At(mask).Row switch { 0 => Olr.Keeper, 1 => Olr.Defence, 2 or 3 => Olr.Midfield, 4 or 5 => Olr.Attacking, 6 => Olr.Forward, _ => Olr.EdgeStrong };

    // For each: across (0 left to 1 right) and down (0 their goal to 1 ours), attacking upwards; W: the room its name has, of the width.
    internal static (float X, float Y, float W)[] Place(IReadOnlyList<int> masks)
    {
        var o = new (float X, float Y, float W)[masks.Count];
        var at = masks.Select(At).ToArray();
        for (int row = 0; row < Up.Length; row++)
        {
            var mid = Enumerable.Range(0, masks.Count).Where(i => at[i].Row == row && (at[i].Side == 0 || row == 6)).ToList();
            var wide = Enumerable.Range(0, masks.Count).Where(i => at[i].Row == row && at[i].Side != 0 && row != 6).ToList();
            float SideOf(int i) => row == 6 && at[i].Side != 0 ? at[i].Side : (masks[i] & LeftOf) != 0 ? -1 : (masks[i] & RightOf) != 0 ? 1 : 0;
            mid = mid.OrderBy(SideOf).ToList();
            int n = mid.Count;
            float gap = n <= 1 ? 0 : wide.Count > 0 ? (n == 2 ? 0.26f : n == 3 ? 0.2f : 0.6f / n) : n == 2 ? 0.3f : n == 3 ? 0.27f : 0.8f / n;
            for (int k = 0; k < n; k++)
                // one alone stands where FM has him: right or left of the middle, or in it
                o[mid[k]] = (0.5f + (n == 1 ? SideOf(mid[k]) * 0.13f : (k - (n - 1) / 2f) * gap), Up[row], n <= 1 ? 0.3f : Math.Min(0.3f, gap));
            foreach (var i in wide) o[i] = (0.5f + at[i].Side * 0.385f, Up[row] - (row is 1 or 2 or 4 or 5 ? 0.05f : 0), n >= 3 ? 0.2f : 0.23f);
        }
        for (int i = 0; i < o.Length; i++) if (at[i].Row < 0) o[i] = (0.5f, 0.5f, 0.3f);
        return o;
    }
}
