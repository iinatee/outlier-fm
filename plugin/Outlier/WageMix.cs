using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.10.2 (WTS idea 17): where the wage bill goes by squad status, from FM's own Finances > Wages table (one row per player
// type: Star Player, Important Player ... Youngster, with players and total basic wage). FinanceWages.cs draws it. The
// types are put in five groups so the bar reads at a glance; each group's tip lists its types. No game types here (tests).
internal static class WageMix
{
    internal static readonly string[] Groups = { "Key players", "Rotation", "Back-ups", "Prospects", "Others" };

    // FM's player type -> group. Read as whole words (tags dropped, anything not a letter a space), as Loans.Level does.
    // Lower-case words of a name, tags and punctuation gone: "<b>Overall</b>" -> "overall".
    private static string Words(string s)
    {
        var sb = new System.Text.StringBuilder();
        bool tag = false, space = true;
        foreach (char ch in s ?? "")
        {
            if (ch == '<') { tag = true; continue; }
            if (tag) { if (ch == '>') tag = false; continue; }
            if (char.IsLetter(ch)) { sb.Append(char.ToLowerInvariant(ch)); space = false; }
            else if (!space) { sb.Append(' '); space = true; }
        }
        return sb.ToString().Trim();
    }

    internal static int GroupOf(string type)
    {
        if (string.IsNullOrEmpty(type)) return 4;
        var sb = new System.Text.StringBuilder(type.Length + 2);
        sb.Append(' ');
        bool tag = false, space = true;
        foreach (char ch in type)
        {
            if (ch == '<') { tag = true; continue; }
            if (tag) { if (ch == '>') tag = false; continue; }
            if (char.IsLetter(ch)) { sb.Append(char.ToLowerInvariant(ch)); space = false; }
            else if (!space) { sb.Append(' '); space = true; }
        }
        if (!space) sb.Append(' ');
        string w = sb.ToString();
        bool Has(string x) => w.Contains(x, StringComparison.Ordinal);
        if (Has(" not needed ") || Has(" surplus ")) return 4;
        if (Has(" star ") || Has(" important ") || Has(" regular starter ") || Has(" first choice ") || Has(" key player ")) return 0;
        if (Has(" squad player ") || Has(" impact ") || Has(" cup goalkeeper ") || Has(" rotation ")) return 1;
        if (Has(" fringe ") || Has(" backup ") || Has(" back up ") || Has(" emergency ")) return 2;
        if (Has(" prospect ") || Has(" youngster ") || Has(" breakthrough ") || Has(" future ")) return 3;
        return 4;
    }

    internal sealed class Line
    {
        public string Name = "";
        public int Players;
        public double Total;   // money a week (or FM's unit), basic wage
    }

    internal sealed class Group
    {
        public int Index;
        public string Name = "";
        public int Players;
        public double Total, Share;   // Share: of all groups' total (0-1)
        public readonly List<Line> Lines = new();
    }

    // The groups that have players or wages, in Groups' order, with their share of the whole. Types with no players and
    // no wage are left out of their group's list.
    // 0.10.6 (run 0.10.3, 21 Dec 22:5x): FM's wage table ends with its own total row, "Overall" (103 players, £1,025,021),
    // which was counted as a player type (Others 50%, every share halved). A total row is one named as a total, or one
    // whose players and wages are the sum of all the other rows' (within 1%), so another language's name is caught too.
    internal static bool IsTotal(Line l, IReadOnlyList<Line> all)
    {
        if (l == null) return false;
        string n = Words(l.Name);
        if (n is "overall" or "total" or "totals" or "all" or "all players") return true;
        int players = 0, rows = 0; double wages = 0;
        foreach (var o in all)
        {
            if (o == null || ReferenceEquals(o, l)) continue;
            rows++; players += Math.Max(0, o.Players);
            if (!double.IsNaN(o.Total) && o.Total > 0) wages += o.Total;
        }
        if (rows < 2 || l.Players <= 0 || players != l.Players) return false;
        double t = double.IsNaN(l.Total) ? 0 : l.Total;
        return wages > 0 && Math.Abs(t - wages) <= wages * 0.01;
    }

    internal static List<Group> Mix(IEnumerable<Line> lines)
    {
        var g = new Group[Groups.Length];
        for (int i = 0; i < g.Length; i++) g[i] = new Group { Index = i, Name = Groups[i] };
        double all = 0;
        var list = lines.Where(l => l != null).ToList();
        foreach (var l in list.Where(l => !IsTotal(l, list)).ToList())
        {
            if (l == null) continue;
            double t = double.IsNaN(l.Total) || l.Total < 0 ? 0 : l.Total;
            if (l.Players <= 0 && t <= 0) continue;
            var x = g[GroupOf(l.Name)];
            x.Players += Math.Max(0, l.Players);
            x.Total += t;
            x.Lines.Add(l);
            all += t;
        }
        var res = new List<Group>();
        foreach (var x in g)
        {
            if (x.Lines.Count == 0) continue;
            x.Share = all > 0 ? x.Total / all : 0;
            x.Lines.Sort((a, b) => b.Total.CompareTo(a.Total));
            res.Add(x);
        }
        return res;
    }

    // ---- 0.10.13: a group's players (Nathan 21 Dec 23:56 on 0.10.12: "Decent. Let me click each group to see the players +
    // contracts") -----------------------------------------------------------------------------------------------------------

    internal sealed class Pay
    {
        public string Name = "", Type = "";   // Type: the contract's squad status as FM names it (its wage table's row)
        public double Wage = double.NaN;      // basic wage, in the money and unit of FM's text
        public object Tag;                    // the caller's own record
    }

    // A player's group: -1 while FM has given no squad status (such a player is in no group, not in Others).
    internal static int GroupOfPlayer(string type) => string.IsNullOrWhiteSpace(Words(type)) ? -1 : GroupOf(type);

    // A group's players, best paid first (no wage known: last), then by name, so the order never changes between builds.
    internal static List<Pay> Members(IEnumerable<Pay> people, int group)
    {
        return people.Where(p => p != null && GroupOfPlayer(p.Type) == group)
            .OrderBy(p => double.IsNaN(p.Wage) ? 1 : 0)
            .ThenByDescending(p => double.IsNaN(p.Wage) ? 0 : p.Wage)
            .ThenBy(p => p.Name ?? "", StringComparer.Ordinal)
            .ToList();
    }

    // A wage as money: FM's number times the factor its texts show where both are known, else the money in FM's text.
    internal static double WageOf(double number, double textMoney, double factor)
    {
        if (!double.IsNaN(number) && !double.IsInfinity(number) && !double.IsNaN(factor)) return number * factor;
        return textMoney;
    }

    // One key a player: FM's link to the person where the name has one ("\x01<data>\x02Name\x01"), else the name. A player
    // on two of the club's lists (a team and the loans) is counted once.
    internal static string Key(string raw, string name)
    {
        if (!string.IsNullOrEmpty(raw))
        {
            int a = raw.IndexOf('\x01'), b = raw.IndexOf('\x02');
            if (a >= 0 && b > a + 1) return "l:" + raw.Substring(a + 1, b - a - 1);
        }
        return string.IsNullOrWhiteSpace(name) ? null : "n:" + name.Trim().ToLowerInvariant();
    }
}
