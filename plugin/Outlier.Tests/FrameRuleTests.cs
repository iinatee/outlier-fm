using System;
using System.IO;
using System.Linq;
using Outlier;
using Xunit;

public class FrameRuleTests
{
    [Theory]
    [InlineData(180, 180.0, 1, 180)] [InlineData(60, 180.0, 3, 60)] [InlineData(90, 180.0, 2, 90)] [InlineData(90, 144.0, 0, 90)] [InlineData(120, 180.0, 0, 120)] [InlineData(144, 180.0, 0, 144)]
    [InlineData(180, 179.96, 1, 180)] [InlineData(60, 179.96, 3, 60)] [InlineData(60, 59.94, 1, 60)] [InlineData(180, 60.0, 1, 60)]
    [InlineData(120, 240.0, 2, 120)] [InlineData(60, 240.0, 4, 60)] [InlineData(180, 144.0, 1, 144)] [InlineData(60, 144.0, 0, 60)]
    [InlineData(60, 360.0, 0, 60)] [InlineData(180, 0.0, 0, 180)] [InlineData(120, double.NaN, 0, 120)]
    public void A_rate_goes_with_the_monitor_where_it_can(int rate, double monitor, int vsync, int target) =>
        Assert.Equal((vsync, target), FrameRule.Plan(rate, monitor));

    [Fact]
    public void Something_always_holds_the_game_back()
    {
        foreach (int rate in new[] { 60, 90, 120, 144, 180 }) foreach (double hz in new[] { 0, 50, 59.94, 60, 75, 100, 120, 144, 165, 180, 240, 360 }) foreach (bool sync in new[] { true, false })
        {
            var (v, t) = FrameRule.Plan(rate, hz, sync);
            Assert.InRange(t, 24, rate); Assert.InRange(v, 0, sync ? 4 : 0);
        }
    }

    private static (int Beats, float Took, float Longest) Run(int fps, float seconds, Func<int, bool> opened = null)
    {
        var p = new FrameRule.Pace(); int beats = 0; float took = 0, longest = 0;
        for (int i = 0; i < 60; i++) p.Frame(1f / fps, false);
        while (!p.Frame(1f / fps, false)) { }
        for (int i = 0; i < seconds * fps; i++) if (p.Frame(1f / fps, opened?.Invoke(i) ?? false)) { beats++; took += p.Took; longest = Math.Max(longest, p.Took); }
        return (beats, took, longest);
    }

    [Theory]
    [InlineData(30, 30)] [InlineData(50, 50)] [InlineData(60, 60)] [InlineData(120, 60)] [InlineData(144, 60)] [InlineData(165, 60)] [InlineData(180, 60)] [InlineData(240, 60)]
    public void Outlier_works_sixty_times_a_second_at_any_rate(int fps, int beats)
    {
        var (n, took, longest) = Run(fps, 10);
        Assert.InRange(n, beats * 10 - 12, beats * 10 + 12);
        Assert.InRange(took, 9.95f, 10.05f);                                     // no time is lost between two beats
        Assert.True(longest <= Math.Max(1f / 60, 1f / fps) + 1f / fps + 1e-4f, $"{longest * 1000:0.0} ms");
    }

    // With 60 a second nothing is as it was not before, however uneven the frames are
    [Fact]
    public void At_sixty_every_frame_is_a_beat_and_as_long_as_the_frame()
    {
        var p = new FrameRule.Pace(); var r = new Random(1);
        for (int i = 0; i < 5000; i++)
        {
            float dt = i % 97 == 0 ? 0.12f : i % 41 == 0 ? 0.008f : 1f / 60 + (float)(r.NextDouble() - 0.5) * 0.004f;
            Assert.True(p.Frame(dt, false)); Assert.Equal(dt, p.Took);
        }
    }

    [Fact]
    public void A_long_frame_is_followed_by_a_beat_and_so_is_an_opening()
    {
        var p = new FrameRule.Pace(); for (int i = 0; i < 100; i++) p.Frame(1f / 180, false);
        while (!p.Frame(1f / 180, false)) { }
        Assert.True(p.Frame(0.1f, false)); Assert.True(p.Took >= 0.1f);
        Assert.True(p.Frame(1f / 180, true));
        Assert.False(p.Frame(1f / 180, false)); Assert.False(p.Frame(1f / 180, false)); Assert.True(p.Frame(1f / 180, false));
    }

    // A frame counted as one in 60 a second would run out three times as fast at 180
    [Fact]
    public void Frames_are_counted_in_beats_everywhere()
    {
        string dir = Path.Combine(Path.GetDirectoryName(Here())!, "..", "Outlier");
        var own = new[] { "Beat.cs", "FrameRate.cs" };
        Assert.Empty(Directory.GetFiles(dir, "*.cs").Where(f => !own.Contains(Path.GetFileName(f)) && File.ReadAllText(f).Contains("Time.frameCount")).Select(Path.GetFileName));
    }

    // A pop-up that takes FM 100 ms to build is not a third of a second of what moves behind it
    [Fact]
    public void What_moves_goes_on_from_where_it_was_after_a_long_frame()
    {
        var c = new FrameRule.Clock(); for (int i = 0; i < 9; i++) c.Frame(1f / 180);
        Assert.Equal(0.05, c.At, 4); Assert.Equal(1f / 180, c.Step);
        c.Frame(0.4f); Assert.Equal(0.05 + 1 / 30.0, c.At, 4);
        c.Frame(float.NaN); c.Frame(-1); Assert.Equal(0, c.Step); Assert.Equal(0.05 + 1 / 30.0, c.At, 4);
    }
    // The time of day in a float has steps of 2 ms after five hours; a frame at 180 takes 5.6
    [Fact]
    public void Its_steps_are_as_even_after_hours_as_at_the_start()
    {
        var c = new FrameRule.Clock(); for (int i = 0; i < 5 * 3600 * 30; i++) c.Frame(1f / 30);
        double at = c.At; c.Frame(1f / 180); Assert.True(at > 17000); Assert.Equal(1 / 180.0, c.At - at, 6);
    }
    [Fact]
    public void An_uneven_movement_names_its_longest_frame()
    {
        var e = new FrameRule.Even(); Assert.False(e.Frame(true, 0.3f, 9)); Assert.True(e.On);      // the frame before it began
        for (int i = 0; i < 20; i++) e.Frame(true, 1f / 180, 0.1);
        Assert.False(e.Uneven); Assert.True(e.Frame(true, 0.04f, 7)); Assert.False(e.Frame(false, 1f / 180, 0.1));
        Assert.False(e.On); Assert.True(e.Uneven); Assert.Equal(1, e.Long); Assert.Equal(22, e.Frames); Assert.Equal(7, e.Own); Assert.Equal(0.04f, e.Worst);
        e.Frame(true, 0.3f, 9); for (int i = 0; i < 5; i++) e.Frame(true, 1f / 60, 0.1); e.Frame(false, 1f / 60, 0.1); Assert.False(e.Uneven);
    }
    // A step that is only in the frames between two beats is missing in every third frame at 180, and at 60 never comes
    [Fact]
    public void What_has_no_step_of_its_own_in_a_beat_is_moved_in_both()
    {
        string probe = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here())!, "..", "Outlier", "Probe.cs"));
        int between = probe.IndexOf("public static void Between()"), tick = probe.IndexOf("public static void Tick()");
        Assert.True(tick > 0 && between > tick);
        Assert.Contains("        Moves(t);", probe[tick..between]); Assert.Contains("        Moves(t);", probe[between..]);
    }
    // Unity says a press in one frame only, and a beat is every second or third one on a fast screen. And FM's keys must come back whatever Outlier's own work does meanwhile
    [Fact]
    public void Escape_on_a_bookmark_s_menu_is_heard_in_every_frame()
    {
        string dir = Path.Combine(Path.GetDirectoryName(Here())!, "..", "Outlier"), probe = File.ReadAllText(Path.Combine(dir, "Probe.cs")), marks = File.ReadAllText(Path.Combine(dir, "Marks.cs"));
        Assert.Contains("Marks.Hears();", probe[probe.IndexOf("public static void Between()")..]);
        string step = marks[marks.IndexOf("private static void Step(float now)")..]; Assert.InRange(step.IndexOf("Hears();"), 1, step.IndexOf("if (!Rail.Beside)"));
    }
    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string f = "") => f;
}
