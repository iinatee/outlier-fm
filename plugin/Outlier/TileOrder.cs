using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.16: the one order of the graphs on Team and Player Analytics (Nathan 23 Dec 2026, 16:13: "Have team and player analytic
// graphs retain a sensible structure when selected"). FM lists them as they were pinned, so one switched off and on again went
// to the end. Here a graph's place comes from its title alone: the pizzas that sum a team up, the general graphs, then by phase
// of play as in the band above the page (Picker, approved 15 Dec), each phase's set pieces last. Free of Unity and FM types, so
// that it can be tested.
internal static class TileOrder
{
    // Open play from the back to the front of the pitch; the first key that the visual's subject contains wins
    // (so the longer keys come before the shorter ones they contain).
    private static readonly (string Key, int Rank)[] Topics =
    {
        ("goalkeeping", 0),
        ("team defending", 10), ("defending", 11), ("defensive efficiency", 12), ("aerial", 13), ("tackling", 14),
        ("defensive actions", 15), ("pressing", 16),
        ("possession gained", 20), ("possession lost", 29), ("possession", 21), ("pitch tilt", 22),
        ("passing dynamics", 23), ("passing progression", 30), ("passing", 24), ("passes attempted", 25),
        ("movement", 26), ("physical", 27),
        ("creativity", 30), ("crossing", 31), ("assisting", 32),
        ("expected attacking", 40), ("team attacking", 40), ("attacking efficiency", 41), ("shooting", 42), ("scoring", 43),
    };

    private static readonly (string Word, int Rank, string Abbr)[] Positions =
    {
        ("goalkeepers", 0, "GK"), ("defenders", 1, "DEF"), ("midfielders", 2, "MID"), ("attackers", 3, "ATT"),
        ("forwards", 3, "FWD"), ("strikers", 3, "ST"),
    };

    private static readonly string[] Pizzas = { "general performance", "team defending", "team attacking" };

    public static int Topic(string topic)
    {
        foreach (var (k, r) in Topics) if (topic.Contains(k)) return r;
        return 50;
    }

    public static (string Topic, int Pos, string Abbr) SplitPos(string name)
    {
        int at = name.LastIndexOf(" - ", StringComparison.Ordinal);
        if (at > 0)
        {
            string tail = name.Substring(at + 3).Trim().ToLowerInvariant();
            foreach (var (w, r, a) in Positions) if (tail == w) return (name.Substring(0, at).Trim(), r, a);
        }
        return (name, -1, null);
    }

    // One of the tall graphs: they stand together at the top, so that every other row is of one height.
    public static bool Pizza(string title) => title != null && Array.IndexOf(Pizzas, title.Trim().ToLowerInvariant()) >= 0;

    public static (int Part, int SetPiece, int Topic, int Pos) Key(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return (9, 0, 0, 0);
        var (name, pos, _) = SplitPos(title.Trim());
        string t = name.ToLowerInvariant();
        int pizza = Array.IndexOf(Pizzas, t);
        if (pizza >= 0 && pos < 0) return (0, 0, pizza, 0);
        if (t.Contains("general")) return (1, 0, 0, pos);
        if (t == "goal output") return (1, 0, 1, pos);
        if (t == "aerial") return (1, 0, 2, pos);
        if (t.Contains("first contact")) return (3, 1, 1, pos);
        if (t.Contains("set piece")) return t.Contains("defen") ? (3, 1, 0, pos) : (6, 1, t.Contains("goal") ? 1 : 0, pos);
        int topic = Topic(t);
        if (topic == 0) return (2, 0, t == "goalkeeping" ? 0 : 1, pos);
        return (topic < 20 ? 3 : topic < 30 ? 4 : topic < 40 ? 5 : topic < 50 ? 6 : 7, 0, topic, pos);
    }

    // The places in FM's list, in the order they are shown: two graphs of one key, and those without a title yet, as FM has them.
    public static int[] Places(IReadOnlyList<string> titles) =>
        Enumerable.Range(0, titles.Count).OrderBy(i => Key(titles[i])).ThenBy(i => i).ToArray();
}
