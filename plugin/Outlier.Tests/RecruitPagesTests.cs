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
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 889f }, new object[] { 2400f, 1000f }, new object[] { 1980f, 1067f }, new object[] { RecruitDraw.MinW, RecruitDraw.MinH } };

    // the staff offers are made of the same pieces (StaffOffersPlan)
    private static IEnumerable<(string, Bx)> All(float w, float h) => Recruits.Pages(w, h).Concat(Finds.Pages(w, h)).Concat(Hires.Pages(w, h));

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
                var words = All(tile, tile.X, tile.Y, tile.Key).Where(q => !string.IsNullOrEmpty(q.B.Text) && !q.B.Wrap).Select(q =>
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

    // The owner's 0.10.23 picture: four buttons in one row, of three kinds. One size, one line, and nothing on them but their words
    [Theory, MemberData(nameof(Sizes))]
    public void The_buttons_under_a_target_are_one_row(float w, float h)
    {
        int rows = 0;
        foreach (var (name, page) in Recruits.Pages(w, h))
        {
            var judge = page.Kids.FirstOrDefault(k => k.Key == "judge");
            var row = judge?.Kids?.Where(b => b.Act != null && (b.Act.Id is 0 or RecruitDraw.Do.Offer or RecruitDraw.Do.Scout or RecruitDraw.Do.StopScout or RecruitDraw.Do.Plan)).OrderBy(b => b.X).ToList();
            if (row == null || row.Count == 0) continue;
            rows++;
            Assert.Equal(4, row.Count);
            Assert.Equal(new[] { "Make Offer", row[1].Act.Id == RecruitDraw.Do.Scout ? "Scout" : "Stop Scouting", "Add to Plan", "Actions" }, row.Select(b => b.Act.Text));
            Assert.Single(row.Select(b => (b.Y, b.H)).Distinct());
            Assert.True(row.Max(b => b.W) - row.Min(b => b.W) < 4, name);
            for (int i = 1; i < row.Count; i++) Assert.Equal(8.0, row[i].X - row[i - 1].X - row[i - 1].W, 1);
            foreach (var b in row)
            {
                Assert.Null(b.Kids); Assert.Null(b.Text); Assert.Null(b.Art); Assert.Null(b.Icon);
                Assert.DoesNotContain(judge.Kids, o => !ReferenceEquals(o, b) && o.X < b.X + b.W && o.X + o.W > b.X && o.Y < b.Y + b.H && o.Y + o.H > b.Y);
            }
        }
        Assert.True(rows > 0);
    }

    // What is made later lies on top, and takes the mouse where it takes any at all: a hover icon under it would never open its card
    [Theory, MemberData(nameof(Sizes))]
    public void Nothing_lies_over_a_hover_icon(float w, float h)
    {
        var bad = new List<string>();
        int icons = 0;
        foreach (var (name, page) in Recruits.Pages(w, h).Concat(Finds.Pages(w, h)))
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
    public void The_chosen_player_does_not_change_the_list()
    {
        // choosing another player must not make the list anew: only the plot and the judgement change
        var f = Recruits.Full();
        var a = TargetsPlan.Build(f, new RecruitView { Pos = "DM", Sel = f.Of("DM").Targets[0].Id }, 2061, 889);
        var b = TargetsPlan.Build(f, new RecruitView { Pos = "DM", Sel = f.Of("DM").Targets[1].Id }, 2061, 889);
        string Say(Bx p, string key) => string.Join("|", All(p.Kids.First(k => k.Key == key), 0, 0, "").Select(q => $"{q.X},{q.Y},{q.B.W},{q.B.H},{q.B.Text},{q.B.Fill}"));
        Assert.NotEqual(a.Pick, b.Pick);
        Assert.Equal(Say(a, "list"), Say(b, "list"));
        Assert.NotEqual(Say(a, "judge"), Say(b, "judge"));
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
