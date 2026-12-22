using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Outlier;

// The planned signings ("Add to Plan" on Targets, in magenta on Squad Planner): Outlier's own list, a few words a player, kept
// in BepInEx's config folder (outlier-plan.txt) for each manager and club. A line is made of parts with a tab between them.
internal static class PlanBook
{
    internal sealed class Entry
    {
        public string Id = "", Name = "", Club = "", Wage = "";
        public int Mask, Season;                    // Season: the first one with us
        public double Born = double.NaN;            // the year, near enough for an age in a season to come
        public int EndYear;                         // of the present contract

        public bool Same(Prospect p) => Id != "" && p.Id == Id || p.Known && p.P.Name == Name && (Id == "" || p.Id == "" || p.Id.StartsWith("n:") || Id.StartsWith("n:"));
    }

    private static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

    internal static string Line(string career, Entry e) => string.Join("\t", new[]
    {
        Clean(career), Clean(e.Id), Clean(e.Name), Clean(e.Club), Clean(e.Wage), e.Mask.ToString(CultureInfo.InvariantCulture), e.Season.ToString(CultureInfo.InvariantCulture),
        double.IsNaN(e.Born) ? "" : e.Born.ToString("0.#", CultureInfo.InvariantCulture), e.EndYear.ToString(CultureInfo.InvariantCulture),
    });

    // The entries of one career, and every other line as it was
    internal static (List<Entry> Mine, List<string> Others) Read(IEnumerable<string> lines, string career)
    {
        var mine = new List<Entry>(); var others = new List<string>();
        foreach (string l in lines ?? Enumerable.Empty<string>())
        {
            var c = l.Split('\t');
            if (c.Length < 9) continue;
            if (c[0] != Clean(career)) { others.Add(l); continue; }
            int N(int i) => int.TryParse(c[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
            var e = new Entry { Id = c[1], Name = c[2], Club = c[3], Wage = c[4], Mask = N(5), Season = N(6), EndYear = N(8) };
            if (double.TryParse(c[7], NumberStyles.Float, CultureInfo.InvariantCulture, out double b)) e.Born = b;
            if (e.Name != "" && Posn.Of(e.Mask) != null && !mine.Exists(o => o.Id == e.Id && o.Name == e.Name)) mine.Add(e);
        }
        return (mine, others);
    }

    internal static string Write(IEnumerable<string> others, string career, IEnumerable<Entry> mine)
    {
        var s = new StringBuilder();
        foreach (string l in others) s.Append(l).Append('\n');
        foreach (var e in mine) s.Append(Line(career, e)).Append('\n');
        return s.ToString();
    }
}
