using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The rules of the Leagues menu on the recruitment data list (RecruitLeagues.cs draws it, LeagueBook.cs reads it), free of
// Unity and FM types so Outlier.Tests checks them: which leagues stand under which country and in what order, what the
// one-click picks take, how the countries share the columns, and how the choice is written down.
// The owner 23 Dec 03:22: "Need more/better selection options on this league drop-down"; 03:31: "Build it as drawn".
internal static class LeaguePick
{
    internal const int Most = 20;           // listed at once: about 4,000 players, put in order in 2 to 3 ms

    internal sealed class Entry
    {
        public string Key = "";             // what Outlier calls it: FM's name, with the country where two leagues share one
        public string Name = "", Nation = "", Continent = "";
        public double Rep = double.NaN;     // FM's reputation of it, of all the world's
        public int Place;                   // FM's own ranking of its continent's leagues, 1 the best; 0 not known
        public int At;                      // as FM lists them: a country's first division first
        public bool Ours;
        public object Tag;                  // FM's side of it
    }

    // ---- names -----------------------------------------------------------------------------------------------------------

    // Two leagues of one name ("Ligue 1", "Premier League") are told apart by their country; ours keeps its plain name, which
    // is what every other part of Outlier knows it by.
    internal static void Keys(List<Entry> all)
    {
        foreach (var g in all.GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase))
        {
            bool shared = g.Count() > 1;
            foreach (var e in g) e.Key = shared && !e.Ours && e.Nation != "" ? $"{e.Name} ({e.Nation})" : e.Name;
        }
        // still two of one name (one country's, or a country FM didn't name): the first stands for both
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in all.Where(e => e.Ours).Concat(all.Where(e => !e.Ours)).ToList()) if (!seen.Add(e.Key)) all.Remove(e);
    }

    // ---- order -----------------------------------------------------------------------------------------------------------

    // Whether FM said how strong they are: without it there is no top 5, top 10 or similar level
    internal static bool Ranked(IReadOnlyCollection<Entry> all) => all.Count > 0 && (ByRep(all) || all.Count(e => e.Place > 0) * 10 >= all.Count * 8);
    private static bool ByRep(IReadOnlyCollection<Entry> all) => all.Count(e => e.Rep > 0) * 10 >= all.Count * 8 && all.Where(e => e.Rep > 0).Select(e => e.Rep).Distinct().Count() > 1;

    // Strongest first. By reputation, which holds across continents; by FM's ranking within a continent where that is all there
    // is, our continent's before the others'. Not ranked: a country's in FM's order, the countries by name.
    internal static List<Entry> Strongest(IReadOnlyCollection<Entry> all)
    {
        if (ByRep(all)) return all.OrderByDescending(e => e.Rep > 0 ? e.Rep : -1).ThenBy(e => e.Place > 0 ? e.Place : int.MaxValue).ThenBy(e => e.At).ToList();
        string home = Home(all)?.Continent ?? "";
        if (Ranked(all)) return all.OrderBy(e => home != "" && e.Continent == home ? 0 : 1).ThenBy(e => e.Place > 0 ? e.Place : int.MaxValue).ThenBy(e => e.At).ToList();
        return all.OrderBy(e => e.Nation, StringComparer.OrdinalIgnoreCase).ThenBy(e => e.At).ToList();
    }

    private static Entry Home(IEnumerable<Entry> all) => all.FirstOrDefault(e => e.Ours);

    // Our country, then the one with the strongest league, and so on; those FM named no country for last
    internal static List<(string Nation, List<Entry> Leagues)> Countries(IReadOnlyCollection<Entry> all)
    {
        string ours = Home(all)?.Nation ?? "";
        return Strongest(all).GroupBy(e => e.Nation).Select((g, i) => (g.Key, Rank: g.Key == "" ? 2 : g.Key == ours ? 0 : 1, i, L: g.ToList()))
            .OrderBy(x => x.Rank).ThenBy(x => x.i).Select(x => (x.Key, x.L)).ToList();
    }

    // ---- the one-click picks ---------------------------------------------------------------------------------------------

    internal sealed record Quick(string Text, List<string> Keys, string Of);

    internal static List<Quick> Quicks(IReadOnlyCollection<Entry> all)
    {
        var l = new List<Quick>();
        var strong = Strongest(all);
        var home = Home(all);
        void Add(string text, IEnumerable<Entry> of)
        {
            var e = of.ToList();
            if (e.Count > 0) l.Add(new(text, e.Select(x => x.Key).ToList(), string.Join(", ", e.Select(x => x.Name))));
        }
        if (home != null)
        {
            Add("My league", new[] { home });
            if (home.Nation != "") Add("My country", strong.Where(e => e.Nation == home.Nation));
            if (Ranked(all))
            {
                var near = home.Continent == "" ? new List<Entry>() : strong.Where(e => e.Continent == home.Continent).ToList();
                if (near.Count > 1) Add(Whose(home.Continent) + " top 5", near.Take(5));
                if (near.Count > 5) Add(Whose(home.Continent) + " top 10", near.Take(10));
                Add("Similar level to mine", Similar(strong, home, 6));
            }
        }
        if (strong.Count > 1) Add(strong.Count > Most ? $"Strongest {Most}" : $"All {strong.Count}", ours(strong).Take(Most));
        return l;
        // ours is one of the twenty, wherever it stands
        IEnumerable<Entry> ours(List<Entry> s) => home == null || s.Count <= Most ? s : s.Where(e => e != home).Prepend(home);
    }

    private static string Whose(string continent) => continent + (continent.EndsWith('s') ? "\u2019" : "\u2019s");

    // The leagues nearest to ours: by reputation, else by the places between them in our continent
    private static IEnumerable<Entry> Similar(List<Entry> strong, Entry home, int n)
    {
        bool rep = ByRep(strong) && home.Rep > 0;
        if (!rep && home.Place <= 0) return Array.Empty<Entry>();
        double Far(Entry e) => rep ? Math.Abs(e.Rep - home.Rep) : Math.Abs(e.Place - home.Place);
        var near = strong.Where(e => e != home && (rep ? e.Rep > 0 : e.Place > 0 && e.Continent == home.Continent)).OrderBy(Far).Take(n).ToHashSet();
        return near.Count == 0 ? near : strong.Where(e => e == home || near.Contains(e));
    }

    // What is ticked after a pick, ours first. Our league stays as it was unless the pick is of it.
    internal static List<string> After(Quick q, IReadOnlyList<string> picked, string home) => Limit(q.Keys, picked.Any(p => Same(p, home)) ? home : "", home);

    private static List<string> Limit(IEnumerable<string> keys, string keep, string home)
    {
        var l = new List<string>();
        foreach (var k in keys.OrderBy(k => Same(k, home) ? 0 : 1).Prepend(keep)) if (k != "" && l.Count < Most && !l.Exists(x => Same(x, k))) l.Add(k);
        return l;
    }

    // Lit: the ticks are what it takes. Ours, ticked beside another pick, doesn't put that out.
    internal static bool Lit(Quick q, IReadOnlyCollection<string> picked, string home)
    {
        var a = new HashSet<string>(q.Keys, StringComparer.OrdinalIgnoreCase);
        var b = new HashSet<string>(picked, StringComparer.OrdinalIgnoreCase);
        if (!a.Contains(home)) b.Remove(home);
        return a.Count > 0 && a.SetEquals(b);
    }

    // A click on a country: all of its leagues, as far as the limit goes; or none of them, when all that can be are ticked
    internal static List<string> Country(IReadOnlyList<Entry> leagues, IReadOnlyList<string> picked, Func<string, bool> able)
    {
        bool On(string k) => picked.Any(p => Same(p, k));
        var can = leagues.Where(e => On(e.Key) || able(e.Key)).ToList();
        if (can.Count > 0 && can.All(e => On(e.Key))) return picked.Where(p => !can.Exists(e => Same(e.Key, p))).ToList();
        return picked.Concat(can.Where(e => !On(e.Key)).Select(e => e.Key)).Take(Math.Max(Most, picked.Count)).ToList();
    }

    internal static string CountryWords(int leagues, bool all) => (all ? "untick" : "tick") + leagues switch { 1 => "", 2 => " both", _ => $" all {leagues}" };

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // ---- words -----------------------------------------------------------------------------------------------------------

    // The closed button: "Eredivisie +4". fits: whether a text goes into it; a name with a number after it is never cut short
    internal static string Closed(IReadOnlyList<string> picked, Func<string, bool> fits)
    {
        if (picked.Count == 0) return "None";
        if (picked.Count == 1) return picked[0];
        string s = $"{picked[0]} +{picked.Count - 1}";
        return fits == null || fits(s) ? s : $"{picked.Count} leagues";
    }

    internal static string Count(int leagues, int players, bool waiting) => $"{leagues} of {Most} \u00b7 {players} {(players == 1 ? "player" : "players")}{(waiting ? " so far" : "")}";

    // Which are being read, in a line that has other things to say
    internal static string Reading(IReadOnlyList<string> names) => names.Count switch { 0 => "", <= 2 => "reading " + string.Join(" and ", names) + "\u2026", _ => $"reading {names[0]} and {names.Count - 1} more leagues\u2026" };

    // ---- kept between sessions -------------------------------------------------------------------------------------------

    private const string Own = "(own league)";
    internal static string Keep(IEnumerable<string> picked, string home) => string.Join("; ", picked.Select(p => Same(p, home) ? Own : p.Replace(';', ',').Trim()).Where(p => p != ""));

    // ours: whether our league is ticked. Never written: ours alone
    internal static List<string> Kept(string s, out bool ours)
    {
        var l = (s ?? "").Split(';').Select(x => x.Trim()).Where(x => x != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        ours = l.RemoveAll(x => Same(x, Own)) > 0 || l.Count == 0;
        return l.Take(Most - (ours ? 1 : 0)).ToList();
    }

    // ---- columns ---------------------------------------------------------------------------------------------------------

    // Which column each country stands in: they follow one another down the first, then the second, each whole, with the
    // tallest column as low as it can be. Later columns may be left empty.
    internal static int[] Share(IReadOnlyList<float> heights, int columns)
    {
        var at = new int[heights.Count];
        if (heights.Count == 0) return at;
        float lo = heights.Max(), hi = heights.Sum();
        while (hi - lo > 0.5f) { float mid = (lo + hi) / 2; if (Fits(mid, null)) hi = mid; else lo = mid; }
        Fits(hi, at);
        return at;

        bool Fits(float most, int[] into)
        {
            int c = 0;
            float sum = 0;
            for (int i = 0; i < heights.Count; i++)
            {
                if (sum > 0 && sum + heights[i] > most + 0.01f) { c++; sum = 0; }
                if (c >= columns) return false;
                sum += heights[i];
                if (into != null) into[i] = c;
            }
            return true;
        }
    }
}
