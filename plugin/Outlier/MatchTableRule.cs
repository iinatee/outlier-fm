using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The table on Tactics during a match (MatchTable.cs) in words, without FM or Unity.
internal static class MatchTableRule
{
    internal const string View = "Match view", Waits = "Changes wait for Confirm", Says = "olr-md-says";

    // matchtactics.py makes the columns with FM's nearest words; these are ours (tests/test_match_tactics.py holds the two together)
    internal static readonly Dictionary<string, string> Heads = new()
    {
        ["olr-md-places"] = "Can play", ["olr-md-fitness"] = "Fitness", ["olr-md-rating"] = "Rating", ["olr-md-passes"] = "Passes",
        ["olr-md-distance"] = "Distance", ["olr-md-goals"] = "Goals", ["olr-md-assists"] = "Assists", ["olr-md-says"] = "What stands out",
        ["olr-md-mood"] = "Mood", ["olr-md-form"] = "Form", ["olr-md-season"] = "Season",
    };

    // FM's words for each of the three views that became ours: the shapes together, one of them, both beside each other
    internal static readonly int[] Fms = { 27367, 27369, 27365 };

    // "Nothing to note at this time" on nearly every row, a dash on the bench: only what does stand out is worth a look
    internal static bool Quiet(string s) => string.IsNullOrWhiteSpace(s) || s.Trim() is "-" or "\u2013" || s.TrimStart().StartsWith("Nothing to note", StringComparison.OrdinalIgnoreCase);

    // One row of the table: his number (-1: not read), his name, and whether he has a place on the pitch in it
    internal readonly record struct Row(int No, string Name, bool On);

    // Who comes on and who goes off, against those who play at the moment (number and name). Null: nobody, or the table can't be read for sure
    internal static (List<string> On, List<string> Off)? Changes(IReadOnlyList<Row> rows, IReadOnlyDictionary<int, string> playing)
    {
        var there = rows.Where(r => r.On).ToList(); if (playing.Count is < 7 or > 11 || there.Count is < 7 or > 11 || there.Any(r => r.No <= 0) || there.Select(r => r.No).Distinct().Count() != there.Count) return null;
        var on = there.Where(r => !playing.ContainsKey(r.No)).Select(r => r.Name).ToList();
        // with a long bench his row may not have been made: the name the match has for him then
        var off = playing.Where(p => there.All(r => r.No != p.Key)).Select(p => rows.FirstOrDefault(r => r.No == p.Key).Name is { Length: > 0 } n ? n : p.Value).Where(n => n != "").ToList();
        return on.Count + off.Count == 0 ? null : (on, off);
    }

    internal static string Count(int n) => n == 1 ? "1 substitution waits" : $"{n} substitutions wait";

    // Who comes on and who goes off, against the eleven as it was before the first change. FM fills the table and its "changes wait" in
    // different frames, so an eleven counts as the one before only once it has stood without anything waiting for a moment.
    internal sealed class Eleven
    {
        private const float Still = 0.4f;
        private List<string> _before, _next;
        private float _since;

        internal bool Settling => _next != null;       // look again soon, whether or not FM changes something
        internal bool Known => _before != null;

        // null: nobody comes on or goes off, or it isn't known
        internal (List<string> On, List<string> Off)? Look(IReadOnlyList<string> now, bool waits, float t)
        {
            if (now.Count is < 7 or > 11 || now.Distinct().Count() != now.Count) return null;      // rows FM is still filling, or two of one name
            if (!waits)
            {
                if (_before != null && Same(_before, now)) { _next = null; return null; }
                if (_next == null || !Same(_next, now)) { _next = now.ToList(); _since = t; }
                else if (t - _since >= Still) { _before = _next; _next = null; }
                return null;
            }
            _next = null;
            if (_before == null) return null;
            List<string> on = now.Except(_before).ToList(), off = _before.Except(now).ToList();
            return on.Count == 0 && off.Count == 0 ? null : (on, off);
        }

        private static bool Same(List<string> a, IReadOnlyList<string> b) => a.Count == b.Count && !a.Except(b).Any();
    }
}
