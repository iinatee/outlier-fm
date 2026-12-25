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
    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string f = "") => f;
}
