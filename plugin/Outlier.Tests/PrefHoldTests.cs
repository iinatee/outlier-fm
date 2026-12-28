using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The owner 26 Dec 2026, on 0.39.1: "Preferences shouldn't save unless confirm is clicked. Make it smooth." (PrefHold.cs)
[Collection("the scale")]
public class PrefHoldTests : IDisposable
{
    private readonly Dictionary<string, string> _now = new() { ["theme"] = "outlier", ["rows"] = "normal", ["look 0"] = "" }, _file = new();
    private readonly Dictionary<string, bool> _screens = new() { ["HomePage"] = true };
    private int _files; private List<string> _back = new();

    public PrefHoldTests() { foreach (var (k, v) in _now) _file[k] = v; Dispose(); }
    public void Dispose() => PrefHold.Back(Read, _ => { });

    private string Read(string f) => _now[f];
    private bool Shown(string s) => PrefHold.Switch(s) ?? _screens[s];
    private void Pick(string f, string v) { PrefHold.Begin(_now.Keys.ToArray(), Read); _now[f] = v; PrefHold.Write(f, () => _file[f] = _now[f]); }
    private void Turn(string s, bool on) { PrefHold.Begin(_now.Keys.ToArray(), Read); PrefHold.Write(s, on, () => _screens[s] = on); }
    private void Once(Action write) { write(); _files++; }
    private int Close() => PrefHold.Back(Read, was => { foreach (var (k, v) in was) { _back.Add(k); _now[k] = v; PrefHold.Write(k, () => _file[k] = "written while closing"); } });
    private bool Changed => PrefHold.Changed(Read, s => _screens[s]);

    [Fact]
    public void Nothing_is_saved_before_Confirm_and_then_all_of_it_at_once()
    {
        Pick("theme", "pine"); Pick("theme", "dusk"); Pick("rows", "tall"); Turn("HomePage", false);
        Assert.Equal(("outlier", "normal", true), (_file["theme"], _file["rows"], _screens["HomePage"]));
        Assert.True(Changed); Assert.False(Shown("HomePage"));             // seen at once all the same
        PrefHold.Keep(Once);
        Assert.Equal(("dusk", "tall", false, 1), (_file["theme"], _file["rows"], _screens["HomePage"], _files));
        Assert.False(PrefHold.On); Assert.False(Changed); Assert.Equal(0, Close()); Assert.Equal("dusk", _now["theme"]);
    }

    [Fact]
    public void Closing_puts_back_what_moved_and_leaves_the_rest_alone()
    {
        Pick("theme", "pine"); Pick("look 0", "theme=pine"); Pick("rows", "tall"); Pick("rows", "normal"); Turn("HomePage", false);
        Assert.Equal(3, Close());
        Assert.Equal(new[] { "look 0", "theme" }, _back.OrderBy(b => b));
        Assert.Equal(("outlier", "", "outlier", ""), (_now["theme"], _now["look 0"], _file["theme"], _file["look 0"]));
        Assert.True(Shown("HomePage")); PrefHold.Keep(Once); Assert.Equal(0, _files);
    }

    [Fact]
    public void After_Confirm_the_next_change_is_measured_from_what_was_confirmed()
    {
        Pick("theme", "pine"); PrefHold.Keep(Once); Pick("theme", "dusk"); Close();
        Assert.Equal(("pine", "pine"), (_now["theme"], _file["theme"]));
    }

    [Fact]
    public void Picked_and_picked_back_is_no_change_and_outside_the_window_it_is_saved_at_once()
    {
        PrefHold.Write("theme", () => _file["theme"] = "amber"); Assert.Equal("amber", _file["theme"]);
        Pick("rows", "tall"); Assert.True(Changed); Pick("rows", "normal"); Assert.False(Changed);
        Turn("HomePage", false); Assert.True(Changed); Turn("HomePage", true); Assert.False(Changed);
    }

    // the file keeps what was confirmed though FM's function for writing fails, and nothing hangs on
    [Fact]
    public void A_fault_while_putting_back_ends_it_too()
    {
        Pick("theme", "pine"); Assert.Throws<InvalidOperationException>(() => PrefHold.Back(Read, _ => throw new InvalidOperationException()));
        Assert.False(PrefHold.On); Assert.Equal("outlier", _file["theme"]);
    }

    [Fact]
    public void The_foot_says_that_it_is_not_saved()
    {
        IEnumerable<string> Foot(bool not) { var s = new PrefPlan.State { Unsaved = not }; PrefPlan.Make(1320, 651, s); return PrefPlan.FootOf(s).Kids.Select(k => k.Text); }
        Assert.Contains(PrefPlan.NotYet + PrefPlan.Click, Foot(true)); Assert.DoesNotContain(Foot(false), t => t != null && t.StartsWith(PrefPlan.NotYet));
        // beside the longest explanation too, at the narrowest it is laid out for
        for (int page = 0; page < 5; page++)
        {
            var s = new PrefPlan.State { Unsaved = true, Page = page }; PrefPlan.Make(PrefPlan.MinW, PrefPlan.MinH, s);
            foreach (var h in s.Helps.ToArray()) { s.X = h.X + 1; s.Y = h.Y + 1; Assert.All(PrefPlan.FootOf(s).Kids.Where(k => k.Text != null), k => Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1, $"{k.Text} in {k.W}")); }
        }
    }

    // Colours of one's own, the limits: what the tab reads and puts back by name comes back whole
    [Fact]
    public void A_scale_comes_back_from_its_own_line()
    {
        var a = Scale.Attributes;
        try
        {
            a.Load("cb, 20=8"); a.KeepAs(""); string line = a.Save(), limits = a.SaveLimits(), mine = a.Mine;
            a.Choose("gradient"); a.Set(3, 2); a.Keep(); a.Limit(2, 1);
            a.LoadLimits(limits); a.KeepAs(mine); a.Load(line);
            Assert.Equal((line, limits, mine), (a.Save(), a.SaveLimits(), a.Mine));
        }
        finally { a.Limits(); a.KeepAs(""); a.Choose(a.Default.Key); }
    }
}
