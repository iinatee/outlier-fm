using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;
using Given = Outlier.PageKeepRule.Given;
using Is = Outlier.PageKeepRule.Is;

namespace Outlier.Tests;

public class PageKeepRuleTests
{
    private static string Here([CallerFilePath] string at = "") => Path.GetDirectoryName(at)!;
    private static string Source(string file) => File.ReadAllText(Path.Combine(Here(), "..", "Outlier", file));

    // ---- which pages ----

    [Fact]
    public void Each_page_is_one_FM_has_and_its_row_opens_it()
    {
        var table = PageTable.Read(new StringReader(Source("data/pages.txt")));
        Assert.All(PageKeepRule.Pages, p => { Assert.True(table.ContainsKey(p.Uid), p.Name); Assert.Equal(p.Row, PagePictureRule.RowOf(p.Name)); Assert.Same(p, PageKeepRule.Of(p.Uid)); });
        Assert.Null(PageKeepRule.Of(989379584));       // Home: HomeTurn's
        Assert.Null(PageKeepRule.Of(0));
    }

    [Fact]
    public void No_two_in_one_layer() => Assert.Equal(PageKeepRule.Pages.Length, PageKeepRule.Pages.Select(p => p.Layer).Distinct().Count());

    // ---- what it is about ----

    private static readonly Given[] Tactics = { new("team", false, "24:527"), new("boolean", false, "b1"), new("tactic", true, "team.Tactic"), new("speakto", true, "game.SpeakTo") };

    [Fact]
    public void The_same_page_has_the_same_words_whatever_order_FM_gives_them_in()
    {
        string said = PageKeepRule.Asked(195478016, Tactics);
        Assert.Equal("195478016 boolean=b1 speakto~game.SpeakTo tactic~team.Tactic team=24:527", said);
        Assert.Equal(said, PageKeepRule.Asked(195478016, Tactics.Reverse().Select(g => g with { Name = g.Name.ToUpperInvariant() }).ToArray()));
    }

    [Fact]
    public void Another_club_another_way_or_one_thing_more_is_another_page()
    {
        var all = new[]
        {
            PageKeepRule.Asked(195478016, Tactics), PageKeepRule.Asked(1381513472, Tactics), PageKeepRule.Asked(195478016, Tactics.Skip(1).ToArray()),
            PageKeepRule.Asked(195478016, Tactics.Select(g => g.Name == "team" ? g with { What = "24:528" } : g).ToArray()),
            PageKeepRule.Asked(195478016, Tactics.Select(g => g.Name == "tactic" ? g with { What = "team.Other" } : g).ToArray()),
            PageKeepRule.Asked(195478016, Tactics.Select(g => g.Name == "tactic" ? g with { Other = false } : g).ToArray()),
        };
        Assert.Equal(all.Length, all.Distinct().Count());
        Assert.DoesNotContain(null, all);
    }

    [Fact]
    public void What_cannot_be_told_is_not_kept()
    {
        Assert.Null(PageKeepRule.Asked(195478016, new Given[] { new("team", false, "24:527"), new("tactic", false, null) }));
        Assert.Null(PageKeepRule.Asked(195478016, new Given[] { new("", false, "24:527") }));
        Assert.Null(PageKeepRule.Asked(0, Tactics));
        Assert.Null(PageKeepRule.Asked(195478016, null));
        Assert.Equal("1381513472", PageKeepRule.Asked(1381513472, Array.Empty<Given>()));       // given nothing at all: that can be told
    }

    [Fact]
    public void The_page_is_still_about_its_club()
    {
        string Now(string n) => n == "team" ? "24:527" : n == "boolean" ? "b0" : "";
        Assert.True(PageKeepRule.Still(Tactics, Now));                                      // a view that was switched is no other page
        Assert.False(PageKeepRule.Still(Tactics, n => n == "team" ? "24:528" : ""));        // the arrows beside the name
        Assert.False(PageKeepRule.Still(Tactics, n => n == "team" ? null : ""));            // it can't be told
        Assert.True(PageKeepRule.Still(Tactics, _ => ""));                                  // the page keeps it under no such name
    }

    // ---- what the game is told ----

    [Fact]
    public void Whatever_is_not_known_to_change_nothing_changes_something()
    {
        foreach (uint id in new uint[] { 0, 1, 0x33586F70, 0x547776B8, uint.MaxValue }) Assert.True(PageKeepRule.Changes(id), $"{id:X8}");
        foreach (uint id in new uint[] { 0x6B3E1644, 0x4B, 0x8A, 0x62644C73 }) Assert.False(PageKeepRule.Changes(id), $"{id:X8}");
    }

    [Fact]
    public void Everything_that_ends_it_by_itself_does()
    {
        var calm = new PageKeepRule.State(false, false, true, false, false, true);
        Assert.Null(PageKeepRule.Ends(calm));
        var ends = new[] { calm with { Quits = true }, calm with { Match = true }, calm with { Career = false }, calm with { Goes = true }, calm with { Loads = true }, calm with { Room = false } }.Select(s => PageKeepRule.Ends(s)).ToArray();
        Assert.DoesNotContain(null, ends);
        Assert.Equal(ends.Length, ends.Distinct().Count());
    }

    // ---- may it stay, may it come back ----

    [Fact]
    public void A_page_stays_only_if_everything_is_right()
    {
        var good = new PageKeepRule.Left(true, true, true, false, true, true);
        Assert.Null(PageKeepRule.Not(good));
        var not = new[] { good with { Whole = false }, good with { Same = false }, good with { Another = false }, good with { Twice = true }, good with { Seen = false }, good with { Layer = false } }.Select(l => PageKeepRule.Not(l)).ToArray();
        Assert.DoesNotContain(null, not);
        Assert.Equal(not.Length, not.Distinct().Count());
    }

    [Fact]
    public void And_comes_back_only_if_everything_is_right()
    {
        var good = new PageKeepRule.Asks(true, true, true, false, false, false);
        Assert.Null(PageKeepRule.Not(good));
        var not = new[] { good with { Straight = false }, good with { Plain = false }, good with { Same = false }, good with { Open = true }, good with { Over = true }, good with { Holds = true } }.Select(a => PageKeepRule.Not(a)).ToArray();
        Assert.DoesNotContain(null, not);
        Assert.Equal(not.Length, not.Distinct().Count());
    }

    // ---- is it there ----

    [Fact]
    public void It_is_looked_at_until_it_is_right_and_not_for_ever()
    {
        Assert.Equal(Is.Waits, PageKeepRule.Look(0f, true));             // the frame it comes in says nothing yet
        Assert.Equal(Is.Right, PageKeepRule.Look(PageKeepRule.Sure, true));
        Assert.Equal(Is.Waits, PageKeepRule.Look(PageKeepRule.Longest - 0.01f, false));
        Assert.Equal(Is.Wrong, PageKeepRule.Look(PageKeepRule.Longest, false));
        Assert.Equal(Is.Right, PageKeepRule.Look(PageKeepRule.Longest, true));      // after a stop of FM's of two seconds
    }
}
