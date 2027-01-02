using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The position a player is compared in, where the owner chose another than FM's (2 Jan 2027: "Can you add an ability to recategorise players where they can fit multiple positions. ie ... I play in AM,
// and as such wish to compare him to other AMs rather than strikers"). What can be chosen, and how it is written down. No Unity or FM types (PlayAsTests).
internal static class PlayAsRule
{
    // One line of the menu: a group players are compared in (League.Template's short name), and which of its positions this is for the player. Fits: FM says it can be played there
    internal readonly record struct Choice(string Short, string Name, int Mask, bool Fits);
    private static readonly (string Short, string Name, int[] Bits)[] Groups =
    {
        ("CB", "Centre-back", new[] { 16 }), ("FB", "Full-back", new[] { 4, 8, 32, 64 }), ("DM", "Holding mid", new[] { 128 }), ("CM", "Central mid", new[] { 1024 }),
        ("W", "Winger", new[] { 2048, 4096, 256, 512 }), ("AM", "Attacking mid", new[] { 8192 }), ("ST", "Striker", new[] { 16384 }),
    };
    private const int Left = 8 | 64 | 512 | 4096;

    // own: FM's best position; can: every position FM has for the player. Those that fit first, FM's own at the top. None for a goalkeeper: there is nobody else to compare one with
    internal static List<Choice> Of(int own, int can)
    {
        var l = new List<Choice>(); if (own <= 1) return l; can |= own;
        foreach (var (s, name, bits) in Groups)
        {
            bool mine = bits.Contains(own), fits = bits.Any(b => (b & can) != 0); bool left = (own & Left) != 0;
            int bit = mine ? own : fits ? bits.First(b => (b & can) != 0) : bits.FirstOrDefault(b => (b & Left) != 0 == left, bits[0]); l.Add(new(s, name, bit, fits));
        }
        return l.OrderBy(c => c.Mask == own ? 0 : c.Fits ? 1 : 2).ToList();
    }

    // ---- what is kept: a line for each choice, career, player and position with tabs between them -----------------------------------------------------------------

    internal static Dictionary<(string Career, string Who), int> Read(string text)
    {
        var d = new Dictionary<(string, string), int>();
        foreach (string line in (text ?? "").Split('\n')) { var p = line.TrimEnd('\r').Split('\t'); if (p.Length == 3 && p[0] != "" && p[1] != "" && int.TryParse(p[2], out int m) && m > 1 && m <= 16384 && (m & (m - 1)) == 0) d[(p[0], p[1])] = m; }
        return d;
    }
    internal static string Write(Dictionary<(string Career, string Who), int> d) => string.Concat(d.OrderBy(q => q.Key.Career, StringComparer.Ordinal).ThenBy(q => q.Key.Who, StringComparer.Ordinal).Select(q => $"{q.Key.Career}\t{q.Key.Who}\t{q.Value}\n"));
    internal static string Plain(string s) => new((s ?? "").Where(c => c >= ' ').ToArray());
}
