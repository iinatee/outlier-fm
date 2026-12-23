using System;
using Outlier;
using Xunit;

public class CrashRuleTests
{
    [Fact] public void A_session_that_closed_blames_nothing() => Assert.Null(CrashRule.Suspect(true, "recruitdata", "recruitdata", 0.1));
    [Fact] public void The_page_at_work_is_the_suspect() => Assert.Equal("recruitdata", CrashRule.Suspect(false, "recruitdata", "clubpage", 0.1));
    [Fact] public void Then_the_page_made_just_before() => Assert.Equal("recruitdata", CrashRule.Suspect(false, null, "recruitdata", 0.1));
    [Fact] public void Not_a_page_made_long_before() => Assert.Null(CrashRule.Suspect(false, null, "clubpage", 60));
    [Fact] public void Never_a_part_that_is_no_page() => Assert.Null(CrashRule.Suspect(false, "rail", "faces", 0.1));

    // 0.10.22: the data list opened at each start of Player Database, and so did the crash
    [Fact] public void The_next_start_leaves_that_page_to_FM() => Assert.Contains("recruitdata", CrashRule.Off(new[] { "0.10.23\trecruitdata\tx" }, "0.10.23", "recruitdata"));
    [Fact] public void One_old_crash_is_tried_again() => Assert.Empty(CrashRule.Off(new[] { "0.10.23\trecruitdata\tx" }, "0.10.23", null));
    [Fact] public void Two_are_not() => Assert.Contains("recruitdata", CrashRule.Off(new[] { "0.10.23\trecruitdata\tx", "0.10.23\trecruitdata\ty" }, "0.10.23", null));
    [Fact] public void A_new_version_starts_afresh() => Assert.Empty(CrashRule.Off(new[] { "0.10.22\trecruitdata\tx", "0.10.22\trecruitdata\ty" }, "0.10.23", null));
    [Fact] public void Broken_lines_do_no_harm() => Assert.Empty(CrashRule.Off(new[] { "", "\t", "0.10.23", "0.10.23\trail", "0.10.23\trail" }, "0.10.23", null));
}
