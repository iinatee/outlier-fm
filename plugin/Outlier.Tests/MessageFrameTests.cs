using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// Messages in one frame (MessageFrameRule, MessageFramePlan): whom a message is about, what was offered, which button is lit, and that every page keeps to its room
public class MessageFrameTests
{
    private static MsgLink L(string words, int kind, bool ours = false, int no = 0) => new() { Words = words, Kind = kind, Ours = ours, Ref = no == 0 ? null : (kind, no) };

    [Fact]
    public void The_person_in_the_subject_is_the_one()
    {
        var l = new List<MsgLink> { L("Liverpool", 3, no: 1), L("Crystal Palace", 3, true, 2), L("Íñigo Domínguez", 1, no: 3), L("Domínguez", 1, no: 3), L("Markus Krösche", 1, no: 4) };
        Assert.Equal("Íñigo Domínguez", MessageFrameRule.Subject("Liverpool approach for Domínguez", l).Words);
        Assert.Null(MessageFrameRule.Subject("An approach", l));                                             // two people, neither named: nobody
        Assert.Null(MessageFrameRule.Subject("Domínguez and Markus Krösche to leave", l));                   // both named
        Assert.Equal("Liverpool", MessageFrameRule.Subject("An approach", l.Take(2).ToList()).Words);        // never our own club
        Assert.Null(MessageFrameRule.Subject("Nothing", new List<MsgLink>())); Assert.Null(MessageFrameRule.Subject(null, l));
        Assert.Null(MessageFrameRule.Subject("The Leeds game", new List<MsgLink> { L("Jon Lee", 1, no: 5), L("Ann Poe", 1, no: 6) }));    // a word of its own, not part of one
        Assert.Equal("Premier League", MessageFrameRule.Subject("Fixtures", new List<MsgLink> { L("Premier League", 25, no: 1), L("Crystal Palace", 3, true, 2) }).Words);
    }

    [Theory]
    [InlineData("Liverpool have offered Crystal Palace's Íñigo Domínguez a job as assistant manager. Crystal Palace will be due £2,500,000 in compensation.", "Liverpool", "Assistant Manager", "£2,500,000")]
    [InlineData("West Ham has offered Ann Poe the role of head of youth development.", "West Ham", "Head of Youth Development", "")]
    [InlineData("Liverpool have offered £20M for Vitor Roque.", "", "", "")]
    [InlineData("", "", "", "")]
    [InlineData(null, "", "", "")]
    public void A_job_offer_is_read_from_its_sentence(string s, string from, string job, string money)
    {
        var o = MessageFrameRule.Offer(s); Assert.Equal((from, job, money), (o.From, o.Job, o.Money)); Assert.Equal(job != "", o.Is);
    }

    [Fact]
    public void The_lit_button_is_the_one_that_does_something()
    {
        int At(params string[] s) => MessageFrameRule.Main(s.Select(x => (x, false, true)).ToList());
        Assert.Equal(1, At("View Profile", "Ask Domínguez to Stay")); Assert.Equal(0, At("Accept", "Reject")); Assert.Equal(-1, At("Reject", "View Details")); Assert.Equal(0, At("Notify the squad")); Assert.Equal(-1, At());
        Assert.Equal(-1, MessageFrameRule.Main(new List<(string, bool, bool)> { ("Accept", true, true), ("Discuss", false, true) })); Assert.Equal(-1, MessageFrameRule.Main(new List<(string, bool, bool)> { ("Accept", false, false) }));
    }

    [Fact]
    public void Findings_go_by_their_graph()
    {
        var l = MessageFrameRule.Findings(new[] { ("Match Momentum", "a", 0), ("Match Momentum", "b", 1), ("xG Match Story", "c", 2), ("Pass Map", "d", 3), ("Pass Map", "d", 4), ("Shot Map", "e", 5), ("Shot Map", "f", 6), ("Heat Map", "", 7) });
        Assert.Equal(new[] { "mom", "race", "net", "", "", "" }, l.Select(f => f.Key)); Assert.Equal(new[] { "a", "b" }, l[0].Says); Assert.Single(l[2].Says); Assert.Equal(5, l[3].Row);
        Assert.Equal(("Players To Move Between Squads", 2), MessageFrameRule.Count("Players To Move Between Squads (2)")); Assert.Equal(("Actions", -1), MessageFrameRule.Count(" Actions ")); Assert.Equal(("", -1), MessageFrameRule.Count(null));
    }

    [Theory]
    [InlineData("48", true)] [InlineData("£15K p/w", true)] [InlineData("-", false)] [InlineData("", false)] [InlineData(null, false)] [InlineData("Unknown", false)] [InlineData("0", false)] [InlineData("[%number#1]", false)]
    public void Only_what_is_known_gets_a_line(string s, bool worth) => Assert.Equal(worth, MessageFrameRule.Worth(s));

    [Theory]
    [InlineData(1518, true, true)] [InlineData(1470, true, true)] [InlineData(1040, true, false)] [InlineData(1040, false, true)] [InlineData(800, false, false)]
    public void The_column_comes_only_where_there_is_room(float w, bool boxes, bool room) => Assert.Equal(room, MessageFrameRule.Room(w, boxes));

    private static void Within(Bx b, string where, float w)
    {
        foreach (var k in b.Every()) { Assert.True(k.X >= -0.6f && k.X + k.W <= w + 1.5f, $"{where}: {k.Text ?? k.Key ?? k.Sig} from {k.X} to {k.X + k.W} of {w}"); if (!(k.Clip || k.Scrolls)) { if (k.Draw == null && k.Spots == null) Within(k, where, k.W); } else Within(k, where, k.W); }
    }
    private static MsgFacts Person(string name)
    {
        var f = new MsgFacts { Kind = MsgKind.Staff, Who = new(name), Job = "Head of Under-21s Recruitment Analysis and Youth Development" }; f.About.Put("Age", "48"); f.About.Put("Club", "Borussia Verein für Leibesübungen 1900 Mönchengladbach"); f.About.Put("Wage", "£1.2M p/w"); f.Part("Offer").Put("Compensation", "£2,500,000"); return f;
    }

    [Theory]
    [InlineData("Íñigo Domínguez")] [InlineData("Bartholomew Featherstonehaugh-Cholmondeley Wriothesley")]
    public void The_column_keeps_its_width_and_says_each_line_once(string name)
    {
        var f = Person(name); f.About.Put("Age", "49"); var p = MessageFramePlan.Side(f, 700); Within(p, "side", MessageFramePlan.SideW); var t = All(p).Where(b => b.Text != null).ToList();
        Assert.Single(t, b => b.Text == "Age"); Assert.Contains(t, b => b.Text == "49"); Assert.Contains(t, b => b.Text == name); Assert.Contains(t, b => b.Text == "OFFER"); Assert.All(t, b => Assert.True(b.Size >= 11, b.Text));
    }
    private static IEnumerable<Bx> All(Bx b) => b.Every().SelectMany(k => new[] { k }.Concat(All(k)));

    // FM has a button for every finding: each leads somewhere on ours too, also where it says what another one does, or nothing
    [Fact]
    public void Every_finding_of_FMs_can_still_be_opened()
    {
        var f = new MsgFacts { Kind = MsgKind.Match, Findings = MessageFrameRule.Findings(new[] { ("Match Momentum", "a", 0), ("Match Momentum", "b", 1), ("Pass Map", "d", 2), ("Pass Map", "d", 3), ("Shot Map", "e", 4), ("Heat Map", "", 5), ("Tackles", "no graph", -1) }) };
        var p = MessageFramePlan.Main(f, 1182, 640); Within(p, "every", 1182); Assert.Equal(Enumerable.Range(0, 6).Select(i => "msg:graph:" + i), All(p).Where(b => b.Do != null).Select(b => b.Do).OrderBy(x => x)); Assert.Contains(All(p), b => b.Text == "no graph");
    }

    [Fact]
    public void What_a_page_of_ours_may_not_leave_behind()
    {
        foreach (string k in new[] { "SIButton", "FMActionButton", "Button", "SIDropdown", "SIRadioGroup", "SICheckBox", "Toggle", "StreamedTable", "FMTacticsPanel", "NavigableLink", "GridSelector", "SliderInt", "TextField" }) Assert.True(MessageFrameRule.Acts(k), k);
        foreach (string k in new[] { "VisualElement", "SIText", "SIImage", "SIVisible", "BindableSwitchElement", "BindingExpect", "StreamedObjectList", "SIScrollView", "SIGradient", "SIAspectRatioFitter", "ComponentElement", "ButtonGroup", "", null }) Assert.False(MessageFrameRule.Acts(k), k);
    }

    [Fact]
    public void FMs_boxes_over_each_other_or_beyond_the_side_are_seen()
    {
        var a = (0f, 0f, 500f, 200f); Assert.Equal(0, MessageFrameRule.Amiss(new[] { a, (516f, 0f, 1000f, 200f), (0f, 216f, 1000f, 400f) }, 0, 1000)); Assert.Equal(1, MessageFrameRule.Amiss(new[] { a, (490f, 0f, 1000f, 200f) }, 0, 1000));
        Assert.Equal(1, MessageFrameRule.Amiss(new[] { a, (516f, 0f, 1100f, 200f) }, 0, 1000)); Assert.Equal(0, MessageFrameRule.Amiss(new[] { a, (2f, 2f, 2f, 2f) }, 0, 1000));
        Assert.Equal(MessageFrameRule.Kinds("PlayerBlock_8x4,TextBlock"), MessageFrameRule.Kinds("TextBlock,PlayerBlock_6x4_Wide")); Assert.NotEqual(MessageFrameRule.Kinds("A_8x4"), MessageFrameRule.Kinds("B_8x4"));
    }

    [Fact]
    public void Its_pages_keep_to_their_room_at_both_shapes()
    {
        foreach (float w in new[] { 704f, 1182f, 1206f })
        {
            var f = Person("Ann Poe"); f.Text.Add(new("Some words that say what it is about.")); f.Staff = new StaffFacts(); for (int i = 0; i < 9; i++) f.Staff.Own.Add(new() { Name = "Working With Youngsters", Value = 11 + i }); f.Staff.Mental.Add(new() { Name = "Authority", Value = double.NaN });
            Within(MessageFramePlan.Main(f, w, 640), "offer " + w, w); f.Staff = null; f.Findings = MessageFrameRule.Findings(new[] { ("Match Momentum", "We were on top for most of it, and that is good to see.", 0), ("Shot Map", "Most of our shots came from inside the area.", 1) });
            var p = MessageFramePlan.Main(f, w, 640); Within(p, "findings " + w, w); Assert.Equal(new[] { "msg:graph:0", "msg:graph:1" }, All(p).Where(b => b.Do != null).Select(b => b.Do));         // without graphs FM's rows, each still to be opened
            f.Findings = null; f.Voices = new() { new() { Who = new("Alessandro Dean"), Fake = true, Initials = "AD", Says = "Well then." } }; Within(MessageFramePlan.Main(f, w, 640), "news " + w, w);
            Within(MessageFramePlan.Foot(w, "Acknowledge All Advice", true, "Apply Available Actions", false), "foot " + w, w);
        }
        var foot = All(MessageFramePlan.Foot(1000, "Acknowledge All Advice", true, "Apply Available Actions", false)).ToList(); Assert.Equal(new[] { MessageFramePlan.Ack }, foot.Where(b => b.Do != null).Select(b => b.Do));
    }
}
