using System.Linq;
using Outlier;
using Xunit;

// Key Findings at 16:9 and 21:9 (KfFit): the widths are the 16:9 dump c2kf's (content 1,671.3, squad table 1,627.3
// inside) and the 21:9 screen's (content about 2,252, squad table 2,208).
public class KfFitTests
{
    private const float W169 = 1671.3f, W219 = 2252f, WList = 2054f;

    [Theory]
    [InlineData(5, W219, 5)]    // 21:9: five in a row, as before (437 each)
    [InlineData(5, W169, 3)]    // 16:9: three and two (322 each cut the pizzas' names)
    [InlineData(5, WList, 5)]   // 21:9 beside the main page list: five of 398, the pizzas fitted to them
    [InlineData(4, W169, 4)]    // 406 each
    [InlineData(6, WList, 3)]
    [InlineData(6, W219, 3)]    // six at 21:9 (362 each) would cut names too: three and three
    [InlineData(3, W169, 3)]
    [InlineData(1, W169, 1)]
    [InlineData(5, 0f, 5)]      // width not known yet: one row, as before
    public void FindingPanelsPerRow(int n, float width, int perRow)
    {
        Assert.Equal(perRow, KfFit.PerRow(n, width));
        int rows = (n + perRow - 1) / perRow;
        float panel = (width - (perRow - 1) * KfFit.Gap) / perRow;
        if (width > 0f && n > 1) Assert.True(panel >= KfFit.MinFinding, $"{panel} in {rows} row(s)");
    }

    [Theory]
    [InlineData("Shots on target ↓|Penalties saved %|Interceptions|Headers won|Shots on target|Clearances")]
    [InlineData("xA|Shots on target|Prog. passes|Pass %|Key passes|Assists|Dribbles")]
    [InlineData("Goals|Shots on target|On target %|npxG|Prog. passes|Pass %")]
    [InlineData("Penalties saved %|Saves|Save %|Clean sheets")]
    public void APizzaFitsThePanelBesideThePageList(string names)
    {
        float room = KfFit.PanelW(5, WList) - 16f; const float h = 256f;
        var c = new UnityEngine.Vector2(room / 2, h / 2);
        float r = PizzaLabels.FitNames(c, new UnityEngine.Rect(0, 0, room, h), 70f, 100f, 8f, names.Split('|'), 12f, out _, out bool ok, out _);
        Assert.True(ok && r >= 88f, $"{ok} {r}");
    }

    [Theory] [InlineData(W219)] [InlineData(WList)]
    public void ProfileKeepsTheWideSplitAt21x9(float width)
    {
        var (w, cols) = KfFit.Profile(width, 2, 137.1f);
        Assert.Equal(0f, w);
        Assert.Equal(KfFit.WideCols, cols);
    }

    [Fact]
    public void ProfileModelGivesTheDumpsNameWidthAt16x9()
    {
        // the dump: tables 250.3 wide, names 84.9: below "Conceded / game" (about 125), so the profile takes its width
        float inner = (W169 - KfFit.RowGap - 2 * KfFit.PanelPadX) * 1.6f / 2.6f;
        Assert.InRange(inner, 966.4f, 967.4f);
        float each = (inner - KfFit.PizzaW - KfFit.PizzaGap - KfFit.TableGap) / 2;
        Assert.InRange(each, 249.9f, 250.9f);
        var (w, cols) = KfFit.Profile(W169, 2, 137.1f);
        Assert.Equal(KfFit.NarrowCols, cols);
        float name = (w - KfFit.PanelPadX - KfFit.PizzaW - KfFit.PizzaGap - KfFit.TableGap) / 2 - KfFit.TablePadX - cols.V - cols.A - cols.D;
        Assert.True(name >= 137.1f - 0.5f, $"{name}");
        Assert.True(W169 - KfFit.RowGap - w >= KfFit.MinSummary, $"{w}");   // the summary keeps its chips on a line
    }

    [Fact]
    public void ProfileNeverSqueezesTheSummaryBelowItsMinimum()
    {
        var (w, _) = KfFit.Profile(1300f, 2, 200f);
        Assert.Equal(1300f - KfFit.RowGap - KfFit.MinSummary, w);
    }

    [Fact]
    public void SquadAt21x9KeepsEveryColumn()
    {
        var s = KfFit.Squad(2208f, 205f);
        Assert.Equal(new[] { "pos", "player", "key", "age", "apps", "mins", "rating", "score", "top", "low", "template" }, s.Cols.Select(c => c.Id));
        Assert.Equal(1882f, s.Fixed);
        Assert.Equal((5, 2, 196f, ""), (s.KeyN, s.TopN, s.TopItem, s.Steps));
    }

    [Fact]
    public void SquadAt16x9GivesUpTheLeastFirst()
    {
        // measured longest name (about 149 with the bold slack) + 25 padding and border + 30 picture
        var s = KfFit.Squad(1627.3f, 204f);
        Assert.Equal(new[] { "pos", "player", "key", "age", "mins", "rating", "score", "top", "low" }, s.Cols.Select(c => c.Id));
        Assert.Equal((5, 2, 124f), (s.KeyN, s.TopN, s.TopItem));
        Assert.True(s.Fixed + 204f <= 1627.3f);
        Assert.Equal("template, apps, numbers narrowed, stands out and weak spot narrowed", s.Steps);
        // the name estimated (no measure): one stands-out item instead, the key measures stay
        var e = KfFit.Squad(1627.3f, 231.3f);
        Assert.Equal((5, 1), (e.KeyN, e.TopN));
        Assert.True(e.Fixed + 231.3f <= 1627.3f);
    }

    [Fact]
    public void SquadNarrowerStillDropsKeyMeasuresLast()
    {
        var s = KfFit.Squad(1300f, 204f);
        Assert.Equal(3, s.KeyN);
        Assert.Equal(3 * KfFit.KeyW, s.W("key"));
        Assert.True(s.Fixed + 204f <= 1300f);
        var none = KfFit.Squad(0f, 204f);   // width not known: all of them
        Assert.Equal(11, none.Cols.Count);
    }

    // 21 Dec: without a lens TEMPLATE is not there, and a wide screen's room goes to the measures, never past the table.
    [Fact]
    public void SquadWithoutTemplateSpreadsTheRoom()
    {
        var s = KfFit.Squad(2228f, 220f, template: false);
        Assert.False(s.Has("template"));
        Assert.Equal("", s.Steps);
        Assert.True(s.KeyCell > KfFit.KeyW);
        Assert.Equal(s.KeyN * s.KeyCell, s.W("key"), 0.01f);
        Assert.True(s.Fixed + 220f <= 2228f);
        var n = KfFit.Squad(1647f, 204f, template: false);   // 16:9: gives way as before
        Assert.Equal(KfFit.KeyW, n.KeyCell);
        Assert.True(n.Fixed + 204f <= 1647f);
    }

    // The owner 21 Dec 23:02, his picture: HOLDING MIDS pushed up against the column heads with CENTRAL MIDS right under it.
    // Goalkeepers 3 rows, defenders 5, midfielders 2, as SquadTable stacks them (heads 30, heading 28, rows 34, gap 12).
    private static readonly float[] Tops = { 30f, 30f + 28f + 3 * 34f + 12f, 30f + 2 * 28f + 8 * 34f + 2 * 12f };
    private const float PinFoot = KfFit.PinHeadH + KfFit.PinGroupH;

    [Fact]
    public void OnePinnedHeadingAtATimeWholeAndNeverOnTopOfTheNext()
    {
        int last = 0;
        for (float at = 0f; at > -600f; at -= 1f)
        {
            int cur = KfFit.PinnedGroup(at, Tops);
            Assert.InRange(cur, last, last + 1);   // in order, none skipped
            last = cur;
            // the next group's own heading (shown, as it isn't the pinned one) is well below the pinned heading, with some
            // of the pinned group's last row readable between them
            if (cur + 1 < Tops.Length) Assert.True(at + Tops[cur + 1] > PinFoot + KfFit.GroupGap, $"at {at}: next heading at {at + Tops[cur + 1]}");
            // and no player of the group before is readable under a heading that isn't theirs: at most the foot of a row
            if (cur > 0) Assert.True(at + Tops[cur] - KfFit.GroupGap <= PinFoot + KfFit.SwapFoot, $"at {at}: the group before ends at {at + Tops[cur] - KfFit.GroupGap}");
        }
        Assert.Equal(2, last);
    }

    [Fact]
    public void PinnedGroupIsTheSameScrollingBack()
    {
        Assert.Equal(0, KfFit.PinnedGroup(0f, Tops));
        float swap = PinFoot + KfFit.GroupGap + KfFit.SwapFoot - Tops[1];
        Assert.Equal(1, KfFit.PinnedGroup(swap, Tops));
        Assert.Equal(0, KfFit.PinnedGroup(swap + 0.5f, Tops));
        Assert.Equal(0, KfFit.PinnedGroup(-500f, new[] { 30f }));
    }

    // Lines between the table's parts: at the left edge of the key measures, STANDS OUT and WEAK SPOT; the one before the
    // season's figures a little inside AGE's column, halfway between the last percentiles and the ages.
    [Theory]
    [InlineData(2208f, false)]
    [InlineData(1627.3f, false)]
    [InlineData(2208f, true)]
    public void RulesStandAtThePartsLeftEdges(float avail, bool template)
    {
        var s = KfFit.Squad(avail, 254f, template: template);
        float total = System.Math.Max(avail, s.Fixed + 254f), x = 0f;
        var left = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var c in s.Cols) { left[c.Id] = x; x += c.Id == "player" ? total - s.Fixed : c.W; }
        var at = KfFit.Rules(s).Select(r => total - r).OrderBy(v => v).ToList();
        var want = new System.Collections.Generic.List<string> { "key", "age", "top" };
        if (s.W("top") >= KfFit.NoteW) want.Add("low");
        if (s.Has("template")) want.Add("template");
        Assert.Equal(want.Count, at.Count);
        for (int i = 0; i < want.Count; i++) Assert.Equal(left[want[i]] + (want[i] == "age" ? KfFit.AgeRule(s.W("age")) : 0f), at[i], 0.01f);
        Assert.InRange(KfFit.AgeRule(s.W("age")), 10f, 13f);
        Assert.True(KfFit.AgeRule(s.W("age")) + 7f <= s.W("age") - 33f, "the line runs into the word AGE");   // 12 of padding, 21 of text
    }
}
