using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// A player's own Player Analytics (profile > Performance): which dot is the player whose page it is, and what the pizza says of them.
// Free of Unity and FM types, so that it can be tested. ManPage.cs asks FM.
internal static class ManRule
{
    // The dot of this player, by name; two of one name are told apart by their club. -1: not there, or not certain
    internal static int Find(IReadOnlyList<(string Name, string Team)> dots, string name, string team)
    {
        if (string.IsNullOrWhiteSpace(name)) return -1;
        var at = new List<int>();
        for (int i = 0; i < dots.Count; i++) if (Same(dots[i].Name, name)) at.Add(i);
        if (at.Count > 1) at.RemoveAll(i => !Same(dots[i].Team, team));
        return at.Count == 1 ? at[0] : -1;
    }

    // Who of these "Tottenham - Omar Marmoush" is (FM's key in a message): the name at its end, and of two of one name the one whose club it begins with. -1: nobody, or not certain
    internal static int Named(string said, IReadOnlyList<(string Name, string Team)> men)
    {
        string s = HubPicks.Norm(said ?? ""); if (s == "") return -1; var at = new List<int>(); int cut = (said ?? "").IndexOf(" - ", StringComparison.Ordinal); string name = cut < 0 ? s : HubPicks.Norm(said[(cut + 3)..]), club = cut < 0 ? "" : HubPicks.Norm(said[..cut]);
        for (int i = 0; i < men.Count; i++) if (!string.IsNullOrWhiteSpace(men[i].Name) && HubPicks.Norm(men[i].Name) == name) at.Add(i);
        if (at.Count > 1) at.RemoveAll(i => club == "" || !(HubPicks.Norm(men[i].Team ?? "") is { Length: > 0 } t && (t.StartsWith(club, StringComparison.Ordinal) || club.StartsWith(t, StringComparison.Ordinal))));
        return at.Count == 1 ? at[0] : -1;
    }

    internal enum Dot { Wait, One, Nobody }

    // What a graph marks. at: Find's answer; named: the player's name and that of every dot are known; reading: FM is asked for its list of this
    // player's graphs, which can be another kind's than the first ones it hands over (0.43.0: a defensive midfielder opened on the
    // midfielders' graphs without being in them, and FM's list had the defenders'); waited: seconds. Never the whole club: that reads as if
    // they were all this player.
    internal static Dot Mark(int at, bool named, bool reading, float waited) =>
        at >= 0 ? Dot.One : !named && waited < NameCap || reading && waited < ListCap ? Dot.Wait : Dot.Nobody;
    internal const float NameCap = 1f, ListCap = 1.6f;

    private static bool Same(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && HubPicks.Norm(a) == HubPicks.Norm(b) && HubPicks.Norm(a) != "";

    // "Better than the median in 6 of 8 measures. In the top 10% for passes and tackles won %."
    internal static string Summary(IReadOnlyList<(string Name, int Pct, bool Better)> all)
    {
        if (all.Count == 0) return "";
        string o = $"Better than the median in {all.Count(s => s.Better)} of {all.Count} measures.";
        var top = all.Where(s => s.Pct >= 90).OrderByDescending(s => s.Pct).Select(s => s.Name).ToList();
        var low = all.Where(s => s.Pct <= 10).OrderBy(s => s.Pct).Select(s => s.Name).ToList();
        if (top.Count > 0) o += $" In the top 10% for {List(top)}.";
        if (low.Count > 0) o += $" In the bottom 10% for {List(low)}.";
        return o;
    }

    // three by name; how many more there are is said, so that the three never read as all of them
    private static string List(List<string> l)
    {
        var n = l.Select(Insight.LowerFirst).ToList();
        if (n.Count > 4) { int more = n.Count - 3; n = n.Take(3).ToList(); n.Add(more + " more"); }
        return n.Count == 1 ? n[0] : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[^1];
    }
}
