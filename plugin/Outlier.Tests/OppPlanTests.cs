using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class OppPlanTests
{
    private static OppPlan.Shape S(string name, float min, float ccc, float starts = float.NaN) =>
        new() { Name = name, Min = min, Ccc = ccc, Starts = starts };

    [Fact]
    public void Order_sorts_by_minutes_and_gives_shares()
    {
        var l = OppPlan.Order(new[] { S("4-3-3", 300, 2), S("4-4-2", 900, 5), S("", 50, 1), S("3-5-2", 0, 0), null });
        Assert.Equal(new[] { "4-4-2", "4-3-3" }, l.Select(x => x.Name));
        Assert.Equal(0.75f, l[0].Share, 0.0001f);
        Assert.Equal(0.25f, l[1].Share, 0.0001f);
    }

    [Fact]
    public void Order_ties_go_by_name()
    {
        var l = OppPlan.Order(new[] { S("B", 100, 1), S("A", 100, 1) });
        Assert.Equal(new[] { "A", "B" }, l.Select(x => x.Name));
    }

    [Fact]
    public void Per90_and_rating_need_90_minutes()
    {
        var a = S("4-4-2", 180, 3);
        Assert.Equal(1.5f, a.Per90, 0.0001f);
        Assert.True(a.Rated);
        var b = S("5-3-2", 89, 4);
        Assert.False(b.Rated);
        var c = S("4-2-3-1", 200, float.NaN);
        Assert.False(c.Rated);
        Assert.True(float.IsNaN(c.Per90));
        Assert.Equal("-", OppPlan.Rate(c.Per90));
    }

    [Fact]
    public void Most_breaks_ties_by_minutes_then_name()
    {
        var l = new List<OppPlan.Shape> { S("B", 180, 2), S("A", 180, 2), S("C", 360, 4) };
        Assert.Equal("C", OppPlan.Most(l).Name);
        l = new List<OppPlan.Shape> { S("B", 180, 2), S("A", 180, 2) };
        Assert.Equal("A", OppPlan.Most(l).Name);
    }

    [Fact]
    public void Points_when_nothing_is_known()
    {
        var w = OppPlan.Points(new List<OppPlan.Shape>(), new List<OppPlan.Shape>());
        Assert.Equal(new[] { ("This season", "No formation figures yet") }, w);
    }

    [Fact]
    public void Points_name_the_main_shape_the_best_and_the_worst()
    {
        var with = OppPlan.Order(new[] { S("4-4-2 Diamond Narrow", 900, 6, 10), S("4-3-3 DM Wide", 360, 6, 4), S("5-3-2", 60, 2, 0) });
        var without = OppPlan.Order(new[] { S("4-4-2", 900, 3), S("4-5-1", 360, 4) });
        var w = OppPlan.Points(with, without);
        Assert.Equal(4, w.Count);
        Assert.Equal(("With the ball", "Mostly 4-4-2 Diamond Narrow (68% of minutes, 10 starts); also 4-3-3 DM Wide (27%)"), w[0]);
        Assert.Equal(("Creating", "Most in 4-3-3 DM Wide: 1.50 clear-cut chances a 90"), w[1]);
        Assert.Equal(("Without the ball", "Mostly 4-4-2 (71% of minutes)"), w[2]);
        Assert.Equal(("Conceding", "Most in 4-5-1 (1.00 a 90), least in 4-4-2 (0.30)"), w[3]);
    }

    [Fact]
    public void Points_for_one_shape_only()
    {
        var with = OppPlan.Order(new[] { S("4-2-3-1", 450, 5, 5) });
        var without = OppPlan.Order(new[] { S("4-4-1-1", 450, 2) });
        var w = OppPlan.Points(with, without);
        Assert.Equal(("With the ball", "Always 4-2-3-1 so far (5 starts)"), w[0]);
        Assert.Equal(("Creating", "1.00 clear-cut chances a 90 in 4-2-3-1"), w[1]);
        Assert.Equal(("Without the ball", "Always 4-4-1-1 so far"), w[2]);
        Assert.Equal(("Conceding", "0.40 clear-cut chances a 90 in 4-4-1-1"), w[3]);
    }

    [Fact]
    public void Points_leave_out_a_small_second_shape_and_unrated_rates()
    {
        var with = OppPlan.Order(new[] { S("4-4-2", 900, 5, 1), S("4-3-3", 80, 3, 0) });
        var w = OppPlan.Points(with, new List<OppPlan.Shape>());
        Assert.Equal(2, w.Count);
        Assert.Equal(("With the ball", "Mostly 4-4-2 (92% of minutes, 1 start)"), w[0]);
        Assert.Equal(("Creating", "0.50 clear-cut chances a 90 in 4-4-2"), w[1]);
    }

    [Fact]
    public void Points_fit_one_line_at_21_9_for_Nathans_opposition()
    {
        // FC Groningen in Nathan's 0.10.12 log: the longest point must fit the 586-unit text column at 12 px (0.6 em a
        // character, OppPlan.NameSize's regular face)
        var with = OppPlan.Order(new[] { S("4-4-2 Diamond Narrow", 1592, 20, 26), S("4-2-3-1 DM AM Wide", 172, 0, 2), S("5-2-1-2 DM AM", 125, 0, 0) });
        var without = OppPlan.Order(new[] { S("4-4-2 2DM", 1397, 31), S("4-4-2 Diamond Narrow", 195, 2), S("4-2-3-1 DM AM Wide", 172, 1), S("5-2-1-2 DM AM", 125, 1) });
        foreach (var (_, text) in OppPlan.Points(with, without)) Assert.True(text.Length * 0.6f * 12f <= 586f, text);
    }

    [Theory]
    [InlineData("4-4-2 Diamond Narrow", 172f, true, 12f)]
    [InlineData("4-4-2 Diamond Narrow", 146f, true, 11f)]
    [InlineData("4-2-3-1 DM AM Wide", 172f, false, 12f)]
    [InlineData("4-1-2-1-2 DM AM Narrow", 172f, true, 11f)]
    public void A_formation_name_gets_the_size_it_fits_at(string name, float width, bool bold, float size)
    {
        Assert.Equal(size, OppPlan.NameSize(name, width, bold));
    }

    [Theory]
    // 0.10.14 at 21:9: the panel 722 wide, each table 338; name cells 160 with the ball, 174 without, less 4
    [InlineData("4-4-2 Diamond Narrow", 156f, true, 13f, false)]   // bold would be 177: white regular at 13
    [InlineData("4-4-2 Diamond Narrow", 156f, false, 13f, false)]
    [InlineData("4-4-2 2DM", 170f, true, 13f, true)]
    [InlineData("4-2-3-1 DM AM Wide", 170f, true, 13f, true)]       // 159 bold
    [InlineData("4-2-3-1 DM AM Narrow", 156f, false, 13f, false)]
    [InlineData("4-1-2-1-2 DM AM Narrow", 156f, false, 11f, false)] // 22 letters: 158 at 12, 145 at 11
    [InlineData("4-1-2-1-2 DM AM Narrow", 170f, true, 12f, false)]
    [InlineData("A very long formation name indeed", 120f, true, 11f, false)]   // the smallest; the cell cuts it, the tip has it
    public void A_formation_name_gets_its_size_and_weight(string name, float width, bool top, float size, bool bold)
    {
        Assert.Equal((size, bold), OppPlan.NameFit(name, width, top));
    }

    [Fact]
    public void Names_in_one_table_differ_in_size_only_when_one_does_not_fit()
    {
        // a top row never gets bold at a smaller size than the rows under it
        foreach (var n in new[] { "4-4-2 Diamond Narrow", "4-4-2 2DM", "4-2-3-1 DM AM Wide", "5-2-1-2 DM AM" })
            foreach (var w in new[] { 140f, 156f, 170f, 200f })
            {
                var (size, bold) = OppPlan.NameFit(n, w, true);
                var (rest, _) = OppPlan.NameFit(n, w, false);
                Assert.Equal(rest, size);
                if (bold) Assert.Equal(OppPlan.RowText, size);
            }
    }

    [Fact]
    public void TextSize_takes_the_first_size_that_fits_else_the_last()
    {
        Assert.Equal(13f, OppPlan.TextSize("Most in 4-4-2 2DM (2.00 a 90), least in 4-2-3-1 DM AM Wide (0.52)", 544f, false, 13f, 12f, 11f));
        Assert.Equal(11f, OppPlan.TextSize("Most in 4-2-3-1 DM AM Narrow (2.00 a 90), least in 4-4-2 Diamond Narrow (0.52)", 544f, false, 13f, 12f, 11f));
        Assert.Equal(11f, OppPlan.TextSize(new string('x', 200), 544f, false, 13f, 12f, 11f));
        Assert.Equal(13f, OppPlan.TextSize("", 10f, true, 13f));
    }

    // ---- v2 (0.10.18): the free column and the line-up ----------------------------------------------------------------

    private static float Col(int c) => 11.3f + 82.03f * c;
    private static float Cells(int n) => 82.03f * n - 15.75f;

    // the Overview at 21:9 as opposition.py lays it out: Upcoming Match 12 x 4, Manager Information and Notable Players
    // 9 x 2 each, News 6 | Fixture Schedule 6 | General Performance 9 under them; the grid 27 columns wide
    private static List<(float, float, float, float)> V2Tiles() => new()
    {
        (Col(0), 0f, Cells(12), Cells(4)), (Col(12), 0f, Cells(9), Cells(2)), (Col(12), 82.03f * 2, Cells(9), Cells(2)),
        (Col(0), 82.03f * 4, Cells(6), Cells(4)), (Col(6), 82.03f * 4, Cells(6), Cells(4)), (Col(12), 82.03f * 4, Cells(9), Cells(4)),
    };

    [Fact]
    public void FreeColumn_is_the_last_six_cells_top_to_bottom()
    {
        float width = 2 * 11.3f + Cells(27);
        var f = OppPlan.FreeColumn(V2Tiles(), width, 440f, 600f);
        Assert.NotNull(f);
        Assert.Equal(Col(21), f.Value.X, 0.05f);
        Assert.Equal(0f, f.Value.Y, 0.05f);
        Assert.Equal(Cells(6), f.Value.W, 0.05f);   // 476.4
        Assert.Equal(Cells(8), f.Value.H, 0.05f);   // 640.5
    }

    // Team Report > Overview beside the side list, 0.10.20 (Nathan's log and picture): the grid 1648 x 663 with its 20 columns
    // at the page's left, 50 down; the page 2061 wide
    private static List<(float, float, float, float)> Beside() => new()
    {
        (11.8f, 11.8f, Cells(12), Cells(4)), (11.8f + 82.03f * 12, 11.8f, Cells(8), Cells(2)), (11.8f + 82.03f * 12, 11.8f + 82.03f * 2, Cells(8), Cells(2)),
        (11.8f, 11.8f + 82.03f * 4, Cells(6), Cells(4)), (11.8f + 82.03f * 6, 11.8f + 82.03f * 4, Cells(6), Cells(4)), (11.8f + 82.03f * 12, 11.8f + 82.03f * 4, Cells(8), Cells(4)),
    };

    [Fact]
    public void FreeColumn_finds_none_inside_a_grid_as_wide_as_its_tiles() => Assert.Null(OppPlan.FreeColumn(Beside(), 1648f, 370f, 600f));

    [Theory]
    [InlineData(0)]    // FM's scroll view as wide as the page
    [InlineData(4)]    // or its four layers only as wide as the grid
    public void FreeLayer_is_the_first_as_wide_as_the_page(int narrow)
    {
        var up = new List<(float, float, float)>();
        for (int i = 0; i < narrow; i++) up.Add((0f, 0f, 1648f));
        up.Add((0f, 50f, 2061f));
        up.Add((196f, 106f, 2257.5f));
        var f = OppPlan.FreeLayer(Beside(), up, 370f, 600f);
        Assert.NotNull(f);
        Assert.Equal(narrow, f.Value.Layer);
        Assert.InRange(f.Value.W, 390f, 400f);
        Assert.Equal(11.8f + 82.03f * 20, f.Value.X, 0.05f);
        Assert.Equal(2061f - 11.8f, f.Value.X + f.Value.W, 0.05f);   // the page's right margin as its left
        Assert.Equal(61.8f, f.Value.Y, 0.05f);
        Assert.Equal(Cells(8), f.Value.H, 0.05f);
    }

    [Fact]
    public void FreeLayer_none_at_16_9_or_in_the_window_with_the_side_list()
    {
        Assert.Null(OppPlan.FreeLayer(Beside(), new() { (15.8f, 5.3f, 1680f), (15.8f, 190f, 1680f) }, 370f, 600f));
        Assert.Null(OppPlan.FreeLayer(Beside(), new() { (0f, 0f, 1648f), (196f, 106f, 2257.5f) }, 370f, 600f));
        Assert.Null(OppPlan.FreeLayer(Beside(), new() { (0f, 0f, float.NaN) }, 370f, 600f));
    }

    [Fact]
    public void FreeColumn_gives_nothing_at_16_9_or_when_low()
    {
        // 16:9: FM's 20 columns, all taken (Upcoming Match 12 | 8; News 6 | Fixture Schedule 6 | General Performance 8)
        var t = new List<(float, float, float, float)>
        {
            (Col(0), 0f, Cells(12), Cells(4)), (Col(12), 0f, Cells(8), Cells(2)), (Col(12), 82.03f * 2, Cells(8), Cells(2)),
            (Col(0), 82.03f * 4, Cells(6), Cells(4)), (Col(6), 82.03f * 4, Cells(6), Cells(4)), (Col(12), 82.03f * 4, Cells(8), Cells(4)),
        };
        Assert.Null(OppPlan.FreeColumn(t, 2 * 11.3f + Cells(20), 440f, 600f));
        Assert.Null(OppPlan.FreeColumn(V2Tiles(), 2 * 11.3f + Cells(27), 440f, 700f));
        Assert.Null(OppPlan.FreeColumn(new List<(float, float, float, float)>(), 2000f, 440f, 600f));
        Assert.Null(OppPlan.FreeColumn(V2Tiles(), float.NaN, 440f, 600f));
    }

    // FM's position masks (Spots): GK 1, DR 4, DL 8, DC 16, WBR 32, WBL 64, DM 128, MR 256, ML 512, MC 1024, AMR 2048,
    // AML 4096, AMC 8192, ST 16384 (right 32768, left 65536); left / right of the middle: Spots.LeftOf / RightOf
    private const int GK = 1, DR = 4, DL = 8, DC = 16, WBR = 32, WBL = 64, DM = 128, MR = 256, ML = 512, MC = 1024, AMR = 2048, AML = 4096, AMC = 8192, ST = 16384;
    private const int L = Spots.LeftOf, R = Spots.RightOf;

    public static IEnumerable<object[]> Formations() => new[]
    {
        new object[] { "4-4-2 Diamond", new[] { GK, DR, DC | R, DC | L, DL, DM, MC | R, MC | L, AMC, ST | R, ST | L } },
        new object[] { "4-2-3-1", new[] { GK, DR, DC | R, DC | L, DL, DM | R, DM | L, AMR, AMC, AML, ST } },
        new object[] { "4-3-3", new[] { GK, DR, DC | R, DC | L, DL, DM, MC | R, MC | L, AMR, AML, ST } },
        new object[] { "4-4-2", new[] { GK, DR, DC | R, DC | L, DL, MR, MC | R, MC | L, ML, ST | R, ST | L } },
        new object[] { "4-1-4-1", new[] { GK, DR, DC | R, DC | L, DL, DM, MR, MC | R, MC | L, ML, ST } },
        new object[] { "3-5-2", new[] { GK, DC | R, DC, DC | L, WBR, WBL, DM, MC | R, MC | L, ST | R, ST | L } },
        new object[] { "5-2-1-2", new[] { GK, DR, DC | R, DC, DC | L, DL, DM | R, DM | L, AMC, ST | R, ST | L } },
        new object[] { "3-4-3", new[] { GK, DC | R, DC, DC | L, MR, MC | R, MC | L, ML, AMR, AML, ST } },
        new object[] { "no flags", new[] { GK, DR, DC, DC, DL, MC, MC, MC, AMR, AML, ST } },
    };

    // the column's pitch at 21:9 (OppShape: 476.4 x 640.5 panel, three shapes a side: opp_check.py "lineup-fit")
    private const float PW = 476.4f - 2 * 14f - 2f, PH = 381.5f;

    [Fact]
    public void The_column_at_21_9_has_room_for_the_pitch()
    {
        // 8 cells high (640.5): three shapes a table and the pitch the tests below use; two with a doubts line
        var (ph, shown) = OppPlan.Col.Pitch(640.5f, false, 5, 3);
        Assert.Equal(3, shown);
        var doubt = OppPlan.Col.Pitch(640.5f, true, 5, 3);
        Assert.Equal(2, doubt.Shown);
        Assert.True(doubt.Pitch >= OppPlan.PitchNeed);
        Assert.Equal(PH, ph, 0.01f);
        Assert.True(ph >= OppPlan.PitchNeed, $"{ph:0.0} < {OppPlan.PitchNeed:0.0}");
        Assert.Equal((420f, 3), OppPlan.Col.Pitch(640.5f + 100f, false, 5, 2));   // never higher than MaxPitch
        // the lowest column it is put in (OppShape.MinH 600): fewer shapes a table keep the pitch's lines apart
        foreach (var d in new[] { false, true }) Assert.True(OppPlan.Col.Pitch(600f, d, 5, 4).Pitch >= OppPlan.PitchNeed);
    }

    [Theory]
    [MemberData(nameof(Formations))]
    public void LineUp_has_no_two_men_meeting(string name, int[] masks) => Clear(name, masks, PW, 70f);

    // beside the main page list: the column is 5 cells wide (394.4)
    [Theory]
    [MemberData(nameof(Formations))]
    public void LineUp_in_five_cells_has_no_two_men_meeting(string name, int[] masks) => Clear(name, masks, 394.4f - 2 * 14f - 2f, OppPlan.LineRoom);

    [Theory]
    [InlineData(364.4f)]
    [InlineData(340f)]   // the narrowest column it is put in
    public void A_shapes_name_fits_beside_its_figures(float w) =>
        Assert.Equal((13f, true), OppPlan.NameFit("4-2-3-1 DM AM Narrow", w - OppPlan.Col.MinCol - OppPlan.Col.ChanceCol - 4f, true));

    [Fact]
    public void A_name_stands_under_its_man_where_it_fits()
    {
        var masks = new[] { GK, DR, DC | R, DC | L, DL, DM, MC | R, MC | L, AMC, ST | R, ST | L };
        var men = OppPlan.LineUp(masks, 368f, PH, masks.Select(_ => "Castillo").ToList());
        foreach (var m in men) { Assert.Equal(m.X, m.LabelX, 0.01f); Assert.Equal(12f, m.Size); }
        // a long one at the edge moves in, no more than it must
        var names = masks.Select(_ => "Smit").ToList(); names[4] = "Oosterwolder";
        var wide = OppPlan.LineUp(masks, 368f, PH, names);
        Assert.True(wide[4].LabelX > wide[4].X && wide[4].LabelX - wide[4].Room / 2 >= 0);
        Assert.Equal(12f, wide[4].Size);
    }

    // Nathan 23 Dec 00:32: "names should never appear cut off"
    private static readonly string[] Long = { "Vandenbroucke", "van de Beld", "Oosterwolde", "Zimmermann", "Hooijdonk-Smits" };
    [Theory]
    [MemberData(nameof(Formations))]
    public void A_name_is_never_cut(string name, int[] masks)
    {
        foreach (float w in new[] { PW, 364.4f, 340f })
            for (int turn = 0; turn < 5; turn++)
            {
                var all = masks.Select((_, i) => Long[(i + turn) % 5]).ToList();
                // everyone long: whole, a line of five down to 8
                Whole(name, OppPlan.LineUp(masks, w, PH, all), all, 7.5f, w);
                // one long name among usual ones: hardly smaller (the narrowest column, five abreast: 7.5)
                for (int one = 0; one < 11; one++)
                {
                    var few = masks.Select((_, i) => i == one ? Long[turn] : new[] { "Koster", "Thiago", "Strika", "Onuoha", "Castillo" }[i % 5]).ToList();
                    Whole(name, OppPlan.LineUp(masks, w, PH, few), few, w < 360f ? 7.5f : 10f, w);
                }
            }
    }

    private static void Whole(string name, List<OppPlan.Man> men, List<string> names, float least, float w)
    {
        for (int i = 0; i < men.Count; i++)
        {
            Assert.True(Sheet.Wide(names[i], men[i].Size, true) <= men[i].Room + 0.01f, $"{name} at {w}: {names[i]} is wider than {men[i].Room:0} at {men[i].Size}");
            Assert.True(men[i].Size >= least, $"{name} at {w}: {names[i]} at {men[i].Size}");
        }
        Apart(name, men, w);
    }

    [Fact]
    public void Leads_says_what_he_leads_in_on_one_line()
    {
        var g = (OppPlan.Lead.Goals, 5d); var a = (OppPlan.Lead.Assists, 3d); var r = (OppPlan.Lead.Rating, 7.23);
        Assert.Equal("5 goals", OppPlan.Leads(new[] { g }, 90f).Text);
        Assert.Equal("1 goal", OppPlan.Leads(new[] { (OppPlan.Lead.Goals, 1d) }, 90f).Text);
        Assert.Equal("7.23 rating", OppPlan.Leads(new[] { r }, 90f).Text);
        Assert.Equal("5 goals, 3 assists", OppPlan.Leads(new[] { g, a }, 130f).Text);
        Assert.Equal("5 gls, 3 ast", OppPlan.Leads(new[] { g, a }, 90f).Text);
        Assert.Equal("5 goals", OppPlan.Leads(new[] { g, a, r }, 90f).Text);
        Assert.Equal("", OppPlan.Leads(new (OppPlan.Lead, double)[0], 90f).Text);
    }

    [Fact]
    public void Is_finds_a_leader_by_FMs_link_then_by_name()
    {
        string L(string id, string n) => $"<a \u0001{id}\u0002>{n}";
        var men = new List<(string, string)> { (L("person,1", "Koster"), "Mauro Koster"), (L("person,2", "Koster"), "Mauro Koster"), ("", "Eze Onuoha") };
        Assert.Equal(1, OppPlan.Is(L("person,2", "M. Koster"), "M. Koster", men));
        Assert.Equal(-1, OppPlan.Is(L("person,9", "Mauro Koster"), "Mauro Koster", men));   // another man of that name
        Assert.Equal(-1, OppPlan.Is("", "Mauro Koster", men));                              // no telling which
        Assert.Equal(2, OppPlan.Is(L("person,3", "Eze Onuoha"), "Eze Onuoha", men));
        Assert.Equal(-1, OppPlan.Is("", "", men));
    }

    private static void Clear(string name, int[] masks, float PW, float least)
    {
        var men = OppPlan.LineUp(masks, PW, PH);
        Assert.True(OppPlan.Step(PH) >= OppPlan.Block, $"{name}: lines {OppPlan.Step(PH):0.0} apart");
        foreach (var m in men) Assert.True(m.Room >= least, $"{name}: {m.Room:0} for a man's words");
        Apart(name, men, PW);
    }

    // no man's picture, hover icon or words on another's
    private static void Apart(string name, List<OppPlan.Man> men, float PW)
    {
        var boxes = new List<(int Man, float X0, float Y0, float X1, float Y1)>();
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i];
            boxes.Add((i, m.X - OppPlan.DiscUp, m.Y - OppPlan.DiscUp, m.X + OppPlan.DiscUp, m.Y + OppPlan.DiscUp));
            boxes.Add((i, m.X + OppPlan.Disc / 2 + 4f, m.Y - 11f, m.X + OppPlan.Disc / 2 + 22f, m.Y + 11f));   // FM's hover icon
            boxes.Add((i, m.LabelX - m.Room / 2, m.Y + OppPlan.DiscUp, m.LabelX + m.Room / 2, m.Y + OppPlan.DiscDown));
        }
        foreach (var b in boxes)
        {
            Assert.True(b.X0 >= 0 && b.X1 <= PW && b.Y0 >= 0 && b.Y1 <= PH, $"{name}: man {b.Man} out of the pitch ({b.X0:0},{b.Y0:0} {b.X1:0},{b.Y1:0})");
            foreach (var c in boxes)
                if (c.Man != b.Man)
                    Assert.False(b.X0 < c.X1 && c.X0 < b.X1 && b.Y0 < c.Y1 && c.Y0 < b.Y1, $"{name}: men {b.Man} and {c.Man} meet");
        }
    }

    [Fact]
    public void LineUp_attacks_upwards_and_keeps_sides()
    {
        var men = OppPlan.LineUp(new[] { GK, DR, DC | R, DC | L, DL, DM, MC | R, MC | L, AMC, ST | R, ST | L }, PW, PH);
        Assert.True(men[0].Y > men[2].Y && men[2].Y > men[5].Y && men[5].Y > men[6].Y && men[6].Y > men[8].Y && men[8].Y > men[9].Y);
        Assert.True(men[1].X > men[2].X && men[2].X > men[3].X && men[3].X > men[4].X);   // right back on the right
        Assert.True(men[6].X > men[7].X && men[9].X > men[10].X);
        Assert.Equal(PW / 2, men[0].X, 0.01f);
        Assert.Equal(PW / 2, men[5].X, 0.01f);
    }

    [Fact]
    public void Doubts_say_who_and_why_on_one_line()
    {
        Assert.Equal(("", 12f), OppPlan.Doubts(new List<(string, string)>(), 430f));
        Assert.Equal(("Doubtful: van de Beld (partially torn groin)", 12f), OppPlan.Doubts(new() { ("van de Beld", "partially torn groin") }, 430f));
        Assert.Equal("Doubtful: Smit", OppPlan.Doubts(new() { ("Smit", "") }, 430f).Text);
        var many = new List<(string, string)> { ("van de Beld", "partially torn groin"), ("Svanbäck", "twisted ankle"), ("Koster", "bruised ribs") };
        var (t, z) = OppPlan.Doubts(many, 430f);
        Assert.Equal("Doubtful: van de Beld, Svanbäck, Koster", t);
        Assert.True(t.Length * 0.6f * z <= 430f);
        Assert.Equal("Doubtful: 3 of the eleven (marked)", OppPlan.Doubts(many, 120f).Text);
    }

    // ---- what each of the eleven leads in (Nathan 23 Dec 00:29) ----------------------------------------------------------

    // three measures: 0 tackles, 1 headers won, 2 header % (its volume is 1); 3 saves %, weighed by keepers only
    private static readonly int[] Vol = { -1, -1, 1, -1 };
    private static OppPlan.Rated Fig(float tck, float hdr, float pct, float sv = float.NaN, int[] w = null, int mins = 900) =>
        new() { V = new[] { tck, hdr, pct, sv }, W = w ?? new[] { 1, 3, 2, 0 }, Keeper = w == GkW, Mins = mins };
    private static readonly int[] GkW = { 0, 0, 0, 3 };

    [Fact]
    public void Tops_are_what_he_does_most_of_in_the_team_his_positions_first()
    {
        var squad = new List<OppPlan.Rated> { Fig(3, 5, 60), Fig(2, 4, 50), Fig(1, 3, 70), Fig(1.5f, 2, 40) };
        Assert.Equal(new[] { 1, 0 }, OppPlan.Tops(0, squad, Vol));   // headers weigh more for him than tackles
        Assert.Empty(OppPlan.Tops(1, squad, Vol));
        Assert.Equal(new[] { 2 }, OppPlan.Tops(2, squad, Vol));
    }

    [Fact]
    public void Tops_need_others_a_clear_first_and_enough_minutes()
    {
        Assert.Empty(OppPlan.Tops(0, new List<OppPlan.Rated> { Fig(3, 5, 60), Fig(2, 4, 50) }, Vol));                         // two men: no lead worth the name
        Assert.Empty(OppPlan.Tops(0, new List<OppPlan.Rated> { Fig(3, 5, 60), Fig(3, 5, 60), Fig(1, 1, 1), Fig(1, 1, 1) }, Vol));  // level
        Assert.Empty(OppPlan.Tops(0, new List<OppPlan.Rated> { Fig(9, 9, 99, mins: 200), Fig(3, 5, 60), Fig(2, 1, 1), Fig(1, 1, 1) }, Vol));
        // and a man under the minutes takes nobody's lead
        Assert.Contains(0, OppPlan.Tops(1, new List<OppPlan.Rated> { Fig(9, 9, 99, mins: 200), Fig(3, 5, 60), Fig(2, 1, 1), Fig(1, 1, 1), Fig(1, 2, 2) }, Vol));
        // figures FM never gave, or 0 for everybody
        Assert.Empty(OppPlan.Tops(0, new List<OppPlan.Rated> { Fig(0, float.NaN, float.NegativeInfinity), Fig(0, 0, 0), Fig(0, 0, 0), Fig(0, 0, 0) }, Vol));
    }

    [Fact]
    public void Tops_leave_out_keepers_measures_and_rates_of_next_to_nothing()
    {
        var squad = new List<OppPlan.Rated> { Fig(0, 0.1f, 100, 80, GkW), Fig(1, 2, 50, 10), Fig(2, 3, 60, 10), Fig(3, 4, 55, 10), Fig(1, 2, 40, 10) };
        Assert.Empty(OppPlan.Tops(0, squad, Vol));              // 100% of a header in ten matches; saves % among outfielders
        Assert.Equal(new[] { 2 }, OppPlan.Tops(2, squad, Vol));
    }

    [Fact]
    public void Best_is_his_highest_percentile_among_his_positions_measures()
    {
        Assert.Equal((1, 91), OppPlan.Best(new[] { 1, 3, 2, 0 }, new int?[] { 91, 91, 40, 99 }));   // level: the one that weighs more
        Assert.Equal((-1, 0), OppPlan.Best(new[] { 1, 3, 2, 0 }, new int?[] { null, null, null, 99 }));
    }

    [Theory]
    [InlineData(1, "1st")] [InlineData(2, "2nd")] [InlineData(3, "3rd")] [InlineData(11, "11th")] [InlineData(12, "12th")]
    [InlineData(13, "13th")] [InlineData(22, "22nd")] [InlineData(91, "91st")] [InlineData(100, "100th")]
    public void Nth(int n, string said) => Assert.Equal(said, OppPlan.Nth(n));

    [Fact]
    public void Line_tells_a_lead_from_his_own_best()
    {
        Assert.Equal(("Most tackles", 11f), OppPlan.LeadLine("Tck", "Tackles", 108f));
        Assert.Equal(("Tackles 91st", 11f), OppPlan.BestLine("Tck", "Tackles", 91, 108f));
        Assert.Equal(("Most tackles", 10f), OppPlan.LeadLine("Tck", "Tackles", 71f));
        Assert.Equal("Best pass %", OppPlan.LeadLine("Pas%", "Pass %", 108f).Text);
        Assert.Equal("Most widgets", OppPlan.LeadLine("New", "Widgets", 108f).Text);   // a measure added to League later
    }

    // every measure of League's, lead or best, has words that fit the narrowest man of a common formation (LineRoom)
    [Fact]
    public void Line_fits_the_narrowest_room_for_every_measure()
    {
        string src = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "plugin", "Outlier", "League.cs"));
        src = src.Substring(src.IndexOf("Measure[] Measures"));
        src = src.Substring(0, src.IndexOf("};"));
        var keys = System.Text.RegularExpressions.Regex.Matches(src, "M\\(\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(18, keys.Count);
        foreach (var k in keys)
        {
            Assert.True(OppPlan.Words.ContainsKey(k), k + " has no words");
            foreach (var room in new[] { OppPlan.LineRoom, 80f, 108f })
                foreach (var (t, z) in new[] { OppPlan.LeadLine(k, "", room), OppPlan.BestLine(k, "", 100, room) })
                    Assert.True(Sheet.Wide(t, z) <= room, $"{t} at {z} in {room}");
        }
    }

    private static string Root()
    {
        var d = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "plugin", "Outlier", "League.cs"))) d = d.Parent;
        return d.FullName;
    }
}
