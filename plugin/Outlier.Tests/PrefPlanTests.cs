using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Outlier.Tests;

// Preferences > Outlier (PrefPlan.cs) and the attributes' limits behind it (Scale.cs)
[Collection("the scale")]
public class PrefPlanTests : IDisposable
{
    private static Scale.Ramp A => Scale.Attributes;
    public PrefPlanTests() => Dispose();
    public void Dispose() { Theme.Choose("outlier"); Theme.Highlight(null); Theme.Ground("green"); foreach (var s in Display.All) s.Choose(s.First); Array.Fill(Display.Looks, ""); Scale.ChooseSet("gradient"); foreach (var r in Scale.All) { r.Limits(); r.KeepAs(""); } }

    private static IEnumerable<(string Name, PrefPlan.State S)> States()
    {
        foreach (bool pct in new[] { false, true })
        {
            yield return (pct ? "percentiles" : "attributes", new() { Page = 1, Percent = pct });
            yield return (pct ? "percentiles, club" : "attributes, club", new() { Page = 1, Percent = pct, BarClub = true, Tint = true, Screen = true });
            for (int i = 0; i < 8; i++) yield return ($"step {i}", new() { Page = 1, Percent = pct, Step = i, Sure = i == 1 });
        }
        yield return ("training", new() { Page = 1, Training = true }); for (int i = 0; i < 8; i++) yield return ($"training step {i}", new() { Page = 1, Training = true, Step = i, Sure = i == 1 });
        foreach (bool on in new[] { false, true }) yield return ("colours " + on, new() { Emptied = on ? 0 : -1, Sure = on, Tint = on, BarClub = on, Club = 0xE01A22, X = 400, Y = 60 });
        for (int i = 0; i < 3; i++) yield return ("preview " + i, new() { View = i, BarClub = i == 1 });
        yield return ("display", new() { Page = 2 });
        yield return ("display, some of FM's", new() { Page = 2, Shows = k => k.Length % 2 == 0, Waiting = true });
        yield return ("screens", new() { Page = 3, Shows = k => k.Length % 2 == 0, Waiting = true });
        yield return ("layouts", new() { Page = 4 }); yield return ("layouts, FM's", new() { Page = 4, Home = 5, Continue = 7, Shows = _ => false });
        for (int i = 0; i < 5; i++) yield return ("not saved " + i, new() { Page = i, Unsaved = true, X = 900, Y = 60 });
    }
    internal static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => All(k).Prepend(k));

    // FM's window at 21:9 and 16:9 (1320 x 651 on the owner's), larger, and the least it is drawn in
    [Theory]
    [InlineData(1320, 651)] [InlineData(1120, 540)] [InlineData(1800, 760)] [InlineData(960, 470)] [InlineData(700, 336)]
    public void Everything_is_inside_and_no_line_is_cut(float w, float h)
    {
        var bad = new List<string>(); void Need(bool ok, string what) { if (!ok) bad.Add(what); }
        Display.Looks[0] = "theme=bordeaux; attributes=cb"; Display.Looks[1] = "theme=club; accent=blue; attributes=cb, 20=8";
        A.Load("cb, 20=8"); A.Keep(); Scale.ChooseSet("gradient");
        foreach (string t in Theme.All.Select(t => t.Key)) { Theme.Choose(t); foreach (var (name, s) in States()) Look($"{t} {name} {w}x{h}", PrefPlan.Make(w, h, s)); }
        Assert.True(bad.Count == 0, string.Join("\n", bad.DistinctBy(b => b[(b.IndexOf('/') + 1)..]).Take(12)));
        void Look(string at, Bx b)
        {
            foreach (var k in b.Kids ?? new())
            {
                string who = $"{at}/{k.Text ?? k.Key ?? "box"}";
                Need(k.X >= -.6f && k.Y >= -.6f && k.X + k.W <= b.W + .6f && k.Y + k.H <= b.H + .6f, $"{who}: {k.X},{k.Y} {k.W}x{k.H} in {b.W}x{b.H}");
                if (k.Text != null && !k.Wrap && !k.Narrow) Need(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1, $"{who} at {k.Size} in {k.W}");
                if (k.Text != null && k.Wrap) Need(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1.5f, $"{who} wraps past {k.H}");
                if (k.Text != null && k.Wrap) Need(!b.Kids.Any(o => o != k && o.Y > k.Y + 1 && o.Y < k.Y + k.H - 1 && o.X < k.X + k.W && o.X + o.W > k.X), $"{who} runs into what is under it");
                Look(who, k);
            }
        }
    }

    [Fact]
    public void Nine_themes_and_every_setting_can_be_clicked()
    {
        var plain = All(PrefPlan.Make(1320, 651, new())).Where(b => b.Do != null).Select(b => b.Do).ToList();
        Assert.Equal(Theme.All.Select(t => t.Key).Where(t => t != Theme.Choice).OrderBy(t => t), plain.Where(d => d.StartsWith("theme:")).Select(d => d[6..]).OrderBy(t => t));
        foreach (string d in new[] { "accent:custom", "accent:hue-00", "accent:hue-23", "view:1", "view:2", "view:1:next", "bar:club", "tint:yours", "tint:screen", "pitch:grass", "accent:blue", "behind:fade", "slot:0:save", "page:1", "page:2", "page:4", "reset" }) Assert.Contains(d, plain);
        Assert.Equal(plain.Count, plain.Distinct().Count());
        // whatever is said is something PrefPage does
        var said = States().SelectMany(s => All(PrefPlan.Make(1320, 651, s.S))).Where(b => b.Do != null).Select(b => b.Do).Distinct();
        Assert.All(said, d => Assert.Matches(@"^(theme:[a-z]+|dugout:(on|off)|frame:(circle|rectangle)|group:[0-4]:(on|off)|bar:(club|theme)|tint:(off|yours|screen)|scale:(pct|attr|training)|list|look:[a-z]+|mine|step:[0-7]|swatch:(-1|\d+)|limit:[1-7]:-?1|reset|page:[0124]|layout:home:[0-5]|layout:continue:[0-7]|menurate:(60|120|144|180)|matchrate:(60|90|120|144|180)|graphics:(full|lighter)|numbers:(number|box|bar)|pitch:(green|theme|grass)|accent:([a-z]+|hue-[01]\d|hue-2[0-3])|view:[012](:next)?|rows:(compact|normal|tall)|behind:(plain|grid|fade)|motion:(on|less|off)|side:(expanded|collapsed)|slot:[0-2]:(load|save|clear)|screens|screen:[A-Za-z]+)$", d));
    }

    // The owner 29 Dec 2026 19:12: "You can't select the outlier preferences tab from the game start screen". FM opens another window there, made of the same template
    [Theory]
    [InlineData("PreferencesFMMenuCard", true)] [InlineData("PreferencesFullscreenMenuCard", true)] [InlineData("MatchPreferencesCard", false)] [InlineData("", false)] [InlineData(null, false)]
    public void The_tab_is_in_both_of_FMs_Preferences_windows(string panel, bool has) => Assert.Equal(has, PrefPlan.IsWindow(panel));

    // The owner 29 Dec 2026 19:12: "Make training rating colours adjustable somewhere in the outlier tab in preferences"
    [Fact]
    public void Training_ratings_have_a_list_of_their_own_with_limits_colours_and_a_way_back()
    {
        var t = Scale.Training; List<string> Do() => All(PrefPlan.Make(1320, 651, new() { Page = PrefPlan.Rating, Training = true })).Where(b => b.Do != null).Select(b => b.Do).ToList();
        List<string> Says() => All(PrefPlan.Make(1320, 651, new() { Page = PrefPlan.Rating, Training = true })).Where(b => b.Text != null).Select(b => b.Text).ToList();
        for (int i = 1; i < 8; i++) { Assert.Contains($"limit:{i}:1", Do()); Assert.Contains($"limit:{i}:-1", Do()); Assert.Contains("step:" + i, Do()); }
        Assert.Contains("8.80 and higher", Says()); Assert.Contains("8.00\u20138.79", Says()); Assert.Contains("Under 6.20", Says()); Assert.DoesNotContain("list", Do());
        Assert.True(t.Limit(7, -1)); Assert.Contains("8.75 and higher", Says()); Assert.Contains("8.00\u20138.74", Says()); Assert.Contains("list", Do());
        t.Limits(); Assert.DoesNotContain("list", Do()); t.Set(7, 3); Assert.Contains("list", Do()); t.Drop(); Assert.DoesNotContain("list", Do());
    }

    [Fact]
    public void What_is_changed_for_training_changes_nothing_else_and_is_read_back()
    {
        var t = Scale.Training; uint?[] Match() => new[] { 6.1f, 6.9f, 7.4f, 8.2f }.Select(r => InkRule.Rgb(InkRule.Kind.Pill, r)).ToArray(); var match = Match(); uint attr = Scale.Attr(20), pct = Scale.Band(100), was = Ratings.TrainingInk(8.75f).Value, top = Ratings.TrainingInk(8.8f).Value;
        Assert.NotEqual(was, top); Assert.True(t.Limit(7, -1)); Assert.Equal(top, Ratings.TrainingInk(8.75f)); t.Set(7, 11);
        Assert.Equal(Ratings.TrainingInk(8.8f), Scale.Live(top)); Assert.NotEqual(top, Ratings.TrainingInk(8.8f));                     // what stands on the screen gets the new colour
        Assert.Equal(match, Match()); Assert.Equal((attr, pct), (Scale.Attr(20), Scale.Band(100))); Assert.False(Scale.Attributes.Moved || Scale.Percentiles.Moved);
        string line = t.Save(), from = t.SaveLimits(); Assert.Equal("gradient, 880=12", line); Assert.Equal("620, 650, 690, 730, 770, 800, 875", from);
        t.Limits(); t.Drop(); Assert.Equal(was, Ratings.TrainingInk(8.75f)); Assert.True(t.LoadLimits(from) && t.Load(line)); Assert.Equal((line, from), (t.Save(), t.SaveLimits()));
        Assert.False(t.LoadLimits("620, 650, 690, 730, 770, 800, 1001")); Assert.False(t.Moved); Assert.False(t.LoadLimits("620, 610, 690, 730, 770, 800, 880"));
        // as far as it goes: every step keeps a rating of its own, and none begins over 10
        while (t.Limit(7, 1)) { } Assert.Equal(1000, t.From[7]); while (t.Limit(6, 1)) { } Assert.Equal(995, t.From[6]);
    }

    // One saved before they had colours of their own has the set for them; one that says them says them
    [Fact]
    public void A_look_saved_earlier_has_its_set_for_training_too()
    {
        Assert.Equal("cb", Display.Look("theme=pine; attributes=cb; percentiles=cb, 90=8")["training"]); Assert.Equal("clear, 800=3", Display.Look("percentiles=cb; training=clear, 800=3")["training"]); Assert.False(Display.Look("theme=pine").ContainsKey("training"));
    }

    // The owner 25 Dec 2026 17:30: "put the colours with the colours, display settings with the display settings"
    [Fact]
    public void Colours_are_with_the_colours_and_display_with_display()
    {
        var on = new[] { PrefPlan.Colours, PrefPlan.Rating, PrefPlan.Shown }.Select(p => All(PrefPlan.Make(1320, 651, new() { Page = p })).Where(b => b.Do != null).Select(b => b.Do.Split(':')[0]).Distinct().Except(new[] { "page", "reset" }).OrderBy(d => d)).ToArray();
        Assert.Equal(new[] { "accent", "bar", "behind", "pitch", "slot", "theme", "tint", "view" }, on[0]);
        Assert.Equal(new[] { "limit", "look", "scale", "step" }, on[1]);
        Assert.Equal(new[] { "frame", "graphics", "group", "matchrate", "menurate", "motion", "numbers", "rows", "screens", "side" }.Prepend("dugout").ToArray(), on[2]);
        Assert.DoesNotContain("numbers", Display.Fields);
    }

    // The owner 29 Dec 2026 01:10: "Implement a setting to turn off dugout popups"
    [Fact]
    public void What_the_dugout_says_over_the_play_can_be_turned_off_and_is_on_until_then()
    {
        static List<string> Of(Bx b) => All(b).Where(x => x.Do?.StartsWith("dugout:") == true).Select(x => x.Do).ToList();
        Assert.Equal("on", Display.Dugout.First); Assert.Contains(Display.Dugout, Display.All); string was = Display.Dugout.Now;
        try
        {
            foreach (var (now, other) in new[] { ("on", "dugout:off"), ("off", "dugout:on") })
            {
                Display.Dugout.Choose(now); var s = new PrefPlan.State { Page = PrefPlan.Shown }; var page = PrefPlan.Make(1320, 651, s);
                Assert.Equal(new[] { other }, Of(page)); Assert.Equal(new[] { other }, Of(PrefPlan.Choices(Display.Dugout, "dugout")));      // on its page, and in the settings during a match
                var match = page.Kids.Single(k => k.Key == "match"); Assert.True(match.Y + match.H <= page.H - 34);
            }
        }
        finally { Display.Dugout.Choose(was); }
    }

    // The owner 28 Dec 2026 15:22, of the list of main pages: "a preference as to whether it stays expanded, or is collapsed. This would be for both 16:9 and 21:9"
    [Fact]
    public void The_side_list_is_as_it_was_until_it_is_chosen()
    {
        static List<string> Of(bool narrow) => All(PrefPlan.Make(1320, 651, new() { Page = PrefPlan.Shown, Narrow = narrow })).Where(b => b.Do?.StartsWith("side:") == true).Select(b => b.Do).ToList();
        string was = Display.Side.Now;
        try
        {
            Display.Side.Choose("auto"); Assert.Equal(new[] { "side:collapsed" }, Of(false)); Assert.Equal(new[] { "side:expanded" }, Of(true));      // the one that isn't in use can be pressed
            foreach (bool narrow in new[] { false, true })
            {
                Display.Side.Choose("expanded"); Assert.True(Display.SideWhole(narrow)); Assert.Equal(new[] { "side:collapsed" }, Of(narrow));
                Display.Side.Choose("collapsed"); Assert.False(Display.SideWhole(narrow)); Assert.Equal(new[] { "side:expanded" }, Of(narrow));
            }
        }
        finally { Display.Side.Choose(was); }
    }

    // The owner 26 Dec 2026 16:14, on the settings during a match: "The FPS setting is another one"
    [Fact]
    public void The_settings_during_a_match_offer_the_same_frame_rates_as_the_tab()
    {
        static List<string> Of(Bx b) => All(b).Where(x => x.Do?.StartsWith("matchrate:") == true).Select(x => x.Do).ToList();
        string was = Display.MatchRate.Now;
        try
        {
            foreach (var (key, _) in Display.MatchRate.Of)
            {
                Display.MatchRate.Choose(key); var page = PrefPlan.Choices(Display.MatchRate, "matchrate");
                Assert.Equal(Of(PrefPlan.Make(1320, 651, new() { Page = PrefPlan.Shown })), Of(page));
                Assert.Equal(Display.MatchRate.Of.Select(o => "matchrate:" + o.Key).Where(d => d != "matchrate:" + key), Of(page));
                Assert.Single(page.Kids); Assert.All(All(page), b => Assert.True(b.W <= page.W && b.H <= page.H));
            }
        }
        finally { Display.MatchRate.Choose(was); }
    }

    // The owner 25 Dec 2026 22:53, drawing A: what a setting does stands at the foot, for the one under the mouse
    [Theory] [InlineData(1320, 651)] [InlineData(960, 470)]
    public void Whatever_can_be_clicked_is_explained_at_the_foot(float w, float h)
    {
        for (int page = 0; page < 5; page++)
        {
            var s = new PrefPlan.State { Page = page }; var all = PrefPlan.Make(w, h, s); var mute = new List<string>();
            void Look(Bx b, float x, float y)
            {
                foreach (var k in b.Kids ?? new())
                {
                    if (k.Do != null && !k.Do.StartsWith("page:")) { s.X = x + k.X + k.W / 2; s.Y = y + k.Y + k.H / 2; if (s.Said.Words == "" || !s.Said.Words.EndsWith(".")) mute.Add(k.Do); }
                    Look(k, x + k.X, y + k.Y);
                }
            }
            Look(all, 0, 0); Assert.Empty(mute);
        }
        var one = new PrefPlan.State(); PrefPlan.Make(w, h, one); Assert.Equal("", one.Said.Name);
        one.X = w - 20; one.Y = 40 * PrefPlan.Zoom(w, h); Assert.Equal("Top bar", one.Said.Name);
        Assert.Contains(PrefPlan.FootOf(one).Kids, k => k.Text == "Top bar");
    }

    // The owner 26 Dec 2026, on 0.37.0: "slightly more apparent which setting is being selected"
    [Fact]
    public void The_row_under_the_mouse_is_lit_and_no_other()
    {
        var s = new PrefPlan.State(); var page = PrefPlan.Make(1320, 651, s); Assert.Equal("ground", page.Kids[0].Key); Assert.Equal(0, page.Kids[0].H);
        Assert.NotEmpty(s.Rows); Assert.Equal(s.Rows.Count, s.Rows.Distinct().Count());
        foreach (var r in s.Rows.ToArray())
        {
            s.X = r.X + 5; s.Y = r.Y + 5; var lit = PrefPlan.LightOf(s);
            Assert.True(lit.X < r.X && lit.X + lit.W > r.X + r.W && lit.Y == r.Y && lit.H == r.H && lit.FillA > 0 && lit.X + lit.W <= 1320); Assert.NotEqual("", s.Said.Name);
        }
        s.X = 5; s.Y = 5; Assert.Equal(0, PrefPlan.LightOf(s).H);
    }

    [Fact]
    public void A_saved_look_is_cleared_at_the_second_press()
    {
        Display.Looks[0] = "theme=pine; attributes=cb";
        string[] Say(int emptied) => All(PrefPlan.Make(1320, 651, new() { Emptied = emptied })).Where(b => b.Do == "slot:0:clear").SelectMany(All).Select(b => b.Text).ToArray();
        Assert.Equal(new[] { "Clear" }, Say(-1)); Assert.Equal(new[] { "Clear it?" }, Say(0));
        Assert.DoesNotContain(All(PrefPlan.Make(1320, 651, new())), b => b.Do == "slot:0:save");
    }

    [Fact]
    public void A_limit_that_cannot_move_has_no_button()
    {
        while (A.Limit(7, -1)) { }
        var limits = All(PrefPlan.Make(1320, 651, new() { Page = PrefPlan.Rating })).Where(b => b.Do != null && b.Do.StartsWith("limit:")).Select(b => b.Do).ToList();
        for (int i = 1; i < 8; i++) foreach (int by in new[] { -1, 1 }) Assert.Equal(A.CanLimit(i, by), limits.Contains($"limit:{i}:{by}"));
        Assert.DoesNotContain("limit:7:-1", limits);
    }

    [Fact]
    public void Limits_move_one_at_a_time_and_every_step_keeps_a_value()
    {
        string was = string.Join("|", A.Names);
        Assert.False(A.Moved);
        Assert.True(A.Limit(7, -1)); Assert.True(A.Moved);
        Assert.Equal(7, A.Step(19)); Assert.Equal(6, A.KeyStep(19)); Assert.Equal("19\u201320", A.Names[7]);
        for (int i = 1; i < 8; i++) foreach (int by in new[] { 1, -1 }) while (A.Limit(i, by)) { }
        for (int i = 1; i < 8; i++) Assert.True(A.From[i] > A.From[i - 1]);
        Assert.InRange(A.From[7], 1, 20);
        A.Limits(); Assert.False(A.Moved); Assert.Equal(was, string.Join("|", A.Names));
    }

    [Fact]
    public void Limits_are_kept_and_nonsense_is_not()
    {
        A.Limit(7, -1); A.Limit(6, -1); string kept = A.SaveLimits(); var from = A.From.ToArray();
        A.Limits(); Assert.True(A.LoadLimits(kept)); Assert.Equal(from, A.From);
        foreach (string bad in new[] { "1, 2, 3", "5, 4, 10, 12, 14, 16, 20", "5, 8, 10, 12, 14, 16, 21", "a, b" }) { Assert.False(A.LoadLimits(bad)); Assert.False(A.Moved); }
        Assert.True(A.LoadLimits("")); Assert.False(A.Moved);
    }

    // The colours of steps are saved under the skin's own limits, so moving one does not lose them
    [Fact]
    public void A_colour_of_a_step_stays_when_its_limit_moves()
    {
        A.Load("cb, 20=8"); uint c = A.Plain(7); A.Limit(7, -1);
        string kept = A.Save(); A.Load("old"); A.Load(kept);
        Assert.Equal(c, A.Plain(7));
    }

    // A colour kept in a field stays the old theme's: "static Color X => Hex(..)", not "static readonly Color X = Hex(..)"
    [Fact]
    public void No_colour_is_kept_from_before_a_change()
    {
        string dir = Path.Combine(Path.GetDirectoryName(Here())!, "..", "Outlier");
        var kept = Directory.GetFiles(dir, "*.cs").SelectMany(f => Regex.Matches(File.ReadAllText(f), @"static readonly (?:Color|StyleColor)(?:\[\])? [^;]*?(?<!\w)Hex\([^;]*;").Select(m => $"{Path.GetFileName(f)}: {m.Value.Split('\n')[0]}")).ToList();
        Assert.True(kept.Count == 0, string.Join("\n", kept));
    }
    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string f = "") => f;
}
