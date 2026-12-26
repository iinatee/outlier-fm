using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using Plan = Outlier.StaffDutiesPlan;

namespace Outlier.Tests;

public class StaffDutiesTests
{
    private static readonly string[] Names = { "Al Ba", "Sokratis Papastathopoulos-Hudson", "Teo Lind", "Aleksandar Oxlade-Chamberlain", "Kim Ode" };
    private static readonly string[] Jobs = { "Manager", "Technical Director", "Under 21s Goalkeeping Coach", "Head Performance Analyst", "Scout" };
    private static Duty D(int who, string name = "Hiring and Firing the Under 21s Assistant Manager", bool? can = true, string about = "Finds suitable Head of Youth Development candidates, brings them to the club and evaluates their performance.") =>
        new() { Name = name, About = about, Who = new Named(Names[who]) { Ref = "x" }, You = who == 0, Can = can };

    private static Plan.Look Look(int areas = 9, int groups = 6, string chosen = Plan.Everyone)
    {
        var l = new Plan.Look { Chosen = chosen };
        for (int a = 0; a < areas; a++)
        {
            var area = new DutyArea { Name = a % 2 == 0 ? "Transfers & Contracts" : "Set Pieces" }; l.Areas.Add(area);
            for (int g = 0; g < groups; g++) area.Groups.Add(new DutyGroup { Name = g % 2 == 0 ? "First Team Staff Recruitment and Contracts" : "Takers", All = Enumerable.Range(0, 1 + (a + g) % 5).Select(i => D((a + g + i) % 5, $"Hiring and Firing the Under 21s Assistant Manager {a} {g} {i}", i != 2)).ToList() });
        }
        for (int i = 0; i < 5; i++) l.Staff.Add(new DutyPerson { P = new Named(Names[i]) { Ref = "x" }, Job = Jobs[i], You = i == 0, Count = l.Areas.Sum(x => x.All.Count(d => d.Who.Name == Names[i])) });
        return l;
    }

    // Nothing outside its box (but what scrolls), no line of words wider than its room
    private static void Inside(Bx b, string at)
    {
        foreach (var k in b.Kids ?? new())
        {
            Assert.True(k.X >= -2.01f && k.Y >= -2.01f && k.X + k.W <= b.W + 2.5f && (b.Scrolls || k.Y + k.H <= b.H + 2.5f), $"{at}: {k.Text ?? k.Key ?? "a box"} at {k.X:0},{k.Y:0} {k.W:0}x{k.H:0} in {b.W:0}x{b.H:0}");
            if (!string.IsNullOrEmpty(k.Text) && !k.Wrap) Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) * (k.Narrow ? 0.81f : 1) <= k.W + 1.5f, $"{at}: \"{k.Text}\" {Sheet.Wide(k.Text, k.Size, k.Bold)} in {k.W}");
            Inside(k, at);
        }
    }

    public static IEnumerable<object[]> Rooms() => new[] { (2027f, 863f), (2027f, 819f), (1900f, 700f), (1700f, 640f) }.Select(r => new object[] { r.Item1, r.Item2 });

    [Theory, MemberData(nameof(Rooms))]
    public void NothingIsCut(float w, float h)
    {
        foreach (int areas in new[] { 9, 7, 2 }) foreach (int groups in new[] { 2, 6, 9 })
        {
            Inside(Plan.Page(Look(areas, groups), w, h), $"everyone {areas}/{groups} {w}x{h}");
            for (int i = 0; i < 5; i++) Inside(Plan.Page(Look(areas, groups, Plan.KeyOf(Names[i], "")), w, h), $"{Names[i]} {areas}/{groups} {w}x{h}");
        }
    }

    [Fact]
    public void EveryResponsibilityOfOneIsThereOnceWithItsButton()
    {
        for (int i = 0; i < 5; i++)
        {
            var l = Look(chosen: Plan.KeyOf(Names[i], "")); var changes = new Dictionary<string, (Duty Duty, Plan.Spot At)>(); var page = Plan.Page(l, 2027, 819, changes);
            var all = l.Areas.SelectMany(a => a.All).Where(d => d.Who.Name == Names[i]).ToList(); Assert.Equal(all.Count(d => d.Can == true), changes.Count); Assert.Equal(changes.Count, changes.Values.Select(c => c.Duty).Distinct().Count());
            // the place told for FM's list is where the button stands
            var hold = page.Kids.Single(k => k.Key == "boxes"); foreach (var (act, c) in changes)
            {
                (float X, float Y)? at = null; void Look2(Bx b, float x, float y) { foreach (var k in b.Kids ?? new()) { float e = b.Edge != null ? 1 : 0; if (k.Do == act) at = (x + e + k.X, y + e + k.Y); Look2(k, x + e + k.X, y + e + k.Y); } }
                Look2(hold, 0, 0); Assert.NotNull(at); Assert.Equal(c.At.X, at.Value.X, 0.1f); Assert.Equal(c.At.Y, at.Value.Y, 0.1f);
            }
        }
    }

    [Fact]
    public void WhoHasAGroup()
    {
        var g = new DutyGroup { All = { D(2), D(0), D(2) } }; Assert.Equal("You 1, Teo Lind 2", Plan.Who(g, 300, 13.5f)); Assert.Equal("You", Plan.Who(new() { All = { D(0), D(0) } }, 300, 13.5f));
        Assert.Equal("You 1, 2 others 3", Plan.Who(new() { All = { D(2), D(0), D(2), D(4) } }, 300, 13.5f)); Assert.True(Sheet.Wide(Plan.Who(new() { All = { D(1), D(3) } }, 160, 13.5f), 13.5f) <= 160);
    }

    [Fact]
    public void OpensOnEveryoneAndOnYouWhereTheAreasAreNotKnown()
    {
        Assert.Equal("sel:" + Plan.Everyone, Plan.Page(Look(), 2027, 819).Pick);
        var l = Look(1); Assert.Equal("sel:" + Plan.KeyOf(Names[0], ""), Plan.Page(l, 2027, 819).Pick);
        l = Look(chosen: "gone|nobody"); Assert.Equal("sel:" + Plan.KeyOf(Names[0], ""), Plan.Page(l, 2027, 819).Pick);
    }

    [Fact]
    public void GroupsInTwoColumns()
    {
        var (x, y, high) = Plan.Stack(new float[] { 100, 300, 50, 80 }, 2, 400); Assert.Equal(new float[] { 0, 412, 0, 0 }, x); Assert.Equal(new float[] { 0, 0, 112, 174 }, y); Assert.Equal(300, high);
    }

    // Two of one person's that read the same: no Change on either, as FM's row for it can't be told from the other's. The same words with someone else don't matter
    [Theory, InlineData("", "", 1), InlineData("", "Finds players.", 1), InlineData("Finds players.", "Finds players.", 1), InlineData("Finds players.", "Finds staff.", 3)]
    public void OnesThatReadTheSameHaveNoChange(string first, string second, int buttons)
    {
        var l = new Plan.Look { Chosen = Plan.KeyOf(Names[1], "") }; l.Staff.Add(new DutyPerson { P = new Named(Names[1]) { Ref = "x" }, Job = Jobs[1], Count = 3 });
        l.Areas.Add(new DutyArea { Name = "Staff", Groups = { new DutyGroup { Name = "One", All = { D(1, "Contracts", about: first), D(1, "Interviews"), D(2, "Interviews") } } } });
        l.Areas.Add(new DutyArea { Name = "Board", Groups = { new DutyGroup { Name = "Two", All = { D(1, "Contracts", about: second) } } } });
        var changes = new Dictionary<string, (Duty Duty, Plan.Spot At)>(); var page = Plan.Page(l, 1700, 640, changes); Inside(page, "alike");
        Assert.Equal(buttons, changes.Count); Assert.Contains(changes.Values, c => c.Duty.Name == "Interviews");
        int Told(Bx b) => (b.Text == "See Delegation" ? 1 : 0) + (b.Kids ?? new()).Sum(Told); Assert.Equal(3 - buttons, Told(page));
    }

    // FM's row shows the club's name as a link: what stands in it is still the same responsibility (0.35: never found, and FM's page came)
    [Theory, InlineData("Finalising player sales for <link=\"1\"><style=\"x\">Roda JC Kerkrade</style></link>", true), InlineData("Finalising player sales for \u0001BAAA\u0002Roda JC Kerkrade\u0001", true),
        InlineData("Finalising player sales for  Roda JC Kerkrade ", true), InlineData("Finalising player sales for <b>Roda JC Kerkrade B</b>", false), InlineData("Roda JC Kerkrade", false), InlineData("", false)]
    public void ARowOfFmsIsKnownByItsWords(string shown, bool same) => Assert.Equal(same, Plan.Same(shown, "Finalising player sales for Roda JC Kerkrade"));

    [Fact]
    public void OneWhoseRowWasNotFoundPointsToDelegation()
    {
        var l = Look(chosen: Plan.KeyOf(Names[1], "")); string lost = l.Areas.SelectMany(a => a.All).First(d => d.Who.Name == Names[1]).Name; l.Lost.Add(lost); var changes = new Dictionary<string, (Duty Duty, Plan.Spot At)>(); Inside(Plan.Page(l, 2027, 819, changes), "lost");
        Assert.NotEmpty(changes); Assert.DoesNotContain(changes.Values, c => c.Duty.Name == lost);
    }

    [Fact]
    public void TwoOfOneNameAreToldApartByTheirNumber()
    {
        var a = new DutyArea { Groups = { new DutyGroup { All = { new Duty { Who = new("Al Ba"), No = "1.4" }, new Duty { Who = new("Al Ba"), No = "1.9" } } } } }; var one = new DutyPerson { P = new("Al Ba"), No = "1.4" }; var two = new DutyPerson { P = new("Al Ba"), No = "1.9" };
        Plan.Tell(new() { a }, new() { one, two }); var d = a.All.ToList(); Assert.Equal(one.Key, d[0].Key); Assert.Equal(two.Key, d[1].Key); Assert.NotEqual(one.Key, two.Key);
        Plan.Tell(new() { a }, new() { one }); Assert.Equal(d[0].Key, one.Key); Assert.Equal(d[1].Key, one.Key);
    }

    // 0.36: "Changes don't take immediate affect": the answers that came after a change are told from those before it, and the same ones aren't drawn again
    [Fact]
    public void AChangeOfHandsIsSeen()
    {
        var was = Look(); var now = Look(); Assert.Equal(Plan.Says(was.Areas, was.Staff), Plan.Says(now.Areas, now.Staff));
        var d = now.Areas.SelectMany(a => a.All).First(x => x.You); d.You = false; d.Who = new Named(Names[4]) { Ref = "x" }; Assert.NotEqual(Plan.Says(was.Areas, was.Staff), Plan.Says(now.Areas, now.Staff));
        // from one of the staff to another FM's two totals stay as they are, and it is still seen
        was = Look(); now = Look(); now.Areas.SelectMany(a => a.All).First(x => x.Who.Name == Names[2]).Who = new Named(Names[4]) { Ref = "x" }; Assert.NotEqual(Plan.Says(was.Areas, was.Staff), Plan.Says(now.Areas, now.Staff));
    }

    // Both sides end where they end in Delegation, whoever is chosen: Undo to Confirm have their room at the right and nothing moves
    [Theory, MemberData(nameof(Rooms))]
    public void NothingMovesWhenAnotherIsChosen(float w, float h)
    {
        foreach (string who in new[] { Plan.Everyone }.Concat(Names.Select(n => Plan.KeyOf(n, ""))))
        {
            var page = Plan.Page(Look(chosen: who), w, h); var staff = page.Kids.Single(k => k.Key == "staff"); Assert.Equal(h, staff.H); Assert.Equal(Plan.Left, staff.W);
            foreach (var k in page.Kids.Where(k => k != staff)) Assert.True(k.X >= Plan.Left + Plan.Gap && k.Y + k.H <= h - Plan.Foot + 0.5f, $"{who}: {k.Key} ends at {k.Y + k.H} of {h}");
        }
    }

    // A name FM draws in one line has room for one, where the guess took it for two (0.36: holes under half of the names)
    [Fact]
    public void LinesGoByFmsOwnWidth()
    {
        const string name = "Initiating player signings for Roda"; float guess = Sheet.Wide(name, 14, true); var l = new Plan.Look(); Assert.Equal(2, Plan.Lines(l, name, guess - 5, 14, true));
        l.Measured = (_, _) => guess * 0.92f; Assert.Equal(1, Plan.Lines(l, name, guess - 5, 14, true)); l.Measured = (_, _) => guess * 1.1f; Assert.Equal(2, Plan.Lines(l, name, guess + 5, 14, true));
        l.Measured = (_, _) => float.NaN; Assert.Equal(2, Plan.Lines(l, name, guess - 5, 14, true));
    }

    // Nathan 26 Dec, on 0.37: "Responsibilities that change shouldn't be moved off the screen until it is closed"
    [Fact]
    public void OneThatIsGivenAwayKeepsItsPlaceUntilThePageIsClosed()
    {
        Plan.Look At(Plan.Kept kept, Action<Duty> change = null, int without = -1)
        {
            var l = Look(chosen: Plan.KeyOf(Names[1], "")); if (change != null) change(l.Areas.SelectMany(a => a.All).First(d => d.Who.Name == Names[1])); for (int i = 0; i < 5; i++) l.Staff[i].No = "1." + i;
            if (without >= 0) l.Staff.RemoveAt(without); foreach (var p in l.Staff) p.Count = l.Areas.Sum(a => a.All.Count(d => d.Who.Name == p.P.Name)); kept.Take(l.Areas, l.Staff); l.Kept = kept; return l;
        }
        (List<(string, float, float)> Buttons, List<string> Words, List<string> Staff) Drawn(Plan.Look l)
        {
            var changes = new Dictionary<string, (Duty Duty, Plan.Spot At)>(); var page = Plan.Page(l, 2027, 819, changes); Inside(page, "kept"); var words = new List<string>(); void All(Bx b) { if (b.Text != null) words.Add(b.Text); foreach (var k in b.Kids ?? new()) All(k); } All(page);
            return (changes.Values.Select(c => (c.Duty.Name, c.At.X, c.At.Y)).ToList(), words, page.Kids.Single(k => k.Key == "staff").Kids.Single(k => k.Sig == "staff").Kids.Select(k => k.Do).ToList());
        }
        var kept = new Plan.Kept(); var was = Drawn(At(kept)); int had = Look().Areas.Sum(x => x.All.Count(d => d.Who.Name == Names[1])), pressed = was.Buttons.Count; Assert.DoesNotContain(was.Words, w => w.StartsWith("Now with"));
        var now = Drawn(At(kept, d => d.Who = new Named(Names[4]) { Ref = "x" })); Assert.Equal(was.Buttons, now.Buttons); Assert.Equal(was.Staff, now.Staff); Assert.Single(now.Words, w => w == "Now with " + Names[4]); Assert.Contains(now.Words, w => w.StartsWith($"{had - 1} responsibilities"));
        // given back: as it was
        Assert.DoesNotContain(Drawn(At(kept)).Words, w => w.StartsWith("Now with"));
        // one FM no longer names stays, after FM's own, and in the place it had on the page
        var gone = At(kept, without: 3); Assert.Equal(Names[3], gone.Staff[^1].P.Name); Assert.Null(gone.Staff[^1].Tag); Assert.Equal(was.Staff, Drawn(gone).Staff);
        // the page opened anew
        Assert.Equal(pressed - 1, Drawn(At(new Plan.Kept(), d => d.Who = new Named(Names[4]) { Ref = "x" })).Buttons.Count);
    }

    // FM's hover icon beside everyone but you (FM has no such card for the human manager); the word over the table is gone ("Responsibilities doesn't need repeating")
    [Fact]
    public void StaffHaveFmsHoverIcon()
    {
        var page = Plan.Page(Look(chosen: Plan.KeyOf(Names[2], "")), 2027, 819); var icons = new List<Bx>(); void All(Bx b) { if (b.Icon != null) icons.Add(b); Assert.NotEqual("Responsibilities", b.Text); foreach (var k in b.Kids ?? new()) All(k); } All(page);
        Assert.Equal(5, icons.Count); Assert.All(icons, i => Assert.True(i.Icon.Staff && i.Icon.Name != Names[0] && i.Tip.Count == 1));
    }
}
