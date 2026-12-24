using System;
using System.Collections.Generic;
using System.Diagnostics;
using SI.Core;

namespace Outlier;

// The minutes a match's goals were scored in, from FM's own list of what happened (the match page asks the same). FM's xG chart has a
// number for each shot that starts out level with the clock and is three or four ahead by the first goal: 24, 53, 65 and 86 for goals of
// the 20th, 50th, 61st and 83rd minute (0.21.2). FM has a long list that wants "showalleventtypes" beside the ask and a short one: the
// one that knows as many goals as the chart is taken.
internal sealed class MatchGoals
{
    private readonly List<(int Kind, int Minute)[]>[] _lists = { new(), new() };
    private ClubAsk _a;
    private int _read = -1, _for = -1;
    private List<int> _minutes;

    public void End() => _a?.End();

    public void Tick(TypedValue fixture, float now)
    {
        if (_a == null)
        {
            if (!ClubOurs.Who(now)) return;
            _a = new ClubAsk("matchgoals") { Stays = true };
            foreach (bool home in new[] { true, false })
            {
                var at = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", fixture), ("match", fixture), ("ishometeam", TypedValue.Create(home)), ("showalleventtypes", TypedValue.Create(true)));
                _a.List(fixture, home ? "IncidentsHomeTeam" : "IncidentsAwayTeam", l => Rows(0, home ? 0 : 1, l), false, at, 80);
                _a.List(fixture, "TeamIncidents", l => Rows(1, home ? 0 : 1, l), false, at, 80);
            }
        }
        _a.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 1000);
    }

    private void Rows(int list, int side, List<TypedValue> rows)
    {
        var to = _lists[list]; while (to.Count < 2) to.Add(Array.Empty<(int, int)>());
        if (rows.Count == 0 && to[side].Length > 0) return;
        var had = new (int Kind, int Minute)[rows.Count]; for (int i = 0; i < had.Length; i++) had[i] = (-1, -1);
        to[side] = had;
        for (int i = 0; i < rows.Count; i++)
        {
            int k = i;
            _a.Num(rows[k], "IncidentType", n =>
            {
                if (had[k].Kind == (int)n) return;
                had[k].Kind = (int)n;
                if (LastMatchPlan.Scores((int)n)) _a.Text(rows[k], "TimeString", x => had[k].Minute = NowRule.Minute(x), false);
            }, false);
        }
    }

    // The minutes of this many goals, the first one first; null while FM's lists don't know them all
    public List<int> Minutes(int goals)
    {
        if (_a == null) return null;
        if (_read == _a.Version && _for == goals) return _minutes;
        _read = _a.Version; _for = goals; _minutes = null;
        foreach (var sides in _lists)
        {
            var all = new List<(int, int)>(); foreach (var s in sides) all.AddRange(s);
            if ((_minutes = LastMatchPlan.Scored(all, goals)) != null) break;
        }
        return _minutes;
    }
}
