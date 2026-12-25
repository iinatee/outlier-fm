using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Outlier.Tests;

// Preferences > Outlier > Display (Display.cs)
[Collection("the scale")]
public class DisplayTests : IDisposable
{
    public DisplayTests() => Dispose();
    public void Dispose() { foreach (var s in Display.All) s.Choose(s.First); Array.Fill(Display.Looks, ""); }

    [Fact]
    public void A_word_not_understood_is_the_first()
    {
        foreach (var s in Display.All)
        {
            foreach (var (key, _) in s.Of) { Assert.True(s.Choose(" " + key.ToUpperInvariant())); Assert.True(s.Is(key)); }
            Assert.False(s.Choose("nonsense")); Assert.Equal(s.First, s.Now); Assert.False(s.Choose(null));
        }
        int v = Display.Version; Display.Rows.Choose("normal"); Assert.Equal(v, Display.Version); Display.Rows.Choose("tall"); Assert.NotEqual(v, Display.Version);
    }

    [Fact]
    public void Rows_get_lower_or_higher_and_big_ones_stay()
    {
        foreach (float fm in new[] { 26f, 32f, 40f, 48f })
        {
            Display.Rows.Choose("compact"); float low = Display.RowOf(fm); Display.Rows.Choose("tall"); float high = Display.RowOf(fm); Display.Rows.Choose("normal");
            Assert.True(low < fm && fm < high && low >= Display.LeastRow); Assert.Equal(fm, Display.RowOf(fm));
        }
        Display.Rows.Choose("tall"); foreach (float fm in new[] { 0f, -1f, 6f, 88f, 300f }) Assert.Equal(fm, Display.RowOf(fm)); Assert.True(float.IsNaN(Display.RowOf(float.NaN)));
    }

    // Squad: rows of 28 by themselves
    [Theory, InlineData(28, 24, 35), InlineData(36, 30, 45), InlineData(40, 36, 45), InlineData(52, 44, 60), InlineData(24, 0, 30), InlineData(20, 0, 30), InlineData(6, 0, 0), InlineData(90, 0, 0)]
    public void Rows_without_a_height_of_FMs_get_the_nearest_step(float fm, int low, int high)
    {
        try
        {
            Display.Rows.Choose("compact"); Assert.Equal(low == 0 ? null : Display.LowRow + low, Display.RowClass(fm));
            Display.Rows.Choose("tall"); Assert.Equal(high == 0 ? null : Display.HighRow + high, Display.RowClass(fm));
            Display.Rows.Choose("normal"); Assert.Null(Display.RowClass(fm));
        }
        finally { Display.Rows.Choose("normal"); }
    }

    [Fact]
    public void Every_step_of_the_rows_is_in_the_sheet_and_most_rows_say_how_high()
    {
        string uss = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "skin", "outlier", "styles", "rework.uss"));
        foreach (int n in Display.LowSteps) Assert.Contains($".{Display.LowRow}{n} > .virtualised-list__item.virtualised-list__item {{ max-height: {n}px; }}", uss);
        foreach (int n in Display.HighSteps) Assert.Contains($".{Display.HighRow}{n} > .virtualised-list__item.virtualised-list__item {{ min-height: {n}px; }}", uss);
        Assert.Equal(28, Display.Usual(new[] { 28f, 12, 28, 40 })); Assert.Equal(0, Display.Usual(Array.Empty<float>()));
    }

    // Bar is gone (Nathan 25 Dec 2026: "I'm not convinced it has any realistic use case"): who had it chosen has the number again
    [Fact]
    public void A_way_to_show_attributes_that_is_no_longer_there_is_the_number()
    {
        try { Display.Numbers.Choose("box"); Assert.False(Display.Numbers.Choose("bar")); Assert.True(Display.Numbers.Is("number")); }
        finally { Display.Numbers.Choose("number"); }
        Assert.Equal(new[] { "number", "box" }, Display.Numbers.Of.Select(o => o.Item1));
    }

    [Fact]
    public void A_saved_look_comes_back_and_names_itself()
    {
        string line = Display.Line(f => f switch { "theme" => "pine", "attributes" => "cb, 20=8", "numbers" => "box", _ => "x;y" });
        var d = Display.Read(line);
        Assert.Equal(Display.Fields.OrderBy(f => f), d.Keys.OrderBy(k => k)); Assert.Equal("cb, 20=8", d["attributes"]); Assert.Equal("xy", d["bar"]);
        Assert.Equal(("Pine", "My own"), Display.Named(line)); Assert.Equal(("Dusk", "Medals"), Display.Named("theme=dusk; attributes=medals"));
        Assert.Equal(Scale.Swatches[7], Display.Rgb(line)[7]); Assert.Equal(0xD55B2Du, Display.Rgb(line)[0]);
        foreach (string bad in new[] { "", null, "nonsense", "theme=; =x;;", "attributes=cb, 20=x, =, 3" }) { Display.Read(bad); Display.Named(bad); Assert.Equal(8, Display.Rgb(bad).Length); }
        Assert.DoesNotContain("limits", Display.Fields);       // the attributes' limits are the player's own whatever the look
    }

    // Each is a switch Settings has, and stands there once
    [Fact]
    public void Every_screen_in_the_list_is_a_switch_of_outlier_cfg()
    {
        string cs = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here())!, "..", "Outlier", "Settings.cs"));
        var known = Regex.Matches(cs, @"^        new\(""(\w+)""", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet();
        var all = Display.Screens.SelectMany(g => g.Of).ToList();
        Assert.All(all, s => Assert.Contains(s.Key, known)); Assert.Equal(all.Count, all.Select(s => s.Key).Distinct().Count()); Assert.Equal(all.Count, all.Select(s => s.Name).Distinct().Count());
    }
    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string f = "") => f;
}
