using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Find Players (the owner 1 Jan 2027: "I want a feature/set of screens that actually helps me find good players in the game; data score
// isn't the ONLY basis for that", 16:31 "Build it as drawn", in place of Scouting and Targets): what is known of a player beyond the
// lists, and what is chosen on the page. FindRead.cs asks FM, FindRule.cs says what follows, FindPlan.cs draws. No Unity or FM types.

internal enum Want : byte { Now, Future, Cover }
// Where players come from. Someone can be in more than one, and is in the list once
[Flags] internal enum Src : byte { None = 0, Scouts = 1, Shortlist = 2, Leagues = 4, Free = 8, All = 15 }
// Who is left out
[Flags] internal enum Cut : byte { None = 0, Price = 1, Hurt = 2, Permit = 4, Joins = 8, Turned = 16, All = 31 }
// What FM was found to answer of a player: what it doesn't isn't on the page at all
[Flags] internal enum Told { None = 0, Attributes = 1, Known = 2, Back = 8, Permit = 16, Joins = 32, Person = 64, Pros = 256 }

// What is asked only of those near the top of a position's list, and of our own there
internal sealed class Depth
{
    public readonly Dictionary<string, (double Lo, double Hi)> At = new();      // attributes by name ("First Touch"), from the least to the most FM is sure of
    public double Known = double.NaN;                              // how much your scouts know of the player, of 100
    public int Back = -1; public string Hurt = "";                 // days until fit again, and what it is
    public string Permit = ""; public int Allowed;                 // FM's words for the work permit; 1 granted or not needed, -1 unlikely, 0 neither or not known
    public int? Joins;                                             // 2 very much, 1 would like to, 0 has to be convinced, -1 would not; null: FM doesn't say
    public string Person = "";
    public readonly List<string> Pros = new(), Cons = new();       // the scouts' own words, of the chosen one
    public bool Asked, In;                                         // In: FM has had its time to answer
    public readonly HashSet<string> For = new();                   // the attributes that were asked for
    public (int Year, int Month, int Day) Day;                     // FM's day it was read on
    public PlayerReport Rep;                                         // of the one whose report or details are open
}


// What only the page of one player says: who wrote the last report and what, and the season so far
internal sealed class PlayerReport { public string Nation = "", Scout = "", Says = "", Apps = ""; public double Goals = double.NaN, Assists = double.NaN, Av = double.NaN; }

// A role of the tactic's position, or another that can be played there
internal sealed class TacticRole { public long Mask; public bool With; public string Name = ""; public string[] Keys = Array.Empty<string>(); public bool Own; }      // Own: the tactic's

// The players of the picked leagues at a position, counted: most of them are never asked about
internal sealed class Crowd { public int All; }

internal sealed class FindView
{
    public string Tab = "find";                                    // find, compare
    public bool Front; public readonly ReportView Rep = new();     // Scout Reports: it is the page that is open; and what is chosen on it
    public Want Want; public int[] W = FindRule.Weights(Want.Now);
    public Src From = Src.All; public Cut Cuts = Cut.All;
    public readonly List<string> With = new();                     // in Compare, up to three
    public int Mine;                                               // which of ours is first there
    public readonly HashSet<string> Turned = new();                // turned down
    public readonly Dictionary<string, int> Done = new();          // those whose report was decided on and who stay with the scouts, and FM's day of that (ReportRule)
    public readonly HashSet<string> Fms = new();                   // on FM's own list of those you aren't interested in
    public readonly HashSet<string> Back = new();                  // taken back from that one, for as long as the save is open
    public readonly HashSet<string> Again = new();                 // those a decision was taken back for, until the list has them in their old place again (FindRule.Join)
    internal bool No(string id) => Turned.Contains(id) || Fms.Contains(id);
    public readonly Dictionary<string, (long In, long Out)> Roles = new();       // by place, where it isn't the tactic's
    public double Most = double.NaN; public int Age;               // the highest fee (NaN: the whole budget), the highest age (0: any)
    public int Show;                                               // of the list: 0 the best, 1 those better than ours, 2 those as good, 3 those nobody has scouted yet
    public string Last = "";                                       // the place looked at last: another one begins with no limits of its own
    public string Open = "";                                       // what hangs open: place, role, out, when, fee, age, more, leagues
    public string Sort = ""; public bool Turn;                     // the column the list goes by, and turned round; "": best first
    public readonly Ticked Marks = new();                           // who is selected in it, and what was decided there last
    public List<string> Order = new(); public string OrderOf = "";       // the list as it stands: it isn't put in order again under the mouse
    public string Auto = "", AutoOf = "";                          // who is beside the list only for being its first, and in which order: nobody has pressed anyone yet
    public List<Listing> Lists;                                    // your shortlists in FM; null until it has said which there are
    public readonly Dictionary<string, (string To, bool Had)> Put = new();      // who was put on a shortlist that was chosen, and on which: that is the one to take them off again. Had: they were on one before
    public List<LeaguePick.Entry> Leagues = new(); public HashSet<string> Picked = new(StringComparer.OrdinalIgnoreCase); public int MostLeagues = 20; public bool Busy;      // Busy: a league is being read

    // ---- kept between sessions ("want=1;from=15;cut=31"). The limits aren't: they belong to one search
    internal string Keep() => $"want={(int)Want};from={(int)From};cut={(int)Cuts}" + (Rep.List ? ";list=1" : "");
    internal void Take(string s)
    {
        foreach (var part in (s ?? "").Split(';'))
        {
            int at = part.IndexOf('='); if (at < 0) continue;
            string k = part.Substring(0, at).Trim(), v = part.Substring(at + 1).Trim();
            if (!int.TryParse(v, out int i)) continue;
            switch (k)
            {
                case "want": if (i is >= 0 and <= 2) { Want = (Want)i; W = FindRule.Weights(Want); } break;
                case "from": From = (Src)i & Src.All; break;
                case "cut": Cuts = (Cut)i & Cut.All; break;
                case "list": Rep.List = i == 1; break;
            }
        }
    }
    internal void NewSave() { Tab = "find"; With.Clear(); Turned.Clear(); Fms.Clear(); Back.Clear(); Again.Clear(); Done.Clear(); Lists = null; Put.Clear(); Rep.NewSave(); Marks.Clear(); Turn = false; Roles.Clear(); Open = Sort = Last = ""; Mine = Show = 0; Order = new(); OrderOf = Auto = AutoOf = ""; Leagues = new(); Fresh(); }
    internal void Fresh() { Most = double.NaN; Age = 0; Show = 0; Cuts |= Cut.Price; }
}

// Who was turned down, by career: an id means another player in another save. A line a career, the last one played at the end
internal sealed class TurnedBook
{
    private const int Most = 20;
    private readonly List<(string Career, List<string> Ids)> _all = new();
    internal static TurnedBook Read(string s)
    {
        var b = new TurnedBook();
        foreach (var line in (s ?? "").Split('\n')) { var f = line.TrimEnd('\r').Split('\t'); if (f.Length > 1 && f[0] != "" && f[0][0] != '#') b.Put(f[0], f.Skip(1)); }
        return b;
    }
    // To 0.58.1 a career was told by the day it was made alone (MarkBook.cs, CareerName): each of that day begins with what was kept for all of them, and goes its own way from its first change on
    private static bool Shared(string day, string career) => career.StartsWith(day + "|", StringComparison.Ordinal);
    internal IReadOnlyList<string> Of(string career) => _all.Find(x => x.Career == career).Ids ?? _all.Find(x => Shared(x.Career, career)).Ids ?? (IReadOnlyList<string>)Array.Empty<string>();
    internal void Put(string career, IEnumerable<string> ids)
    {
        if (career == "") return;
        _all.RemoveAll(x => x.Career == career); var l = ids.Where(i => i != "").Distinct().ToList();
        if (l.Count > 0 || career.Contains('|')) _all.Add((career, l)); if (_all.Count > Most) _all.RemoveAt(0);
    }
    internal string Write() => string.Concat(_all.Select(x => x.Career + "\t" + string.Join("\t", x.Ids) + "\n"));
}
