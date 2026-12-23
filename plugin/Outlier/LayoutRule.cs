using System;

namespace Outlier;

// The choices of the Layout panel (Layouts.cs) and how outlier.cfg names them. No Unity types here (tests: Outlier.Tests/LayoutRuleTests.cs).
internal static class LayoutRule
{
    internal sealed class Choice
    {
        public readonly string Key, Title, About;
        public readonly string[] Words, Names, Hints;       // as the file says it, as the panel says it, and a line on it
        public Choice(string key, string title, string about, string[] words, string[] names, string[] hints) { Key = key; Title = title; About = about; Words = words; Names = names; Hints = hints; }

        // The first one for a word nobody knows
        public int Read(string s)
        {
            int i = Array.FindIndex(Words, w => string.Equals(w, s?.Trim(), StringComparison.OrdinalIgnoreCase));
            return i < 0 ? 0 : i;
        }
    }

    internal static readonly Choice Home = new("Home", "Home", "What Portal > Overview looks like: matchday (your next match across the top), frontpage (the news as a front page) or fm (FM's own tiles).",
        new[] { "matchday", "frontpage", "fm" }, new[] { "Matchday", "Front page", "FM's own" },
        new[] { "Your next match across the top", "The big story first", "FM's tiles, as they come" });

    internal static readonly Choice Continue = new("Continue", "Continue pop-up", "What is shown while the game continues: full (the days ahead, next match, news and table), strip (a low strip, the page stays in view) or tiles (eight of FM's tiles).",
        new[] { "full", "strip", "tiles" }, new[] { "Full", "Low strip", "Tiles" },
        new[] { "The days ahead, match, news and table", "The page behind stays in view", "The eight tiles, as before" });

    // The small picture of a choice, in a frame of 100 by 44: x, y, width, height, and how strong (0 quiet, 1 a part, 2 what stands out)
    internal static (float X, float Y, float W, float H, int How)[] Sketch(Choice c, int i) => (c == Home, i) switch
    {
        (true, 0) => new (float, float, float, float, int)[] { (3, 3, 94, 14, 2), (3, 20, 22, 21, 1), (28, 20, 20, 21, 1), (51, 20, 21, 21, 1), (75, 20, 22, 9, 1), (75, 31, 22, 10, 1) },
        (true, 1) => new (float, float, float, float, int)[] { (3, 3, 22, 38, 1), (28, 3, 46, 17, 2), (28, 22, 46, 9, 1), (28, 33, 27, 8, 1), (57, 33, 17, 8, 1), (77, 3, 20, 12, 1), (77, 17, 20, 24, 1) },
        (true, _) => Tiles,
        (false, 0) => new (float, float, float, float, int)[] { (8, 4, 84, 5, 2), (8, 10, 84, 9, 1), (8, 20, 26, 20, 1), (35, 20, 30, 20, 1), (66, 20, 26, 20, 1) },
        (false, 1) => new (float, float, float, float, int)[] { (3, 3, 94, 20, 0), (8, 25, 84, 4, 2), (8, 30, 84, 11, 1) },
        _ => Tiles,
    };
    private static readonly (float, float, float, float, int)[] Tiles = { (3, 3, 22, 38, 1), (28, 3, 22, 18, 1), (28, 23, 22, 18, 1), (53, 3, 20, 38, 1), (76, 3, 21, 18, 1), (76, 23, 21, 18, 1) };
}
