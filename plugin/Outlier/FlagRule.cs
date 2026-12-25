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

    private static Row Of(string title, string lead, List<string> list, float wide, int lines)
    {
        if (lead == "" && list.Count == 0) return new Row(true, "", false, 1, true);
        float room = wide - Badge, beside = room - Sheet.Wide(title, TitleSize) - Gap;
        var a = beside < 60 ? (Text: "", Whole: false) : Say(lead, list, beside, lines);
        if (a.Whole || lines < 2) return new Row(true, a.Text, false, a.Text == "" ? 1 : ReportPlan.Lines(a.Text, Size, beside), a.Whole);
        var b = Say(lead, list, room, lines - 1);
        if (b.Text != "" && (b.Whole || b.Text.Length > a.Text.Length)) return new Row(true, b.Text, true, 1 + ReportPlan.Lines(b.Text, Size, room), b.Whole);
        return new Row(true, a.Text, false, a.Text == "" ? 1 : ReportPlan.Lines(a.Text, Size, beside), a.Whole);
    }

    // Cols: 1, each on a row of its own; 2, two beside each other, titles only; 0, more than have room for words: the badges side by side
    internal static (int Cols, List<Row> Rows) Lay(List<(string Title, string Reason)> all, float wide, float high)
    {
        int n = all.Count, lines = Math.Max(1, (int)Math.Floor((high + 1) / RowH));
        if (n == 0) return (1, new());
        if (n > lines)
        {
            float half = wide / 2;
            bool two = (n + 1) / 2 <= lines && all.All(q => Sheet.Wide(ProConRule.Plain(q.Title), TitleSize) <= half - Badge - 4);
            return (two ? 2 : 0, all.Select(q => { var (lead, list) = Parts(q.Title, q.Reason); return new Row(two, "", false, 1, two && lead == "" && list.Count == 0); }).ToList());
        }
        var parts = all.Select(q => (Title: ProConRule.Plain(q.Title), P: Parts(q.Title, q.Reason))).ToList();
        var rows = parts.Select(q => Of(q.Title, q.P.Lead, q.P.List, wide, 1)).ToList();
        // the lines that are left go to the first that says more with them
        for (int left = lines - n; left > 0;)
        {
            bool gave = false;
            for (int i = 0; i < n && left > 0 && !gave; i++)
            {
                if (rows[i].Whole) continue;
                for (int more = 1; more <= left && !gave; more++)
                {
                    var q = Of(parts[i].Title, parts[i].P.Lead, parts[i].P.List, wide, rows[i].Lines + more);
                    if (q.Text == rows[i].Text || !q.Whole && q.Text.Length <= rows[i].Text.Length) continue;
                    left -= q.Lines - rows[i].Lines; rows[i] = q; gave = true;
                }
            }
            if (!gave) break;
        }
        return (1, rows);
    }
}
