using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Home in its two layouts: every box inside the one it stands in, no tile over another or over FM's own two, the page full, every line
// whole, for each kind of day, at the sizes the page can have; and what the match at the top says on which day.
public class HomePlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 889f }, new object[] { 1960f, 840f }, new object[] { 2257.5f, 889f }, new object[] { 2061f, 940f }, new object[] { 3000f, 1200f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndThePageIsFull(float w, float h)
    {
        foreach (var (name, page) in Homes.Pages(w, h))
        {
            Inside(name, page, w, h);
            int design = "abcdef".IndexOf(name[5]); bool news = design < 2;
            var cells = HomePlan.Cells(design, w, h);
            var all = page.Kids.Where(k => k.Key != "newshead").Select(k => (k.Key, k.X, k.Y, k.W, k.H)).ToList();   // that one stands on FM's news
            Assert.Equal(news, page.Kids.Any(k => k.Key == "newshead"));
            void Fm(string key, HomePlan.Cell c) => all.Add((key, c.X, c.Y, c.W, c.H));
            Fm("fm messages", cells.Messages); if (news) Fm("fm news", cells.News); else Assert.Equal(0, cells.News.W);
            if (all.All(a => a.Key != "week") && cells.Week.W > 0) Fm("fm week", cells.Week);
            Assert.Equal(new[] { 7, 7, 6, 6, 7, 5 }[design], all.Select(a => a.Key).Distinct().Count()); Assert.Equal(all.Count, all.Select(a => a.Key).Distinct().Count());
            foreach (var a in all) foreach (var b in all)
                if (a.Key != b.Key) Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{name}: {a.Key} and {b.Key}");
            Assert.Equal(14, all.Min(a => a.X), 1f); Assert.Equal(12, all.Min(a => a.Y), 1f);
            Assert.Equal(w - 14, all.Max(a => a.X + a.W), 1f); Assert.Equal(h - 12, all.Max(a => a.Y + a.H), 1f);
            // nothing left empty but the gaps
            float room = (w - 28 + 12) * (h - 24 + 12), used = all.Sum(a => (a.W + 12) * (a.H + 12));
            Assert.InRange(used / room, 0.998f, 1.002f);
            // FM's messages have five buttons and four signs in their head
            Assert.True(cells.Messages.W >= 460);
            Assert.All(all.Where(a => a.Key.StartsWith("fm")), a => Assert.True(a.W >= 390 && a.H >= 130, $"{name}: {a.Key} {a.W} x {a.H}"));
        }
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in (b.Clip ? null : b.Kids) ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Assert.True(k.W > 0 && k.H > 0, here + $" is {k.W} x {k.H}");
                Assert.True(k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && k.Y + k.H <= ih + 1.5f, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                Inside(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    // The owner 23 Dec 00:32: "names should never appear cut off"
    [Theory, MemberData(nameof(Sizes))]
    public void EveryLineIsWhole(float w, float h)
    {
        foreach (var (name, page) in Homes.Pages(w, h)) foreach (var k in All(page).Where(k => !string.IsNullOrEmpty(k.Text)))
        {
            if (k.Wrap) Assert.True(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1.5f, $"{name}: \"{k.Text}\" wraps past {k.H}");
            else if (k.Narrow) Assert.True(HomePlan.Slim(k.Text, k.Size) <= k.W + 1.5f || k.Size <= 16.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
            else Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
    }

    // 0.46.2: "Doubtful, doubt, moderate calf muscle strain"
    [Fact]
    public void HowItIsWithAPlayerIsSaidOnce()
    {
        Assert.Equal("Doubtful, moderate calf muscle strain", ReportPlan.Read("Joelinton doubtful (moderate calf muscle strain)", "").Said);
        Assert.Equal("Doubtful", ReportPlan.Read("Joelinton doubtful", "").Said); Assert.Equal("Out", new Absent().Said); Assert.Equal("Out 1 - 2 days", new Absent { Why = "Out 1 - 2 days", State = 1 }.Said);
        foreach (var (name, page) in Homes.Pages().Concat(Homes.CardPages())) foreach (var k in All(page))
            foreach (string s in (k.Tip ?? new()).Select(t => t.Item2).Append(k.Text ?? "")) Assert.False(System.Text.RegularExpressions.Regex.Matches(s ?? "", "doubt", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count > 1, $"{name}: {s}");
    }

    // The owner on 0.55: Home stood still behind the pop-up while on holiday. Its news is then drawn where FM's tile is, and only then
    [Fact]
    public void On_a_holiday_the_news_stands_in_the_place_of_FMs()
    {
        var f = Homes.Days(); var l = Enumerable.Range(0, 6).Select(i => new CompStory { Title = "Story " + i, Age = "Today" }).ToList();
        for (int d = 0; d < LayoutRule.Home.Names.Length; d++) foreach (var (w, h) in new[] { (2061f, 889f), (1640f, 860f) })
        {
            Assert.DoesNotContain(HomePlan.Build(f, d, w, h).Kids, k => k.Key == "news");
            var t = HomePlan.Build(f, d, w, h, l).Kids.FirstOrDefault(k => k.Key == "news"); Assert.Equal(HomePlan.HasNews(d), t != null);
            var c = HomePlan.Cells(d, w, h).News; Assert.Equal(HomePlan.HasNews(d), c.W > 0);
            if (t == null) continue;
            Assert.True(t.X >= c.X && t.Y > c.Y && t.X + t.W <= c.X + c.W && t.Y + t.H <= c.Y + c.H); Assert.Contains(t.Kids, k => k.Text == "Story 0");
            Assert.All(t.Kids, k => Assert.True(k.Y >= -1 && k.Y + k.H <= t.H + 1));
        }
    }

    // A name is FM's own link, whose letters run wider: "Gabriel" was "Gabri..." with half its column free (0.46.1, Numbers)
    [Theory, InlineData("Gabriel"), InlineData("Martin \u00d8degaard"), InlineData("Mart\u00edn Zubimendi"), InlineData("Bruno Guimar\u00e3es"), InlineData("Bukayo Saka"), InlineData("Kepa Arrizabalaga")]
    public void A_players_name_has_the_room_FM_draws_it_in(string name)
    {
        int seen = 0;
        for (int d = 0; d < LayoutRule.Home.Names.Length; d++)
        {
            var f = Homes.Days(); foreach (var p in f.Leads.Select(l => l.P).Concat(f.More.Best.Select(b => b.P)).Concat(f.Made.Select(m => m.P))) p.Name = p.Raw = name;
            foreach (var k in All(HomePlan.Build(f, d, 2061, 889)).Where(k => k.Link?.Name == name && !k.Wrap && !k.Narrow))
            { seen++; Assert.True(Sheet.Drawn(k.Text, k.Size) <= k.W + 0.5f, $"layout {d}: \"{k.Text}\" at {k.Size} in {k.W}, FM draws {Sheet.Drawn(k.Text, k.Size)}"); if (name == "Gabriel") Assert.Equal(name, k.Text); }
        }
        Assert.True(seen > 8);
    }

    // What comes up under the mouse (owner 23 Dec 19:49, on 0.18.0, a date over three lines running into the next line: "Pop ups need work")
    [Theory, InlineData(2061, 889), InlineData(2226, 889), InlineData(2258, 860)]
    public void An_injured_player_among_yours_says_so_in_every_look_and_the_rest_do_not(int w, int h)
    {
        int seen = 0;
        foreach (var (name, page) in Homes.Pages(w, h).Where(p => p.Item1.EndsWith("days") || p.Item1.EndsWith("long")))
        {
            if (!All(page).Any(k => k.Text == "Best rating")) continue;
            var said = All(page).Where(k => k.Ink == Olr.BadText && k.Text is { } t && (t.StartsWith("Out") || t == "Injured")).ToList(); seen++;
            Assert.True(said.Count == (name.EndsWith("days") ? 2 : 5), $"{name}: {said.Count}");
        }
        Assert.True(seen >= 4, $"{seen}");
    }

    [Fact]
    public void EveryCardHoldsAllItSaysAndNoLineLiesOnAnother()
    {
        var all = Homes.Cards().ToList();
        Assert.True(all.Count > 30);
        foreach (var (name, c) in all)
        {
            Assert.InRange(c.W, 250, 480); Assert.InRange(c.H, 60, 620);
            var words = All(c).Where(k => !string.IsNullOrEmpty(k.Text)).ToList();
            foreach (var k in words)
            {
                Assert.True(k.X >= 0 && k.Y >= 0 && k.X + k.W <= c.W && k.Y + k.H <= c.H, $"{name}: \"{k.Text}\" leaves its card");
                if (k.Wrap) Assert.True(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1, $"{name}: \"{k.Text}\" wraps past its room");
                else Assert.True((k.Narrow ? HomePlan.Slim(k.Text, k.Size) : Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f) <= k.W + 1.5f, $"{name}: \"{k.Text}\" in {k.W}");
                foreach (var o in words) if (o != k) Assert.False(k.X < o.X + o.W && o.X < k.X + k.W && k.Y + 2 < o.Y + o.H - 2 && o.Y + 2 < k.Y + k.H - 2, $"{name}: \"{k.Text}\" on \"{o.Text}\"");
            }
        }
    }

    [Fact]
    public void ACardStandsUnderWhatItIsAboutAndStaysOnThePage()
    {
        Assert.Equal((310f, 158f), TipRule.Under(400, 100, 200, 50, 380, 200, 2061, 889));
        Assert.Equal((8f, 158f), TipRule.Under(0, 100, 200, 50, 380, 200, 2061, 889));
        Assert.Equal((2061 - 380 - 8f, 592f), TipRule.Under(1950, 800, 100, 60, 380, 200, 2061, 889));
    }

    [Fact]
    public void AMatchAwayIsShownWithTheHomeSideFirst()
    {
        var f = Homes.Days(); var g = f.Games.First(q => q.Opp.Name == "NAC" && q.Over);
        string[] said = All(HomePlan.MatchCard(f, g)).Where(k => k.Text != null).Select(k => k.Text).ToArray();
        Assert.Contains("0 - 3", said);
        Assert.True(Array.IndexOf(said, "NAC") < Array.IndexOf(said, "Roda JC Kerkrade"));
        g = f.Games.Last(q => q.Opp.Name == "NAC");
        Assert.Contains("12th in the Eredivisie, 8 points", HomePlan.Known(f, g));
        Assert.Contains("Last meeting: won 3 - 0 on 5 September", HomePlan.Known(f, g));
    }

    // 0.48.0: the last match read 2 - 1 with Arsenal first, its pop-up 1 - 2 with Newcastle first
    [Fact]
    public void EveryLayoutHasAMatchInTheOrderOfItsPopUp()
    {
        foreach (var make in new Func<HomeFacts>[] { Homes.Days, Homes.After }) foreach (bool home in new[] { true, false })
        {
            var f = make(); var g = f.Face == 1 ? f.Last : f.Next; g.Home = home;
            if (g.Over) { g.Score = "2 - 1"; g.Result = 1; }
            string first = home ? f.Us.Team.Name : f.Opp.Team.Name, second = home ? f.Opp.Team.Name : f.Us.Team.Name, score = home ? "2 - 1" : "1 - 2";
            for (int d = 0; d < LayoutRule.Home.Names.Length; d++)
            {
                if (All(HomePlan.Build(f, d, 2061, 889)).FirstOrDefault(k => k.Key == "stage") is not { } stage) continue;
                var badges = All(stage).Where(k => k.Badge != null && k.Faint == 1 && k.W is > 80 and < 171).OrderBy(k => k.X).Select(k => k.Badge.Name).ToArray();
                Assert.Equal(new[] { first, second }, badges);
                if (g.Over) Assert.Contains(All(stage), k => k.Text == score);
            }
            if (!g.Over) continue;
            Assert.Contains(All(HomePlan.MatchCard(f, g)), k => k.Text == score);
        }
    }

    [Fact]
    public void AMatchNotYetPlayedHasNoScore()
    {
        var g = new Game { One = new("Aston Villa"), Two = new("Sunderland"), OneN = 0, TwoN = 0, Time = "17:30", Result = 2 };
        g.Side(n => n == "Sunderland"); Assert.Equal("", g.Score); Assert.Equal(2, g.Result);
        g.Over = true; g.Side(n => n == "Sunderland"); Assert.Equal("0 - 0", g.Score);
        Assert.False(DayRule.Began(false, 0, 0)); Assert.False(DayRule.Began(true, double.NaN, 0)); Assert.True(DayRule.Began(true, 0, 0)); Assert.True(DayRule.Began(false, 0, 1));
    }

    // The owner's picture of 0.18.0: "Chance", "Out" and "In" in the week, for "Chance Creation", "Out of Possession" and "In Possession"
    [Theory, MemberData(nameof(Sizes))]
    public void ASessionsNameIsNeverCut(float w, float h)
    {
        var f = Homes.Days();
        for (int d = 0; d < LayoutRule.Home.Names.Length; d++)
        {
            if (d is 3 or 4 or 5) continue;                 // no week tile
            string said = " " + string.Join(" ", All(HomePlan.Build(f, d, w, h).Kids.First(k => k.Key == "week")).Where(k => k.Text != null).Select(k => k.Text)) + " ";
            foreach (var s in f.Week.SelectMany(x => x.Sessions).Where(s => s.Kind != 7)) Assert.Contains($" {s.Name} ", said);
        }
    }

    // 0.47.2 at 16:9: "Out Of Possession S..." in letters half as high as the others'
    [Fact]
    public void ALongSessionsNameIsReadAt16x9()
    {
        var f = Homes.Days(); string[] names = { "Out Of Possession Shape", "Out Of Possession Structure", "Out Of Possession Set Pieces" };
        int n = 0; foreach (var s in f.Week.SelectMany(x => x.Sessions).Where(s => s.Kind != 7)) s.Name = names[n++ % 3];
        var said = All(HomePlan.Build(f, 0, 2061, 1111).Kids.First(k => k.Key == "week")).Where(k => k.Text != null).ToList();
        foreach (var name in names) Assert.Contains(name, string.Join(" ", said.Select(k => k.Text)));
        Assert.All(said.Where(k => names.Any(q => q.Contains(k.Text))), k => Assert.True(k.Size >= 9, $"{k.Text} at {k.Size}"));
    }

    [Fact]
    public void ScreensNarrowerThanAnUltrawideKeepFmsTiles()
    {
        Assert.True(HomePlan.Fits(2061, 889)); Assert.True(HomePlan.Fits(2257.5f, 889));
        Assert.False(HomePlan.Fits(1680, 889)); Assert.False(HomePlan.Fits(2061, 700));
    }

    [Fact]
    public void NothingIsSaidToBeMissingBeforeFmHasAnswered()
    {
        for (int d = 0; d < LayoutRule.Home.Names.Length; d++)
        {
            string[] Said(HomeFacts f) => All(HomePlan.Build(f, d, 2061, 889)).Where(b => b.Text != null).Select(b => b.Text).ToArray();
            Assert.DoesNotContain(Said(new HomeFacts()), s => s.StartsWith("No"));
            Assert.Contains("No fixture scheduled", Said(new HomeFacts { Settled = true }));
        }
    }

    [Fact]
    public void WhatTheTopSaysGoesByTheDay()
    {
        Game On(string day, bool over) => new() { Day = day, Over = over, Score = over ? "2 - 0" : "", Opp = new Named { Name = "x" } };
        int Face((int, int, int) today, params Game[] g) { var f = new HomeFacts { Today = today, Settled = true }; f.Games.AddRange(g); return f.Face; }
        Assert.Equal(0, Face((2033, 10, 6), On("18/9/2033", true), On("9/10/2033", false)));
        Assert.Equal(1, Face((2033, 9, 19), On("18/9/2033", true), On("9/10/2033", false)));
        Assert.Equal(1, Face((2033, 9, 18), On("18/9/2033", true), On("9/10/2033", false)));
        Assert.Equal(0, Face((2033, 9, 19), On("18/9/2033", true), On("20/9/2033", false)));     // one tomorrow comes first
        Assert.Equal(2, Face((2033, 7, 1), On("20/5/2033", true), On("7/8/2033", false)));
        Assert.Equal(2, Face((2033, 6, 1)));
    }

    [Fact]
    public void TheLastMeetingIsSaidInWords()
    {
        var f = Homes.Days();
        Assert.Equal(("Eredivisie at Euroborg", "Last meeting: won 2 - 1, on 1 May"), HomePlan.About(f));
        f.Meeting.Score = "1 - 3"; f.Meeting.Result = -1; f.Meeting.Day = "28/12/2032";
        Assert.Equal("Last meeting: lost 1 - 3, on 28 December 2032", HomePlan.About(f).Before);
        f.Meeting.Score = "0 - 0"; f.Meeting.Result = 0;
        Assert.Equal("Last meeting: 0 - 0, on 28 December 2032", HomePlan.About(f).Before);
        Assert.Equal("In 3 days", HomePlan.InDays(f));
        f.Today = (2033, 10, 8); Assert.Equal("Tomorrow", HomePlan.InDays(f));
        f.Today = (2033, 10, 9); Assert.Equal("Today", HomePlan.InDays(f));
    }

    [Theory]
    [InlineData("Attacking Wings", 3)] [InlineData("Defending Set Pieces", 5)] [InlineData("Match Tactics", 2)] [InlineData("Rest", 6)] [InlineData("Travel", 6)]
    [InlineData("Physical", 1)] [InlineData("Goalkeeping", 8)] [InlineData("Defensive Shape", 4)] [InlineData("Quelque chose", 0)]
    public void ASessionHasItsColour(string name, int kind) => Assert.Equal(kind, HomePlan.KindOf(name));

    [Fact]
    public void TheBarsAreSharesOfTheWhole()
    {
        var (left, used) = HomePlan.Parts(9.17e6, 299e6, 125e3, 1.2e6);
        Assert.Equal(0.03, left, 2); Assert.Equal(0.91, used, 2);
        (left, used) = HomePlan.Parts(double.NaN, 1, -20e3, 1.2e6);
        Assert.True(double.IsNaN(left)); Assert.Equal(1, used);
    }

    [Fact]
    public void ALongTableIsShownRoundYourOwnRow()
    {
        var all = Enumerable.Range(1, 36).Select(i => new CompRow { Pos = i, Ours = i == 33 }).ToList();
        var near = HomePlan.Near(all, 24);
        Assert.Equal((24, 13, 36), (near.Count, near[0].Pos, near[^1].Pos));
        Assert.Contains(near, r => r.Ours);
    }

    [Fact]
    public void AClubsBlockIsNeverGreyWhereItHasAColour()
    {
        Assert.Equal((0xE9C31Bu, 0x15181Bu), HomePlan.Colours(new HomeSide { One = 0xE9C31B, Two = 0x15181B }));
        Assert.Equal((0xD0142Cu, 0xF2F2F2u), HomePlan.Colours(new HomeSide { One = 0xF2F2F2, Two = 0xD0142C }));
        Assert.Equal((0x15181Bu, 0xF2F2F2u), HomePlan.Colours(new HomeSide { One = 0x15181B, Two = 0xF2F2F2 }));   // black and white: as the shirt is
        var (a, b) = HomePlan.Colours(new HomeSide { One = 0x1766B0, Two = 0x1A6AB4 });
        Assert.True(HomePlan.Apart(a, b) >= 40);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void ABlockStaysInItsBoxAndIsRoundOnlyOutside(bool right, bool foot)
    {
        var v = HomePlan.Shape(100, 60, 7, right, foot); var at = Enumerable.Range(0, v.Length / 2).Select(i => (X: v[2 * i], Y: v[2 * i + 1])).ToList();
        Assert.All(at, q => Assert.True(q.X is >= -0.01f and <= 100.01f && q.Y is >= -0.01f and <= 60.01f));
        float outer = right ? 100 : 0, inner = 100 - outer;
        Assert.Contains((inner, 0f), at); Assert.Contains((inner, 60f), at);
        Assert.DoesNotContain((outer, 0f), at); Assert.Equal(!foot, at.Contains((outer, 60f)));
    }

    [Fact]
    public void ThereIsNoBlockBeforeTheClubIsKnown()
    {
        var t = new Bx(); HomePlan.Blocks(t, 500, 100, 120, new HomeSide(), new HomeSide(), 7, true); Assert.Null(t.Kids);
        HomePlan.Blocks(t, 500, 100, 120, new HomeSide { One = 0xE9C31B }, new HomeSide { One = 0x0E8F58 }, 7, true);
        Assert.Equal(new[] { 0f, 500 - 120 - HomePlan.Trim }, t.Kids.Select(k => k.X));
    }

    // The owner 27 Dec 13:2x on 0.42.0: "Clicking the fixture listed should take you to that fixture under fixture schedule."
    [Fact]
    public void AFixtureLeadsToItselfInTheSchedule()
    {
        foreach (var name in new[] { "home-a", "home-f" })       // the row under the match, and the month
        {
            var all = Homes.Pages(2061, 889).Where(q => q.Item1.StartsWith(name)).SelectMany(q => All(q.Item2)).Where(b => b.Do?.StartsWith(HomePlan.Fixture) == true).ToList();
            Assert.NotEmpty(all);
            Assert.All(all, b => Assert.True(int.Parse(b.Do[HomePlan.Fixture.Length..]) > 20000000));
        }
        Assert.Equal("go:fixture:20330918", HomePlan.ToFixture(new Game { Day = "18/9/2033" })); Assert.Equal("go:fixtures", HomePlan.ToFixture(new Game()));
        Assert.Equal(2, HomePlan.RowOn(new[] { "8/9/2033", null, "18/9/2033" }, 20330918)); Assert.Equal(-1, HomePlan.RowOn(new[] { "8/9/2033", null }, 20330918)); Assert.Equal(-1, HomePlan.RowOn(new string[] { null, "" }, 0));
    }

    // The owner 25 Dec 18:32: "Put the match result colour strip on the bottom of the fixture."
    [Fact]
    public void AResultsStripRunsAlongTheBottomOfItsFixture()
    {
        int seen = 0;
        foreach (var (name, page) in Homes.Pages(2061, 889).Where(q => q.Item1.StartsWith("home-a")))
            foreach (var row in All(page).Where(b => b.Kids?.Any(k => k.Do == null && k.Kids?.Any(q => q.Do?.StartsWith(HomePlan.Fixture) == true && q.Card != null) == true) == true))
            {
                var played = row.Kids.Where(k => k.Kids?.Any(q => q.Text?.Contains(" - ") == true) == true).ToList();
                var strips = row.Kids.Where(k => k.Clip).SelectMany(k => k.Kids ?? new()).ToList();
                Assert.Equal(played.Select(k => (k.X, k.W)), strips.Select(k => (k.X, k.W)));
                Assert.All(strips, k => Assert.Equal(row.H, k.Y + k.H)); seen += strips.Count;
            }
        Assert.True(seen > 0);
        var c = HomePlan.MatchCard(new HomeFacts(), new Game { Opp = new Named("Utrecht"), Over = true, Result = 1, Score = "2 - 0", Day = "18/9/2033", Home = true });
        var strip = Assert.Single(c.Kids, k => k.H == 3); Assert.Equal(c.H - 2, strip.Y + strip.H);
    }

    // The owner 24 Dec 22:27 of the drawing "Club field": "That's the one I wanted"
    [Fact]
    public void AFieldHoldsItsClubsBadgeLargeAndFaintAndEndsInItsColour()
    {
        var t = new Bx(); HomePlan.Fields(t, 900, 120, 380, new HomeSide(), new HomeSide(), 7, true); Assert.Null(t.Kids);   // not known yet
        HomeSide Side(string name, uint one) => new() { Team = new Named(name), One = one };
        HomePlan.Fields(t, 900, 120, 380, Side("Roda", 0xE9C31B), Side("Groningen", 0x0E8F58), 7, true);
        Assert.Equal(new[] { 0f, 0, 900 - 380 - HomePlan.Rim, 900 - 380 }, t.Kids.Select(k => k.X));
        Assert.All(t.Kids, k => Assert.True(k.X >= 0 && k.X + k.W <= 900 && k.H == 120));
        var marks = t.Kids.Where(k => k.Clip).ToList(); Assert.Equal(new[] { "Roda", "Groningen" }, marks.Select(k => Assert.Single(k.Kids).Badge.Name));
        Assert.All(marks, k => { var b = k.Kids[0]; Assert.True(b.Faint is > 0 and < 0.3f && b.W > k.H && b.X < k.W && b.X + b.W > 0); });
        // towards the middle of the header on both sides
        Assert.True(marks[0].Kids[0].X > 380 / 2); Assert.True(marks[1].Kids[0].X < 0);
        // in a narrow one behind the sharp badge
        t = new Bx(); HomePlan.Fields(t, 900, 120, 130, Side("Roda", 0xE9C31B), null, 7, true); var mid = t.Kids[1].Kids[0]; Assert.Equal(65, mid.X + mid.W / 2, 1f);
    }

    [Theory]
    [InlineData(0xFFFFFFu)] [InlineData(0x000000u)] [InlineData(0xFFE600u)] [InlineData(0xE30613u)] [InlineData(0x6CABDDu)] [InlineData(0x00FF66u)] [InlineData(0xFF7A00u)]
    public void WordsAreReadableOnAnyClubsField(uint ink)
    {
        double Light(uint c) { double Q(uint v) { double q = (v & 255) / 255.0; return q <= 0.04045 ? q / 12.92 : Math.Pow((q + 0.055) / 1.055, 2.4); } return 0.2126 * Q(c >> 16) + 0.7152 * Q(c >> 8) + 0.0722 * Q(c); }
        double On(uint word, uint ground) => (Light(word) + 0.05) / (Light(ground) + 0.05);
        uint field = HomePlan.FieldGround(ink), lit = Sheet.Mix(field, 0xFFFFFF, 0.16);   // the lightest a badge can make it
        Assert.True(On(0xFFFFFF, field) >= 4.5, $"name: {On(0xFFFFFF, field):0.0}"); Assert.True(On(HomePlan.OnField, field) >= 4.5, $"line: {On(HomePlan.OnField, field):0.0}");
        Assert.True(On(0xFFFFFF, lit) >= 3, $"name on the badge: {On(0xFFFFFF, lit):0.0}");
    }

    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => All(k).Prepend(k));

    [Fact]
    public void TheBoardroomSaysWhatIsKnownAndLeavesOutWhatIsNot()
    {
        var m = new HomeExtra();
        HomeFill.Boardroom(m, new RailFacts(), null);
        Assert.Empty(m.Deals); Assert.Empty(m.Mood); Assert.Empty(m.Ends); Assert.False(m.EndsIn); Assert.Equal("", m.Balance); Assert.Equal("", m.Forecast);

        var r = new Recruiting { Today = (2033, 10, 6), OwnIn = true }; r.Purse.Sign = "\u00a3"; r.Purse.Per = "p/w";
        Prospect Own(string name, int y, int mth, double wage, Action<Prospect> also = null) { var p = new Prospect { End = (y, mth, 30), Wage = wage }; p.P.Name = name; also?.Invoke(p); r.Own.Add(p); return p; }
        Own("Late", 2036, 6, 90000); Own("Next", 2035, 6, 42000); Own("Soon", 2034, 6, 18500); Own("Dearer", 2034, 6, 31000); Own("Lent", 2034, 6, 5000, p => p.LoanIn = true); Own("Signed", 2034, 6, 1000, p => p.Renewed = true);
        var f = new RailFacts { Sign = "\u00a3", Balance = -2e6, Forecast = -12.4e6, DealsIn = true, ToAnswer = 2, Window = "Closed", Board = 8, Fans = 4, Vacancies = 3, SecurityWord = "Very Secure", Security = 6, ContractEnd = "30/6/2036", Fair = true };
        HomeFill.Boardroom(m, f, r);
        Assert.Equal(new[] { "Dearer", "Soon", "Signed", "Next" }, m.Ends.Select(e => e.P.Name));
        Assert.Equal(new[] { true, true, false, false }, m.Ends.Select(e => e.Soon));
        Assert.Equal("June 2034", m.Ends[0].When); Assert.EndsWith("p/w", m.Ends[0].Wage);
        Assert.StartsWith("Projected loss", m.ForecastSaid); Assert.Equal("Overdrawn", m.BalanceSaid); Assert.DoesNotContain("-", m.Forecast);
        Assert.Equal(("2", -1), (m.Deals[0].Value, m.Deals[0].Good)); Assert.Equal("Closed", m.Deals[1].Value); Assert.Equal(2, m.Deals.Count);
        Assert.Equal(new[] { 1, -1, 1, 1, 0, -1 }, m.Mood.Select(q => q.Good)); Assert.Equal("June 2036", m.Mood[4].Value);
        string mark = HomeFill.Mark(m); f.ToAnswer = 1; HomeFill.Boardroom(m, f, r); Assert.NotEqual(mark, HomeFill.Mark(m));
    }
}
