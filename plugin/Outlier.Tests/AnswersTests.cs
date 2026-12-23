using Outlier;
using Xunit;

public class AnswersTests
{
    private const float F = 1 / 60f;

    private static Answers Page(string name, int rows, params string[] kinds)
    {
        var a = new Answers(name);
        for (int i = 0; i < rows; i++) foreach (var k in kinds) a.Sent(k);
        return a;
    }

    [Fact]
    public void Settles_the_moment_everything_is_in()
    {
        Answers.Forget();
        var a = Page("p", 2, "Name");
        Assert.False(a.Settled(0, true, 3));
        a.In("Name"); a.In("Name");
        Assert.True(a.Settled(F, true, 3));
    }

    // his 0.10.14 log: 19 player types, one kind of figure FM never sent, 3 s waited
    [Fact]
    public void A_figure_FM_never_sends_costs_a_few_frames_not_the_cap()
    {
        Answers.Forget();
        var a = Page("p", 19, "Name", "Total", "Never");
        float t = 0;
        Assert.False(a.Settled(t, true, 3));
        for (int i = 0; i < 19; i++) { a.In("Name"); a.In("Total"); }
        while (!a.Settled(t += F, true, 3)) { }
        Assert.InRange(t, 0.05f, 0.12f);
        Assert.Equal("Never 0 of 19", a.Missing());

        // the next time it isn't waited for at all
        var b = Page("p", 19, "Name", "Total", "Never");
        for (int i = 0; i < 19; i++) { b.In("Name"); if (i < 18) b.In("Total"); }
        Assert.False(b.Settled(0, true, 3));
        b.In("Total");
        Assert.True(b.Settled(F, true, 3));
    }

    [Fact]
    public void A_figure_that_comes_after_all_is_waited_for_again()
    {
        Answers.Forget();
        var a = Page("p", 2, "Name", "Late");
        a.In("Name"); a.In("Name");
        for (float t = 0; !a.Settled(t, true, 3); t += F) { }
        a.In("Late");
        var b = Page("p", 2, "Name", "Late");
        b.In("Name"); b.In("Name");
        Assert.False(b.Settled(0, true, 3));
    }

    [Fact]
    public void Without_what_it_needs_the_page_waits_to_the_cap()
    {
        Answers.Forget();
        var a = Page("p", 3, "Name", "Age");
        a.In("Age");
        float t = 0;
        while (!a.Settled(t, false, 3)) t += F;
        Assert.InRange(t, 2.95f, 3.1f);
    }

    [Fact]
    public void Nothing_in_yet_is_not_quiet()
    {
        Answers.Forget();
        var a = Page("p", 3, "Name");
        for (float t = 0; t < 1f; t += F) Assert.False(a.Settled(t, true, 3));
    }

    // FM built something in between: one long frame is one look
    [Fact]
    public void A_long_frame_is_not_a_silence()
    {
        Answers.Forget();
        var a = Page("p", 2, "Name", "Age");
        a.In("Name");
        Assert.False(a.Settled(0, true, 3));
        Assert.False(a.Settled(0.4f, true, 3));
        a.In("Name");
        Assert.False(a.Settled(0.8f, true, 3));
        Assert.False(a.Settled(0.8f + F, true, 3));
    }

    [Fact]
    public void Pages_learn_apart()
    {
        Answers.Forget();
        var a = Page("p", 1, "Name", "X");
        a.In("Name");
        for (float t = 0; !a.Settled(t, true, 3); t += F) { }
        var b = Page("q", 1, "Name", "X");
        b.In("Name");
        Assert.False(b.Settled(0, true, 3));
    }

    [Fact]
    public void Still_waits_for_quiet_and_starts_again_on_a_change()
    {
        var s = new Still();
        float t = 0; int n = 0;
        while (!s.Look(1, t += F)) n++;
        Assert.InRange(n, 3, 7);
        Assert.False(s.Look(2, t += F));
        Assert.False(s.Look(2, t += 0.5f));
        s.Clear();
        Assert.False(s.Look(2, t += F));
    }

    // his 0.12.0 log, 23 Dec 04:49:56: what FM left out in a reading that isn't kept is waited for the next time
    [Fact]
    public void What_a_reading_that_is_not_kept_learned_is_forgotten()
    {
        Answers.Forget();
        var known = Page("p", 1, "Name", "Never"); known.In("Name");
        for (float t = 0; !known.Settled(t, true, 3); t += F) { }
        var a = Page("p", 1, "Name", "Never", "Attributes", "Milestones"); a.In("Name");
        for (float t = 0; !a.Settled(t, true, 3); t += F) { }
        Assert.Equal((3, 2), a.Of(new[] { "Name", "Attributes", "Milestones", "Not asked" }));
        a.Unlearn();
        var b = Page("p", 1, "Name", "Never", "Attributes", "Milestones"); b.In("Name"); b.In("Attributes");
        Assert.False(b.Settled(0, true, 3));
        b.In("Milestones");
        Assert.True(b.Settled(F, true, 3));   // "Never" was known before, and still is
    }
}
