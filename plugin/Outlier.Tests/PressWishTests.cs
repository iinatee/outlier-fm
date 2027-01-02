using System.Collections.Generic;
using Xunit;

namespace Outlier.Tests;

// A press on a button of ours before FM has made its own for it (PressWish.cs, FmButton.Then)
public class PressWishTests
{
    private sealed class Button { public int Looks, TakesAt = 99; public bool Up = true; }
    private static bool Waits(PressWish<Button> w, float now, List<Button> lost) => w.Waits(now, b => b.Up, b => { if (++b.Looks >= b.TakesAt) w.Off(); }, lost.Add);

    // The page stands still while a press waits. Nothing but the wait itself asks the button to go on then, and without that FM's would never be there
    [Fact]
    public void The_button_goes_on_being_made_while_a_press_waits_for_it()
    {
        var w = new PressWish<Button>(); var b = new Button { TakesAt = 3 }; var lost = new List<Button>(); Assert.False(Waits(w, 1f, lost)); w.Make(b, 1f); Assert.True(w.Is(b)); Assert.False(w.Is(new Button())); Assert.False(w.Is(null));
        Assert.True(Waits(w, 1.00f, lost)); Assert.True(Waits(w, 1.00f, lost)); Assert.Equal(1, b.Looks);      // asked more than once in a frame: looked at once
        Assert.True(Waits(w, 1.02f, lost)); Assert.False(Waits(w, 1.04f, lost)); Assert.Equal(3, b.Looks); Assert.False(w.Any); Assert.Empty(lost);
    }

    [Fact]
    public void A_press_waits_for_a_moment_only()
    {
        var w = new PressWish<Button>(); var b = new Button(); var lost = new List<Button>(); w.Make(b, 1f); Assert.True(Waits(w, 1f + PressWish<Button>.For - 0.01f, lost)); Assert.False(Waits(w, 1f + PressWish<Button>.For, lost)); Assert.Equal(new[] { b }, lost); Assert.False(Waits(w, 3f, lost)); Assert.Single(lost);
        // its button is gone, or FM says that it can't be pressed
        w.Make(b, 5f); b.Up = false; Assert.False(Waits(w, 5.1f, lost)); Assert.Equal(2, lost.Count); Assert.False(w.Any);
    }
}
