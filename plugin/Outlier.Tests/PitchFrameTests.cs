using System.Linq;
using R = Outlier.PitchFrameRule;
using Xunit;

namespace Outlier.Tests;

public class PitchFrameTests
{
    // The owner's picture of 1 Jan 2027: 250 a side, the card at 37 to 215 across and 14 to 235 down, its corners round by about 15, nothing round it
    [Fact]
    public void Of_a_picture_cut_as_a_card_only_the_card_is_in_the_frame()
    {
        float k = R.Side / 250, wide = R.Wide - 2 * R.Edge, seen = 31.5f - R.Edge;                   // the box under it starts 31.5 below the frame's top
        Assert.True(R.Left + 37 * k <= 0.01f && R.Left + 215 * k >= wide - 0.01f); Assert.True(R.Top + 14 * k <= 0.01f && R.Top + 235 * k >= seen);
        // little of it is lost, and the head of a picture without a card keeps its room: no more than FM's round frame takes
        Assert.True(-(R.Left + 37 * k) <= 1 && -(R.Top + 14 * k) <= 0.5f && -R.Top / R.Side < 0.07f);
        Assert.True(R.Wide < 31.5f && R.Side >= R.Face - 2 * R.Edge);                                 // upright, and the face no smaller than in the round one
    }

    [Fact]
    public void The_round_frame_is_there_until_the_other_is_picked_and_it_is_with_the_display_settings()
    {
        Assert.Equal("circle", Display.Frame.First); Assert.Contains(Display.Frame, Display.All); Assert.DoesNotContain("PitchPictures", Display.Fields); string was = Display.Frame.Now;
        try
        {
            foreach (var (now, other) in new[] { ("circle", "frame:rectangle"), ("rectangle", "frame:circle") })
            {
                Display.Frame.Choose(now); var page = PrefPlan.Make(1320, 651, new PrefPlan.State { Page = PrefPlan.Shown });
                Assert.Equal(new[] { other }, PrefPlanTests.All(page).Where(b => b.Do?.StartsWith("frame:") == true).Select(b => b.Do));
                var groups = new[] { "frame", "match" }.Select(k => page.Kids.Single(q => q.Key == k)).ToArray();
                Assert.True(groups[0].Y + groups[0].H <= groups[1].Y && groups[1].Y + groups[1].H <= page.H - 34);
            }
        }
        finally { Display.Frame.Choose(was); }
    }
}
