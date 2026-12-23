using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// What is selected on Team and Player Analytics, and what there is to select (0.19)
public class HubPicksTests
{
    private static string[] _kept;
    public HubPicksTests() { HubPicks.Keep = l => _kept = l; HubPicks.Load(Array.Empty<string>()); _kept = null; }

    private static List<string> All(string tab) => HubPicks.Groups(tab).SelectMany(g => g.Items).ToList();

    [Fact]
    public void The_list_is_there_before_FM_has_said_anything()
    {
        Assert.Equal(28, All("team").Count);
        Assert.Equal(25, All("player").Count);
        foreach (string tab in new[] { "team", "player" })
            Assert.Equal(new[] { "General", "Goal Keeping", "Defensive", "Possession", "Creating", "Scoring" }, HubPicks.Groups(tab).Select(g => g.Name));
        Assert.StartsWith("Set Piece", HubPicks.Groups("team").Single(g => g.Name == "Defensive").Items.Last());
    }

    [Fact]
    public void The_first_list_of_FMs_is_where_it_starts_and_later_ones_change_nothing()
    {
        HubPicks.Listed("player", new[] { "Aerial - Defenders", "Possession - Defenders" });
        Assert.Equal(2, HubPicks.Count("player"));
        HubPicks.Listed("player", All("player"));
        Assert.Equal(2, HubPicks.Count("player"));
        Assert.False(HubPicks.Started("team"));
    }

    [Fact]
    public void None_stays_none_whatever_FM_puts_back()
    {
        HubPicks.Listed("team", All("team"));
        Assert.True(HubPicks.All("team", false));
        Assert.Equal(0, HubPicks.Count("team"));
        HubPicks.Listed("team", All("team"));                       // FM's own set comes back
        Assert.Equal(0, HubPicks.Count("team"));
        HubPicks.Load(_kept);                                       // and after FM was started again
        Assert.True(HubPicks.Started("team"));
        Assert.Equal(0, HubPicks.Count("team"));
        Assert.True(HubPicks.Set("team", new[] { "Pressing intensity" }, true));
        Assert.Equal(new[] { "Pressing intensity" }, All("team").Where(n => HubPicks.Has("team", n)));
        Assert.False(HubPicks.Set("team", new[] { "Pressing Intensity" }, true));   // FM writes it both ways
    }

    [Fact]
    public void Every_change_has_a_new_version_and_is_kept()
    {
        int v = HubPicks.Version;
        HubPicks.Set("team", new[] { "Passing" }, false);
        Assert.NotEqual(v, HubPicks.Version);
        Assert.Equal(27, HubPicks.Count("team"));
        var kept = _kept;
        HubPicks.Load(Array.Empty<string>());
        HubPicks.Load(kept);
        Assert.False(HubPicks.Has("team", "Passing"));
        Assert.Equal(27, HubPicks.Count("team"));
    }

    [Fact]
    public void FMs_own_names_replace_those_that_came_with_Outlier()
    {
        Assert.False(HubPicks.Checked("team"));
        var fms = new List<HubPicks.Group> { new() { Name = "Verdedigend", Items = { "Druk zetten" } }, new() { Name = "Algemeen", Items = { "Prestaties" } } };
        Assert.True(HubPicks.Learn("team", fms));
        Assert.False(HubPicks.Learn("team", fms));
        Assert.True(HubPicks.Checked("team"));
        Assert.True(HubPicks.Known("team", "druk zetten"));
        Assert.Equal("Algemeen", HubPicks.GroupOf("team", "Prestaties"));
        HubPicks.Load(_kept);
        Assert.True(HubPicks.Checked("team"));
        Assert.Equal(2, All("team").Count);
    }

    [Fact]
    public void One_graph_pinned_or_let_go_in_FM_is_heard_more_is_FMs_own_doing()
    {
        string[] was = { "Passing", "Aerial", "Tackling" };
        Assert.Equal(new[] { "Aerial" }, HubPicks.Changed(was, new[] { "Passing", "Tackling" }, _ => false).Gone);
        Assert.Equal(new[] { "Shooting" }, HubPicks.Changed(was, was.Append("Shooting").ToArray(), _ => false).Come);
        Assert.Empty(HubPicks.Changed(was, was.Append("Shooting").ToArray(), n => n == "Shooting").Come);      // Outlier asked for it
        var (gone, come) = HubPicks.Changed(was, new[] { "Shooting" }, _ => false);
        Assert.Empty(gone); Assert.Empty(come);
    }
}
