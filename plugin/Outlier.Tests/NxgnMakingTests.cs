using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

namespace Outlier.Tests;

// "Create shortlist of 49" against an FM that does what FM's code does (27.2.1): an ask asked again is a new ask and the one before is gone, answers come some frames late, a new shortlist is one
// for staff unless the players' shortlists are open, an entry names its shortlist and an unknown name falls to the first one
public class NxgnMakingTests
{
    private sealed class ShortFm : INxgnFm
    {
        public sealed class L { public string Name = ""; public HashSet<int> On = new(); public bool Staff; }
        public List<L> All = new() { new L { Name = "Shortlist" }, new L { Name = "Targets" } };
        public int Late = 2, People = 49, Shy; public int Asks, Made, Pressed, Holds, Lets;       // Late: frames until an answer. Shy: players FM lets on no shortlist
        public bool NoLists, NoHold, NoMake, NoEntries, NoAdd, NoCount, Astray, Mute, Throws; public int SlowAdd;
        private int _t, _lists = -1, _entries = -1, _hold = -1; private Action _next; private int _nextAt; private bool _open;
        public void Frame() { _t++; if (_next != null && _t >= _nextAt) { var n = _next; _next = null; n(); } }
        private void Then(int after, Action a) { _nextAt = _t + after; _next = a; }
        public void AskLists(float now) { Asks++; if (Throws) throw new InvalidOperationException("gone\nmore"); _lists = _t; }
        public List<Listing> Lists(float now) => NoLists || Mute || _lists < 0 || _t - _lists < Late ? null : All.Where(l => !l.Staff).Select(l => new Listing { Name = l.Name, Count = NoCount ? -1 : l.On.Count }).ToList();
        public void HoldLists() { Holds++; _open = true; _hold = _t; }
        public bool? Held() => NoHold || Mute || _t - _hold < Late ? null : !Astray;
        public void LetLists() { Lets++; _open = false; }
        public void Make(string name) { Made++; if (!NoMake) Then(Late, () => All.Add(new L { Name = name, Staff = !_open })); }
        public void AskEntries(float now) { Asks++; _entries = _t; }
        public List<NxgnItem> Entries(float now)
        {
            if (NoEntries || Mute || _entries < 0 || _t - _entries < Late) return null;
            var players = All.Where(l => !l.Staff).ToList(); var open = players.Where(l => Enumerable.Range(Shy, People - Shy).Any(n => !l.On.Contains(n))).ToList(); if (open.Count == 0) return new();
            NxgnItem Add(string text, params NxgnItem[] under) { var i = new NxgnItem { Text = text }; i.Under.AddRange(under); return i; }
            NxgnItem[] Long(string name) => new[] { "Indefinitely", "1 Month" }.Select(s => new NxgnItem { Text = s, Event = 44, Data = name }).ToArray();
            return new() { players.Count < 2 ? Add("Add To Shortlist", Long("")) : Add("Add To Shortlist", open.Select(l => Add(l.Name, Long(l.Name))).ToArray()) };
        }
        public void Press(NxgnItem i) { Pressed++; Assert.Equal("Indefinitely", i.Text); if (NoAdd) return; var to = All.Find(l => !l.Staff && l.Name == (string)i.Data) ?? All.First(l => !l.Staff); Then(Late + SlowAdd, () => { for (int n = Shy; n < People; n++) to.On.Add(n); }); }
    }

    private const string Name = "NXGN 2027";
    private readonly List<string> _log = new();
    private static NxgnFacts F(int n = 49) { var f = new NxgnFacts { List = Name, Known = true }; for (int i = 0; i < n; i++) f.Men.Add(new NxgnMan { Rank = i + 1, Ref = new object(), Ours = false }); f.Men.Add(new NxgnMan { Rank = 50, Ref = new object(), Ours = true }); return f; }
    // Presses, and runs until it has ended; how long that took
    private float Run(ShortFm fm, NxgnFacts f, float frame = 1 / 60f, NxgnMaking m = null, float from = 100f)
    {
        m ??= new NxgnMaking(fm, f, _log.Add); m.Begin(from); float t = from;
        while (f.State == NxgnList.Working) { t += frame; fm.Frame(); m.Tick(t); Assert.True(t - from < NxgnMaking.Limit + 15 * frame + 1, "still at it: " + string.Join("; ", _log)); }
        Assert.False(m.Busy); Assert.Equal(fm.Holds > 0, fm.Lets > 0); return t - from;
    }

    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(3)] [InlineData(10)] [InlineData(40)] [InlineData(75)]
    public void Everybody_ends_up_on_the_new_shortlist_however_late_fm_answers(int late)
    {
        var fm = new ShortFm { Late = late }; var f = F(); Run(fm, f);
        Assert.Equal(NxgnList.Done, f.State); Assert.Equal(49, f.Added); Assert.Equal((1, 1), (fm.Made, fm.Pressed)); Assert.Equal(49, fm.All.Single(l => l.Name == Name).On.Count); Assert.All(fm.All.Where(l => l.Name != Name), l => Assert.Empty(l.On)); Assert.False(fm.All[^1].Staff);
    }

    // The fault of 0.60.2: asked again in every frame, no answer that needs two frames ever came
    [Fact]
    public void Fm_is_asked_about_once_a_second_and_not_in_every_frame() { var fm = new ShortFm { NoLists = true }; var f = F(); float t = Run(fm, f); Assert.Equal(NxgnList.Failed, f.State); Assert.InRange(fm.Asks, 2, 6); Assert.InRange(t, 3.9f, 4.6f); }

    [Fact] public void A_shortlist_for_staff_is_never_made_while_other_ones_are_open() { var fm = new ShortFm { Astray = true }; var f = F(); Run(fm, f); Assert.Equal((NxgnList.Failed, NxgnMaking.NotMade, 0), (f.State, f.Why, fm.Made)); }

    public static IEnumerable<object[]> Silent => new[] { "NoLists", "NoHold", "NoMake", "NoEntries", "NoAdd", "Mute", "Throws" }.Select(s => new object[] { s });
    [Theory] [MemberData(nameof(Silent))]
    public void Whatever_never_comes_it_ends_and_says_so(string what)
    {
        foreach (float frame in new[] { 1 / 144f, 1 / 60f, 0.1f, 1.5f })
        {
            var fm = new ShortFm(); typeof(ShortFm).GetField(what)!.SetValue(fm, true); var f = F(); _log.Clear(); Run(fm, f, frame);
            Assert.Equal(NxgnList.Failed, f.State); Assert.NotEqual("", f.Why); Assert.False(NxgnRule.Shortlist(f).Can); Assert.Equal(f.Why, NxgnRule.Shortlist(f).Text); Assert.Contains(_log, l => l.StartsWith("given up")); Assert.All(fm.All.Where(l => l.Name != Name), l => Assert.Empty(l.On));
        }
    }

    [Fact]
    public void After_it_failed_a_second_press_uses_the_shortlist_that_is_there()
    {
        var fm = new ShortFm { NoAdd = true }; var f = F(); Run(fm, f); Assert.Equal(NxgnList.Failed, f.State);
        fm.NoAdd = false; f.State = NxgnList.No; Run(fm, f, from: 200f); Assert.Equal((NxgnList.Done, 1), (f.State, fm.Made)); Assert.Single(fm.All, l => l.Name == Name);
    }

    [Fact] public void One_that_is_there_with_some_on_it_is_filled() { var fm = new ShortFm(); fm.All.Add(new() { Name = "nxgn 2027", On = new() { 1, 2, 3 } }); var f = F(); Run(fm, f); Assert.Equal((NxgnList.Done, 0, 49), (f.State, fm.Made, f.Added)); }
    [Fact] public void Those_fm_lets_on_no_shortlist_are_left_out() { var fm = new ShortFm { Shy = 2 }; var f = F(); Run(fm, f); Assert.Equal((NxgnList.Done, 47), (f.State, fm.All[^1].On.Count)); f.State = NxgnList.No; Run(fm, f, from: 200f); Assert.Equal((NxgnList.Done, 47, 1), (f.State, f.Added, fm.Pressed)); }
    [Fact] public void Without_a_count_fm_not_offering_it_any_more_is_the_proof() { var fm = new ShortFm { NoCount = true }; var f = F(); Run(fm, f); Assert.Equal(NxgnList.Done, f.State); }
    [Fact] public void An_answer_that_is_slow_to_change_is_waited_for() { var fm = new ShortFm { SlowAdd = 200 }; var f = F(); Run(fm, f); Assert.Equal((NxgnList.Done, 49), (f.State, f.Added)); }
    [Fact] public void Where_it_is_the_only_shortlist_fm_names_none_and_means_it() { var fm = new ShortFm(); fm.All.Clear(); var f = F(); Run(fm, f); Assert.Equal((NxgnList.Done, 49), (f.State, fm.All.Single().On.Count)); }
    [Fact] public void One_very_long_frame_is_not_fm_being_late() { var fm = new ShortFm { Late = 3 }; var f = F(); var m = new NxgnMaking(fm, f, _log.Add); m.Begin(0); fm.Frame(); m.Tick(6f); Assert.Equal(NxgnList.Working, f.State); for (int i = 0; i < 600; i++) { fm.Frame(); m.Tick(6f + i / 60f); } Assert.Equal(NxgnList.Done, f.State); }
    [Fact] public void Leaving_in_the_middle_lets_go_of_what_is_held() { var fm = new ShortFm { NoMake = true }; var f = F(); var m = new NxgnMaking(fm, f, _log.Add); m.Begin(0); for (int i = 1; i < 30; i++) { fm.Frame(); m.Tick(i / 60f); } Assert.Equal((1, 0), (fm.Made, fm.Lets)); m.End(); Assert.Equal(1, fm.Lets); Assert.False(m.Busy); }

    [Fact]
    public void Looking_at_the_message_changes_nothing_and_knows_a_shortlist_that_was_made_before()
    {
        void Looks(ShortFm fm, NxgnFacts f) { var m = new NxgnMaking(fm, f, _log.Add); m.Look(0); for (int i = 1; i < 600; i++) { fm.Frame(); m.Tick(i / 60f); } Assert.False(m.Busy); Assert.Equal((0, 0, 0), (fm.Made, fm.Pressed, fm.Holds)); }
        var f = F(); var fm = new ShortFm(); Looks(fm, f); Assert.Equal(NxgnList.No, f.State);
        fm.All.Add(new() { Name = Name, On = Enumerable.Range(0, 49).ToHashSet() }); Looks(fm, f); Assert.Equal(NxgnList.Done, f.State);
        f = F(); Looks(new ShortFm { Mute = true }, f); Assert.Equal(NxgnList.No, f.State);
    }
}
