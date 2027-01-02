using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The match on one grid: the page, the strip of your squad, a player, the panels beside a highlight and Tactics. Boxes stand in what holds them, panels apart,
// nothing is live twice in a tile, a press and a drag find what is drawn there, and what can be chosen is what FM's lists have.
[Collection("the scale")]      // compares colours of the chosen set, which ScaleTests changes
public class MatchGridTests
{
    private readonly HashSet<string> _bad = new();
    private void Check(bool ok, string what) { if (!ok) _bad.Add(what); }
    private void Said() => Assert.True(_bad.Count == 0, _bad.Count + ":\n" + string.Join("\n", _bad.Take(int.TryParse(Environment.GetEnvironmentVariable("OLR_ALL"), out int most) ? most : 14)));
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    private static bool Cross(Bx a, Bx b) => a.X + 0.5f < b.X + b.W && b.X + 0.5f < a.X + a.W && a.Y + 0.5f < b.Y + b.H && b.Y + 0.5f < a.Y + a.H;
    private static StageFacts Late() => MatchGrids.Told(MatchStages.Late());
    private void Inside(string at, Bx b, float iw, float ih)
    {
        foreach (var k in (b.Clip ? null : b.Kids) ?? new()) { Check(k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && k.Y + k.H <= ih + 1.5f, $"{at}: {k.Key}{k.Text} {k.X:0},{k.Y:0} {k.W:0}x{k.H:0} in {iw:0}x{ih:0}"); if (k.Do != null || k.Kids is { Count: > 2 }) Inside($"{at}/{k.Key}", k, k.W, k.H); }
    }
    private void Lives(string at, Bx page)
    {
        foreach (var t in page.Kids) { var l = All(t).Where(k => !string.IsNullOrEmpty(k.Live)).Select(k => k.Live).ToList(); foreach (var d in l.GroupBy(x => x).Where(g => g.Count() > 1)) Check(false, $"{at}/{t.Key}: {d.Key} is live {d.Count()} times"); }
        foreach (var d in page.Kids.GroupBy(t => t.Key).Where(g => g.Count() > 1)) Check(false, $"{at}: two tiles {d.Key}"); Check(page.Kids.All(t => !string.IsNullOrEmpty(t.Key)), $"{at}: a tile without a name");
    }

    public static IEnumerable<object[]> Rooms() => new[] { new object[] { 2258f, 750f }, new object[] { 2100f, 700f }, new object[] { 2560f, 860f }, new object[] { 2258f, 700f }, new object[] { 1680f, 750f }, new object[] { 1680f, 786f }, new object[] { 1640f, 700f }, new object[] { 1850f, 750f } };
    [Theory, MemberData(nameof(Rooms))]
    public void PanelsOfThePageAreApartAndOnTheSameLines(float w, float h)
    {
        foreach (var f in new[] { MatchStages.Late(), MatchStages.Start(), new StageFacts() })
        {
            var page = MatchGrid.Build(f, w, h); Lives("page", page); foreach (var t in page.Kids) Check(t.X >= -0.5f && t.Y >= -0.5f && t.X + t.W <= w + 0.5f && t.Y + t.H <= h + 0.5f, $"{t.Key} leaves the page");
            var l = page.Kids.Where(t => t.Key is not ("ground" or "menu")).ToList(); Assert.True(l.Count >= 10); foreach (var a in l) foreach (var b in l) if (a != b && !(a.W >= w - 1 || b.W >= w - 1)) Check(!Cross(a, b), $"{a.Key} on {b.Key}");
            var (px, py, pw, ph) = MatchGrid.Hole(w, h); Assert.True(px > 0 && py >= 0 && px + pw < w && py + ph < h && pw > 200);
        }
        Said();
    }

    [Theory, InlineData(2258f, 88f), InlineData(2258f, 94f), InlineData(2100f, 90f), InlineData(2258f, 36f), InlineData(2258f, 40f), InlineData(1680f, 88f), InlineData(1640f, 94f), InlineData(1680f, 36f)]
    public void EveryManOfTheSquadAndTheBenchCanBePressedInTheStrip(float w, float h)
    {
        var f = Late(); var us = f.Now.Of(f.Now.OursHome); var page = MatchGrid.Strip(f, w, h); Lives("strip", page); Inside("strip", page, w, h);
        var pressed = All(page).Where(k => k.Do?.StartsWith("man:") == true).Select(k => k.Do).ToList();
        foreach (var m in us.Men.Take(11).Concat(us.Rest)) Check(pressed.Count(d => d == "man:" + m.Id) == 1, $"{m.Says}: {pressed.Count(d => d == "man:" + m.Id)} cells"); Said();
    }

    // The owner 26 Dec 2026, of 0.39: "Subs needs to be updated along the bottom as soon as they enter the pitch. Took a few seconds"
    [Theory]
    [InlineData(1000, 600, 850, 574)]           // in the open: its middle at the mouse
    [InlineData(20, 10, 4, 4)]                  // at an edge: all of it stays on the screen
    [InlineData(1915, 1075, 1616, 1024)]
    public void TheCardOfADraggedManIsHeldByItsMiddle(float x, float y, float left, float top) =>
        Assert.Equal((left, top), MatchGrid.GhostAt(x, y, 300, 52, 1920, 1080));

    // owner 29 Dec 2026: a ball for each goal, a boot for each assist, one with its number where they have no room, never out of the room
    [Fact]
    public void GoalsAndAssistsAreDrawn()
    {
        int Of(System.Collections.Generic.List<Bx> l, string what) => l.Count(b => b.Sig == what);
        var m = new NowMan { Goals = 3, Assists = 2 }; Assert.Empty(MatchGrid.Deeds(new NowMan(), 17, 200)); var l = MatchGrid.Deeds(m, 17, 200); Assert.Equal((3, 2), (Of(l, "goal"), Of(l, "assist")));
        l = MatchGrid.Deeds(m, 17, 80); Assert.Equal((1, 1), (Of(l, "goal"), Of(l, "assist"))); Assert.Equal(new[] { "3", "2" }, l.Where(b => b.Text != null).Select(b => b.Text)); Assert.Empty(MatchGrid.Deeds(m, 17, 20));
        for (int g = 0; g < 7; g++) for (int a = 0; a < 5; a++) for (float room = 0; room < 160; room += 7) Assert.True(MatchGrid.Long(MatchGrid.Deeds(new NowMan { Goals = g, Assists = a }, 17, room)) <= room + 0.5f);
    }
    // so many segments as FM allows, so many lit as are left; without FM's number only the figure
    [Fact]
    public void WhatIsLeftIsABarForEach()
    {
        (int All, int Lit) Bars(int left, int of) { var p = new Bx { W = 200, H = 40 }; MatchGrid.Allowed(p, 0, 0, 100, "Changes", left, of); var b = (p.Kids ?? new()).Where(k => k.Text == null).ToList(); Assert.True(b.Count == 0 || b.Max(k => k.X + k.W) <= 100.5f); return (b.Count, b.Count(k => k.FillA == 1)); }
        Assert.Equal((5, 2), Bars(2, 5)); Assert.Equal((6, 0), Bars(0, 6)); Assert.Equal((3, 3), Bars(3, 3)); Assert.Equal((0, 0), Bars(3, -1)); Assert.Equal((4, 4), Bars(4, 3)); Assert.Equal((0, 0), Bars(-1, 5));
    }

    [Fact]
    public void AnotherMatchBeginsOnTheMatchNotTheSeason()
    {
        int year = Array.FindIndex(MatchGrid.Sets, s => s.Name == MatchGrid.OfSeason); Assert.True(year > 0);
        var g = new GridState { Open = "man:0:9", Large = true, Map = "passes" }; g.Set[0] = year; g.Set[1] = 2; g.Begins();
        Assert.Equal(new[] { 0, 2 }, g.Set); Assert.Equal(("", false, "passes"), (g.Open, g.Large, g.Map));
    }

    [Fact]
    public void AMatchStillToComeShowsWhenItBegins()
    {
        NowScore Of(string result, bool final, bool ahead, string time = "17:30") => new() { Home = new Named { Name = "Villa" }, Away = new Named { Name = "Sunderland" }, Result = result, Final = final, Ahead = ahead, Time = time };
        Assert.Equal("17:30", Of("0 - 0", false, true).Shown); Assert.Equal("-", Of("0-0", false, true, "").Shown);        // FM gives it 0 - 0 (0.48.0)
        Assert.Equal("0 - 0", Of("0-0", false, false).Shown); Assert.Equal("1 - 2", Of("1:2", false, false).Shown); Assert.Equal("2 - 1", Of("2 - 1", true, true).Shown);
        var f = Late(); f.Now.Scores.Clear(); f.Now.Scores.Add(Of("0 - 0", false, true)); f.Now.Scores.Add(Of("1 - 0", false, false)); f.Now.Scores[1].Home.Name = "Spurs";
        var said = All(MatchGrid.Build(f, 2258, 786).Kids.Single(k => k.Key == "scores")).Select(k => k.Text).ToList();
        Assert.Contains("17:30", said); Assert.Contains("1 - 0", said); Assert.DoesNotContain("0 - 0", said);
    }

    [Fact]
    public void AChangeStandsAtOnceAndFMsOldListDoesntTakeItBack()
    {
        var f = new NowFacts { Minute = 9 }; var b = new NowBook(f); NowSaid R(int no, double on = double.NaN, double off = double.NaN) => new() { No = no, On = on, Off = off }; var old = Enumerable.Range(1, 11).Select(n => R(n)).ToList();
        b.Squad(false, Enumerable.Range(1, 20).Select(n => R(n)).ToList()); Assert.True(b.Pitch(false, old)); int[] Nos() => f.Away.Men.Select(m => m.No).OrderBy(n => n).ToArray();
        Assert.True(b.Made(false, 5, 14)); Assert.Contains(14, Nos()); Assert.DoesNotContain(5, Nos()); Assert.Contains(f.Away.Rest, m => m.No == 5); Assert.Equal(9, f.Away.Men.Find(m => m.No == 14).On);
        b.Pitch(false, old); Assert.Contains(14, Nos()); Assert.Equal(11, Nos().Length);                                                       // FM's list is behind
        b.Pitch(false, old.Where(r => r.No != 5).Append(R(14)).ToList()); Assert.Contains(14, Nos()); b.Pitch(false, old); Assert.Contains(5, Nos());      // it has caught up: from then on it is right again
        Assert.False(b.Made(false, 19, 20));                                                                                                  // he wasn't on
    }
    [Fact]
    public void FMsOwnMinutesTellAChangeToo()
    {
        var f = new NowFacts { Minute = 60 }; var b = new NowBook(f); NowSaid R(int no, double on = double.NaN, double off = double.NaN) => new() { No = no, On = on, Off = off };
        b.Squad(true, Enumerable.Range(1, 18).Select(n => R(n)).ToList()); b.Pitch(true, Enumerable.Range(1, 11).Select(n => R(n)).ToList());
        b.Squad(true, Enumerable.Range(1, 18).Select(n => R(n, n == 12 ? 60 : 0, n == 7 ? 60 : 0)).ToList()); Assert.Contains(f.Home.Men, m => m.No == 12); Assert.DoesNotContain(f.Home.Men, m => m.No == 7); Assert.Equal(11, f.Home.Men.Count);
    }

    [Fact]
    public void ThePageReachesTheSquadBarAndKeepsTheCommentarysPlaceFree()
    {
        const float w = 2258, h = 786; var said = MatchGrid.Place("said", w, h); var graph = MatchGrid.Place("hshots", w, h); float foot = graph.Y + graph.H;
        Assert.Equal(h - MatchGrid.Foot, foot, 1f); Assert.Equal(foot, said.Y + said.H, 1f); Assert.InRange(said.W, 945, 955);                // as wide as FM's bar (matchbars.py: SAID)
        foreach (string k in new[] { "advice", "best", "scores" }) { var p = MatchGrid.Place(k, w, h); Assert.Equal(said.Y - MatchGrid.Gap, p.Y + p.H, 1f); Assert.Equal(graph.Y, p.Y); }
        foreach (float on in new[] { 0f, 0.5f, 1f }) { var a = MatchGrid.StatsAt(w, h, on); var b = MatchGrid.LiveAt(w, h, on); Assert.True(a.Y + a.H < said.Y && b.Y + b.H < said.Y); }
    }

    [Fact]
    public void ABenchOfAnyLengthFitsAndTheRestAreCounted()
    {
        for (int n = 0; n <= 20; n++) foreach (float h in new[] { 40f, 66f, 92f }) { var (cols, rows, cw, rh) = MatchGrid.Seats(n, 1100, h); Check(cols * rows >= Math.Min(n, h < 62 ? 12 : 16), $"{n} men at {h}: {cols} x {rows}"); Check(MatchGrid.BenchLab + cols * cw <= 1100.5f && rows * rh <= h + 0.5f, $"{n} at {h}: {cw} x {rh}"); } Said();
    }

    [Fact]
    public void EveryTabBesideAHighlightKeepsToItsPanelAndCanBeHiddenAndBroughtBack()
    {
        foreach (bool left in new[] { true, false }) foreach (string tab in left ? MatchGrid.LeftTabs : MatchGrid.RightTabs) foreach (bool o in new[] { false, true })
        {
            var f = Late(); Assert.True(f.Grid.HideLeft && f.Grid.HideRight, "a panel beside a highlight is open by itself"); f.Grid.HideLeft = f.Grid.HideRight = false; f.Grid.Out = o; if (left) f.Grid.Left = tab; else f.Grid.Right = tab; var (x, y, w, h) = MatchGrid.SideAt(f, left, 2258, 750); Assert.True(left ? x < 30 : x + w > 2230);
            var page = MatchGrid.SidePage(f, left, w, h); Lives(tab, page); foreach (var t in page.Kids) Check(t.X >= -0.5f && t.Y >= -0.5f && t.X + t.W <= w + 0.5f && t.Y + t.H <= h + 0.5f, $"{tab}: {t.Key} leaves the panel");
            Assert.Contains(page.Kids, k => k.Key == "ground"); foreach (string other in left ? MatchGrid.LeftTabs : MatchGrid.RightTabs) if (other != tab) Check(All(page).Any(k => k.Do == "tab:" + other), $"{tab}: no way to {other}"); Check(All(page).Any(k => k.Do == (left ? "hide:left" : "hide:right")), $"{tab}: can't be hidden");
        }
        // open or shut, its rail stands in the same corner with the same signs on it (owner 24 Dec 18:44: "The icons are weirdly positioned when opened and closed")
        foreach (bool left in new[] { true, false })
        {
            var g = Late(); g.Grid.HideLeft = g.Grid.HideRight = false; (float, float) Rail(out Bx page) { var (x, y, w, h) = MatchGrid.SideAt(g, left, 2258, 750); page = MatchGrid.SidePage(g, left, w, h); var r = page.Kids.Find(k => k.Key == (left ? "lrail" : "rrail")); return (x + r.X, y + r.Y); }
            var open = Rail(out _); g.Grid.HideLeft = g.Grid.HideRight = true; Assert.Equal(open, Rail(out var shut)); Assert.Single(shut.Kids); foreach (string tab in left ? MatchGrid.LeftTabs : MatchGrid.RightTabs) Assert.Contains(All(shut), k => k.Do == "tab:" + tab);
        }
        Said();
    }

    [Theory, MemberData(nameof(Rooms))]
    public void TheLiveMatchGrowsOverTheThreePanelsBesideItAndGoesBack(float w, float h)
    {
        var f = MatchStages.Late(); var before = All(MatchGrid.Build(f, w, h)).ToList(); Assert.Contains(before, k => k.Do == "live:large"); Assert.DoesNotContain(before, k => k.Text is "Expand" or "View stats"); f.Grid.Large = true; f.Grid.On = 1; var page = MatchGrid.Build(f, w, h); Lives("large", page);
        var t = page.Kids.Find(k => k.Key == "live"); Inside("large", t, t.W, t.H); foreach (string k in MatchGrid.Under) { Assert.Null(page.Kids.Find(q => q.Key == k).Kids); var (x, y, a, b) = MatchGrid.Place(k, w, h); Check(x >= t.X && y >= t.Y && x + a <= t.X + t.W && y + b <= t.Y + t.H, $"{k} isn't covered"); }
        foreach (var o in page.Kids.Where(k => k != t && k.W > 0 && k.W < w - 1)) Check(!Cross(t, o), $"live on {o.Key}"); Assert.Contains(All(t), k => k.Do == "live:small");
        var (px, py, pw, ph) = MatchGrid.Hole(w, h, 1); var small = MatchGrid.Hole(w, h); Check(pw > 1.8f * small.W && px >= t.X && py >= t.Y && px + pw <= t.X + t.W && py + ph <= t.Y + t.H, "the pitch isn't in its panel"); Check(Math.Abs(pw / ph - 418 / 271f) < 0.02f, "the pitch is out of shape");
        Said();
    }

    // "'view stats' is what happens when the match stats graph is selected, and then expands over these 4 tiles" (owner 26 Dec 2026, of 0.36)
    [Theory, MemberData(nameof(Rooms))]
    public void TheMatchStatsGrowOverTheFourPanelsUnderThem(float w, float h)
    {
        Assert.Contains(All(MatchGrid.Build(MatchStages.Late(), w, h)), k => k.Key == "stats" && k.Do == "stats:large"); float was = 0, top = -1;
        for (int i = 0; i <= 10; i++)
        {
            var f = Late(); f.Grid.Stats = true; f.Grid.Full = i / 10f; var page = MatchGrid.Build(f, w, h); var t = page.Kids.Find(k => k.Key == "full"); Assert.Same(t, page.Kids.FindLast(k => k.W > 0)); Check(t.H > was, $"lower at {i}"); was = t.H; Assert.Equal("stats:small", t.Do); Assert.Equal(1, t.FillA);
            // what is in it stands still while it is uncovered
            float y = All(t).First(k => k.Text == "Yellow cards").Y; if (top < 0) top = y; Assert.Equal(top, y); if (i < 10) continue;
            Lives("full", page); t.Clip = false; Inside("full", t, t.W, t.H); foreach (string k in MatchGrid.Beneath) { Assert.Null(page.Kids.Find(q => q.Key == k).Kids); var (x, y0, a, b) = MatchGrid.Place(k, w, h); Check(x >= t.X - 0.5f && y0 >= t.Y - 0.5f && x + a <= t.X + t.W + 0.5f && y0 + b <= t.Y + t.H + 0.5f, $"{k} isn't covered"); }
            foreach (string name in MatchGrid.FullNames.Concat(new[] { "Expected goals", "Distance, km", "Key passes" })) Check(All(t).Count(k => k.Text == name) == 1, name); foreach (var o in page.Kids.Where(k => k != t && k.W > 0 && k.W < w - 1)) Check(!Cross(t, o), $"full on {o.Key}");
        }
        var none = new StageFacts(); none.Grid.Stats = true; none.Grid.Full = 1; Inside("full of nothing", MatchGrid.Part(none, "full", w, h), 9999, 9999); Said();
    }

    // "I don't like the faint darkening behind the tiles. That should fade smoother" (owner 26 Dec 2026, of 0.36)
    [Fact]
    public void TheDarkBehindThePanelsHasNoEdge()
    {
        Assert.True(MatchGrid.Shaded(1) < 0.001f); Assert.True(MatchGrid.Shaded(0) < 0.001f); Assert.InRange(MatchGrid.Shaded(0.4f), 0.3f, 0.4f); float was = 0; for (int i = 1; i <= 1000; i++) { float v = MatchGrid.Shaded(i / 1000f); Assert.True(Math.Abs(was - v) < 0.006f, $"{i}: {was} to {v}"); was = v; }
        var d = MatchGrid.Dark; Assert.True(d.Rgba[3] <= 1 && d.Rgba[^1] <= 1); for (int j = 1; j < d.H; j++) Assert.True(Math.Abs(d.Rgba[j * d.W * 4 + 3] - d.Rgba[(j - 1) * d.W * 4 + 3]) < 6);
    }

    // "I only wanted the bright yellow strip under Roda graphs. The actual graph header ... should be the colour of the theme" (owner 26 Dec 2026, of 0.36)
    [Fact]
    public void ASmallGraphHasTheThemesHeadingAndTheClubsLineUnderIt()
    {
        var f = MatchStages.Late(); foreach (bool home in new[] { true, false }) { var t = MatchGrid.Part(f, home ? "hshape" : "ashape", 2258, 750); uint ink = HomePlan.Colours(f.Side(home)).Item1; var line = Assert.Single(t.Kids, k => k.Fill == ink && k.H == 2); Assert.Equal(t.W - 2, line.W); Assert.Contains(t.Kids, k => k.Fill == Olr.Bar && k.W == t.W - 2); Assert.Contains(t.Kids, k => k.Text == "FORMATION" && k.Ink == Olr.Accent); }
    }

    // Whether FM took a shout or a tweak from the card is read back from it (the owner's 0.37: neither left a trace)
    [Fact]
    public void AShoutOrATweakIsProvenByWhatFmSaysAfterIt()
    {
        static Dictionary<string, string> D(params string[] kv) => Enumerable.Range(0, kv.Length / 2).ToDictionary(i => kv[2 * i], i => kv[2 * i + 1]);
        Assert.Contains("0 to 1", MatchTellRule.Proof("tweak", "Run At Defence", D("ActiveIndividualTweakCount", "0"), D("ActiveIndividualTweakCount", "1")));
        Assert.Null(MatchTellRule.Proof("tweak", "Run At Defence", D("ActiveIndividualTweakCount", "1"), D("ActiveIndividualTweakCount", "1")));
        Assert.Null(MatchTellRule.Proof("tweak", "Run At Defence", D(), D("ActiveIndividualTweakCount", "1")));      // a first answer proves nothing
        Assert.NotNull(MatchTellRule.Proof("shout", "Well Done", D(), D("RecentTouchlineShout.Title", "Well done"))); Assert.Null(MatchTellRule.Proof("shout", "Well Done", D(), D("RecentTouchlineShout.Title", "Wake Up"))); Assert.Null(MatchTellRule.Proof("shout", "Well Done", null, D()));
        Assert.Contains("nothing to Well Done", MatchTellRule.Proof("shout", "Well Done", D("PendingTeamTouchlineShout.Title", ""), D("PendingTeamTouchlineShout.Title", "Well Done")));
    }

    // A change FM has taken is made at the next break in play: who comes on for whom is read off its squad bar (owner 26 Dec 2026, of 0.36: "I don't think any actually make any change")
    [Fact]
    public void AChangeThatWaitsIsKnownAndSaidOnBothCards()
    {
        var eleven = new[] { 1, 13, 22, 14, 25 }; Assert.Equal(new[] { (22, 5) }, MatchTellRule.Coming(eleven, eleven, new[] { 1, 13, 5, 14, 25 })); Assert.Equal(new[] { (22, 5), (14, 7) }, MatchTellRule.Coming(eleven, eleven, new[] { 1, 13, 5, 7, 25, 99, 98 })); Assert.Equal(new[] { (22, 7), (14, 5) }, MatchTellRule.Coming(eleven, new[] { 25, 14, 22, 13, 1 }, new[] { 25, 5, 7, 13, 1 }));
        Assert.Empty(MatchTellRule.Coming(eleven, eleven, eleven)); Assert.Empty(MatchTellRule.Coming(eleven, eleven, new[] { 1, 13 })); Assert.Equal(new[] { (22, 5) }, MatchTellRule.Coming(eleven, new int[0], new[] { 1, 13, 5, 14, 25 })); Assert.Equal(new[] { (13, 5) }, MatchTellRule.Coming(eleven, eleven, new[] { 5, 1, 22, 14, 25 }));
        var f = Late(); MatchGrids.Bench(f); var (_, _, w, h) = MatchGrid.ManAt(2258, 750, f.Now.OursHome); var us = f.Now.Of(f.Now.OursHome); var k2 = MatchStages.Paul(); var off = us.Men[8]; var on = us.Rest.First(q => !(q.Off > 0) && !q.Red); f.Coming.Add((off, on));
        foreach (var m in new[] { off, on }) { var card = MatchGrid.Man(f, m, k2, false, w, h, true, null, "sub"); Inside("waits", card, w, h); Assert.Contains(All(card), b => b.Do == "undo"); Assert.DoesNotContain(All(card), b => b.Do?.StartsWith("say:") == true || b.Do?.StartsWith("list:") == true); Assert.Contains(All(card), b => b.Text?.EndsWith("at the next stoppage") == true); }
        // nobody else is offered the one who is on his way
        Assert.DoesNotContain(All(MatchGrid.Man(f, us.Men[7], k2, false, w, h, true, null, "sub")), b => b.Do == $"say:sub:{us.Men[7].No}:{on.No}"); var strip = All(MatchGrid.Strip(f, 2258, 94)).ToList(); Assert.Contains(strip, b => b.Text == "Going off"); Assert.Contains(strip, b => b.Text == "Coming on"); Said();
    }

    // On the way from small to large everything keeps to the panel, which grows evenly (owner 25 Dec 2026, 79: "Fade it open instead of instantly opening")
    [Theory, MemberData(nameof(Rooms))]
    public void TheLiveMatchGrowsStepByStep(float w, float h)
    {
        float was = 0; var small = MatchGrid.Hole(w, h); var large = MatchGrid.Hole(w, h, 1);
        for (float on = 0; on <= 1.001f; on += 0.1f)
        {
            var f = Late(); f.Grid.Large = true; f.Grid.On = Math.Min(1, on); var t = MatchGrid.Part(f, "live", w, h); if (on is 0 or >= 1) Inside($"live at {on:0.0}", t, t.W, t.H); Check(t.W > was, $"narrower at {on:0.0}"); was = t.W; var (x, y, a, b) = MatchGrid.Hole(w, h, f.Grid.On); Check(a >= small.W - 0.5f && a <= large.W + 0.5f && x >= t.X && y >= t.Y && x + a <= t.X + t.W + 0.5f && y + b <= t.Y + t.H + 0.5f, $"the pitch leaves its panel at {on:0.0}"); Check(t.Do is "live:small" or "live:large", "the tile can't be clicked");
        }
        Said();
    }

    // "Take away the tooltips from the small graphs. Clicking a player icon on a graph should bring up the graph, not the player info" (owner 25 Dec 2026, 80)
    [Fact]
    public void ASmallGraphHasNoTooltipsAndOpensAnywhere()
    {
        var f = MatchStages.Late(); var page = MatchGrid.Build(f, 2258, 750); int n = 0;
        foreach (string side in new[] { "h", "a" }) foreach (var (v, _) in MatchGrid.Views) foreach (var t in page.Kids.Where(k => k.Do == $"wide:{side}:{v}")) { n++; foreach (var b in All(t)) { Check(b.TipTitle == null && b.Tip == null, $"{t.Key}: a tooltip on {b.TipTitle}"); Check(b.Do?.StartsWith("man:") != true, $"{t.Key}: {b.Do}"); } }
        Assert.True(n >= 6, n + " graphs"); Said();
    }

    // His lists on the card: inside it, every line whole and to be pressed, the shut card without them (owner 25 Dec 2026, 85)
    [Fact]
    public void WhatAPlayerCanBeToldOpensOnHisCard()
    {
        var f = Late(); MatchGrids.Bench(f); var (_, _, w, h) = MatchGrid.ManAt(2258, 750, f.Now.OursHome); var us = f.Now.Of(f.Now.OursHome); var k = MatchStages.Paul(); var m = us.Men[8];
        foreach (string list in new[] { "", "sub", "role", "shout", "tweak", "did:Encourage" })
        {
            var card = MatchGrid.Man(f, m, k, false, w, h, true, null, list); Inside("list " + list, card, w, h); var acts = All(card).Where(b => b.Do != null).Select(b => b.Do).ToList(); foreach (string b in new[] { "list:sub", "list:role", "list:shout", "list:tweak", "say:inst:" + m.No }) Check(acts.Contains(b), $"{list}: no {b}");
            int lines = acts.Count(a => a.StartsWith("say:") && a.Split(':').Length == 4), want = list switch { "sub" => us.Rest.Count(q => !(q.Off > 0) && !q.Red), "role" => k.Lists["role"].Count + k.Lists["oop"].Count - 2, "shout" => k.Lists["shout"].Count, "tweak" => k.Lists["tweak"].Count, _ => 0 }; Check(lines == want, $"{list}: {lines} lines, not {want}");
        }
        var on = MatchGrid.Man(f, us.Rest[1], k, true, w, h, true, null, "on"); Inside("on", on, w, h); Assert.Equal(us.Men.Count(q => !q.Red), All(on).Count(b => b.Do?.StartsWith("say:sub:") == true && b.Do.EndsWith(":" + us.Rest[1].No)));
        // what couldn't be read is FM's to show
        var none = new StageMan { Settled = true, Listed = true }; Assert.Contains(All(MatchGrid.Man(f, m, none, false, w, h)), b => b.Do == "say:shout:" + m.No); Said();
    }

    [Fact]
    public void TheLinesOfFMsMenuAreKnownByWhereTheyStand()
    {
        var bench = new List<string> { "Silva", "Breant" }; List<string> Kids(int i) => i == 8 ? new() { "J. Silva", "Maël Breant" } : new() { "Encourage" };
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 8, 9, 7 }, MatchTellRule.Kinds(new[] { 1, 2, 3, 0, 0, 6, 0, 0, 0 }, Kids, bench)); Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 8, 9, 7 }, MatchTellRule.Kinds(new[] { 1, 2, 3, 0, 0, 6, 0, 0, 0 }, _ => new(), bench));
        Assert.Equal(new[] { 4, 6, 8, 9 }, MatchTellRule.Kinds(new[] { 0, 6, 0, 0 }, _ => new(), bench)); Assert.Equal(new[] { 1, 0 }, MatchTellRule.Kinds(new[] { 1, 0 }, _ => new(), bench)); Assert.Equal(new[] { 4, 5, 6, 8, 9, 7 }, MatchTellRule.Kinds(new[] { 4, 5, 6, 8, 9, 7 }, _ => new(), bench));
        var l = new List<string> { "J. Silva", "Silvano", "Praise", "Focus" }; Assert.Equal(0, MatchTellRule.Found(l, 7, "Silva", "João Silva")); Assert.Equal(-1, MatchTellRule.Found(l, 0, "Pinaev", "A. Pinaev")); Assert.Equal(3, MatchTellRule.Found(l, 2, "Focus")); Assert.Equal(-1, MatchTellRule.Found(new() { "A", "A" }, 3, "A"));
        Assert.Equal(-1, MatchTellRule.Found(new() { "A. Silva", "B. Silva" }, 0, "Silva", "João Silva"));
    }

    // The stadium's picture is taken from the same place in every match, whatever FM's camera looks at (owner 25 Dec 2026, 77)
    [Fact]
    public void TheStadiumIsAlwaysSeenFromTheHalfwayLine()
    {
        var a = MatchGroundPlan.From((0, 0, 0), (105, 2, 68), (30, 25, -60)).Value; Assert.Equal(a, MatchGroundPlan.From((0, 0, 0), (105, 2, 68), (-44, 9, -38)).Value); Assert.Equal((0f, 0f, -35f), (a.X, a.ToX, a.Z)); Assert.True(a.Y > 10 && a.ToZ > a.Z);
        var turned = MatchGroundPlan.From((5, 0, 3), (68, 2, 105), (70, 25, 0)).Value; Assert.Equal((40f, 3f), (turned.X, turned.Z)); Assert.True(turned.ToX < turned.X); Assert.Null(MatchGroundPlan.From((0, 0, 0), (10, 2, 10), (0, 0, 0))); Assert.Null(MatchGroundPlan.From((float.NaN, 0, 0), (105, 2, 68), (0, 0, 0)));
    }

    // From the mouth of the tunnel: eyes at a man's height outside the touchline, looking across, whichever way the pitch lies, always from the side FM puts the tunnel on (owner 2 Jan 2027)
    [Fact]
    public void TheStadiumIsSeenFromTheMouthOfTheTunnel()
    {
        var a = MatchGroundPlan.Mouth((0, 0, 0), (105, 2, 68), 1).Value; Assert.Equal((0f, -35f, 0f), (a.X, a.Z, a.ToX)); Assert.InRange(a.Y + 1, 1.5f, 2f); Assert.Equal(35f, a.ToZ); Assert.InRange(a.ToY - a.Y, 0, 3);
        Assert.Equal(-39f, MatchGroundPlan.Mouth((0, 0, 0), (105, 2, 68), 5).Value.Z); var far = MatchGroundPlan.Mouth((0, 0, 0), (105, 2, 68), 1, true).Value; Assert.Equal((35f, -35f), (far.Z, far.ToZ));
        var turned = MatchGroundPlan.Mouth((5, 0, 3), (68, 2, 105), 1).Value; Assert.Equal((-30f, 3f, 40f), (turned.X, turned.Z, turned.ToX)); Assert.Null(MatchGroundPlan.Mouth((0, 0, 0), (10, 2, 10), 1));
    }

    // A substitute with many positions or with nobody to replace: what is under it stays where it is, and whom he is compared with is said whole (owner 25 Dec 2026, 94)
    [Fact]
    public void ASubstitutesFiguresStayWhereTheyAre()
    {
        var f = Late(); var s = MatchGrids.Tactic(f); var card = MatchGrid.ShapeCard(1704, 670, false); float at = -1;
        foreach (var q in s.Men.Where(m => !m.On)) foreach (int subs in new[] { 5, 0 }) { s.Subs = subs; var page = MatchGrid.Substitute(s, f, q, MatchStages.Paul(), card.W, card.H); var head = page.Kids[0].Kids.First(b => All(b).Any(z => string.Equals(z.Text, "Season stats", StringComparison.OrdinalIgnoreCase))); if (at < 0) at = head.Y; Assert.Equal(at, head.Y); Assert.DoesNotContain(All(page), b => b.Text?.Contains("...") == true || b.Text?.Contains("…") == true); }
    }

    [Fact]
    public void AnAverageMarkIsFramedAsTheOneOfThisMatch()
    {
        var f = MatchStages.Late(); var m = f.Now.Home.Men[2]; m.Year[4] = 7.24; f.Grid.Set[0] = MatchGrid.Sets.Length - 1; var page = MatchGrid.Build(f, 2258, 750);
        var (now, avg) = (All(page).First(k => k.Kids?.Any(q => q.Live == "mark2") == true), All(page).First(k => k.Kids?.Any(q => q.Text == "7.24") == true)); Assert.Equal((now.W, now.H, now.Y, now.Round, now.EdgeA), (avg.W, avg.H, avg.Y, avg.Round, avg.EdgeA)); Assert.Equal(MatchGrid.MarkInk(7.24), avg.Edge);
    }

    // "Roda JC Ke..." and "FC Groning..." stood under the badges in 0.25.0
    [Theory, InlineData("Roda JC Kerkrade", "Roda JC Kerkrade"), InlineData("FC Groningen", "FC Groningen"), InlineData("Wolverhampton Wanderers", "Wolverhampton"), InlineData("Borussia Mönchengladbach", "Mönchengladbach"), InlineData("Brighton & Hove Albion", ""), InlineData("Ajax", "")]
    public void AClubsNameBesideAHighlightIsNeverCut(string name, string brief)
    {
        var f = Late(); foreach (var s in new[] { f.Now.Home, f.Now.Away }) { s.Team.Name = name; s.Team.Brief = brief; } f.Grid.HideLeft = f.Grid.HideRight = true;
        foreach (bool left in new[] { true, false }) { var (_, _, w, h) = MatchGrid.SideAt(f, left, 2258, 750); var b = All(MatchGrid.SidePage(f, left, w, h)).First(k => k.Do == (left ? "tab:them" : "tab:us")).Kids.Last(k => !string.IsNullOrEmpty(k.Text)); Assert.True(b.Text == name || b.Text == brief || name.StartsWith(b.Text + " "), b.Text); Assert.True((b.Narrow ? HomePlan.Slim(b.Text, b.Size) : MatchGrid.Room(b.Text, b.Size)) <= b.W, $"{b.Text} at {b.Size}"); }
    }

    [Theory, InlineData("Goal", 40.7f), InlineData("", 54f), InlineData("Penalty missed", 40.7f)]
    public void SkipReplayFitsTheBarOfTheMatch(string of, float high) { var b = MatchStage.Skip(of, high); Assert.Equal(high, b.H); Inside("skip", b, b.W, b.H); Assert.Contains(All(b), k => k.Do == "skip"); Said(); }

    [Fact]
    public void EveryPitchOfASideOpensLargeOverThatSidesOwnColumns()
    {
        foreach (var f in new[] { Late(), MatchGrids.Early(), MatchStages.Start() }) foreach (bool home in new[] { true, false }) foreach (var (key, name) in MatchGrid.Views)
        {
            string side = home ? "h" : "a"; var small = MatchGrid.Part(f, side + key, 2258, 750); Assert.Equal($"wide:{side}:{key}", small.Do); Assert.False(small.Lit);
            var (x, y, w, h) = MatchGrid.ManAt(2258, 750, home); Assert.True(small.X >= x - 0.5f && small.Y >= y - 0.5f && small.X + small.W <= x + w + 0.5f && small.Y + small.H <= y + h + 0.5f, $"{name}: the small one isn't under the large one");
            var page = MatchGrids.Wide(f, home, key, w, h); foreach (var (k, _) in MatchGrid.Views) Assert.Contains(All(page), b => b.Do == $"wide:{side}:{k}"); Assert.Contains(All(page), b => b.Do == $"wide:{side}:");
            foreach (var (b, bx, by) in At(page, 0, 0)) Check(bx >= -0.5f && by >= -0.5f && bx + b.W <= w + 0.5f && by + b.H <= h + 0.5f, $"{side} {name}: {b.Text ?? b.Do ?? b.Sig} at {bx:0},{by:0} {b.W:0}x{b.H:0} leaves the page");
        }
        Said();
    }

    // The owner 24 Dec 22:22, on 0.25.0: "Graph navigation should be at the bottom, where the graph is originally pulled up."
    [Fact]
    public void TheLargePitchsTabsStandAtItsFootAndNeverMove()
    {
        foreach (bool home in new[] { true, false }) foreach (float h in new[] { 742f, 872f, 700f })
        {
            string side = home ? "h" : "a"; List<(string, float, float, float, float)> first = null;
            foreach (var (key, name) in MatchGrid.Views) foreach (int no in new[] { 0, 9 })
            {
                var f = MatchGrids.Over(); f.Grid.Pick[home ? 0 : 1] = no; var tabs = At(MatchGrids.Wide(f, home, key, 638, h), 0, 0).Where(p => p.Item1.Do?.StartsWith("wide:") == true).Select(p => (p.Item1.Do, p.Item2, p.Item3, p.Item1.W, p.Item1.H)).ToList();
                // the four kinds and the one way out, side by side at the foot
                Assert.Equal(5, tabs.Count); var x = Assert.Single(tabs, t => t.Item1 == $"wide:{side}:"); Check(x.Item2 + x.Item4 is > 630 and <= 638 && tabs.All(t => t == x || t.Item2 + t.Item4 <= x.Item2 + 0.5f), $"{side} {name}: the way out isn't right of the tabs");
                foreach (var t in tabs) Check(t.Item3 > h - 50, $"{side} {name}: {t.Item1} isn't at the foot"); 
                // the mouse lights every one but the chosen, which has its own ground
                foreach (var p in At(MatchGrids.Wide(f, home, key, 638, h), 0, 0).Where(p => p.Item1.Do?.StartsWith("wide:") == true)) Check(p.Item1.Do == $"wide:{side}:{key}" ? !p.Item1.Lit && p.Item1.Fill != null : p.Item1.Lit, $"{side} {name}: {p.Item1.Do} doesn't show where the mouse or the choice is");
                first ??= tabs; Assert.Equal(first, tabs);
            }
        }
        Said();
    }

    // The owner 26 Dec, on 0.36.0: "If I click somewhere nondescript, ie the back of the pitch. Can the graph also close?"
    [Fact]
    public void APressOnAnEmptyPartOfALargePitchClosesItAndOneOnAPlayerDoesNot()
    {
        foreach (bool home in new[] { true, false }) foreach (var (key, _) in MatchGrid.Views) foreach (int no in new[] { 0, 9 })
        {
            string side = home ? "h" : "a"; var f = MatchGrids.Over(); f.Grid.Pick[home ? 0 : 1] = no; var page = MatchGrids.Wide(f, home, key, 638, 742); var all = At(page, 0, 0).ToList();
            // the innermost that answers a press there, the last drawn first
            string Press(float x, float y) => all.LastOrDefault(p => p.Item1.Do != null && x >= p.Item2 && x < p.Item2 + p.Item1.W && y >= p.Item3 && y < p.Item3 + p.Item1.H).Item1?.Do;
            Assert.Null(all.Single(p => p.Item1.Key == "shut").Item1.Tip);      // The owner 26 Dec, on 0.40.0: "'Close' doesn't need a pop up."
            Assert.Equal($"shut:{side}:", Press(18, 60)); Assert.Equal($"shut:{side}:", Press(630, 60));      // a corner of the pitch, the edge
            foreach (var (b, x, y) in all.Where(p => p.Item1.Face != null && p.Item1.Face.Name != "")) Check(Press(x + b.W / 2, y + b.H / 2)?.StartsWith("pick:") == true, $"{side} {key}: a press on {b.Face.Name} does {Press(x + b.W / 2, y + b.H / 2)}");
            // his name under his face too, and the phase that is chosen already
            foreach (var (b, x, y) in all.Where(p => p.Item1.Narrow && p.Item1.Text != null && p.Item3 is > 60 and < 640 && p.Item2 < 380)) Check(Press(x + b.W / 2, y + 9)?.StartsWith("shut:") != true, $"{side} {key}: a press on '{b.Text}' closes it");
            foreach (var (b, x, y) in all.Where(p => MatchWide.Phases.Contains(p.Item1.Text))) Check(Press(x + 5, y + 5)?.StartsWith("shut:") != true, $"{side} {key}: '{b.Text}' closes it");
        }
        Said();
    }

    // The owner 24 Dec 21:10, on 0.24.0: "Players should be individually selectable on each."
    [Fact]
    public void EveryPlayerCanBeChosenOnEveryLargePitchAndLetGoAgain()
    {
        foreach (var (key, name) in MatchGrid.Views) foreach (float h in new[] { 742f, 872f, 700f })
        {
            var f = MatchGrids.Over(); var s = f.Now.Away; var played = s.Men.Concat(s.Rest.Where(m => m.Off > 0)).ToList(); Assert.True(played.Count >= 13); string whole = Words(MatchGrids.Wide(f, false, key, 638, h));
            foreach (var m in played)
            {
                f.Grid.Pick[1] = 0; Check(All(MatchGrids.Wide(f, false, key, 638, h)).Any(b => b.Do == $"pick:a:{m.No}"), $"{name} {h}: {m.Says} can't be chosen"); f.Grid.Pick[1] = m.No; var page = MatchGrids.Wide(f, false, key, 638, h);
                Check(All(page).Any(b => b.Text == m.P.Name), $"{name} {h}: {m.P.Name} isn't named"); Check(All(page).Any(b => b.Do == "pick:a:0"), $"{name}: no way back from {m.Says}"); Check(All(page).Any(b => b.Do == "man:" + m.Id), $"{name}: no way to the page of {m.Says}"); Check(Words(page) != whole, $"{name}: nothing changes for {m.Says}");
                var parts = MatchWide.Parts(page); Lives(name, parts); Assert.Equal(6, parts.Kids.Count);
            }
            f.Grid.Pick[1] = 99; Assert.Equal(whole, Words(MatchGrids.Wide(f, false, key, 638, h)));      // somebody who isn't there: the whole team
        }
        Said();
    }
    [Fact]
    public void ALargePitchIsLaidOutInAFrame()
    {
        var f = MatchGrids.Over(); foreach (var (key, _) in MatchGrid.Views) MatchGrids.Wide(f, false, key, 638, 742); var t = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 100; i++) foreach (var (key, _) in MatchGrid.Views) MatchWide.Parts(MatchWide.Build(f, false, key, 638, 742));
        Assert.True(t.Elapsed.TotalMilliseconds / 400 < 4, $"{t.Elapsed.TotalMilliseconds / 400:0.00} ms"); Console.WriteLine($"large pitch: {t.Elapsed.TotalMilliseconds / 400:0.000} ms");
    }
    private static string Words(Bx b) => string.Join("|", All(b).Where(k => k.Text != null).Select(k => k.Text));

    [Fact]
    public void WhatIsntKnownOfAShotIsSaidAsNotKnown()
    {
        var f = MatchGrids.Over(); var l = f.Now.Away.Log.All; l.Clear(); l.Add(new NowShot { Cell = 4, Minute = -1, Xg = .2 }); l.Add(new NowShot { Cell = 4, Minute = 12, No = 9, Xg = .1, Mean = true, Unsure = true }); string w = Words(MatchWide.Build(f, false, "shots", 638, 742)); Assert.Equal(2, w.Split("Not known").Length - 1);
        l.Clear(); Assert.Contains("Loading", Words(MatchWide.Build(f, false, "shots", 638, 742))); Array.Clear(f.Now.Away.Shots); Assert.Contains("No shots yet", Words(MatchWide.Build(f, false, "shots", 638, 742))); Assert.Contains("Loading", Words(MatchWide.Build(f, false, "heat", 638, 742))); f.Now.Away.Heat.Phases[2].None = true; f.Grid.Phase[1] = 2; Assert.Contains("No heat map available", Words(MatchWide.Build(f, false, "heat", 638, 742)));
    }

    // ---- Tactics -------------------------------------------------------------------------------------------------------------------------------------------------------

    public static IEnumerable<object[]> Beside() => new[] { new object[] { 1697f, 668f }, new object[] { 1697f, 705f }, new object[] { 1209f, 668f }, new object[] { 1180f, 600f }, new object[] { 1900f, 760f } };
    [Theory, MemberData(nameof(Beside))]
    public void TacticsShowsEveryInstructionAndADragFindsWhoIsThere(float w, float h)
    {
        foreach (bool roles in new[] { false, true })
        {
            var f = Late(); f.Grid.Roles = roles; var s = MatchGrids.Tactic(f); Assert.True(MatchGrid.ShapeFits(w, h)); var page = MatchGrid.ShapePage(s, f, w, h); Lives("tactics", page);
            var l = page.Kids.Where(t => t.Key is not ("menu" or "orders")).ToList(); foreach (var a in l) { Check(a.X >= -0.5f && a.Y >= -0.5f && a.X + a.W <= w + 0.5f && a.Y + a.H <= h + 0.5f, $"{a.Key} leaves the page"); foreach (var b in l) if (a != b) Check(!Cross(a, b), $"{a.Key} on {b.Key}"); }
            for (int i = 0; i < SetRule.All.Length; i++) Check(All(page).Count(k => k.Do == $"ins:{i}") == 1, $"{SetRule.All[i].Name} can't be opened");
            // where he is drawn is where a drag takes him up, and FM's list of his roles opens on its own field
            foreach (var (k, x, y) in At(page, 0, 0).Where(k => k.B.Do?.StartsWith("man:") == true)) { var m = f.Now.Man(k.Do[4..]); if (m.Home != s.Home || s.Of(m.No) == null) continue; var hit = MatchGrid.ShapeMan(s, f, x + k.W / 2, y + k.H / 2, w, h); if ((MatchGrid.Blocks(w) ? x < MatchGrid.BenchW : y + k.H / 2 > h - MatchGrid.BenchH) || page.Kids.Find(t => t.Key == "own") is { } own && x >= own.X && y >= own.Y && y < own.Y + own.H) Check(hit?.Man.No == m.No, $"{m.Says}: a drag there takes {hit?.Man.M.Says ?? "nobody"}"); }
            foreach (var (k, x, y) in At(page, 0, 0).Where(k => k.B.Do?.StartsWith("role:") == true)) { var q = k.Do.Split(':'); var r = MatchGrid.RoleField(s, f, int.Parse(q[2]), q[1] == "1", w, h); Check(r is { } z && Math.Abs(z.X - x) < 2 && Math.Abs(z.Y - y) < 2, $"{k.Do} is at {x:0},{y:0}, FM's list opens at {r}"); }
            Assert.Equal(roles, All(page).Any(k => k.Do?.StartsWith("role:") == true)); var c = MatchGrid.ShapeCard(w, h, true); Check(c.X >= 0 && c.X + c.W <= w + 0.5f && c.H <= h && c.W > 500, $"the player's page: {c}");
        }
        Said();
    }
    private static IEnumerable<(Bx B, float X, float Y)> At(Bx b, float x, float y) => ((b.Clip ? null : b.Kids) ?? new()).SelectMany(k => new[] { (k, x + k.X, y + k.Y) }.Concat(At(k, x + k.X, y + k.Y)));

    [Fact]
    public void TheListOfEveryInstructionStaysOnThePageWithAllItsChoices()
    {
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var f = Late(); var s = MatchGrids.Tactic(f); f.Grid.Menu = $"ins:{i}"; var t = MatchGrid.ShapePart(s, f, "menu", 1697, 668); int n = SetRule.Choices(i, f.Set[i]).Count; Assert.True(n >= 2);
            for (int k = 0; k < n; k++) Check(At(new Bx { Kids = new() { t } }, 0, 0).Any(q => q.B.Do == $"choose:{i}:{k}" && q.X >= 0 && q.Y >= 0 && q.X + q.B.W <= 1697 && q.Y + q.B.H <= 668.5f), $"{SetRule.All[i].Name}: choice {k} of {n}");
            f.Grid.HideLeft = false; f.Grid.Left = "set"; f.Grid.Out = !SetRule.All[i].In; var (_, _, w, h) = MatchGrid.SideAt(f, true, 2258, 750); var side = MatchGrid.SidePage(f, true, w, h); for (int k = 0; k < n; k++) Check(At(side, 0, 0).Any(q => q.B.Do == $"choose:{i}:{k}" && q.Y >= 0 && q.Y + q.B.H <= h + 0.5f), $"beside a highlight, {SetRule.All[i].Name}: choice {k} of {n}");
        }
        Said();
    }

    [Fact]
    public void A16To9ScreenHasFiveColumnsAndAWideOneSeven()
    {
        Assert.True(MatchGrid.Broad(1680, 945)); Assert.True(MatchGrid.Slim(1680)); Assert.True(MatchGrid.Broad(2258, 945)); Assert.False(MatchGrid.Slim(2258)); Assert.True(MatchGrid.Broad(2240, 945));
        Assert.False(MatchGrid.Broad(1806, 756)); Assert.False(MatchGrid.Broad(1512, 945)); Assert.False(MatchGrid.Broad(float.NaN, 945)); Assert.False(MatchGrid.Broad(0, 0)); Assert.False(MatchGrid.Broad(1680, 0));      // a wide screen with larger menus keeps what it had
        // made smaller, it is still laid out in five
        foreach (float wide in new[] { 1600f, 1680f }) Assert.True(MatchGrid.Slim(wide / (MatchGrid.LeastK(wide)))); Assert.Equal((2100f, 0.8f), (MatchGrid.NeedW(2258), MatchGrid.LeastK(2258)));
    }

    // Five columns: a side has its formation and one pitch more, and the heading of that one leads to the other two
    [Fact]
    public void OnANarrowScreenTheOtherPitchesAreOnePressAway()
    {
        foreach (bool home in new[] { true, false }) foreach (string on in MatchGrid.Seconds)
        {
            var f = Late(); f.Grid.Second[home ? 0 : 1] = on; var page = MatchGrid.Build(f, 1680, 786); string c = home ? "h" : "a";
            foreach (string k in MatchGrid.Seconds) Assert.Equal(k == on, page.Kids.Single(t => t.Key == c + k).W > 0);
            var tile = page.Kids.Single(t => t.Key == c + on); Assert.Equal($"wide:{c}:{on}", tile.Do); Assert.Equal(MatchGrid.Seconds.Where(k => k != on).Select(k => $"second:{c}:{k}"), All(tile).Where(b => b.Do?.StartsWith("second:") == true).Select(b => b.Do)); Inside(c + on, tile, tile.W, tile.H);
            var wide = MatchGrid.Build(f, 2258, 750); foreach (string k in MatchGrid.Seconds) Assert.True(wide.Kids.Single(t => t.Key == c + k).W > 0); Assert.DoesNotContain(All(wide), b => b.Do?.StartsWith("second:") == true);
        }
        Said();
    }

    [Fact]
    public void WhatWaitedAlreadyIsNeverTakenForWhatIsInForce()
    {
        Assert.False(SetRule.InForce(null, true, 100)); Assert.False(SetRule.InForce(true, true, 100)); Assert.False(SetRule.InForce(true, false, 100));      // opened while a change waits, or before FM has said
        Assert.True(SetRule.InForce(false, true, 0)); Assert.False(SetRule.InForce(false, false, 1)); Assert.True(SetRule.InForce(false, false, 5));             // just moved: FM may still say that it waits
    }

    [Fact]
    public void WhatWaitsIsSaidInWords()
    {
        var l = new List<SetLine>(); foreach (var a in SetRule.All) l.Add(new SetLine { At = 1, Words = a.Steps != null ? new string[5].Select(_ => "").ToArray() : new[] { "One", "Two" } });
        Assert.Empty(SetRule.Waits(l)); l[1].Was = 2; l[1].At = 4; Assert.Equal(new[] { "Tempo to Much Higher" }, SetRule.Waits(l)); l[1].Was = 4; Assert.Empty(SetRule.Waits(l)); l[3].Was = 0; Assert.Equal(new[] { "Attacking Transition to Two" }, SetRule.Waits(l)); Assert.Equal(28, SetRule.All.Length); Assert.Equal(19, SetRule.All.Count(a => a.In));
    }

    [Fact]
    public void ThePagesBesideFmsBarHaveTheirNamesWhole() { var p = MatchGrid.Pages(42); Inside("pages", p, MatchGrid.PagesW, 42); foreach (var b in p.Kids[0].Kids.Where(k => k.Do != null)) Assert.True(Sheet.Wide(b.Kids[0].Text, 14) + 10 <= b.W, b.Kids[0].Text); Assert.Equal(3, p.Kids[0].Kids.Count(k => k.Do?.StartsWith("page:") == true)); Said(); }

    // ---- the words: whole in their boxes, and apart from those on their line -------------------------------------------------------------------------------------------

    // All pages as they are drawn for the pictures, and the hardest there can be: all hurt, booked or just on, three figures of everything, one more narrow
    private static IEnumerable<(string Name, Bx Page)> Drawn()
    {
        foreach (var q in MatchGrids.Pages().Concat(MatchGrids.More()).Concat(MatchGrids.Wides()).Concat(MatchGrids.Beside())) yield return q;
        foreach (var q in MatchReports.Pages().Concat(MatchReports.Hard())) yield return q; foreach (var (n, p) in MatchReports.Pages(1680)) yield return (n + " 1680", p);
        foreach (var (w, h) in new[] { (2258f, 883f), (2258f, 860f), (2180f, 848f), (1680f, 883f) }) foreach (var (n, p) in MatchDays.Pages(w, h).Where(q => q.Item1.StartsWith("day-t-") || q.Item1.StartsWith("day-i-"))) yield return ($"{n} {w}x{h}", p);
        foreach (var (w, h) in new[] { (2258f, 883f), (2180f, 848f), (1680f, 883f), (1680f, 835f) }) foreach (var (n, p) in MatchReports.Tunnels(w, h)) yield return ($"{n} {w}x{h}", p);
        foreach (var (what, of) in new (string, Action<NowMan>)[] { ("hurt", m => m.Hurt = true), ("booked", m => m.Yellow = true), ("on", m => m.On = 100), ("many", m => { for (int k = 0; k < m.V.Length; k++) if (m.V[k] > 0) m.V[k] = k is NowRule.Pass or NowRule.PassOf ? 118 : k == NowRule.Km ? 13.8 : k is NowRule.Sprint or NowRule.Press ? 104 : k is NowRule.Xg or NowRule.Xa ? 1.88 : 28; }) })
        {
            var one = Late(); foreach (var m in one.Now.Home.Men.Concat(one.Now.Away.Men).Concat(one.Now.Away.Rest)) of(m); StageFacts New(bool roles = false) { one.Grid.Roles = roles; return one; }
            for (int set = 0; set < MatchGrid.Sets.Length; set++) { var f = New(); f.Grid.Set[0] = f.Grid.Set[1] = set; foreach (var (w, h) in new[] { (2258f, 750f), (2100f, 700f), (1680f, 786f), (1640f, 700f) }) yield return ($"{what} {MatchGrid.Sets[set].Name} {w}", MatchGrid.Build(f, w, h)); var t = MatchGrids.Tactic(f); yield return ($"{what} tactics {MatchGrid.Sets[set].Name}", MatchGrid.ShapePage(t, f, 1209, 668)); yield return ($"{what} tactics wide {MatchGrid.Sets[set].Name}", MatchGrid.ShapePage(t, f, 1697, 668)); f.Grid.Right = "us"; var (_, _, sw, sh) = MatchGrid.SideAt(f, false, 2258, 750); yield return ($"{what} side {MatchGrid.Sets[set].Name}", MatchGrid.SidePage(f, false, sw, sh)); }
            foreach (float w in new[] { 1180f, 1209f, 1400f, 1697f, 1900f }) { var f = New(true); yield return ($"{what} roles {w}", MatchGrid.ShapePage(MatchGrids.Tactic(f), f, w, 668)); }
            foreach (float w in new[] { 1640f, 1680f, 2100f, 2258f, 2560f }) foreach (float h in new[] { 94f, 88f, 40f }) yield return ($"{what} strip {w}x{h}", MatchGrid.Strip(New(), w, h));
            foreach (bool home in new[] { true, false }) foreach (var (key, _) in MatchGrid.Views) { var (_, _, w, h) = MatchGrid.ManAt(2258, 750, home); yield return ($"{what} opened {key}", MatchGrids.Wide(New(), home, key, w, h)); }
            foreach (int no in new[] { 0, 4, 9 }) { var f = New(); var m = f.Now.Away.Men[no]; foreach (bool season in new[] { false, true }) { var (_, _, w, h) = MatchGrid.ManAt(2258, 750, false); yield return ($"{what} man {no} {season}", MatchGrid.Man(f, m, no == 9 ? MatchStages.Paul() : new StageMan { Settled = true }, season, w, h)); } }
        }
    }
    // The owner of 0.40: "don't list what the line is"; 27 Dec, average there or the median as on the graphs: "Pick whichever is cleanest"; of 0.45: "Take out the median lines. Doesn't work here."
    [Fact]
    public void TheMedianIsAColumnInBothViewsWithNoLineInTheBars()
    {
        foreach (bool season in new[] { false, true })
        {
            var f = Late(); var (_, _, w, h) = MatchGrid.ManAt(2258, 750, false); var page = MatchGrid.Man(f, f.Now.Away.Men[9], MatchStages.Paul(), season, w, h); var all = All(page).ToList();
            Assert.DoesNotContain(all, b => b.Text?.StartsWith("Line") == true || b.Text is "Percentile" or "Average"); foreach (string s in new[] { "Median", "Rank", season ? "Season" : "This match" }) Assert.Contains(all, b => b.Text == s);
            Assert.DoesNotContain(all, b => b.W == 2 && b.H == 2 && b.Fill == 0xFFFFFF);
            var tips = all.Where(b => b.Tip?.Any(q => q.Item1 == "Median") == true).ToList(); Assert.NotEmpty(tips); Assert.All(tips, b => Assert.Single(b.Tip, q => q.Item1 == "Mean"));
        }
    }
    // The run of 0.46.0: "hover on a pizza slice lights up the row, no box comes"
    [Fact]
    public void ASliceOfHisPizzaSaysWhatItsRowSays()
    {
        foreach (bool season in new[] { false, true })
        {
            var f = Late(); var (_, _, w, h) = MatchGrid.ManAt(2258, 750, false); var all = All(MatchGrid.Man(f, f.Now.Away.Men[9], MatchStages.Paul(), season, w, h)).ToList();
            var pie = Assert.Single(all, b => b.Pie != null).Pie; Assert.True(pie.N > 3); Assert.NotNull(pie.Says);
            for (int i = 0; i < pie.N; i++)
            {
                var (title, rows) = pie.Says(i); Assert.Equal(pie.Keys[i], title);
                var row = Assert.Single(all, b => b.TipTitle == title && b.Tip != null); Assert.Equal(row.Tip, rows);
            }
        }
    }
    // what a line of words takes, and from where to where it is drawn in its box
    private static float Needs(Bx b) => b.Narrow ? HomePlan.Slim(b.Text, b.Size) : Sheet.Wide(b.Text, b.Size, b.Bold);
    private static IEnumerable<(Bx B, float X, float Y)> Lines(Bx b, float x, float y) => ((b.Clip ? null : b.Kids) ?? new()).Where(k => k.Sig is not ("lawn" or "upright")).SelectMany(k => (!string.IsNullOrEmpty(k.Text) && !k.Wrap ? new[] { (k, x + k.X, y + k.Y) } : Array.Empty<(Bx, float, float)>()).Concat(Lines(k, x + k.X, y + k.Y)));
    [Fact]
    public void EveryWordIsWholeInItsBoxAndNoneTouchesTheNextOnItsLine()
    {
        int seen = 0;
        foreach (var (name, page) in Drawn()) foreach (var tile in page.Kids)
        {
            foreach (var b in All(tile)) if (!string.IsNullOrEmpty(b.Text) && !b.Wrap) { seen++; Check(Needs(b) <= b.W + 0.5f, $"{name}/{tile.Key}: '{b.Text}' needs {Needs(b):0}, has {b.W:0}"); }
            var l = Lines(tile, 0, 0).Select(q => { float n = Needs(q.B), from = q.X + (q.B.Align < 0 ? 0 : q.B.Align == 0 ? (q.B.W - n) / 2 : q.B.W - n); return (q.B, From: from, To: from + n, Mid: q.Y + q.B.H / 2); }).OrderBy(q => q.From).ToList();
            for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count && l[j].From < l[i].To + 2; j++) if (Math.Abs(l[i].Mid - l[j].Mid) < 7) Check(false, $"{name}/{tile.Key}: '{l[i].B.Text}' ends at {l[i].To:0}, '{l[j].B.Text}' begins at {l[j].From:0}");
        }
        Assert.True(seen > 20000, seen + " words"); Said();
    }

    [Fact]
    public void BothTeamsHaveTheSameColumnsWhateverIsKnownOfTheirRoles()
    {
        string Heads(StageFacts f, bool home) { var page = new Bx { W = 900, H = 720 }; MatchGrid.Team(page, f, "t", home, 0, 0, 560, 340); return string.Join(" ", page.Kids[0].Kids.Where(k => k.Text is "Rating" or "Player" || k.Size == 12 && k.Text is not (null or "Role")).Select(k => $"{k.Text}:{k.X:0}")); }
        var f = Late(); foreach (var m in f.Now.Home.Men.Concat(f.Now.Away.Men)) m.Role = ""; string none = Heads(f, true); Assert.Contains("Player", none);
        foreach (var m in f.Now.Home.Men) m.Role = "BCB"; Assert.Equal(none, Heads(f, true));
    }

    // The owner 24 Dec 2026 18:59: "Some in match squad views had it, others didn't"
    [Theory] [InlineData(630)] [InlineData(560)] [InlineData(470)] [InlineData(738)]
    public void PositionPlayerRoleAndRatingStandInOnePlaceInEveryViewOfASquad(float w)
    {
        var f = Late(); foreach (var m in f.Now.Home.Men) m.Role = "BCB"; string Row(Bx t) => string.Join(" ", t.Kids.Where(k => k.Text is "Rating" or "Player" or "Role").Select(k => $"{k.Text}:{k.X:0}:{k.W:0}").Concat(t.Kids.First(k => k.Live == "row0").Kids.Where(k => k.Text == "BCB" || k.Live == "mark0" || k.Icon != null || k.Kids?.Exists(q => q.Text == NowRule.Place(f.Now.Home.Men[0].Pos)) == true).Select(k => $"{k.X:0}:{k.W:0}")));
        var seen = new List<string>(); for (int i = 0; i < MatchGrid.Sets.Length; i++) { f.Grid.Set[0] = i; var page = new Bx { W = 900, H = 720 }; MatchGrid.Team(page, f, "t", true, 0, 0, w, 340); seen.Add(Row(page.Kids[0])); Assert.Contains("Role", seen[i]); }
        Assert.Single(seen.Distinct());
        if (w < 700) return; var s = new ShapeFacts { Match = f.Now, Home = true, Known = true }; foreach (var m in f.Now.Home.Men) s.Men.Add(new ShapeMan { M = m, With = "BCB", Without = "CB" });
        string At(bool roles, int set) { f.Grid.Roles = roles; f.Grid.Set[0] = set; return Row(MatchGrid.ShapePart(s, f, "own", 1704, 670)); } Assert.Equal(At(false, 0).Split(' ')[..3], At(true, 0).Split(' ')[..3].OrderBy(v => System.Array.IndexOf(At(false, 0).Split(' '), v)).ToArray());
    }

    [Fact]
    public void AMousePressOnTheVeryEdgeOfTheBenchIsNobody()
    {
        var f = Late(); var s = new ShapeFacts { Match = f.Now, Home = true }; for (int n = 0; n < 8; n++) s.Men.Add(new ShapeMan { M = new NowMan { No = 30 + n, Home = true }, Slot = 12 + n, Sub = true });
        var b = MatchGrid.ShapeAt(s, "seats", 1704, 670).Value; for (float x = 0; x < 1704; x += 7) for (float y = b.Y; y < 670; y += 0.5f) MatchGrid.ShapeMan(s, f, x, y, 1704, 670);
    }

    // ---- the owner's points of 24 Dec 21:04 to 21:18 on 0.24.0 ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void RolesFMSaidBeforeTheMenWereKnownAreStillHandedOut()
    {
        var f = MatchStages.Late().Now; var us = f.Of(f.OursHome); foreach (var m in us.Men) m.Role = ""; var told = us.Men.Select(m => (m.No, Role: 1d)).ToList(); int known = Enumerable.Range(0, 200).First(i => RoleNames.Short(i) != null); told = told.Select(q => (q.No, (double)known)).ToList();
        Assert.False(NowRule.Bare(new NowSide(), told)); Assert.True(NowRule.Bare(us, told)); foreach (var m in us.Men) m.Role = "DM"; Assert.False(NowRule.Bare(us, told)); us.Men[3].Role = ""; Assert.True(NowRule.Bare(us, told)); Assert.False(NowRule.Bare(us, told.Where(q => q.No != us.Men[3].No)));
    }

    [Fact]
    public void AnInstructionsColourSaysWhichWayItLeans()
    {
        int At(string name) => Array.FindIndex(SetRule.All, a => a.Name == name);
        foreach (var (name, said, way) in new[] { ("Tempo", "Much Higher", 0), ("Tempo", "Lower", 0), ("Tempo", "Standard", 0), ("Attacking Width", "Much Narrower", 0), ("Defensive Line", "Higher", 1), ("Trigger Press", "Much Less Often", 0), ("Trigger Press", "More Often", 1), ("Time Wasting", "More Often", -1),
            ("Time Wasting", "Less Often", 0), ("Attacking Transition", "Counter-Attack", 1), ("Attacking Transition", "Hold Shape", 0), ("Defensive Transition", "Counter-Press", 1), ("Defensive Transition", "Regroup", -1), ("Creative Freedom", "More Disciplined", 0), ("Line of Engagement", "High Press", 1), ("Line of Engagement", "Low Block", -1), ("Line of Engagement", "Mid Block", 0),
            ("Line Behaviour", "Drop Off More", -1), ("Cross Engagement", "Invite Crosses", 0), ("Dribbling", "Discourage", 0), ("Shots from Distance", "Encourage", 0), ("Defensive Line", "Much Lower", -2), ("Overlaps", "Left", 1), ("Overlaps", "Balanced", 0), ("Pressing Trap", "Trap Outside", 0), ("Goal Kicks", "Long", 0), ("Pass Reception", "Pass Into Space", 0), ("Patience", "Work Ball Into Box", 0) })
        { int i = At(name); Assert.True(i >= 0, name); Assert.True(SetRule.Intent(i, said) == way, $"{name}, {said}: {SetRule.Intent(i, said)}"); }
    }

    // Owner 29 Dec 2026: "Impact on intensity needs to be clearer"
    [Theory]
    [InlineData("Tempo", "Much Higher", 2)] [InlineData("Tempo", "Lower", -1)] [InlineData("Tempo", "Standard", 0)] [InlineData("Trigger Press", "More Often", 1)] [InlineData("Trigger Press", "Much Less Often", -2)]
    [InlineData("Defensive Transition", "Counter-Press", 1)] [InlineData("Defensive Transition", "Regroup", -1)] [InlineData("Tackling", "Get Stuck In", 1)] [InlineData("Tackling", "Stay on Feet", -1)]
    [InlineData("Passing Directness", "Shorter", 0)] [InlineData("Defensive Line", "Much Higher", 0)] [InlineData("Time Wasting", "More Often", 0)] [InlineData("Attacking Transition", "Counter-Attack", 0)]
    public void AnInstructionsArrowSaysWhatItDoesToTheIntensity(string name, string said, int way) => Assert.Equal(way, SetRule.Load(name, said));

    // Owner 1 Jan 2027, of 0.56.0: "Drop downs should open BELOW the drop down, so clicking the arrow twice results in no change."
    [Theory, InlineData(1704, 733), InlineData(1697, 668), InlineData(1216, 700)]
    public void AnInstructionsListOpensUnderItsFieldAndNeverOverIt(float w, float h)
    {
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var f = Late(); var s = MatchGrids.Tactic(f); f.Grid.Menu = $"ins:{i}"; Look(MatchGrid.ShapePage(s, f, w, h), h, SetRule.All[i].Name + " in Tactics");
            f.Grid.HideLeft = false; f.Grid.Left = "set"; f.Grid.Out = !SetRule.All[i].In; var (_, _, sw, sh) = MatchGrid.SideAt(f, true, 2258, 750); Look(MatchGrid.SidePage(f, true, sw, sh), sh, SetRule.All[i].Name + " beside the match");
            void Look(Bx page, float high, string what)
            {
                // an outline moves what is in a box by its own one unit
                (float X, float Y, float W, float H)? Find(Bx b, float x, float y, string act) { if (b.Do == act) return (x, y, b.W, b.H); float e = b.Edge != null ? 1 : 0; foreach (var k in b.Kids ?? new()) if (Find(k, x + e + k.X, y + e + k.Y, act) is { } at) return at; return null; }
                var field = Find(page, 0, 0, $"ins:{i}").Value; var list = Find(page, 0, 0, "menu:stay").Value; bool under = list.Y >= field.Y + field.H, over = list.Y + list.H <= field.Y;
                Check(under || over, $"{what}: the list {list} lies on its field {field}"); Check(under || field.Y + field.H + list.H + 6 > high, $"{what}: there is room under it"); Check(Math.Abs(list.X - field.X) <= 1.5f, $"{what}: list at {list.X}, field at {field.X}");
            }
        }
        Said();
    }

    [Fact]
    public void EveryChoiceOfAnOpenListSaysWhatItDoesToTheIntensity()
    {
        var f = Late(); int i = Array.FindIndex(SetRule.All, a => a.Name == "Tempo"); Assert.Equal(new[] { -2, -1, 0, 1, 2 }, SetRule.Loads(i, f.Set[i]));
        var l = MatchGrid.Lists(400, 400, 0, 0, 180, SetRule.Choices(i, f.Set[i]), 1, "choose:1:", 28, SetRule.Loads(i, f.Set[i])); Assert.Equal(4, All(l).Count(b => b.Sig?.StartsWith("lean") == true)); Assert.Single(All(l).Where(b => b.Text != null).Select(b => b.X).Distinct());
    }

    // Owner 29 Dec 2026: "It's really unclear when a player is injured"
    [Fact]
    public void EveryWayToASubstitutionSaysHowSharpHeIs()
    {
        // FM's own steps, 0 to 100; nothing known says nothing
        foreach (var (v, step) in new[] { (double.NaN, 0), (0, 0), (1, 1), (14, 1), (15, 2), (29, 2), (30, 3), (44, 3), (45, 4), (60, 4), (61, 5), (72, 5), (73, 6), (84, 6), (85, 7), (100, 7) }) Assert.Equal(step, MatchGrid.SharpStep(v));
        Assert.Equal(72, MatchGrid.SharpOf(72)); Assert.Equal(72, MatchGrid.SharpOf(7200)); Assert.True(double.IsNaN(MatchGrid.SharpOf(-1)) && double.IsNaN(MatchGrid.SharpOf(0)) && double.IsNaN(MatchGrid.SharpOf(99999)));
        foreach (bool known in new[] { true, false })
        {
            var f = Late(); var s = MatchGrids.Tactic(f); if (!known) foreach (var q in f.Now.Home.Rest.Concat(f.Now.Away.Rest).Concat(s.Men.Select(m => m.M))) q.Sharp = double.NaN;
            var us = f.Now.Of(f.Now.OursHome); var sub = us.Rest.First(m => m.Off <= 0 && !m.Hurt); var (_, _, w, h) = MatchGrid.ManAt(2258, 750, f.Now.OursHome);
            foreach (var (what, page) in new[] { ("Tactics", MatchGrid.ShapePage(s, f, 1704, 668)), ("the bench", MatchGrid.Strip(f, 2258, 94)), ("who comes on", MatchGrid.Man(f, us.Men[8], MatchStages.Paul(), false, w, h, true, null, "sub")), ("his card", MatchGrid.Man(f, sub, MatchStages.Paul(), true, w, h)) })
                Assert.True(All(page).Any(b => b.Sig?.StartsWith("sharp") == true) == known, $"{what}, {(known ? "known" : "not known")}");
        }
    }

    [Fact]
    public void TheLowBarSaysHowSharpAndKeepsANameWithAnInitial()
    {
        Assert.Equal("Bruno", MatchStage.Brief("Bruno G.")); Assert.Equal("Timber", MatchStage.Brief("J. Timber"));
        foreach (float w in new[] { 2258f, 2100f, 1680f, 1640f })
        {
            var f = Late(); MatchGrids.Bench(f); var us = f.Now.Of(f.Now.OursHome); var m = us.Men[6]; m.Shirt = "Bruno G."; m.Goals = 1; m.Assists = 0; var page = MatchGrid.Strip(f, w, MatchGrid.LowH);
            Assert.DoesNotContain(All(page), b => b.Text == "G."); Assert.Contains(All(page), b => b.Text is "Bruno G." or "Bruno"); if (w > 2000) Assert.True(All(page).First(b => b.Text is "Bruno G." or "Bruno").Size >= 11);
            Assert.Equal(us.Rest.Count(q => !(q.Off > 0) && MatchGrid.SharpStep(q.Sharp) > 0), All(page).Count(b => b.Sig?.StartsWith("sharp") == true));
        }
    }
    [Fact]
    public void OneChangeHasOneMinuteAndFMsStands()
    {
        foreach (bool made in new[] { true, false }) foreach (bool late in new[] { true, false })
        {
            NowSaid R(int no, double on = double.NaN, double off = double.NaN) => new() { No = no, On = on, Off = off }; var f = new NowFacts { Minute = 10 }; var b = new NowBook(f); var old = Enumerable.Range(1, 11).Select(n => R(n)).ToList(); var next = old.Where(r => r.No != 5).Append(R(14)).ToList();
            b.Squad(false, Enumerable.Range(1, 20).Select(n => R(n)).ToList()); b.Pitch(false, old); if (made) Assert.True(b.Made(false, 5, 14)); else b.Pitch(false, next); NowMan M(int no) => f.Away.Men.Concat(f.Away.Rest).First(m => m.No == no); Assert.Equal((10, 10), ((int)M(14).On, (int)M(5).Off));
            b.Squad(false, new[] { R(14, 11) }); Assert.Equal((11, 11), ((int)M(14).On, (int)M(5).Off));                    // FM says when he came on, and nothing of the other
            var g = new NowFacts { Minute = 46 }; var c = new NowBook(g); if (!late) c.Before(b); c.Pitch(false, next); if (late) c.Before(b); f = g; Assert.Equal((11, 11), ((int)M(14).On, (int)M(5).Off));
            c.Squad(false, new[] { R(5, double.NaN, 12) }); Assert.Equal((11, 12), ((int)M(14).On, (int)M(5).Off));         // each as FM has it, once it says both
        }
    }

    [Fact]
    public void AKnockAndAnInjuryAreToldApartAndNeverOnlyByColour()
    {
        var m = new NowMan { Hurt = true }; Assert.Equal("Injured", m.Harmed); m.Harm = 1; Assert.Equal("Knock", m.Harmed); m.Harm = 2; Assert.Equal("Injured", m.Harmed);
        Assert.Contains(All(MatchGrid.Inj(true, true)), b => b.Text == "Knock"); Assert.Contains(All(MatchGrid.Inj(false, true)), b => b.Text == "Injured"); Assert.NotNull(MatchGrid.Inj(true).Edge); Assert.Null(MatchGrid.Inj(false).Edge);
        m.On = 60; var marks = MatchGrid.Signs(m); MatchGrid.Leave(marks, m, 0, w => w <= 60); Assert.Contains(marks, b => b.TipTitle == "Injured"); MatchGrid.Leave(marks, m, 0, w => w <= 24); Assert.Equal("Injured", Assert.Single(marks).TipTitle);
    }

    [Fact]
    public void ASubstitutesPageLiesOnTheInstructionsAndBringsThemOn()
    {
        var f = Late(); var s = MatchGrids.Tactic(f); const float w = 1704, h = 670; var card = MatchGrid.ShapeCard(w, h, false); var orders = MatchGrid.ShapeAt(s, "orders", w, h).Value; Assert.Equal(orders, card);
        foreach (var q in s.Men.Where(m => !m.On))
        {
            var page = MatchGrid.Substitute(s, f, q, MatchStages.Paul(), card.W, card.H); Inside(q.M.Says, page, card.W, card.H); Lives(q.M.Says, page); var acts = All(page).Where(b => b.Do != null).Select(b => b.Do).ToList(); Check(acts.Contains("close") && acts.Contains("man:next") && acts.Contains("pick:" + q.No), q.M.Says + ": a press is missing");
            foreach (string a in acts.Where(a => a.StartsWith("swap:"))) { var p = a.Split(':'); Check(int.Parse(p[2]) == q.No && s.Of(int.Parse(p[1])) is { On: true } off && ShapeRule.Fits(q, off), q.M.Says + ": " + a); }
            if (q.Out) Check(!acts.Any(a => a.StartsWith("swap:")), q.M.Says + " can't play");
        }
        s.Subs = 0; Check(!All(MatchGrid.Substitute(s, f, s.Men.First(m => !m.On), MatchStages.Paul(), card.W, card.H)).Any(b => b.Do?.StartsWith("swap:") == true), "a change without one left"); Said();
    }

    [Fact]
    public void ADragShowsWhomItCanEndOn()
    {
        var f = Late(); var s = MatchGrids.Tactic(f); const float w = 1704, h = 670; var sub = s.Men.First(m => !m.On && !m.Out && s.Men.Any(o => o.On && ShapeRule.Fits(m, o))); var all = MatchGrid.Aimed(s, f, sub, true, w, h); Assert.Equal(12, all.Count); Assert.Single(all, t => t.No == sub.No);
        // what is lit is what a drop finds there
        foreach (var t in all) Check(MatchGrid.ShapeMan(s, f, t.X + 5, t.Y + t.H / 2, w, h) is { } r && r.Man.No == t.No, $"{t.No}: another one stands there"); var over = s.Of(all.First(t => t.Fits && t.No != sub.No).No);
        Assert.Contains(All(MatchGrid.Ghost(sub, true, over)), b => b.Text == over.M.Says); 
        // On and Off from the first moment, each with how fit he is, all of it in the card
        foreach (var (man, on, to) in new[] { (sub, true, null), (sub, true, over), (over, false, null), (over, false, sub) })
        {
            var g = MatchGrid.Ghost(man, on, to); var words = All(g).Select(b => b.Text).Where(t => t != null).ToList(); Assert.Contains("On", words); Assert.Contains("Off", words); Assert.Contains(man.M.Says, words); Assert.Equal(to == null, words.Contains(MatchGrid.Nobody));
            foreach (var q in new[] { man, to }) if (q is { M: { Hurt: false, Fit: > 0 } }) Assert.Contains($"{Math.Min(100, q.M.Fit):0}%", words); Assert.All(g.Kids.Where(b => b.Text != null), b => Assert.True(b.X + b.W <= g.W - 8, b.Text));
        }
         Assert.Equal(12, MatchGrid.Aims(sub, true, all, over, w, h).Kids.Count);
        var back = MatchGrid.Aimed(s, f, over, false, w, h); Assert.All(back.Where(t => t.No != over.No), t => Assert.False(s.Of(t.No).On)); foreach (var t in back) Check(MatchGrid.ShapeMan(s, f, t.X + 5, t.Y + t.H / 2, w, h) is { } r && r.Man.No == t.No, $"{t.No}: another one on the bench"); Said();
    }

    // From the pitch to the bench (owner 2 Jan 2027), on both shapes of screen: each place lit is the place of the man it is said to be, who can't come on takes nobody, and beside everybody is still the bench
    [Theory, InlineData(1704f, 670f), InlineData(1209f, 668f)]
    public void TheBenchTakesAManFromThePitch(float w, float h)
    {
        var f = Late(); var s = MatchGrids.Tactic(f); (s.Subs, s.Waits) = (2, false); var off = s.Men.First(m => m.On && s.Men.Any(o => !o.On && !o.Out && ShapeRule.Fits(o, m))); var bench = ShapeRule.Bench(s); bench[0].Out = true;
        var all = MatchGrid.Aimed(s, f, off, false, w, h).Where(t => t.No != off.No).ToList(); Assert.Equal(bench.Count, all.Count); Assert.Contains(all, t => t.Fits);
        foreach (var t in all) { float x = t.X + t.W / 2, y = t.Y + t.H / 2; var r = MatchGrid.ShapeMan(s, f, x, y, w, h); Assert.Equal((t.No, true), (r?.Man.No, r?.Bench)); Assert.True(MatchGrid.OnSeats(s, x, y, w, h)); Assert.Equal(!r.Value.Man.Out, MatchGrid.Swaps(s, r.Value.Man, off)); }
        var b = MatchGrid.ShapeAt(s, "seats", w, h).Value; Assert.True(MatchGrid.OnSeats(s, b.X + 6, b.Y + 6, w, h)); Assert.Null(MatchGrid.ShapeMan(s, f, b.X + 6, b.Y + 6, w, h)); Assert.False(MatchGrid.OnSeats(s, b.X + 6, b.Y - 4, w, h) || MatchGrid.OnSeats(s, b.X + b.W + 1, b.Y + 6, w, h) && MatchGrid.Blocks(w));
        // no change left: nobody, unless one that waits is turned round. Nor anybody for a man who isn't on
        var sub = bench.First(m => !m.Out); s.Subs = 0; Assert.False(MatchGrid.Swaps(s, sub, off)); s.Waits = true; Assert.True(MatchGrid.Swaps(s, sub, off)); Assert.False(MatchGrid.Swaps(s, sub, sub)); off.M.Red = true; Assert.False(MatchGrid.Leaves(s, off));
    }

    [Fact]
    public void TheSeasonViewSaysWhatFMHasOfThem()
    {
        var lines = MatchGrid.Sets[^1].Lines; Assert.Equal("Season", MatchGrid.Sets[^1].Name); var m = new NowMan(); Assert.All(lines, l => Assert.Equal("", MatchGrid.Said(m, l)));
        Array.Copy(new double[] { 14, 3, 0, 1, 7.123, 2 }, m.Year, 6); Assert.Equal(new[] { "14 (2)", "3", "0", "1", "7.12" }, lines.Select(l => MatchGrid.Said(m, l)));
    }
}
