using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Outlier;
using Xunit;
using static Outlier.CrashRule;

public class CrashRuleTests
{
    // what FM logs when a fault in its own C++ part ends it, and an error of the kind it logs in sound sessions
    [Theory]
    [InlineData(true, false, "", true)]
    [InlineData(false, true, "SI.Core.NativeExceptionHandler:HandleNativeException(String)\nSI.Core.NativeExceptionHandler:Tick()", true)]
    [InlineData(false, true, "SI.Core.DynamicRef:Load()", false)]
    [InlineData(false, true, null, false)]
    [InlineData(false, false, "SI.Core.NativeExceptionHandler:Start()", false)]
    public void What_can_close_FM(bool exception, bool error, string where, bool can) => Assert.Equal(can, CanClose(exception, error, where));

    [Fact] public void A_session_that_closed_blames_nothing() => Assert.Null(Suspect(Closed, "recruitdata", "recruitdata", 0.1));

    // 0.10.23: FM's own error box closes the game in the ordinary way; it is looked at like any other end
    [Theory] [InlineData(Gone)] [InlineData(Error)]
    public void Any_other_end_is_looked_at(int end)
    {
        Assert.Equal("recruitdata", Suspect(end, "recruitdata", "clubpage", 0.1));   // the one at work
        Assert.Equal("recruitdata", Suspect(end, null, "recruitdata", 0.1));         // the page put up just before
        Assert.Null(Suspect(end, null, "clubpage", 60));                             // not one put up long before
        Assert.Null(Suspect(end, null, "faces", 0.1));                               // only pages are put up
        Assert.Null(Suspect(end, null, null, 0));
        Assert.Equal("hover", Suspect(end, "hover", "clubpage", 0.1));               // no page, but it was at work
        Assert.Null(Suspect(end, "match", null, 0));                                 // the rest stands on it
        Assert.Equal("clubpage", Suspect(end, "match", "clubpage", 0.1));
    }

    // 0.10.22: the data list opened at each start of Player Database, and so did the crash
    [Fact] public void The_next_start_leaves_that_page_to_FM() => Assert.Contains("recruitdata", Off(new[] { "0.10.23\trecruitdata\tx" }, "0.10.23", "recruitdata"));
    [Fact] public void One_old_crash_is_tried_again() => Assert.Empty(Off(new[] { "0.10.23\trecruitdata\tx" }, "0.10.23", null));
    [Fact] public void Two_are_not() => Assert.Contains("recruitdata", Off(new[] { "0.10.23\trecruitdata\tx", "0.10.23\trecruitdata\ty" }, "0.10.23", null));
    [Fact] public void A_new_version_starts_afresh() => Assert.Empty(Off(new[] { "0.10.22\trecruitdata\tx", "0.10.22\trecruitdata\ty" }, "0.10.23", null));
    [Fact] public void A_part_that_is_no_page_goes_after_the_second_crash_in_it()
    {
        Assert.Empty(Off(new[] { "0.11.0\thover\tx" }, "0.11.0", "hover"));
        Assert.Equal(new[] { "hover" }, Off(new[] { "0.11.0\thover\tx", "0.11.0\thover\ty" }, "0.11.0", "hover"));
    }
    [Fact] public void Broken_lines_do_no_harm() => Assert.Empty(Off(new[] { "", "\t", "\t\t", "0.10.23", "0.10.23\t", "0.10.23\t", "0.10.23\tmatch", "0.10.23\tmatch" }, "0.10.23", null));

    private static string PathOf(string file)
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "plugin", "Outlier"))) d = d.Parent;
        return Path.Combine(d.FullName, "plugin", "Outlier", file);
    }
    private static string Code(string file) => File.ReadAllText(PathOf(file));

    // A page put off must take its view with it, or the view's hooks still hide FM's page and nothing is drawn in its place; each
    // page must say when it is put up; and the names must be those the parts run under.
    [Fact] public void Every_page_has_a_view_that_goes_with_it_and_says_when_it_is_put_up()
    {
        var views = Regex.Matches(Code("Settings.cs"), @"^        new\(""\w+"", "".*$", RegexOptions.Multiline).Select(m => m.Value).ToList();
        Assert.True(views.Count > 25);
        string code = string.Join("\n", Directory.GetFiles(Path.GetDirectoryName(PathOf("Settings.cs")), "*.cs").Select(File.ReadAllText)), ticks = Code("Probe.cs");
        foreach (var page in Pages)
        {
            Assert.True(views.Any(v => Regex.IsMatch(v, $@"[,=] ""{page}""")), page + " has no view");
            Assert.Contains($"Run(\"{page}\"", ticks);
            Assert.True(code.Contains($"BlackBox.Made(\"{page}\")") || Regex.IsMatch(code, $@"(new|new ClubStage)\(""olr-[a-z-]+""( \+ key)?, ""{page}"""), page + " never says that it is put up");
        }
        foreach (var core in Core) Assert.True(ticks.Contains($"\"{core}\"") , core + " is no part");
    }
}
