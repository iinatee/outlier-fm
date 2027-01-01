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
internal enum DealWay : byte { Any, Buy, Loan }
// What FM was found to answer of a player: what it doesn't isn't on the page at all
[Flags] internal enum Told { None = 0, Attributes = 1, Known = 2, Missed = 4, Back = 8, Permit = 16, Joins = 32, Person = 64, Status = 128, Pros = 256 }

// What is asked only of those near the top of a position's list, and of our own there
internal sealed class Depth
{
    public readonly Dictionary<string, (double Lo, double Hi)> At = new();      // attributes by name ("First Touch"), from the least to the most FM is sure of
    public double Known = double.NaN;                              // how much your scouts know of the player, of 100
    public double Missed = double.NaN;                             // matches missed through injury, of 100
    public int Back = -1; public string Hurt = "";                 // days until fit again, and what it is
    public string Permit = ""; public int Allowed;                 // FM's words for the work permit; 1 granted or not needed, -1 unlikely, 0 neither or not known
    public int? Joins;                                             // 1 would like to, 0 not sure, -1 would not; null: FM doesn't say
    public string Person = "", Status = "";
    public bool ForSale, ForLoan;
    public readonly List<string> Pros = new(), Cons = new();       // the scouts' own words, of the chosen one
    public bool Asked, In;                                         // In: FM has had its time to answer
    public readonly HashSet<string> For = new();                   // the attributes that were asked for
    public (int Year, int Month, int Day) Day;                     // FM's day it was read on
}

// A role of the tactic's position, or another that can be played there
internal sealed class TacticRole { public long Mask; public bool With; public string Name = ""; public string[] Keys = Array.Empty<string>(); public bool Own; }      // Own: the tactic's

// The players of the picked leagues at a position, counted: most of them are never asked about
internal sealed class Crowd { public int All, Over; }              // Over: dearer than the budget

internal sealed class FindView
{
    public string Tab = "find";                                    // find, compare, scouts
    public Want Want; public int[] W = FindRule.Weights(Want.Now);
    public Src From = Src.All; public Cut Cuts = Cut.All; public DealWay Way;
    public readonly List<string> With = new();                     // in Compare, up to three
    public int Mine;                                               // which of ours is first there
    public readonly HashSet<string> Turned = new(), Settled = new();      // turned down; reports decided on
    public readonly HashSet<string> Fms = new();                   // on FM's own list of those you aren't interested in
    public readonly HashSet<string> Back = new();                  // taken back from that one, for as long as the save is open
    internal bool No(string id) => Turned.Contains(id) || Fms.Contains(id);
    public readonly Dictionary<string, (long In, long Out)> Roles = new();       // by position, where it isn't the tactic's
    public string Open = "";                                       // what hangs open: leagues, way, in, out
    public string Sort = "";                                       // the column the list goes by; "": best first
    public List<string> Order = new(); public string OrderOf = "";       // the list as it stands: it isn't put in order again under the mouse
    public List<LeaguePick.Entry> Leagues = new(); public HashSet<string> Picked = new(StringComparer.OrdinalIgnoreCase); public int Most = 20; public bool Busy;      // Busy: a league is being read

    // ---- kept between sessions ("want=1;w=1,1,1,3,2;from=15;cut=31;way=0")
    internal string Keep() => $"want={(int)Want};w={string.Join(",", W)};from={(int)From};cut={(int)Cuts};way={(int)Way}";
    internal void Take(string s)
    {
        foreach (var part in (s ?? "").Split(';'))
        {
            int at = part.IndexOf('='); if (at < 0) continue;
            string k = part.Substring(0, at).Trim(), v = part.Substring(at + 1).Trim();
            if (k == "w") { var w = v.Split(',').Select(x => int.TryParse(x, out int n) && n is >= 0 and <= 3 ? n : -1).ToArray(); if (w.Length == 5 && !w.Contains(-1)) W = w; continue; }
            if (!int.TryParse(v, out int i)) continue;
            switch (k)
            {
                case "want": if (i is >= 0 and <= 2) Want = (Want)i; break;
                case "from": From = (Src)i & Src.All; break;
                case "cut": Cuts = (Cut)i & Cut.All; break;
                case "way": if (i is >= 0 and <= 2) Way = (DealWay)i; break;
            }
        }
    }
    internal void NewSave() { Tab = "find"; With.Clear(); Turned.Clear(); Fms.Clear(); Back.Clear(); Settled.Clear(); Roles.Clear(); Open = Sort = ""; Mine = 0; Order = new(); OrderOf = ""; }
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
    internal IReadOnlyList<string> Of(string career) => _all.Find(x => x.Career == career).Ids ?? (IReadOnlyList<string>)Array.Empty<string>();
    internal void Put(string career, IEnumerable<string> ids)
    {
        if (career == "") return;
        _all.RemoveAll(x => x.Career == career); var l = ids.Where(i => i != "").Distinct().ToList();
        if (l.Count > 0) _all.Add((career, l)); if (_all.Count > Most) _all.RemoveAt(0);
    }
    internal string Write() => string.Concat(_all.Select(x => x.Career + "\t" + string.Join("\t", x.Ids) + "\n"));
}
