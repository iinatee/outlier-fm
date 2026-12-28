using System.Linq;
using Outlier;
using Xunit;

namespace Outlier.Tests;

public class TalksRuleTests
{
    [Theory]
    [InlineData(204f, 4)]    // the skin's heights (negotiation.uss): transfer; contract, promises and staff
    [InlineData(226f, 5)]
    [InlineData(float.NaN, 1)]
    [InlineData(20f, 1)]
    public void RowsInThePlace(float height, int rows) => Assert.Equal(rows, TalksRule.Rows(height));

    [Fact]
    public void ThePlaceClosesUpForFewerRows()
    {
        Assert.True(float.IsNaN(TalksRule.Height(267f, 6)));
        Assert.True(float.IsNaN(TalksRule.Height(267f, 9)));
        Assert.Equal(168f, TalksRule.Height(267f, 3));
        Assert.Equal(3, TalksRule.Rows(TalksRule.Height(267f, 3)));   // and those rows still fit in it
        Assert.Equal(102f, TalksRule.Height(267f, 0));
    }

    // the verdict beside the table keeps the place high enough for its lines
    [Theory]
    [InlineData(204f, 4, 5, float.NaN)]
    [InlineData(204f, 1, 5, 202f)]
    [InlineData(172f, 1, 4, 169f)]
    [InlineData(267f, 5, 5, 234f)]
    [InlineData(267f, 2, 5, 202f)]
    public void ThePlaceKeepsRoomForTheVerdict(float room, int rows, int facts, float height)
    {
        float h = TalksRule.Height(room, rows, facts);
        Assert.Equal(height, h);
        float line = TalksRule.Fact(float.IsNaN(h) ? room : h, facts);
        Assert.InRange(line, 32.9f, 40f);
        Assert.True(TalksRule.Line + TalksRule.Head + facts * line <= (float.IsNaN(h) ? room : h) + 0.01f);
    }

    [Theory]
    [InlineData(1081f, 640f)]    // the transfer page at 21:9 (no minutes: 68 less to show)
    [InlineData(1245f, 725f)]    // the contract pages
    [InlineData(1409f, 725f)]    // and without the page list
    public void TheTableKeepsItsRoom(float width, float room) => Assert.True(width - TalksRule.Panel(width) - TalksRule.Apart > room);

    [Fact]
    public void AContractOfYourOwnPlayerDoesNotWaitForTheBuyersCard()
    {
        Assert.True(TalksRule.Waits(forBuying: true, known: false, ours: false, since: 0.1f));   // whose player it is isn't known yet
        Assert.False(TalksRule.Waits(true, true, ours: true, 0.12f));                            // 0.10.17 to 0.10.20: 2.5 s
        Assert.True(TalksRule.Waits(true, true, ours: false, 0.12f));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(false, true, false)]
    public void NoPlaceHoldsAPageForLong(bool forBuying, bool known, bool ours) => Assert.False(TalksRule.Waits(forBuying, known, ours, 0.5f));

    // the page of terms (0.10.23): a contract with few bonuses leaves the table more rows, one with many takes some of its five
    [Theory]
    [InlineData(226f, 0f, 5)]
    [InlineData(226f, 7f, 5)]
    [InlineData(226f, 40f, 6)]
    [InlineData(226f, 90f, 7)]
    [InlineData(226f, 400f, 7)]      // more would be a list of the squad, not a comparison
    [InlineData(226f, -10f, 4)]
    [InlineData(226f, -200f, 3)]
    public void TheTableTakesWhatTheTermsLeave(float height, float room, int rows) => Assert.Equal(rows, TalksRule.Fitting(height, room, 5));

    [Fact]
    public void AndStaysThereOnceItHasIt()
    {
        for (float room = -250; room < 400; room += 3.5f)
        {
            int rows = TalksRule.Fitting(226f, room, 5);
            float h = TalksRule.Place(rows);
            Assert.Equal(rows, TalksRule.Rows(h));
            Assert.Equal(rows, TalksRule.Fitting(h, 226f + room - h, 5));
        }
        Assert.Equal(5, TalksRule.Fitting(226f, float.NaN, 5));   // the terms are still being made
    }

    [Theory]
    [InlineData(100f, false, 12, 0)]
    [InlineData(116f, false, 12, 1)]
    [InlineData(188f, false, 12, 1)]
    [InlineData(189f, false, 12, 2)]
    [InlineData(189f, true, 12, 1)]     // a transfer keeps room under its last heading, for the clauses to come
    [InlineData(262f, true, 12, 2)]
    [InlineData(400f, false, 7, 1)]     // a second line of one figure is no line
    [InlineData(400f, false, 2, 0)]
    [InlineData(float.NaN, false, 12, 0)]
    public void LinesOfKeyFigures(float room, bool transfer, int figures, int lines) => Assert.Equal(lines, TalksRule.KeyLines(room, transfer, figures));

    [Theory]
    [InlineData("", "Per 90")]
    [InlineData("against Eredivisie attacking mids", "Per 90, against Eredivisie attacking mids")]
    [InlineData("Under 300 minutes, too few to compare", "Per 90. Under 300 minutes, too few to compare")]
    public void KeyFiguresSayTheyArePer90(string against, string words) => Assert.Equal(words, TalksRule.Measured(against));

    [Theory]
    [InlineData("", "Per 90")]
    [InlineData("against Eredivisie holding mids", "Per 90 vs Eredivisie holding mids")]
    [InlineData("against Premier League attacking mids", "Per 90 vs Premier League AMs")]
    [InlineData("against Sky Bet Championship goalkeepers", "Per 90 vs Sky Bet Championship GKs")]
    [InlineData("against attacking mids in 25 leagues", "Per 90 vs AMs in 25 leagues")]
    [InlineData("Under 300 minutes, too few to compare", "Per 90, too few minutes to compare")]
    public void KeyFiguresSaySoInFewerWordsInTheReport(string against, string words) => Assert.Equal(words, TalksRule.MeasuredShort(against));

    // the heading holds for every figure a position can lead with: FM's own per 90, or a success rate with its sign
    [Fact]
    public void AndTheyAre()
    {
        var also = new[] { "GK", "CB", "FB", "DM", "CM", "W", "AM", "ST" }.SelectMany(TalksRule.Also).Append("Held%").Append("Con").Distinct();
        foreach (var r in ScoreRule.Raws.Take(ScoreRule.Shown).Concat(also.Select(k => ScoreRule.Raws[ScoreRule.At(k)])))
            Assert.True(r.Field.EndsWith("Per90") || r.Label.EndsWith("%"), r.Field);
    }

    [Theory]
    [InlineData(12, 2, 6)]
    [InlineData(11, 2, 5)]     // ten of them, not a line with a gap
    [InlineData(10, 2, 5)]
    [InlineData(12, 1, 6)]
    [InlineData(4, 1, 4)]
    public void LinesAreFull(int figures, int lines, int each) => Assert.Equal(each, TalksRule.Each(figures, lines));

    // measures with a weight in League.Templates: nine to twelve a position
    [Theory]
    [InlineData("GK", 9)]
    [InlineData("CB", 9)]
    [InlineData("DM", 10)]
    [InlineData("W", 11)]
    [InlineData("AM", 11)]
    [InlineData("ST", 10)]
    public void EveryPositionHasTwelve(string pos, int own) => Assert.True(own + TalksRule.Also(pos).Length >= 12);

    [Theory]
    [InlineData("Bayern M\u00fcnchen", "At Bayern M\u00fcnchen")]
    [InlineData("AZ", "At AZ")]
    [InlineData("Wolverhampton Wanderers", "At Wolverhampton")]
    [InlineData("Brighton & Hove Albion", "At Brighton & Hove")]
    [InlineData("West Bromwich Albion", "At West Bromwich")]
    [InlineData("Internacional de Porto Alegre", "At Internacional")]
    [InlineData("", "")]
    public void AClubIsNeverCutInAWord(string club, string said) => Assert.Equal(said, TalksRule.At(club));

    [Fact]
    public void KeyFiguresStayInTheirRoom()
    {
        for (float room = 0; room < 500; room += 4)
            foreach (bool transfer in new[] { false, true })
                if (TalksRule.KeyLines(room, transfer, 12) is > 0 and var n) Assert.True(TalksRule.Keys(n) + TalksRule.Line < room);
    }

    [Theory]
    [InlineData(900f, 507f, "56% played")]
    [InlineData(900f, 900f, "100% played")]
    [InlineData(120f, 90f, "")]          // the season has only begun
    [InlineData(900f, float.NaN, "")]
    [InlineData(900f, float.NegativeInfinity, "")]
    public void PartOfTheMinutes(float most, float minutes, string text) => Assert.Equal(text, TalksRule.Played(TalksRule.Share(minutes, most)));

    // 0.12 to 0.14: a transfer's page was half a second out of sight, waiting for what Outlier itself held back
    [Theory]
    [InlineData(true, false, true, false)]    // held by Outlier
    [InlineData(true, true, true, false)]     // the loan's page, kept dark by Outlier
    [InlineData(true, false, false, true)]    // a card of FM's on its way
    [InlineData(true, true, false, true)]     // one FM took off: a moment
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    public void What_Outlier_holds_back_is_not_waited_for(bool faint, bool off, bool ours, bool waited)
    {
        Assert.Equal(waited, TalksRule.WaitedFor(faint, off, ours, 1, 0.02f));
        Assert.Equal(waited && !off, TalksRule.WaitedFor(faint, off, ours, 30, 0.5f));
    }

    [Theory]
    [InlineData(1, 0.3f, false)]    // one long frame says nothing of FM's cards
    [InlineData(3, 0.05f, false)]
    [InlineData(6, 0.1f, false)]
    [InlineData(7, 0.117f, true)]   // at 60 a second as before
    [InlineData(3, 0.216f, true)]
    public void A_card_FM_took_off_is_waited_for_by_frames_or_by_the_clock(int frames, float since, bool passed) =>
        Assert.Equal(passed, TalksRule.Passed(frames, since));

    // Widths in FM's font as measured in the game, bold at 16 and at 14 (13 for the last)
    private const float Deal = 154f, Promises = 196f, Over14 = 98f, Over13 = 91f;

    [Theory]                                    // the transfer's panel, the contract's, and the contract's at 16:9
    [InlineData("Good Deal", 85f, 389f, 0f)]    // "Deal Assess..." in the test run of 0.48.1: the steps go
    [InlineData("Great Deal", 88f, 389f, 0f)]
    [InlineData("Poor Value", 87f, 389f, 0f)]
    [InlineData("Good Deal", 85f, 448f, 8f)]    // cut too, not seen: small steps
    [InlineData("Great Deal", 88f, 448f, 8f)]
    [InlineData("Great Deal", 88f, 467f, 8f)]
    public void The_heading_is_whole_beside_a_verdict_over_budget(string word, float said, float width, float step)
    {
        var b = TalksRule.Heading("Deal Assessment", word, "Over Budget", true, width);
        Assert.Equal((14f, step), (b.Size, b.Step));
        Assert.True(Deal + TalksRule.HeadGap + (step > 0 ? 5 * b.Step + 4 * b.Gap + b.After : 0) + said + TalksRule.WordGap + Over14 <= width);
    }

    [Fact]
    public void Too_little_data_and_over_budget_fit_in_smaller_letters()
    {
        var b = TalksRule.Heading("Deal Assessment", "Not Enough Data", "Over Budget", false, 389f);
        Assert.Equal((13f, 0f), (b.Size, b.Step));
        Assert.True(Deal + TalksRule.HeadGap + 128f + TalksRule.WordGap + Over13 <= 389f);
    }

    [Theory]                                    // a word alone keeps its steps and its size
    [InlineData("Deal Assessment", "Good Deal", 389f, 16f, 12f)]
    [InlineData("Deal Assessment", "Great Deal", 448f, 16f, 12f)]
    [InlineData("Deal Assessment", "Great Deal", 467f, 16f, 16f)]
    [InlineData("Promises Assessment", "Very Unlikely", 448f, 16f, 12f)]
    public void A_verdict_alone_looks_as_before(string title, string word, float width, float size, float step)
    {
        var b = TalksRule.Heading(title, word, "", true, width);
        Assert.Equal((size, step), (b.Size, b.Step));
        Assert.True((title[0] == 'P' ? Promises : Deal) + TalksRule.HeadGap + 5 * b.Step + 4 * b.Gap + b.After + 115f <= width);
    }

    [Theory]   // a text too wide for its room at 16:9: smaller in quarters, whole, never under 11 (nor larger than it was)
    [InlineData(20f, 20f, 150f, 180f, 20f)]
    [InlineData(20f, 20f, 240f, 181f, 15f)]
    [InlineData(14f, 14f, 195f, 176f, 12.5f)]
    [InlineData(15f, 15f, 420f, 200f, 11f)]
    [InlineData(20f, 15f, 200f, 181f, 13.5f)]    // smaller already, and the room has shrunk
    [InlineData(10f, 10f, 420f, 200f, 10f)]      // a small text stays as it is
    [InlineData(20f, 0f, 240f, 181f, 20f)]
    [InlineData(20f, 20f, 240f, float.NaN, 20f)]
    public void A_long_text_is_written_smaller(float full, float at, float need, float room, float size)
    {
        float s = TalksRule.Smaller(full, at, need, room);
        Assert.Equal(size, s);
        if (s > TalksRule.Least && s < full) Assert.True(need * s / at <= room);
    }

    [Fact]
    public void The_narrow_staff_table_has_higher_rows_and_shorter_words()
    {
        Assert.Equal(TalksRule.Line + TalksRule.Head + TalksRule.Labels + 5 * 40f, TalksRule.Place(5, TalksRule.Tall));
        Assert.Equal(TalksRule.Line + TalksRule.Head + TalksRule.Labels + 5 * 33f, TalksRule.Place(5));
        Assert.Equal(("Keepers", "Youth", "Set pieces"), (TalksRule.Short("Goalkeeping"), TalksRule.Short("Youngsters"), TalksRule.Short("Set pieces")));
    }

    // nine headings, a wage and the longest names beside a picture: the 920 units of the table at 16:9
    [Fact]
    public void A_coachs_table_fits_at_16_9()
    {
        string[] heads = { "Attacking", "Defending", "Fitness", "Goalkeeping", "Possession", "Set pieces", "Tactical", "Technical", "Youngsters" };
        float columns = heads.Sum(h => Sheet.Wide(TalksRule.Short(h), 12.5f) + 10f) + Sheet.Wide("\u00a31.25M", 14f) + 10f;
        float name = 9f + 30f + Sheet.Wide("Albert Stuivenberg", 14f, true);
        Assert.True(columns + name <= 920f, $"{columns} + {name}");
    }
}
