using System;
using System.Linq;
using Outlier;
using Xunit;

public class TileOrderTests
{
    // Team Analytics' 28 as drawn for the owner on 23 Dec 2026 (datahub/order-0160)
    private static readonly string[] Team =
    {
        "GENERAL PERFORMANCE", "TEAM DEFENDING", "TEAM ATTACKING", "GOAL OUTPUT", "AERIAL", "GOALKEEPING",
        "DEFENDING", "DEFENSIVE EFFICIENCY", "TACKLING", "DEFENSIVE ACTIONS", "PRESSING INTENSITY", "SET PIECE DEFENSIVE EFFICIENCY", "SET PIECE FIRST CONTACTS",
        "POSSESSION GAINED", "POSSESSION", "PITCH TILT", "PASSING DYNAMICS", "PASSING", "PASSES ATTEMPTED", "MOVEMENT", "POSSESSION LOST",
        "PASSING PROGRESSION", "CROSSING", "ATTACKING EFFICIENCY", "SHOOTING", "SCORING", "SET PIECE ATTACKING EFFICIENCY", "GOALS FROM SET PIECES",
    };

    private static string[] Shown(params string[] pinned) => TileOrder.Places(pinned).Select(i => pinned[i]).ToArray();

    [Fact]
    public void The_team_page_is_as_drawn_whatever_order_they_were_pinned_in()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var r = new Random(seed);
            Assert.Equal(Team, Shown(Team.OrderBy(_ => r.Next()).ToArray()));
        }
    }

    [Fact]
    public void One_switched_off_and_on_again_returns_to_its_place()
    {
        foreach (var t in Team) Assert.Equal(Team, Shown(Team.Where(x => x != t).Append(t).ToArray()));
    }

    [Fact]
    public void Switching_one_off_moves_no_other_past_its_neighbour()
    {
        foreach (var t in Team) Assert.Equal(Team.Where(x => x != t), Shown(Team.Reverse().Where(x => x != t).ToArray()));
    }

    [Fact]
    public void The_player_page_goes_by_phase_then_from_the_back_to_the_front()
    {
        var want = new[]
        {
            "Aerial - Defenders", "Aerial - Midfielders", "Goalkeeping - Goalkeepers", "Advanced Goalkeeping - Goalkeepers",
            "Defending - Defenders", "Defending - Midfielders", "Tackling - Defenders", "Tackling - Midfielders",
            "Possession - Defenders", "Passing - Goalkeepers", "Passing - Defenders", "Passing - Midfielders", "Movement - Defenders", "Physical output - Defenders",
            "Passing Progression - Midfielders", "Crossing - Defenders", "Crossing - Midfielders", "Assisting - Midfielders",
            "Expected attacking output - Midfielders", "Shooting - Midfielders", "Scoring - Midfielders", "Set Piece Attacking Efficiency",
        };
        Assert.Equal(want, Shown(want.Reverse().ToArray()));
    }

    [Fact]
    public void Those_without_a_title_and_unknown_ones_come_last_as_FM_has_them() =>
        Assert.Equal(new[] { 3, 1, 4, 0, 2 }, TileOrder.Places(new[] { null, "Something New", "", "Scoring", "Another New" }));

    [Fact]
    public void Only_the_three_team_pizzas_are_tall()
    {
        Assert.Equal(Team.Take(3), Team.Where(TileOrder.Pizza));
        Assert.False(TileOrder.Pizza(null));
    }
}
