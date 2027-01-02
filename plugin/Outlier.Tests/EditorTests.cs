using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

namespace Outlier.Tests;

// The in-game editor's panel: what stands in it, that nothing is cut, and what a line says that FM gives no name
public class EditorTests
{
    private static EdSection S(string name, int lines = -1, params EdSection[] beside) { var s = new EdSection { Name = name, Ref = name, Lines = lines }; s.Beside.AddRange(beside); return s; }
    private static List<EdSection> Club() => new() { S("Details"), S("Finances", -1, S("General"), S("Other Income", 9), S("Debt and Loans", 1)), S("Transfer Clauses", -1, S("Instalments", 0), S("Conditional Fees", 116), S("Sell On Clauses", 4), S("Other Clauses", 0), S("Buy Back Clauses", 2)), S("Affiliated Clubs", 3), S("Relationships", 12) };
    private static List<EdSection> Kits(int parts = 5) => new[] { "Home Kit", "Away Kit", "Third Kit", "Gk Home Kit", "Gk Away Kit", "Gk Third Kit" }.Select(n => { var s = S(n, parts); s.Parts.AddRange(new[] { "Shirt", "Text", "Icon", "Shorts", "Socks", "", "" }.Take(parts)); return s; }).ToList();
    private static List<EdSection> Player() => new[] { "Details", "Fitness", "Injuries", "Bans", "Additional Languages", "Other Nationalities", "Player Traits", "Favourite People", "Favourite Clubs", "Disliked People", "Disliked Clubs", "Relationships" }.Select(n => S(n, 3)).ToList();
    private static List<EdSection> Staff() => new[] { "Key Attributes", "Hidden Attributes", "Staff Roles", "Formations", "Tactical Styles" }.Select(n => S(n)).ToList();

    private static void Inside(Bx b)
    {
        foreach (var k in b.Kids ?? new())
        {
            Assert.True(k.X >= -0.01f && k.Y >= -0.01f && k.X + k.W <= b.W + 0.5f && k.Y + k.H <= b.H + 0.5f, $"{k.Text ?? k.Key} at {k.X:0},{k.Y:0} {k.W:0}x{k.H:0} in {b.W:0}x{b.H:0}");
            if (!string.IsNullOrEmpty(k.Text)) Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) * (k.Narrow ? 0.81f : 1) <= k.W + 1.5f, $"\"{k.Text}\" {Sheet.Wide(k.Text, k.Size, k.Bold)} in {k.W}");
            Inside(k);
        }
    }

    [Theory, InlineData(2034f), InlineData(1623f)]
    public void EverySectionIsInThePanelOnceInFullAndNoneLiesOnAnother(float w)
    {
        foreach (var (all, kits) in new[] { (Club(), false), (Player(), false), (Staff(), false), (Kits(), true), (Kits(7), true) })
        {
            var groups = EditorPlan.Groups(all, kits); var page = EditorPlan.Build(groups, "s0", w); Inside(page); Assert.Equal(EditorPlan.H, page.H); var panel = page.Kids.Single(k => k.Key == "panel");
            var rows = panel.Kids.Where(k => k.Do != null).ToList(); var choices = groups.SelectMany(g => g.All).ToList(); Assert.Equal(choices.Select(c => "open:" + c.Key), rows.Select(r => r.Do)); Assert.Equal(rows.Count, rows.Select(r => r.Do).Distinct().Count());
            for (int i = 0; i < rows.Count; i++) { Assert.Equal(choices[i].Name, rows[i].Kids[0].Text); foreach (var o in rows.Skip(i + 1)) Assert.False(o.X < rows[i].X + rows[i].W && rows[i].X < o.X + o.W && o.Y < rows[i].Y + rows[i].H && rows[i].Y < o.Y + o.H, $"{rows[i].Kids[0].Text} and {o.Kids[0].Text}"); }
        }
    }

    [Fact]
    public void SectionsStandInTheGroupsOfTheDrawing()
    {
        string Say(List<EdSection> all, bool kits = false) => string.Join("; ", EditorPlan.Groups(all, kits).Select(g => $"{g.Name}: {string.Join(", ", g.All.Select(c => c.Name))}"));
        Assert.Equal("Club: Details; Finances: General, Other Income, Debt and Loans; Transfer Clauses: Instalments, Conditional Fees, Sell On Clauses, Other Clauses, Buy Back Clauses; Relations: Affiliated Clubs, Relationships", Say(Club()));
        Assert.Equal("Attributes: All Attributes; Other: Formations, Tactical Styles", Say(Staff()));
        Assert.Equal("Attributes: All Attributes; Career: Player Traits, Trained At; Condition: Fitness, Bans, Injuries", Say(new[] { "Key Attributes", "Hidden Attributes", "Positions", "Player Traits", "Fitness", "Trained At", "Bans", "Injuries" }.Select(n => S(n)).ToList()));
        Assert.StartsWith("Personal: Details, Additional Languages, Other Nationalities; Condition: Fitness, Injuries, Bans; Career: Player Traits; Likes and dislikes: Favourite People", Say(Player()));
        Assert.StartsWith("Home Kit: Shirt, Text, Icon, Shorts, Socks; Away Kit: Shirt", Say(Kits(), true));
        Assert.Equal(3, EditorPlan.Groups(Staff(), false)[0].All[0].Shows.Count); Assert.Equal(EditorPlan.Together, 5);
    }

    [Fact]
    public void WhatWasChosenStaysChosenWhenFmSaysItsSectionsAnew()
    {
        var was = EditorPlan.Groups(Kits(), true); var c = was[2].All[3]; var now = EditorPlan.Groups(Kits(7), true); var again = EditorPlan.Again(was, now, c.Key); Assert.Equal(("Shorts", 3), (again.Name, again.Part)); Assert.Equal("Third Kit", again.Shows[0].Name);
        // the part was removed: the one before it; the kit is gone: none
        Assert.Equal(1, EditorPlan.Again(was, EditorPlan.Groups(Kits(2), true), c.Key).Part); Assert.Null(EditorPlan.Again(was, EditorPlan.Groups(Kits().Take(1).ToList(), true), c.Key)); Assert.Null(EditorPlan.Again(was, now, "s999"));
    }

    [Fact]
    public void ALineWithoutANameSaysWhatFmSaysOfIt()
    {
        var f = new[] { ("Appearances", "20"), ("", "x"), ("Fee", "£500K"), ("More", "1") };
        Assert.Equal("Said", EditorPlan.Words(" Said ", "b", f)); Assert.Equal("b", EditorPlan.Words("", "b", f)); Assert.Equal("Appearances: 20, x, Fee: £500K", EditorPlan.Words("", "FM.UI.EditorFieldReference", f));
        Assert.Equal("Fee: £1", EditorPlan.Words(null, null, new[] { ("Club", "Il2CppSystem.Object"), ("Fee", "£1") })); Assert.Null(EditorPlan.Words("", null, Array.Empty<(string, string)>()));
    }

    [Fact]
    public void TheOpenPageIsTheOneOnTheScreenWhicheverWasAnnounced()
    {
        // 0.58.0 on a club: the panel never came
        int Open(int least, params (int, bool, bool)[] all) => EditorPlan.Open(all.ToList(), least);
        Assert.Equal(1, Open(3, (0, true, false), (3, true, false), (3, false, false))); Assert.Equal(2, Open(1, (0, true, false), (2, false, false), (2, false, false))); Assert.Equal(-1, Open(1, (0, true, false), (0, false, false))); Assert.Equal(-1, Open(1));
        // at first only what shows without a doubt; a tab that was left and kept its size gives way to the open one, and of two that show alike ours stays
        Assert.Equal(-1, Open(3, (2, true, false), (1, true, false))); Assert.Equal(1, Open(1, (1, true, true), (2, true, false))); Assert.Equal(0, Open(1, (2, true, true), (2, true, false)));
    }

    // 0.58.1: the panel came and took itself away after seven looks, as what FM held wasn't the very object it had been given
    [Fact]
    public void ThePanelStaysWhateverFmHolds()
    {
        for (int again = 0; again < 9; again++) { Assert.Equal(EdKeep.Fine, EditorPlan.Keep(EdHeld.It, again)); Assert.Equal(EdKeep.Leave, EditorPlan.Keep(EdHeld.Unknown, again)); }
        Assert.Equal(EdKeep.Back, EditorPlan.Keep(EdHeld.Another, 5)); Assert.Equal(EdKeep.Follow, EditorPlan.Keep(EdHeld.Another, 6)); Assert.Equal(EdKeep.Back, EditorPlan.Keep(EdHeld.Nothing, 0)); Assert.Equal(EdKeep.Leave, EditorPlan.Keep(EdHeld.Nothing, 6));
        string page = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Outlier", "EditorPage.cs")); Assert.DoesNotContain("_box.style.display = StyleKeyword.Null", page); Assert.DoesNotContain("FM keeps showing another section", page);      // (and no empty room is left where the panel was)
    }
}
