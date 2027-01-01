using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;

namespace Outlier;

// The league's per-90 numbers, read once per session in the background (and again every
// 30 minutes), so the hover card and squad view can rank a player against their position's peers.
// Spread over frames (15 players a frame); bindings are released when the read finishes.
// Weights: The owner approved 13 Dec 04:58 (data kit, weights board). Keeper weights are provisional.
internal static class League
{
    public sealed class Measure
    {
        public string Key, Field, Label, Short;
        public bool LowerIsBetter;
    }

    // The figures asked of FM a player: ScoreRule.Raws has the list. The first 18 are those the pizzas and tables show; the
    // rest (0.13) are for the data score, and some for a keeper's pizza.
    public static readonly Measure[] Measures = ScoreRule.Raws.Select(r => new Measure { Key = r.Key, Field = r.Field, Label = r.Label, Short = r.Short, LowerIsBetter = r.Low }).ToArray();

    private static readonly int Hdr = ScoreRule.At("Hdr"), HdrPct = ScoreRule.At("Hdr%"), Pas = ScoreRule.At("Pas"), PasPct = ScoreRule.At("Pas%"), HeldPct = ScoreRule.At("Held%");

    // 0.10.13: a player's figures without the success rates that FM left at 0 (OfferFigures.Rate): "-", no percentile and no
    // part in the data score for those
    public static float[] Trusted(float[] values)
    {
        var v = (float[])values.Clone();
        v[HdrPct] = OfferFigures.Rate(v[HdrPct], v[Hdr]);
        v[PasPct] = OfferFigures.Rate(v[PasPct], v[Pas]);
        if (v[HeldPct] <= 0f) v[HeldPct] = float.NaN;      // nobody plays 300 minutes in goal and holds none
        return v;
    }

    public sealed class Template
    {
        public string Name, Short;
        public int Mask;
        public int[] W; // weight per Measures index: which measures a pizza or a table shows, and which of them lead (the data score has its own shares: ScoreRule)
    }

    // Order CB, FB, DM, CM, W, AM, ST as on the weights board; a keeper's with the passes and balls won of 0.13 too, and
    // the saves held and goals conceded where FM gives them (KeeperExtras).
    public static readonly Template[] Templates =
    {
        T("Goalkeeper", "GK", 1,                         0,0,0,0,0, 1,0,1,2, 0,1,0,0,0,0, 3,3,1),
        T("Centre-back", "CB", 16,                       0,0,0,0,0, 2,0,1,2, 1,2,3,3,3,3, 0,0,0),
        T("Full-back", "FB", 4 | 8 | 32 | 64,            0,0,2,1,3, 2,1,1,1, 2,2,3,2,1,0, 0,0,0),
        T("Holding mid", "DM", 128,                      0,0,0,1,0, 3,0,2,3, 2,3,3,3,1,1, 0,0,0),
        T("Central mid", "CM", 1024,                     1,1,2,2,0, 3,1,2,2, 2,2,2,1,0,0, 0,0,0),
        T("Winger", "W", 256 | 512 | 2048 | 4096,        2,2,3,2,3, 1,3,0,1, 1,1,1,0,0,0, 0,0,0),
        T("Attacking mid", "AM", 8192,                   2,2,3,3,1, 2,2,1,2, 1,1,0,0,0,0, 0,0,0),
        T("Striker", "ST", 16384,                        3,3,2,1,0, 0,2,0,1, 2,1,0,0,2,1, 0,0,0),
    };

    private static Template T(string n, string s, int mask, params int[] w) { Array.Resize(ref w, Measures.Length); return new() { Name = n, Short = s, Mask = mask, W = w }; }
    private static readonly (int I, int W)[] KeeperExtras = { (HeldPct, 2), (ScoreRule.At("Con"), 1) };

    // 0.8.1 (WTS idea 8): role lenses, Outlier's own weights (measures in the order above: xG Sh xA KP Cr | Prog Drb Pas
    // Pas% | Press PossW Tck Int Hdr Hdr% | xGP Sv% CS). Lenses only: mask 0, so no player's peers are ever a role and
    // percentiles stay against the player's own position. Provisional, for the owner to tune like the position board.
    public static readonly Template[] Roles =
    {
        T("Ball-playing CB", "BPD", 0,      0,0,0,1,0, 3,1,2,3, 1,2,2,2,2,2, 0,0,0),
        T("Stopper", "STP", 0,              0,0,0,0,0, 0,0,0,1, 2,2,3,3,3,3, 0,0,0),
        T("Wing-back", "WB", 0,             0,0,2,2,3, 2,2,1,1, 2,1,2,1,0,0, 0,0,0),
        T("Deep playmaker", "DLP", 0,       0,0,1,2,0, 3,0,3,3, 1,1,1,1,0,0, 0,0,0),
        T("Ball-winner", "BWM", 0,          0,0,0,0,0, 1,0,1,1, 3,3,3,3,1,1, 0,0,0),
        T("Box-to-box", "B2B", 0,           1,1,1,1,0, 2,1,1,1, 2,2,2,1,1,0, 0,0,0),
        T("Playmaker", "AP", 0,             1,1,3,3,1, 3,2,1,1, 0,0,0,0,0,0, 0,0,0),
        T("Inside forward", "IF", 0,        3,3,2,2,0, 1,3,0,0, 1,0,0,0,0,0, 0,0,0),
        T("Target forward", "TF", 0,        2,2,1,1,0, 0,0,1,1, 1,0,0,0,3,3, 0,0,0),
        T("Poacher", "POA", 0,              3,3,1,0,0, 0,1,0,0, 0,0,0,0,1,0, 0,0,0),
        T("Pressing forward", "PF", 0,      2,2,1,1,0, 0,1,0,0, 3,3,2,1,0,0, 0,0,0),
    };
    public static bool IsRole(Template t) => t != null && System.Array.IndexOf(Roles, t) >= 0;

    // Measures lens (owner 13 Dec 17:12: "switch which positional data is listed", e.g. an attacker's
    // defensive stats). null = each player's own position. Only the measures and weights change:
    // percentiles stay against the player's own position peers. Set from chips on the comparison panel
    // and the Key Findings squad table; the hover card follows it. Session only, not saved.
    public static Template Lens;
    public static int LensVersion;
    public static Template View(Template own) => own == null ? null : Lens ?? own;
    public static void SetLens(Template t)
    {
        if (Lens == t) return;
        Lens = t;
        LensVersion++;
        Out.Line($"lens: measures {(t == null ? "own position" : t.Short)}");
    }

    public static Template For(int bestSingleMask)
    {
        foreach (var t in Templates) if ((t.Mask & bestSingleMask) != 0) return t;
        return null;
    }

    private static readonly (int Bit, string Name)[] PosNames =
    {
        (1, "GK"), (16, "DC"), (4, "DR"), (8, "DL"), (32, "WBR"), (64, "WBL"), (128, "DM"), (1024, "MC"),
        (256, "MR"), (512, "ML"), (8192, "AMC"), (2048, "AMR"), (4096, "AML"), (16384, "ST"),
    };

    // FM's short name for a single-position mask (BestSinglePositionMask), e.g. 128 -> "DM".
    public static string PosName(int mask)
    {
        foreach (var (b, n) in PosNames) if ((mask & b) != 0) return n;
        return "";
    }

    public const string PositionField = "BestSinglePositionMask";
    public const string MinutesField = "Minutes";
    public const int MinMinutes = 300;
    // 0.10.7: every player's average rating, for Ratings (the path that answered for our squad); the league read only
    private const string RatingField = "SeasonStatsSelectedCompetitionsData.AverageRating";

    // Our league's players with 300+ minutes, by position. 0.10.14: a player of another league is ranked against theirs
    // (OtherLeagues.For gives the pool); without one, everything here is against ours.
    public static PeerPool Home { get; private set; } = new("", true);
    public static int Peers(Template t, PeerPool pool = null) => World.Ready ? World.Peers(t) : t == null ? 0 : (pool ?? Home).Count(t.Short);
    public static bool Ready => Home.Any;
    // 0.8.1 (WTS idea 6): the sorted peer values behind a measure's percentile (the strip in the data strip's rows).
    // Null while the all-league scope is in use (its peers are weighted, so a dot each would mislead) or none read.
    public static float[] Spread(Template t, int measure, PeerPool pool = null) => World.Ready || t == null ? null : (pool ?? Home).Spread(t.Short, measure);
    // Of those same figures: their median and mean, and where the median stands among the percentiles (0 to 1). None, or too few for a percentile: null, NaN
    public static Guards.Mids? Middle(Template t, int measure, PeerPool pool = null) => World.Ready || t == null ? null : (pool ?? Home).Middle(t.Short, measure);
    public static float MedianAt(Template t, int measure, PeerPool pool = null) => World.Ready || t == null ? float.NaN : (pool ?? Home).MedianAt(t.Short, measure);
    public static string Competition = "";
    public static int Reads;
    // Who the percentiles are against: the home league until every league is read (World), then all of them.
    public static string Scope => World.Ready ? $"{World.Leagues} leagues (reputation-weighted)" : Competition;
    public static void WorldChanged() => Reads++;

    public static int? Pct(Template t, int measure, float v, PeerPool pool = null)
    {
        // 0.7.78 (code sweep 18 Dec): a field FM answered with no number is stored as -infinity: no percentile for it
        // (it came out as the 0th and pulled the player's data score down)
        if (float.IsNaN(v) || float.IsInfinity(v)) return null;
        if (World.Ready) { var w = World.Pct(t, measure, v); if (w != null) return w; }
        return (pool ?? Home).Pct(t.Short, measure, v, Measures[measure].LowerIsBetter);
    }

    // The data score (ScoreRule). Peers come from t (the player's own position); shares from w (default: the same template).
    public static (int score, int counted)? Score(Template t, float[] values, Template w = null, PeerPool pool = null) =>
        t == null || values == null ? null : (pool ?? Home).Score(t.Short, values, (w ?? t).Short) is { } s ? (s.Score, s.Counted) : null;

    // ---- the read ------------------------------------------------------------------

    private enum Stage { WaitCareer, Teams, Players, Done }
    private static Stage _stage = Stage.WaitCareer;
    private static float _next, _deadline, _readAt = -1, _nextReadAt, _startedAt;
    private const string Club = "game.GameCurrentManagerClubTeam";
    private static readonly List<TypedValue> Players = new();
    private static readonly List<int> PlayerTeam = new();   // 0.7.82: index into _teamNames, one per Players entry
    private static string[] _teamNames = Array.Empty<string>();
    private static readonly List<float[]> Rows = new();
    private static readonly List<string> Names = new();

    // Every league player by name, for panels that list players by name (club overview).
    // Keys: the full name and FM's short form ("N. Capobianco"), lower case.
    public sealed class Known { public string Name, Team; public float[] Values; public TypedValue Src; }   // Src: FM's player (the hover card on the club page); Team: the player's team's name (0.7.82)
    public static readonly Dictionary<string, Known> ByName = new();

    // 0.7.82 (v1.0, Fixture Schedule match-up): every league team's players, by TeamKey of the team's name.
    public static readonly Dictionary<string, List<Known>> ByTeam = new();

    // A team name compared loosely: lower case, letters and digits only ("N.E.C." and "NEC" alike), one space between words.
    public static string TeamKey(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char c0 in s)
        {
            if (c0 == '.' || c0 == '\'' || c0 == '\u2019') continue;
            char c = char.ToLowerInvariant(c0);
            if (char.IsLetterOrDigit(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
        }
        return sb.ToString().Trim();
    }

    // The league team a name on screen means: the same key, else the one team whose name differs from it only by club
    // affixes ("FC Groningen" and "Groningen", "sc Heerenveen" and "Heerenveen"), else null: another league's team, or
    // two fit. Any other extra word rules a team out, so "Ajax" never means "Jong Ajax" (0.7.82 review: a reserve side
    // in the league would otherwise stand in for the first team in a cup tie).
    private static readonly HashSet<string> Affixes = new()
    {
        "fc", "sc", "afc", "sv", "vv", "bv", "fk", "sk", "if", "bk", "ac", "cf", "cd", "ud", "us", "as", "ss", "ssc", "rc",
        "tsv", "vfb", "vfl", "club",
    };

    public static List<Known> TeamPlayers(string shown)
    {
        string k = TeamKey(shown);
        if (k.Length == 0) return null;
        if (ByTeam.TryGetValue(k, out var exact)) return exact;
        var words = k.Split(' ');
        List<Known> hit = null;
        foreach (var kv in ByTeam)
        {
            if (!SameButAffixes(words, kv.Key.Split(' '))) continue;
            if (hit != null) return null;   // two teams fit: not sure which
            hit = kv.Value;
        }
        return hit;
    }

    // Both names hold the same words apart from club affixes, and at least one word that isn't an affix.
    private static bool SameButAffixes(string[] a, string[] b)
    {
        bool core = false;
        foreach (var w in a) { if (Affixes.Contains(w)) continue; if (!b.Contains(w)) return false; core = true; }
        foreach (var w in b) if (!Affixes.Contains(w) && !a.Contains(w)) return false;
        return core;
    }

    public static string ShortForm(string full)
    {
        full = (full ?? "").Trim();
        int sp = full.IndexOf(' ');
        return sp <= 0 ? full : full.Substring(0, 1) + ". " + full.Substring(sp + 1);
    }
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    // _teamsPending: -1 until FM answers the team list, then teams still to give their players.
    // _cursor: -1 collecting teams, >= 0 asking players (15 a frame), -2 all asked.
    private static int _teamsPending, _teamsAsked, _cursor = -1, _issued, _answered, _seenAnswers = -1;
    // 0.13: who a player is (position, minutes) is asked first and the figures once that is known: only those of their kind (a
    // keeper's or an outfield player's), all of them for a player who can be ranked, the ones shown on screens for one with
    // fewer minutes, none for one who hasn't played. So twice the figures take a fifth more asks, not twice as many.
    private static readonly Queue<int> _due = new();
    private static int _unknown;     // players whose position or minutes FM still has to answer
    private static int _gen, _failures, _failNotes;   // _gen: the read in progress (answers to an older read are dropped)
    private static long _teamListMs = -1;
    private static float _quietSince;
    private static readonly Stopwatch Sw = new();
    // FM answers when it can: on a busy screen the team list took over 0.5 s (B59, 0.7.61), and the read ended there
    // with nobody in it, published "0 peers" everywhere and waited 30 minutes. Now the read waits for the teams, a read
    // that finds (almost) nobody is never published, and it is tried again soon.
    private const float TeamWait = 20f, RetryAfter = 60f, ReadEvery = 1800f, PartialEvery = 300f;
    // 0.10.14 (owner 22 Dec 01:20: "Unless the whole analysis can happen quicker"): from the loading screen's close to the
    // league's colours took 30 s on 21 Dec, 24 of them waiting: 19 before the read began and 5 after its last answer.
    private const int MinPlayers = 20;   // players with a position; a league has hundreds

    public static readonly string[] Fields = Measures.Select(m => m.Field).Concat(new[] { PositionField, MinutesField }).ToArray();

    // 0.13: figures that FM gave no number of for anybody in our league: not asked for again by the screens, so that none of
    // them waits for an answer that doesn't come. The next read of the league asks for them all the same.
    private static readonly bool[] _silent = new bool[Measures.Length];
    public static bool Silent(int i) => i < _silent.Length && _silent[i];

    // Everything a player's figures take, one ask at a time: ask is given the place in the row and what to ask FM for. A
    // figure not asked for counts as answered with no number.
    public static int Asks(float[] row, Action<int, string> ask)
    {
        int n = 0;
        for (int i = 0; i < Fields.Length; i++)
        {
            if (Silent(i)) { row[i] = float.NegativeInfinity; continue; }
            n++;
            ask(i, Fields[i]);
        }
        return n;
    }

    private static float _lastTick = -1;

    // After 0.46: a page on screen that shows it waits for the league (or for your squad, read after it) says so with every look, and the read goes
    // quicker meanwhile (ReadPace). True once the league is there.
    private static float _wantedAt = -100f;
    public static bool Want() { if (!Ready || Squad.Players.Count == 0) _wantedAt = UnityEngine.Time.realtimeSinceStartup; return Ready; }
    public static bool Wanted => UnityEngine.Time.realtimeSinceStartup - _wantedAt < 0.6f;
    public static bool Failed => !Ready && _failures > 0;       // FM gave no players: tried again in a minute or more, and no page waits for that

    // 0.7.66: no career read yet (FM's start screen or a save loading): Warm compiles Outlier ahead meanwhile.
    public static bool BeforeCareer => _readAt < 0 && _stage == Stage.WaitCareer;

    // What the read is doing (0.7.64, for "screenfill:" and "calm:").
    public static string State =>
        _stage == Stage.WaitCareer ? "idle" :
        _stage == Stage.Teams ? "waiting to start" :
        _cursor == -1 ? "asking for the teams" :
        _cursor >= 0 ? $"asking players {_cursor}/{Players.Count}" : $"waiting for answers {_answered}/{_issued}";

    public static void Tick(float t)
    {
        // Not ticked during a match (MatchMode): a read under way when the match began carries on afterwards with its
        // clocks moved on by the pause, so the pause doesn't count as FM not answering.
        float dt = 0f;
        if (_lastTick >= 0 && t - _lastTick > 2f)
        {
            float gap = t - _lastTick;
            _deadline += gap; _startedAt += gap; _quietSince += gap;
        }
        else if (_lastTick >= 0) dt = t - _lastTick;
        _lastTick = t;
        if (_warm >= 0 && Idle.Take(t, out _)) Probe.Safe("league scores", Warm);
        // 0.7.64 (owner 23:58, the Competitions screen): nothing new is sent to FM while FM fills a screen; the read's
        // clock waits with it
        // 0.7.65: the first read after a load starts once no screen has opened for a while (FM is still filling the Portal);
        // 0.10.14: 4 s, counted from the loading screen's close too, where it was 6 s after a wait of 20
        // after 0.46: how soon and how much of a frame goes by who waits for it (ReadPace)
        double ms = 0;
        if (_stage == Stage.Teams || _stage == Stage.Players && _cursor >= 0)
        {
            ms = ReadPace.Ms(_readAt < 0, _stage == Stage.Players, Wanted && !Ready, Calm.SinceOpen, t - _beganAt, Calm.Card, MayRead);
            if (ms <= 0) { _deadline += dt; _heldFor += dt; return; }
        }
        if (_stage == Stage.Teams && _readAt < 0 && MatchLoadFade.Loading) return;   // FM names the career before it is all there
        if (t < _next) return;
        switch (_stage)
        {
            case Stage.WaitCareer:
                _next = t + 5;
                if (Fm.B == null) return;
                if (t < _nextReadAt) return;
                Fm.Once(Club + ".Name", v =>
                {
                    string s = v?.AsString();
                    if (_stage != Stage.WaitCareer || string.IsNullOrWhiteSpace(s) || s.StartsWith("FM.")) return;
                    float now = UnityEngine.Time.realtimeSinceStartup;
                    if (now < _nextReadAt) return;   // a late answer to an earlier ask
                    _stage = Stage.Teams;
                    _beganAt = now;
                    _next = now;
                });
                break;

            case Stage.Teams:
                _stage = Stage.Players;
                _next = t + 0.1f;
                Probe.Safe("league teams", StartTeams);
                break;

            case Stage.Players:
                if (_cursor >= 0)
                {
                    // 0.8.0: within the frame's background budget (Idle), on idle frames only; the clock waits meanwhile
                    if (!Idle.Take(t, out _until, ms)) { _deadline += dt; return; }
                    if (Wanted) _wantedFrames++;
                    _frames++;
                    Probe.Safe("league players", IssueSome);
                    return;
                }
                _next = t + 0.1f;
                if (_cursor == -1)
                {
                    // the team list and each team's players
                    if (_teamsPending != 0 && t - _startedAt < TeamWait) return;
                    if (Players.Count > 0)
                    {
                        if (_teamsPending > 0) Out.Line($"league: {_teamsPending} of {_teamsAsked} teams gave no players in {TeamWait:0} s; reading the {Players.Count} players that came");
                        _cursor = 0;
                        return;
                    }
                    // nobody came: Finish reports it and schedules another try
                }
                else
                {
                    if (_due.Count > 0 || _one >= 0) { _cursor = Players.Count; _next = 0; return; }
                    if (_unknown > 0) _next = 0;
                    // Some fields never answer for some players: finish once answers stop arriving for 5 s, or (0.10.14:
                    // the last 200 of 9,900 never came, and the 5 s were waited out on every read) for 1.5 s with 95% in;
                    // after 0.46: for 0.4 s where only figures are out that FM has given of nobody
                    if (_answered != _seenAnswers) { _seenAnswers = _answered; _quietSince = t; }
                    if (t < _deadline && !(_issued > 0 && ReadPace.Over(_issued, _answered, Nobodys(), t - _quietSince))) return;
                }
                Probe.Safe("league finish", Finish);
                _stage = Stage.WaitCareer;
                _readAt = t;
                break;
        }
    }

    private static void StartTeams()
    {
        Sw.Restart();
        int gen = ++_gen;
        Fm.Release(Handles);   // anything an earlier read was still holding
        Players.Clear(); PlayerTeam.Clear(); _teamNames = Array.Empty<string>(); Rows.Clear(); Names.Clear(); _issued = _answered = _unknown = 0; _due.Clear(); _one = -1; _warm = -1; _cursor = -1; _seenAnswers = -1;
        _teamsPending = -1; _teamsAsked = 0; _teamListMs = -1; _heldFor = 0; _frames = _wantedFrames = 0;
        Array.Clear(_sent); Array.Clear(_came);
        _startedAt = UnityEngine.Time.realtimeSinceStartup;
        _deadline = _startedAt + 90;
        Fm.Once(Club + ".Division.Name", v => { if (gen == _gen) Competition = Fm.Text(v?.AsString() ?? ""); });
        Fm.Once(Club + ".Division.TeamList", v =>
        {
            if (gen != _gen || _teamsPending != -1) return;   // an older read's answer, or answered already
            _teamListMs = Sw.ElapsedMilliseconds;
            var teams = Fm.AsList(v);
            int n = Fm.N(teams);
            _teamsAsked = n;
            if (n == 0) { _teamsPending = 0; Out.Line("league: no team list"); return; }
            _teamsPending = n;
            var names = _teamNames = new string[n];
            for (int i = 0; i < n; i++)
            {
                bool got = false, named = false;
                int ti = i;   // the loop's i is shared by every lambda made in it
                var team = Fm.AsTyped(teams[i]);
                Handles.Add(Fm.Request(team, "Players", pv =>
                {
                    if (gen != _gen || got || _teamsPending <= 0 || _cursor != -1) return;
                    got = true;
                    var l = Fm.AsList(pv);
                    for (int j = 0; j < Fm.N(l); j++) { Players.Add(Fm.AsTyped(l[j])); PlayerTeam.Add(ti); }
                    if (--_teamsPending == 0) _cursor = 0;
                }));
                // 0.7.82: the team's name, for screens that show a team by name (Fixture Schedule match-up)
                try
                {
                    Handles.Add(Fm.Request(team, "Name", tv =>
                    {
                        if (gen != _gen || named) return;
                        named = true;
                        names[ti] = Fm.Text(tv?.AsString() ?? "");
                    }));
                }
                catch { }
            }
        });
    }

    // 0.7.78 (code sweep 18 Dec): players are asked for within 2 ms a frame (performance.md: no frame more than 2 ms
    // slower), not 15 a frame: each player is about 19 asks, about 50 us each, so 15 a frame made frames of 14 ms (0.7.77 in game).
    // After 0.46: ask by ask until the frame's share is used up. Until then it was player by player, the next only if the last one's cost still
    // fitted: a player whose figures cost more than half of it left the rest of every frame unused (32 s for 640 players, 27 Dec 2026).
    private static long _until;         // 0.8.0: the frame's background budget (Idle.Take)
    private static int _one = -1, _figure;      // the player whose figures are being asked for (-1: nobody), and the next of them
    private static readonly int[] _sent = new int[Measures.Length + 3], _came = new int[Measures.Length + 3];      // of each figure: asked for, answered
    private static float _heldFor; private static int _frames, _wantedFrames;      // for the log: how long it was held, and the frames it went on in
    private static readonly Func<bool> MayRead = () => Calm.MayRead("the league");

    private static void IssueSome()
    {
        do
        {
            if (_one < 0 && _due.Count > 0) { _one = _due.Dequeue(); _figure = 0; }
            if (_one >= 0) AskFigure();
            else if (_cursor < Players.Count) AskWho(_cursor++);
            else { _cursor = -2; return; }
        }
        while (Stopwatch.GetTimestamp() < _until);
    }

    // Asks still out for figures FM has given of nobody
    private static int Nobodys() { int n = 0; for (int i = 0; i < _sent.Length; i++) if (_came[i] == 0) n += _sent[i]; return n; }

    // Name, position, minutes and average rating
    private static void AskWho(int p)
    {
        int gen = _gen, nm = Measures.Length;
        var row = new float[nm + 3];
        Array.Fill(row, float.NaN);
        Rows.Add(row);
        Names.Add("");
        _unknown++;
        bool named = false, known = false;
        Ask(p, "Name", v =>
        {
            if (named || gen != _gen) return;
            named = true;
            _answered++;
            if (p < Names.Count) Names[p] = Fm.Text(v?.AsString() ?? "");
        });
        void Then()
        {
            if (known || float.IsNaN(row[nm]) || float.IsNaN(row[nm + 1])) return;
            known = true;
            _unknown--;
            if (!float.IsInfinity(row[nm]) && row[nm + 1] > 0f) _due.Enqueue(p);
        }
        Number(p, PositionField, row, nm, gen, Then);
        Number(p, MinutesField, row, nm + 1, gen, Then);
        Number(p, RatingField, row, nm + 2, gen, null);
    }

    // The next of the player's figures that is asked for
    private static void AskFigure()
    {
        int nm = Measures.Length;
        var row = Rows[_one];
        bool ranked = row[nm + 1] >= MinMinutes;
        while (_figure < nm && !(ScoreRule.Asked(_figure, (int)row[nm]) && (ranked || _figure < ScoreRule.Shown))) _figure++;
        if (_figure < nm) { Number(_one, Fields[_figure], row, _figure, _gen, null); _figure++; }
        if (_figure >= nm) _one = -1;
    }

    private static void Number(int p, string field, float[] row, int at, int gen, Action then) { _sent[at]++; Ask(p, field, v =>
    {
        if (!float.IsNaN(row[at]) || gen != _gen) return;
        _answered++; _came[at]++;
        row[at] = (float)(Fm.Num(v) ?? double.NaN);
        if (float.IsNaN(row[at])) row[at] = float.NegativeInfinity; // answered, not a number
        then?.Invoke();
    }); }

    private static void Ask(int p, string field, Action<TypedValue> sink)
    {
        _issued++;
        try { Handles.Add(Fm.Request(Players[p], field, sink)); }
        catch { _answered++; }
    }

    // 0.7.78 (code sweep 18 Dec): FM's loading screen closed outside a match (a save loaded, or back at the start screen).
    // The last save's league is dropped and read again for this one, as after a fresh start; it was kept up to 30 min,
    // so another save's players stood in as the peers (and as our own squad).
    // openedAt: when that loading screen opened. A read begun after it is the new save's (FM can answer for the new
    // career while its loading screen is still up), and is kept.
    private static int _saveNotes, _teamNoteReads;
    private static float _beganAt = -1f, _dataBeganAt = -1f;   // when the read under way, and the read published, began
    public static void NewSave(float openedAt)
    {
        OtherLeagues.Stale();
        KeyFindings.DropLeague("FM loaded a save");   // 0.7.84: the clubs' Team Analytics figures were the last save's
        bool dataOld = Ready && _dataBeganAt < openedAt;
        bool readOld = _stage != Stage.WaitCareer && _beganAt < openedAt;
        if (dataOld)
        {
            Home = new PeerPool("", true); ByName.Clear(); ByTeam.Clear(); Ratings.Clear();
            // the competition name goes too, unless the read kept below (this save's) has already asked for it
            if (readOld || _stage != Stage.Players) Competition = "";
            Reads++;
        }
        if (_stage == Stage.WaitCareer && _readAt < 0) _next = 0;   // 0.10.14: ask for the career now, not in up to 5 s
        if (!dataOld && !readOld && !(_stage == Stage.WaitCareer && _readAt >= 0 && _dataBeganAt < openedAt)) return;
        if (readOld || _stage == Stage.WaitCareer)
        {
            // the last save's read (under way, or the next one due in up to 30 min): stopped, and started again for this
            // save as after a fresh start
            _gen++;   // answers to the read in progress are dropped
            Fm.Release(Handles);
            _stage = Stage.WaitCareer;
            _next = 0; _nextReadAt = 0; _readAt = -1; _failures = 0;
            _cursor = -1; _teamsPending = -1; _teamsAsked = 0; _issued = _answered = _unknown = 0; _due.Clear(); _one = -1; _warm = -1; _seenAnswers = -1;
            Players.Clear(); PlayerTeam.Clear(); _teamNames = Array.Empty<string>(); Rows.Clear(); Names.Clear();
        }
        if (_saveNotes++ < 4) Out.Line($"league: FM loaded a save (its loading screen closed): {(dataOld ? "the last save's league dropped" : "no league data from the last save")}, {(readOld || _stage == Stage.WaitCareer ? "read again for this one" : "the read under way is this save's")}");
    }

    // 0.13: each position's ranks for the data score are worked out ahead, one position a frame, so that no page does it as
    // it opens. The first two reads are written down: what the scores came to, and the new figures (none read before 0.13).
    private static int _warm = -1, _warmNotes;
    private static double _warmMs, _warmMax;
    private static readonly List<string> _warmSays = new();
    private static void Warm()
    {
        int nm = Measures.Length;
        long t0 = Stopwatch.GetTimestamp();
        var t = Templates[_warm++];
        if (_warmNotes >= 2) { if (Rows.Count > 0) Home.Score(t.Short, Rows[0], t.Short); }
        else
        {
            var l = Rows.Where(r => r[nm + 1] >= MinMinutes && !float.IsInfinity(r[nm]) && ((int)r[nm] & t.Mask) != 0).Select(r => Home.Score(t.Short, r, t.Short)).Where(s => s != null).Select(s => s.Value).ToList();
            if (l.Count > 0) _warmSays.Add($"{t.Short} {l.Count}: {l.Count(s => s.Score >= 70)} at 70+, {l.Count(s => s.Score >= 90)} at 90+, {l.Max(s => s.Counted)} figures");
        }
        double ms = Ms(Stopwatch.GetTimestamp() - t0);
        _warmMs += ms; _warmMax = Math.Max(_warmMax, ms);
        if (_warm < Templates.Length) return;
        _warm = -1;
        if (_warmNotes++ >= 2) return;
        Out.Line($"league: data scores in {_warmMs:0.0} ms, {_warmMax:0.0} at most a frame: " + string.Join("; ", _warmSays));
        var mid = new List<string>();
        for (int i = ScoreRule.Shown; i < nm; i++)
        {
            var v = Rows.Where(r => r[nm + 1] >= MinMinutes && !float.IsNaN(r[i]) && !float.IsInfinity(r[i])).Select(r => r[i]).OrderBy(x => x).ToList();
            mid.Add(v.Count == 0 ? $"{Measures[i].Key} none" : $"{Measures[i].Key} {v[v.Count / 10]:0.##}/{v[v.Count / 2]:0.##}/{v[v.Count * 9 / 10]:0.##}");
        }
        Out.Line("league: new figures (a tenth lie below, the middle, a tenth lie above): " + string.Join(", ", mid));
    }

    // Read once more soon, where the last one is of too long ago for what is kept of a season (SeasonKeep)
    internal static void Again() => _nextReadAt = Math.Min(_nextReadAt, UnityEngine.Time.realtimeSinceStartup);

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private static void Finish()
    {
        _gen++;   // this read is over: any answer still on its way is dropped
        float now = UnityEngine.Time.realtimeSinceStartup;
        long f0 = Stopwatch.GetTimestamp();   // 0.8.2: what finishing costs (0.8.1 run: 3.6-4.0 ms in one frame)
        int nm = Measures.Length, posI = nm, minI = nm + 1;
        Fm.Release(Handles);
        int placed = Rows.Count(r => !float.IsInfinity(r[posI]) && !float.IsNaN(r[posI]));
        string teams = _teamListMs < 0 ? "the team list never came" : $"{_teamsAsked} teams, the list after {_teamListMs} ms";
        if (placed < MinPlayers)
        {
            // FM gave (almost) nothing: never publish it (that showed "0 peers" everywhere); keep an earlier read if
            // there is one, and try again: 1, 2, 4 ... minutes, at most every 30
            _failures++;
            float wait = Math.Min(RetryAfter * (1 << Math.Min(_failures - 1, 5)), ReadEvery);
            _nextReadAt = now + wait;
            if (_failNotes++ < 6)
                Out.Line($"league: read failed: {Rows.Count} players, {placed} with a position, {_answered}/{_issued} answers, {teams}, {Sw.ElapsedMilliseconds} ms; {(Ready ? "keeping the last read" : "no data yet")}, next try in {wait:0} s");
            return;
        }
        bool partial = _teamsPending > 0;
        _failures = 0;
        _nextReadAt = now + (partial ? PartialEvery : ReadEvery);
        _dataBeganAt = _beganAt;
        OtherLeagues.Stale();   // read again beside ours
        // 0.10.14: a success rate FM left at 0 is no figure, in the group a player is ranked in as for the player
        for (int i = 0; i < Rows.Count; i++) Rows[i] = Trusted(Rows[i]);
        var home = new PeerPool(Competition, true);
        foreach (var t in Templates)
        {
            var peers = Rows.Where(r => !float.IsInfinity(r[posI]) && !float.IsNaN(r[posI]) && ((int)r[posI] & t.Mask) != 0 && r[minI] >= MinMinutes).ToList();
            home.Set(t.Short, peers, nm);
        }
        Home = home;
        for (int i = 0; i < nm; i++) _silent[i] = Rows.All(r => float.IsNaN(r[i]) || float.IsInfinity(r[i]));
        // a keeper's pizza shows what FM has: those of its newer figures that came with numbers to rank
        foreach (var (i, w) in KeeperExtras) Templates[0].W[i] = home.Spread("GK", i) is { Length: > 0 } ? w : 0;
        var rated = new List<(float, float)>(Rows.Count);
        foreach (var r in Rows) rated.Add((r[minI + 1], r[minI]));
        string limits = Ratings.Save();
        Ratings.Read(rated, now: !RatingInk.On);   // 0.10.15: colours on screen stay; the next page has the new limits
        if (Ratings.Save() != limits) Out.File_(Ratings.File, Ratings.Save());   // 0.10.13: the next session starts with them
        long f1 = Stopwatch.GetTimestamp();
        ByName.Clear(); ByTeam.Clear();
        for (int i = 0; i < Rows.Count && i < Names.Count; i++)
        {
            if (string.IsNullOrEmpty(Names[i])) continue;
            int ti = i < PlayerTeam.Count ? PlayerTeam[i] : -1;
            string team = ti >= 0 && ti < _teamNames.Length ? _teamNames[ti] : null;
            var k = new Known { Name = Names[i], Team = team, Values = Rows[i], Src = i < Players.Count ? Players[i] : null };
            ByName[Names[i].ToLowerInvariant()] = k;
            ByName[ShortForm(Names[i]).ToLowerInvariant()] = k;
            string tk = TeamKey(team);
            if (tk.Length == 0) continue;
            if (!ByTeam.TryGetValue(tk, out var list)) ByTeam[tk] = list = new List<Known>();
            list.Add(k);
        }
        // 0.8.1 (WTS idea 25): these names stay out of the logs unless [Privacy] NamesInLogs is on
        if (!Out.Names) Out.AddPrivate(Names.Where(n => !string.IsNullOrEmpty(n)).SelectMany(n => new[] { n, ShortForm(n) }).Concat(_teamNames));
        Reads++;
        long f2 = Stopwatch.GetTimestamp();
        Out.Line($"league: read {Rows.Count} players ({_answered}/{_issued} answers) in {Sw.ElapsedMilliseconds} ms ({teams}, asked in {_frames} frames, {_wantedFrames} of them for a page that waited, held {_heldFor:0.0} s, {Nobodys()} asks left open for figures FM has of nobody{(partial ? $", {_teamsPending} gave none: next read in {PartialEvery / 60f:0} min" : "")}); peers " +
                 string.Join(", ", Templates.Select(t => $"{t.Short} {Peers(t)}")) +
                 $"; finishing {Ms(f2 - f0):0.0} ms (peer lists {Ms(f1 - f0):0.0}, names {Ms(f2 - f1):0.0})");
        if (_teamNoteReads < 2)
            Out.Line(Ratings.Ready ? $"league: average ratings ranked among {Ratings.Players} players with {Ratings.MinMinutes}+ minutes: each step from {Ratings.Save()}" : $"league: average ratings not ranked: under {Ratings.MinPlayers} players with a rating and 90 minutes");
        if (_teamNoteReads++ < 2)
            Out.Line($"league: teams {ByTeam.Count} named of {_teamNames.Length}: " + string.Join(", ", ByTeam.Select(kv => $"{kv.Value[0].Team} {kv.Value.Count}")));
        var missing = Enumerable.Range(0, nm).Where(i => Templates.All(t => Home.Spread(t.Short, i).Length == 0)).Select(i => Measures[i].Field + (_silent[i] ? "" : " (the same for all)")).ToList();
        if (missing.Count > 0) Out.Line("league: no numbers for " + string.Join(", ", missing));
        _warm = 0; _warmMs = _warmMax = 0; _warmSays.Clear();
    }
}
