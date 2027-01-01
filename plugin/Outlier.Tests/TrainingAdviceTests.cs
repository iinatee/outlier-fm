using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using Xunit.Abstractions;

public class TrainingAdviceTests
{
    private readonly ITestOutputHelper _o; public TrainingAdviceTests(ITestOutputHelper o) => _o = o;
    private static readonly string[] Names = { "Passing Style", "Build Up", "Chance Creation", "In Possession Shape", "Pressing Trap", "Line of Engagement", "Pressing Intensity", "Out Of Possession Shape" };
    private static readonly (int, string)[] Others = { (102, "Final Third"), (104, "Defensive Positioning"), (201, "Attacking Ball Work"), (300, "Rest"), (301, "Recovery"), (302, "Light Conditioning"), (304, "Heavy Conditioning") };
    // Seven days, a session's number or "m" for a match in each place
    private static TrainFacts Week(string days, double[] now, double[] then = null, bool edit = true)
    {
        var f = new TrainFacts { AdviceIn = true }; var k = new TrainKind { In = true }; k.All.AddRange(Names.Select((n, i) => new TrainSession { Type = i, Name = n })); k.All.AddRange(Others.Select(o => new TrainSession { Type = o.Item1, Name = o.Item2 })); f.Kinds.Add(k);
        TrainingRule.Match(f.Tactic.Areas, k.All); foreach (var a in f.Tactic.Areas) { a.Now = new() { Hi = now[a.Type] }; if (then != null) a.Then = new() { Hi = then[a.Type] }; }
        var w = new TrainWeek { Start = (2026, 8, 10), Edit = true }; f.Weeks.Add(w); var from = new DateTime(2026, 8, 10);
        w.Days = days.Split('|').Select((s, i) => { var d = from.AddDays(i); return new TrainDay { In = true, Date = (d.Year, d.Month, d.Day), Today = i == 0, Slots = s.Split(' ').Select((q, n) => q == "m" ? new TrainSlot { Index = n, Type = 500, Opp = new Named("Ajax") } : new TrainSlot { Index = n, Type = int.Parse(q), Name = k.All.First(x => x.Type == int.Parse(q)).Name, Edit = edit }).ToArray() }; }).ToArray(); return f;
    }
    private static readonly double[] Mixed = { 8, 7, 7, 8, 3, 7, 5, 7 };

    [Fact]
    public void TheWeakestAreaGetsASessionInPlaceOfOneTheWeekCanSpare()
    {
        var f = Week("0 201 300|0 201 300|0 102 300|1 104 300|m 300 300|301 300 300|300 300 300", Mixed); var a = TrainAdviceRule.Of(f, f.Weeks[0]); foreach (var x in a) _o.WriteLine(x.Text + "  " + x.Act);
        Assert.Equal("Pressing Trap is your weakest area at 3/10 and isn't trained this week. Train it in place of Monday's Passing Style.", a[0].Text); Assert.Equal("take:20260810:0:4", a[0].Act); Assert.StartsWith("Pressing Intensity is one of your weaker areas at 5/10", a[1].Text);
        Assert.NotEqual(a[0].Act.Split(':')[1] + a[0].Act.Split(':')[2], a[1].Act.Split(':')[1] + a[1].Act.Split(':')[2]); Assert.Equal(2, a.Count); Assert.All(a, x => Assert.True(x.Ours && x.KindIn && !x.Good));
        // pressed: the week holds it, and the line is gone
        var p = a[0].Act.Split(':'); var c = TrainingRule.Put(f.Weeks, p[1] + ":" + p[2], int.Parse(p[3]), "Pressing Trap"); Assert.Single(c); TrainingRule.Guess(f.Weeks, c); Assert.DoesNotContain(TrainAdviceRule.Of(f, f.Weeks[0]), x => x.Text.StartsWith("Pressing Trap"));
    }

    [Fact]
    public void AMatchIsPreparedForAndRecoveredFrom()
    {
        var all = Enumerable.Repeat(8.0, 8).ToArray(); var f = Week("0 1 300|4 5 300|2 304 300|m 300 300|201 3 300|300 300 300|300 300 300", all); var a = TrainAdviceRule.Of(f, f.Weeks[0]); foreach (var x in a) _o.WriteLine(x.Text + "  " + x.Act);
        Assert.Contains(a, x => x.Text == "Heavy Conditioning on Wednesday leaves tired legs for the match on Thursday. Put Light Conditioning in its place." && x.Act == "take:20260812:1:302");
        Assert.Contains(a, x => x.Text.StartsWith("Friday has no recovery after the match on Thursday. Put Recovery in place of Friday's ")); Assert.Contains(a, x => x.Text.StartsWith("Nothing prepares the team for Ajax on Thursday."));
        var g = Week("0 1 300|4 5 300|2 104 300|m 300 300|301 300 300|300 300 300|300 300 300", all); var good = Assert.Single(TrainAdviceRule.Of(g, g.Weeks[0])); Assert.True(good.Good); Assert.Equal("Passing Style, your weakest area at 8/10, gets 1 session this week.", good.Text);
    }

    [Fact]
    public void WhatFallsIsSaidAndALockedWeekOffersNoPress()
    {
        var now = new double[] { 8, 8, 8, 8, 8, 8, 8, 8 }; var then = (double[])now.Clone(); then[5] = 6; var f = Week("0 201 300|1 2 300|3 4 300|6 7 300|300 300 300|300 300 300|300 300 300", now, then); Assert.StartsWith("Line of Engagement is projected to fall from 8 to 6/10: it isn't trained this week. Train it in place of ", Assert.Single(TrainAdviceRule.Of(f, f.Weeks[0])).Text);
        // the week's last day: the next one
        var late = Week("0 201 300|1 2 300|3 4 300|6 7 300|300 300 300|300 300 300|300 300 m", Mixed); var on = Week("0 201 300|0 2 300|3 2 300|6 7 300|300 300 300|300 300 300|300 300 300", Mixed).Weeks[0]; on.Start = (2026, 8, 17); foreach (var (d, i) in on.Days.Select((d, i) => (d, i))) { d.Date = (2026, 8, 17 + i); d.Today = false; } foreach (var (d, i) in late.Weeks[0].Days.Select((d, i) => (d, i))) { d.Past = i < 6; d.Today = i == 6; } late.Weeks.Add(on);
        var next = TrainAdviceRule.Of(late, late.Weeks[0]); Assert.StartsWith("Pressing Trap is your weakest area at 3/10 and isn't trained next week. Train it in place of ", next[0].Text); Assert.StartsWith("take:202608", next[0].Act); Assert.Contains(next, q => q.Text.StartsWith("Monday has no recovery after the match on Sunday."));
        f = Week("0 201 300|1 2 300|3 4 300|6 7 300|300 300 300|300 300 300|300 300 300", now, then, false); var x = Assert.Single(TrainAdviceRule.Of(f, f.Weeks[0])); Assert.Equal("", x.Act); Assert.EndsWith("this week.", x.Text); foreach (var d in f.Weeks[0].Days) d.Past = true; Assert.Empty(TrainAdviceRule.Of(f, f.Weeks[0]));
    }

    [Fact]
    public void FmsLinesStayBesideOurs()
    {
        var f = Week("0 201 300|0 201 300|0 102 300|1 104 300|m 300 300|301 300 300|300 300 300", Mixed); var ours = TrainAdviceRule.Of(f, f.Weeks[0]);
        var fms = new List<TrainAdvice> { new() { Text = "Pressing Trap needs work", KindIn = true }, new() { Text = "The week is too hard", KindIn = true }, new() { Text = "Build Up is well covered", KindIn = true, Good = true } };
        Assert.Equal(new[] { fms[1] }.Concat(ours).Append(fms[2]), TrainAdviceRule.Together(fms, ours, f.Tactic.Areas));
    }

    [Theory]
    [InlineData("Covering Centre-Back", "OPCentralDefender-Covering")] [InlineData("Centre-Back", "OPCentralDefender")] [InlineData("Wide Centre-Back", "OPWideCentralDefender")] [InlineData("Pressing Wing-Back", "OPWingBack-Pressing")] [InlineData("Screening Defensive Midfielder", "OPDefensiveMidfielder-Screener")]
    [InlineData("Wide Covering Defensive Midfielder", "OPDefensiveMidfielder-WideCover")] [InlineData("Attacking Midfielder", "OPAttackingMidfielder")] [InlineData("Central Outlet Attacking Midfielder", "OPAttackingMidfielder-CentralOutlet")] [InlineData("Tracking Centre Forward", "OPCentreForward-Tracker")] [InlineData("Central Outlet Centre Forward", "OPCentreForward - CentralOutlet")]
    [InlineData("Wide Outlet Winger", "OPWinger-WideOutlet")] [InlineData("Inverting Outlet Winger", "OPWinger-InvertingOutlet")] [InlineData("Line-Holding Keeper", "OPGoalkeeper-LineHolding")] [InlineData("Sweeper Keeper", "OPGoalkeeper-Sweeper")] [InlineData("Goalkeeper", "OPGoalkeeper")] [InlineData("Stopping Wide Centre-Back", "OPWideCentralDefender-Stopper")] [InlineData("Wide Midfielder", "OPWideMidfielder")]
    public void ARoleWithoutTheBallHasFmsNumberAndItsAttributes(string role, string picture)
    {
        Assert.Equal(picture, RoleNames.Of(false, OopRule.Number(role))); var m = OopRule.Marks(role); Assert.InRange(m.Values.Count(v => v == 2), 3, 10); Assert.InRange(m.Values.Count(v => v == 1), 3, 10);
    }
    [Fact]
    public void EveryRoleWithoutTheBallIsReachedAndEveryAttributeIsOneOfFms()
    {
        string[] starts = { "", "Stopping ", "Covering ", "Pressing ", "Holding ", "Dropping ", "Screening ", "Wide Covering ", "Tracking ", "Central Outlet ", "Splitting Outlet ", "Inverting Outlet ", "Wide Outlet ", "Line-Holding ", "Sweeper " }, ends = { "Goalkeeper", "Centre-Back", "Wide Centre-Back", "Full-Back", "Wing-Back", "Defensive Midfielder", "Central Midfielder", "Attacking Midfielder", "Wide Midfielder", "Winger", "Centre Forward" };
        var got = starts.SelectMany(s => ends.Select(e => RoleNames.Of(false, OopRule.Number(s + e)))).ToHashSet(); Assert.DoesNotContain(null, got); Assert.Empty(RoleNames.All(false).Except(got));
        foreach (string a in starts.SelectMany(s => ends.SelectMany(e => OopRule.Marks(s + e).Keys)).Distinct()) Assert.Equal(a, PlayerCols.Like(a), ignoreCase: true); Assert.Equal(0, OopRule.Number("None")); Assert.Empty(OopRule.Marks("None")); Assert.Empty(OopRule.Marks(""));
    }

    [Fact]
    public void NothingIsCutInTheNarrowestColumns()
    {
        string[] starts = { "", "Stopping ", "Covering ", "Pressing ", "Holding ", "Dropping ", "Screening ", "Wide Covering ", "Tracking ", "Central Outlet ", "Splitting Outlet ", "Inverting Outlet ", "Wide Outlet " }, ends = { "Centre-Back", "Full-Back", "Wing-Back", "Defensive Midfielder", "Central Midfielder", "Attacking Midfielder", "Wide Midfielder", "Winger", "Centre Forward" };
        ListCol Col(string k) => TrainingPeople.OfIndividual.All.First(c => c.Key == k); float oop = Col("oop").Least - 32, focus = Col("focus").Least - 32;
        bool bad = false; foreach (string r in starts.SelectMany(s => ends.Where(e => s == "" || OopRule.Number(s + e) != OopRule.Number(e)).Select(e => s + e))) { string s = TrainingRule.Role(r, q => Sheet.Wide(q, 11) <= oop); if (Sheet.Wide(s, 11) > oop) _o.WriteLine($"{s} {Sheet.Wide(s, 11)} of {oop}"); bad |= Sheet.Wide(s, 11) > oop; } Assert.False(bad);
        foreach (string s in new[] { "Defensive Positioning", "Agility and Balance", "Attacking Movement", "Individual Focus" }) Assert.True(Sheet.Wide(s, 11) <= focus, $"{s} {Sheet.Wide(s, 11)} of {focus}");
        Assert.Equal("Right", PlayerCols.Foot("Right-Footed")); Assert.Equal("Either", PlayerCols.Foot("Either Footed")); Assert.Equal("Both feet", PlayerCols.Foot("Both feet")); Assert.Equal("", PlayerCols.Foot(null));
    }

    // The page is drawn again when nothing but what is lit has changed
    [Theory] [InlineData(false)] [InlineData(true)]
    public void AnotherRolesAttributesMakeAnotherPanel(bool oop)
    {
        TrainFacts F(int mark) { var f = new TrainFacts { MenIn = true }; var m = new TrainMan { P = new Named("A. Man"), Id = "a", Role = "Winger", Oop = "Winger", Position = "M (R)", DetailIn = true }; m.Attrs.Add(new TrainAttrs { Name = "Technical", All = { new TrainAttr { Name = "Crossing", Value = 12, Mark = oop ? 0 : mark, Oop = oop ? mark : 0 }, new TrainAttr { Name = "Marking", Value = 9, Mark = 2, Oop = 2 } } }); f.Men.Add(m); return f; }
        string Panel(int mark) => string.Join("\n", TrainingPeople.Individual(F(mark), new TrainLook { Man = "a", Oop = oop }, 2030, 867).Kids.Select(BxMend.Sign)); Assert.NotEqual(Panel(0), Panel(2)); Assert.NotEqual(Panel(1), Panel(2)); Assert.Equal(Panel(2), Panel(2));
    }
}
