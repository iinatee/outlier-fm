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

    // Owner 1 Jan 2027, of 0.56.0: "The name still moves slightly upwards when graphs are opened." FM rounds each box's place in its parent to a dot of the screen; the graph's layers made it round another way
    [Theory, InlineData(1f, 1.5238f, -25.3f), InlineData(0.976f, 1.5238f, -24.7f), InlineData(0.93f, 1.1429f, 61.4f), InlineData(1.06f, 1.0635f, 0.2f), InlineData(0.85f, 2.2857f, 58.9f)]
    public void Badge_and_name_stand_on_the_same_dot_of_the_screen(float k, float dots, float from)
    {
        foreach (bool home in new[] { true, false }) foreach (string on in new[] { "shape", "net", "shots", "heat" })
        {
            var f = MatchStages.Late(); var (x, y, w, h) = MatchGrid.ManAt(2258, 786, home); string club = f.Now.Of(home).Team.Name; float D(float v) => PageScale.Dot(v, dots);
            var small = MatchGrid.Part(f, home ? "hteam" : "ateam", 2258, 786).Zoom(k); var large = MatchWide.Parts(MatchWide.Build(f, home, on, w, h), x, y).Zoom(k);
            // the graph's own box while it opens: at any place, always on a dot (MatchNow.Grown)
            string was = Dots(small, D(from), from); foreach (float at in new[] { from + y * k, from + 311.37f, from + 97.9f }) { float box = D(at); Assert.Equal(was, Dots(large, box + D(from - box), from)); }
            string Dots(Bx t, float top, float whole)
            {
                // Y: rounded within each parent; Real: where it would lie without rounding, which its height is rounded by
                var all = new List<(Bx B, float X, float Y, float Real)>(); void Go(Bx b, float px, float py, float real) { px += D(b.X); py += D(b.Y); real += b.Y; all.Add((b, px, py, real)); foreach (var q in b.Kids ?? new()) { float edge = b.Edge != null ? 1 : 0; q.X += edge; q.Y += edge; Go(q, px, py, real); q.X -= edge; q.Y -= edge; } } Go(t, 0, top, whole);
                var badge = all.First(q => q.B.Badge != null && q.B.Faint is 0 or 1); var name = all.First(q => q.B.Text != null && club.Contains(q.B.Text)); return $"{badge.X:0.00} {badge.Y:0.00} | {name.X:0.00} {name.Y:0.00} {name.B.Size:0.00} {D(name.Real + name.B.H) - D(name.Real):0.00}";
            }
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
