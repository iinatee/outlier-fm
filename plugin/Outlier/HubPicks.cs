using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.19: which graphs are selected on Team and Player Analytics, and which there are to select. Outlier's own list, the only one the page and
// its ticks go by (Nathan 23 Dec 2026 19:49, on 0.18: "Deselecting all works visually in the menu but then doesn't change the graphs;
// visuals need a complete re-write I fear"). Until then there were three: FM's pins, FM's switches in a copy of its pop-up and the tiles on
// the page. FM has no "none" (with nothing pinned it puts a set of its own on the page, all 28 in his save), its switches say "on" until
// they are told otherwise, and each came late in its own way.
//  * FM is asked for one thing: the graphs themselves. A graph that is selected and that FM doesn't hand over is pinned (Picker); nothing
//    is ever taken off FM's pins, so switching one off is ours alone and at once.
//  * The names and groups are kept too, so the list stands with the page and waits for nothing. Those of FM 27 in English come with
//    Outlier; FM's own pop-up is read once a session, out of sight, and what it says is kept.
// Free of Unity and FM types, so that it can be tested.
internal static class HubPicks
{
    internal sealed class Group
    {
        public string Name;
        public List<string> Items = new();
    }

    private sealed class Tab
    {
        public List<Group> Groups;
        public Dictionary<string, string> GroupOf;                  // by Norm(name)
        public bool Checked;                                        // FM's own list has been read once
        public HashSet<string> On;                                  // Norm(name); null: nothing was ever chosen here
    }

    private static readonly Dictionary<string, Tab> Tabs = new();
    internal static int Version { get; private set; }               // moves with every change of what is selected
    internal static Action<string[]> Keep = _ => { };                // writes the lines to disk

    private const string TeamNames =
        "General:General Performance,Goal Output,Aerial|Defensive:Team Defending,Tackling,Defending,Defensive Actions,Defensive Efficiency,Pressing intensity,Set Piece Defensive Efficiency,Set Piece First Contacts - Own Box|" +
        "Creating:Crossing,Set Piece Attacking Efficiency|Scoring:Team Attacking,Attacking Efficiency,Shooting,Scoring,Goals from set pieces,Set Piece First Contacts - Opposition Box|" +
        "Possession:Possession Gained,Possession,Pitch Tilt,Passing Dynamics,Passing,Passes attempted,Movement,Possession Lost|Goal Keeping:Goalkeeping";
    private const string PlayerNames =
        "General:Aerial - Defenders,Aerial - Midfielders,Aerial - Attackers,Goal Output - Attackers|Goal Keeping:Goalkeeping - Goalkeepers,Advanced Goalkeeping - Goalkeepers|" +
        "Defensive:Defending - Defenders,Defending - Midfielders,Tackling - Defenders,Tackling - Midfielders|" +
        "Possession:Possession - Defenders,Possession - Midfielders,Passing - Goalkeepers,Passing - Defenders,Passing - Midfielders,Passing - Attackers,Movement - Defenders,Movement - Attackers," +
        "Physical output - Defenders,Physical output - Midfielders,Physical output - Attackers|" +
        "Creating:Passing Progression - Midfielders,Crossing - Defenders,Crossing - Midfielders,Crossing - Attackers,Assisting - Defenders,Assisting - Midfielders,Assisting - Attackers,Set Piece Attacking Efficiency|" +
        "Scoring:Expected attacking output - Midfielders,Expected attacking output - Attackers,Shooting - Midfielders,Shooting - Attackers,Scoring - Midfielders,Scoring - Attackers";

    internal static string Norm(string s)
    {
        if (s == null) return "";
        var b = new System.Text.StringBuilder(s.Length);
        foreach (char c in s) if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
        return b.ToString();
    }

    private static Tab Of(string tab)
    {
        if (Tabs.TryGetValue(tab, out var t)) return t;
        Tabs[tab] = t = new Tab();
        Name(t, Parse(tab == "player" ? PlayerNames : TeamNames));
        return t;
    }

    private static List<Group> Parse(string s) => s.Split('|').Select(g =>
    {
        int at = g.IndexOf(':');
        return new Group { Name = g.Substring(0, at), Items = g.Substring(at + 1).Split(',').ToList() };
    }).ToList();

    private static void Name(Tab t, List<Group> groups)
    {
        t.Groups = Ordered(groups);
        t.GroupOf = new();
        foreach (var g in t.Groups) foreach (string n in g.Items) t.GroupOf[Norm(n)] = g.Name;
    }

    // ---- what there is ---------------------------------------------------------------------------------------------

    internal static IReadOnlyList<Group> Groups(string tab) => Of(tab).Groups;
    internal static string GroupOf(string tab, string name) => Of(tab).GroupOf.TryGetValue(Norm(name), out var g) ? g : null;
    internal static bool Known(string tab, string name) => Of(tab).GroupOf.ContainsKey(Norm(name));

    internal static bool Checked(string tab) => Of(tab).Checked;

    // FM's own list, just read. True: it is another than the one kept.
    internal static bool Learn(string tab, List<Group> groups)
    {
        if (groups == null || groups.Count == 0 || groups.Sum(g => g.Items.Count) == 0) return false;
        var t = Of(tab);
        bool first = !t.Checked;
        t.Checked = true;
        var was = Sign(t.Groups);
        var now = Ordered(groups);
        if (Sign(now) == was) { if (first) Save(); return false; }
        Name(t, groups);
        Save();
        return true;
    }

    private static string Sign(List<Group> l) => string.Join("|", l.Select(g => g.Name + ":" + string.Join(",", g.Items)));

    // Nathan 14 Dec: "Order them by phase of play rather than the game's own", "General first"; set pieces last in their group
    private static int Rank(string name)
    {
        string n = (name ?? "").ToLowerInvariant();
        if (n.Contains("general")) return 0;
        if (n.Contains("goal keeping") || n.Contains("goalkeeping") || n.Contains("keeper")) return 1;
        if (n.Contains("defen")) return 2;
        if (n.Contains("possession")) return 3;
        if (n.Contains("creat")) return 4;
        if (n.Contains("scor") || n.Contains("attack") || n.Contains("finish") || n.Contains("shoot")) return 5;
        return 6;
    }

    private static List<Group> Ordered(List<Group> groups) => groups.OrderBy(g => Rank(g.Name)).Select(g => new Group
    {
        Name = g.Name,
        Items = Rank(g.Name) == 0 ? ByTopic(g.Items) : g.Items.OrderBy(Key).ToList(),
    }).ToList();

    // FM's own order of topics, each with its positions from the back to the front
    private static List<string> ByTopic(List<string> items)
    {
        var topics = items.Select(n => TileOrder.SplitPos(n).Topic).ToList();
        return items.OrderBy(n => topics.IndexOf(TileOrder.SplitPos(n).Topic)).ThenBy(n => TileOrder.SplitPos(n).Pos).ToList();
    }

    private static (int, int, int) Key(string name)
    {
        var (topic, pos, _) = TileOrder.SplitPos(name);
        string t = topic.ToLowerInvariant();
        return t.Contains("set piece") ? (1, 0, pos) : (0, TileOrder.Topic(t), pos);
    }

    // ---- what is selected -------------------------------------------------------------------------------------------

    // FM's list of this page. The first one ever is what the person had chosen in FM: Outlier starts from there.
    internal static void Listed(string tab, IEnumerable<string> names)
    {
        var t = Of(tab);
        if (t.On != null) return;
        var on = new HashSet<string>(names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(Norm));
        if (on.Count == 0) return;
        t.On = on;
        Version++;
        Save();
    }

    internal static bool Has(string tab, string name) => Of(tab).On is not { } on || on.Contains(Norm(name));
    internal static bool Started(string tab) => Of(tab).On != null;

    internal static int Count(string tab) => Of(tab).Groups.Sum(g => g.Items.Count(n => Has(tab, n)));

    // True when anything changed.
    internal static bool Set(string tab, IEnumerable<string> names, bool on)
    {
        var t = Of(tab);
        t.On ??= new HashSet<string>(t.Groups.SelectMany(g => g.Items).Select(Norm));
        bool any = false;
        foreach (string n in names) any |= on ? t.On.Add(Norm(n)) : t.On.Remove(Norm(n));
        if (!any) return false;
        Version++;
        Save();
        return true;
    }

    internal static bool All(string tab, bool on) => Set(tab, Of(tab).Groups.SelectMany(g => g.Items).ToList(), on);

    // A graph pinned or let go in FM itself, on the graph's own page (the only way in which FM's pins tell Outlier anything): between two
    // lists of one page that hold the very same graphs otherwise. asked: those Outlier pinned a moment ago.
    internal static (List<string> Gone, List<string> Come) Changed(IReadOnlyList<string> was, IReadOnlyList<string> now, Func<string, bool> asked)
    {
        var a = new HashSet<string>(was.Where(n => n != null).Select(Norm)); var b = new HashSet<string>(now.Where(n => n != null).Select(Norm));
        var gone = was.Where(n => n != null && !b.Contains(Norm(n))).ToList();
        var come = now.Where(n => n != null && !a.Contains(Norm(n)) && !asked(n)).ToList();
        return gone.Count + come.Count == 1 ? (gone, come) : (new(), new());        // one press is one graph; more is FM's own doing
    }

    // ---- kept ------------------------------------------------------------------------------------------------------

    private static void Save()
    {
        try { Keep(Lines()); } catch { }
    }

    internal static string[] Lines()
    {
        var o = new List<string>();
        foreach (var (name, t) in Tabs.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            foreach (var g in t.Groups) o.Add($"{name}|has|{g.Name}|{string.Join("|", g.Items)}");
            if (t.Checked) o.Add($"{name}|read");
            if (t.On != null) o.Add($"{name}|on|{string.Join("|", t.On.OrderBy(x => x, StringComparer.Ordinal))}");
        }
        return o.ToArray();
    }

    internal static void Load(IEnumerable<string> lines)
    {
        Tabs.Clear();
        var has = new Dictionary<string, List<Group>>();
        foreach (string l in lines ?? Array.Empty<string>())
        {
            var p = l.Split('|');
            if (p.Length < 2 || p[0] is not ("team" or "player")) continue;
            if (p[1] == "has" && p.Length > 3)
            {
                if (!has.TryGetValue(p[0], out var gs)) has[p[0]] = gs = new();
                gs.Add(new Group { Name = p[2], Items = p.Skip(3).Where(x => x != "").ToList() });
            }
            else if (p[1] == "read") Of(p[0]).Checked = true;
            else if (p[1] == "on") Of(p[0]).On = new HashSet<string>(p.Skip(2).Where(x => x != ""));
        }
        foreach (var (tab, gs) in has) if (gs.Sum(g => g.Items.Count) > 0) Name(Of(tab), gs);
        Version++;
    }
}
