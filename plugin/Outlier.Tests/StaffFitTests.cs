using Outlier;
using Xunit;

// StaffFit (0.7.84, F11 and the second review): how the staff box fills its room. Heights are UI units; "fixed" is
// the box's head, subtitle, first-row margin and scale (64 in the reviewer's estimate), 18 clubs in the league.
public class StaffFitTests
{
    private const float Fixed = 64f;
    private static float Free(float boxH, int rows) => boxH - Fixed - rows * StaffFit.RowMin;

    [Fact]
    public void CoachingRowsFillTheBoxWithoutATable()
    {
        foreach (float h in new[] { 450f, 500f, 600f })
        foreach (float w in new[] { 440f, 780f })
        {
            var f = StaffFit.Choose(Free(h, 9), w, 9, 18);
            Assert.False(f.Table);
            Assert.Equal(0f, f.Empty);
        }
    }

    [Fact]
    public void NarrowBoxTakesTheWholeLeagueInTwoColumns()
    {
        // 16:9 (about 460 wide): recruitment and medical left 30-60% empty with columns of 240 or more
        var rec = StaffFit.Choose(Free(500f, 4), 460f, 4, 18);
        Assert.Equal(2, rec.Cols); Assert.Equal(9, rec.PerCol); Assert.Equal(18, rec.Shown); Assert.Equal(0f, rec.Empty);
        var med = StaffFit.Choose(Free(500f, 2), 460f, 2, 18);
        Assert.Equal(2, med.Cols); Assert.Equal(18, med.Shown); Assert.Equal(0f, med.Empty);
    }

    [Fact]
    public void TallWideBoxTakesOneColumnOfBars()
    {
        // medical on a tall 21:9 box: two columns of 9 left 100 units; one column of 18 (a ranked bar chart) fills it
        var med = StaffFit.Choose(Free(600f, 2), 780f, 2, 18);
        Assert.Equal(1, med.Cols); Assert.Equal(18, med.PerCol); Assert.Equal(0f, med.Empty);
        var rec = StaffFit.Choose(Free(600f, 4), 780f, 4, 18);
        Assert.Equal(1, rec.Cols); Assert.Equal(0f, rec.Empty);
    }

    [Fact]
    public void OneColumnBoxShowsTheTopOfTheLeague()
    {
        // 400 wide holds one column; 18 entries do not fit under recruitment's 4 rows, 14 do
        var f = StaffFit.Choose(Free(500f, 4), 400f, 4, 18);
        Assert.Equal(1, f.Cols); Assert.Equal(14, f.Shown); Assert.Equal(0f, f.Empty);
    }

    [Fact]
    public void WholeLeagueBeatsTheTopOfItWhenBothFill()
    {
        // one column would show 11 of 18, two columns all 18: both fill, so two
        var f = StaffFit.Choose(Free(450f, 4), 780f, 4, 18);
        Assert.Equal(2, f.Cols); Assert.Equal(18, f.Shown);
    }

    [Fact]
    public void EveryLikelyBoxFills()
    {
        foreach (int rows in new[] { 9, 4, 2 })
        foreach (float w in new[] { 440f, 460f, 520f, 600f, 780f })
        foreach (float h in new[] { 450f, 500f, 550f, 600f })
            Assert.True(StaffFit.Choose(Free(h, rows), w, rows, 18).Empty == 0f, $"{rows} rows, {w}x{h}");
    }

    [Fact]
    public void RowsKeepTheirRoomBesideATable()
    {
        // a table goes in only with every row at RowWithTable or more, and only when it leaves less empty
        foreach (int rows in new[] { 2, 4, 9 })
        foreach (float h in new[] { 350f, 450f, 600f })
        {
            float free = Free(h, rows);
            var f = StaffFit.Choose(free, 780f, rows, 18);
            if (!f.Table) continue;
            float least = StaffFit.TableTop + StaffFit.TableHeight(f.PerCol, StaffFit.EntryMin) + StaffFit.Spare;
            Assert.True(least <= free - rows * (StaffFit.RowWithTable - StaffFit.RowMin), $"{rows} rows, {h}");
            Assert.True(f.Empty < System.Math.Max(0f, free - rows * (StaffFit.RowMax - StaffFit.RowMin)), $"{rows} rows, {h}");
        }
    }

    [Fact]
    public void TooNarrowOrTooFewGetsNoTable()
    {
        Assert.False(StaffFit.Choose(Free(500f, 2), 150f, 2, 18).Table);   // under one 200-unit column
        Assert.False(StaffFit.Choose(Free(500f, 2), 780f, 2, 1).Table);    // one club: nothing to rank
        Assert.False(StaffFit.Choose(Free(500f, 0), 780f, 0, 18).Table);   // no strip rows: nothing to rank on
        Assert.False(StaffFit.Choose(float.NaN, 780f, 2, 18).Table);
    }

    [Fact]
    public void ColumnWidthsShareTheBox()
    {
        Assert.Equal(218f, StaffFit.ColWidth(460f, 2));
        Assert.Equal(780f, StaffFit.ColWidth(780f, 1));
        Assert.Equal(0f, StaffFit.ColWidth(780f, 0));
    }
}
