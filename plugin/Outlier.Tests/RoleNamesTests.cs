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
}
