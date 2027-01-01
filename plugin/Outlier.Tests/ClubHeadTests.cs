using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Owner 1 Jan 2027, of 0.55.0: "Club name move when opening a graph."
public class ClubHeadTests
{
    [Theory, InlineData("shape"), InlineData("net"), InlineData("shots"), InlineData("heat")]
    public void Badge_and_name_stand_still_when_a_graph_opens(string on)
    {
        foreach (bool home in new[] { true, false })
        {
            var f = MatchStages.Late(); var (_, _, w, h) = MatchGrid.ManAt(2258, 786, home); string club = f.Now.Of(home).Team.Name;
            Assert.Equal(Head(MatchGrid.Part(f, home ? "hteam" : "ateam", 2258, 786), club, true), Head(MatchWide.Build(f, home, on, w, h), club, false));
        }
    }

    // badge, name and the bar behind them, from the panel's own corner
    private static string Head(Bx t, string club, bool part)
    {
        var all = new List<(Bx B, float X, float Y)>(); void Go(Bx b, float x, float y) { all.Add((b, x, y)); if (b.Kids != null) foreach (var k in b.Kids) Go(k, x + k.X, y + k.Y); } var top = t.Key is "hteam" or "ateam" || t.Kids.Count == 0 ? t : t.Kids[0]; Go(top, 0, 0);
        var badge = all.First(q => q.B.Badge != null && q.B.Faint == 0 || q.B.Badge != null && q.B.Faint == 1); var name = all.First(q => q.B.Text != null && (club.Contains(q.B.Text) || q.B.Text == club)); var bar = all.First(q => (q.B.Sig ?? "").StartsWith("across"));
        return $"{badge.X} {badge.Y} {badge.B.W} | {name.B.Text} {name.X} {name.Y} {name.B.Size} | {bar.X} {bar.Y} {bar.B.H}";
    }
}
