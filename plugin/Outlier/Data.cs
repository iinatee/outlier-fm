using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using SI.Core;

namespace Outlier;

// Phase 0 data check, second pass: read real per-90 values, minutes and
// competition for every player in the manager's league, and time it.
// Read-only. Results go to BepInEx\outlier-probe\league-sample.tsv and probe.log.
internal static class Data
{
    private enum Stage { WaitCareer, Paths, Teams, Players, Done }

    private static Stage _stage = Stage.WaitCareer;
    private static float _next, _deadline;
    private static int _checks;

    private const string T = "game.GameCurrentManagerClubTeam";
    private static readonly Dictionary<string, TypedValue> Got = new();

    // Field names from FM's own catalogue (types.tsv, data type "player").
    private static readonly string[] Fields =
    {
        "Name", "Age", "Position", "Minutes", "Appearances", "StartingAppearances", "AverageRating",
        "TacklesCompletedPer90", "InterceptionsPer90", "PossessionWonPer90", "HeadersCompletedPer90",
        "ExpectedAssistsPer90", "KeyPassesPer90", "OpenPlayCrossesCompletedPer90", "ProgressivePassesPer90",
        "PassCompletedPer90", "DribblesMadePer90", "ExpectedGoalsPer90", "ShotsPer90", "PressuresCompletedPer90",
        "SeasonStatsSelectedCompetitionsData.PassCompletionPercentage",
        "SeasonStatsSelectedCompetitionsData.HeaderCompletionPercentage",
        "SeasonStatsSelectedCompetitionsData.TacklesCompletedPer90",
    };
    private static readonly string[] Detail = { "SeasonStatsSelectedCompetitionsData", "Club", "Team", "AppearancesForCompetition" };

    private static readonly List<TypedValue> Players = new();
    private static readonly List<Dictionary<string, string>> Rows = new();
    private static int _teamsPending, _issued, _answered;
    private static readonly Stopwatch Sw = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static int _cursor = -1;   // next player to ask, spread over frames

    public const bool Enabled = false;

    public static void Tick(float t)
    {
        if (t < _next) return;
        switch (_stage)
        {
            case Stage.WaitCareer:
                _next = t + 5;
                if (Fm.B == null) return;
                if (_checks++ % 12 == 0) Out.Line("data: waiting for a loaded career");
                Fm.Once(T + ".Name", v =>
                {
                    string s = v?.AsString();
                    if (_stage != Stage.WaitCareer || string.IsNullOrWhiteSpace(s) || s.StartsWith("FM.")) return;
                    _stage = Stage.Paths;
                    _next = UnityEngine.Time.realtimeSinceStartup + 30;
                    Out.Line($"data: career loaded ({Fm.Text(s)}). League check starts in 30 s");
                });
                break;

            case Stage.Paths:
                _stage = Stage.Teams;
                _next = t + 10;
                foreach (var p in new[] { T + ".Division.Name", T + ".Division.TeamList", T + ".Division.NumberOfTeams", T + ".Division.CurrentYear" })
                {
                    string path = p;
                    Probe.Safe(path, () => Fm.Once(path, v => { Got[path] = v; Out.Line($"data: {path} -> {Fm.Text(Fm.Describe(v))}"); }));
                }
                break;

            case Stage.Teams:
                _stage = Stage.Players;
                Probe.Safe("teams", StartTeams);
                _next = t + 1;
                break;

            case Stage.Players:
                if (_cursor >= 0) { Probe.Safe("players", IssueSome); return; }
                _next = t + 0.5f;
                if (t < _deadline && (_teamsPending > 0 || _cursor >= 0 || _answered < _issued)) return;
                _stage = Stage.Done;
                Probe.Safe("report", Report);
                break;
        }
    }

    private static void StartTeams()
    {
        Sw.Restart();
        _deadline = UnityEngine.Time.realtimeSinceStartup + 120;
        var teams = Fm.AsList(Got.GetValueOrDefault(T + ".Division.TeamList"));
        int n = Fm.N(teams);
        Out.Line($"data: league team list has {n} teams");
        if (n == 0) return;
        _teamsPending = n;
        for (int i = 0; i < n; i++)
        {
            var team = Fm.AsTyped(teams[i]);
            Handles.Add(Fm.Request(team, "Players", v =>
            {
                if (_teamsPending <= 0) return;
                var l = Fm.AsList(v);
                for (int j = 0; j < Fm.N(l); j++) Players.Add(Fm.AsTyped(l[j]));
                if (--_teamsPending == 0) _cursor = 0;
            }));
        }
    }

    // Asks 40 players per frame (about 900 bindings), so FM never stalls.
    private static void IssueSome()
    {
        if (_cursor == 0)
        {
            Out.Line($"data: {Players.Count} players across the league's squads after {Sw.ElapsedMilliseconds} ms; reading {Fields.Length} fields each, 40 players a frame");
            Sw.Restart();
            if (Players.Count > 0)
                foreach (var d in Detail)
                {
                    string path = d;
                    Handles.Add(Fm.Request(Players[0], path, v => Out.Line($"data: first player {path} = {Trim(Fm.Text(Fm.Describe(v)), 900)}")));
                }
        }
        int end = Math.Min(Players.Count, _cursor + 40);
        for (int i = _cursor; i < end; i++)
        {
            var row = new Dictionary<string, string>();
            Rows.Add(row);
            foreach (var f in Fields)
            {
                string field = f;
                _issued++;
                try
                {
                    Handles.Add(Fm.Request(Players[i], field, v =>
                    {
                        if (row.ContainsKey(field)) return;
                        _answered++;
                        double? num = Fm.Num(v);
                        row[field] = num.HasValue ? num.Value.ToString("0.###", CultureInfo.InvariantCulture) : Fm.Text(v?.AsString() ?? "");
                    }));
                }
                catch { _answered++; }
            }
        }
        _cursor = end >= Players.Count ? -2 : end;
        if (_cursor == -2) Out.Line($"data: {_issued} requests issued over {Sw.ElapsedMilliseconds} ms");
    }

    private static void Report()
    {
        Out.Line($"data: league read finished: {_answered}/{_issued} answers in {Sw.ElapsedMilliseconds} ms for {Rows.Count} players");
        var sb = new StringBuilder(string.Join("\t", Fields) + "\n");
        foreach (var r in Rows) sb.Append(string.Join("\t", Fields.Select(c => r.GetValueOrDefault(c, "")))).Append('\n');
        if (Out.Names) Out.File_("league-sample.tsv", sb.ToString());   // 0.8.1: names only with [Privacy] NamesInLogs on
        foreach (var c in Fields)
        {
            var vals = Rows.Select(r => r.GetValueOrDefault(c)).Where(x => !string.IsNullOrEmpty(x)).ToList();
            var nums = vals.Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : (double?)null).Where(x => x.HasValue).Select(x => x.Value).ToList();
            string range = nums.Count > 0 ? $" numeric {nums.Count}, min {nums.Min():0.##}, max {nums.Max():0.##}, non-zero {nums.Count(x => x != 0)}" : "";
            Out.Line($"data:   {c}: {vals.Count}/{Rows.Count} answered{range}; e.g. {string.Join(" | ", vals.Take(3))}");
        }
        Fm.Release(Handles);
        Out.Line("data: LEAGUE CHECK COMPLETE (bindings released)");
    }

    private static string Trim(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n) + "…";
}
