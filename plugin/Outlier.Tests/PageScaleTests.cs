using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The pages drawn for 21:9 on a 16:9 screen: 1,680 units wide, about 860 high under FM's two bars
public class PageScaleTests
{
    private const float W = 1680, H = 860;

    private static readonly (string Name, float MinW, float MinH, float Less, Func<float, float, IEnumerable<(string, Bx)>> Pages)[] All =
    {
        ("club", ClubPlan.MinW, ClubPlan.MinH, 0, Clubs.Pages), ("board", ClubPlan.MinW, ClubPlan.MinH, 0, Clubs.Boards), ("home", HomePlan.MinW, HomePlan.MinH, 0, Homes.Pages), ("comp", CompSitePlan.MinW, CompSitePlan.MinH, 0, Comps.Pages),
        ("table", CompTablePlan.MinW, CompTablePlan.MinH, 0, Comps.TablePages), ("stats", CompStatsPlan.MinW, CompStatsPlan.MinH, 0, Stats.Pages), ("recruit", RecruitDraw.MinW, RecruitDraw.MinH, 0, Recruits.Pages), ("hires", StaffOffersPlan.MinW, StaffOffersPlan.MinH, 0, Hires.Pages), ("crew", CrewPlan.MinW, CrewPlan.MinH, 0, Crews.Pages),
        ("feedback", FeedbackPlan.MinW, FeedbackPlan.MinH, 47, Feedbacks.Pages), ("report", ReportPlan.MinW, ReportPlan.MinH, 156, Reports.Pages), ("press", PressPlan.LeastW, PressPlan.LeastH, 0, Presses.Pages),
    };
    public static IEnumerable<object[]> Names() => All.Select(a => new object[] { a.Name });

    [Theory, MemberData(nameof(Names))]
    public void A_page_with_the_room_it_asks_for_is_left_as_it_is(string name)
    {
        var a = All.First(q => q.Name == name);
        Assert.True(PageScale.Fit(a.MinW, a.MinH, a.MinW, a.MinH, out float w, out float h, out float k));
        Assert.Equal((a.MinW, a.MinH, 1f), (w, h, k));
        // his screen, with the side list and without
        foreach (float wide in new[] { 2061f, 2257.5f }.Where(q => q >= a.MinW)) { Assert.True(PageScale.Fit(wide, 889 - a.Less, a.MinW, a.MinH, out w, out h, out k)); Assert.Equal((wide, 889 - a.Less, 1f), (w, h, k)); }
        var page = a.Pages(2258, 889 - a.Less).First().Item2; string was = Said(page);
        Assert.Same(page, PageScale.Shrink(page, 1)); Assert.Equal(was, Said(page));
    }

    [Theory, MemberData(nameof(Names))]
    public void On_a_16_9_screen_it_is_drawn_whole(string name)
    {
        var a = All.First(q => q.Name == name);
        Assert.True(PageScale.Fit(W, H - a.Less, a.MinW, a.MinH, out float w, out float h, out float k));
        Assert.InRange(k, PageScale.Least, 0.99f); Assert.True(w >= a.MinW && h >= a.MinH);
        Assert.InRange(w * k, W - 1, W + 1); Assert.InRange(h * k, H - a.Less - 1, H - a.Less + 1);
        foreach (var ((id, page), (_, full)) in a.Pages(w, h).Zip(a.Pages(w, h)))
        {
            var small = Texts(PageScale.Shrink(page, k)).ToList(); var large = Texts(full).ToList();
            Assert.InRange(page.W, W - 1, W + 1); Assert.Equal(large.Count, small.Count);
            for (int i = 0; i < small.Count; i++)
            {
                var (s, l) = (small[i], large[i]); Assert.Equal(l.Text, s.Text);
                Assert.True(Math.Abs(s.W - l.W * k) < 0.02f && Math.Abs(s.X - l.X * k) < 0.02f, $"{id}: '{s.Text}' stands elsewhere");
                Assert.True(s.Size <= l.Size + 0.01f && s.Size >= Math.Floor(l.Size * k), $"{id}: '{s.Text}' {l.Size} became {s.Size}");
                // letters kept larger than the page is made only where their box has room for them
                if (s.Size > l.Size * k + 0.02f && !s.Wrap) Assert.True(Sheet.Wide(s.Text, s.Size, s.Bold) <= s.W && s.Size * 1.2f <= s.H, $"{id}: '{s.Text}' has no room at {s.Size}");
            }
        }
    }

    [Fact]
    public void Most_letters_stay_easily_read()
    {
        int all = 0, small = 0;
        foreach (var a in All)
        {
            PageScale.Fit(W, H - a.Less, a.MinW, a.MinH, out float w, out float h, out float k);
            foreach (var (id, page) in a.Pages(w, h).Where(q => !q.Item1.Contains("long"))) foreach (var t in Texts(PageScale.Shrink(page, k))) { all++; if (t.Size < 10) small++; }
        }
        Assert.True(small < all * 0.06, $"{small} of {all} words are under 10 units");
    }

    [Fact]
    public void Too_narrow_a_page_is_left_to_FM()
    {
        Assert.False(PageScale.Fit(1484, 889, ClubPlan.MinW, ClubPlan.MinH, out float w, out float h, out float k));
        Assert.Equal((1484f, 889f, 1f), (w, h, k)); Assert.False(ClubPlan.Fits(w, h));
    }

    [Fact]
    public void Rows_made_later_have_the_same_letters_as_those_made_at_once()
    {
        var page = new Bx { W = 1000, H = 500 }; var t = page.Add(new Bx { Key = "t", W = 1000, H = 500 });
        t.Add(new Bx { W = 400, H = 300, Scrolls = true, Rows = 200, RowH = 20, Row = i => { var r = new Bx { Y = i * 20, W = 400, H = 20 }; Sheet.T(r, 0, 0, i == 3 ? 78 : 200, "Schwarzen", 12); return r; } });
        PageScale.Shrink(page, 0.84f);
        var list = page.Kids[0].Kids[0]; var sizes = Enumerable.Range(0, 200).Select(i => list.Row(i).Kids[0].Size).Distinct().ToList();
        Assert.Single(sizes); Assert.InRange(list.RowH, 16.79f, 16.81f); Assert.InRange(list.Row(150).Y, 2519.9f, 2520.1f);
    }

    private static IEnumerable<Bx> Texts(Bx b) => b.Every().SelectMany(k => Texts(k).Prepend(k)).Where(k => !string.IsNullOrEmpty(k.Text));
    private static string Said(Bx b) => $"{b.X},{b.Y},{b.W},{b.H},{b.Size},{b.Text};" + string.Concat(b.Every().Select(Said));
}
