using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Opposition Instructions while a match is on: the page at any size and with any side, where FM's list opens, how their men and FM's advice are told
// apart, and what is said of whom
public class MatchOppoTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2258f, 788f }, new object[] { 2230f, 760f }, new object[] { 2240f, 730f }, new object[] { MatchOppoPlan.MinW, MatchOppoPlan.NeedH }, new object[] { 2600f, 940f }, new object[] { 2200f, 970f } };

    [Theory, MemberData(nameof(Sizes))]
    public void ThePageIsSound(float w, float h)
    {
        Assert.True(MatchOppoPlan.Fits(w, h)); foreach (var (name, f) in MatchOpposition.All()) { var page = MatchOppoPlan.Build(f, w, h); Assert.Equal(MatchOppoPlan.Parts.Length, page.Kids.Count); Sound.Page($"{name} {w}x{h}", page); }
    }

    [Theory, MemberData(nameof(Sizes))]
    public void FmsListOpensAtTheFieldThatWasPressed(float w, float h)
    {
        foreach (var f in new[] { MatchOpposition.Full(), MatchOpposition.Long() })
        {
            var page = MatchOppoPlan.Build(f, w, h);
            Assert.All(f.Men.Where(m => m.Gone), m => Assert.Null(MatchOppoPlan.FieldAt(f, m, 0, w, h)));
            foreach (var m in f.Men.Where(m => !m.Gone)) for (int k = 0; k < 4; k++)
            {
                var (b, x, y) = Sound.Where(page, q => q.Do == $"set:{f.Men.IndexOf(m)}:{k}"); var at = MatchOppoPlan.FieldAt(f, m, k, w, h); Assert.NotNull(at);
                Assert.True(Math.Abs(at.Value.X - 1 - x) < 0.6f && Math.Abs(at.Value.Y - 1 - y) < 0.6f && at.Value.W == b.W && at.Value.H == b.H, $"{m.Says} {k}: {at} and {x},{y} {b.W}x{b.H}");
            }
        }
    }

    [Theory, MemberData(nameof(Sizes))]
    public void NobodyStandsOnAnotherOnThePitch(float w, float h)
    {
        foreach (var s in new[] { "GK DR DC DC DL DM DM AMR AMC AML ST", "GK DC DC DC WBR WBL DM MC MC ST ST", "GK DR DC DC DC DL MC MC AMR AML ST", "GK DR DC DC DL MR MC MC ML ST ST", "GK DR DC DC DL DM MC MC AMR AML ST", "GK DC DC DC WBR WBL DM MC MC AMC ST" })
        {
            var f = MatchOpposition.Full(); var l = s.Split(' '); int i = 0; foreach (var m in f.On.ToList()) m.M.Pos = m.Pos = Spots.Mask(l[i++]);
            var page = MatchOppoPlan.Part(f, "pitch", w, h); var pitch = page.Kids.First(k => k.H > 300); var men = pitch.Kids.Where(k => k.Do?.StartsWith("man:") == true).ToList(); Assert.Equal(11, men.Count);
            foreach (var a in men)
            {
                Assert.True(a.X >= 0 && a.Y >= 0 && a.X + a.W <= pitch.W && a.Y + a.H <= pitch.H + 1, $"{s} {w}x{h}: {a.X},{a.Y} {a.W}x{a.H} in {pitch.W}x{pitch.H}");
                foreach (var b in men) if (a != b) Assert.True(a.X + a.W <= b.X + 1 || b.X + b.W <= a.X + 1 || a.Y + a.H <= b.Y + 3 || b.Y + b.H <= a.Y + 3, $"{s} {w}x{h}: {a.X:0},{a.Y:0} {a.W:0} and {b.X:0},{b.Y:0} {b.W:0}");
            }
        }
    }

    [Theory, MemberData(nameof(Sizes))]
    public void TheAdviceIsAllAboveItsButtons(float w, float h)
    {
        foreach (var (name, f) in MatchOpposition.All())
        {
            var t = MatchOppoPlan.Part(f, "tips", w, h); float from = t.H - 92; Assert.Contains(Sound.All(t), k => k.Text == "Clear all instructions");
            foreach (var k in t.Kids.Where(k => k.Y < from - 1)) Assert.True(k.Y + k.H <= from, $"{name} {w}x{h}: \"{k.Text ?? k.Do}\" to {k.Y + k.H}, the buttons from {from}");
        }
    }

    [Theory]
    [InlineData("We'd do our chances the world of good by never triggering a press when the ball is played to Joachim Andersen.", "Never press Andersen on the ball.")]
    [InlineData("Showing Alex Scott onto his weaker side would limit the threat he poses considerably.", "Show Andersen onto the weaker foot.")]
    [InlineData("Showing him onto his left foot would help.", "Show Andersen onto the left foot.")]
    [InlineData("Triggering a press when the ball goes to him would unsettle them.", "Press Andersen on the ball.")]
    [InlineData("Tackling Grischa Pr\u00f6mel hard could unsettle him.", "Tackle Andersen hard.")]
    [InlineData("We should mark him tightly.", "Mark Andersen tightly.")]
    [InlineData("We should not mark him tightly.", null)]                        // it isn't said shorter where it could turn into its opposite
    [InlineData("Press him, but don't tackle him hard.", null)]
    [InlineData("There's no harm in triggering a press on him.", null)]
    [InlineData("Montrer Andersen sur son pied gauche.", null)]
    public void FmsAdviceIsSaidShorterOnlyWhereItIsPlain(string said, string shorter) => Assert.Equal(shorter ?? said, OppoRule.Short(said, "Andersen"));

    [Fact]
    public void AdviceOfWhichFmGaveOnlyTheNameIsStillASentence()
    {
        Assert.Equal("Thiago Helguera is a danger. Mark him.", NowRule.Linked("\u0001player/7\u0002Thiago Helguera\u0001 is a danger. Mark him.")); Assert.Equal("Press him.", NowRule.Linked("Press him.")); Assert.Equal("Mark A and B.", NowRule.Linked("Mark \u0001x\u0002A\u0001 and \u0001y\u0002B\u0001."));
        var f = MatchOpposition.Full(); var man = f.Men.First(m => m.Says == "Sallai"); Assert.Equal("An instruction for Sallai.", OppoRule.Told(new OppoTip { Man = man, P = man.P, Said = "Sallai" })); Assert.Equal("Press Sallai on the ball.", OppoRule.Told(new OppoTip { Man = man, P = man.P, Said = "Triggering a press when the ball goes to him would unsettle them." }));
    }

    [Fact]
    public void AdviceThatWasTakenStaysInItsPlaceWithATick()
    {
        var f = MatchOpposition.Full(); f.Tips.Clear(); OppoTip T(string who, string said, bool off = false) => new() { Said = said, Rec = f.Men.First(m => m.Says == who).Rec, Off = off };
        void Now(params OppoTip[] l) { OppoRule.Merge(f.Tips, l.ToList()); OppoRule.Match(f); }
        Now(T("Hartman", "a"), T("Sallai", "b"), T("Henrichs", "c")); Assert.Equal(3, OppoRule.Open(f)); Assert.False(f.Tips[0].Done);
        // FM drops the first, for whom something is set now, and marks the second as taken without anything set
        Now(T("Sallai", "b", true), T("Henrichs", "c")); Assert.Equal(new[] { "a", "b", "c" }, f.Tips.Select(t => t.Said)); Assert.True(f.Tips[0].Done); Assert.False(f.Tips[1].Done); Assert.Equal(2, OppoRule.Open(f));
        // set by hand on the page: said to be done only once FM or this page says so
        f.Men.First(m => m.Says == "Sallai").Set[3] = 1; Assert.True(f.Tips[1].Done);
        // cleared: what FM doesn't list any more goes
        foreach (var m in f.Men) for (int k = 0; k < 4; k++) m.Set[k] = 0; Now(T("Henrichs", "c")); Assert.Equal(new[] { "c" }, f.Tips.Select(t => t.Said));
    }

    [Fact]
    public void TheirMenAreFoundByFmsNumberOfThem()
    {
        var f = MatchOpposition.Full(); Assert.Equal(11, f.On.Count()); Assert.Equal(8, f.Bench.Count()); var off = f.On.First(m => m.Says == "Dovbyk"); var on = f.Bench.First(m => m.Says == "Muniz"); var s = f.Match.Away;
        s.Men.Remove(off.M); s.Rest.Add(off.M); off.M.Off = 70; s.Rest.Remove(on.M); s.Men.Add(on.M); on.M.On = 70; on.M.Pos = off.M.Pos; OppoRule.Match(f);
        Assert.True(on.On); Assert.True(off.Gone); Assert.Equal(11, f.On.Count()); Assert.DoesNotContain(off, f.Bench); Assert.Equal(Spots.Mask("ST"), OppoRule.Pos(on));
        // the match says nothing yet: whoever has a place in FM's table
        var g = MatchOpposition.Full(); g.Match = new NowFacts(); OppoRule.Match(g); Assert.Equal(11, g.On.Count()); Assert.All(g.Men, m => Assert.Null(m.M));
    }

    [Fact]
    public void WhatStandsOutIsWhatTheFiguresBesideHimDontSay()
    {
        var f = MatchOpposition.Full(); var o = OppoRule.Stands(f); List<string> S(string who) => o.GetValueOrDefault(f.Men.First(m => m.Says == who)) ?? new();
        Assert.Contains("Scored", S("Ramazani")); Assert.Contains("Most xG", S("Ramazani")); Assert.StartsWith("Booked", S("Pr\u00f6mel")[0]); Assert.Equal("On since 61'", S("Dovbyk")[0]); Assert.All(o.Values, l => Assert.InRange(l.Count, 1, 2));
        Assert.Equal("Scored, most xG", OppoRule.Said(new() { "Scored", "Most xG" }, 200, 14)); Assert.Equal("Scored", OppoRule.Said(new() { "Scored", "Most xG" }, 60, 14)); Assert.Equal("", OppoRule.Said(null, 200, 14));
        f.Match.Minute = 5; Assert.DoesNotContain(OppoRule.Stands(f).Values.SelectMany(x => x), s => s.StartsWith("Most") || s.StartsWith("Lowest"));
    }

    [Fact]
    public void WhatWaitsIsCountedFromWhatWasSetBefore()
    {
        var f = MatchOpposition.Full(); Assert.Equal(("", ""), OppoRule.Waiting(f)); f.Still = OppoRule.Now(f); f.Waits = true; Assert.Equal("Changes waiting", OppoRule.Waiting(f).Count);
        string who = f.Men[1].Says; f.Men[1].Set[0] = 2; Assert.Equal(("1 change waiting", who + ": tight marking Always"), OppoRule.Waiting(f)); f.Men[2].Set[1] = 0; f.Men[3].Set[2] = 1; var (count, said) = OppoRule.Waiting(f);
        Assert.Equal("3 changes waiting", count); Assert.StartsWith($"{who}: tight marking Always; {f.Men[2].Says}: pressing not set; {f.Men[3].Says}: tackling ", said);
        f.Men[1].Set[1] = 2; Assert.StartsWith($"{who}: tight marking Always, pressing Always; {f.Men[2].Says}: ", OppoRule.Waiting(f).Who);   // his name once
        // every field of every man changed: as many as the bar has room for, and how many more
        foreach (var m in f.Men) for (int k = 0; k < 4; k++) m.Set[k] = f.Still[(m.Rec, k)] == 1 ? 2 : 1; (count, said) = OppoRule.Waiting(f); Assert.Equal($"{f.Men.Count * 4} changes waiting", count); Assert.Matches(@" and \d+ more$", said); Assert.True(Sheet.Wide(said, 14) <= 1300);
    }

    // FM's numbers: 1 is "never" for marking and pressing, 2 "easy" for tackling. The word on the pitch mustn't say the opposite
    [Theory, InlineData(0, 1, "No mark", true), InlineData(0, 2, "Mark", false), InlineData(1, 1, "No press", true), InlineData(1, 2, "Press", false), InlineData(2, 2, "Ease off", true), InlineData(2, 3, "Tackle", false), InlineData(3, 1, "Foot", false)]
    public void TheWordOnThePitchSaysWhatIsSet(int kind, int set, string word, bool against) { var m = new OppoMan(); m.Set[kind] = set; Assert.Equal((word, against), OppoRule.Tag(m, kind)); }

    // The run of 0.21.4: a choice FM had taken still said "Not set" four minutes later. Whichever of FM's two says something new counts
    [Fact]
    public void AChoiceIsShownAsSoonAsFmsOwnFieldHasIt()
    {
        var m = new OppoMan { Rec = 5 }; var c = new OppoCells(); for (int k = 0; k < 4; k++) m.Hear(k, 0); var no = new[] { 0, 0, 0, 0 }; var one = new[] { 2, 0, 0, 0 };
        Assert.False(c.Settled(1, 5, no)); Assert.True(c.Settled(1, 5, no)); for (int k = 0; k < 4; k++) Assert.False(c.Heard(m, k, 0, true));
        Assert.False(c.Settled(1, 5, one)); Assert.True(c.Settled(1, 5, one)); Assert.True(c.Heard(m, 0, 2, false)); Assert.Equal(2, m.Set[0]);
        Assert.False(m.Hear(0, 0)); Assert.Equal(2, m.Set[0]);                   // FM's row still says what was set before: not news
        Assert.False(c.Heard(m, 0, 2, false)); Assert.True(c.Heard(m, 0, 0, false)); Assert.Equal(0, m.Set[0]);                                                                            // Undo
        Assert.True(m.Hear(0, 1)); Assert.Equal(1, m.Set[0]); Assert.False(c.Heard(m, 0, 0, false)); Assert.Equal(1, m.Set[0]);                                                           // the advice, by the row first
    }
    // FM's list comes again, made anew: what has been chosen meanwhile stays, what its row says anew counts
    [Fact]
    public void AChoiceOutlivesFmsListComingAgain()
    {
        var was = new OppoMan { Rec = 5 }; for (int k = 0; k < 4; k++) was.Hear(k, 0); was.Set[0] = 2;
        var now = new OppoMan { Rec = 5 }; now.Hear(0, 0); now.Hear(1, 1); now.After(was); Assert.Equal(new[] { 2, 1, 0, 0 }, now.Set);
    }
    [Fact]
    public void AFieldThatSaysOtherThanFmsRowsIsNotBelieved()
    {
        var c = new OppoCells(); var a = new OppoMan { Rec = 1 }; var b = new OppoMan { Rec = 2 }; foreach (var m in new[] { a, b }) for (int k = 0; k < 4; k++) m.Hear(k, 0);
        Assert.False(c.Heard(a, 0, 7, true)); Assert.False(c.Believed(0)); Assert.True(c.Believed(1)); Assert.False(c.Heard(a, 0, 8, false)); Assert.Equal(0, a.Set[0]);
        Assert.True(c.Heard(b, 1, 2, false)); Assert.Equal(2, b.Set[1]);         // a row first seen after a press: what it holds is the choice
        Assert.False(c.Settled(3, 1, new[] { 0, 0, 0, 0 })); Assert.False(c.Settled(3, 2, new[] { 0, 0, 0, 0 }));                                                                         // the row has gone to another man
    }

    // Team News, the run of 0.21.4: "Done, as advised" for what had been set before
    [Theory, InlineData("Add opposition instruction for Eze Onuoha: Always mark tightly", 0, 2, true), InlineData("Add opposition instruction for Eze Onuoha: Always mark tightly", 0, 0, false), InlineData("Add opposition instruction for Eze Onuoha: Always mark tightly", 0, -1, null),
        InlineData("Tackling Eze Onuoha hard could unsettle him.", 2, 3, true), InlineData("Tackling Eze Onuoha hard could unsettle him.", 2, 2, false), InlineData("Showing Eze Onuoha onto his weaker side would limit him.", 3, 3, true), InlineData("Go more direct against them", 0, 2, null)]
    public void WhetherAnAdviceIsFollowedIsReadFromWhatIsSet(string said, int kind, int set, bool? follows)
    {
        var v = new[] { 0, 0, 0, 0 }; v[kind] = set; Assert.Equal(follows, OppoRule.Follows(said, new[] { ("Eze Onuoha", v), ("Matej Strika", new[] { 2, 2, 3, 3 }) }));
    }
}
