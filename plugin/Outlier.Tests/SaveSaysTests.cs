using System;
using Outlier;
using Xunit;
using Rec = Outlier.SaveSays.Rec;

namespace Outlier.Tests;

public class SaveSaysTests
{
    private static readonly Rec Roda = new(3, 1), RodaTeam = new(24, 2), Groningen = new(3, 3), GroningenTeam = new(24, 4), Person = new(1, 5);
    private static string Say(bool you, Rec club, Rec contractClub, Rec team, Rec contractTeam, string gender) =>
        SaveSays.Manager(you, club, contractClub, team, contractTeam, RodaTeam, gender, "1", Array.Empty<string>());

    [Fact]
    public void AsItShouldBe()
    {
        Assert.Equal("you: club club 1 (contract club 1), team team 2 (contract team 2), gender '0', job '1'; fine", Say(true, Roda, Roda, RodaTeam, RodaTeam, "0"));
        Assert.EndsWith("; fine", Say(false, Groningen, Groningen, GroningenTeam, GroningenTeam, "0 Male"));
        Assert.EndsWith("; fine", Say(false, Rec.None, Rec.None, Rec.None, Rec.None, "1"));      // out of work
    }

    // What 0.10.16 to 0.10.22 wrote, were it in the save
    [Fact]
    public void WhatWasWritten()
    {
        Assert.EndsWith("LOOKS WRONG: the club is no club, gender 2 is no one's", Say(true, Person, Roda, RodaTeam, RodaTeam, "2"));
        Assert.EndsWith("LOOKS WRONG: the team is yours, not theirs", Say(false, Groningen, Groningen, RodaTeam, GroningenTeam, "0"));
        Assert.EndsWith("LOOKS WRONG: the club is not the contract's", Say(false, Roda, Groningen, GroningenTeam, GroningenTeam, "0"));
    }

    private static string Loaded(Rec club, Rec team, string gender, params string[] silent) => SaveSays.Load(club, Roda, team, RodaTeam, RodaTeam, gender, "1", silent);

    [Fact]
    public void TheVerdictAfterALoad()
    {
        Assert.Equal("you: club club 1 (contract club 1), team team 2 (contract team 2), gender '0', job '1'; all as expected", Loaded(Roda, RodaTeam, "0"));
        Assert.EndsWith("NOT AS EXPECTED: no club, though the contract is with one", Loaded(Rec.None, RodaTeam, "0"));
        Assert.EndsWith("NOT AS EXPECTED: the club is no club, gender 2 is no one's, the team is not the one you manage", Loaded(Person, GroningenTeam, "2"));
        // not answered is not known, never fine
        Assert.EndsWith("; NOT KNOWN: no answer to Gender", Loaded(Roda, RodaTeam, "", "Gender"));
        Assert.DoesNotContain("as expected", Loaded(Roda, RodaTeam, "", "Gender"));
    }

    [Fact]
    public void NoAnswerIsNotFine() =>
        Assert.EndsWith("; not answered: Gender", SaveSays.Manager(true, Roda, Roda, RodaTeam, RodaTeam, RodaTeam, "", "1", new[] { "Gender" }));
}
