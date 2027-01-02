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

    // The owner 26 Dec, on 0.37: "Responsibilities that change shouldn't be moved off the screen until it is closed"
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

    // The owner 26 Dec, on 0.38: "Change works but takes a split second to update - should be instant": the page has it before FM says so, and says the same once FM does
    [Fact]
    public void AChoiceIsOnThePageBeforeFmSaysIt()
    {
        Plan.Look At() { var l = Look(); for (int i = 0; i < 5; i++) { l.Staff[i].No = "1." + i; foreach (var d in l.Areas.SelectMany(a => a.All).Where(d => d.Who.Name == Names[i])) d.No = "1." + i; } return l; }
        foreach (int to in new[] { 0, 3 })
        {
            var l = At(); var d = l.Areas.SelectMany(a => a.All).First(x => x.Who.Name == Names[1]); int had = l.Staff[1].Count, has = l.Staff[to].Count; Plan.Give(d, l.Staff[to], l.Staff);
            Assert.Equal((had - 1, has + 1, to == 0, Names[to]), (l.Staff[1].Count, l.Staff[to].Count, d.You, d.Who.Name));
            var said = At(); var same = said.Areas.SelectMany(a => a.All).First(x => x.Who.Name == Names[1]); same.Who = new Named(Names[to]) { Ref = "x" }; same.No = "1." + to; same.You = to == 0; foreach (var p in said.Staff) p.Count = said.Areas.Sum(a => a.All.Count(x => x.Who.Name == p.P.Name));
            Assert.Equal(Plan.Says(said.Areas, said.Staff), Plan.Says(l.Areas, l.Staff));
        }
        // one who had none, whom FM's list of the staff doesn't have
        var n = At(); var one = n.Areas.SelectMany(a => a.All).First(); Plan.Give(one, new DutyPerson { P = new Named("Newly Come") { Ref = "x" }, No = "1.9" }, n.Staff); Assert.Equal(1, n.Staff.Single(p => p.No == "1.9").Count);
    }

    // The hover icon beside everyone but you, with our own pop-up; none for one FM knows nothing of. The word over the table is gone ("Responsibilities doesn't need repeating")
    [Fact]
    public void StaffHaveAHoverIcon()
    {
        List<Bx> Icons(Plan.Look l) { var icons = new List<Bx>(); void All(Bx b) { if (b.Card != null) icons.Add(b); Assert.NotEqual("Responsibilities", b.Text); foreach (var k in b.Kids ?? new()) All(k); } All(Plan.Page(l, 2027, 819)); return icons; }
        var look = Look(chosen: Plan.KeyOf(Names[2], "")); var asked = new List<string>(); look.Card = p => { asked.Add(p.P.Name); return null; }; var icons = Icons(look);
        Assert.Equal(5, icons.Count); Assert.All(icons, i => { Assert.Null(i.Card()); Assert.NotEqual(Names[0], i.TipTitle); Assert.Null(i.Icon); }); Assert.DoesNotContain(Names[0], asked);
        // from the list at the left it opens beside the list
        Assert.Equal(5, icons.Count(i => i.Aside == Plan.Left + Plan.Gap)); Assert.Equal((356f, 292f), TipRule.Under(60, 300, 16, 22, 1160, 450, 2027, 819, 356)); Assert.Equal((356f, 361f), TipRule.Under(60, 700, 16, 22, 1160, 450, 2027, 819, 356));
        look.Bare = p => p.P.Name == Names[2]; Assert.Equal(3, Icons(look).Count);
    }

    // Staff has a picture of our own (0.38: FM's class for it has none), the others FM's
    [Fact]
    public void EveryAreaHasAnIcon()
    {
        int drawn = 0, fms = 0; void All(Bx b) { if (b.Sig == Plan.StaffIcon && b.Draw != null) drawn++; if (b.Style?.StartsWith("game-concepts-") == true) fms++; Assert.NotEqual(Plan.StaffIcon, b.Style); foreach (var k in b.Kids ?? new()) All(k); }
        All(Plan.Page(Look(), 2027, 819)); Assert.Equal((1, 8), (drawn, fms));
    }

    private static List<ManagerPlan.Attr> Attrs(int n, string name = "Judging Player Potential") => Enumerable.Range(0, n).Select(i => new ManagerPlan.Attr { Name = name, Value = 1 + i % 20, Key = i % 3 == 0 }).ToList();
    private static void Within(Bx b) { foreach (var k in b.Kids ?? new()) { Assert.True(k.X >= 0 && k.Y >= 0 && k.X + k.W <= b.W + 2.5f && k.Y + k.H <= b.H + 2.5f, $"{k.Text ?? "a box"} at {k.X},{k.Y} {k.W}x{k.H} in {b.W}x{b.H}"); if (!string.IsNullOrEmpty(k.Text)) Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) * (k.Narrow ? 0.81f : 0.92f) <= k.W + 1.5f, $"\"{k.Text}\" in {k.W}"); Within(k); } }
    private static StaffFacts Facts(int own, int areas = 5) => new()
    {
        P = new Named("Sokratis Papastathopoulos-Hudson"), Club = new Named("Wolverhampton Wanderers"), Nation = new Named("NED"), Job = "Under 21s Assistant Manager", Age = "54", Born = "12/11/1977", Wage = "\u00a3112.5K p/w", Until = "30 Jun 2035", Reputation = "Continental",
        Badge = "Continental Pro Licence", Personality = "Fairly Professional", Media = "Media-friendly, Outspoken", Formation = "4-2-3-1 DM AM Wide", Style = "Control Possession", Own = Attrs(own), Mental = Attrs(5, "People Management"), Knowledge = Attrs(5), Analysis = Attrs(1, "Analysing Data"), Medical = Attrs(2, "Sports Science"), Tends = Enumerable.Repeat("Uses young players in the first team", 6).ToList(),
        Jobs = Enumerable.Range(1, 9).Select(i => new ManagerPlan.Attr { Name = i == 3 ? "Assistant Manager" : "Head of Youth Development " + i, Value = i }).ToList(), Count = 23, Areas = Enumerable.Range(1, areas).Select(i => ("Transfers & Contracts", i)).ToList()
    };

    [Fact]
    public void ThePopUpFitsWhateverFmGives()
    {
        foreach (int own in new[] { 0, 1, 7, 11, 12 }) foreach (int areas in new[] { 0, 2, 9 })
        {
            var card = StaffCardPlan.Card(Facts(own, areas)); Assert.False(string.IsNullOrEmpty(card.Key)); Assert.Equal(StaffCardPlan.W, card.W); Assert.True(card.H <= 540, $"{card.H}"); Within(card);
        }
        // little known: the card says so where the attributes and the facts would be, and nothing breaks
        var few = StaffCardPlan.Card(new StaffFacts { P = new Named("Al Ba"), Mental = Attrs(5) }); Within(few); var words = new List<string>(); void All(Bx b) { if (b.Text != null) words.Add(b.Text); foreach (var k in b.Kids ?? new()) All(k); } All(few);
        Assert.DoesNotContain(words, w => w.Contains("Until") || w is "PREFERRED JOBS" or "Formation" or "Style" or "()"); Assert.Contains("Not known", words); Assert.Contains("None known", words); Assert.False(new StaffFacts().Any); Assert.True(new StaffFacts { Mental = Attrs(1) }.Any);
    }

    // Staff offers has the card FM's own pages have (0.48.2 had the older one): every attribute at once, the career, and a word where FM knows nothing
    [Fact]
    public void TheWholeCardFitsWhateverFmGives()
    {
        static List<string> Words(Bx b) { var l = new List<string>(); void All(Bx x) { if (x.Text != null) l.Add(x.Text); foreach (var k in x.Kids ?? new()) All(k); } All(b); return l; }
        StaffFacts Whole(int own, int spells, bool none = false)
        {
            var f = Facts(own, 2); f.Whole = true;
            f.Career = Enumerable.Range(1, spells).Select(i => new StaffSpell { Club = "Borussia M\u00f6nchengladbach II", Job = "Head of Youth Development", Years = "2020-2024" }).ToList();
            if (none) foreach (var a in f.Own.Concat(f.Mental).Concat(f.Knowledge).Concat(f.Analysis).Concat(f.Medical)) { a.Value = 0; a.Text = "0"; }
            return f;
        }
        foreach (int own in new[] { 0, 9, 11, 12 }) foreach (int spells in new[] { 0, 1, 4, 12 })
        {
            var card = StaffCardPlan.Card(Whole(own, spells)); Assert.False(string.IsNullOrEmpty(card.Key)); Assert.Equal(StaffCardPlan.W, card.W); Assert.True(card.H <= 540, $"{card.H}"); Within(card);
            var w = Words(card); Assert.Contains("ANALYSIS AND MEDICAL", w); Assert.Contains("CAREER", w); Assert.DoesNotContain("RESPONSIBILITIES", w); Assert.Equal(Math.Min(spells, StaffCardPlan.Spells), w.Count(s => s == "2020-2024")); Assert.Equal(spells == 0, w.Contains("None known")); Assert.Equal(Math.Min(spells, StaffCardPlan.Spells), w.Count(x => x == "Head of Youth Development"));
        }
        var free = Whole(11, 0); free.Club = new Named(); free.Wage = free.Until = "N/A"; free.Media = ""; var said = Words(StaffCardPlan.Card(free)); Assert.Contains("No club", said); Assert.Contains("Not known", said); Assert.DoesNotContain(said, s => s.Contains("N/A"));
        // someone without attributes: who they are and their career
        var d = StaffCardPlan.Card(Whole(11, 4, true)); Within(d); said = Words(d); Assert.True(d.W < StaffCardPlan.W); Assert.Contains("CAREER", said); Assert.DoesNotContain(said, s => s is "0" or "MENTAL" or "PREFERRED JOBS" or "RESPONSIBILITIES");
        // on Responsibilities what they do stands in the career's place, and nothing else differs: every attribute of every kind (the owner 1 Jan 2027, on 0.54)
        said = Words(StaffCardPlan.Card(Facts(11, 2))); Assert.Contains("RESPONSIBILITIES", said); Assert.DoesNotContain("CAREER", said);
        foreach (string s in new[] { "COACHING", "MENTAL", "KNOWLEDGE", "ANALYSIS AND MEDICAL" }) Assert.Contains(s, said);
        Assert.Equal((16, 5, 1, 2), (said.Count(s => s == "Judging Player Potential"), said.Count(s => s == "People Management"), said.Count(s => s == "Analysing Data"), said.Count(s => s == "Sports Science")));
    }

    // The owner 1 Jan 2027, on 0.55: "You should be able to change the staff role the attributes are highlighted for"
    [Fact]
    public void AnotherRoleCanBeLookedAt()
    {
        var kinds = ManagerPlan.Kinds; var f = Facts(11); f.Job = "Under 21s Assistant Manager"; f.Jobs = new() { new() { Name = "Manager", Kind = kinds[0], Value = 20 } };
        foreach (string s in new[] { "Assistant Manager", "Head of Youth Development", "Coach", "Set Piece Coach", "Fitness Coach", "Goalkeeping Coach", "Loan Manager" }) f.Jobs.Add(new() { Name = s, Kind = kinds[1], Value = s.Length });
        foreach (string s in new[] { "Chief Scout", "Scout", "Recruitment Analyst", "Performance Analyst", "Head Performance Analyst" }) f.Jobs.Add(new() { Name = s, Kind = kinds[2], Value = 0 }); f.Jobs.Add(new() { Name = "Physio", Kind = kinds[3] });
        static List<Bx> Flat(Bx b) { var l = new List<Bx>(); void All(Bx x) { l.Add(x); foreach (var k in x.Kids ?? new()) All(k); } All(b); return l; }
        // at first the kind their own job is of, whatever suits them best, and a button for each kind
        foreach (bool whole in new[] { false, true })
        {
            f.Whole = whole; f.Role = f.Kind = ""; f.Needs = null; var card = StaffCardPlan.Card(f); Within(card); Assert.True(card.H <= 540, $"{card.H}"); var all = Flat(card);
            Assert.Equal(7, all.Count(b => b.Do?.StartsWith(StaffCardPlan.Press) == true)); Assert.Equal(kinds.Select(k => StaffCardPlan.Turn + k), all.Where(b => b.Do?.StartsWith(StaffCardPlan.Turn) == true).Select(b => b.Do)); Assert.Contains(all, b => b.Text == "PREFERRED JOBS");
            // another kind: the card keeps its size, and a job that doesn't suit them at all is there too
            f.Kind = kinds[2]; var other = StaffCardPlan.Card(f); Within(other); Assert.Equal((card.W, card.H), (other.W, other.H)); Assert.Equal(5, Flat(other).Count(b => b.Do?.StartsWith(StaffCardPlan.Press) == true));
            // a role pressed: until FM has said what counts for it what counts for their job stays lit, then only that
            f.Role = "Head Performance Analyst"; int own = Flat(StaffCardPlan.Card(f)).Count(b => b.W == 2 && b.Fill == Sheet.Head) - 1; Assert.Equal(f.Own.Concat(f.Mental).Concat(f.Knowledge).Concat(f.Analysis).Concat(f.Medical).Count(a => a.Key), own);
            f.Needs = new() { "Analysing Data" }; var role = StaffCardPlan.Card(f); Within(role); Assert.Equal(1 + 1, Flat(role).Count(b => b.W == 2 && b.Fill == Sheet.Head)); Assert.Contains(Flat(role), b => b.Text == "ROLE: HEAD PERFORMANCE ANALYST"); Assert.Equal(card.H, role.H);
        }
        // the owner 2 Jan 2027, of the four as boxes with no room round their words: "Can these headers also be cleaner.": words with room between them, a line under the open one
        var tabs = Flat(StaffCardPlan.Card(f)).Where(b => b.Do?.StartsWith(StaffCardPlan.Turn) == true).ToList(); Assert.All(tabs, t => Assert.True(t.Fill == null && t.Edge == null && t.Kids[0].W >= Sheet.Wide(t.Kids[0].Text, 11) + 12));
        for (int i = 1; i < tabs.Count; i++) Assert.True(tabs[i].X - tabs[i - 1].X - Sheet.Wide(tabs[i - 1].Kids[0].Text, 11) >= 13, tabs[i].Kids[0].Text);
        Assert.Equal(kinds[2], Assert.Single(tabs, t => t.Kids.Count == 2).Kids[0].Text);
        // the longest of them is whole in the heading
        f.Role = "Head of Youth Development"; f.Kind = kinds[1]; Assert.Contains(Flat(StaffCardPlan.Card(f)), b => b.Text == "ROLE: HEAD OF YOUTH DEVELOPMENT");
    }

    // 0.39.1: the button was about an earlier answer of FM's, and the second change waited for FM
    [Fact]
    public void AResponsibilityIsFoundInALaterAnswer()
    {
        var kept = new Plan.Kept(); var was = Look(); kept.Take(was.Areas, was.Staff); var now = Look(); kept.Take(now.Areas, now.Staff);
        foreach (var d in was.Areas.SelectMany(a => a.All)) { var x = Plan.Now(now.Areas, d); Assert.NotNull(x); Assert.NotSame(d, x); Assert.Equal((d.Name, d.Slot, d.Who.Name), (x.Name, x.Slot, x.Who.Name)); }
        Assert.Null(Plan.Now(now.Areas, new Duty()));
    }

    // The owner 26 Dec, on 0.40: "Directors have no attributes - account for that." FM gives them all, each 0, a contract of "N/A" and a coach's qualification
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(9)]
    public void ADirectorHasNoAttributes(int areas)
    {
        var f = Facts(9, areas); f.Jobs.Clear(); f.Wage = "N/A"; f.Until = "N/A"; foreach (var a in f.Own.Concat(f.Mental).Concat(f.Knowledge).Concat(f.Analysis).Concat(f.Medical)) { a.Value = 0; a.Text = "0"; } Assert.True(f.Plain);
        var card = StaffCardPlan.Card(f); Assert.False(string.IsNullOrEmpty(card.Key)); Assert.True(card.W < StaffCardPlan.W); Within(card);
        var words = new List<string>(); void All(Bx b) { if (b.Text != null) words.Add(b.Text); foreach (var k in b.Kids ?? new()) All(k); } All(card); Assert.DoesNotContain(words, w => w is "0" or "-" or "MENTAL" or "KNOWLEDGE" or "Qualification" || w.Contains("N/A")); Assert.Contains("Reputation", words); Assert.Contains("RESPONSIBILITIES", words);
        f.Own[0].Value = 12; f.Own[0].Text = "12"; Assert.False(f.Plain); Assert.Equal(StaffCardPlan.W, StaffCardPlan.Card(f).W);
    }

    // The same note: "I should be able to click the staff member's name and be taken to their overview", and the hand over what does something
    [Fact]
    public void ANameOpensTheirProfile()
    {
        var l = Look(); foreach (var p in l.Staff) p.P.Raw = "\x01p\x02" + p.P.Name + "\x01"; l.Chosen = l.Staff[1].Key;
        var head = Plan.Page(l, 2027, 819).Kids.Single(k => k.Key == "head"); var name = head.Kids.Single(k => k.Text == Names[1]); Assert.Same(l.Staff[1].P, name.Link); Assert.True(name.Hand);
        var icon = head.Kids.Single(k => k.Card != null); Assert.True(icon.Hand); Assert.Equal(Plan.Left + Plan.Gap, icon.Aside);
        l.Staff[1].P.Raw = ""; name = Plan.Page(l, 2027, 819).Kids.Single(k => k.Key == "head").Kids.Single(k => k.Text == Names[1]); Assert.Null(name.Link); Assert.False(name.Hand);
        // from the heading the pop-up opens under it and leaves the staff list free
        Assert.Equal((356f, 40f), TipRule.Under(430, 10, 16, 22, 1160, 450, 2027, 819, 356));
    }

    // 0.40: FM's own figure said 16 where the areas hold 15
    [Fact]
    public void TheCountsAreOfWhatStandsHere()
    {
        var l = Look(); foreach (var p in l.Staff) p.Count += 3; new Plan.Kept().Take(l.Areas, l.Staff); Assert.Equal(l.Areas.Sum(a => a.All.Count()), l.Staff.Sum(p => p.Count));
        l.Areas.Clear(); l.Staff[0].Count = 7; Plan.Counted(l.Areas, l.Staff); Assert.Equal(7, l.Staff[0].Count);
    }

    [Fact]
    public void TheLogSaysWhoseAnAreasResponsibilitiesAre()
    {
        var l = Look(); string s = Plan.Mine(l.Areas, 0); Assert.StartsWith(l.Areas[0].Name + ": ", s); Assert.Equal(l.Areas[0].All.Count(), s.Split("; ").Length); Assert.All(Names, n => Assert.DoesNotContain(n, s));
        Assert.Equal("nothing", Plan.Mine(l.Areas, 99));
    }

    [Fact]
    public void AReputationHasFmsWord() => Assert.Equal(new[] { -1, -1, 27110, 27110, 27111, 27112, 27114, 27114, 27115, -1 }, new[] { double.NaN, 0, 1, 3249, 3250, 5999, 8000, 8999, 10000, 10001 }.Select(StaffCardPlan.Standing));

    // The job they have, by its name: which attributes are shown and which are lit goes by it
    [Fact]
    public void TheirJobIsFoundAmongThose()
    {
        ManagerPlan.Attr J(string n, double v) => new() { Name = n, Value = v }; var jobs = new List<ManagerPlan.Attr> { J("Manager", 18), J("Assistant Manager", 12), J("Scout", 15) };
        Assert.Equal(1, StaffCardPlan.Now(jobs, "Under 19s Assistant Manager")); Assert.Equal(0, StaffCardPlan.Now(jobs, "B Team Manager")); Assert.Equal(0, StaffCardPlan.Now(jobs, "Chairperson")); Assert.Equal(-1, StaffCardPlan.Now(new(), "Scout"));
    }
}
