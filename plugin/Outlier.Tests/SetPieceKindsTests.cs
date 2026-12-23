using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The game's own sentences, as they stood in Data Hub > Set Piece Analysis on 23 Dec 2026
public class SetPieceKindsTests
{
    private static readonly string[] Attack =
    {
        "We prefer delivering free kicks to the centre of the box, with 5 of our 5 free-kick deliveries targeting this area, compared with 0 to the near post, and 0 to the far post.",
        "We prefer targeting the near post from our corners, with 32 of our 43 corners being delivered to this area, compared with 1 to the centre, and 0 to the far post.",
        "We have failed recently to convert free-kicks into goals, with none of our last 10 attempts resulting in a goal.",
        "We have been ineffective from corners in recent matches, scoring from only 1 of our previous 43 deliveries.",
        "We rarely take short corners, doing so 10 times from 43 potential situations.",
        "We like to take shots from our free-kick opportunities, attempting 1 from 1 potential situations.",
    };
    private static readonly string[] Defend =
    {
        "We have a good record defending free-kicks, conceding from none of the previous 10 we have faced.",
        "We have been good when defending corners, conceding from none of the previous 20 deliveries.",
    };

    private static SetPieceKinds.Both Now => SetPieceKinds.Read(Attack, Defend);

    [Fact]
    public void Every_figure_goes_to_its_own_kind()
    {
        var b = Now; var c = b.Corners; var f = b.Free;
        Assert.Equal(new[] { 32, 1, 0 }, c.Zones); Assert.Equal(43, c.Sent);
        Assert.Equal(new[] { 0, 5, 0 }, f.Zones); Assert.Equal(5, f.Sent);
        Assert.Equal(new SetPieceKinds.Of(10, 43), c.Short); Assert.Equal(new SetPieceKinds.Of(1, 1), f.Shots);
        Assert.Equal(new SetPieceKinds.Of(1, 43), c.Goals); Assert.Equal(new SetPieceKinds.Of(0, 10), f.Goals);
        Assert.Equal(new SetPieceKinds.Of(0, 20), c.Against); Assert.Equal(new SetPieceKinds.Of(0, 10), f.Against);
        Assert.Empty(c.Rest); Assert.Empty(f.Rest); Assert.Empty(b.Mixed);
    }

    [Fact]
    public void The_page_says_what_was_drawn()
    {
        var b = Now;
        Assert.Equal(("Three in four go to the near post, and one of the 43 has been scored.", "send some to the centre and the far post, which you hardly use."), SetPieceKinds.Words(b.Corners));
        Assert.Equal(("All five went to the centre. Five are too few to say what works, so there is no advice here yet.", ""), SetPieceKinds.Words(b.Free));
        Assert.Equal(new[] { ("Played short", "10", "of 43"), ("Goals", "1", "from 43"), ("Conceded from theirs", "0", "of the last 20") }, SetPieceKinds.Rows(b.Corners));
        Assert.Equal(new[] { ("Shot at goal directly", "1", "of 1 chance"), ("Goals", "0", "from the last 10"), ("Conceded from theirs", "0", "of the last 10") }, SetPieceKinds.Rows(b.Free));
        Assert.Equal("43 taken", SetPieceKinds.Count(b.Corners)); Assert.Equal("5 crossed into the box", SetPieceKinds.Count(b.Free));
        Assert.Equal("32 near post, 1 centre, 0 far post, 10 short", SetPieceKinds.Line(b.Corners)); Assert.Equal("0 near post, 5 centre, 0 far post", SetPieceKinds.Line(b.Free));
    }

    [Fact]
    public void First_to_the_ball_is_read_against_where_they_go()
    {
        var won = new[] { 19f, 6f, 100f };
        Assert.Equal("You are first to 19% at the near post, where most of your corners go. Hardly any go to the far post, so its 100% says little.", SetPieceKinds.Contacts(won, Now));
        Assert.Equal("19% at the near post, 6% in the centre and 100% at the far post.\n\nThe near post is where 32 of your 43 corners go, so its 19% tells you most.\n\n" +
                     "None of the 43 corners or 5 free kicks the analyst describes went to the far post. Its 100% rests on very few balls.", SetPieceKinds.Contacts(won, Now, true));
        Assert.Null(SetPieceKinds.Contacts(won, SetPieceKinds.Read(Array.Empty<string>(), Array.Empty<string>())));
    }

    [Fact]
    public void What_isnt_understood_stays_as_the_game_wrote_it()
    {
        var b = SetPieceKinds.Read(new[] { "Our corners are taken by Rodić.", "Set pieces matter.", "16 out of 16 corners from the left have been delivered to the near post.",
            "We are strong from corners and free kicks.", "", null }, new[] { "Opponents like to send corners to the near post." });
        Assert.Equal(3, b.Corners.Rest.Count); Assert.Equal(2, b.Mixed.Count); Assert.Empty(b.Free.Rest);
        Assert.False(b.Any);
    }

    [Theory]
    [InlineData("scoring from 3 of our last 40 corners.", 3, 40)]
    [InlineData("We have been good from corners, scoring from one of our previous 12 deliveries.", 1, 12)]
    [InlineData("We score from corners, with 2 goals from our last 30 deliveries.", 2, 30)]
    public void Other_wordings_of_a_count(string s, int n, int all)
    {
        if (!s.Contains("corner")) return;
        Assert.Equal(new SetPieceKinds.Of(n, all), SetPieceKinds.Read(new[] { s }, Array.Empty<string>()).Corners.Goals);
    }

    [Fact]
    public void No_advice_on_a_handful_nor_where_it_works()
    {
        for (int near = 0; near <= 30; near += 3) for (int centre = 0; centre <= 30; centre += 5) for (int goals = 0; goals < 6; goals++)
        {
            var k = new SetPieceKinds.Kind { Corners = true, Zones = new[] { near, centre, 2 }, Sent = near + centre + 2, Goals = new(goals, 50) };
            var (says, go) = SetPieceKinds.Words(k);
            Assert.EndsWith(".", says); Assert.True(says.Length < 125, says);
            if (k.Sent < SetPieceKinds.Few || goals >= 2) Assert.Equal("", go);
        }
        Assert.StartsWith("Nothing on your corners yet", SetPieceKinds.Words(new SetPieceKinds.Kind { Corners = true }).Says);
    }
}
