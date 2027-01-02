using System.Collections.Generic;
using System.Linq;
using System;
using Outlier;
using Xunit;
using static Outlier.TipRule;

namespace Outlier.Tests;

// a page of 2,257 x 945; the verdict of the promises page of 23 Dec 2026 stands at 1,274 to 1,632
public class TipRuleTests
{
    private const float W = 2257, H = 945;

    // where a tip of a size ends up
    private static (float L, float T, float R, float B) Box(Spot s, float w, float h)
    {
        float l = s.Left ?? W - s.Right!.Value - w, t = s.Top ?? H - s.Bottom!.Value - h;
        return (l, t, l + w, t + h);
    }
    private static bool Meets((float L, float T, float R, float B) a, float l, float t, float r, float b) => a.L < r && a.R > l && a.T < b && a.B > t;

    [Theory]
    [InlineData(200, 60)]
    [InlineData(360, 240)]
    public void NothingOfTheVerdictIsUnderItsHint(float w, float h)
    {
        for (float y = 670; y < 800; y += 30)
        {
            var box = Box(Beside(Side.Left, 1274, 630, 1632, 805, y, y + 16, W, H), w, h);
            Assert.False(Meets(box, 1274 - 12, 630, 1632 + 12, 805));
            Assert.Equal(1274 - Gap, box.R);   // next to it whatever its size
            Assert.Equal(y + 16, box.B);
        }
    }

    // The staff card can be pressed: it stays while the mouse goes to it from the icon, and not while the mouse goes down the list of icons
    [Fact]
    public void ACardThatCanBePressedIsReached()
    {
        var icon = (60f, 440f, 76f, 462f); var card = (356f, 300f, 1550f, 814f);
        Assert.Equal(2, Reach(1400, 400, icon, card)); Assert.Equal(1, Reach(68, 450, icon, card)); Assert.Equal(1, Reach(200, 450, icon, card)); Assert.Equal(1, Reach(340, 330, icon, card));
        Assert.Equal(0, Reach(68, 480, icon, card)); Assert.Equal(0, Reach(120, 560, icon, card)); Assert.Equal(0, Reach(30, 450, icon, card)); Assert.Equal(0, Reach(1600, 450, icon, card));
        // under it, over it and at its left
        Assert.Equal(1, Reach(70, 466, icon, (8, 470, 1200, 900))); Assert.Equal(1, Reach(70, 436, icon, (8, 8, 1200, 432))); Assert.Equal(1, Reach(900, 450, (1000, 440, 1016, 462), (100, 300, 800, 800))); Assert.Equal(0, Reach(70, 466, icon, (8, 8, 1200, 432)));
    }

    [Fact]
    public void TheLeftPanelsHintStandsOnTheOffersSide()
    {
        var box = Box(Beside(Side.Right, 209, 380, 565, 540, 450, 466, W, H), 260, 150);
        Assert.Equal((565 + Gap, 466f), (box.L, box.B));
        // the first lines of a page have no room over them
        Assert.Equal(new Spot(585, null, 90, null), Beside(Side.Right, 209, 80, 565, 240, 90, 106, W, H));
    }

    [Theory]
    [InlineData(610, 760)]
    [InlineData(1480, 1630)]
    [InlineData(2090, 2240)]
    public void AFiguresHintStandsOverAllTheFigures(float l, float r)
    {
        var box = Box(Beside(Side.Above, l, 540, r, 660, 600, 616, W, H), 300, 170);
        Assert.True(box.B <= 540 && box.L >= Edge && box.R <= W - Edge && box.L < r && box.R > l);
    }

    [Fact]
    public void WithoutRoomAtItsSideItStandsOverOrUnder()
    {
        Assert.Equal(new Spot(300, null, null, H - 630 + Edge), Beside(Side.Left, 300, 630, 700, 805, 700, 716, W, H));
        Assert.Equal(new Spot(300, null, 205 + Edge, null), Beside(Side.Left, 300, 80, 700, 205, 100, 116, W, H));
    }

    // a graph at 82 to 162 of its line: beside it is near enough, the name before it and the words after it are not
    [Theory]
    [InlineData(82, true)]
    [InlineData(162, true)]
    [InlineData(71, true)]
    [InlineData(173, true)]
    [InlineData(40, false)]
    [InlineData(200, false)]
    public void AHintOpensAroundItsGraph(float x, bool open) => Assert.Equal(open, Over(x, 82, 162));

    // the data panel of the player page and pages like it, at any place: the tip about a slice or a row never lies on the panel, nor off the page
    [Theory]
    [InlineData(300, 100, 1000, 350)]
    [InlineData(300, 660, 1000, 930)]
    [InlineData(8, 40, 420, 940)]
    [InlineData(1700, 40, 2240, 940)]
    [InlineData(900, 300, 1800, 600)]
    public void ATipAboutASliceIsClearOfItsPanel(float l, float t, float r, float b)
    {
        foreach (float x in new[] { l + 60, (l + r) / 2, r - 60 })
        {
            var at = Clear(l, t, r, b, x, (t + b) / 2, W, H);
            Assert.NotNull(at);
            var box = Box(at.Value, Slim, Low);
            Assert.False(Meets(box, l, t, r, b));
            Assert.True(box.L >= Edge - 0.1f && box.R <= W - Edge + 0.1f && box.T >= Edge - 0.1f && box.B <= H - Edge + 0.1f, box.ToString());
        }
    }

    [Fact]
    public void WithoutRoomRoundThePanelItGoesWithTheMouse() => Assert.Null(Clear(100, 60, 2200, 900, 500, 400, W, H));

    [Theory]
    [InlineData(400, 300, 90)]
    [InlineData(2150, 300, 90)]
    [InlineData(1200, 60, 40)]
    [InlineData(1200, 900, 40)]
    public void ATipAboutAPizzaIsClearOfIt(float x, float y, float r)
    {
        var box = Box(Beside(x, y, r, W, H)!.Value, Slim, Low);
        Assert.False(Meets(box, x - r, y - r, x + r, y + r));
        Assert.True(box.L >= Edge && box.R <= W - Edge && box.T >= Edge && box.B <= H - Edge);
    }

    // The owner 27 Dec 2026, of the opened team graph: "The hover still looks cut off". His picture's tip, and where it stands now
    static readonly List<(string, string)> Figures = new() { ("Roda JC Kerkrade", "3.0"), ("Median", "1.2"), ("Mean", "1.3"), ("25% and 75%", "1.0 and 1.5"), ("League best", "3.0"), ("League worst", "0.59"), ("League rank", "1st of 18"), ("Score", "100 / 100") };

    [Fact]
    public void ATipsHeightGoesWithWhatItSays()
    {
        float with = High("Non Penalty Expected Goals per 90", Figures, "Score: 0 = league's worst club, 50 = median, 100 = best."), without = High("Non Penalty Expected Goals per 90", Figures, "");
        Assert.InRange(with, 231, 260);      // 231 in his picture
        Assert.InRange(without, 195, 215);
        Assert.True(High("Shots", Figures, "") < without);
        Assert.True(High("Shots", Figures.Append(("From the tile", "Set piece defensive efficiency")).ToList(), "") > High("Shots", Figures, "") + 30);
    }

    [Theory]
    [InlineData(1556, 721)]
    [InlineData(220, 710)]
    public void ItStandsWholeUnderTheTableWhereThereIsRoom(float l, float foot)
    {
        float need = High("Non Penalty Expected Goals per 90", Figures, ""); var at = Spare(l, foot, 2280, 956, need);
        Assert.NotNull(at); Assert.True(at.Value.Top > foot && at.Value.Top + need <= 956 - Edge);
        Assert.Null(Spare(l, 800, 2280, 956, need)); Assert.Null(Spare(2100, foot, 2280, 956, need));
        Assert.Equal(Edge, Top(5, 2280).Left); Assert.Equal(Edge, Top(900, 2280).Top);
    }

    [Theory]
    [InlineData(170)]
    [InlineData(260)]
    public void ATallTipBesideAPanelStaysOnThePage(float need)
    {
        foreach (float y in new[] { 180f, 500f, 930f })
        {
            var box = Box(Clear(200, 150, 640, 950, 400, y, W, H, need)!.Value, Slim, need);
            Assert.True(box.T >= Edge - 0.1f && box.B <= H - Edge + 0.1f, box.ToString()); Assert.False(Meets(box, 200, 150, 640, 950));
        }
    }

    // A sentence of its own has the whole width of the tip, and is counted so: beside an empty name it stood in a narrow strip and ran out at the foot (run of 0.59.0, "Columns")
    [Fact]
    public void A_line_without_a_name_has_the_tips_whole_width()
    {
        const string long_ = "Add, remove or move them, or take a ready-made set. A right click on the list does the same"; var rows = new System.Collections.Generic.List<(string, string)> { ("", long_) };
        Assert.True(Alone("")); Assert.True(Alone(null)); Assert.False(Alone("Goals")); float h = High("Columns", rows, null), named = High("Columns", new System.Collections.Generic.List<(string, string)> { ("Columns", long_) }, null);
        Assert.InRange(h, High("Columns", new System.Collections.Generic.List<(string, string)> { ("", "Short") }, null) + 30, named - 30);
    }
}
