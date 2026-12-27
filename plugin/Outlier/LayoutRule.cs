using System;

namespace Outlier;

// The choices of Preferences > Outlier > Layouts (Layouts.cs, PrefPlan.cs) and how outlier.cfg names them. No Unity types here (tests: Outlier.Tests/LayoutRuleTests.cs).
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

    internal static readonly Choice Home = new("Home", "Home", "What Portal > Overview looks like: matchday (your next match across the top), frontpage (the news as a front page), squad (the expected team and who can't play), numbers (the team's and the players' figures), boardroom (money, transfers and contracts) or calendar (five weeks).",
        new[] { "matchday", "frontpage", "squad", "numbers", "boardroom", "calendar" }, new[] { "Matchday", "Front page", "Squad", "Numbers", "Boardroom", "Calendar" },
        new[] { "Your next match across the top", "Main news story first", "Team and unavailable players", "Figures, chances, scores", "Finances, transfers, contracts", "Five-week calendar" });

    // In the order of Look_ (ContinuePlan). "tiles", FM's eight, was one until 0.19: whoever had it gets the first.
    internal static readonly Choice Continue = new("Continue", "Continue pop-up", "What is shown while the game continues: full (the days ahead, next match, news and table), strip (a low strip, the page stays in view), side (a panel down the right), bar (a slim line at the bottom), match (your next match against you), week (the seven days ahead), news (the news as a front page) or league (the table and the results).",
        new[] { "full", "strip", "side", "bar", "match", "week", "news", "league" },
        new[] { "Full", "Low strip", "Side panel", "Slim bar", "Next match", "Week planner", "Front page", "League" },
        new[] { "Days ahead, match, news, table", "Page stays visible", "Right side, page stays visible", "One line, page stays visible", "Your next opponent compared", "Next seven days", "Main news story first", "The whole table and the results" });

    // The small picture of a choice, in a frame of 100 by 44: x, y, width, height, and how strong (0 quiet, 1 a part, 2 what stands out)
    internal static (float X, float Y, float W, float H, int How)[] Sketch(Choice c, int i) => (c == Home, i) switch
    {
        (true, 0) => new (float, float, float, float, int)[] { (3, 3, 94, 14, 2), (3, 20, 22, 21, 1), (28, 20, 20, 21, 1), (51, 20, 21, 21, 1), (75, 20, 22, 9, 1), (75, 31, 22, 10, 1) },
        (true, 1) => new (float, float, float, float, int)[] { (3, 3, 22, 38, 1), (28, 3, 46, 17, 2), (28, 22, 46, 9, 1), (28, 33, 27, 8, 1), (57, 33, 17, 8, 1), (77, 3, 20, 12, 1), (77, 17, 20, 24, 1) },
        (true, 2) => new (float, float, float, float, int)[] { (3, 3, 22, 38, 1), (28, 3, 46, 25, 2), (28, 31, 46, 10, 1), (77, 3, 20, 12, 1), (77, 17, 20, 11, 1), (77, 30, 20, 11, 1) },
        (true, 3) => new (float, float, float, float, int)[] { (3, 3, 22, 38, 1), (28, 3, 22, 18, 2), (52, 3, 22, 18, 2), (28, 23, 46, 18, 1), (77, 3, 20, 12, 1), (77, 17, 20, 24, 1) },
        (true, 4) => new (float, float, float, float, int)[] { (3, 3, 22, 38, 1), (28, 3, 46, 7, 2), (28, 12, 22, 16, 1), (52, 12, 22, 16, 1), (28, 30, 46, 11, 1), (77, 3, 20, 12, 1), (77, 17, 20, 24, 1) },
        (true, _) => new (float, float, float, float, int)[] { (3, 3, 22, 38, 1), (28, 3, 46, 38, 2), (77, 3, 20, 12, 1), (77, 17, 20, 12, 1), (77, 31, 20, 10, 1) },
        (false, 0) => new (float, float, float, float, int)[] { (8, 4, 84, 5, 2), (8, 10, 84, 9, 1), (8, 20, 26, 20, 1), (35, 20, 30, 20, 1), (66, 20, 26, 20, 1) },
        (false, 1) => new (float, float, float, float, int)[] { (3, 3, 94, 20, 0), (8, 25, 84, 4, 2), (8, 30, 84, 11, 1) },
        (false, 2) => new (float, float, float, float, int)[] { (3, 3, 66, 38, 0), (72, 3, 25, 6, 2), (72, 10, 25, 10, 1), (72, 21, 25, 9, 1), (72, 31, 25, 10, 1) },
        (false, 3) => new (float, float, float, float, int)[] { (3, 3, 94, 31, 0), (3, 36, 94, 5, 2) },
        (false, 4) => new (float, float, float, float, int)[] { (12, 4, 76, 5, 1), (12, 11, 24, 20, 2), (38, 11, 24, 20, 1), (64, 11, 24, 20, 2), (12, 33, 76, 7, 1) },
        (false, 5) => new (float, float, float, float, int)[] { (5, 5, 90, 5, 2), (5, 12, 12, 26, 1), (18, 12, 12, 26, 1), (31, 12, 12, 26, 1), (44, 12, 12, 26, 1), (57, 12, 12, 26, 2), (70, 12, 12, 26, 1), (83, 12, 12, 26, 1) },
        (false, 6) => new (float, float, float, float, int)[] { (10, 4, 80, 5, 1), (10, 11, 46, 29, 2), (58, 11, 32, 9, 1), (58, 21, 32, 9, 1), (58, 31, 32, 9, 1) },
        (false, 7) => new (float, float, float, float, int)[] { (10, 4, 80, 5, 1), (10, 11, 38, 29, 2), (50, 11, 40, 14, 1), (50, 26, 40, 14, 1) },
        _ => Tiles,
    };
    private static readonly (float, float, float, float, int)[] Tiles = { (3, 3, 22, 38, 1), (28, 3, 22, 18, 1), (28, 23, 22, 18, 1), (53, 3, 20, 38, 1), (76, 3, 21, 18, 1), (76, 23, 21, 18, 1) };
}
