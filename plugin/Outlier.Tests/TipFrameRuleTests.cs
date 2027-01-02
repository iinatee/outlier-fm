using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

namespace Outlier.Tests;

public class TipFrameRuleTests
{
    // FM's frame as its code has it (Tooltip.Visuals, FM 27.2.1). before: what Outlier does ahead of FM's Show
    private sealed class Frame
    {
        public readonly List<long> Held = new();
        public long Active; public bool Up; public bool Mended;
        public void Show(long tip)
        {
            if (Mended) foreach (int i in TipFrameRule.Over(Held, Up ? Active : 0)) { if (Held[i] == Active) Active = 0; Held.RemoveAt(i); }
            if (Up) { if (Active == tip) return; Hide(); }
            Active = tip;
            if (Held.Contains(tip)) return;      // CanShowTooltip
            Held.Add(tip); Up = true;
        }
        public void Hide() { if (Active != 0) { Held.Remove(Active); Active = 0; } Up = false; }
        public void AnchorGone() => Up = false;      // FloatingElement.TargetOnOnPanelChanged: down, and nobody is told
    }

    [Fact]
    public void WithoutTheRuleTwoCardsAreInTheFrame()
    {
        var f = new Frame(); f.Show(1); f.AnchorGone(); f.Show(2);
        Assert.Equal(new long[] { 1, 2 }, f.Held);      // what the owner saw
        f.Hide(); f.Show(3);
        Assert.Equal(new long[] { 1, 3 }, f.Held);      // and from then on with every card
        f.Hide(); f.Show(1);
        Assert.False(f.Up);      // while the first never comes up again
    }

    [Fact]
    public void WithItThereIsOnlyEverTheCardThatIsShown()
    {
        var f = new Frame { Mended = true }; f.Show(1); f.AnchorGone(); f.Show(2);
        Assert.Equal(new long[] { 2 }, f.Held); Assert.True(f.Up);
        f.AnchorGone(); f.Show(2);
        Assert.Equal(new long[] { 2 }, f.Held); Assert.True(f.Up);      // the same one again, after its row was made anew
        f.Show(3); f.Show(3);
        Assert.Equal(new long[] { 3 }, f.Held); Assert.True(f.Up);
        f.Hide(); Assert.Empty(f.Held);
        f.Show(1); Assert.Equal(new long[] { 1 }, f.Held);
    }

    [Fact]
    public void ACardThatIsUpStaysAndWhatIsBesideItGoes()
    {
        Assert.Equal(new[] { 2, 0 }, TipFrameRule.Over(new long[] { 7, 5, 9 }, 5));
        Assert.Equal(new[] { 1, 0 }, TipFrameRule.Over(new long[] { 7, 5 }, 0));
        Assert.Empty(TipFrameRule.Over(new long[] { 5 }, 5));
        Assert.Empty(TipFrameRule.Over(new long[0], 0));
    }

    [Theory]
    [InlineData(2257, 929)]      // 21:9, FM's usual size (945 less the edge FM keeps)
    [InlineData(1680, 929)]      // 16:9
    [InlineData(3237, 1339)]     // a match at 21:9
    [InlineData(1866, 1034)]     // 16:9 with the page list open
    public void AtFmsUsualSizesTheCardIsAsLargeAsEver(float w, float h) => Assert.Equal(1f, TipFrameRule.Size(TipFrameRule.Wide, TipFrameRule.High, w, h));

    [Theory]
    [InlineData(2052, 843)]      // everything 10% larger
    [InlineData(1344, 740)]      // 16:9, 25% larger
    [InlineData(1120, 614)]      // 16:9, half as large again
    public void WhereItDoesntFitAllOfItIsDrawnSmaller(float w, float h)
    {
        float k = TipFrameRule.Size(TipFrameRule.Wide, TipFrameRule.High, w, h);
        Assert.InRange(k, 0.6f, 0.999f);
        Assert.True(TipFrameRule.Wide * k <= w && TipFrameRule.High * k <= h);
        Assert.True(TipFrameRule.High + TipFrameRule.Less(TipFrameRule.High, k) <= h);      // what the layout has of it too
    }

    [Theory]
    [InlineData(float.NaN, 922, 2257, 929)]
    [InlineData(1175, 922, float.NaN, float.NaN)]
    [InlineData(1175, 922, 0, 0)]
    public void NothingIsSaidBeforeThereIsALayout(float w, float h, float rw, float rh) => Assert.Equal(1f, TipFrameRule.Size(w, h, rw, rh));

    [Fact]
    public void DataIsUnderTheCard()
    {
        Assert.True(TipFrameRule.Under(670, 680)); Assert.True(TipFrameRule.Under(670, 670));
        Assert.False(TipFrameRule.Under(930, 10));
        Assert.True(TipFrameRule.Under(float.NaN, 10));
    }
}
