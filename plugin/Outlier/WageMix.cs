using System;
using System.Collections.Generic;

namespace Outlier;

// 0.10.2 (WTS idea 17): where the wage bill goes by squad status, from FM's own Finances > Wages table (one row per player
// type: Star Player, Important Player ... Youngster, with players and total basic wage). FinanceWages.cs draws it. The
// types are put in five groups so the bar reads at a glance; each group's tip lists its types. No game types here (tests).
internal static class WageMix
{
    internal static readonly string[] Groups = { "Key players", "Rotation", "Back-ups", "Prospects", "Others" };

    // FM's player type -> group. Read as whole words (tags dropped, anything not a letter a space), as Loans.Level does.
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
    internal static List<Group> Mix(IEnumerable<Line> lines)
    {
        var g = new Group[Groups.Length];
        for (int i = 0; i < g.Length; i++) g[i] = new Group { Index = i, Name = Groups[i] };
        double all = 0;
        foreach (var l in lines)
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
}
