using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Outlier.Tests;

// The six Training pages (TrainingRule, TrainingPlan, TrainingPeople, TrainingGroups): which of FM's days make a week, what is sent for a change and to take it back, what is
// pointed at, and that everything on the pages has room and does something
public class TrainingTests
{
    private static TrainSlot S(int i, int type, string name = null, bool edit = true) => new() { Index = i, Type = type, Name = name ?? "s" + type, Edit = edit, EditIn = true };
    private static TrainDay D(DateTime t, params int[] types) => new() { Date = (t.Year, t.Month, t.Day), In = true, Slots = types.Select((q, i) => S(i, q)).ToArray() };
    private static readonly DateTime Monday = new(2026, 8, 24);
    private static List<TrainWeek> Weeks(int n = 2) => TrainingRule.Pair(Enumerable.Range(0, n).Select(_ => new TrainWeek()).ToList(), Enumerable.Range(0, 7 * n).Select(i => D(Monday.AddDays(i), i % 7, 300, 200)).ToList());
    private static void Match(List<TrainWeek> w, string at) { var s = TrainingRule.Slot(w, at, out _, out _); s.Type = 500; s.Edit = false; s.Opp = new Named("Lugano"); }

    // ---- the calendar

    [Fact]
    public void Seven_days_make_a_week_and_days_that_dont_fill_the_weeks_make_none()
    {
        var w = Weeks(); Assert.Equal("20260824", w[0].Key); Assert.Equal("20260831", w[1].Key); Assert.Equal("20260830", w[0].Days[6].Key);
        Assert.Empty(TrainingRule.Pair(new() { new TrainWeek() }, w[0].Days.Take(6).ToList()));
    }

    [Fact]
    public void A_week_of_two_months_stands_once()
    {
        var a = Weeks(3); var b = Weeks(4).Skip(2).ToList(); var all = TrainingRule.Join(a, b);
        Assert.Equal(new[] { "20260824", "20260831", "20260907", "20260914" }, all.Select(w => w.Key)); Assert.Same(a[2], all[2]);
    }

    [Fact]
    public void The_page_starts_with_the_week_today_is_in_and_a_month_looked_at_with_its_first()
    {
        var all = Weeks(9); all[2].Days[3].Today = true;
        Assert.Equal(all.Skip(2).Take(5), TrainingRule.Shown(all, true)); Assert.Equal(all.Take(6), TrainingRule.Shown(all, false));
    }

    [Fact]
    public void A_match_without_a_number_goes_in_the_middle_and_empty_places_stay_places()
    {
        var o = TrainingRule.Places(new() { new TrainSlot { Type = 500, Opp = new Named("x") }, S(2, 300) });
        Assert.Equal(new[] { -1, 500, 300 }, o.Select(s => s.Type)); Assert.Equal(new[] { 0, 1, 2 }, o.Select(s => s.Index));
        o = TrainingRule.Places(new() { S(1, 5), S(1, 6), S(0, 7) }); Assert.Equal(new[] { 7, 5, 6 }, o.Select(s => s.Type));      // two with one number: neither is lost
    }

    // ---- a change

    [Fact]
    public void A_change_and_taking_it_back_leave_the_week_as_it_was()
    {
        var w = Weeks(); var was = TrainingRule.Shot(w[0]); var c = TrainingRule.Put(w, "20260825:1", 5, "Line of Engagement");
        Assert.Equal(new TrainingRule.Change("20260825", 1, 300, 5, "s300", "Line of Engagement"), Assert.Single(c));
        Assert.False(TrainingRule.Done(w, c)); TrainingRule.Guess(w, c); Assert.True(TrainingRule.Done(w, c));
        var back = TrainingRule.Back(c); Assert.Equal(TrainingRule.Since(was, w[0]).Select(x => (x.Day, x.Slot, x.Was, x.To)), c.Select(x => (x.Day, x.Slot, x.Was, x.To)));
        TrainingRule.Guess(w, back); Assert.Equal(was, TrainingRule.Shot(w[0]));
    }

    [Fact]
    public void What_is_fms_own_is_never_changed()
    {
        var w = Weeks(); Match(w, "20260826:1"); w[0].Days[0].Past = true; TrainingRule.Slot(w, "20260827:0", out _, out _).Edit = false;
        Assert.Empty(TrainingRule.Put(w, "20260826:1", 5, "x"));      // a match
        Assert.Empty(TrainingRule.Put(w, "20260824:0", 5, "x"));      // gone by
        Assert.Empty(TrainingRule.Put(w, "20260827:0", 5, "x"));      // FM says no
        Assert.Empty(TrainingRule.Put(w, "20260828:1", 300, "x"));    // the same session
        Assert.Empty(TrainingRule.Put(w, "20261224:1", 5, "x")); Assert.Empty(TrainingRule.Put(w, "20260828:3", 5, "x")); Assert.Empty(TrainingRule.Put(w, "", 5, "x"));
    }

    [Fact]
    public void A_day_is_copied_place_by_place_round_the_match_and_the_travel()
    {
        var w = Weeks(); Match(w, "20260826:1"); TrainingRule.Slot(w, "20260829:2", out _, out _).Type = 402;
        Assert.Equal(new[] { ("20260826", 0, 5) }, TrainingRule.Copy(w, "20260829", "20260826").Select(c => (c.Day, c.Slot, c.To)));      // its rest falls on the match, its travel isn't given
        Assert.Equal(new[] { ("20260825", 0, 2) }, TrainingRule.Copy(w, "20260826", "20260825").Select(c => (c.Day, c.Slot, c.To)));     // the match is no session
        Assert.Equal(5, Assert.Single(TrainingRule.Copy(w, "20260829:0", "20260901:1")).To); Assert.Empty(TrainingRule.Copy(w, "20260826:1", "20260901:1"));
        Assert.Empty(TrainingRule.Copy(w, "20260829:2", "20260901:1")); Assert.Empty(TrainingRule.Copy(w, "20260829", "20260829")); Assert.Empty(TrainingRule.Copy(w, "20260829", "20270101"));
    }

    // ---- what is said

    [Fact]
    public void An_area_goes_with_its_session_by_name_and_only_weak_ones_are_to_work_on()
    {
        var a = TrainingRule.Areas(); TrainingRule.Match(a, new[] { new TrainSession { Type = 0, Name = "Build Up" }, new TrainSession { Type = 1, Name = "Passing Style" }, new TrainSession { Type = 4, Name = "Pressfalle" } });
        Assert.Equal(1, a.Find(x => x.Key == "PassingStyle").Type); Assert.Equal(0, a.Find(x => x.Key == "BuildUpStrategy").Type); Assert.Equal(-1, a.Find(x => x.Key == "PressingTrap").Type);
        a.Find(x => x.Type == 1).Now.Hi = 3; a.Find(x => x.Type == 0).Now.Hi = 8; Assert.Equal(new[] { 1 }, TrainingRule.Weak(a));
        foreach (var x in a) { x.Type = a.IndexOf(x); x.Now.Hi = 9; } Assert.Empty(TrainingRule.Weak(a));
    }

    [Theory]
    [InlineData(5, 5, "5/10")] [InlineData(4, 6, "4 to 6/10")] [InlineData(double.NaN, 7, "7/10")] [InlineData(double.NaN, double.NaN, "-")] [InlineData(5.1, 5.3, "5/10")]
    public void A_score_is_a_figure_or_a_range(double lo, double hi, string says) => Assert.Equal(says, TrainingRule.Of10(new TrainScore { Lo = lo, Hi = hi }));

    [Theory]
    [InlineData("Pace", true, "", "Improving")] [InlineData("", true, "Pace", "Declining")] [InlineData("Pace", true, "Agility", "Mixed")] [InlineData("Handling", true, "", "No change yet")]
    [InlineData("", false, "", "No change yet")]
    public void Focus_is_judged_by_what_it_trains_and_nothing_else(string up, bool _, string down, string says)
    {
        var m = new TrainMan { ReportIn = true, Report = true, Trained = { "Pace", "Agility" } }; if (up != "") m.Changes.Add(new TrainChange { Name = up, Up = true }); if (down != "") m.Changes.Add(new TrainChange { Name = down });
        Assert.Equal(says, TrainingRule.Working(m)); m.ReportIn = false; Assert.Equal("", TrainingRule.Working(m)); m.ReportIn = true; m.Trained.Clear(); Assert.Equal("", TrainingRule.Working(m));
    }

    [Theory]
    [InlineData("GK", "GK")] [InlineData("D (RC), DM", "D")] [InlineData("D/WB (R)", "D")] [InlineData("WB (L)", "D")] [InlineData("DM", "M")] [InlineData("AM (RLC), ST (C)", "M ST")] [InlineData("ST (C)", "ST")] [InlineData("M (C)", "M")]
    public void Everyone_is_in_a_line(string pos, string lines)
    {
        var got = TrainingRule.Lines.Where(l => l.Key != "" && TrainingRule.In(new TrainMan { Position = pos }, l.Key)).Select(l => l.Key).ToArray();
        Assert.NotEmpty(got); Assert.All(got, g => Assert.Contains(g, lines.Split(' ')));
    }

    // ---- the pages

    [Theory] [InlineData(2030, 867, 5)] [InlineData(1980, 800, 5)] [InlineData(2030, 867, 6)] [InlineData(2258, 860, 5)]
    public void What_is_pointed_at_is_what_is_drawn_there(float w, float h, int rows)
    {
        var g = new TrainingPlan.Geo(w, h, rows); Assert.True(g.SlotH >= 18, $"slot {g.SlotH}");
        for (int i = 0; i < rows; i++) for (int d = 0; d < 7; d++)
        {
            for (int s = 0; s < 3; s++) { var r = g.Slot(i, d, s); Assert.Equal((i, d, s), g.At(r.X + 1, r.Y + 1)); Assert.Equal((i, d, s), g.At(r.X + r.W - 1, r.Y + r.H - 1)); }
            var q = g.Day(i, d); Assert.Equal((i, d, -1), g.At(q.X + 8, q.Y + 8)); Assert.True(q.X + q.W <= g.X + g.W && q.Y + q.H <= g.Y + g.H);
        }
        Assert.Null(g.At(g.X + 5, g.RowY(0) + 5)); Assert.Null(g.At(g.DayX(7) + 1, g.RowY(0) + 5)); Assert.Null(g.At(g.DayX(0) + 5, g.RowY(rows) + 1));
    }

    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2030f, 867f }, new object[] { TrainingPlan.MinW, TrainingPlan.MinH }, new object[] { 2258f, 860f }, new object[] { 2030f, 900f } };

    [Theory, MemberData(nameof(Sizes))]
    public void Every_box_is_inside_its_parent_and_no_line_is_cut(float w, float h)
    {
        var bad = new List<string>(); foreach (var (name, page) in Trainings.Pages(w, h)) Look(name, page, w, h); Assert.True(bad.Count == 0, string.Join("\n", bad.Distinct().Take(40)));
        void Look(string at, Bx b, float iw, float ih)
        {
            foreach (var k in In(b))
            {
                string here = $"{at}/{k.Key ?? k.Text ?? k.Style ?? k.Art ?? k.Do ?? "box"}";
                if (k.W < 0 || k.H < 0) bad.Add($"{here} is {k.W} x {k.H}");
                if (!b.Clip && !(k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && (b.Scrolls || k.Y + k.H <= ih + 1.5f))) bad.Add($"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                if (k.Text != null && !k.Wrap && !k.Narrow && k.Act == null && Sheet.Wide(k.Text, k.Size, k.Bold) > k.W + 1) bad.Add($"{here}: \"{k.Text}\" is {Sheet.Wide(k.Text, k.Size, k.Bold):0} wide in {k.W:0}");
                Look(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    // a list's rows are made as they come in view: here all of them
    private static IEnumerable<Bx> In(Bx b) => (b.Kids ?? new()).Concat(b.Row == null ? Array.Empty<Bx>() : Enumerable.Range(0, b.Rows).Select(b.Row).Where(r => r != null));
    private static IEnumerable<Bx> All(Bx b) { yield return b; foreach (var k in In(b)) foreach (var q in All(k)) yield return q; }
    private static string Source(string file) { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "plugin", "Outlier"))) d = d.Parent; return File.ReadAllText(Path.Combine(d.FullName, "plugin", "Outlier", file)); }

    [Fact]
    public void Everything_that_can_be_pressed_does_something()
    {
        var known = Regex.Matches(Source("TrainingPages.cs"), "case \"(\\w+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        var used = Trainings.Pages().SelectMany(p => All(p.Item2)).Where(b => b.Do != null).Select(b => b.Do.Split(':')[0]).ToHashSet();
        Assert.Empty(used.Except(known)); foreach (string s in new[] { "slot", "set", "plan", "use", "undo", "copy", "paste", "month", "man", "focus", "report", "level", "to", "coach", "assign" }) Assert.Contains(s, used);
    }

    [Fact]
    public void A_session_is_one_press_beside_its_slot()
    {
        var f = Trainings.Facts(); var page = TrainingPlan.Build(f, new TrainLook { Menu = "slot:20260826:0", Week = "20260824" }, 2030, 867); var all = All(page).Where(b => b.Do?.StartsWith("set:") == true).ToList();
        Assert.Equal(f.Kinds.SelectMany(k => k.All).Count(s => TrainingRule.Offered(s.Type)), all.Count + (all.Any(b => b.Do == "set:" + TrainingRule.Slot(f.Weeks, "20260826:0", out _, out _).Type) ? 0 : 1));
    }

    // 14:52: "Individual training needs to keep an easy way of praising/criticising the player's training"; 14:55 "Tactical effectiveness should be more present I feel"
    [Fact]
    public void Praise_and_criticise_stand_in_every_row_and_the_tactic_over_the_calendar()
    {
        var f = Trainings.Facts(); foreach (var m in f.Men) m.Src = new object(); var acts = All(TrainingPeople.Individual(f, new TrainLook(), 2030, 867)).Where(b => b.Act != null).Select(b => b.Act).ToList();
        foreach (var id in new[] { TrainingPlan.Act.Praise, TrainingPlan.Act.Warn }) foreach (var m in f.Men) Assert.Contains(acts, a => a.Id == id && ReferenceEquals(a.On, m.Src));
        foreach (string menu in new[] { "", "slot:20260826:0" })
        {
            var words = All(TrainingPlan.Build(f, new TrainLook { Menu = menu }, 2030, 867)).Where(b => b.Text != null).Select(b => b.Text).ToList();
            foreach (var a in f.Tactic.Areas) Assert.Contains(a.Name, words);
        }
    }

    [Fact]
    public void With_nothing_read_the_pages_stand_and_say_none_of_it_as_none()
    {
        var f = new TrainFacts(); var l = new TrainLook();
        foreach (var p in new[] { TrainingPlan.Build(f, l, 2030, 867), TrainingPeople.Individual(f, l, 2030, 867), TrainingPeople.Development(f, l, 2030, 867), TrainingGroups.Mentoring(f, l, 2030, 867), TrainingGroups.Intensity(f, l, 2030, 867), TrainingGroups.Coaches(f, l, 2030, 867) })
            Assert.Contains(All(p), b => b.Text?.StartsWith("Reading") == true);
    }

    // The owner, 28 Dec 2026 22:02, on 0.49.0: "There's also nowhere to select trait training."; FM's own page had it, the weaker foot and the rest behind "Actions"
    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void A_trait_the_weaker_foot_and_FMs_actions_can_be_chosen_for_the_player_looked_at(float w, float h)
    {
        var f = Trainings.Facts(); foreach (var x in f.Men) x.Src = new object(); var m = f.Men[8]; m.Traits = new() { "Plays One-Twos", "Shoots With Power" };
        List<Bx> Of(string tab = "") => All(TrainingPeople.Individual(f, new TrainLook { Man = m.Id, Tab = tab }, w, h)).ToList();
        foreach (var (trait, says, learns) in new[] { ("", "None", "Trait Training"), ("Tries Killer Balls Often", "Tries Killer Balls Often", "Trait Training: Learning"), ("Plays One-Twos", "Plays One-Twos", "Trait Training: Unlearning") })
        {
            m.Trait = trait; var all = Of(); var acts = all.Where(b => b.Act != null && ReferenceEquals(b.Act.On, m.Src)).Select(b => b.Act).ToList(); Assert.Contains(all, b => b.Text == learns); Assert.Contains(all, b => b.Text == says);
            Assert.DoesNotContain(acts, a => a.Id == TrainingPlan.Act.Trait); Assert.Contains(all, b => b.Do == "tab:traits"); Assert.Single(acts, a => a.Id == TrainingPlan.Act.Foot); Assert.Single(acts, a => a.Id == 0 && a.Own == "" && a.Groups.Length == 32);
            Assert.All(acts.Where(a => a.Told != ""), a => Assert.StartsWith(m.Id + " ", a.Key));      // how a press is known to be about this player (TrainingRead.Picked)
            var listed = Of("traits"); foreach (string s in m.Traits.Append(trait == "" ? "Plays One-Twos" : trait)) Assert.Contains(listed, b => b.Text == s);
        }
    }

    // 22:02: "Clicking development > training on a player needs to take you to that player's individual training row, smoothly."
    [Fact]
    public void The_chosen_players_row_is_in_view_for_everyone_in_the_list()
    {
        var f = Trainings.Facts();
        foreach (var (w, h) in new[] { (2030f, 867f), (1980f, 800f) }) foreach (string sort in new[] { "", "rating", "name" })
        {
            var men = TrainingPeople.Men(f, new TrainLook { Sort = sort });
            for (int i = 0; i < men.Count; i++)
            {
                var b = All(TrainingPeople.Individual(f, new TrainLook { Man = men[i].Id, Sort = sort, Turn = 3 }, w, h)).Single(x => x.Rows > 0); Assert.Equal(3, b.Turn);
                Assert.InRange(b.To, 0, Math.Max(0, b.Rows * b.RowH - b.H)); Assert.True(i * b.RowH >= b.To - 0.01f && (i + 1) * b.RowH <= b.To + b.H + 0.01f, $"row {i} at {b.To}");
            }
        }
        Assert.Equal(0, TrainingRule.Into(3, 5, 56, 700)); Assert.Equal(0, TrainingRule.Into(-1, 50, 56, 700)); Assert.Equal(50 * 56 - 700, TrainingRule.Into(49, 50, 56, 700));
    }

    // The owner, 29 Dec 2026 01:30, on 0.51: "You also can't easily import downloaded/installed schedules.", and the names in that menu were cut
    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void Schedules_can_be_imported_from_the_weeks_menu_and_every_name_is_whole(float w, float h)
    {
        var f = Trainings.Facts();
        foreach (var week in f.Weeks) foreach (var g in f.Plans) foreach (int files in new[] { -1, 0, 44 })
        {
            var all = All(TrainingPlan.Build(f, new TrainLook { Menu = "plan:" + week.Key, Kinds = g.Name, Files = files }, w, h)).ToList();
            foreach (var p in g.All) Assert.Contains(all, b => b.Text == p.Name);
            Assert.Single(all, b => b.Do == "import"); Assert.Single(all, b => b.Do == "own"); Assert.Equal(files == 0 ? 1 : 0, all.Count(b => b.Do == "folder")); Assert.DoesNotContain(all, b => b.Text?.Contains('\u2026') == true);
        }
    }

    // The owner, 1 Jan 2027: "The highlighted attributes should be the attributes relevant to the player's selected training role, adjustable between IP/OOP." And of praise: "Still two pop ups"
    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void The_lit_attributes_are_those_of_the_role_chosen_with_or_without_the_ball(float w, float h)
    {
        var f = Trainings.Facts();
        foreach (var m in f.Men.Take(6)) foreach (bool oop in new[] { false, true })
        {
            var all = All(TrainingPeople.Individual(f, new TrainLook { Man = m.Id, Oop = oop }, w, h)).ToList(); string role = oop ? m.Oop : m.Role;
            Assert.Contains(all, b => b.TipTitle == "Key" && b.Tip[0].Item2 == "Key for " + role); var choice = Assert.Single(all, b => b.Do == (oop ? "lit:ip" : "lit:oop")); Assert.DoesNotContain(all, b => b.Do == (oop ? "lit:oop" : "lit:ip"));
            Assert.Equal("Lights the attributes for " + (oop ? m.Role : m.Oop), choice.Tip[0].Item2); var legend = all.First(b => b.TipTitle == "Key"); Assert.True(all.Where(b => b.TipTitle is "In Possession" or "Out of Possession").All(b => b.X + b.W < legend.X), m.P.Name);
            foreach (var a in m.Attrs.SelectMany(g => g.All)) { var row = all.Last(b => b.Kids?.Any(k => k.Text == a.Name) == true && b.Kids.Count > 1); Assert.Equal(a.Key(oop) || a.Prefers(oop), row.Kids[0].Text == null && row.Kids[0].W is 2 or 3 && row.Kids[0].X == 0); }
            Assert.DoesNotContain(all, b => b.TipTitle is "Praise training" or "Criticise training");
        }
    }

    // The owner, 1 Jan 2027, of 0.55: "Nothing actually imports." FM puts a loaded schedule straight among one's own and says nothing: the menu comes back with it at the top
    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void An_imported_schedule_is_found_and_comes_first_in_the_menu(float w, float h)
    {
        List<TrainPlans> Of(params (string, string[])[] gs) => gs.Select(g => new TrainPlans { Name = g.Item1, In = true, All = g.Item2.Select(n => new TrainPlan { Name = n }).ToList() }).ToList();
        var was = Of(("General", new[] { "A", "B" }), ("Custom", new[] { "One" }));
        Assert.Equal(new[] { ("Custom", "Two") }, TrainingRule.Came(was, Of(("General", new[] { "A", "B" }), ("Custom", new[] { "One", "Two" })))); Assert.Empty(TrainingRule.Came(was, was)); Assert.Empty(TrainingRule.Came(null, was));
        Assert.Equal(new[] { ("Custom", "One") }, TrainingRule.Came(was, Of(("General", new[] { "A", "B" }), ("Custom", new[] { "One", "One" })))); Assert.Equal(new[] { ("New", "X") }, TrainingRule.Came(was, was.Concat(Of(("New", new[] { "X" }))).ToList()));
        var f = Trainings.Facts(); var g0 = f.Plans.OrderByDescending(g => g.All.Count).First(); int last = g0.All.Count - 1; var name = g0.All[last].Name; var came = new List<(string, string)> { (g0.Name, name) };
        var all = All(TrainingPlan.Build(f, new TrainLook { Menu = "plan:" + f.Weeks[1].Key, Kinds = g0.Name, Files = 5, Came = came, Word = TrainingRule.CameWords(came) }, w, h)).ToList();
        var rows = all.Where(b => b.Do?.StartsWith("use:") == true || b.Do == "menu:stay" && b.H == 26).ToList(); Assert.EndsWith(":" + last, rows[0].Do); Assert.Equal(0, rows[0].Y); Assert.Equal(g0.All.Count, rows.Select(r => r.Y).Distinct().Count());
        Assert.Single(all, b => b.Text == "New"); Assert.Contains(all, b => b.Text == "Added. Click it to use it this week"); Assert.DoesNotContain(all, b => b.Text?.Contains('\u2026') == true);
    }

    [Fact]
    public void A_schedule_is_named_without_its_group_where_the_group_stands_beside_it()
    {
        Assert.Equal("In Possession", TrainingRule.Short("Tactical Focus - In Possession", "Tactical Focus")); Assert.Equal("Late", TrainingRule.Short("Late", "Pre-Season")); Assert.Equal("Pre-Seasonal", TrainingRule.Short("Pre-Seasonal", "Pre-Season"));
        Assert.Equal("Pre-Season Late", TrainingRule.Short("Pre-Season Late", "Pre-Season")); Assert.Equal("Tactical Focus", TrainingRule.Short("Tactical Focus", "Tactical Focus")); Assert.Equal("Own", TrainingRule.Short("Own", "")); Assert.Equal("", TrainingRule.Short(null, null));
        Assert.Equal(("aa bb", "cc"), TrainingRule.Two("aa bb cc", s => s.Length <= 5)); Assert.Equal(("abcdefgh", ""), TrainingRule.Two("abcdefgh", s => s.Length <= 5)); Assert.Equal(("", ""), TrainingRule.Two("", _ => true));
    }

    [Fact]
    public void Schedule_files_are_counted_straight_in_the_folder_and_a_missing_one_has_none()
    {
        string at = Path.Combine(Path.GetTempPath(), "olr-schedules-" + Guid.NewGuid().ToString("N")); Assert.Equal(0, TrainingFiles.Count(at));
        try { Directory.CreateDirectory(Path.Combine(at, "in")); File.WriteAllText(Path.Combine(at, "a.fmf"), ""); File.WriteAllText(Path.Combine(at, "b.txt"), ""); File.WriteAllText(Path.Combine(at, "in", "c.fmf"), ""); Assert.Equal(1, TrainingFiles.Count(at)); } finally { Directory.Delete(at, true); }
    }

    // The owner, 29 Dec 2026 19:04: "Can we add nationality flags here too, next to the player's name"; and his picture had positions in three sizes
    [Theory]
    [InlineData(2061, 889)] [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void Every_row_has_a_flag_and_its_position_whole_in_one_size(float w, float h)
    {
        var f = Trainings.Facts(); f.Men[3].Position = "D (RLC), WB (RL), M (RLC)"; f.Men[4].Position = "D/WB/M/AM (RL)"; f.Men[5].Nation = new Named();
        foreach (var page in new[] { TrainingPeople.Individual(f, new TrainLook(), w, h), TrainingPeople.Development(f, new TrainLook(), w, h) })
        {
            var list = All(page).First(b => b.Rows == f.Men.Count); var at = new HashSet<float>();
            for (int i = 0; i < list.Rows; i++)
            {
                var all = All(list.Row(i)).ToList(); var m = TrainingPeople.Men(f, new TrainLook())[i]; var parts = m.Position.Split(", ");
                Assert.Equal(m.Nation.Is ? 1 : 0, all.Count(b => b.Badge == m.Nation)); at.Add(all.Single(b => b.Link == m.P).X);
                var said = all.Where(b => b.Text != null && m.Position.Contains(b.Text) && parts.Any(p => b.Text.Contains(p))).ToList(); Assert.InRange(said.Count, 1, 2); Assert.All(said, b => Assert.Equal(13, b.Size)); Assert.Equal(m.Position, string.Join(" ", said.Select(b => b.Text)));
            }
            Assert.Single(at);      // the names stay in one line, with or without a flag
        }
    }

    // At the first opening after a load only the next match was in the calendar: the other side comes after all the rest, and nobody waited for it
    [Fact]
    public void A_match_without_its_other_side_is_waited_for()
    {
        Assert.True(TrainingRule.Awaited(new TrainSlot { No = 1, Type = 500 })); Assert.True(TrainingRule.Awaited(new TrainSlot { No = 1 })); Assert.False(TrainingRule.Awaited(new TrainSlot { No = 1, Type = 500, Opp = new Named("Lugano") }));
        foreach (int t in new[] { 0, 107, 304, 401, 402 }) Assert.False(TrainingRule.Awaited(new TrainSlot { No = 1, Type = t })); Assert.False(TrainingRule.Awaited(new TrainSlot()));
    }

    // The runner on 0.49.0, 28 Dec 2026: after a session was set, or Undo, "the calendar goes EMPTY". The calendar's ground was made again (Undo is on it) and came last, over the days
    [Fact]
    public void A_tile_made_again_goes_back_to_its_place()
    {
        var order = TrainingPlan.Build(Trainings.Facts(), new TrainLook(), 2030, 867).Kids.Select(k => k.Key).ToList(); var up = order.ToList(); var any = new Random(3); Assert.Contains("calendar", order);
        foreach (string key in order.Concat(Enumerable.Range(0, 400).Select(_ => order[any.Next(order.Count)])))
        {
            up.Remove(key); up.Add(key);                                    // as Unity adds it: last
            if (Bx.Above(order, key, up.Contains) is { } above) { up.Remove(key); up.Insert(up.IndexOf(above), key); } Assert.Equal(order, up);
        }
        Assert.Null(Bx.Above(order, "not one of the page's", up.Contains)); Assert.Equal("c", Bx.Above(new() { "a", "b", "c" }, "a", k => k != "b"));      // one that isn't up yet is passed over
        Assert.Contains("PlaceBehind(_shown[above].El)", Source("ClubView.cs"));
    }

    // The owner, on 0.54.0: "Clicking the praise/criticise icon on the individual training screen should highlight the row"
    [Fact]
    public void Praising_or_criticising_in_a_row_chooses_the_row()
    {
        var f = Trainings.Facts(); foreach (var m in f.Men) m.Src = new object(); var page = TrainingPeople.Individual(f, new TrainLook { Man = f.Men[6].Id }, 2030, 867); Assert.Equal("man:" + f.Men[6].Id, page.Pick); var list = All(page).First(b => b.Rows == f.Men.Count);
        for (int i = 0; i < list.Rows; i++) { var r = list.Row(i); var acts = All(r).Where(b => b.Act?.Id is TrainingPlan.Act.Praise or TrainingPlan.Act.Warn).ToList(); Assert.Equal(2, acts.Count); Assert.All(acts, a => Assert.Equal(r.Pick, a.Act.Along)); }
        Assert.Contains("_do?.Invoke(_act.Along)", Source("FmButton.cs"));
    }

    // "Individual training screen attributes should use the same display as the player pop-up"
    [Theory]
    [InlineData(2061, 889)] [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void Attributes_stand_as_on_the_player_pop_up(float w, float h)
    {
        var f = Trainings.Facts(); foreach (int i in new[] { 1, 7 }) foreach (bool box in new[] { false, true })
        {
            try
            {
                Display.Numbers.Choose(box ? "box" : "number"); var m = f.Men[i]; var one = TrainingPeople.Individual(f, new TrainLook { Man = m.Id }, w, h).Kids.Single(k => k.Key == "one"); Bx Head(string s) => one.Kids.Single(k => k.Text == s);
                foreach (var g in m.Attrs) { float y = -1, x = Head(g.Name.ToUpperInvariant()).X; foreach (var a in g.All) { var r = one.Kids.Single(k => k.X == x && k.Y > Head(g.Name.ToUpperInvariant()).Y && k.Kids?.Exists(q => q.Text == a.Name) == true); Assert.True(r.Y > y && r.Y + r.H <= h - 24); y = r.Y; Assert.Equal(a.Key(false) || a.Prefers(false), r.Kids[0].X == 0 && r.Kids[0].Fill != null && r.Kids[0].W <= 3); Assert.Contains(All(r), q => q.Text == a.Value.ToString("0")); } }
                Assert.True(Head("MENTAL").X > Head(i == 1 ? "GOALKEEPING" : "TECHNICAL").X && Head("PHYSICAL").X > Head("MENTAL").X); if (i == 1) Assert.Equal(Head("PHYSICAL").X, Head("TECHNICAL").X); else Assert.Equal(Head("TECHNICAL").X, Head("SET PIECES").X);
            }
            finally { Display.Numbers.Choose("number"); }
        }
    }

    [Fact]
    public void A_long_role_is_whole_in_its_field_or_said_with_FMs_letters()
    {
        Assert.Equal("Splitting Outlet AM", TrainingRule.Shorter("Splitting Outlet Attacking Midfielder")); Assert.Equal("Centre-Back", TrainingRule.Shorter("Centre-Back")); Assert.Equal("Winger", TrainingRule.Shorter("Winger"));
        foreach (float w in new[] { 1980f, 2030f }) { var f = Trainings.Facts(); Assert.DoesNotContain(All(All(TrainingPeople.Individual(f, new TrainLook(), w, 800)).First(b => b.Rows == f.Men.Count)), b => b.Text?.EndsWith("\u2026") == true); }
    }

    // Picking a focus in a row did nothing: the press on the row asked for the player's details, and with those in FM's open drop-down was made again
    [Fact]
    public void A_players_details_dont_make_his_row_again()
    {
        var f = Trainings.Facts(); ulong Rows() => All(TrainingPeople.Individual(f, new TrainLook { Man = f.Men[1].Id }, 2030, 867)).Single(b => b.Rows > 0 && b.Sig?.StartsWith("individual") == true).Holds; ulong was = Rows(); var m = f.Men[1];
        m.Happiness = "Another word"; m.DetailIn = !m.DetailIn; m.ReportIn = !m.ReportIn; m.Report = !m.Report; m.Changes = new() { new TrainChange { Name = "Passing", Up = true } }; m.Injury = "High"; m.Condition = 12; Assert.Equal(was, Rows());
        m.Focus = "Another focus"; Assert.NotEqual(was, Rows());
    }

    private static TrainLook With(string column) { var l = new TrainLook(); l.Cols.Turn(TrainingPeople.OfIndividual, "oop"); l.Cols.Turn(TrainingPeople.OfIndividual, column); return l; }
    [Fact]
    public void FMs_words_for_an_intensity_are_whole_in_the_rows()
    {
        var words = All(TrainingPeople.Individual(Trainings.Facts(), With("intensity"), 2030, 867)).Select(b => b.Text).ToHashSet(); foreach (string s in new[] { "Normal Intensity", "Double Intensity", "Automatic" }) Assert.Contains(s, words);
    }

    // The names of a player's own choices never came in FM: his intensity stood there as words that couldn't be pressed
    [Fact]
    public void An_intensity_can_be_chosen_also_without_the_names_of_the_choices()
    {
        var f = Trainings.Facts(); foreach (var m in f.Men) { m.Src = new object(); m.Choices.Clear(); } var acts = All(TrainingGroups.Intensity(f, new TrainLook(), 2030, 867)).Where(b => b.Act != null).Select(b => b.Act).ToList();
        foreach (var m in f.Men) Assert.Contains(acts, a => a.Own == TrainingPeople.Drop.Intensity && ReferenceEquals(a.On, m.Src)); Assert.DoesNotContain(All(TrainingGroups.Intensity(Trainings.Facts(), new TrainLook(), 2030, 867)), b => b.Act?.Own == TrainingPeople.Drop.Intensity);
    }

    [Theory]
    [InlineData(0, "None")] [InlineData(47, "Low")] [InlineData(94, "Low")] [InlineData(121, "Normal")] [InlineData(175, "Increased")] [InlineData(299, "High")] [InlineData(350, "Very High")] [InlineData(-1, "")] [InlineData(double.NaN, "")]
    public void An_injury_risk_has_FMs_word_for_its_number(double n, string says) => Assert.Equal(says, TrainingRule.Risk(n));

    // FM's names in a tactic's effectiveness (tools/fm-names): only the whole's score is a score itself; the rest have one in them. Asked for as scores they were never answered
    [Fact]
    public void Every_score_of_a_tactic_is_asked_for_where_FM_has_it()
    {
        Assert.All(TrainingRule.Scores.Concat(TrainingRule.Areas().Select(a => TrainingRule.AreaNow(a.Key))), s => Assert.EndsWith("OverallEffectiveness", s)); Assert.Equal("TacticalUnderstanding.PassingStyle.OverallEffectiveness", TrainingRule.AreaNow("PassingStyle")); Assert.Equal(5, TrainingRule.Scores.Length);
    }

    // "FM has no line for this player yet", though FM's own page had it: the last weeks are plain numbers, the season is a list of lines with their points in them
    [Fact]
    public void A_players_line_is_read_from_plain_numbers_and_from_lines_of_points()
    {
        string s = Source("TrainingRead.cs"); int i = s.IndexOf("void Line(string path)", StringComparison.Ordinal); string line = s.Substring(i, s.IndexOf("}, true, at, 80);", i, StringComparison.Ordinal) - i);
        Assert.Contains("rows.Select(Points)", line); Assert.Contains("Height(x)", line); Assert.True(line.IndexOf("rows.Select(Points)", StringComparison.Ordinal) < line.IndexOf("rows.Count > 1", StringComparison.Ordinal), "one line in the list is no reason to leave it");
        Assert.Contains("PointsOf = 0x76445354, HeightOf = 0x64456B54", s);
    }

    // Chosen in one of FM's drop-downs, the old value stood there until the page was opened again: each of the four is known by its template, and what is heard of it by the same name
    [Fact]
    public void What_is_chosen_in_a_drop_down_is_shown_at_once()
    {
        string s = Source("TrainingRead.cs");
        foreach (string of in new[] { "focus", "role", "oop", "intensity" }) { Assert.Contains($"Put(\"{of}\", ", s); Assert.Contains($"One(\"{of}\", \"", s); }
        Assert.Contains("TrainingRead.Picked(", Source("TrainingPages.cs"));
        // 0.57.0: the lit attributes stayed those of the role before. A role or a focus that is chosen, or that FM changes, has the player's details read again; FM's tactic only answers with "boolean"
        Assert.Contains("if (which is \"role\" or \"oop\" or \"focus\")", s); Assert.Contains("of is \"role\" or \"oop\" && !_later", s); Assert.Matches(@"Ask\(Team, ""Tactic"".*""boolean""", s);
    }

    [Fact]
    public void No_pitch_or_gym_work_fits_its_drop_down()
    {
        // 148 wide in the rows of Individual Training
        Assert.True(Sheet.Wide("No pitch or gym", 12) <= 148 - 32); Assert.Equal("No pitch or gym work", TrainingRule.Level(0));
    }
}
