using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Which choices of a team instruction make the tactic more or less intense, on Team Instructions (IntensityMarks.cs). What counts, and how much, is SetRule.Load:
// the match pages mark the same choices.
internal static class IntensityRule
{
    // the names tactics.py gives the four instructions (LOADS), the instruction, and its side of the game
    internal static readonly (string Part, string Name, bool Ball)[] All = {
        ("OlrTempo", "Tempo", true), ("OlrTriggerPress", "Trigger Press", false), ("OlrDefensiveTransition", "Defensive Transition", false), ("OlrTackling", "Tackling", false) };

    // Its choices in words. Steps are boxes without any: they stand from low to high, as SetRule has them
    internal static string[] Words(string name, string[] read)
    {
        if (read.Any(w => w != "")) return read;
        var steps = SetRule.All.First(a => a.Name == name).Steps; return steps != null && steps.Length == read.Length ? steps : read;
    }

    internal static int[] Loads(string name, string[] read) => Words(name, read).Select(w => SetRule.Load(name, w)).ToArray();

    // How many of a side's raise it and how many lower it; null: not all of them can be read (no choices yet, or in a language we don't know), so nothing is said
    internal static (int Up, int Down)? Count(IReadOnlyCollection<(int[] Loads, int At)> side)
    {
        if (side.Count == 0 || side.Any(l => l.At < 0 || l.At >= l.Loads.Length || l.Loads.All(n => n == 0))) return null;
        return (side.Count(l => l.Loads[l.At] > 0), side.Count(l => l.Loads[l.At] < 0));
    }

    internal const uint Raises = 0xF08A6C, Lowers = 0x6FD08C, RaisesSet = 0xFFCAB6, LowersSet = 0xC2F2CF;      // Set: on the colour of its side (teal, brown), where the first two are hard to read
    internal static uint Ink(int load, bool set) => load > 0 ? set ? RaisesSet : Raises : set ? LowersSet : Lowers;

    // One point for a little, two for much. The triangles from the top of a place 10 wide
    internal static float High(int load) => load is 2 or -2 ? 13 : 7;
    internal static IEnumerable<float[]> Points(int load)
    {
        for (int i = 0; i < System.Math.Abs(load); i++) { float o = i * 6; yield return load > 0 ? new[] { 0.5f, o + 6, 5, o + 0.5f, 9.5f, o + 6 } : new[] { 0.5f, o + 1, 9.5f, o + 1, 5, o + 6.5f }; }
    }
}
