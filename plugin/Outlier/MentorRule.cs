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
    internal const int Most = 5, Size = 3, Young = 21;      // FM has five groups, each of three

    internal enum Do { Drop, Set, Make }
    internal sealed record Step(Do What, MentorSet To);

    internal static List<MentorSet> Of(TrainFacts f) => f.Groups.Select(g => new MentorSet { Id = g.Id, Name = g.Name, Who = g.Ids.Where(s => s != "").ToList() }).ToList();
    private static List<MentorSet> Copied(List<MentorSet> all) => all.Select(g => g.Copy()).ToList();
    private static List<MentorSet> Filled(List<MentorSet> all) => all.Where(g => g.Who.Count > 0).ToList();

    // Someone goes to a place of a group; who was there goes out, and the one who comes leaves the group they were in. A group beyond the last is a new one
    internal static List<MentorSet> Put(List<MentorSet> all, int group, int place, string man, string id)
    {
        var o = Copied(all); if (man == "" || group < 0 || place < 0 || place >= Size || group < o.Count && o[group].Who.Contains(man)) return o;
        if (group >= o.Count) { if (o.Count >= Most) return o; group = o.Count; o.Add(new MentorSet { Id = id, Name = Free(o) }); }
        for (int i = 0; i < o.Count; i++) if (i != group) o[i].Who.Remove(man);
        var who = o[group].Who; if (place < who.Count) who[place] = man; else who.Add(man); return Filled(o);
    }
    internal static List<MentorSet> Out(List<MentorSet> all, int group, int place) { var o = Copied(all); if (group >= 0 && group < o.Count && place >= 0 && place < o[group].Who.Count) o[group].Who.RemoveAt(place); return Filled(o); }
    internal static List<MentorSet> Drop(List<MentorSet> all, string id) => Copied(all).Where(g => g.Id != id).ToList();

    // FM's own name for a group, with the first number that is free
    private const string Word = "Mentoring Group ";
    private static string Free(List<MentorSet> all) { for (int n = 1; ; n++) if (all.All(g => g.Name != Word + n)) return Word + n; }
    internal static string Short(string name, int row) => name == "" ? $"Group {row + 1}" : name.StartsWith(Word, StringComparison.Ordinal) ? name.Substring(10) : name;

    // The same groups: who is with whom, not in what order or under what number
    internal static bool Same(List<MentorSet> a, List<MentorSet> b) { static string Said(List<MentorSet> l) => string.Join("\n", l.Where(g => g.Who.Count > 0).Select(g => string.Join("\t", g.Who.OrderBy(s => s, StringComparer.Ordinal))).OrderBy(s => s, StringComparer.Ordinal)); return Said(a) == Said(b); }

    // What FM is told: first the groups that go, then those someone leaves, then those someone comes to, then the new ones
    internal static List<Step> Steps(List<MentorSet> has, List<MentorSet> wants)
    {
        var o = new List<Step>(); var late = new List<Step>(); static bool One(List<string> a, List<string> b) => a.Count == b.Count && a.All(b.Contains);
        foreach (var g in has) if (wants.Find(w => w.Id == g.Id) is not { Who.Count: > 0 }) o.Add(new(Do.Drop, g));
        foreach (var g in has)
        {
            if (wants.Find(w => w.Id == g.Id) is not { Who.Count: > 0 } w || One(g.Who, w.Who)) continue; var stay = g.Who.Where(w.Who.Contains).ToList();
            // one leaves and another comes: in two steps only where the one who leaves goes to another group, which has to find them free
            bool taken = g.Who.Except(w.Who).Any(s => wants.Any(q => q.Id != w.Id && q.Who.Contains(s))), comes = w.Who.Count > stay.Count;
            if (!comes) o.Add(new(Do.Set, w)); else { if (taken) o.Add(new(Do.Set, new MentorSet { Id = w.Id, Name = w.Name, Who = stay })); late.Add(new(Do.Set, w)); }
        }
        o.AddRange(late); foreach (var w in wants) if (w.Who.Count > 0 && has.All(g => g.Id != w.Id)) o.Add(new(Do.Make, w)); return o;
    }

    // The page's groups as they are wanted, while FM is being told
    internal static List<TrainGroup> As(List<MentorSet> wants, TrainFacts f) => wants.Select(w =>
    {
        var g = new TrainGroup { Id = w.Id, Name = w.Name }; if (f.Groups.Find(q => q.Id == w.Id) is { } was) { g.Src = was.Src; g.IdValue = was.IdValue; }
        for (int i = 0; i < w.Who.Count && i < Size; i++) { g.Ids[i] = w.Who[i]; if (f.Kin.TryGetValue(w.Who[i], out var m)) g.Who[i] = m.P; } return g;
    }).ToList();

    // "3:2": the place that is being chosen for; null where there is none such
    internal static (int Group, int Place)? At(string place) { var q = (place ?? "").Split(':'); return q.Length == 2 && int.TryParse(q[0], out int g) && int.TryParse(q[1], out int p) && g is >= 0 and < Most && p is >= 0 and < Size ? (g, p) : null; }
    internal static List<string> Others(TrainFacts f, string place) => At(place) is not { } at || at.Group >= f.Groups.Count ? new() : f.Groups[at.Group].Ids.Where((s, i) => s != "" && i != at.Place).ToList();
    internal static string Key(List<string> others) => string.Join("\t", others);
    // After a choice: the next empty place of the same group, so that three presses on players make a group
    internal static string Next(List<MentorSet> all, int group) => group >= 0 && group < all.Count && all[group].Who.Count < Size ? $"{group}:{all[group].Who.Count}" : "";

    internal static int Sway(TrainFacts f, string from, string on) => f.Sway.TryGetValue((from, on), out int k) ? k : -1;

    // Does FM say how much two players would influence each other who are in no group together? Its page only ever asks within a group. Where every answer is none or missing it is taken as not
    // said, and the list shows each one's standing in the squad instead
    internal static bool Told(TrainFacts f, IEnumerable<string> men, List<string> others) => others.Count > 0 && men.Any(m => others.Any(o => !Together(f, m, o) && (Sway(f, m, o) > 0 || Sway(f, o, m) > 0)));
    private static bool Together(TrainFacts f, string a, string b) => f.Groups.Any(g => g.Ids.Contains(a) && g.Ids.Contains(b));

    internal static TrainGroup Group(TrainFacts f, string man) => f.Groups.Find(g => g.Ids.Contains(man));

    // Who can be chosen for a place: nobody who is in that group already; the most influence on the others first, then whoever is free
    internal static List<TrainMan> Choice(TrainFacts f, string place, string only, bool sorted)
    {
        if (At(place) is not { } at) return new(); var on = at.Group < f.Groups.Count ? f.Groups[at.Group] : null; var others = Others(f, place);
        var men = f.Men.Where(m => on?.Ids.Contains(m.Id) != true && (only != "free" || Group(f, m.Id) == null)).ToList(); if (!sorted) return men;
        return men.OrderByDescending(m => others.Sum(o => Math.Max(0, Sway(f, m.Id, o)))).ThenByDescending(m => f.Kin.TryGetValue(m.Id, out var k) ? k.Weight : 0).ThenBy(m => Group(f, m.Id) == null ? 0 : 1).ToList();
    }
    internal static List<TrainMan> Shown(TrainFacts f, string only) => f.Men.Where(m => only switch { "free" => Group(f, m.Id) == null, "young" => m.Age <= Young, _ => true }).ToList();
}
