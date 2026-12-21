using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// The Youth Setup overview's youth table (Youth.cs, 0.7.85): FM's First Team Candidates list is the staff's
// recommendations, often one or two players in a panel 570 units tall (0.7.82 run: one row, ~510 units empty). Under a
// short list, the room left shows the club's youth teams' players this season, best average rating first, with each
// team's size, age and average rating above them. Who is ranked: a rating and three games or more; while fewer than
// four players have three games (early in a season), everyone with a game. The rest of the youth players follow,
// greyed and unranked (most games first), so a sparse season still fills the box (Nathan 14 Dec 15:22: layouts must
// work full or sparse). Pure C#, tested without Unity (Outlier.Tests).
internal static class YouthRank
{
    internal sealed class P
    {
        public string Name = "", Raw = "", Team = "", AppsText = "";
        public float Age = float.NaN, Apps = float.NaN, Rating = float.NaN;
        // 0.7.86 (0.7.85 run, L4: Jack Gee, 'B', 8 games and 7.33, all for SC Paderborn): out on loan, so the games and
        // rating are the loan club's (LoanClub: its name, "" when FM gave none)
        public bool Loan;
        public string LoanClub = "";
        public object Who;   // FM's player (Youth's: the picture and the hover icon before the name)
    }

    // 0.7.86 (L4): one of the club's players out on loan, as FM's loans list gives them (Raw: the name with FM's link,
    // which names the person).
    internal readonly struct Loanee
    {
        public readonly string Raw, Name, Club;
        public Loanee(string raw, string name, string club) { Raw = raw ?? ""; Name = name ?? ""; Club = club ?? ""; }
    }

    // Marks the youth players out on loan: the same link as a loanee's (FM's link names the person). Only when no link at
    // all matched, the same name where a link can't tell (one of the two names came without FM's link) and neither list
    // has that name twice: two linked names with other links are two people (review of 0.7.86: a youth player and a
    // senior loanee who share a name, in a club with no youth player on loan, were marked). Returns how many were found
    // each way.
    internal static (int ByLink, int ByName) MarkLoans(IList<P> youth, IEnumerable<Loanee> loans)
    {
        var byRaw = new Dictionary<string, Loanee>(StringComparer.Ordinal);
        var byName = new Dictionary<string, Loanee>(StringComparer.Ordinal);
        var twice = new HashSet<string>(StringComparer.Ordinal);
        foreach (var l in loans)
        {
            if (string.IsNullOrEmpty(l.Name)) continue;   // default(Loanee) too
            if (Linked(l.Raw)) byRaw[l.Raw] = l;
            if (!byName.TryAdd(l.Name, l)) twice.Add(l.Name);
        }
        int link = 0, name = 0;
        foreach (var p in youth)
        {
            if (p == null) continue;
            p.Loan = false; p.LoanClub = "";
            if (!Linked(p.Raw) || !byRaw.TryGetValue(p.Raw, out var l)) continue;
            p.Loan = true; p.LoanClub = l.Club ?? ""; link++;
        }
        if (link > 0 || byName.Count == 0) return (link, 0);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in youth) if (p != null && !string.IsNullOrEmpty(p.Name) && !seen.Add(p.Name)) twice.Add(p.Name);
        foreach (var p in youth)
        {
            if (p == null || string.IsNullOrEmpty(p.Name) || twice.Contains(p.Name) || !byName.TryGetValue(p.Name, out var l)) continue;
            if (Linked(p.Raw) && Linked(l.Raw)) continue;   // both linked, other links: someone else
            p.Loan = true; p.LoanClub = l.Club ?? ""; name++;
        }
        return (0, name);
    }

    // A name FM wrote with its link data ("\x01<link>\x02<name>\x01", or the link's base64 straight before the name, as
    // Fm.Text reads them): the link names the person, so two such strings are the same person only if equal.
    private static bool Linked(string raw)
        => !string.IsNullOrEmpty(raw) && (raw.IndexOf('\x02') >= 0 || raw.Length >= 12 &&
           (raw.StartsWith("BAAAA", StringComparison.Ordinal) || raw.StartsWith("AwAAA", StringComparison.Ordinal) ||
            raw.StartsWith("AgAAA", StringComparison.Ordinal) || raw.StartsWith("AQAAA", StringComparison.Ordinal)));

    // The team cell: the youth team's tag, and for a player out on loan "-> the loan club" ("on loan" when FM gave no club).
    internal static string TeamCell(P p, string club)
    {
        string tag = Tag(p.Team, club);
        return p.Loan ? tag + " \u2192 " + (p.LoanClub.Length > 0 ? p.LoanClub : "on loan") : tag;
    }

    // 0.7.86 (L4): a team's chip figures: every player's age, and the rating of those who played for the club's teams this
    // season (a player out on loan played for the loan club), with how many are out on loan.
    internal static (float Age, float Rating, int OnLoan) TeamSums(IEnumerable<P> players)
    {
        double age = 0, rat = 0;
        int na = 0, nr = 0, loan = 0;
        foreach (var p in players)
        {
            if (p == null) continue;
            if (!float.IsNaN(p.Age)) { age += p.Age; na++; }
            if (p.Loan) { loan++; continue; }
            if (Played(p)) { rat += p.Rating; nr++; }
        }
        return (na > 0 ? (float)(age / na) : float.NaN, nr > 0 ? (float)(rat / nr) : float.NaN, loan);
    }

    internal const int MinApps = 3, MinPlayers = 4;

    private static bool Played(P p) => !float.IsNaN(p.Rating) && p.Rating > 0f && !float.IsNaN(p.Apps) && p.Apps >= 1f;

    // The fewest games a ranked player has: MinApps, or 1 while fewer than MinPlayers have MinApps.
    internal static int MinGames(IEnumerable<P> all)
        => all.Count(p => Played(p) && p.Apps >= MinApps) >= MinPlayers ? MinApps : 1;

    // Best average rating first, as the table shows it (two decimals): equal ratings, more games first, then by name.
    internal static List<P> Rank(IEnumerable<P> all)
    {
        var list = all.Where(Played).ToList();
        int min = MinGames(list);
        return list.Where(p => p.Apps >= min)
                   .OrderByDescending(p => Shown(p.Rating)).ThenByDescending(p => p.Apps).ThenBy(p => p.Name, StringComparer.Ordinal)
                   .ToList();
    }

    // A rating as the table shows it ("6.92"): places are given on this same text (second review: rounding the float
    // one way to rank and another to show put a 7.02 below a 7.02 on different places).
    internal static string RatingText(float r)
        => float.IsNaN(r) || r <= 0f ? "-" : r.ToString("0.00", CultureInfo.InvariantCulture);

    private static double Shown(float r)
        => double.TryParse(RatingText(r), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0d;

    // One line of the table: a ranked player and their place (equal ratings share it: 1, 2, 2, 4), or, after the ranked,
    // a youth player not ranked yet (place 0: fewer games, or none), most games first, then rating, then name.
    internal readonly struct Line
    {
        public readonly P P;
        public readonly int Place;
        public Line(P p, int place) { P = p; Place = place; }
    }

    internal static List<Line> Table(IEnumerable<P> all)
    {
        var named = all.Where(p => p != null && !string.IsNullOrEmpty(p.Name)).ToList();
        var ranked = Rank(named);
        var lines = new List<Line>(named.Count);
        int place = 0;
        double last = double.NaN;
        for (int i = 0; i < ranked.Count; i++)
        {
            double r = Shown(ranked[i].Rating);
            if (i == 0 || r != last) { place = i + 1; last = r; }
            lines.Add(new Line(ranked[i], place));
        }
        var inTable = new HashSet<P>(ranked);
        foreach (var p in named.Where(p => !inTable.Contains(p))
                               .OrderByDescending(p => Num(p.Apps)).ThenByDescending(p => Num(p.Rating)).ThenBy(p => p.Name, StringComparer.Ordinal))
            lines.Add(new Line(p, 0));
        return lines;
    }

    private static float Num(float f) => float.IsNaN(f) ? 0f : f;

    // FM's appearances as it writes them: "12 (3)" is 12 starts and 3 as a substitute (15 games), "-" none.
    internal static float Apps(string s)
    {
        s = s?.Trim() ?? "";
        if (s == "-") return 0f;
        int i = 0, a = 0;
        while (i < s.Length && char.IsDigit(s[i])) a = a * 10 + (s[i++] - '0');
        if (i == 0) return float.NaN;
        int open = s.IndexOf('(', i), close = open < 0 ? -1 : s.IndexOf(')', open + 1);
        if (open >= 0 && close > open && int.TryParse(s.Substring(open + 1, close - open - 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int b))
            return a + b;
        return a;
    }

    // FM's average rating as text ("6.92"; "-" or 0 for a player who has not played).
    internal static float Rating(string s)
    {
        s = s?.Trim().Replace(',', '.') ?? "";
        if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float r) || r <= 0f) return float.NaN;
        return r;
    }

    // A youth team's name without its club's: "Roda JC Kerkrade U19s" -> "U19s" (never empty: "Youth team" for a team
    // FM gave no name).
    internal static string Tag(string team, string club)
    {
        team = team?.Trim() ?? "";
        club = club?.Trim() ?? "";
        if (team.Length == 0) return "Youth team";
        if (club.Length > 0 && team.Length > club.Length + 1 && team.StartsWith(club + " ", StringComparison.Ordinal))
        {
            string t = team.Substring(club.Length + 1).Trim();
            if (t.Length > 0) return t;
        }
        return team;
    }

    // A team's chip, after its tag: its players (0.7.86: and how many are out on loan), their average age and the average
    // rating of those who have played for the club's teams.
    internal static string TeamFacts(int players, int onLoan, float avgAge, float avgRating)
    {
        var c = CultureInfo.InvariantCulture;
        string s = players == 1 ? "1 player" : $"{players} players";
        if (onLoan > 0) s += $" \u00b7 {onLoan} on loan";
        if (!float.IsNaN(avgAge)) s += " \u00b7 avg age " + avgAge.ToString("0.0", c);
        if (!float.IsNaN(avgRating)) s += " \u00b7 avg rating " + avgRating.ToString("0.00", c);
        return s;
    }

    // The box (Youth.cs, the house look of the match-up's KEY PLAYERS box): a 1-unit border and 10 / 12 units of padding
    // around a title row (16 + 8), the teams' chips (22 + 8) and the column heads (20), then rows of RowMin to RowMax, in
    // two even columns wherever the box is wide enough for two of ColMinW (second review: one column across a wide box
    // put a name some 800 units from its figures). The box is as tall as its rows (Used), at most the room.
    internal const float Border = 1f, PadV = 10f, PadH = 12f, TitleH = 24f, TeamsH = 30f, HeadH = 20f;
    internal const float RowMin = 26f, RowMax = 34f, ColMinW = 420f + NameRoom, ColGap = 24f;
    internal const float NameRoom = 44f;   // 0.10.8: the player's picture and the hover icon before each name (FaceSize.RowRoom(Small))
    internal const int MinRows = 3;
    internal const float Fixed = 2f * (Border + PadV) + TitleH + TeamsH + HeadH;
    internal const float MinHeight = Fixed + MinRows * RowMin;

    // The row's cells: #, Player, Team, Age, Apps, Av Rat. 0.7.87 (0.7.86 run, Y1: "B → Fortuna Düssel..." cut while Age,
    // Apps and Av Rat had room; 16:9 check, S3: two columns of 450 units cut names and loan clubs): the name and team
    // cells start from the width their longest text needs (Youth measures it in game, in the box's own type), the figures
    // from widths that hold their heads and values, and what a row has left over is shared out by CellGrow (a wide row
    // spreads its columns evenly, never one wide gap between the name and the figures). Two columns only where each can
    // hold a row at those widths; CellBasis[1] and [2] are the text cells' widths when nothing could be measured.
    internal static readonly float[] CellBasis = { 28f, 150f + NameRoom, 80f, 36f, 52f, 56f };
    internal static readonly float[] CellGrow = { 0f, 3f, 2f, 1f, 1f, 1f };
    internal const float CellGap = 10f, RowPad = 6f;

    // The width a row needs with its name and team cells at these widths (padding, gaps and the figures' cells included).
    internal static float RowNeed(float nameW, float teamW)
    {
        float w = 2f * RowPad + (CellBasis.Length - 1) * CellGap + nameW + teamW;
        for (int i = 0; i < CellBasis.Length; i++) if (i != 1 && i != 2) w += CellBasis[i];
        return w;
    }

    internal readonly struct Layout
    {
        public readonly int Cols, Per, Shown;
        public readonly float RowH, NameW, TeamW;
        public Layout(int cols, int per, int shown, float rowH, float nameW, float teamW)
        { Cols = cols; Per = per; Shown = shown; RowH = rowH; NameW = nameW; TeamW = teamW; }
    }

    // Room for the box at all: its fixed parts and MinRows rows (the same test Fit makes).
    internal static bool Fits(float boxH) => RowsFor(boxH) >= MinRows;

    private static int RowsFor(float boxH)
    {
        float avail = boxH - Fixed;
        return avail <= 0f ? 0 : (int)Math.Floor(avail / RowMin + 1e-4f);
    }

    // The most lines the box can show (two columns of as many rows as fit): the lines whose texts are measured for Fit.
    internal static int MostShown(float boxH, int n)
    {
        int per = RowsFor(boxH);
        return n <= 0 || per < MinRows ? 0 : Math.Min(n, 2 * per);
    }

    // nameW, teamW: the widths the longest name and team cell of the MostShown lines need (NaN: not measured, the
    // CellBasis widths and the 0.7.86 rule, two columns from ColMinW).
    internal static Layout Fit(float boxW, float boxH, int n, float nameW = float.NaN, float teamW = float.NaN)
    {
        bool measured = nameW > 0f && teamW > 0f;   // NaN is never > 0
        float nw = measured ? nameW : CellBasis[1], tw = measured ? teamW : CellBasis[2];
        int perMax = RowsFor(boxH);
        if (n <= 0 || perMax < MinRows) return new Layout(0, 0, 0, 0f, nw, tw);
        float w = boxW - 2f * (Border + PadH);
        float least = measured ? Math.Max(ColMinW, RowNeed(nw, tw)) : ColMinW;
        int cols = n >= 2 && w >= 2f * least + ColGap ? 2 : 1;
        int shown = Math.Min(n, cols * perMax);
        int per = (shown + cols - 1) / cols;
        float rowH = Math.Max(RowMin, Math.Min(RowMax, (boxH - Fixed) / per));
        return new Layout(cols, per, shown, rowH, nw, tw);
    }

    internal static float Used(Layout f) => Fixed + f.Per * f.RowH;

    // Every text among the first `count` lines, each once, longest first (equal lengths by text): Youth measures them
    // in that order, a few a frame, so the likely widest are measured first.
    internal static List<string> Texts(IReadOnlyList<Line> lines, int count, Func<P, string> text)
    {
        var all = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int n = lines == null ? 0 : Math.Min(count, lines.Count);
        for (int i = 0; i < n; i++)
        {
            var p = lines[i].P;
            if (p == null) continue;
            string s = text(p) ?? "";
            if (s.Length > 0 && seen.Add(s)) all.Add(s);
        }
        all.Sort((a, b) => b.Length != a.Length ? b.Length.CompareTo(a.Length) : string.CompareOrdinal(a, b));
        return all;
    }

    // 0.7.87 (0.7.86 run, Y2: the youth part took 4.0 / 4.3 ms in one frame at the first Youth Setup visit of a session,
    // 1.8 at a later one): the read's end ranks and marks with lists and maps of this file's own value types (Line,
    // Loanee), whose code .NET compiles on first use, there in a game frame (offline, with this file's methods compiled
    // ahead as Warm does: 17 ms the first time, 0.1 ms after). Warm runs this once at FM's start screen on made-up players,
    // as many as a club's youth teams and loans (so the code that grows lists and maps and sorts long lists runs too),
    // so that code is compiled before a career loads. Pure: touches nothing of FM's. Returns a count (so nothing is
    // optimised away).
    internal static int Exercise()
    {
        var c = CultureInfo.InvariantCulture;
        var ps = new List<P>();
        for (int i = 0; i < 40; i++)
            ps.Add(new P
            {
                Name = "P" + i, Raw = i % 2 == 0 ? "\x01k" + i + "\x02P" + i + "\x01" : "", Team = i < 20 ? "C U19s" : "C U18s",
                Age = 16 + i % 6, Apps = i % 9, AppsText = (i % 9).ToString(c), Rating = i % 7 == 0 ? float.NaN : 6.5f + i % 5 * 0.1f,
            });
        var loans = new List<Loanee>(30);
        for (int i = 0; i < 30; i++) loans.Add(new Loanee(i % 3 == 0 ? "" : "\x01k" + (i * 2) + "\x02P" + (i * 2) + "\x01", "P" + (i * 2), "L" + i));
        var (byLink, byName) = MarkLoans(ps, loans);
        var noLink = new List<Loanee>(1) { new Loanee("", "P3", "N") };
        var (_, byName2) = MarkLoans(ps, noLink);   // the by-name path
        var lines = Table(ps);
        int ranked = lines.Count(l => l.Place > 0), sum = 0;
        foreach (var l in lines) sum += l.Place;
        var (age, rating, onLoan) = TeamSums(ps);
        var names = Texts(lines, lines.Count, p => p.Name);
        var teams = Texts(lines, lines.Count, p => TeamCell(p, "C"));
        string s = TeamFacts(3, onLoan, age, rating) + RatingText(lines[0].P.Rating) + Tag("C U19s", "C");
        var tm = new TextMeasure();
        tm.Start(1, lines.Count, names, teams, 0f);
        int went = tm.Step((k, t) => t.Length * 7f + k, () => true) + (tm.Look(0.1f) ? 1 : 0);
        var (tmn, tmt) = tm.Widths();
        var f = Fit(1000f, 400f, lines.Count, tmn, tmt);
        float x = Apps("12 (3)") + Rating("6.92") + MinGames(ps) + RowNeed(100f, 100f) + f.Per + Used(f) + MostShown(400f, lines.Count);
        return byLink + byName + byName2 + ranked + sum + names.Count + teams.Count + s.Length + (Fits(400f) ? 1 : 0) + (int)x + went;
    }
}


// 0.7.87 (code review): the measuring of the youth box's texts as pure logic (Youth gives it the measures, from hidden
// labels in FM's column): the texts of the lines the box can show, names twice (kind 0: FM's name style; 1: a plain label)
// and team cells once (kind 2), a few a frame, each text's width kept for the session; the wait for the labels, ended
// after Wait seconds of looks (a look more than Gap after the last starts the wait again: looks broken off by a read or
// the panel going are no reason to give up at once).
internal sealed class TextMeasure
{
    internal const float Wait = 1f, Gap = 0.5f;
    internal const int KeptMax = 512;
    internal const float NotReady = -1f;    // what a measure gives when its label has not had its style yet
    private readonly Dictionary<string, float>[] _kept =
        { new(StringComparer.Ordinal), new(StringComparer.Ordinal), new(StringComparer.Ordinal) };
    private readonly List<string> _names = new(), _teams = new();
    private int _ver = -1, _most = -1, _at, _bad;
    private float _since = -1f, _last = -1f;
    internal float NameS, NameL, Team;      // the widest so far: names in FM's name style, plain; team cells
    internal string NameSText = "", NameLText = "", TeamText = "";

    internal int Count => _names.Count + _teams.Count;
    internal float LastLook => _last;
    internal int At => _at;
    internal int Bad => _bad;
    internal bool For(int ver, int most) => _ver >= 0 && _ver == ver && _most == most;
    internal bool Done => _ver >= 0 && _at >= Count && _bad == 0;
    internal bool Pending => _ver >= 0 && !Done;
    internal float NameW => Math.Max(NameS, NameL);
    internal string NameText => NameS >= NameL ? NameSText : NameLText;

    // A new measuring, for a read (ver) and the lines the box can show (most).
    internal void Start(int ver, int most, IEnumerable<string> names, IEnumerable<string> teams, float now)
    {
        _ver = ver; _most = most;
        _names.Clear(); if (names != null) _names.AddRange(names);
        _teams.Clear(); if (teams != null) _teams.AddRange(teams);
        Pass();
        _since = _last = now;
    }

    // No measuring under way (the widths kept per text stay).
    internal void Stop() { _ver = _most = -1; _since = _last = -1f; }

    // The labels were made again: the wait starts again.
    internal void Restart(float now) { if (_ver >= 0) _since = now; }

    // A look waiting for the widths: true once the wait is over. hold: the labels can't be used now (Youth: a read is
    // asking FM), so the wait starts again from this look.
    internal bool Look(float now, bool hold = false)
    {
        if (hold || now - _last > Gap) _since = now;
        _last = now;
        return now - _since >= Wait;
    }

    private void Pass()
    {
        _at = _bad = 0;
        NameS = NameL = Team = 0f;
        NameSText = NameLText = TeamText = "";
    }

    // Goes through texts while more() says there is time (one at least), measuring with measure(kind, text) those not
    // kept; stops at a label not ready. Texts measured as nothing are tried again on the next call. Returns the texts gone
    // through.
    internal int Step(Func<int, string, float> measure, Func<bool> more)
    {
        if (!Pending) return 0;
        if (_at >= Count) Pass();
        int went = 0;
        while (_at < Count && (went == 0 || more()))
        {
            if (_at < _names.Count)
            {
                string s = _names[_at];
                float a = Get(0, s, measure), b = Get(1, s, measure);
                if (a == NotReady || b == NotReady) break;
                if (float.IsNaN(a) || float.IsNaN(b)) _bad++;
                else
                {
                    if (a > NameS) { NameS = a; NameSText = s; }
                    if (b > NameL) { NameL = b; NameLText = s; }
                }
            }
            else
            {
                string s = _teams[_at - _names.Count];
                float t = Get(2, s, measure);
                if (t == NotReady) break;
                if (float.IsNaN(t)) _bad++;
                else if (t > Team) { Team = t; TeamText = s; }
            }
            _at++; went++;
        }
        return went;
    }

    private float Get(int kind, string s, Func<int, string, float> measure)
    {
        var kept = _kept[kind];
        if (kept.TryGetValue(s, out var w)) return w;
        w = measure(kind, s);
        if (w == NotReady) return NotReady;
        if (float.IsNaN(w) || float.IsInfinity(w) || w <= 0f) return float.NaN;
        if (kept.Count >= KeptMax) kept.Clear();
        kept[s] = w;
        return w;
    }

    // The cells' widths from what was found, a little over the measure (the cell's own rounding never brings the ellipsis
    // back); NaN for both when no name or no team cell was measured (Fit's usual widths).
    internal (float Name, float Team) Widths()
    {
        float nw = NameW, tw = Team;
        if (!(nw > 0f && tw > 0f)) return (float.NaN, float.NaN);
        return ((float)Math.Ceiling(nw * 1.03f + 2f), (float)Math.Ceiling(tw * 1.03f + 2f));
    }
}
