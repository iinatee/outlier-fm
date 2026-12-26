using Outlier;
using Xunit;

namespace Outlier.Tests;

// FM as its CrowdController is (27.2.1): a change while it builds is noted and not acted on; it begins to build at the end of the frame
public class CrowdRuleTests
{
    private static readonly CrowdWish High = new(0.5f, true, true, true, true, true), Balanced = High with { Lit = false }, VeryLow = new(0.25f, false, false, false, true, false);

    private sealed class Fm
    {
        public CrowdWish Wish = High; public bool People = true, Seats = true, Building; public int Builds, Again; public CrowdWish Drawn = High;
        private readonly CrowdRule _rule; private int _left; private float _now; public bool Keep = true, Broken;
        public Fm(CrowdRule rule) => _rule = rule;
        public void Set(CrowdWish w) { if (w == Wish) return; Wish = w; if (!Building) Build(); }
        private void Build() { if (!Broken) { People = Wish.People; Seats = Wish.Seats; } _left = 6; Builds++; }
        public void Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                _now += 1f / 60;
                if (Keep && _rule.Step(Wish, People, Seats, Building, _now)) { Again++; Build(); }
                if (_left > 0) { _left--; if (!Building) { Building = true; Drawn = Wish; } else if (_left == 0) Building = false; }
            }
        }
    }

    [Fact]
    public void WithoutUsTheStandsStayEmptyAfterTwoQuickChanges()
    {
        var fm = new Fm(new()) { Keep = false }; fm.Frames(5); fm.Set(VeryLow); fm.Frames(3); fm.Set(High); fm.Frames(300);
        Assert.False(fm.People);
        fm.Set(Balanced); fm.Frames(60); Assert.True(fm.People);       // "They then came back"
    }

    [Fact]
    public void TheFansComeBackAfterTwoQuickChanges()
    {
        var fm = new Fm(new()); fm.Frames(5); fm.Set(VeryLow); fm.Frames(3); fm.Set(High); fm.Frames(20);
        Assert.True(fm.People); Assert.Equal(High, fm.Drawn); fm.Frames(600); Assert.Equal(1, fm.Again);
    }

    [Fact]
    public void ManyQuickChangesEndInTheLast()
    {
        var fm = new Fm(new()); fm.Frames(5); var all = new[] { Balanced, VeryLow, High, VeryLow, Balanced };
        for (int i = 0; i < 25; i++) { fm.Set(all[i % 5]); fm.Frames(1 + i % 4); }
        fm.Frames(60); Assert.Equal(Balanced, fm.Drawn); Assert.True(fm.People); Assert.False(fm.Building);
    }

    [Fact]
    public void ASlowChangeIsFmsOwnWork() { var fm = new Fm(new()); fm.Frames(5); fm.Set(VeryLow); fm.Frames(60); fm.Set(High); fm.Frames(300); Assert.Equal((2, 0), (fm.Builds, fm.Again)); }

    [Fact]
    public void QuickChangesThatEndWhereTheyBeganCostNothingMore() { var fm = new Fm(new()); fm.Frames(5); fm.Set(VeryLow); fm.Frames(3); fm.Set(High); fm.Set(VeryLow); fm.Frames(300); Assert.Equal(0, fm.Again); Assert.False(fm.People); }

    [Fact]
    public void AMatchThatIsBuiltAsItComesIsLeftAlone() { var fm = new Fm(new()); fm.Frames(600); Assert.Equal(0, fm.Builds); }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void WithoutAChangeOfTheSettingsFmsMarksAreItsOwn(bool people, bool seats) { var fm = new Fm(new()) { People = people, Seats = seats }; fm.Frames(3000); Assert.Equal(0, fm.Builds); }

    [Fact]
    public void AChangeDuringTheMatchsFirstBuildCountsToo()
    {
        var rule = new CrowdRule(); Assert.False(rule.Step(VeryLow, false, true, true, 0)); Assert.False(rule.Step(High, false, true, true, 0.1f)); Assert.True(rule.Step(High, false, true, false, 0.2f));
    }

    [Fact]
    public void WhereBuildingDoesntHelpItStops() { var fm = new Fm(new()) { Broken = true }; fm.Frames(5); fm.Set(VeryLow); fm.Frames(3000); Assert.Equal(CrowdRule.Tries, fm.Again); }
}
