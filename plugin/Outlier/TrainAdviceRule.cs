using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What could be better in a week of training, each with the one change that mends it (owner, on 0.55.0 and 0.56.0: the Advice panel had no real suggestion in it). FM has lines of its own for a
// week (ProjectedTacticalUnderstandingAdvice) but gave none at all in 0.56.0; these are OUR reading of the week and of FM's scores, and say so where they are pointed at. No FM types
internal static class TrainAdviceRule
{
    internal const int Most = 4;
    private sealed record At(TrainDay Day, TrainSlot Slot, int No) { public string Place => $"{Day.Key}:{Slot.Index}"; }

    internal static List<TrainAdvice> Of(TrainFacts f, TrainWeek week)
    {
        // on the last days of a week there is nothing left of it to change: the next one then
        bool later = false; if (week is { Now: true } && !week.Days.Any(d => d.Slots.Any(s => TrainingRule.Free(d, s) && TrainingRule.KindOf(s.Type) != TrainingRule.Kind.Rest)) && f.Weeks.Find(w => w.Key.CompareTo(week.Key) > 0) is { Edit: true } on) { week = on; later = true; }
        var o = new List<TrainAdvice>(); if (week == null || week.Days.Length == 0 || week.Days.All(d => d.Past) || !week.Days.All(d => d.In)) return o;
        var areas = f.Tactic.Areas; var weak = TrainingRule.Weak(areas); var all = f.Kinds.SelectMany(k => k.All).ToList(); var used = new HashSet<string>(); string when = later ? "next week" : week.Now ? "this week" : "in this week";
        var days = f.Weeks.SelectMany(w => w.Days).ToList(); int No(TrainDay d) => days.FindIndex(q => q.Key == d.Key); bool Plays(int i) => i >= 0 && i < days.Count && days[i].Slots.Any(s => s.Match);
        var free = week.Days.SelectMany(d => d.Slots.Where(s => TrainingRule.Free(d, s)).Select(s => new At(d, s, No(d)))).ToList();
        bool Recovers(TrainSlot s) => Is(s, "recovery") || TrainingRule.KindOf(s.Type) == TrainingRule.Kind.Rest; static bool Is(TrainSlot s, string name) => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

        // what can make way: a session the week has more than once, then one of an area that is strong, then the more general ones. Never rest, recovery, what a weak area or a match needs
        double Cost(At a)
        {
            int t = a.Slot.Type, n = TrainingRule.Count(week, t); var kind = TrainingRule.KindOf(t); if (Recovers(a.Slot) || weak.Contains(t) || kind == TrainingRule.Kind.None || used.Contains(a.Place)) return 99; double c = Plays(a.No - 1) ? 2 : 0;
            return c + (kind == TrainingRule.Kind.Tactics && areas.Find(q => q.Type == t) is { } area ? TrainingRule.Blocks(area.Now.Hi) >= 7 ? 1 : 3 : kind switch { TrainingRule.Kind.Football => 2, TrainingRule.Kind.Extra => 2.5, TrainingRule.Kind.Physical => 4, _ => 99 }) - (n > 1 ? 1.5 : 0);
        }
        At Way(IEnumerable<At> of) => of.Where(a => Cost(a) < 50).OrderBy(Cost).ThenBy(a => a.No).FirstOrDefault();
        void Add(string why, string closes, int type, IEnumerable<At> of, string put = "")
        {
            var to = all.Find(s => s.Type == type); var at = to == null ? null : Way(of); if (at == null) { o.Add(new TrainAdvice { Text = why + closes, KindIn = true, Ours = true }); return; }
            used.Add(at.Place); o.Add(new TrainAdvice { Text = $"{why}{closes} {(put == "" ? "Put " + to.Name : put)} in place of {Day(at.Day)}'s {at.Slot.Name}.", KindIn = true, Ours = true, Act = $"take:{at.Place}:{type}" });
        }

        // 1: the weakest areas of the tactic that nothing in the week trains, then those FM sees falling
        foreach (var a in areas.Where(a => weak.Contains(a.Type) && TrainingRule.Count(week, a.Type) == 0).OrderBy(a => a.Now.Hi).Take(2))
            Add($"{a.Name} is {(a.Now.Hi <= areas.Where(q => q.Now.Known).Min(q => q.Now.Hi) + 0.01 ? "your weakest area" : "one of your weaker areas")} at {TrainingRule.Of10(a.Now)}", $" and isn't trained {when}.", a.Type, free, "Train it");
        if (!later) foreach (var a in areas.Where(a => a.Type >= 0 && !weak.Contains(a.Type) && a.Now.Known && a.Then.Known && TrainingRule.Blocks(a.Then.Hi) < TrainingRule.Blocks(a.Now.Hi) && TrainingRule.Count(week, a.Type) == 0).OrderBy(a => a.Then.Hi - a.Now.Hi).Take(1))
            Add($"{a.Name} is projected to fall from {TrainingRule.Blocks(a.Now.Hi)} to {TrainingRule.Of10(a.Then)}", $": it isn't trained {when}.", a.Type, free, "Train it");

        foreach (var d in week.Days)
        {
            int no = No(d); if (d.Past || Plays(no)) continue;
            // 2: work the day after a match with nothing to recover by
            var work = d.Slots.Where(s => s.Type >= 0 && !s.Match && TrainingRule.Offered(s.Type) && !Recovers(s)).ToList(); var here = free.Where(a => a.Day == d).ToList();
            if (Plays(no - 1) && work.Count > 0 && !d.Slots.Any(s => Is(s, "recovery")) && all.Find(s => s.Name.Equals("Recovery", StringComparison.OrdinalIgnoreCase)) is { } rec) Add($"{Day(d)} has no recovery", $" after the match on {Day(days[no - 1])}.", rec.Type, here.Count > 0 ? here : free.Take(0));
            // 3: heavy work the day before one
            else if (Plays(no + 1) && here.Find(a => a.Slot.Name.StartsWith("Heavy", StringComparison.OrdinalIgnoreCase) && !used.Contains(a.Place)) is { } heavy && all.Find(s => s.Name.StartsWith("Light", StringComparison.OrdinalIgnoreCase)) is { } light)
            { used.Add(heavy.Place); o.Add(new TrainAdvice { Text = $"{heavy.Slot.Name} on {Day(d)} leaves tired legs for the match on {Day(days[no + 1])}. Put {light.Name} in its place.", KindIn = true, Ours = true, Act = $"take:{heavy.Place}:{light.Type}" }); }
        }
        // 4: a match nothing gets the players ready for: the side of the game that is weaker in the tactic
        var next = week.Days.FirstOrDefault(d => !d.Past && Plays(No(d)));
        if (next != null && No(next) is var m && m >= 2 && !days[m - 1].Past && !Enumerable.Range(1, 3).Any(i => m - i >= 0 && days[m - i].Slots.Any(s => TrainingRule.KindOf(s.Type) == TrainingRule.Kind.Match)))
        {
            double Side(int from) => areas.Where(a => a.Type >= from && a.Type < from + 4 && a.Now.Known).Select(a => a.Now.Hi).DefaultIfEmpty(5).Average(); var opp = next.Slots.First(s => s.Match).Opp.Name;
            Add($"Nothing prepares the team for {opp}", $" on {Day(next)}.", Side(4) < Side(0) ? 104 : 102, free.Where(a => a.No < m && a.No >= m - 3 && !Plays(a.No)));
        }
        // nothing wanting: what the week does for the weakest area
        if (o.Count == 0 && areas.Where(a => a.Now.Known && a.Type >= 0).OrderBy(a => a.Now.Hi).FirstOrDefault() is { } low && TrainingRule.Count(week, low.Type) is > 0 and var n) o.Add(new TrainAdvice { Text = $"{low.Name}, your weakest area at {TrainingRule.Of10(low.Now)}, gets {TrainingRule.Sessions(n, true)} {when}.", KindIn = true, Good = true, Ours = true });
        return o.Take(Most).ToList();
    }

    // FM's lines and ours: what FM finds wanting, then ours, then what FM finds good. Where both speak of the same area ours stays, as it has the change that mends it
    internal static List<TrainAdvice> Together(List<TrainAdvice> fms, List<TrainAdvice> ours, List<TrainArea> areas)
    {
        bool Said(TrainAdvice a) => areas.Any(q => a.Text.Contains(q.Name, StringComparison.OrdinalIgnoreCase) && ours.Exists(s => s.Act != "" && s.Text.StartsWith(q.Name + " is ", StringComparison.Ordinal)));
        return fms.Where(a => !a.Good && !Said(a)).Concat(ours.Where(a => !a.Good)).Concat(fms.Concat(ours).Where(a => a.Good)).ToList();
    }
    private static string Day(TrainDay d) { try { return new DateTime(d.Date.Year, d.Date.Month, d.Date.Day).DayOfWeek.ToString(); } catch { return "that day"; } }
}
