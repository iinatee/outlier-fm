using Outlier;
using Xunit;

namespace Outlier.Tests;

public class SideRuleTests
{
    private const string Fwd = "forwardButton";

    [Theory]
    [InlineData("<Mouse>/forwardButton", true)] [InlineData("/Mouse/forwardButton", true)] [InlineData("<mouse>/ForwardButton", true)]
    [InlineData("<VirtualMouse>/forwardButton", false)] [InlineData("/VirtualMouse/forwardButton", false)] [InlineData("<Mouse>/backButton", false)]
    [InlineData("<Keyboard>/rightArrow", false)] [InlineData("", false)] [InlineData(null, false)]
    public void TheMousesOwnButton(string path, bool on) => Assert.Equal(on, SideRule.On(path, Fwd));

    // FM 27.2.1's own actions, as the owner's log of 0.50.0 lists them with a page open that can be gone back from
    [Fact]
    public void FmsOwnActionsNeverStandInTheWay()
    {
        var fm = new[] { ("Global", "Cancel", "<Keyboard>/leftArrow"), ("Navigation", "Back", "<Mouse>/backButton"), ("Navigation", "Forward", "<Mouse>/forwardButton"), ("Navigation", "Continue", "<Keyboard>/space") };
        foreach (var (map, action, path) in fm) Assert.False(SideRule.Other(map, action) && SideRule.On(path, Fwd));
    }

    [Theory]
    [InlineData("Navigation", "Back", true)] [InlineData("Global", "Continue", true)] [InlineData("Match", "Pause", true)] [InlineData(null, null, true)]
    [InlineData("Navigation", "Continue", false)] [InlineData("navigation", "forward", false)]
    public void SomethingElseOnItIsThePlayers(string map, string action, bool other) => Assert.Equal(other, SideRule.Other(map, action));
}
