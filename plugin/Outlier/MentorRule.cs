using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Training > Mentoring (owner 1 Jan 2027, on 0.54: "Mentoring screen overhaul"; the drawing: "Build it as drawn"): who is in which group, what a press makes of that, and what FM is to be
// told for it, in an order in which nobody is in two groups at once. Nothing of FM's in here.
internal sealed class MentorSet
{
    public string Id = "", Name = ""; public List<string> Who = new();      // Id: FM's number, or "new:1" until FM has given one
    public MentorSet Copy() => new() { Id = Id, Name = Name, Who = Who.ToList() };
    public bool New => Id.StartsWith("new:", StringComparison.Ordinal);
}

// What is known of one who can be in a group, by the player's Id
internal sealed class MentorMan { public Named P = new(); public string Nature = "", Standing = ""; public int Weight; public object Src, No; public string Position = ""; public double Age = double.NaN; }

internal static class MentorRule
{
    // FM takes as many groups as it is asked for: only its simplified editions stop at five (read in its own code for a new group, 27.2.1; "/5 Active" on a tile of its is from those). A group has three
    internal const int InView = 5, Size = 3, Young = 21;      // InView: how many are seen at once, the rest by scrolling

    internal static string NoneMade(int groups) => groups == 0 ? "Your assistant made no groups" : "Your assistant changed nothing";
    // Where FM's assistant would find a group (read in its code, 27.2.1): in one part of the team, the most influential one is 21 or over and two others are under 26 and three years younger. For the log only
    internal static List<string> Fits(TrainFacts f)
    {
        static string Part(string p) => p.StartsWith("GK") ? "goalkeepers" : p.StartsWith("DM") || p.StartsWith("M") ? "midfielders" : p.StartsWith("D") || p.StartsWith("WB") ? "defenders" : p == "" ? "" : "forwards";
        return f.Men.Where(m => !double.IsNaN(m.Age) && Part(m.Position ?? "") != "").GroupBy(m => Part(m.Position)).Where(g => { var first = g.OrderByDescending(m => f.Kin.TryGetValue(m.Id, out var k) ? k.Weight : 0).First(); return first.Age >= 21 && g.Count(m => m.Id != first.Id && m.Age < 26 && m.Age <= first.Age - 3) >= 2; }).Select(g => g.Key).ToList();
    }

    internal enum Do { Drop, Set, Make }
    internal sealed record Step(Do What, MentorSet To);

    internal static List<MentorSet> Of(TrainFacts f) => f.Groups.Select(g => new MentorSet { Id = g.Id, Name = g.Name, Who = g.Ids.Where(s => s != "").ToList() }).ToList();
    private static List<MentorSet> Copied(List<MentorSet> all) => all.Select(g => g.Copy()).ToList();
    // A group that has just lost its last player goes; one that was empty before stays, until someone deletes it
    private static List<MentorSet> Filled(List<MentorSet> all, List<MentorSet> was) => all.Where(g => g.Who.Count > 0 || was.Any(w => w.Id == g.Id && w.Who.Count == 0)).ToList();

    // Someone goes to a place of a group; who was there goes out, and the one who comes leaves the group they were in. A group beyond the last is a new one
    internal static List<MentorSet> Put(List<MentorSet> all, int group, int place, string man, string id)
    {
        var o = Copied(all); if (man == "" || group < 0 || place < 0 || place >= Size || group < o.Count && o[group].Who.Contains(man)) return o;
        if (group >= o.Count) { group = o.Count; o.Add(new MentorSet { Id = id, Name = Free(o) }); }
        for (int i = 0; i < o.Count; i++) if (i != group) o[i].Who.Remove(man);
        var who = o[group].Who; if (place < who.Count) who[place] = man; else who.Add(man); return Filled(o, all);
    }
    internal static List<MentorSet> Out(List<MentorSet> all, int group, int place) { var o = Copied(all); if (group >= 0 && group < o.Count && place >= 0 && place < o[group].Who.Count) o[group].Who.RemoveAt(place); return Filled(o, all); }
    internal static List<MentorSet> Drop(List<MentorSet> all, string id) => Copied(all).Where(g => g.Id != id).ToList();

    // A group made by hand is one thing to take back, not one for each player (run of 0.58.4). Goes: this press belongs to the group that was being made; Group: the one that is being made now
    internal static (string Group, bool Goes) Making(List<MentorSet> was, List<MentorSet> wants, string making)
    {
        foreach (var g in wants)
        {
            var old = was.Find(w => w.Id == g.Id); int n = old?.Who.Count ?? 0; if (g.Who.Count < Math.Max(1, n) || old != null && old.Who.SequenceEqual(g.Who)) continue;
            bool goes = making == g.Id && n is > 0 and < Size; return (goes || n == 0 ? g.Id : "", goes);
        }
        return ("", false);
    }

    // FM's own name for a group, with the first number that is free
    private const string Word = "Mentoring Group ";
    private static string Free(List<MentorSet> all) { for (int n = 1; ; n++) if (all.All(g => g.Name != Word + n)) return Word + n; }
    internal static string Short(string name, int row) => name == "" ? $"Group {row + 1}" : name.StartsWith(Word, StringComparison.Ordinal) ? name.Substring(10) : name;

    // The same groups: who is with whom, and how many are empty, not in what order or under what number
    internal static bool Same(List<MentorSet> a, List<MentorSet> b) { static string Said(List<MentorSet> l) => string.Join("\n", l.Select(g => string.Join("\t", g.Who.OrderBy(s => s, StringComparer.Ordinal))).OrderBy(s => s, StringComparer.Ordinal)); return Said(a) == Said(b); }

    // FM only takes a group of three: its own editor can't be confirmed with fewer (0.55.0: a group with one player was refused three times, and each try left an empty group behind). So a
    // group that isn't full yet is only on the page, and this is what FM is to have: the full ones, and what it has of others as it is. One that was full in FM and isn't any more goes there
    internal static bool Full(MentorSet g) => g.Who.Count == Size;
    internal static List<MentorSet> ForFm(List<MentorSet> has, List<MentorSet> wants) => wants.Select(w => Full(w) ? w.Copy() : has.Find(h => h.Id == w.Id && !Full(h))?.Copy()).Where(g => g != null).ToList();
    // What of it stays on the page alone
    internal static List<MentorSet> Drafts(List<MentorSet> has, List<MentorSet> wants) => wants.Where(w => !Full(w) && w.Who.Count > 0 && !has.Any(h => h.Id == w.Id && Same(new() { h }, new() { w }))).Select(w => w.Copy()).ToList();
    // FM's groups with those on the page: whoever FM has in a full group is in no other, and every group keeps its row
    internal static List<MentorSet> With(List<MentorSet> has, List<MentorSet> drafts, List<string> order)
    {
        var o = Copied(has); var taken = has.SelectMany(g => g.Who).ToHashSet();
        foreach (var d in drafts)
        {
            var who = d.Who.Where(s => !taken.Contains(s) || has.Any(h => h.Id == d.Id && h.Who.Contains(s))).ToList(); if (who.Count == 0) continue;
            if (o.Find(g => g.Id == d.Id) is { } on) { if (!Full(on)) on.Who = who; } else o.Add(new MentorSet { Id = d.Id, Name = d.Name, Who = who }); taken.UnionWith(who);
        }
        int At(string id) { int i = order?.IndexOf(id) ?? -1; return i < 0 ? int.MaxValue : i; } return o.OrderBy(g => At(g.Id)).ToList();
    }

    // What FM is told (wants: from ForFm): first the groups that go, then those that change, then the new ones. Where someone goes from one full group to another, the one they leave is made anew
    internal static List<Step> Steps(List<MentorSet> has, List<MentorSet> wants)
    {
        var drop = new List<Step>(); var set = new List<Step>(); var make = new List<Step>(); static bool One(List<string> a, List<string> b) => a.Count == b.Count && a.All(b.Contains);
        foreach (var g in has)
        {
            if (wants.Find(w => w.Id == g.Id) is not { } w) { drop.Add(new(Do.Drop, g)); continue; } if (One(g.Who, w.Who)) continue;
            if (g.Who.Except(w.Who).Any(s => wants.Any(q => q.Id != w.Id && q.Who.Contains(s)))) { drop.Add(new(Do.Drop, g)); make.Add(new(Do.Make, w)); } else set.Add(new(Do.Set, w));
        }
        foreach (var w in wants) if (has.All(g => g.Id != w.Id)) make.Add(new(Do.Make, w)); return drop.Concat(set).Concat(make).ToList();
    }

    // The page's groups as they are wanted, while FM is being told
    internal static List<TrainGroup> As(List<MentorSet> wants, TrainFacts f) => wants.Select(w =>
    {
        var g = new TrainGroup { Id = w.Id, Name = w.Name }; if (f.Groups.Find(q => q.Id == w.Id) is { } was) { g.Src = was.Src; g.IdValue = was.IdValue; }
        var who = Ordered(f, w.Who); for (int i = 0; i < who.Count && i < Size; i++) { g.Ids[i] = who[i]; if (f.Kin.TryGetValue(who[i], out var m)) g.Who[i] = m.P; }
        g.Draft = w.Who.Count is > 0 and < Size && (f.Groups.Find(q => q.Id == w.Id) is not { Draft: false } on || !on.Ids.Where(s => s != "").OrderBy(s => s).SequenceEqual(w.Who.OrderBy(s => s))); return g;
    }).ToList();

    // "3:2": the place that is being chosen for; null where there is none such
    internal static (int Group, int Place)? At(string place) { var q = (place ?? "").Split(':'); return q.Length == 2 && int.TryParse(q[0], out int g) && int.TryParse(q[1], out int p) && g >= 0 && p is >= 0 and < Size ? (g, p) : null; }
    internal static List<string> Others(TrainFacts f, string place) => At(place) is not { } at || at.Group >= f.Groups.Count ? new() : f.Groups[at.Group].Ids.Where((s, i) => s != "" && i != at.Place).ToList();
    internal static string Key(List<string> others) => string.Join("\t", others);
    // After a choice: the next empty place of the same group, so that three presses on players make a group
    internal static string Next(List<MentorSet> all, int group) => group >= 0 && group < all.Count && all[group].Who.Count < Size ? $"{group}:{all[group].Who.Count}" : "";

    // Where someone stands in the squad: 3 team leader, 2 highly influential, 1 influential, 0 the others. By FM's word, and by its number where that is in another language
    internal static int Tier(string standing, int weight) => standing switch { "Team Leader" => 3, "Highly Influential Player" or "Highly Influential" => 2, "Influential Player" or "Influential" => 1, "Others" or "Other" => 0, _ => Math.Clamp(weight, 0, 3) };
    // A colour for each, none of them one of those for how much influence there is (TrainingRule.PullInk)
    internal static uint TierInk(int tier) => tier switch { 3 => 0xC9A0FF, 2 => 0xFF9CC2, 1 => 0x63D2DC, _ => Olr.Soft };
    internal static string TierWord(string standing) => standing.EndsWith(" Player", StringComparison.Ordinal) ? standing.Substring(0, standing.Length - 7) : standing;

    internal static int Sway(TrainFacts f, string from, string on) => f.Sway.TryGetValue((from, on), out int k) ? k : -1;

    // Does FM say how much two players would influence each other who are in no group together? Its page only ever asks within a group. Where every answer is none or missing it is taken as not
    // said, and the list shows each one's standing in the squad instead
    internal static bool Told(TrainFacts f, IEnumerable<string> men, List<string> others) => others.Count > 0 && men.Any(m => others.Any(o => !Together(f, m, o) && (Sway(f, m, o) > 0 || Sway(f, o, m) > 0)));
    private static bool Together(TrainFacts f, string a, string b) => f.Groups.Any(g => g.Ids.Contains(a) && g.Ids.Contains(b));

    internal static TrainGroup Group(TrainFacts f, string man) => f.Groups.Find(g => g.Ids.Contains(man));

    // What a personality is worth as an example to others. FM says no more than the word; which of them are good ones is our reading (the ones with much or little determination and
    // professionalism in them), and a word that isn't here counts as neither
    private static readonly HashSet<string> Best = Words("Model Citizen,Model Professional,Professional,Perfectionist,Resolute,Iron Willed,Driven,Born Leader,Charismatic Leader,Leader,Determined,Resilient,Spirited"),
        Good = Words("Fairly Professional,Fairly Determined,Fairly Ambitious,Ambitious,Very Ambitious,Fairly Loyal,Loyal,Very Loyal,Devoted,Sporting,Fairly Sporting,Honest,Jovial,Light-Hearted"),
        Poor = Words("Slack,Casual,Temperamental,Unambitious,Easily Discouraged,Low Determination,Low Self-Belief,Spineless,Fickle,Unsporting");
    private static HashSet<string> Words(string s) => new(s.Split(','), StringComparer.OrdinalIgnoreCase);
    internal static double Example(string nature) => Best.Contains(nature) ? 1 : Good.Contains(nature) ? 0.75 : Poor.Contains(nature) ? -0.5 : 0.5;

    // How well someone fits a group: what they would pass on to the others, and the others to them, each by how much it is and by whose example it is. With nobody in the group yet: who would
    // lead one. Whoever would have to leave a full group for it comes a little later
    internal static double Fit(TrainFacts f, string man, List<string> others)
    {
        double Of(string id) => Example(f.Kin.TryGetValue(id, out var k) ? k.Nature : ""); int weight = f.Kin.TryGetValue(man, out var m) ? m.Weight : 0;
        double d = others.Sum(o => Math.Max(0, Sway(f, man, o)) * Of(man) + Math.Max(0, Sway(f, o, man)) * Of(o)); if (others.Count == 0) d = weight + Of(man); else d += 0.1 * weight * Of(man);
        return Group(f, man)?.Ids.All(s => s != "") == true ? d - 2 : d;
    }

    // In a group the one with the most influence on the others stands first
    internal static List<string> Ordered(TrainFacts f, IEnumerable<string> who)
    {
        var all = who.Where(s => s != "").ToList(); int On(string a) => all.Sum(b => a == b ? 0 : Math.Max(0, Sway(f, a, b))); int By(string a) => all.Sum(b => a == b ? 0 : Math.Max(0, Sway(f, b, a)));
        return all.OrderByDescending(On).ThenBy(By).ThenByDescending(s => f.Kin.TryGetValue(s, out var k) ? k.Weight : 0).ToList();
    }
    // The same for the groups on the page, once more is known of them; true: someone stands elsewhere now
    internal static bool Order(TrainFacts f)
    {
        bool any = false; foreach (var g in f.Groups) { var now = Ordered(f, g.Ids); if (now.SequenceEqual(g.Ids.Where(s => s != ""))) continue; any = true; var who = now.Select(s => g.Who[Array.IndexOf(g.Ids, s)]).ToList(); for (int i = 0; i < Size; i++) { g.Ids[i] = i < now.Count ? now[i] : ""; g.Who[i] = i < now.Count ? who[i] : new Named(); } } return any;
    }

    // Which group's picture is open: one with two players at least, as there is nothing between fewer; -1: none
    internal static int Open(TrainFacts f, string id) { int i = id == "" ? -1 : f.Groups.FindIndex(g => g.Id == id); return i >= 0 && f.Groups[i].Ids.Count(s => s != "") > 1 ? i : -1; }

    // A player who is being replaced stays the one who is, wherever they stand in the group by now; "": they are no longer in it
    internal static string Follow(TrainFacts f, string place, string held)
    {
        if (held == "" || At(place) is not { } at || at.Group >= f.Groups.Count) return place; int k = Array.IndexOf(f.Groups[at.Group].Ids, held); return k < 0 ? "" : $"{at.Group}:{k}";
    }

    // Who can be chosen for a place: nobody who is in that group already; whoever fits it best first, by as much of it as is known yet
    internal static List<TrainMan> Choice(TrainFacts f, string place, string only)
    {
        if (At(place) is not { } at) return new(); var on = at.Group < f.Groups.Count ? f.Groups[at.Group] : null; var others = Others(f, place);
        var men = f.Men.Where(m => on?.Ids.Contains(m.Id) != true && (only != "free" || Group(f, m.Id) == null)).ToList();
        return men.OrderByDescending(m => Fit(f, m.Id, others)).ThenBy(m => Group(f, m.Id) == null ? 0 : 1).ToList();
    }
    internal static List<TrainMan> Shown(TrainFacts f, string only) => f.Men.Where(m => only switch { "free" => Group(f, m.Id) == null, "young" => m.Age <= Young, _ => true }).ToList();
}
