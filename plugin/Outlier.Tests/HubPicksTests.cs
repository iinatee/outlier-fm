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

    // A player's own page (Nathan 26 Dec 2026: "a similar visual selection screen as in the data hub"): one selection for each kind of player
    [Fact]
    public void A_players_own_page_has_a_selection_for_each_kind_of_player()
    {
        string[] mid = { "General Performance", "Assisting - Midfielders", "Tackling - Midfielders" }, gk = { "General Performance", "Goalkeeping - Goalkeepers" };
        HubPicks.Listed("player", new[] { "Aerial - Defenders" });
        Assert.True(HubPicks.Kind(mid)); HubPicks.Listed(HubPicks.Man, mid);
        Assert.Equal(3, HubPicks.Count(HubPicks.Man));
        Assert.True(HubPicks.OnePlace(HubPicks.Groups(HubPicks.Man))); Assert.False(HubPicks.OnePlace(HubPicks.Groups("player")));
        Assert.DoesNotContain(All(HubPicks.Man), n => n.EndsWith("Defenders") || n.EndsWith("Goalkeepers"));
        Assert.True(HubPicks.Set(HubPicks.Man, new[] { "Tackling - Midfielders" }, false));
        Assert.True(HubPicks.Kind(gk)); Assert.False(HubPicks.Started(HubPicks.Man));
        HubPicks.Listed(HubPicks.Man, gk); Assert.True(HubPicks.Has(HubPicks.Man, gk[1])); Assert.False(HubPicks.Kind(gk));
        var kept = _kept;
        HubPicks.Load(Array.Empty<string>()); HubPicks.Load(kept);           // after FM was started again
        Assert.Equal(1, HubPicks.Count("player"));
        HubPicks.Kind(mid); HubPicks.Listed(HubPicks.Man, All(HubPicks.Man));
        Assert.Equal(2, HubPicks.Count(HubPicks.Man)); Assert.False(HubPicks.Has(HubPicks.Man, mid[2])); Assert.True(HubPicks.Has(HubPicks.Man, mid[1]));
        HubPicks.ManOff = true; Assert.True(HubPicks.Has(HubPicks.Man, mid[2])); Assert.False(HubPicks.Has("player", mid[2]));
    }

    // 0.43.0: FM's first graphs were the midfielders', its list for the same player the defenders'
    [Fact]
    public void A_player_FM_lists_under_another_kind_starts_with_the_same_subjects()
    {
        string[] mid = { "General Performance", "Aerial - Midfielders", "Passing - Midfielders", "Scoring - Midfielders" };
        HubPicks.Kind(mid); HubPicks.Listed(HubPicks.Man, mid);
        List<HubPicks.Group> def = new() { new() { Name = "General", Items = { "General Performance", "Aerial - Defenders" } }, new() { Name = "Possession", Items = { "Passing - Defenders", "Movement - Defenders" } } };
        Assert.True(HubPicks.Kind(def.SelectMany(g => g.Items))); HubPicks.Likewise(mid, def); HubPicks.Learn(HubPicks.Man, def);
        Assert.Equal(new[] { "General Performance", "Aerial - Defenders", "Passing - Defenders" }, All(HubPicks.Man).Where(n => HubPicks.Has(HubPicks.Man, n)));
        HubPicks.All(HubPicks.Man, false); HubPicks.Likewise(mid, def); Assert.Equal(0, HubPicks.Count(HubPicks.Man));      // what was chosen stays
        HubPicks.Load(Array.Empty<string>()); HubPicks.Kind(new[] { "Aerial - Defenders" }); HubPicks.Likewise(new[] { "Scoring - Midfielders" }, def);
        Assert.Equal(4, def.SelectMany(g => g.Items).Count(n => HubPicks.Has(HubPicks.Man, n)));
    }

    // FM lists "Defending - Midfielders" twice for a midfielder (0.41.0): two boxes that switched one graph
    [Fact]
    public void A_graph_FM_lists_twice_stands_in_the_list_once()
    {
        HubPicks.Kind(new[] { "Defending - Midfielders" });
        HubPicks.Learn(HubPicks.Man, new() { new() { Name = "Defensive", Items = { "Defending - Midfielders", "Defending - Midfielders", "Tackling - Midfielders" } } });
        Assert.Equal(new[] { "Defending - Midfielders", "Tackling - Midfielders" }, All(HubPicks.Man));
        HubPicks.All(HubPicks.Man, true); Assert.Equal(2, HubPicks.Count(HubPicks.Man));
        HubPicks.Load(new[] { "man-MID|has|Defensive|Defending - Midfielders|Defending - Midfielders", "man-MID|read" });     // as 0.41.0 kept it
        HubPicks.Kind(new[] { "Defending - Midfielders" }); Assert.Single(All(HubPicks.Man));
    }

    [Fact]
    public void The_list_is_there_before_FM_has_said_anything()
    {
        Assert.Equal(28, All("team").Count);
        Assert.Equal(35, All("player").Count);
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
