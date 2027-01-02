using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// A player's own Player Analytics (owner 27 Dec 2026, on 0.41.0: "make these graphs interactable like they are in the data hub")
public class ManRuleTests
{
    [Fact]
    public void Whose_graph_a_message_has()
    {
        var men = new[] { ("Omar Marmoush", "Tottenham Hotspur"), ("Danilo", "Nottingham Forest"), ("Danilo", "Burnley"), ("Ana - Maria", "X") };
        Assert.Equal(0, ManRule.Named("Tottenham - Omar Marmoush", men)); Assert.Equal(2, ManRule.Named("Burnley - Danilo", men)); Assert.Equal(-1, ManRule.Named("Danilo", men)); Assert.Equal(-1, ManRule.Named("Chelsea - Danilo", men)); Assert.Equal(-1, ManRule.Named("Man City", men)); Assert.Equal(-1, ManRule.Named(null, men));
    }

    // 0.43.0, 14:25:18: a defensive midfielder opened on the midfielders' graphs, wasn't in them, and everyone of the club was marked
    [Fact]
    public void A_player_who_is_not_in_a_graph_is_waited_for_and_then_nobody_is_marked()
    {
        Assert.Equal(ManRule.Dot.One, ManRule.Mark(3, false, true, 0f));
        Assert.Equal(ManRule.Dot.Wait, ManRule.Mark(-1, false, false, 0.5f)); Assert.Equal(ManRule.Dot.Nobody, ManRule.Mark(-1, false, false, 1.1f));
        Assert.Equal(ManRule.Dot.Wait, ManRule.Mark(-1, true, true, 1.1f)); Assert.Equal(ManRule.Dot.Nobody, ManRule.Mark(-1, true, true, 1.7f));
        Assert.Equal(ManRule.Dot.Nobody, ManRule.Mark(-1, true, false, 0f));
    }

    [Fact]
    public void The_player_is_found_by_name_and_never_guessed()
    {
        var dots = new[] { ("Ann Lee", "Roda"), (null, null), ("Bo Ek", "Ajax"), ("Bo Ek", "PSV"), ("Cy", "") };
        Assert.Equal(0, ManRule.Find(dots, "ann lee", null));
        Assert.Equal(3, ManRule.Find(dots, "Bo Ek", "PSV"));
        Assert.Equal(-1, ManRule.Find(dots, "Bo Ek", null));
        Assert.Equal(-1, ManRule.Find(dots, "Dee", "Roda"));
        Assert.Equal(-1, ManRule.Find(dots, null, "Roda"));
        Assert.Equal(-1, ManRule.Find(dots, "", ""));
    }

    [Fact]
    public void The_pizzas_sentence_says_what_the_slices_show()
    {
        Assert.Equal("Better than the median in 2 of 3 measures. In the top 10% for passes. In the bottom 10% for xG.",
            ManRule.Summary(new[] { ("Passes", 97, true), ("xG", 4, false), ("Tackles", 60, true) }));
        Assert.Equal("Better than the median in 0 of 1 measures.", ManRule.Summary(new[] { ("Passes", 60, false) }));
        Assert.EndsWith("for a, b, c and 2 more.", ManRule.Summary(new[] { "A", "B", "C", "D", "E" }.Select(n => (n, 95, true)).ToList()));
        Assert.Equal("", ManRule.Summary(Array.Empty<(string, int, bool)>()));
    }

    private static Insight.Pt[] Players(int n, int own) => Enumerable.Range(0, n).Select(i => new Insight.Pt { X = 1 + i % 17 * .3f, Y = 2 + i % 23 * .2f, Own = i == own, Name = "Player Name" + i, Played = 12 }).ToArray();

    [Fact]
    public void Every_graph_is_about_the_one_player_among_all_the_others()
    {
        var p = Insight.Choose("Defending - Midfielders", "Clearances/90 Minutes", "Blocks/90 Minutes", false, Players(83, 5), true);
        Assert.Equal(Insight.Kind.Strips, p.Kind);
        Assert.Equal(83, p.Dots.Count);
        Assert.Contains("Name5", p.Head);
        Assert.Contains("of 83", p.Chip);
        var scene = InsightScene.Build(p, 328, 163);
        Assert.Equal(2, scene.Hits.Count(h => h.Own));
        Assert.All(scene.Hits, h => { Assert.InRange(h.X, 0, 328); Assert.InRange(h.Y, 0, 163); Assert.StartsWith("Player Name", h.Title); });
        // the same figures on the Data Hub keep their form
        Assert.Equal(Insight.Kind.Pairs, Insight.Choose("Defending - Midfielders", "Clearances/90 Minutes", "Blocks/90 Minutes", false, Players(83, 5)).Kind);
        var pts = Players(83, 5); foreach (var q in pts) q.Y = 60 + q.Y;
        var f = Insight.Choose("Tackling - Midfielders", "Tackles Attempted/90 Minutes", "Tackles Won Ratio (%)", false, pts, true);
        Assert.Equal(Insight.Kind.Funnel, f.Kind);
        Assert.StartsWith("Name5", f.Take);
        if (Environment.GetEnvironmentVariable("SHOW") is { } dir) { Draw(Path.Combine(dir, "strips.svg"), scene); Draw(Path.Combine(dir, "funnel.svg"), InsightScene.Build(f, 328, 163)); var many = Players(83, 5); foreach (int i in new[] { 9, 30, 44, 61 }) many[i].Own = true; foreach (var q in many) q.X *= q.X; Draw(Path.Combine(dir, "pairs.svg"), InsightScene.Build(Insight.Choose("Defending - Midfielders", "Clearances/90 Minutes", "Blocks/90 Minutes", false, many), 328, 163)); }
    }

    // SHOW=folder: the scene as a picture, to look at
    private static void Draw(string to, InsightScene.Scene s)
    {
        var o = new System.Text.StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' width='328' height='163' style='background:#1b222c'>");
        string C(uint c) => "#" + (c & 0xFFFFFF).ToString("x6");
        foreach (var q in s.Shapes)
            o.Append(FormattableString.Invariant(q.Op switch
            {
                InsightScene.Op.Circle => (FormattableString)$"<circle cx='{q.X}' cy='{q.Y}' r='{q.W}' fill='{C(q.Rgb)}' opacity='{q.A}'/>",
                InsightScene.Op.Ring => $"<circle cx='{q.X}' cy='{q.Y}' r='{q.W}' fill='none' stroke='{C(q.Rgb)}' stroke-width='{q.Width}'/>",
                InsightScene.Op.Rect => $"<rect x='{q.X}' y='{q.Y}' width='{q.W}' height='{q.H}' fill='{C(q.Rgb)}' opacity='{q.A}'/>",
                _ when q.Pts == null => $"<line x1='{q.X}' y1='{q.Y}' x2='{q.W}' y2='{q.H}' stroke='{C(q.Rgb)}' opacity='{q.A}' stroke-width='{q.Width}'/>",
                _ => $"<polyline points='{string.Join(" ", q.Pts.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)))}' fill='{(q.Op == InsightScene.Op.Area ? C(q.Rgb) : "none")}' stroke='{C(q.Rgb)}' opacity='{q.A}'/>",
            }));
        foreach (var t in s.Texts) o.Append(FormattableString.Invariant($"<text x='{t.X}' y='{t.Y + t.Size}' font-size='{t.Size}' font-family='sans-serif' fill='{C(t.Rgb)}' text-anchor='{(t.Align < 0 ? "start" : t.Align > 0 ? "end" : "middle")}'>{System.Security.SecurityElement.Escape(t.S)}</text>"));
        File.WriteAllText(to, o.Append("</svg>").ToString());
    }
}
