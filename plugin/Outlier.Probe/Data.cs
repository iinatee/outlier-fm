using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SI.Bindable;
using SI.Core;

namespace Outlier.Probe;

// Answers the brief's main unknown: can code read per-90 stats, minutes and
// competition for any player, in bulk, and how fast?
internal static class Data
{
    private enum Stage { WaitCareer, Paths, Catalogue, Bulk, Done }

    private static Stage _stage = Stage.WaitCareer;
    private static float _next;
    private static int _careerChecks;
    private static string _team;

    // Absolute paths tried once a career is loaded. game.GameCurrentManagerClubTeam
    // and team.Division come from FM's own screens.
    private const string T = "game.GameCurrentManagerClubTeam";
    private static readonly string[] Paths =
    {
        T + ".Name", T + ".Players", T + ".Division", T + ".Division.Name",
        T + ".Division.Teams", T + ".Division.TeamStats", T + ".Division.TeamStats.Teams",
        T + ".Division.PlayerStats", T + ".Division.PlayerStats.Players",
        T + ".MainDivision", T + ".NextMatchCompetition.Name", "human.Team.Name", "game.CurrentDate",
    };
    private static readonly Dictionary<string, TypedValue> Got = new();

    private static readonly SortedDictionary<string, string> Catalogue = new();
    private static readonly List<string> NumericFields = new();

    private static readonly List<TypedValue> BulkPlayers = new();
    private static readonly Dictionary<int, Dictionary<string, string>> Rows = new();
    private static int _issued, _answered;
    private static Stopwatch _sw;
    private static float _bulkDeadline;
    private static bool _bulkIssued;
    private static int _teamsPending;

    public static void Tick(float t)
    {
        if (t < _next) return;
        switch (_stage)
        {
            case Stage.WaitCareer:
                _next = t + 5;
                if (Fm.B == null) { if (_careerChecks++ % 12 == 0) Out.Line("data: binding system not found yet"); return; }
                if (_careerChecks++ % 12 == 0) Out.Line("data: waiting for a loaded career");
                Fm.Once(T + ".Name", v =>
                {
                    string s = v?.AsString();
                    if (_stage == Stage.WaitCareer && !string.IsNullOrWhiteSpace(s) && !s.StartsWith("FM.") && !s.StartsWith("SI."))
                    {
                        _team = s;
                        _stage = Stage.Paths;
                        _next = UnityEngine.Time.realtimeSinceStartup + 20;
                        Out.Line($"data: career loaded, manager's team = {s}. Tests start in 20 s");
                    }
                });
                break;

            case Stage.Paths:
                _stage = Stage.Catalogue;
                _next = t + 15;
                foreach (var p in Paths)
                {
                    string path = p;
                    Probe.Safe("path " + path, () => Fm.Once(path, v =>
                    {
                        Got[path] = v;
                        Out.Line($"data: {path} -> {Fm.Describe(v)}");
                    }));
                }
                break;

            case Stage.Catalogue:
                _stage = Stage.Bulk;
                _next = t + 25;
                Probe.Safe("catalogue", RunCatalogue);
                break;

            case Stage.Bulk:
                if (!_bulkIssued) { _next = t + 1; Probe.Safe("bulk", StartBulk); return; }
                _next = t + 1;
                if (_teamsPending > 0 && t < _bulkDeadline) return;
                if (_answered >= _issued || t > _bulkDeadline)
                {
                    _stage = Stage.Done;
                    Probe.Safe("bulk report", ReportBulk);
                }
                break;
        }
    }

    private static TypedValue FirstOwnPlayer(out int squad)
    {
        squad = 0;
        if (!Got.TryGetValue(T + ".Players", out var v)) return null;
        var list = Fm.AsList(v);
        if (Fm.N(list) == 0) return null;
        squad = Fm.N(list);
        return Fm.AsTyped(list[0]);
    }

    // Ask one player for every stat-like property FM knows, to learn which answer.
    private static void RunCatalogue()
    {
        var player = FirstOwnPlayer(out int squad);
        if (player == null) { Out.Line("data: catalogue skipped, no squad list answered"); return; }
        Out.Line($"data: squad list has {squad} entries; first entry {Fm.Describe(player)}");

        var rx = new Regex("(Per90|Minutes|Mins|Appearances|Apps|Starts|Goals|Assists|Competition|Position|Age|Rating|Percentage|Ratio|Completed|Attempted|Won|Tackles|Interceptions|Headers|Dribbles|Passes|Crosses|Shots|Expected|Saves|Clean|Season)", RegexOptions.IgnoreCase);
        var playerTypes = Schema.TypeProps.Where(kv => kv.Key.Contains("Player") || kv.Key.Contains("SeasonStats") || kv.Key.Contains("Person")).ToList();
        Out.Line($"data: player-like data types: {string.Join(", ", playerTypes.Select(kv => kv.Key + "(" + kv.Value.Count + ")").Take(40))}");
        IEnumerable<string> pool = playerTypes.Count > 0 ? playerTypes.SelectMany(kv => kv.Value) : Schema.PropertyNames;
        var names = pool.Where(n => rx.IsMatch(n)).Distinct().Take(900).ToList();
        var paths = new List<string> { "Name", "SeasonStats", "SeasonStats.SeasonStatsSelectedCompetitionsData", "ComparisonStatsByScope" };
        paths.AddRange(names);
        paths.AddRange(names.Where(n => n.Contains("Per90") || n.Contains("Minutes") || n.Contains("Appearances")).Select(n => "SeasonStats." + n));
        Out.Line($"data: asking the first player for {paths.Count} properties");
        foreach (var p in paths)
        {
            string path = p;
            try
            {
                Fm.Request(player, path, v =>
                {
                    string d = Fm.Describe(v);
                    if (d.Contains("(no text)") || d.EndsWith("] ")) return;
                    Catalogue[path] = d;
                    if (Fm.Num(v) is double && !NumericFields.Contains(path)) NumericFields.Add(path);
                });
            }
            catch { }
        }
    }

    private static void StartBulk()
    {
        _bulkIssued = true;
        var sb = new StringBuilder("path\tvalue\n");
        foreach (var kv in Catalogue) sb.Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
        Out.File_("player-catalogue.tsv", sb.ToString());
        Out.Line($"data: first player answered {Catalogue.Count} properties, {NumericFields.Count} numeric (player-catalogue.tsv)");
        foreach (var k in new[] { "Name", "SeasonStats", "SeasonStats.SeasonStatsSelectedCompetitionsData", "ComparisonStatsByScope" })
            if (Catalogue.TryGetValue(k, out var d)) Out.Line($"data:   {k} = {Trim(d, 600)}");
        foreach (var f in NumericFields.Where(f => f.Contains("Per90") || f.Contains("Minutes")).Take(40))
            Out.Line($"data:   {f} = {Trim(Catalogue[f], 200)}");

        // Gather every player in the league: the division's player-stats list
        // if FM gives one, otherwise each division team's squad.
        _sw = Stopwatch.StartNew();
        _bulkDeadline = UnityEngine.Time.realtimeSinceStartup + 120;
        if (Got.TryGetValue(T + ".Division.PlayerStats.Players", out var ps) && Fm.N(Fm.AsList(ps)) > 0)
        {
            var pl = Fm.AsList(ps);
            Out.Line($"data: division player-stats list has {Fm.N(pl)} players");
            for (int i = 0; i < Fm.N(pl); i++) BulkPlayers.Add(Fm.AsTyped(pl[i]));
            IssueBulk();
            return;
        }
        TypedValue teamsV = null;
        if (!Got.TryGetValue(T + ".Division.Teams", out teamsV) || Fm.AsList(teamsV) == null)
            Got.TryGetValue(T + ".Division.TeamStats.Teams", out teamsV);
        var teams = Fm.AsList(teamsV);
        if (Fm.N(teams) == 0)
        {
            Out.Line("data: no league-wide list answered; bulk test uses own squad only");
            var own = Fm.AsList(Got.GetValueOrDefault(T + ".Players"));
            for (int i = 0; i < Fm.N(own); i++) BulkPlayers.Add(Fm.AsTyped(own[i]));
            IssueBulk();
            return;
        }
        Out.Line($"data: division has {Fm.N(teams)} teams; reading each squad");
        _teamsPending = Fm.N(teams);
        for (int i = 0; i < Fm.N(teams); i++)
        {
            var team = Fm.AsTyped(teams[i]);
            Fm.Request(team, "Players", v =>
            {
                var l = Fm.AsList(v);
                for (int j = 0; j < Fm.N(l); j++) BulkPlayers.Add(Fm.AsTyped(l[j]));
                if (--_teamsPending == 0) IssueBulk();
            });
        }
    }

    private static void IssueBulk()
    {
        var fields = new List<string> { "Name" };
        fields.AddRange(NumericFields.Where(f => f.Contains("Minutes")).Take(2));
        fields.AddRange(NumericFields.Where(f => f.Contains("Per90")).Take(8));
        if (Catalogue.ContainsKey("SeasonStats.SeasonStatsSelectedCompetitionsData")) fields.Add("SeasonStats.SeasonStatsSelectedCompetitionsData");
        Out.Line($"data: bulk read of {BulkPlayers.Count} players x {fields.Count} fields: {string.Join(", ", fields)}");
        _sw.Restart();
        int n = Math.Min(BulkPlayers.Count, 4000);
        for (int i = 0; i < n; i++)
        {
            int row = i;
            Rows[row] = new Dictionary<string, string>();
            foreach (var f in fields)
            {
                string field = f;
                _issued++;
                try
                {
                    Fm.Request(BulkPlayers[i], field, v =>
                    {
                        _answered++;
                        Rows[row][field] = field == "Name" ? v?.AsString() : (Fm.Num(v)?.ToString("0.###", CultureInfo.InvariantCulture) ?? Trim(Fm.Describe(v), 120));
                    });
                }
                catch { _answered++; }
            }
        }
        Out.Line($"data: {_issued} requests issued in {_sw.ElapsedMilliseconds} ms");
    }

    private static void ReportBulk()
    {
        Out.Line($"data: bulk finished: {_answered}/{_issued} answers in {_sw?.ElapsedMilliseconds ?? 0} ms for {Rows.Count} players");
        var cols = Rows.Values.SelectMany(r => r.Keys).Distinct().ToList();
        var sb = new StringBuilder(string.Join("\t", cols) + "\n");
        foreach (var r in Rows.Values.Take(60)) sb.Append(string.Join("\t", cols.Select(c => r.GetValueOrDefault(c, "")))).Append('\n');
        Out.File_("bulk-sample.tsv", sb.ToString());
        foreach (var c in cols)
            Out.Line($"data:   {c}: answered for {Rows.Values.Count(r => r.ContainsKey(c))} players");
        Out.Line("data: PROBE COMPLETE");
    }

    private static string Trim(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n) + "…";
}
