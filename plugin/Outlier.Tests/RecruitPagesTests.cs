using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The recruitment pages as boxes, for every club of Recruits, at the size of the owner's screen beside the side list, at a wider
// one and at the least they take: nothing stands out of its parent, no words over other words, no words wider than their box but
// names and FM's own sentences.
public class RecruitPagesTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 889f }, new object[] { 2400f, 1000f }, new object[] { 1980f, 1067f }, new object[] { RecruitDraw.MinW, RecruitDraw.MinH },
        new object[] { 1650f, 889f }, new object[] { 1483f, 889f }, new object[] { FindPlan.FindW, FindPlan.FindH } };      // a 16:9 screen, with the side list as a strip and open, and the least: Find Players isn't made smaller for it

    // the staff offers are made of the same pieces (StaffOffersPlan)
    private static IEnumerable<(string, Bx)> All(float w, float h) => w < RecruitDraw.MinW ? Finds.Pages(w, h) : Recruits.Pages(w, h).Concat(Finds.Pages(w, h)).Concat(Hires.Pages(w, h)).Concat(Crews.Pages(Math.Max(w, CrewPlan.MinW), Math.Max(h, CrewPlan.MinH)));      // and so are Staff's (CrewPlan)

    // every box with its place on the page; end: where the list it is in is cut off
    private static IEnumerable<(Bx B, float X, float Y, string Path)> All(Bx b, float x, float y, string path, float end = 1e6f)
    {
        if (y + b.H > end + 0.5f) yield break;                                  // scrolled out of sight
        yield return (b, x, y, path);
        float e = b.Edge != null ? 1 : 0;
        if (b.Scrolls) end = Math.Min(end, y + b.H);
        foreach (var k in b.Every()) foreach (var q in All(k, x + e + k.X, y + e + k.Y, path + "/" + (k.Key ?? k.Text ?? "."), end)) yield return q;
    }

    [Theory, MemberData(nameof(Sizes))]
    public void Nothing_stands_out_of_its_parent(float w, float h)
    {
        var bad = new List<string>();
        void Look(Bx b, string path)
        {
            float e = b.Edge != null ? 2 : 0;
            foreach (var k in b.Every())
            {
                string at = path + "/" + (k.Key ?? k.Text ?? ".");
                if (k.W < 0 || k.H < 0 || k.X < -0.6f || k.Y < -0.6f || k.X + k.W > b.W - e + 0.6f || !b.Scrolls && k.Y + k.H > b.H - e + 0.6f) bad.Add($"{at}: {k.X},{k.Y} {k.W}x{k.H} in {b.W}x{b.H}");
                Look(k, at);
            }
        }
        foreach (var (name, page) in All(w, h)) Look(page, name);
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Take(30)));
    }

    [Theory, MemberData(nameof(Sizes))]
    public void No_words_over_other_words(float w, float h)
    {
        var bad = new List<string>();
        foreach (var (name, page) in All(w, h))
            foreach (var tile in page.Kids)
            {
                // what the words take, not their box
                var whole = All(tile, tile.X, tile.Y, tile.Key).ToList(); var over = whole.Select((q, i) => (q.B, q.X, q.Y, I: i)).Where(q => q.B.Solid).ToList();      // what hangs open hides what is under it
                var words = whole.Where((q, i) => !string.IsNullOrEmpty(q.B.Text) && !q.B.Wrap && !over.Exists(o => o.I > i && q.X + q.B.W / 2 > o.X && q.X + q.B.W / 2 < o.X + o.B.W && q.Y + q.B.H / 2 > o.Y && q.Y + q.B.H / 2 < o.Y + o.B.H)).Select(q =>
                {
                    float tw = Math.Min(q.B.W, Sheet.Wide(q.B.Text, q.B.Size, q.B.Bold) * (q.B.Narrow ? q.B.Size > 16 ? 0.83f : 0.72f : 0.86f)), l = q.B.Align < 0 ? q.X : q.B.Align > 0 ? q.X + q.B.W - tw : q.X + (q.B.W - tw) / 2, m = q.Y + q.B.H / 2;
                    return (L: l, R: l + tw, T: m - q.B.Size * 0.5f, B: m + q.B.Size * 0.5f, S: q.B.Text);
                }).ToList();
                for (int i = 0; i < words.Count; i++)
                    for (int j = i + 1; j < words.Count; j++)
                        if (words[i].L < words[j].R - 0.5f && words[i].R > words[j].L + 0.5f && words[i].T < words[j].B && words[i].B > words[j].T) bad.Add($"{name}/{tile.Key}: \"{words[i].S}\" and \"{words[j].S}\"");
            }
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Distinct().Take(30)));
    }

    [Theory, MemberData(nameof(Sizes))]
    public void Words_fit_their_box(float w, float h)
    {
        var bad = new List<string>();
        foreach (var (name, page) in All(w, h))
            foreach (var (b, _, _, path) in All(page, 0, 0, name))
            {
                if (b.Act != null && Sheet.Wide(b.Act.Text, 13, false) * 0.94f > b.W - 10) bad.Add($"{path}: the button {b.Act.Text} in {b.W:0}");      // stands in where FM's own words are too long
                if (string.IsNullOrEmpty(b.Text) || b.Link != null || b.Text.StartsWith("VriendenLoterij")) continue;     // a name: as much as fits
                float wide = Sheet.Wide(b.Text, b.Size, b.Bold) * (b.Narrow ? b.Size > 16 ? 0.83f : 0.72f : 0.94f);      // FM's condensed face, measured on the owner's pictures of 0.10.22: 0.67 to 0.69 of it at 12 to 13.5, 0.74 to 0.81 at 17
                if (b.Wrap ? wide / b.W > Math.Floor(b.H / (b.Size * 1.3f)) : wide > b.W + 0.5f) bad.Add($"{path}: {wide:0} in {b.W:0}");
            }
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Distinct().Take(40)));
    }

    // The owner's 0.10.23 picture showed buttons of three kinds beside each other. Under a player in Find Players: one row of what to do now, large, and one of the rest, each row of one height, its ends at the card's
    [Theory, MemberData(nameof(Sizes))]
    public void The_buttons_under_a_player_stand_in_two_rows(float w, float h)
    {
        int rows = 0, sent = 0;
        foreach (var (name, page) in Finds.Pages(w, h))
        {
            var t = page.Kids.FirstOrDefault(k => k.Key == "case"); var line = t?.Kids?.Where(b => b.H == 1 && b.W == t.W - 2 && b.Y > 200).OrderBy(b => b.Y).LastOrDefault(); if (line == null) continue;
            var all = t.Kids.Where(b => b.Y > line.Y && (b.Act != null || b.Do != null)).ToList(); if (!all.Exists(b => b.Act?.Id == RecruitDraw.Do.Offer)) continue;
            rows++; var two = all.GroupBy(b => b.Y).OrderBy(g => g.Key).Select(g => g.OrderBy(b => b.X).ToList()).ToList(); Assert.Equal(2, two.Count); Assert.InRange(two[0].Count, 1, 2); Assert.InRange(two[1].Count, 2, 3);
            Assert.Contains(two[0], b => b.Act?.Text == "Make Offer"); Assert.Single(two[0], b => b.Act.Main); Assert.Contains(two[1], b => b.Act?.Id is RecruitDraw.Do.Shortlist or RecruitDraw.Do.OffShortlist); if (two[0][0].Act.Id == RecruitDraw.Do.Scout) sent++;
            foreach (var l in two) { Assert.Single(l.Select(b => b.H).Distinct()); Assert.Equal(two[0][0].X, l[0].X); Assert.Equal((double)(two[0][^1].X + two[0][^1].W), l[^1].X + l[^1].W, 1); for (int i = 1; i < l.Count; i++) Assert.Equal(10.0, l[i].X - l[i - 1].X - l[i - 1].W, 1); }
            Assert.True(two[1][0].Y + two[1][0].H < t.H - 6, name);
            foreach (var b in all.Where(b => b.Act != null))
            {
                Assert.Null(b.Kids); Assert.Null(b.Text); Assert.Null(b.Art); Assert.Null(b.Icon);
                Assert.DoesNotContain(t.Kids, o => !ReferenceEquals(o, b) && o.X < b.X + b.W && o.X + o.W > b.X && o.Y < b.Y + b.H && o.Y + o.H > b.Y);
            }
        }
        Assert.True(rows > 0 && sent > 0);
    }

    // What is made later lies on top, and takes the mouse where it takes any at all: a hover icon under it would never open its card
    [Theory, MemberData(nameof(Sizes))]
    public void Nothing_lies_over_a_hover_icon(float w, float h)
    {
        var bad = new List<string>();
        int icons = 0;
        foreach (var (name, page) in w < RecruitDraw.MinW ? Finds.Pages(w, h) : Recruits.Pages(w, h).Concat(Finds.Pages(w, h)))
        {
            var all = All(page, 0, 0, name).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].B.Icon == null) continue;
                icons++;
                for (int j = i + 1; j < all.Count; j++)
                {
                    var (b, x, y, path) = all[j];
                    if (path.Contains("/menu")) continue;      // the menu of columns is meant to lie over the page, and goes with a press
                    if (b.Do == null && (b.Tip == null || b.Icon != null) && b.Act == null && !b.Scrolls && !(b.Link is { Is: true } && b.Text != null)) continue;
                    if (x < all[i].X + 16 && x + b.W > all[i].X && y < all[i].Y + 22 && y + b.H > all[i].Y) bad.Add($"{all[i].Path} under {path}");
                }
            }
        }
        Assert.True(icons > 10);
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Distinct().Take(30)));
    }

    [Fact]
    public void A_name_is_shortened_not_cut()
    {
        Assert.Equal("Bram Dekker", RecruitDraw.Fit("Bram Dekker", 200, 13));
        Assert.Equal("J. F. van der Laan", RecruitDraw.Fit("Juan Fernando van der Laan", 150, 13));
        Assert.Equal("van der Laan", RecruitDraw.Fit("Juan Fernando van der Laan", 95, 13));
        Assert.Equal("Gilberto", RecruitDraw.Fit("Gilberto", 10, 13));
        var link = new Named { Raw = "\u0001data\u0002Juan Laan\u0001", Name = "Juan Laan", Ref = 1 };
        Assert.Equal("\u0001data\u0002J. Laan\u0001", RecruitDraw.As(link, "J. Laan").Raw);
        Assert.Same(link, RecruitDraw.As(link, "Juan Laan"));
    }

    [Fact]
    public void Money_lasts_from_the_seasons_rate()
    {
        var p = new Purse { Sign = "\u00a3", Scouting = 270e3, ScoutedThisSeason = 120e3 };
        var (rate, months, until) = RecruitRule.Lasts(p, (2033, 11, 1));            // four months in
        Assert.Equal(30, rate / 1000, 0); Assert.Equal(9, months, 0); Assert.Contains("to August", until);
        Assert.Equal("", RecruitRule.Lasts(new Purse { Scouting = 1 }, (2033, 11, 1)).Until);
    }
}
