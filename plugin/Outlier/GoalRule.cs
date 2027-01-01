using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Who scored the goal that has just fallen, by FM's own figures of the players. FM's pop-up after a goal takes its player from the line of commentary, and that line can have the
// defender in it first (owner 1 Jan 2027, of 0.55.0: "Some goals have the wrong player called after they're scored. It'll commonly show the defender involved rather than the
// goalscorer."). A goal in a player's figures is his. Free of Unity and FM: the tests read it.
internal sealed class GoalRule
{
    internal const float Fresh = 40;      // a goal seen longer ago than this is not the one a pop-up speaks of
    private readonly Dictionary<(bool Home, int No), (int Goals, int Assists)> _had = new();
    private readonly List<(bool Home, int No, bool Goal, float At)> _new = new();

    // A player's figures as they are now. What he had when first seen is no news
    internal void See(bool home, int no, double goals, double assists, float now)
    {
        if (no <= 0 || !(goals >= 0)) return; int g = (int)goals, a = assists >= 0 ? (int)assists : 0;
        if (_had.TryGetValue((home, no), out var was))
        {
            if (g > was.Goals) _new.Add((home, no, true, now)); else if (g < was.Goals) _new.RemoveAll(x => x.Home == home && x.No == no && x.Goal);      // taken back: disallowed, or given to another
            if (a > was.Assists) _new.Add((home, no, false, now)); else if (a < was.Assists) _new.RemoveAll(x => x.Home == home && x.No == no && !x.Goal);
        }
        _had[(home, no)] = (g, a);
    }

    // The one who scored, or 0 while the figures don't say. named: whom the pop-up has; he is right as soon as he has a new goal. Two others with one each: nobody is put there
    internal int Scorer(bool home, int named, float now) => One(home, named, true, now);
    internal int Helper(bool home, float now) => One(home, 0, false, now);
    private int One(bool home, int named, bool goal, float now)
    {
        var l = _new.Where(x => x.Home == home && x.Goal == goal && now - x.At <= Fresh).Select(x => x.No).Distinct().ToList();
        return l.Contains(named) ? named : l.Count == 1 ? l[0] : 0;
    }

    // The pop-up has gone: the next one speaks of another goal
    internal void Told(bool home) => _new.RemoveAll(x => x.Home == home);
}
