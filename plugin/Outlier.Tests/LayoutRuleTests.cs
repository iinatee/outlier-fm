using System.Linq;
using Outlier;
using Xunit;

namespace Outlier.Tests;

public class LayoutRuleTests
{
    [Theory]
    [InlineData("frontpage", 1)]
    [InlineData(" FM ", 0)]     // his choice in 0.18, taken off the panel for 0.19: "you can remove the old versions"
    [InlineData(" FrontPage ", 1)]
    [InlineData("matchday", 0)]
    [InlineData("something else", 0)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void ReadsTheFilesWord(string s, int i) => Assert.Equal(i, LayoutRule.Home.Read(s));

    [Fact]
    public void WhatIsWrittenIsReadBack()
    {
        foreach (var c in new[] { LayoutRule.Home, LayoutRule.Continue })
        {
            Assert.Equal(c.Words.Length, c.Names.Length); Assert.Equal(c.Words.Length, c.Hints.Length);
            for (int i = 0; i < c.Words.Length; i++) { Assert.Equal(i, c.Read(c.Words[i])); Assert.Contains(c.Words[i], c.About); }
        }
    }

    [Fact]
    public void TheOldTilesGiveWayToTheFullPanel() => Assert.Equal(Look_.Full, LayoutRule.Continue.Read("tiles"));

    [Fact]
    public void EveryPictureStaysInItsFrame()
    {
        foreach (var c in new[] { LayoutRule.Home, LayoutRule.Continue })
            for (int i = 0; i < c.Words.Length; i++)
                Assert.All(LayoutRule.Sketch(c, i), p => Assert.True(p.X >= 0 && p.Y >= 0 && p.X + p.W <= 100 && p.Y + p.H <= 44));
        Assert.Equal(Look_.Count, Enumerable.Range(0, Look_.Count).Select(i => string.Join(";", LayoutRule.Sketch(LayoutRule.Continue, i))).Distinct().Count());
    }
}
