using System;
using System.Collections.Generic;

namespace Outlier;

// After 0.55.0 (owner 1 Jan 2027, of Squad and Tactics: "Slight hitch as previously noted."): which page is made ready beside the screen before anybody asks for it, and when (PageAhead). Free of
// Unity and FM types, so Outlier.Tests checks it.
//
// A kept page goes with every Continue, and FM needs 0.3 to 0.5 s to make the next one: one frame of 60 to 130 ms and twenty of 17 to 44. That was the first visit after each Continue. The work is
// the same here, but it is done while somebody reads: the mouse and the keys still, nothing moving, the game standing. Only for a page that was opened by its row in this session and not
// too many days ago, a few times a day at most, and never again once it has gone twice by what it said itself while it was made.
//
// After 0.58.2 (its run of 2 Jan 2027: nothing was ready after the first Continue that followed a load, as nobody had opened either since that load): and as if it had been opened on the day of the
// load, where the row asks for its page with what it always does (First).
internal sealed class PageAheadRule
{
    internal const float Still = 1f;              // nobody has touched the mouse or a key for so long
    internal const float Settled = 2f;            // nor has FM been asked for a page
    internal const float After = 3f;              // and the game stands: Home has read its own by then
    internal const float Again = 12f;             // after somebody changed something and the page went for it: there may be more to come
    internal const float Slow = 6f;               // a step that takes longer has failed
    internal const float Rests = 0.15f;           // whole for so long: it is ready
    internal const int Days = 10, ADay = 3, Wrongs = 2;

    private sealed class Of { public int Visited = int.MinValue, Day = int.MinValue, Made, Wrong; public float Went = -1000f; }
    private readonly Dictionary<string, Of> _of = new(StringComparer.Ordinal);
    private Of At(string page) { if (!_of.TryGetValue(page, out var o)) _of[page] = o = new Of(); return o; }

    // May a step be taken that is one long frame?
    internal static bool Quiet(bool calm, float still, float asked, float stands) => still >= Still && asked >= Settled && stands >= After && calm;

    // It was opened by its row. day: how often the game has gone on
    internal void Visited(string page, int day) => At(page).Visited = day;

    internal bool Wants(string page, int day, float now)
    {
        if (!_of.TryGetValue(page, out var o) || o.Visited == int.MinValue || day - o.Visited > Days || o.Wrong >= Wrongs) return false;
        return now - o.Went >= Again && (o.Day != day || o.Made < ADay);
    }

    internal void Begins(string page, int day) { var o = At(page); if (o.Day != day) { o.Day = day; o.Made = 0; } o.Made++; }

    // It had to go before anybody saw it. itself: for what it said as it was made. The game going on is no reason to wait
    internal void Went(string page, float now, bool itself, bool day) { var o = At(page); if (itself) o.Wrong++; if (!day) o.Went = now; }

    // What its row asks FM for the page with: the same in every log from 0.52.0 to 0.58.2, but for the team. team: ours, as MarkPages says one ("24:480"). Null: that is no team, or nothing is known of this page
    internal static List<PageKeepRule.Given> First(string page, string team)
    {
        if (team == null || !team.StartsWith("24:", StringComparison.Ordinal)) return null;
        return page switch
        {
            "TeamSquadReport" => new() { new("team", false, team) },
            "TacticalPlannerTool" => new() { new("team", false, team), new("boolean", false, "b1"), new("tactic", true, "human.team.Tactic"), new("speakto", true, "human.team.Tactic.SpeakTo") },
            _ => null,
        };
    }

    internal bool Given(string page) => _of.TryGetValue(page, out var o) && o.Wrong >= Wrongs;
}
