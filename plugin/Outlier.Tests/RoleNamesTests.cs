using System.Linq;
using Xunit;
using static Outlier.RoleNames;

namespace Outlier.Tests;

// The picture of a role: every role has one of its own, and one role never shows another's
public class RoleNamesTests
{
    private const string Free = "AttackMidfielder-FreeRole", Striker = "Attack Midfielder - Second Striker";

    [Fact]
    public void EveryRoleHasAPictureOfItsOwn()
    {
        Assert.Equal(40, All(true).Distinct().Count());
        Assert.Equal(39, All(false).Distinct().Count());
        Assert.All(All(false), n => Assert.StartsWith("OP", n));
    }

    [Theory]
    [InlineData(true, 2199023255552d, Striker)]
    [InlineData(true, 144115188075855872d, "CentralMidfielder-Playmaker")]        // the largest: a double still holds it whole
    [InlineData(true, 1d, "Goalkeeper")]
    [InlineData(false, 2147483648d, "OPAttackingMidfielder-Tracking")]
    [InlineData(false, 35184372088832d, "OPCentreForward-SplittingOutlet")]
    [InlineData(true, 0d, null)]
    [InlineData(true, 3d, null)]
    [InlineData(true, double.NaN, null)]
    [InlineData(true, -1d, null)]
    public void ByFmsNumber(bool with, double role, string name) => Assert.Equal(name, Of(with, role));

    [Theory]
    [InlineData("AttackMidfielder-SecondStriker", "", Striker)]
    [InlineData("", "Second Striker", Striker)]
    [InlineData("", "Zweiter Stürmer", null)]
    [InlineData("", "Defensive Midfielder", "DefensiveMidfielder")]
    [InlineData("", "", null)]
    public void ByWordsWhenTheNumberCantBeRead(string asked, string title, string name) => Assert.Equal(name, Like(true, asked, title));

    [Fact]
    public void WhatFmLoadedForThisRoleIsDrawnAtOnce()
    {
        Assert.Equal(Do.Draw, Next(Free, Free, Free, "AttackMidfielder", false, 0f));
        Assert.Equal(Do.Draw, Next(null, Free, Free, "AttackMidfielder", false, 0f));      // a role not known here: FM's word for it
        Assert.Equal(Do.Draw, Next(Free, Free, Free, Free, false, 0f));                    // back to the same role
        Assert.Equal(Do.Draw, Next(Free, Free, Free, null, false, 0f));                    // the first of the card
    }

    [Theory]
    [InlineData("", Free)]                          // FM has no name for him, and keeps the last picture
    [InlineData(Free, Free)]                        // FM didn't even ask
    [InlineData("AttackMidfielder-SecondStriker", "")]    // a name no picture has
    [InlineData("AttackMidfielder-SecondStriker", Free)]
    public void ARoleFmFindsNoPictureForIsLoadedByOutlierAndNeverShowsTheLastOne(string asked, string loaded)
    {
        Assert.Equal(Do.Wait, Next(Striker, asked, loaded, Free, false, 0.05f));
        Assert.Equal(Do.Load, Next(Striker, asked, loaded, Free, false, 0.2f));
        Assert.Equal(Do.Wait, Next(Striker, Striker, loaded, Free, true, 0.3f));
        Assert.Equal(Do.Draw, Next(Striker, Striker, Striker, Free, true, 0.3f));
        Assert.Equal(Do.Nothing, Next(Striker, Striker, loaded, Free, true, 2f));
    }

    [Fact]
    public void ARoleNobodyKnowsShowsAnEmptyPitch() => Assert.Equal(Do.Nothing, Next(null, Free, Free, Free, false, 2f));

    [Fact]
    public void ARoleInLettersIsFmsOwnOnceItWasSeen()
    {
        Assert.Equal("BCB", RoleNames.Short(16777216)); Assert.Null(RoleNames.Short(0)); Assert.Null(RoleNames.Short(double.NaN)); Assert.Null(RoleNames.Short(3));
        RoleNames.Learn(144115188075855872, "MPL"); Assert.Equal("MPL", RoleNames.Short(144115188075855872)); RoleNames.Learn(double.NaN, "X"); RoleNames.Learn(0, "X");
        foreach (var bit in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 14, 15, 16, 17, 18, 19, 24, 27, 31, 32, 35, 38, 40, 41, 43, 44, 45, 46, 48, 49, 51, 52, 53, 54, 55, 56 }) Assert.NotNull(RoleNames.Short(1L << bit));
    }

    // ---- as FM's screens write them, and what each needs (Find Players)

    private static readonly int[] Places = { 1, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384 };

    [Fact]
    public void EveryRoleOfAPlaceHasANameAndSaysWhatItNeeds()
    {
        foreach (bool with in new[] { true, false })
        {
            var all = Places.SelectMany(m => Here(with, m, 3)).Distinct().ToList(); var names = all.Select(r => Said(with, r)).ToList(); Assert.All(names, n => Assert.NotEqual("", n)); Assert.Equal(names.Count, names.Distinct().Count());
            foreach (int m in Places) { var l = Here(with, m, 3).ToList(); Assert.InRange(l.Count, 3, 9); Assert.Equal(l.Count, l.Distinct().Count()); }
            foreach (long r in all) { var keys = with ? IpRule.Keys(r) : OopRule.Marks(Said(false, r)).Where(x => x.Value == 2).Select(x => x.Key).ToArray(); Assert.True(keys.Length >= 3, $"{Said(with, r)}: {keys.Length}"); Assert.Equal(keys.Length, keys.Distinct().Count()); foreach (string k in keys) Assert.Equal(k, PlayerCols.Like(k)); }
        }
        Assert.Equal("", Said(true, 3)); Assert.Equal("", Said(true, double.NaN)); Assert.Equal("", Said(false, 0)); Assert.Empty(IpRule.Keys(double.NaN)); Assert.Empty(IpRule.Keys(3));
    }

    [Fact]
    public void WideCentreBacksAreOfThree()
    {
        string All(bool with, int mask, int places) => string.Join("|", Here(with, mask, places).Select(r => Said(with, r))); Assert.Contains("Wide Centre-Back", All(true, 16, 3)); Assert.DoesNotContain("Wide Centre-Back", All(true, 16, 2)); Assert.DoesNotContain("Wide Centre-Back", All(false, 16, 2)); Assert.Empty(Here(true, 0, 1));
        foreach (long r in Here(true, 1, 1)) Assert.True(Keeper(true, r)); foreach (long r in Here(false, 1, 1)) Assert.True(Keeper(false, r)); Assert.False(Keeper(true, 2)); Assert.False(Keeper(false, double.NaN));
        // FM's Inside Outlet Winger is the one its picture calls inverting
        Assert.Equal(Number(false, "OPWinger-InvertingOutlet"), OopRule.Number("Inside Outlet Winger"));
    }

    // Without the ball a place can be another position's: an attacking midfielder who drops into midfield defends as a midfielder
    [Fact]
    public void TheRolesGoToThePlaces()
    {
        var f = new Recruiting(); Assert.True(RecruitRule.FromTactic(f, Recruits.Eleven())); var at = f.Of("AMC-L"); IpRule.Put(f, n => n == at ? (1L << 17, 1L << 27) : (0, 0), (with, no) => with && no == 1L << 17 ? new[] { "Passing", "Vision" } : null);
        Assert.Equal(("Advanced Playmaker", "Pressing Central Midfielder"), (at.With[0].Name, at.Without[0].Name)); Assert.True(at.With[0].Own && at.Without[0].Own); Assert.Single(at.With, r => r.Own); Assert.Equal(new[] { "Passing", "Vision" }, at.With[0].Keys); Assert.Contains(at.Without, r => r.Name == "Central Midfielder"); Assert.DoesNotContain(at.Without, r => r.Name.Contains("Attacking"));
        Assert.Equal(at.With.Count, at.With.Select(r => r.Mask).Distinct().Count()); Assert.DoesNotContain(f.Of("ST").With, r => r.Own); Assert.NotEmpty(f.Of("ST").With); Assert.Contains(f.Of("DC-L").Without, r => r.Name == "Covering Wide Centre-Back");
    }
}
