using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;

namespace Outlier;

// The minutes a match's goals were scored in, the same the match page has. FM's xG chart has a number for each shot that runs ahead of the
// clock (24, 53, 65 and 86 for goals of the 20th, 50th, 61st and 83rd minute, 0.21.2). FM has several lists of what happened: those the
// match page asks are empty once the match is over (0.21.4), its pages of played matches use HomeEventInfos and AwayEventInfos. All are
// asked, and the first that knows as many goals as the chart is taken; else what the match page last knew, if it is of this match.
internal sealed class MatchGoals
{
    private sealed class List { public string Name, Type; public Func<int, bool> Scores; public bool Came; public readonly Named[][] Who = { Array.Empty<Named>(), Array.Empty<Named>() }; public readonly (int Kind, List<int> At)[][] Sides = { Array.Empty<(int, List<int>)>(), Array.Empty<(int, List<int>)>() }; }

    private readonly List<List> _lists = new();
    private ClubAsk _a;
    private int _read = -1, _for = -1;
    private List<int> _minutes;
    public string From = "";                                                  // for the log: whose minutes, or what each list had

    // What the match page knows of the match that is on, or was the last
    private static string _home = "", _homeShort = "", _away = "", _awayShort = "";
    private static List<int> _kept = new(); private static int _keeps;
    // How often each of yours scored in the last match seen here, by his name: FM's list of a played match says only that he did (0.22.0: "1 goal" on Home, he scored two)
    private static Dictionary<string, int> _by = new();
    internal static int? Of(IReadOnlyCollection<string> scorers, string name) => NowRule.Scored(_by, scorers, name);
    internal static void NewSave() { _home = _homeShort = _away = _awayShort = ""; _kept = new(); _by = new(); }
    public static void Keep(NowFacts f)
    {
        _by = NowRule.Scorers(f.Of(f.OursHome));
        var l = f.Events.Where(e => e.Minute >= 0 && e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen).Select(e => e.Minute).OrderBy(m => m).ToList();
        if (l.Count == 0 || l.SequenceEqual(_kept) && _home == f.Home.Team.Name && _away == f.Away.Team.Name) return;
        (_home, _homeShort, _away, _awayShort, _kept) = (f.Home.Team.Name, f.Home.Short, f.Away.Team.Name, f.Away.Short, l); _keeps++;
    }

    public void End() => _a?.End();

    public void Tick(TypedValue fixture, float now)
    {
        if (_a == null)
        {
            if (!ClubOurs.Who(now)) return;
            _a = new ClubAsk("matchgoals") { Stays = true };
            List New(string name, string type, Func<int, bool> scores) { var l = new List { Name = name, Type = type, Scores = scores }; _lists.Add(l); return l; }
            List ended = New("events", "EventType", LastMatchPlan.Ended), side = New("incidents", "IncidentType", LastMatchPlan.Scores), team = New("team's", "IncidentType", LastMatchPlan.Scores), both = New("both's", "IncidentType", LastMatchPlan.Scores);
            foreach (bool home in new[] { true, false })
            {
                int s = home ? 0 : 1; string w = home ? "Home" : "Away";
                var at = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", fixture), ("match", fixture), ("ishometeam", TypedValue.Create(home)), ("showalleventtypes", TypedValue.Create(true)));
                _a.List(fixture, w + "EventInfos", l => Rows(ended, s, l), false, at, 30);
                _a.List(fixture, $"Incidents{w}Team", l => Rows(side, s, l), false, at, 60);
                _a.List(fixture, "TeamIncidents", l => Rows(team, s, l), false, at, 60);
                if (home) _a.List(fixture, "Incidents", l => Rows(both, 0, l), false, at, 80);
            }
        }
        _a.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 1000);
    }

    private void Rows(List list, int side, List<TypedValue> rows)
    {
        list.Came = true;
        if (rows.Count == 0 && list.Sides[side].Length > 0) return;
        var had = new (int Kind, List<int> At)[rows.Count]; for (int i = 0; i < had.Length; i++) had[i] = (-1, null);
        list.Sides[side] = had; var who = new Named[rows.Count]; list.Who[side] = who; bool names = list.Name == "events";
        for (int i = 0; i < rows.Count; i++)
        {
            int k = i; who[k] = new Named(); if (names) _a.Named(rows[k], "Player", who[k], 0, false);      // for the opened graph
            _a.Num(rows[k], list.Type, n => had[k].Kind = (int)n, false);
            _a.Text(rows[k], "TimeString", x => had[k].At = LastMatchPlan.When(x), false);
        }
    }

    public int Version => _a?.Version ?? 0;

    // The scorers of these goals ("" where FM doesn't say): Last Match's opened story
    public List<string> Scorers(IReadOnlyList<(int Minute, bool Home)> goals)
    {
        var told = new List<(int, List<int>, string, bool)>();
        foreach (var l in _lists) if (l.Name == "events") for (int s = 0; s < 2; s++) for (int i = 0; i < l.Sides[s].Length; i++) told.Add((l.Sides[s][i].Kind, l.Sides[s][i].At, l.Who[s][i]?.Name ?? "", s == 0));
        return LastMatchPlan.Scorers(goals, told);
    }

    // The minutes of the goals that stand at these places on FM's chart, the first one first; null while nobody knows them all
    public List<int> Minutes(IReadOnlyList<float> at, string home, string away)
    {
        int stamp = (_a?.Version ?? 0) * 31 + _keeps;
        if (_read == stamp && _for == at.Count) return _minutes;
        _read = stamp; _for = at.Count; _minutes = null; From = "";
        foreach (var l in _lists)
        {
            _minutes = LastMatchPlan.Scored(l.Sides[0].Concat(l.Sides[1]), l.Scores, at.Count);
            if (_minutes != null) { From = l.Name; return _minutes; }
            From += $"{(From == "" ? "" : ", ")}{l.Name} {(l.Came ? $"{l.Sides[0].Length}+{l.Sides[1].Length} [{string.Join(" ", l.Sides[0].Concat(l.Sides[1]).Select(r => $"{r.Kind}@{(r.At == null ? "-" : string.Join("/", r.At))}"))}]" : "no answer")}";
        }
        if (_kept.Count == at.Count && (home == _home || home == _homeShort) && (away == _away || away == _awayShort) && LastMatchPlan.Same(at, _kept)) { From = "the match page"; _minutes = _kept; }
        return _minutes;
    }
}
