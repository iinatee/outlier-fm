using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Outlier;
using Xunit;

public class StartNotesTests
{
    private static StartNote Roda(int day = 6, string id = "4411") => new()
    {
        Club = "Roda JC Kerkrade", Id = id, Date = (2033, 10, day), Place = "3rd, 18 points", League = "Eredivisie", Colour = 0xF2DF3A, Form = { 1, 1, 0, -1, 1 },
        Last = new StartMatch { Opp = "FC Utrecht", Home = true, Score = "2 - 0", Date = (2033, 10, 1), Comp = "Eredivisie", Badge = "badge-1.png" },
        Next = new StartMatch { Opp = "FC Groningen", Date = (2033, 10, 9), Time = "16:45", Comp = "Eredivisie", Badge = "badge-2.png" },
    };

    [Fact]
    public void ANoteComesBackFromItsTextAsItWas()
    {
        var a = Roda(); a.Club = "Odd = name\nof \\ two lines"; var b = StartNotes.Read(StartNotes.Write(a));
        Assert.Equal(StartNotes.Write(a), StartNotes.Write(b)); Assert.Equal(a.Club, b.Club); Assert.Equal(a.Form, b.Form); Assert.Equal(a.Colour, b.Colour);
        Assert.Equal(a.Next.Date, b.Next.Date); Assert.True(b.Last.Home); Assert.False(b.Next.Home); Assert.Equal("2 - 0", b.Last.Score);
        var bare = StartNotes.Read(StartNotes.Write(new StartNote { Club = "A" })); Assert.Null(bare.Last); Assert.Null(bare.Next); Assert.Null(bare.Colour);
    }

    [Theory]
    [InlineData("")]
    [InlineData("rubbish")]
    [InlineData("club=A\nform=x,y\ndate=2033")]
    [InlineData("club=A\ncolour=zz\nnext.opp=B\nnext.date=1/2/3/4")]
    public void ADamagedFileIsNoFault(string text) { var n = StartNotes.Read(text); if (n != null) Assert.Equal("A", n.Club); }

    [Theory]
    [InlineData("6th October 2033", 2033, 10, 6)]
    [InlineData("31st December 2025", 2025, 12, 31)]
    [InlineData("6 Oct 2033", 2033, 10, 6)]
    [InlineData("Thursday 6th October 2033", 2033, 10, 6)]
    [InlineData("6/10/2033", 2033, 10, 6)]
    [InlineData("October", 0, 0, 0)]
    [InlineData("", 0, 0, 0)]
    public void FmsDateOfASave(string said, int y, int m, int d) => Assert.Equal((y, m, d), StartNotes.DateOf(said));

    [Fact]
    public void OnTheSavesOwnDayEverythingIsShown()
    {
        var got = StartNotes.For(new[] { Roda(1), Roda(6) }, "4411", "Roda JC Kerkrade", (2033, 10, 6));
        Assert.Equal((2033, 10, 6), got.Date); Assert.Equal("3rd, 18 points", got.Place); Assert.Equal(5, got.Form.Count);
    }

    [Fact]
    public void ADayLaterThePositionIsLeftOutAndTheMatchesStay()
    {
        var got = StartNotes.For(new[] { Roda(6) }, "4411", "Roda JC Kerkrade", (2033, 10, 8));
        Assert.Equal("", got.Place); Assert.Equal(5, got.Form.Count); Assert.Equal("FC Groningen", got.Next.Opp); Assert.Equal("FC Utrecht", got.Last.Opp);
    }

    [Fact]
    public void OnceTheNextMatchMayHaveBeenPlayedNothingIsSaid()
    {
        Assert.Null(StartNotes.For(new[] { Roda(6) }, "4411", "Roda JC Kerkrade", (2033, 10, 9)));
        var none = Roda(); none.Next = null; Assert.Null(StartNotes.For(new[] { none }, "4411", "Roda JC Kerkrade", (2033, 10, 8)));
    }

    [Fact]
    public void NothingFromPlayThatWasNotSaved()
    {
        Assert.Null(StartNotes.For(new[] { Roda(6) }, "4411", "Roda JC Kerkrade", (2033, 10, 2)));
        Assert.Null(StartNotes.For(new[] { Roda(6) }, "4411", "Roda JC Kerkrade", default));
    }

    [Fact]
    public void AnotherClubsNoteIsNotShown()
    {
        Assert.Null(StartNotes.For(new[] { Roda() }, "77", "Roda JC", (2033, 10, 6)));      // the numbers decide where both have one and the names aren't the same
        Assert.Null(StartNotes.For(new[] { Roda(6, "") }, "4411", "FC Utrecht", (2033, 10, 6)));
        Assert.NotNull(StartNotes.For(new[] { Roda(6, "") }, "4411", "Roda JC", (2033, 10, 6)));       // else the name, short or whole
        Assert.NotNull(StartNotes.For(new[] { Roda() }, "x", "Roda JC Kerkrade", (2033, 10, 6)));   // FM may give the two in different ways: the same name is enough
        Assert.False(StartNotes.Same("", "Manchester", "", "Manchester City") && StartNotes.Same("", "Man", "", "Manchester City"));
    }

    [Fact]
    public void WhatStandsOnTheScreen()
    {
        var n = Roda();
        Assert.Equal("3rd in the Eredivisie, 18 points", StartNotes.Stands(n)); n.League = ""; Assert.Equal("3rd, 18 points", StartNotes.Stands(n)); n.Place = ""; Assert.Equal("", StartNotes.Stands(n));
        Assert.Equal("Next match, Sunday 9 October", StartNotes.NextHead(n)); Assert.Equal("FC Groningen, away", StartNotes.NextLine(n));
        Assert.Equal("Sunday 9 October, 16:45, Eredivisie", StartNotes.NextMore(n)); Assert.Equal("FC Utrecht 2 - 0", StartNotes.LastLine(n));
        n.Next.Home = true; Assert.Equal("FC Groningen, home", StartNotes.NextLine(n)); n.Next.Neutral = true; Assert.Equal("FC Groningen", StartNotes.NextLine(n));
    }

    [Theory]
    [InlineData("Premier League", "1st in the Premier League")]
    [InlineData("Serie A", "1st in Serie A")]
    [InlineData("LaLiga", "1st in LaLiga")]
    [InlineData("The Championship", "1st in The Championship")]
    [InlineData("Ligue 1", "1st in Ligue 1")]
    public void LeaguesWithAndWithoutThe(string league, string said) => Assert.Equal(said, StartNotes.Stands(new StartNote { Place = "1st", League = league }));

    [Fact]
    public void TheFieldIsSoft()
    {
        for (int y = 0; y <= 10; y++)
        {
            Assert.InRange(StartNotes.FieldAt(0, y / 10f), 0, 0.11f); Assert.InRange(StartNotes.FieldAt(1, y / 10f), 0, 0.001f);      // nothing over the last shirts
            for (int x = 0; x < 100; x++) Assert.InRange(Math.Abs(StartNotes.FieldAt(x / 100f, y / 10f) - StartNotes.FieldAt((x + 1) / 100f, y / 10f)), 0, 0.05f);     // no edge anywhere
        }
        Assert.InRange(StartNotes.FieldAt(0.65f, 0.3f), 0.5f, 0.7f);
    }

    [Fact]
    public void TheFieldsPictureHasGrainButNoSpeckle()
    {
        var (dots, w, h) = StartNotes.FieldDots(); Assert.Equal(w * h * 4, dots.Length); int moved = 0; float worst = 0; double sum = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4; float want = StartNotes.FieldAt((x + 0.5f) / w, 1 - (y + 0.5f) / h) * 255, off = dots[i + 3] - want;
                worst = Math.Max(worst, Math.Abs(off)); sum += off; if (Math.Abs(off) > 1) moved++;
            }
        Assert.InRange(worst, 0, StartNotes.FieldGrain + 1);                    // never far from the field itself (0.31 and 0.32: every second dot at 255)
        Assert.InRange(sum / (w * h), -0.1, 0.1);                               // no lighter or darker for it
        Assert.InRange(moved / (double)(w * h), 0.2, 0.8);                      // and there is grain
        for (int y = 0; y < h; y++) Assert.InRange(dots[(y * w + w - 1) * 4 + 3], 0, 1);                                                                    // it ends in nothing
    }

    [Fact]
    public void AButtonGrowsSmoothlyUnderTheMouseAndBack()
    {
        float p = 0, was = 1; int frames = 0;
        while (p < 1) { p = StartNotes.SwellStep(p, true, 1 / 60f); float k = StartNotes.SwellSize(p, StartNotes.ContinueBig); Assert.InRange(k - was, 0, 0.03f); was = k; Assert.True(++frames < 15); }
        Assert.InRange(was, StartNotes.ContinueBig - 0.0001f, StartNotes.ContinueBig + 0.0001f);
        p = StartNotes.SwellStep(p, false, 0.05f); float back = StartNotes.SwellSize(p, StartNotes.ContinueBig); Assert.InRange(back, 1.01f, was);            // turns round where it stands
        while (p > 0) p = StartNotes.SwellStep(p, false, 1 / 60f); Assert.Equal(1f, StartNotes.SwellSize(p, StartNotes.ContinueBig));
    }

    [Fact]
    public void TheSheetHasTheSameSizesForAPluginThatIsOff()
    {
        string dir = AppContext.BaseDirectory; while (dir != null && !File.Exists(Path.Combine(dir, "builder", "startmenus.py"))) dir = Path.GetDirectoryName(dir); Assert.NotNull(dir);
        string css = File.ReadAllText(Path.Combine(dir, "skin/outlier/styles/startmenus.uss"));
        foreach (float big in new[] { StartNotes.ContinueBig, StartNotes.ChoiceBig }) { string n = big.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); Assert.Contains($"scale: {n} {n};", css); }
    }

    [Fact]
    public void ALongNameIsSmaller() { Assert.Equal(108, StartNotes.NameSize("Roda JC Kerkrade", 2257)); Assert.InRange(StartNotes.NameSize("Borussia Mönchengladbach", 2257), 80, 90); Assert.Equal(60, StartNotes.NameSize(new string('a', 60), 2257)); Assert.Equal(81, StartNotes.LineSize("FC Groningen, away", 2257)); Assert.InRange(StartNotes.NameSize("Roda JC Kerkrade", 1680), 90, 105); Assert.InRange(StartNotes.LineSize("Borussia Mönchengladbach, away", 2257), 45, 55); }

    [Fact]
    public void OldFilesGoAndTheirBadgesWithThem()
    {
        var files = Enumerable.Range(1, 50).Select(i => ("note-" + i, new DateTime(2026, 1, 1).AddDays(i))).ToList();
        var go = StartNotes.TooMany(files, 40); Assert.Equal(10, go.Count); Assert.Contains("note-1", go); Assert.DoesNotContain("note-50", go);
    }

    [Fact]
    public void FileNamesAreSafe() { Assert.Equal("roda-jc-kerkrade", StartNotes.Slug("Roda JC Kerkrade")); Assert.Matches("^[a-z0-9-]+$", StartNotes.Slug("../Čačak: 1/2")); Assert.NotEqual("", StartNotes.Slug("上海")); Assert.NotEqual(StartNotes.Slug("上海"), StartNotes.Slug("北京")); }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APictureIsWrittenWhole(bool clear)
    {
        const int w = 37, h = 21; var px = new byte[w * h * 4]; new Random(4).NextBytes(px);
        using var m = new MemoryStream(); PngOut.Write(m, px, w, h, clear); var b = m.ToArray();
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, b.Take(8)); int at = 8; var idat = new MemoryStream(); int n = clear ? 4 : 3; bool end = false;
        while (at < b.Length)
        {
            int len = b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]; string kind = System.Text.Encoding.ASCII.GetString(b, at + 4, 4);
            uint crc = (uint)(b[at + 8 + len] << 24 | b[at + 9 + len] << 16 | b[at + 10 + len] << 8 | b[at + 11 + len]); Assert.Equal(Crc(b, at + 4, len + 4), crc);
            if (kind == "IHDR") { Assert.Equal(w, b[at + 11]); Assert.Equal(h, b[at + 15]); Assert.Equal(clear ? 6 : 2, b[at + 17]); }
            if (kind == "IDAT") idat.Write(b, at + 8, len); if (kind == "IEND") end = true; at += 12 + len;
        }
        var back = PngOut.Read(b); Assert.Equal((w, h), (back.W, back.H)); for (int i = 0; i < px.Length; i++) Assert.Equal(!clear && i % 4 == 3 ? 255 : px[i], back.Rgba[i]);
        Assert.ThrowsAny<Exception>(() => PngOut.Read(b.Take(b.Length / 2).ToArray())); Assert.ThrowsAny<Exception>(() => PngOut.Read(new byte[10]));
        Assert.True(end); idat.Position = 0; using var z = new ZLibStream(idat, CompressionMode.Decompress); using var o = new MemoryStream(); z.CopyTo(o); var raw = o.ToArray(); Assert.Equal(h * (1 + w * n), raw.Length);
        var was = new byte[w * n];
        for (int y = 0; y < h; y++)
        {
            int row = y * (1 + w * n); Assert.Equal(2, raw[row]);                                    // each row as the difference from the one above it
            for (int x = 0; x < w * n; x++) { was[x] += raw[row + 1 + x]; Assert.Equal(px[(h - 1 - y) * w * 4 + x / n * 4 + x % n], was[x]); }      // the game's rows begin at the foot
        }
    }
    private static uint Crc(byte[] b, int at, int n) { uint c = ~0u; for (int i = at; i < at + n; i++) { c ^= b[i]; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320u : c >> 1; } return ~c; }

    [Fact]
    public void TheInkOnAClubsButtonCanBeRead()
    {
        foreach (uint c in new uint[] { 0xF2DF3A, 0xC8102E, 0x000000, 0xFFFFFF, 0x6CABDD, 0x2E9A4B, 0x808080 }) Assert.True(ClubInk.Contrast(StartNotes.InkOn(c), c) >= 4.5, $"{c:X6}");
        Assert.Equal(0x14130Au, StartNotes.InkOn(0xF2DF3A)); Assert.Equal(0xFFFFFFu, StartNotes.InkOn(0xC8102E));
    }
}
