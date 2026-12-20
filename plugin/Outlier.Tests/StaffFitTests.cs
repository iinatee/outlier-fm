using Outlier;
using Xunit;

// StaffFit (0.7.84, F11 and the reviews): how the staff box fills its room. Sizes are the box's own (UI units): it has
// 12/14 units of padding and a 1-unit border, so 26 of its height and 30 of its width hold no content, and its head,
// one-line subtitle, first-row margin and scale take 65 more. 18 clubs unless said. The expected rows and entries are
// yoga-layout 3.2.1's for the same box (the engine UI Toolkit's flex layout follows), to a unit.
public class StaffFitTests
{
    private static float Inner(float boxW) => boxW - 30f;
    private static float Free(float boxH, int rows, float subtitle = 17f)
        => boxH - 26f - (16f + 4f + subtitle + 10f + 18f) - rows * StaffFit.RowMin;
    private static StaffFit.Fit Box(float w, float h, int rows, int n = 18) => StaffFit.Choose(Free(h, rows), Inner(w), rows, n);

    [Fact]
    public void CoachingRowsFillTheBoxWithoutATable()
    {
        foreach (float h in new[] { 450f, 500f, 600f })
        foreach (float w in new[] { 440f, 780f })
        {
            var f = Box(w, h, 9);
            Assert.False(f.Table);
            Assert.Equal(0f, f.Empty);
        }
    }

    [Fact]
    public void NarrowBoxTakesTheWholeLeagueInTwoColumns()
    {
        // 16:9 (about 460 wide): recruitment and medical left 30-60% empty with columns of 240 or more
        var rec = Box(460f, 500f, 4);
        Assert.Equal(2, rec.Cols); Assert.Equal(9, rec.PerCol); Assert.Equal(18, rec.Shown); Assert.Equal(0f, rec.Empty);
        Assert.InRange(rec.RowH, 46.5f, 48f);   // Yoga: 47
        var med = Box(460f, 500f, 2);
        Assert.Equal(2, med.Cols); Assert.Equal(18, med.Shown); Assert.Equal(0f, med.Empty);
        Assert.Equal(StaffFit.RowMax, med.RowH); Assert.InRange(med.EntryH, 26.5f, 27.5f);   // Yoga: 64 and 27
    }

    [Fact]
    public void MedicalOnATallWideBoxTakesOneColumnOfBars()
    {
        // two columns of 9 would leave 37 units under their entries; one column of 18 (a ranked bar chart) fills it
        var med = Box(780f, 600f, 2);
        Assert.Equal(1, med.Cols); Assert.Equal(18, med.PerCol); Assert.Equal(0f, med.Empty);
        Assert.InRange(med.RowH, 54f, 56f);   // Yoga: 55
    }

    [Fact]
    public void RecruitmentKeepsItsStripsTallInTwoColumns()
    {
        // third review: one column filled the box too but left recruitment's strip rows at 33 units (now it would
        // hold 17 of the 18); two columns of 9 fill it with the rows at their most
        var rec = Box(780f, 600f, 4);
        Assert.Equal(2, rec.Cols); Assert.Equal(18, rec.Shown); Assert.Equal(0f, rec.Empty);
        Assert.Equal(StaffFit.RowMax, rec.RowH); Assert.InRange(rec.EntryH, 23.5f, 24.5f);   // Yoga: 64 and 24
    }

    [Fact]
    public void OneColumnBoxShowsTheTopOfTheLeague()
    {
        // 400 wide holds one column; 18 entries do not fit under recruitment's 4 rows; 11 would, with the strips at 40
        // units; 8 (the top 7 and ours) keep them comfortable
        var f = Box(400f, 500f, 4);
        Assert.Equal(1, f.Cols); Assert.Equal(8, f.Shown); Assert.Equal(0f, f.Empty);
        Assert.True(f.RowH >= StaffFit.RowComfort, $"rows {f.RowH}");
    }

    [Fact]
    public void NarrowShortBoxKeepsTheStripsComfortable()
    {
        // fourth review: 440x545 recruitment took 14 entries with the strips at 37; 10 fill it with them at 52
        var f = Box(440f, 545f, 4);
        Assert.Equal(1, f.Cols); Assert.Equal(10, f.Shown); Assert.Equal(0f, f.Empty);
        Assert.InRange(f.RowH, StaffFit.RowComfort, 54f);
    }

    [Fact]
    public void WholeLeagueNeedsRoomForTheStrips()
    {
        // one column of all 18 fits a 440x630 recruitment box only with the strips at 39 (under RowWhole): the top 15
        // keep them at 50; 20 units taller, the whole league keeps them at 43
        var cut = Box(440f, 630f, 4);
        Assert.Equal(15, cut.Shown); Assert.True(cut.RowH >= StaffFit.RowComfort, $"rows {cut.RowH}");
        var whole = Box(440f, 650f, 4);
        Assert.Equal(18, whole.Shown); Assert.InRange(whole.RowH, StaffFit.RowWhole, 44f);
    }

    [Fact]
    public void WholeLeagueBeatsTheTopOfItWhenBothFill()
    {
        // one column would show 9 of 18; three columns show all 18 and fill the box with the strips at 49 (two
        // columns of 9 would leave them at 37, under RowWhole)
        var f = Box(780f, 450f, 4);
        Assert.Equal(3, f.Cols); Assert.Equal(18, f.Shown); Assert.Equal(0f, f.Empty);
        Assert.True(f.RowH > 45f, $"rows {f.RowH}");
    }

    [Fact]
    public void EveryLikelyBoxFills()
    {
        foreach (int n in new[] { 12, 14, 16, 18, 20, 24 })
        foreach (int rows in new[] { 9, 4, 2 })
        foreach (float w in new[] { 440f, 460f, 520f, 600f, 700f, 780f })
        foreach (float h in new[] { 450f, 500f, 550f, 600f, 650f })
        foreach (float sub in new[] { 17f, 34f })   // the subtitle on one line or two
        {
            var f = StaffFit.Choose(Free(h, rows, sub), Inner(w), rows, n);
            Assert.True(f.Empty <= StaffFit.Tol, $"{n} clubs, {rows} rows, {w}x{h}, subtitle {sub}: {f.Empty} empty");
            if (f.Table)
                Assert.True(f.RowH >= (f.Shown >= n ? StaffFit.RowWhole : StaffFit.RowComfort) && f.EntryH >= StaffFit.EntryMin,
                    $"{n} clubs, {rows} rows, {w}x{h}: rows {f.RowH} beside {f.Shown} of {n}");
        }
    }

    [Fact]
    public void RowsKeepTheirRoomBesideATable()
    {
        // a table goes in only where its least fits with every row at RowWithTable, only where the rows alone would
        // grow past RowStretch by more than TableWorth, filling by at least Tol more, and with the strips kept roomy
        foreach (int rows in new[] { 2, 4, 9 })
        foreach (float w in new[] { 440f, 600f, 780f })
        foreach (float h in new[] { 350f, 400f, 450f, 600f, 700f })
        {
            float free = Free(h, rows);
            var f = StaffFit.Choose(free, Inner(w), rows, 18);
            if (!f.Table) continue;
            float least = StaffFit.TableTop + StaffFit.TableHeight(f.PerCol, StaffFit.EntryMin) + StaffFit.Spare;
            Assert.True(least <= free - rows * (StaffFit.RowWithTable - StaffFit.RowMin), $"{rows} rows, {w}x{h}");
            float over = System.Math.Max(0f, free - rows * (StaffFit.RowStretch - StaffFit.RowMin));
            Assert.True(over > StaffFit.TableWorth && f.Empty <= over - StaffFit.Tol, $"{rows} rows, {w}x{h}");
            Assert.True(f.RowH >= (f.Shown >= 18 ? StaffFit.RowWhole : StaffFit.RowComfort), $"{rows} rows, {w}x{h}: rows {f.RowH}");
        }
    }

    [Fact]
    public void RowsTakeASmallGapThemselves()
    {
        // past RowStretch by 15 units in all: no table (it would take the strips from 80 to about 50); the rows fill it
        float free = 4 * (StaffFit.RowStretch - StaffFit.RowMin) + 15f;
        var f = StaffFit.Choose(free, 750f, 4, 18);
        Assert.False(f.Table); Assert.Equal(0f, f.Empty); Assert.Equal(StaffFit.RowMin + free / 4f, f.RowH);
    }

    [Fact]
    public void SmallLeagueFillsWithTallerEntries()
    {
        // 12 clubs, medical, a tall narrow box: one column of 12 at the 30-unit most left 33 units; 34 fills it
        var f = Box(440f, 650f, 2, 12);
        Assert.Equal(1, f.Cols); Assert.Equal(12, f.Shown); Assert.Equal(0f, f.Empty);
    }

    [Fact]
    public void PredictSharesTheRoomLikeYoga()
    {
        // 440x650 recruitment, one column of 18: Yoga gives rows 43 and entries 19
        var f = StaffFit.Predict(Free(650f, 4), 4, 18, 1, 18);
        Assert.InRange(f.RowH, 42.5f, 43.5f); Assert.InRange(f.EntryH, 19f, 20f); Assert.Equal(0f, f.Empty);
        // no table: the rows share all of it
        var none = StaffFit.Predict(200f, 4, 18, 0, 0);
        Assert.Equal(78f, none.RowH); Assert.Equal(0f, none.Empty);
    }

    [Fact]
    public void TooNarrowOrTooFewGetsNoTable()
    {
        Assert.False(StaffFit.Choose(Free(500f, 2), 150f, 2, 18).Table);   // under one 200-unit column
        Assert.False(StaffFit.Choose(Free(500f, 2), 780f, 2, 1).Table);    // one club: nothing to rank
        Assert.False(StaffFit.Choose(Free(500f, 0), 780f, 0, 18).Table);   // no strip rows: nothing to rank on
        Assert.False(StaffFit.Choose(float.NaN, 780f, 2, 18).Table);
        Assert.False(StaffFit.Choose(float.PositiveInfinity, 780f, 2, 18).Table);
    }

    [Fact]
    public void ColumnWidthsShareTheBox()
    {
        Assert.Equal(218f, StaffFit.ColWidth(460f, 2));
        Assert.Equal(780f, StaffFit.ColWidth(780f, 1));
        Assert.Equal(0f, StaffFit.ColWidth(780f, 0));
    }
}
