using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Which figures of a player are shown, by where he plays, and what is said of his match (MatchStageCard.cs draws it)
internal static class MatchNowCard
{
    internal readonly record struct Line(string Name, int At, int Of, char How, bool Less);
    private static readonly Line[] Back = {
        new("Passes", NowRule.Pass, NowRule.PassOf, 'n', false), new("Progressive passes", NowRule.Forward, -1, 'n', false), new("Key passes", NowRule.Key, -1, 'n', false), new("Expected goals", NowRule.Xg, -1, 'g', false),
        new("Possession lost", NowRule.Lost, -1, 'n', true), new("Tackles won", NowRule.Tackle, NowRule.TackleOf, 'n', false), new("Interceptions", NowRule.Cut, -1, 'n', false), new("Headers won", NowRule.Air, NowRule.AirOf, 'n', false),
        new("Clearances", NowRule.Clear, -1, 'n', false), new("Pressures", NowRule.Press, -1, 'n', false), new("Fouls", NowRule.Foul, -1, 'n', true), new("Distance", NowRule.Km, -1, 'k', false) };
    private static readonly Line[] Front = {
        Back[0], Back[1], Back[2], Back[3], new("Shots on target", NowRule.OnGoal, NowRule.Shot, 'n', false), new("Dribbles", NowRule.Past, -1, 'n', false), Back[4], Back[5], Back[7], Back[9], Back[10], Back[11] };
    private static readonly Line[] Keeper = { new("Saves", NowRule.Saves, NowRule.Faced, 'n', false), Back[0], Back[1], Back[4], Back[6], Back[7], Back[8], Back[11] };
    internal static Line[] Lines(NowMan m) => Spots.Line(m.Pos).Row switch { 0 => Keeper, >= 5 => Front, _ => Back };

    // since when he plays
    internal static string Time(NowFacts f, NowMan m)
    {
        bool on = f.Of(m.Home).Men.Contains(m);                               // still there: whatever FM keeps as the minute he went off isn't one
        if (m.On > 0) return !on && m.Off > m.On ? $"on for {m.Off - m.On} minutes" : $"on since the {NowRule.Nth(m.On)} minute";
        if (m.Off > 0 && !on) return $"off in the {NowRule.Nth(m.Off)} minute";
        return f.Minute > 1 ? $"all {f.Minute} minutes" : "from the start";
    }

    // Where a map of his has its weight, in words; along and across 0 to 1, attack to the right with his left at the top
    internal static string Where(double along, double across)
    {
        string side = across < 0.36 ? "left" : across > 0.64 ? "right" : "", part = along < 0.12 ? "goal" : along < 0.36 ? "defence" : along < 0.62 ? "midfield" : "attack";
        return part == "goal" ? "Mostly in goal." : side == "" ? $"Mostly in the middle of {part}." : $"Mostly on the {side} of {part}.";
    }
    internal static (double Along, double Across) Middle(float[] grid, int across, int along, bool turned)
    {
        double all = 0, x = 0, y = 0;
        for (int a = 0, i = 0; a < across; a++) for (int l = 0; l < along; l++, i++) { float v = grid[i]; if (!(v > 0)) continue; all += v; x += v * (l + 0.5); y += v * (a + 0.5); }
        if (all <= 0) return (0.5, 0.5);
        x /= all * along; y /= all * across;
        return turned ? (1 - x, 1 - y) : (x, y);
    }
}
