using Outlier;
using Xunit;

namespace Outlier.Tests;

public class DateRuleTests
{
    // 0.46.1: Fri 13 to Fri 20, about 7 s a day under FM's card; Home read at 21 s, on the Tuesday
    [Fact]
    public void Home_read_in_the_middle_of_a_holiday_is_old_once_it_stops()
    {
        var r = new DateRule(); r.Heard(0, "13", "13", false); r.Went(1);
        string read = "";
        for (int d = 1; d <= 7; d++) { r.Heard(1 + d * 5, $"{13 + d}", $"{13 + d}", true); if (d == 4) read = r.Date; }
        Assert.Equal("17", read);
        Assert.False(r.Old(read, 36.5f, false));       // it may go on
        Assert.True(r.Old(read, 37.1f, false));
        Assert.False(r.Old(read, 38, true)); Assert.True(r.Old(read, 41.1f, true));   // FM's card never said to be gone
        Assert.False(r.Old(r.Date, 50, false)); Assert.False(r.Old("", 50, false));
        Assert.False(r.Behind(50, false));             // the card was up: nothing else was read
    }

    [Fact]
    public void Days_without_a_card_are_told_once()
    {
        var r = new DateRule(); r.Heard(0, "13", "13", false); r.Went(1);
        r.Heard(10, "14", "14", false); r.Heard(12, "15", "15", false);
        Assert.False(r.Behind(12.5f, false)); Assert.True(r.Behind(13.1f, false)); Assert.False(r.Behind(20, false));
    }

    [Fact]
    public void An_ordinary_Continue_and_a_match_tell_nothing_twice()
    {
        var r = new DateRule(); r.Heard(0, "13a", "13", false);
        r.Heard(10, "14", "14", false); r.Went(10.4f);                    // it moved before the card was there
        r.Heard(12, "15", "15", true); r.Card(13); r.Heard(13.2f, "16", "16", false);   // told as the card goes
        Assert.False(r.Behind(30, false));
        r.Heard(40, "16b", "16", false); Assert.False(r.Behind(50, false));             // a match: hours, not days
        Assert.True(r.Old("16", 50, false));
        r.Forget(); r.Heard(60, "1", "1", false); Assert.False(r.Behind(70, false));     // another save
    }
}
