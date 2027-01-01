using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What FM's entry "traits" of its training actions holds: those a player can start on, by FM's groups, and those he can unlearn
internal sealed class TraitMenu { public List<TrainTrait> Offers = new(); public Dictionary<string, NxgnItem> Drops = new(StringComparer.OrdinalIgnoreCase); public NxgnItem Stop; }

// The Traits tab of Individual Training (owner 1 Jan 2027: "Can we make use of the empty space rather than the horrible actions pop up. I'd like a 'recommended traits' option."): reads FM's
// menu into rows, and says which traits would suit. Which those are is OUR reading, not FM's: FM has no such list. No FM types (TraitTests).
internal static class TraitRule
{
    // ---- FM's menu ------------------------------------------------------------------------------------------------------------------------------------------------------------

    // "Start New Trait Training" > "Movement Training" > traits, and "Remove Trait" > traits. Told apart by their shape and by what is in them, never by their words, which change with the language
    internal static TraitMenu Read(List<NxgnItem> all, List<string> has)
    {
        var to = new TraitMenu(); bool Had(NxgnItem i) => has.Exists(s => NxgnRule.Same(s, i.Text)); var groups = new List<NxgnItem>();
        foreach (var i in all)
        {
            if (i.Under.Count == 0) { if (i.Goes && i.Text != "" && to.Stop == null) to.Stop = i; }
            else if (i.Under.Exists(u => u.Under.Count > 0)) groups.AddRange(i.Under.Where(u => u.Under.Count > 0));
            else if (i.Under.Count(Had) * 2 >= i.Under.Count) { foreach (var u in i.Under) if (u.Text != "") to.Drops[u.Text.Trim()] = u; }
            else groups.Add(i);
        }
        var names = Short(groups.Select(g => g.Text).ToList());
        for (int k = 0; k < groups.Count; k++) foreach (var u in groups[k].Under) if (u.Text != "" && u.Under.Count == 0 && !to.Offers.Exists(o => NxgnRule.Same(o.Name, u.Text))) to.Offers.Add(new TrainTrait { Name = u.Text.Trim(), Group = names[k], Data = u });
        return to;
    }

    // "Movement Training", "Passing Training": without the word they all end or begin with
    internal static List<string> Short(List<string> names)
    {
        var w = names.Select(n => (n ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList()).ToList(); if (names.Count < 2) return names;
        while (w.All(x => x.Count > 1) && w.Select(x => x[^1]).Distinct().Count() == 1) foreach (var x in w) x.RemoveAt(x.Count - 1);
        while (w.All(x => x.Count > 1) && w.Select(x => x[0]).Distinct().Count() == 1) foreach (var x in w) x.RemoveAt(0);
        return w.Select(x => string.Join(" ", x)).ToList();
    }

    // ---- what would suit ------------------------------------------------------------------------------------------------------------------------------------------------------

    [Flags] internal enum Job { None = 0, Keeper = 1, Stopper = 2, Builder = 4, Flank = 8, Inner = 16, Holder = 32, Maker = 64, Runner = 128, Front = 256, Poacher = 512, Target = 1024, Link = 2048 }

    // A role by the words in its name; without one, by position
    internal static Job Of(string role, string position)
    {
        string r = (role ?? "").ToLowerInvariant().Replace('-', ' '); bool Has(params string[] s) => s.Any(r.Contains);
        if (Has("keeper")) return Has("ball playing", "sweeper") ? Job.Keeper | Job.Builder : Job.Keeper; Job j = Job.None;
        if (Has("centre back", "center back")) { j = Job.Stopper; if (Has("ball playing", "advanced", "overlapping")) j |= Job.Builder; if (Has("overlapping")) j |= Job.Flank; return j; }
        if (Has("full back", "wing back")) { j = Has("inside", "inverted", "playmaking") ? Job.Inner : Job.Flank; if (Has("holding")) j = Job.Holder; if (Has("playmaking")) j |= Job.Maker; return j; }
        if (Has("half back")) return Job.Holder | Job.Builder;
        if (Has("playmaker")) { j = Job.Maker; if (Has("box to box")) j |= Job.Runner; if (Has("deep lying")) j |= Job.Holder; if (Has("wide")) j |= Job.Inner; return j; }
        if (Has("defensive midfielder", "screening", "anchor")) return Job.Holder;
        if (Has("false nine", "deep lying forward")) return Job.Front | Job.Link; if (Has("target")) return Job.Front | Job.Target; if (Has("poacher")) return Job.Front | Job.Poacher;
        if (Has("second striker")) return Job.Runner | Job.Front; if (Has("free role")) return Job.Maker | Job.Link;
        if (Has("wide forward", "half space", "inside", "inverting")) return Job.Inner | Job.Runner; if (Has("winger", "wide midfielder", "wide outlet")) return Job.Flank;
        if (Has("forward", "striker")) return Job.Front; if (Has("box to box", "channel", "attacking midfielder")) return Job.Runner; if (Has("midfielder")) return Job.Maker | Job.Runner;
        string p = (position ?? "").ToUpperInvariant(); if (p.StartsWith("GK")) return Job.Keeper; string one = p.Split(',')[0].Trim(); bool mid = one.Contains('C');
        if (one.StartsWith("ST")) return Job.Front; if (one.StartsWith("AM")) return mid ? Job.Runner : Job.Flank; if (one.StartsWith("DM")) return Job.Holder; if (one.StartsWith("M")) return mid ? Job.Maker | Job.Runner : Job.Flank;
        if (one.StartsWith("D/WB") || one.StartsWith("WB")) return Job.Flank; return one.StartsWith("D") ? mid ? Job.Stopper : Job.Flank : Job.None;
    }

    // A trait by words of its name, the jobs it is made for, those it helps, and the attributes it lives on. Ours, after FM's own descriptions of them
    private sealed record Row(string Name, Job For, Job Helps, params string[] On);
    private static readonly Row[] Rows =
    {
        new("out of defence", Job.Builder, Job.Stopper, "Dribbling", "Composure"), new("long range passes", Job.Builder | Job.Maker, Job.Holder, "Passing", "Vision"),
        new("not dive into tackles", Job.Stopper | Job.Holder, Job.Flank, "Anticipation", "Positioning"), new("marks opponent", Job.Stopper, Job.Holder, "Marking", "Concentration"), new("stays back", Job.Holder, Job.Stopper, "Positioning", "Anticipation"),
        new("short simple", Job.Holder, Job.Stopper | Job.Link, "Passing", "Teamwork"), new("switch", Job.Maker, Job.Builder | Job.Holder, "Passing", "Technique"), new("dictates tempo", Job.Maker, Job.Holder, "Passing", "Decisions"), new("killer balls", Job.Maker | Job.Link, Job.Runner | Job.Inner, "Passing", "Vision"),
        new("one twos", Job.Inner | Job.Link, Job.Maker | Job.Runner | Job.Front, "First Touch", "Passing"), new("comes deep", Job.Link, Job.Maker, "First Touch", "Teamwork"), new("way out of trouble", Job.Maker, Job.Builder | Job.Link, "Technique", "Composure"),
        new("gets forward", Job.Flank, Job.Runner, "Off the Ball", "Stamina"), new("hugs", Job.Flank, Job.None, "Crossing", "Dribbling"), new("knocks ball past", Job.Flank, Job.Front | Job.Inner, "Pace", "Acceleration"), new("runs with ball often", Job.Flank | Job.Inner, Job.Runner, "Dribbling", "Agility"),
        new("runs with ball down", Job.Flank, Job.None, "Dribbling", "Pace"), new("runs with ball through", Job.Inner, Job.Runner, "Dribbling", "Balance"), new("cuts inside", Job.Inner, Job.None, "Dribbling", "Technique"), new("beat opponent repeatedly", Job.Flank | Job.Inner, Job.None, "Dribbling", "Flair"),
        new("gets into opposition area", Job.Runner, Job.Inner, "Off the Ball", "Finishing"), new("arrives late", Job.Runner, Job.Maker, "Off the Ball", "Composure"), new("moves into channels", Job.Front | Job.Inner, Job.Runner, "Off the Ball", "Acceleration"),
        new("beat offside", Job.Poacher, Job.Front | Job.Inner, "Anticipation", "Acceleration"), new("first time shots", Job.Poacher, Job.Front | Job.Target, "Finishing", "Composure"), new("places shots", Job.Front, Job.Runner | Job.Inner, "Finishing", "Composure"), new("shoots with power", Job.None, Job.Front | Job.Runner | Job.Inner, "Finishing", "Strength"),
        new("round keeper", Job.Poacher, Job.Front, "Dribbling", "Composure"), new("shoots from distance", Job.None, Job.Runner | Job.Inner | Job.Maker, "Long Shots", "Technique"), new("back to goal", Job.Target | Job.Link, Job.Front, "First Touch", "Strength"), new("into feet", Job.Link | Job.Target, Job.Inner | Job.Maker, "First Touch", "Technique"),
        new("long throw", Job.Keeper, Job.None, "Throwing", "Vision"), new("plays ball with feet", Job.Keeper, Job.None, "Passing", "First Touch"),
    };
    // Those that don't go together
    private static readonly (string A, string[] B)[] Against =
    {
        ("stays back", new[] { "gets forward", "gets into opposition area", "moves into channels", "arrives late" }), ("comes deep", new[] { "gets forward", "gets into opposition area", "moves into channels", "arrives late", "beat offside" }),
        ("arrives late", new[] { "gets into opposition area" }), ("hugs", new[] { "gets into opposition area", "cuts inside", "runs with ball through" }), ("beat offside", new[] { "back to goal", "not move into channels" }), ("moves into channels", new[] { "not move into channels" }),
        ("killer balls", new[] { "short simple", "no through balls" }), ("short simple", new[] { "long range passes", "switch" }), ("runs with ball rarely", new[] { "runs with ball often", "runs with ball down", "runs with ball through", "out of defence", "way out of trouble", "knocks ball past", "beat opponent repeatedly" }),
        ("runs with ball through", new[] { "runs with ball down" }), ("places shots", new[] { "shoots with power" }), ("fewer long shots", new[] { "shoots from distance" }), ("refrains from", new[] { "shoots from distance" }),
        ("rather than attempting to score", new[] { "shoots from distance", "first time shots" }), ("dives into tackles", new[] { "not dive into tackles" }),
    };
    private static string Plain(string s) => " " + string.Join(" ", new string((s ?? "").ToLowerInvariant().Replace("'", "").Select(c => char.IsLetter(c) ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
    // (a name with "not" in it is only meant by words that have it too)
    private static bool Means(string plain, string words) => plain.Contains(" " + words) && (words.Contains("not ") || !plain.Contains(" not "));
    internal static bool Clash(string a, string b)
    {
        string x = Plain(a), y = Plain(b); return Against.Any(q => Means(x, q.A) && q.B.Any(w => Means(y, w)) || Means(y, q.A) && q.B.Any(w => Means(x, w)));
    }

    internal const int Most = 4;
    // Marks those that suit: made for the job, or a help in it, where the attributes it lives on are no weakness of this player; never one that goes against a trait already there
    internal static void Suggest(List<TrainTrait> offers, TrainMan m)
    {
        foreach (var o in offers) { o.Score = 0; o.Why = ""; } var job = Of(m.Role, m.Position); if (job == Job.None) return; var known = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var x in m.Attrs.SelectMany(g => g.All)) if (!double.IsNaN(x.Value) && x.Value > 0) known[x.Name] = x.Value; if (known.Count < 8) return;
        double own = known.Values.Average(); var good = new List<TrainTrait>();
        foreach (var o in offers)
        {
            string p = Plain(o.Name); var row = Rows.FirstOrDefault(r => Means(p, r.Name)); if (row == null || o.Data is NxgnItem { Goes: false } && !NxgnRule.Same(o.Name, m.Trait)) continue; bool made = (row.For & job) != 0; if (!made && (row.Helps & job) == 0 || !row.On.All(known.ContainsKey)) continue;
            double at = row.On.Average(a => known[a]); if (at < own + (made ? -1 : 1) || !Side(p, m.Position) || m.Traits.Exists(t => NxgnRule.Same(t, o.Name) || Clash(t, o.Name))) continue;
            o.Score = Math.Max(1, (int)Math.Round((made ? 100 : 60) + (at - own) * 8)); o.Why = string.Join(", ", row.On.Select(a => $"{known.Keys.First(k => string.Equals(k, a, StringComparison.OrdinalIgnoreCase))} {known[a]:0}")); good.Add(o);
        }
        // the one being learned stays in the list; of two that don't go together the better one is kept
        var kept = new List<TrainTrait>(); foreach (var o in good.OrderByDescending(o => NxgnRule.Same(o.Name, m.Trait)).ThenByDescending(o => o.Score)) if (kept.Count < Most && !kept.Exists(k => Clash(k.Name, o.Name) || Same(k, o))) kept.Add(o);
        foreach (var o in good) if (!kept.Contains(o)) { o.Score = 0; o.Why = ""; }
        bool Same(TrainTrait a, TrainTrait b) => Rows.First(r => Means(Plain(a.Name), r.Name)) == Rows.First(r => Means(Plain(b.Name), r.Name));
    }
    // "Cuts Inside From Left Wing", "Runs With Ball Down Right": on the side he plays
    private static bool Side(string plain, string position)
    {
        bool left = plain.Contains(" left"), right = plain.Contains(" right"), both = plain.Contains(" both"); if (!left && !right && !both) return true; string s = string.Concat((position ?? "").Split('(').Skip(1).Select(q => q.Split(')')[0])).ToUpperInvariant();
        bool l = s.Contains('L'), r = s.Contains('R'); return both ? l && r : left ? l && !r : r && !l;
    }
}
