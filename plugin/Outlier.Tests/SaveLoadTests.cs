using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Outlier;
using Xunit;

namespace Outlier.Tests;

public class SaveLoadTests
{
    private const float Never = -1000f;

    [Fact]
    public void A_save_loaded_from_the_start_screen_clears()
    {
        var r = new SaveLoadRule();
        r.Picked(10); r.Opened(15, false, Never);
        Assert.True(r.Loading(15.5f));
        var c = r.Closed(16, false);
        Assert.True(c.Outside); Assert.NotNull(c.Why); Assert.Equal(15f, c.From);
        Assert.False(r.Loading(17));
    }

    // Log of 0.45.1: match off 40:39.483, a loading screen in the same moment, closed 40:42.103, a save picked 40:50.191
    [Fact]
    public void The_owners_load_eleven_seconds_after_a_match_clears()
    {
        var r = new SaveLoadRule();
        r.Match(); r.Opened(39.483f, false, 39.483f);
        var m = r.Closed(42.103f, false);
        Assert.True(m.Outside); Assert.Null(m.Why);
        r.Picked(50.191f); r.Opened(56f, false, 39.483f);
        Assert.NotNull(r.Closed(57f, false).Why);
    }

    [Fact]
    public void A_load_soon_after_a_match_clears_without_the_load_screen_being_seen()
    {
        var r = new SaveLoadRule();
        r.Opened(100, false, 100); Assert.Null(r.Closed(101, false).Why);
        r.Opened(101.2f, false, 100); Assert.NotNull(r.Closed(103, false).Why);
    }

    [Fact]
    public void A_match_beginning_and_ending_clears_nothing()
    {
        var r = new SaveLoadRule();
        r.Opened(10, false, Never); r.Match();
        var b = r.Closed(15, true);
        Assert.False(b.Outside); Assert.Null(b.Why);
        r.Opened(200, true, Never);                       // told of before the match is over
        Assert.Null(r.Closed(202, false).Why);
        r.Opened(300.01f, false, 300); Assert.Null(r.Closed(303, false).Why);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_save_picked_in_a_match_clears(bool still)
    {
        var r = new SaveLoadRule();
        r.Match(); r.Picked(50);
        r.Opened(55, still, still ? Never : 55);          // the match goes in the same moment as the loading screen comes
        Assert.NotNull(r.Closed(58, still).Why);
    }

    [Fact]
    public void A_load_that_came_to_nothing_does_not_make_a_matchs_screen_a_saves()
    {
        var r = new SaveLoadRule();
        r.Picked(10); r.Opened(100, false, Never); r.Match();
        Assert.Null(r.Closed(104, true).Why);
    }

    [Fact]
    public void Without_a_loading_screen_it_clears_once_and_the_close_still_counts()
    {
        var r = new SaveLoadRule();
        r.Picked(10);
        Assert.Null(r.Waited(20)); Assert.NotNull(r.Waited(31)); Assert.Null(r.Waited(32));
        r.Opened(40, false, Never); Assert.Null(r.Waited(41)); Assert.NotNull(r.Closed(42, false).Why);
        r.Picked(50); Assert.NotNull(r.Waited(71)); Assert.Null(r.Waited(700)); Assert.False(r.Asked);
    }

    [Fact]
    public void Another_manager_or_team_clears_and_silence_does_not()
    {
        var r = new SaveLoadRule();
        Assert.Null(r.Who("manager", "1:5")); Assert.Null(r.Who("team", "3:553"));
        Assert.Null(r.Who("manager", "1:5")); Assert.Null(r.Who("team", ""));
        Assert.NotNull(r.Who("team", "3:602")); Assert.Null(r.Who("team", "3:602"));
        r.Opened(10, false, Never); r.Closed(12, false);
        Assert.Null(r.Who("team", "3:831"));              // the new save's: cleared already
    }

    // A part that forgets a save but is never told of one would show the last save's figures
    [Fact]
    public void Every_part_that_can_forget_a_save_is_told()
    {
        var all = Directory.GetFiles(Path.Combine(Here(), "..", "Outlier"), "*.cs").Select(File.ReadAllText).ToList();
        string text = string.Join("\n", all);
        var parts = all.SelectMany(t => Regex.Matches(t, @"\bclass (\w+)|static void NewSave\(").Aggregate((Last: "", Found: new System.Collections.Generic.List<string>()),
            (s, m) => { if (m.Groups[1].Success) return (m.Groups[1].Value, s.Found); s.Found.Add(s.Last); return s; }).Found).Distinct().ToList();
        Assert.True(parts.Count > 50, $"{parts.Count} parts");
        var untold = parts.Where(p => !Regex.IsMatch(text, $@"\b{p}\.NewSave\b") && !Nested(all, p)).ToList();
        Assert.Empty(untold);
    }

    // The class whose NewSave stands after a class inside of it: the file's own name is told
    private static bool Nested(System.Collections.Generic.List<string> all, string p)
    {
        // every file with a class of that name (several have a Page), so the answer doesn't depend on the order of the files
        return all.Where(t => Regex.IsMatch(t, $@"\bclass {p}\b") && t.Contains("static void NewSave(")).All(f =>
            Regex.Matches(f, @"^(?:internal|public)?\s*(?:static |sealed |partial |abstract )*class (\w+)", RegexOptions.Multiline).Any(m => all.Any(t => Regex.IsMatch(t, $@"\b{m.Groups[1].Value}\.NewSave\b"))));
    }

    private static string Here([CallerFilePath] string at = "") => Path.GetDirectoryName(at)!;
}
