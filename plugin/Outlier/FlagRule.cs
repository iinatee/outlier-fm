using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Outlier;

// What the badges under Coach Report say beside themselves (Nathan 25 Dec 2026 16:05: "Can the info icons under coach report be expanded -
// where there is space"): FM's title for each, and its reason in as few words as say it, laid out for the room the card has left. Worked
// out here without the game; FlagRows.cs puts it on the page.
internal static class FlagRule
{
    internal const float RowH = 20, Size = 13, TitleSize = 14, Badge = 44, Gap = 8;      // Badge: FM's own with the space after it
    internal const float Between = 3, Most = 6;          // the space between two badges, at the least and at the most (Nathan 25 Dec: "The icons shouldn't touch")

    // Text: what stands beside the title, "" for nothing. Under: below the title, across the row. Lines: of the whole row. Whole: nothing FM
    // says is left out; otherwise the hint under the mouse has it
    internal readonly record struct Row(bool Title, string Text, bool Under, int Lines, bool Whole);

    private static readonly Regex Item = new(@"^\(\s*(?:([^()]*?)\s+[-\u2013]\s+)?(.+?)\s*\)$");
    private static readonly char[] Ends = { '.', ' ', ':' };

    private static List<string> Lines_(string s) => (s ?? "").Replace("\r", "").Split('\n').Select(ProConRule.Plain).Where(l => l != "").ToList();
    // the reason as a sentence, for the hint
    internal static string Whole(string reason) => string.Join("\n", Lines_(reason));

    // FM's reason in parts: words before a list, and the list ("Wanted by:", "(Transfer - Rennes)", "(Transfer - Benfica)"). What only says the title
    // again goes, and so does "Transfer", which a club that wants somebody mostly means; a loan is said
    internal static (string Lead, List<string> List) Parts(string title, string reason)
    {
        var lead = new List<string>(); var list = new List<string>(); title = ProConRule.Plain(title);
        foreach (string l in Lines_(reason))
        {
            var m = Item.Match(l);
            if (!m.Success) { lead.Add(l); continue; }
            string kind = m.Groups[1].Value, name = m.Groups[2].Value;
            list.Add(kind == "" || kind.Equals("Transfer", StringComparison.OrdinalIgnoreCase) ? name : $"{name} ({kind.ToLowerInvariant()})");
        }
        string says = string.Join(" ", lead).Trim(Ends);
        if (title != "" && says.StartsWith(title, StringComparison.OrdinalIgnoreCase))
        {
            string rest = says.Substring(title.Length);
            if (rest == "" || !char.IsLetterOrDigit(rest[0])) says = rest.Trim(' ', '-', '\u2013', ':', '.', ',');
        }
        if (list.Count > 0 && Regex.IsMatch(says, "^(by|from)$", RegexOptions.IgnoreCase)) says = "";
        if (says.Length > 1 && char.IsUpper(says[0]) == false) says = char.ToUpperInvariant(says[0]) + says.Substring(1);
        return (says, list.Distinct().ToList());
    }

    // whether the reason only says the title again ("Language Course": "Is taking a language course")
    private static readonly HashSet<string> Small = new(StringComparer.OrdinalIgnoreCase) { "a", "an", "the", "this", "player", "he", "she", "they", "is", "are", "has", "have", "been", "be", "for", "on", "to", "in", "taking", "needs", "wants", "currently" };
    internal static bool Again(string title, string lead)
    {
        static IEnumerable<string> Of(string s) => Regex.Matches((s ?? "").ToLowerInvariant(), @"[\p{L}\p{N}]+").Select(m => m.Value);
        var said = Of(title).ToHashSet();
        return lead != "" && Of(lead).All(w => said.Contains(w) || Small.Contains(w));
    }

    // an injury in as few words as there is room for: what and how long, then how long
    internal static string[] Injury(string what, string time)
    {
        what = Regex.Replace(ProConRule.Plain(what).Trim(Ends), "^(an?|the) ", "", RegexOptions.IgnoreCase); time = ProConRule.Plain(time).Trim(Ends);
        if (what.Length > 1) what = char.ToUpperInvariant(what[0]) + what.Substring(1);
        return new[] { what != "" && time != "" ? $"{what}, {time}" : "", time != "" ? "Out for " + time : what, time }.Where(q => q != "").ToArray();
    }

    // which of the places the mouse is on: where some lie over others, the one that begins last before it. -1: none
    internal static int At(IReadOnlyList<(float X, float Y, float Right, float Bottom)> all, float x, float y)
    {
        int at = -1;
        for (int i = 0; i < all.Count; i++)
            if (x >= all[i].X && x < all[i].Right && y >= all[i].Y && y < all[i].Bottom && (at < 0 || all[i].X > all[at].X)) at = i;
        return at;
    }

    // how many lines there are for n badges in so many rows, and the space between those rows
    private static int Lines(float high, int rows) => Math.Max(1, (int)Math.Floor((high + 1 - Between * Math.Max(0, rows - 1)) / RowH));
    internal static float Space(float high, int rows, int lines) => rows < 2 ? 0 : Math.Clamp((float)Math.Floor((high - lines * RowH) / (rows - 1)), Between, Most);

    // as much of the list as goes into so many lines
    private static (string Text, bool Whole) Say(string lead, List<string> list, float wide, int lines)
    {
        bool Fits(string s) => ReportPlan.Lines(s, Size, wide) <= lines && s.Split(' ').All(q => Sheet.Wide(q, Size) <= wide);
        string head = lead == "" ? "" : list.Count > 0 ? lead + ": " : lead;
        if (list.Count == 0) return Fits(head) ? (head, true) : ("", false);
        for (int n = list.Count; n > 0; n--)
        {
            string s = head + string.Join(", ", list.Take(n)) + (n < list.Count ? $" and {list.Count - n} more" : "");
            if (Fits(s)) return (s, n == list.Count);
        }
        string few = list.Count == 1 ? "1 club" : $"{list.Count} clubs";
        return Fits(few) ? (few, false) : ("", false);
    }

    // brief: other words for the reason, the best first, each said whole or not at all
    private static Row Of(string title, string lead, List<string> list, string[] brief, float wide, int lines)
    {
        if (brief is { Length: > 0 })
        {
            Row last = default;
            foreach (string s in brief) { last = Of(title, s, new(), null, wide, lines); if (last.Text != "") return last with { Whole = s == brief[0] }; }
            return last;
        }
        if (lead == "" && list.Count == 0) return new Row(true, "", false, 1, true);
        float room = wide - Badge, beside = room - Sheet.Wide(title, TitleSize) - Gap;
        var a = beside < 60 ? (Text: "", Whole: false) : Say(lead, list, beside, lines);
        if (a.Whole || lines < 2) return new Row(true, a.Text, false, a.Text == "" ? 1 : ReportPlan.Lines(a.Text, Size, beside), a.Whole);
        var b = Say(lead, list, room, lines - 1);
        if (b.Text != "" && (b.Whole || b.Text.Length > a.Text.Length)) return new Row(true, b.Text, true, 1 + ReportPlan.Lines(b.Text, Size, room), b.Whole);
        return new Row(true, a.Text, false, a.Text == "" ? 1 : ReportPlan.Lines(a.Text, Size, beside), a.Whole);
    }

    // Cols: 1, each on a row of its own; 2, two beside each other, titles only; 0, more than have room for words: the badges side by side
    internal static (int Cols, List<Row> Rows) Lay(List<(string Title, string Reason)> all, float wide, float high) => Lay(all.Select(q => (q.Title, q.Reason, (string[])null)).ToList(), wide, high);
    internal static (int Cols, List<Row> Rows) Lay(List<(string Title, string Reason, string[] Brief)> all, float wide, float high)
    {
        int n = all.Count, lines = Lines(high, n);
        if (n == 0) return (1, new());
        if (n > lines)
        {
            float half = wide / 2;
            bool two = (n + 1) / 2 <= Lines(high, (n + 1) / 2) && all.All(q => Sheet.Wide(ProConRule.Plain(q.Title), TitleSize) <= half - Badge - 4);
            return (two ? 2 : 0, all.Select(q => { var (lead, list) = Parts(q.Title, q.Reason); return new Row(two, "", false, 1, two && lead == "" && list.Count == 0); }).ToList());
        }
        var parts = all.Select(q => (Title: ProConRule.Plain(q.Title), P: Parts(q.Title, q.Reason), q.Brief)).ToList();
        var rows = parts.Select(q => Of(q.Title, q.P.Lead, q.P.List, q.Brief, wide, 1)).ToList();
        // the lines that are left go to the first that says more with them, and only then to one that says its title again
        bool Same(int i) => parts[i].P.List.Count == 0 && !(parts[i].Brief is { Length: > 0 }) && Again(parts[i].Title, parts[i].P.Lead);
        int left = lines - n;
        foreach (bool again in new[] { false, true }) while (left > 0)
        {
            bool gave = false;
            for (int i = 0; i < n && left > 0 && !gave; i++)
            {
                if (rows[i].Whole || Same(i) != again) continue;
                for (int more = 1; more <= left && !gave; more++)
                {
                    var q = Of(parts[i].Title, parts[i].P.Lead, parts[i].P.List, parts[i].Brief, wide, rows[i].Lines + more);
                    if (q.Text == rows[i].Text || !q.Whole && q.Text.Length <= rows[i].Text.Length) continue;
                    left -= q.Lines - rows[i].Lines; rows[i] = q; gave = true;
                }
            }
            if (!gave) break;
        }
        return (1, rows);
    }
}
