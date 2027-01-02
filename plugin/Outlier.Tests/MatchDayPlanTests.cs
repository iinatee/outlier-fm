using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The screens around a match: every box inside the one it stands in, tiles apart from one another, every line whole and none over
// another, for each kind of day, at the sizes the pages can have; and what the pages say from what FM answers.
public class MatchDayPlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2258f, 891f }, new object[] { 2061f, 835f }, new object[] { 2258f, 945f }, new object[] { 1680f, 891f }, new object[] { 1680f, 835f }, new object[] { 3010f, 891f } };

    [Theory]
    [InlineData(true, false, false, 0.05f, false, "Goes")]
    [InlineData(false, false, true, 0.05f, false, "Wait")]          // the set pieces aren't set up: ours, with a yes and a no, came up here
    [InlineData(false, false, true, 0.13f, false, "Pieces")]
    [InlineData(false, true, false, 0.05f, true, "Gaps")]
    [InlineData(false, true, false, 0.05f, false, "Wait")]
    [InlineData(false, true, false, 0.13f, false, "Gaps")]
    [InlineData(false, false, false, 0.5f, true, "Wait")]
    [InlineData(false, false, false, 0.7f, false, "Else")]
    public void TheBoxBeforeAMatchWaitsForAButtonOfFMs(bool yes, bool ok, bool pieces, float since, bool expected, string asks) => Assert.Equal(asks, DayRule.Box(yes, ok, pieces, since, expected).ToString());

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndTilesAreApart(float w, float h)
    {
        foreach (var (name, page) in MatchDays.Pages(w, h).Concat(PressRooms.Pages(w, h)).Concat(Meetings.Pages(w, h)))
        {
            bool card = name.StartsWith("card");
            Inside(name, page, w, card ? h + 54 : h);
            var keys = page.Kids.Select(k => k.Key).ToList();
            Assert.DoesNotContain(null, keys); Assert.Equal(keys.Count, keys.Distinct().Count());
            if (card) continue; bool Under(string key) => key is "menu" or "shade" or "ground" or "wall" or "strip" or "aside" or "beside" or "stage" or "say" or "before";       // what others lie on
            static bool Clear(Bx page) { var past = page.Kids.Single(k => k.Key == "past"); var leave = page.Kids.Single(k => k.Key == "leave"); return past.Kids.Where(k => k.Sig == "spoken").All(k => past.Y + k.Y + k.H <= leave.Y) && leave.Y + leave.H <= past.Y + past.H; }      // the way out stands in the talk's own panel, under what was said
            // the team talk's lockers, its panel, its count and the bench carry what comes and goes as tiles of their own, each wholly inside
            bool On(Bx a, Bx b) => (name.StartsWith("day-t-") && (a.Key is "talk" or "sum" || a.Key[0] is 'm' or 's' && a.Key[1..].All(char.IsDigit) && b.Pop)) && b.X >= a.X && b.Y >= a.Y && b.X + b.W <= a.X + a.W && b.Y + b.H <= a.Y + a.H;
            // in the rooms of a meeting and a press conference too: the lockers, the chairs, the two in the middle and the count
            bool hall = name.StartsWith("press-room") || name.StartsWith("meeting-"); bool In(Bx a, Bx b) => hall && (a.Key is "asker" or "sum" || a.Key[0] is 'm' or 'w' && a.Key.Length > 1 && a.Key[1..].All(char.IsDigit)) && (b.Pop || b.Counts || b.Key == "speaks" || b.Key[0] == 'c' && b.Key.Length == 2) && b.X >= a.X && b.Y >= a.Y && b.X + b.W <= a.X + a.W && b.Y + b.H <= a.Y + a.H || b.Key == "speaks" && a.Pop;
            // what is opened lies over all of it
            int from = page.Kids.FindIndex(k => k.Key == "shade"); var tiles = page.Kids.Skip(hall && from >= 0 ? from : 0).ToList();
            foreach (var a in tiles) foreach (var b in tiles)
                if (!On(a, b) && !On(b, a) && !In(a, b) && !In(b, a) && a.Key != b.Key && !Under(a.Key) && !Under(b.Key) && !((a.Key, b.Key) is ("past", "leave") or ("leave", "past") && Clear(page))) Check(!(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H), $"{name}: {a.Key} and {b.Key}");
        }
        Said();
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in (b.Clip ? null : b.Kids) ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Check(k.W > 0 && k.H > 0 || k.Live != null, here + $" is {k.W} x {k.H}");
                float out_ = at.Contains("/shape/") ? 13 : 1.5f; if (k.Text != null && k.Align == 0 && k.X < 0) out_ = Math.Max(out_, (k.W - iw) / 2 + 0.1f);          // a figure in the middle of its zone, whose box reaches as far past it on either side: its words have their own test
                 Check(k.X >= -out_ && k.Y >= -1.5f && k.X + k.W <= iw + out_ && (b.Scrolls || k.Y + k.H <= ih + 1.5f), $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih} ({w}x{h})");
                Inside(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    // The owner 23 Dec 00:32: "names should never appear cut off"
    [Theory, MemberData(nameof(Sizes))]
    public void EveryLineIsWhole(float w, float h)
    {
        foreach (var (name, page) in MatchDays.Pages(w, h).Concat(PressRooms.Pages(w, h)).Concat(Meetings.Pages(w, h))) foreach (var tile in page.Kids) foreach (var k in All(tile).Where(k => !string.IsNullOrEmpty(k.Text)))
        {
            if (k.Wrap) Check(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1.5f, $"{name}: \"{k.Text}\" wraps past {k.H}");
            else if (k.Narrow) Check(HomePlan.Slim(k.Text, k.Size) <= k.W + 1.5f || k.Size <= 16.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
            else Check(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1.5f, $"{name}/{tile.Key} {w}x{h}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
        Said();
    }

    // No line of words on another's
    [Theory, MemberData(nameof(Sizes))]
    public void NoLineLiesOnAnother(float w, float h)
    {
        foreach (var (name, page) in MatchDays.Pages(w, h).Concat(PressRooms.Pages(w, h)).Concat(Meetings.Pages(w, h))) foreach (var tile in page.Kids)
        {
            var all = new List<(string Text, float X, float Y, float W, float H)>(); Walk(tile, 0, 0);
            for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
            {
                var (a, b) = (all[i], all[j]);
                Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{name} {w}x{h}: \"{a.Text}\" and \"{b.Text}\"");
            }
            void Walk(Bx b, float x, float y)
            {
                foreach (var k in (b.Clip ? null : b.Kids) ?? new())
                {
                    if (b.Scrolls && k.Y + k.H > b.H) continue;
                    if (!string.IsNullOrEmpty(k.Text))
                    {
                        float tw = k.Wrap ? k.W : Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f), th = k.Wrap ? Math.Min(k.H, ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size)) : k.Size * 0.9f;
                        all.Add((k.Text, x + k.X + (k.Align < 0 ? 0 : k.Align > 0 ? k.W - tw : (k.W - tw) / 2), y + k.Y + (k.Wrap ? 0 : (k.H - th) / 2), tw, th));
                    }
                    Walk(k, x + k.X, y + k.Y);
                }
            }
        }
        Said();
    }

    [Fact]
    public void NothingIsSaidToBeMissingBeforeFmHasAnswered()
    {
        for (int p = 0; p < 3; p++)
            foreach (bool ready in new[] { true, false }) Assert.DoesNotContain(All(p == 0 ? MatchDayPlan.Build(new DayFacts(), 2258, 891) : MatchGrid.Speak(new DayFacts { Ready = ready }, p == 1, 2258, 883)).Where(b => b.Text != null), b => b.Text.StartsWith("No") && b.Text != "No reaction" || b.Text.StartsWith("You haven't"));
    }

    // In a match FM's units are smaller: the same page larger, every part of it by as much
    // the owner 23 Dec 22:34 on 0.19.0: "Team talk is unreactive then disappears." What was pressed is lit at once and nothing else can be said until FM is on
    [Fact]
    public void WhatWasSaidIsLitAndCannotBeSaidTwice()
    {
        Bx Page(string kind) => MatchDays.Pages(2258, 891).Single(p => p.Item1 == kind).Item2;
        static bool Says(Bx b) => b.Do != null && b.Do.StartsWith("say:opt") && b.W > 0;
        // an interview has one answer to a question; in a talk FM greys out what it no longer takes, and only that
        static IEnumerable<Bx> In(Bx page, string key) => All(page.Kids.Single(k => k.Key == key));
        Assert.DoesNotContain(In(Page("day-i-over-said"), "asks"), Says); Assert.DoesNotContain(In(Page("day-t-after"), "says"), Says); Assert.Single(In(Page("day-t-after"), "says"), b => b.Sig == "said");
        foreach (string kind in new[] { "day-t-roda", "day-i-roda" }) Assert.Contains(All(Page(kind)), Says);
    }

    // The owner, 24 Dec 2026 21:04, on 0.24.0: "Individual position team talks don't work." FM says that the talk is completed as soon as the squad has been spoken to; the
    // groups are open from then on
    [Fact]
    public void OnceTheSquadHasBeenSpokenToTheGroupsCanBe()
    {
        Assert.False(DayRule.Over(true, false, false)); Assert.False(DayRule.Over(true, true, false)); Assert.True(DayRule.Over(true, true, true)); Assert.True(DayRule.Over(false, true, false)); Assert.False(DayRule.Over(false, false, false));
        var day = MatchDays.Pages(2258, 883).ToDictionary(p => p.Item1, p => p.Item2); List<string> Do(string of) => All(day[of]).Where(b => b.Do != null && b.W > 0 && b.H > 0).Select(b => b.Do).ToList(); List<string> Says(string of) => All(day[of]).Select(b => b.Text).ToList();
        // nobody chosen: every group can be, and it says that one has to be
        Assert.Equal(new[] { "grp:0", "grp:1", "grp:2", "grp:3" }, Do("day-t-given").Where(d => d.StartsWith("grp:"))); Assert.Contains("Select a group to talk to", Says("day-t-given")); Assert.Contains("Before the match", Says("day-t-given"));
        // the attackers chosen: their four lines take a press, the other groups too, and how the squad took its talk stays
        Assert.Equal(4, Do("day-t-group").Count(d => d.StartsWith("say:"))); Assert.Equal(new[] { "grp:0", "grp:1", "grp:3" }, Do("day-t-group").Where(d => d.StartsWith("grp:"))); Assert.Contains("Attackers listening", Says("day-t-group")); Assert.Contains(day["day-t-group"].Kids, k => k.Key.StartsWith("r"));
        // single players: the lists take the ticks, and with two chosen the lines take a press
        Assert.Contains(Do("day-t-alone"), d => d.StartsWith("say:")); Assert.Contains("2 players selected", string.Join("|", Says("day-t-alone")));
        foreach (string of in new[] { "Defenders", "Midfielders", "Attackers" }) { var f = MatchDays.OneGroup(); f.Group = System.Array.IndexOf(f.Groups, of); f.GroupKey = of; Assert.Equal(4, All(MatchGrid.Speak(f, true, 2258, 883)).Count(b => b.Do?.StartsWith("say:") == true && b.W > 0)); }
        // while FM changes from one group to the next the lines still there are the last one's: they take no press
        var t = MatchDays.OneGroup(); t.Turning = true; Assert.DoesNotContain(All(MatchGrid.Speak(t, true, 2258, 883)), b => b.Do?.StartsWith("say:") == true && b.W > 0);
        // all over: nothing to press, and it says so
        var o = MatchDays.OneGroup(); o.Says.Clear(); o.Done = true; Assert.Contains(All(MatchGrid.Speak(o, true, 2258, 883)), b => b.Text == "All team talks given");
    }

    [Fact]
    public void WhoIsSpokenToIsWhatFMHasChosen()
    {
        var all = new[] { "Squad", "Defenders", "Midfielders", "Attackers", "Individuals" }; var four = all.Skip(1).ToArray(); bool[] Open(int n) => new bool[n];
        Assert.Equal(0, DayRule.Listening(all, Open(5), -1)); Assert.Equal(-1, DayRule.Listening(all, new[] { true, false, false, false, false }, -1)); Assert.Equal(-1, DayRule.Listening(four, Open(4), -1));
        Assert.Equal(2, DayRule.Listening(four, Open(4), 2)); Assert.Equal(3, DayRule.Listening(all, Open(5), 3)); Assert.Equal(-1, DayRule.Listening(System.Array.Empty<string>(), System.Array.Empty<bool>(), -1));
        var f = MatchDays.Alone(); foreach (var m in f.Us.Eleven.Concat(f.Us.Bench)) m.Picked = false; f.Says.Clear(); Assert.Equal("Select the players to talk to", MatchGrid.Unsaid(f)); Assert.Equal("No players selected", MatchGrid.Listening(f));
        f = MatchDays.OneGroup(); f.Says.Clear(); Assert.Equal("No team talk left for this group", MatchGrid.Unsaid(f)); f.Turning = true; Assert.Equal("", MatchGrid.Unsaid(f));
    }

    // Runs 0211 and 0212: the half-time talk still said "16:45" with the season's marks, "Do it" showed nothing, the box said nobody was picked
    [Fact]
    public void AtHalfTimeTheScoreAndTheMatchsMarksAreSaid()
    {
        var day = MatchDays.Pages(2258, 891).ToDictionary(p => p.Item1, p => All(p.Item2).Where(b => b.Text != null).Select(b => b.Text).ToList());
        Assert.Contains(day["day-t-break"], s => s.StartsWith("Half-time, ")); Assert.DoesNotContain("16:45", day["day-t-break"]); Assert.Contains("7.6", day["day-t-break"]);
        Assert.Contains(All(MatchDays.Pages(2258, 891).Single(p => p.Item1 == "day-t-break").Item2), b => b.Pop && b.Tip.Any(t => t.Item2 == "Normal"));
        Assert.Contains("Applied", day["day-n-break"]); Assert.DoesNotContain("Applied", day["day-n-roda"]); Assert.Contains("Always mark tightly", day["day-n-roda"]);
        var f = new DayFacts { Settled = true }; Assert.DoesNotContain(All(MatchCardsPlan.Box(f, 2258, 945)), b => b.Text == "No team selected");
        f.Picked = true; Assert.Contains(All(MatchCardsPlan.Box(f, 2258, 945)), b => b.Text == "No team selected");
    }

    // The owner, 1 Jan 2027, of 0.55.0: "Player reactions need to be clearer what the reaction is and in a standardised layout."
    [Fact]
    public void EveryReactionIsOneOfFiveInTheSamePlaceAndAllAreCounted()
    {
        foreach (var f in new[] { MatchDays.Heard(), MatchDays.Wordy(), MatchDays.After(), MatchDays.Given() }) foreach (var (w, h) in new[] { (2258f, 883f), (1680f, 883f), (1680f, 800f) })
        {
            var page = MatchGrid.Speak(f, true, w, h); var men = f.Us.Eleven.Concat(f.Us.Bench).Where(MatchGrid.Told).ToList(); var pills = page.Kids.Where(k => k.Pop).ToList(); Assert.Equal(men.Count, pills.Count);
            foreach (var row in pills.GroupBy(p => p.Key[0])) { Assert.Single(row.Select(p => (p.W, p.H)).Distinct()); Assert.Single(row.Select(p => p.Kids.Single(k => k.Text != null).Size).Distinct()); }
            for (int i = 0; i < men.Count; i++) { Assert.Equal(MatchGrid.Ways[MatchGrid.Way(men[i])], pills[i].Kids.Single(k => k.Text != null).Text); Assert.Equal(men[i].Took, pills[i].Tip.Single().Item2); }
            var counts = Enumerable.Range(0, 5).Select(i => page.Kids.Single(k => k.Key == "c" + i).Kids.Single()).ToList(); Assert.Equal(men.Count, counts.Sum(c => int.Parse(c.Text))); Assert.Equal(men.Count, counts.Sum(c => c.Steps?.Length ?? 0));
            // one after the other, all within a second and a half, and much sooner for who clicks quickly
            Assert.Equal(pills.Count, pills.Select(p => p.Late).Distinct().Count()); Assert.True(pills.Max(p => p.Late + p.Slow) < 1.7f); f.Brisk = true; Assert.True(MatchGrid.Speak(f, true, w, h).Kids.Where(k => k.Pop).Max(p => p.Late + p.Slow) < 0.8f); f.Brisk = false; Assert.All(MatchGrid.Speak(f, true, w, h, true).Kids, k => Assert.False(k.Fade));
        }
    }
    [Theory]
    [InlineData("Looked fired-up", 5, 0)] [InlineData("Appeared inspired", 7, 0)] [InlineData("Seemed pleased", 6, 1)] [InlineData("No reaction", 4, 2)] [InlineData("Looked nervous", 21, 3)] [InlineData("Became demotivated", 21, 4)]
    public void AReactionIsPutUnderTheRightOne(string said, int level, int way) => Assert.Equal(way, MatchGrid.Way(new DayMan { Took = said, TookLevel = level }));
    // it grows past its size and comes back to it, and ends just there
    // the centre-backs stood the other way round at half time
    [Fact]
    public void TheFormationIsTheSameWayRoundAtABreak()
    {
        var pages = MatchDays.Talks(2258, 883).ToDictionary(p => p.Item1, p => p.Item2);
        Dictionary<string, (float, float)> Dots(string page) { var b = pages[page].Kids.Single(k => k.Key == "board1"); var g = b.Kids.Single(k => k.Sig == "board"); return g.Kids.Where(k => k.Live?[0] == 'n').ToDictionary(k => k.Text, k => (k.X, k.Y)); }
        var before = Dots("day-t-after"); var half = Dots("day-t-half"); var both = before.Keys.Intersect(half.Keys).ToList(); Assert.True(both.Count >= 10);
        foreach (string no in both) Assert.Equal(before[no], half[no]);
    }

    [Fact]
    public void WhatPopsInEndsAtItsSize() { Assert.Equal(0.55f, PopRule.Size(0), 0.001f); Assert.Equal(1, PopRule.Size(1), 0.001f); Assert.InRange(Enumerable.Range(0, 101).Max(i => PopRule.Size(i / 100f)), 1.01f, 1.08f); }
    // "No functionality should be removed": what was beside the talk is a press away, and goes again with the next
    [Fact]
    public void TheMatchFactsAreAPressAway()
    {
        var f = MatchDays.Roda(); var page = MatchGrid.Speak(f, true, 2258, 883); Assert.Contains(page.Kids, k => k.Do == "menu:facts"); Assert.DoesNotContain(page.Kids, k => k.Key == "table");
        page = Facts(f); foreach (string k in new[] { "table", "met", "last", "theirs", "shape", "them" }) Assert.Contains(page.Kids, b => b.Key == k); Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Distinct().Count()); Assert.Equal("menu:", page.Kids.Single(k => k.Key == "shade").Do);
    }
    // The interview in the tunnel (owner 1 Jan 2027: "Maybe there's a bit too much going on here"): the two of you, what was asked and what can be said; all the rest is a press away
    [Fact]
    public void TheInterviewHasTheRestAPressAway()
    {
        var f = MatchDays.Press(MatchDays.Roda()); Assert.NotEmpty(f.Past); string[] Keys() { var p = MatchGrid.Speak(f, false, 2258, 883); var k = p.Kids.Select(b => b.Key).ToArray(); Assert.Equal(k.Length, k.Distinct().Count()); return k; }
        var page = MatchGrid.Speak(f, false, 2258, 883); foreach (string k in new[] { "asker", "you", "question", "say", "asks" }) Assert.Contains(k, Keys()); foreach (string k in new[] { "table", "people", "others", "told", "shade" }) Assert.DoesNotContain(k, Keys());
        int said = f.Says.Sum(s => s.Head ? s.In.Count : 1); Assert.Equal(said, All(page).Count(b => b.Do?.StartsWith("say:") == true)); Assert.Equal(new[] { "menu:facts", "menu:said" }, page.Kids.Where(b => b.Do is "menu:facts" or "menu:said").Select(b => b.Do));
        f.Open = MatchGrid.FactsOpen; foreach (string k in new[] { "table", "people", "others", "shade", "shut" }) Assert.Contains(k, Keys()); f.Open = MatchGrid.SaidOpen; Assert.Contains("told", Keys()); page = MatchGrid.Speak(f, false, 2258, 883); Assert.Equal("menu:", page.Kids.Single(k => k.Key == "shade").Do);
        var words = string.Join(" ", All(page.Kids.Single(k => k.Key == "told")).Select(k => k.Text)); foreach (var (q, a) in f.Past) { Assert.Contains(q, words); Assert.Contains(a, words); }
    }
    // the owner 2 Jan 2027 on 0.59.1: "Kit numbers are misaligned". And no square for choosing where nobody is chosen: its edge left a dark dot
    [Theory, InlineData(2258, 883), InlineData(1690, 883)]
    public void A_kit_number_stands_in_the_middle_of_its_shirt(float w, float h)
    {
        int seen = 0;
        foreach (var (name, page) in MatchDays.Talks(w, h))
        {
            foreach (var b in All(page)) foreach (var shirt in (b.Kids ?? new()).Where(k => k.Shirt != null).ToList()) { var no = b.Kids[b.Kids.IndexOf(shirt) + 1]; if (!int.TryParse(no.Text, out _)) continue; seen++; Assert.True(Math.Abs(shirt.X + shirt.W / 2 - no.X - no.W / 2) < 0.6f && no.Align == 0, $"{name}: {no.Text}"); }
            foreach (var b in All(page).Where(b => b.Live == "k" && b.W == 0)) Assert.Equal(0, b.FillA);
        }
        Assert.True(seen >= 22, $"{seen} shirts");
    }
    private static Bx Facts(DayFacts f, float h = 883) { f.Open = "facts"; var p = MatchGrid.Speak(f, true, 2258, h); f.Open = ""; return p; }

    // "Won all 5" stood over four matches: the fifth had given its place to who is missing
    [Fact]
    public void TheRunIsOfTheMatchesInTheList()
    {
        var t = Facts(MatchDays.Heard()).Kids.Single(k => k.Key == "last"); int n = All(t).Count(k => k.Text is "2 - 0" or "3 - 1" or "1 - 0"); Assert.Equal(4, n); Assert.Contains(All(t), k => k.Text == "Won all 4");
        var f = MatchDays.Heard(); f.Us.H.Out.Clear(); t = Facts(f).Kids.Single(k => k.Key == "last"); Assert.Contains(All(t), k => k.Text == "Won all 5");
    }

    // Nothing that is pressed makes a panel again: what an answer, a tick, another group or a reaction changes is changed on the elements that are there (ClubView.Fresh)
    [Fact]
    public void APressChangesOnlyWhatIsThere()
    {
        foreach (bool talk in new[] { true, false })
        {
            var f = talk ? MatchDays.Alone() : MatchDays.Press(MatchDays.Roda()); Dictionary<string, string> Look() => MatchGrid.Speak(f, talk, 2258, 883).Kids.ToDictionary(k => k.Key, Shape); var was = Look();
            f.Said = talk ? f.Says[1].Text : f.Says[0].In[1].Text; if (talk) Same("an answer"); else Same("an answer", "yours"); if (!talk) continue;
            f.Us.Eleven[0].Picked = true; f.Us.Eleven[4].Picked = false; Same("a tick", "ground"); f.Us.Eleven[2].Took = "Motivated"; f.Us.Eleven[2].TookLevel = 21; Same("a reaction", "ground", "taken"); f.Us.Eleven[3].Took = "Appeared more confident and happier"; f.Us.Eleven[3].TookLevel = 7; f.Us.Bench[2].Took = "Nothing specific noted"; f.Us.Bench[2].TookLevel = 4; Same("long words for one", "ground", "taken"); f.Group = 2; var told = Look(); f.Group = 1; f.GroupKey = "Defenders"; foreach (var (k, v) in Look()) Check(told[k] == v, $"a group chosen after the reactions: {k}");
            void Same(string what, params string[] but) { var now = Look(); foreach (var (k, v) in now) if (!but.Contains(k) && !(talk && k.Length < 4 && k[0] is 'r' or 'q' or 'c' && k.Length < 4)) Check(was.TryGetValue(k, out var w) && w == v, $"{what}: {k}"); }
        }
        Said();
        // what makes ClubView make a tile again (its Sign, as far as these pages use it)
        static string Shape(Bx b) => b.Live != null ? $"[{b.Live}{(b.Draw == null ? b.Sig : "")}{(b.Edge != null ? "e" : "")}{(b.Fill != null ? "f" : "")}{b.Do}{(b.Text != null ? "t" + b.Size : "")}{b.TipTitle}{string.Concat((b.Kids ?? new()).Select(Shape))}]"
            : $"[{b.X:0.0},{b.Y:0.0},{b.W:0.0},{b.H:0.0},{b.Fill},{b.FillA},{b.Edge},{b.Text},{b.Size},{b.Ink},{b.Sig},{b.Do},{b.TipTitle}{string.Concat((b.Kids ?? new()).Select(Shape))}]";
    }

    [Fact]
    public void APageCanBeDrawnLarger()
    {
        var a = All(MatchDayPlan.Build(MatchDays.Roda(), 2258, 891)).ToList(); var b = All(MatchDayPlan.Build(MatchDays.Roda(), 2258, 891).Zoom(1.4f)).ToList();
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].X * 1.4f, b[i].X, 0.01f); Assert.Equal(a[i].W * 1.4f, b[i].W, 0.01f); Assert.Equal(a[i].H * 1.4f, b[i].H, 0.01f); Assert.Equal(a[i].Size * 1.4f, b[i].Size, 0.01f);
        }
        var seen = new List<float>(); new Bx { Draw = p => p.Disc(2, 3, 4, 0, 1) }.Zoom(2).Draw(new Spy(seen));
        Assert.Equal(new float[] { 4, 6, 8 }, seen);
    }
    private sealed class Spy : IPen
    {
        private readonly List<float> _to; public Spy(List<float> to) { _to = to; }
        public void Disc(float x, float y, float r, uint c, float a) => _to.AddRange(new[] { x, y, r });
        public void Rect(float x, float y, float w, float h, uint c, float a) { } public void Line(float x0, float y0, float x1, float y1, uint c, float a, float width, bool dashed) { }
        public void Path(float[] xy, uint c, float a, float width, bool closed) { } public void Area(float[] xy, uint c, float a) { } public void Ring(float x, float y, float r, uint c, float a, float width) { }
    }

    // 0.21.7: two good reactions stood in amber among the uneasy ones
    [Theory]
    [InlineData("Looked fired-up", 5, 1)]
    [InlineData("Seemed a little happier", 6, 1)]
    [InlineData("Seemed a little unhappier", 21, -1)]
    [InlineData("Became demotivated", 21, -1)]
    [InlineData("Looked nervous", 21, -2)]
    [InlineData("No reaction", 5, 0)]
    [InlineData("Listened passionately", 7, 1)]        // 0.46.1: counted as mixed
    [InlineData("Listened keenly", 6, 1)]
    [InlineData("Listened intently", 6, 1)]
    [InlineData("Listened to every word", 7, 1)] [InlineData("Listened politely", 4, 0)] [InlineData("Listened half-heartedly", 2, -1)]
    [InlineData("Beunruhigt", 6, -2)]                  // a mood, in words we don't know: FM's scale of a match
    public void AReactionCountsAsWhatItsWordsSay(string said, int level, int tone) => Assert.Equal(tone, DayRule.Tone(said, level, true));

    // 0.46.1, a test save: the Premier League ended at 19th on both pages
    [Theory, InlineData(18), InlineData(20)]
    public void EveryClubOfALeagueStandsInItsTable(int clubs)
    {
        foreach (float h in new[] { 883f, 884, 888, 891 })
        {
            var news = Tile(MatchDayPlan.Build(MatchDays.Clubs(clubs), 2258, h)); Assert.Equal(Enumerable.Range(1, clubs).Select(n => n.ToString()), Places(news, 8));
            var talk = Tile(Facts(MatchDays.Clubs(clubs), h)); Assert.Equal(Enumerable.Range(1, clubs).Select(n => n.ToString()), Places(talk, 5));
            foreach (var t in new[] { news, talk }) { var rows = t.Kids.Where(k => k.Kids != null && k.W > t.W - 5 && k.H < 40).ToList(); Assert.Equal(clubs, rows.Count); Assert.All(rows, r => Assert.True(r.H >= 19 && r.Y + r.H <= t.H + 0.5f, $"{clubs} clubs at {h}: a row of {r.H} at {r.Y} in {t.H}")); }
        }
    }
    // 24 don't fit: rows that can be read, ours among them
    [Fact]
    public void ALargerLeagueShowsThePartWithUsInIt()
    {
        var f = MatchDays.Clubs(24); foreach (var r in f.Table) r.Ours = r.Pos == 22;
        foreach (var t in new[] { Tile(MatchDayPlan.Build(f, 2258, 884)), Tile(Facts(f, 884)) }) { var rows = t.Kids.Where(k => k.Kids != null && k.W > t.W - 5 && k.H < 40).ToList(); Assert.InRange(rows.Count, 15, 20); Assert.All(rows, r => Assert.True(r.H >= 19)); Assert.Contains(All(t), k => k.Text == "22"); }
    }
    private static Bx Tile(Bx page) => page.Kids.Single(k => k.Key == "table");
    private static IEnumerable<string> Places(Bx t, float x) => t.Kids.Where(k => k.Kids != null).SelectMany(k => k.Kids).Where(k => k.X == x && k.Text is { Length: > 0 } s && s.All(char.IsDigit)).Select(k => k.Text);

    [Fact]
    public void OrdersAreSaidInAFewWords()
    {
        Assert.Equal("Tight marking, press more", DayRule.Orders(new[] { "Tight marking", "Press more", "Normal", "" }));
        Assert.Equal("", DayRule.Orders(new[] { "None", "Default", null, "-" }));
        Assert.Equal("Mark tightly, press, show onto weaker foot", DayRule.Orders(new[] { DayRule.Order(0, 2, ""), DayRule.Order(1, 2, ""), DayRule.Order(2, 0, ""), DayRule.Order(3, 1, "Weaker foot") }));
        Assert.Equal("Don't press, tackle hard", DayRule.Orders(new[] { DayRule.Order(0, 0, ""), DayRule.Order(1, 1, ""), DayRule.Order(2, 3, ""), DayRule.Order(3, 0, "-") }));
        Assert.Equal("Show onto left foot", DayRule.Orders(new[] { "", "", "", "Show onto left foot" }));
    }

    // All that is wrong at once, not the first alone
    private readonly List<string> _wrong = new();
    private void Check(bool good, string what) { if (!good) _wrong.Add(what); }
    private void Said() => Assert.True(_wrong.Count == 0, $"{_wrong.Count}:\n" + string.Join("\n", _wrong.Distinct().Take(40)));

    // (what a list that scrolls has further down isn't in view)
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => All(k).Prepend(k));

    [Fact]
    public void AReasonStandsBesideHowHeIs()
    {
        Assert.Equal(("Doubtful", "Moderate calf muscle strain"), Assert.Single(MatchDayPlan.Reason("Doubtful, moderate calf muscle strain")));
        Assert.Equal(("", "Twisted ankle"), Assert.Single(MatchDayPlan.Reason("Twisted ankle")));
        Assert.Equal(("", "Out, 3 weeks"), Assert.Single(MatchDayPlan.Reason("Out, 3 weeks")));
    }
}
