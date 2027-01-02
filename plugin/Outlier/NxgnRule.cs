using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// One of the players on FM's NXGN list. Tag, Ref: FM's own objects; the rest is what is said of them.
internal sealed class NxgnMan
{
    public int Rank;
    public Named P = new(), Club = new() { Kind = 0 }, Nation = new() { Kind = 3 };
    public string Pos = "", Value = "";
    public int Mask;
    public double Age = double.NaN;
    public bool? Ours, Scouted, Listed;       // null: FM hasn't said
    public bool? OurDeal, OurClub;            // his contract is with us; he plays for us, as one on loan to us does
    public bool Away;                         // ours, and not at the club he has his contract with: on loan from us, or to us
    public object Ref;
}

// Where the making of the shortlist is
internal enum NxgnList { No, Working, Done, Failed }

internal sealed class NxgnFacts
{
    public readonly List<NxgnMan> Men = new();
    public string List = "";                  // what the shortlist is called: "NXGN 2037"
    public bool Known;                        // FM has said of everyone whether they are ours, scouted, shortlisted, or has been waited for
    public object Records, Human; public string Set = ""; public int Count;  // FM's list of those to be scouted, for whom (you), which they are, and how many
    public NxgnList State; public int Added;
}

// What the entries of FM's "Add Players To Shortlist" are, as FM lists them
internal sealed class NxgnItem
{
    public string Text = ""; public bool Off; public uint Id, Event; public object Data;
    public readonly List<NxgnItem> Under = new();
    public bool Goes => !Off && Event != 0;
}

// FM's NXGN message (owner 29 Dec 2026: "Can options be added under the NXGN Wonderkids list email to scout all/create a shortlist of all", then "you could make this more
// intuitive/cool."): which message it is, who is to be scouted and shortlisted, and which of FM's entries adds to the new shortlist. No FM types (NxgnTests).
internal static class NxgnRule
{
    private static readonly System.Text.RegularExpressions.Regex Tags = new("<[^>]*>");
    // The title as it reads. FM makes a link of the award's name, so what its text element holds begins with the link's tags ("<link=..><style=..>NXGN</style></link> 2037: ..") or, before
    // they are made, with the link's data: looked at as it stands, no title was ever known (0.60.0 and 0.60.1, 2 Jan 2027)
    internal static string Title(string shown) => Tags.Replace(ManagerPlan.Prose(shown), "").Trim();

    // What a title that isn't known looks like, without what it says
    internal static string Form(string shown) => new((shown ?? "").Take(70).Select(c => char.IsDigit(c) ? '9' : char.IsLetter(c) ? 'a' : c < ' ' ? '_' : c).ToArray());

    // "NXGN 2037: The 50 best wonderkids in football". The award keeps its name in every language; GOAL50 comes on the same card and isn't one of these.
    internal static bool Is(string title) => title != null && title.TrimStart().StartsWith("NXGN", StringComparison.OrdinalIgnoreCase);

    // What stands before the colon, which FM has in every language seen; FM takes a hundred letters
    internal static string Name(string title)
    {
        string s = (title ?? "").Trim(); int at = s.IndexOfAny(new[] { ':', '\uFF1A' });
        s = (at > 0 ? s.Substring(0, at) : "NXGN").Trim();
        return s.Length > 60 ? s.Substring(0, 60).Trim() : s;
    }

    // One on loan to us is ours too: FM scouts nobody who is in our squad, so its button stayed grey with him as the last one (the owner's picture of 0.60.2, 2 Jan 2027)
    internal static bool? Mine(NxgnMan m) => m.OurDeal == true || m.OurClub == true ? true : m.OurDeal == null || m.OurClub == null ? null : false;

    internal static bool Whole(NxgnFacts f) => f.Men.Count > 0 && f.Men.All(m => m.P.Is && m.Rank > 0);
    internal static bool Enough(NxgnFacts f) => f.Men.Count > 0 && f.Men.Count(m => m.P.Is && m.Rank > 0) >= f.Men.Count * 0.9;

    internal static void Order(NxgnFacts f)
    {
        var l = f.Men.OrderBy(m => m.Rank > 0 ? m.Rank : int.MaxValue).ToList();
        f.Men.Clear(); f.Men.AddRange(l);
    }

    // Our own players are neither scouted nor shortlisted. Someone FM said nothing about is left in: FM does nothing for one it can't be done for
    internal static List<NxgnMan> ToScout(NxgnFacts f) => f.Men.Where(m => m.Ref != null && m.Ours != true && m.Scouted != true).ToList();
    internal static List<NxgnMan> ToList(NxgnFacts f) => f.Men.Where(m => m.Ref != null && m.Ours != true).ToList();

    internal static (int Ours, int Scouted, int Listed) Counts(NxgnFacts f) => (f.Men.Count(m => m.Ours == true), f.Men.Count(m => m.Ours != true && m.Scouted == true), f.Men.Count(m => m.Ours != true && m.Listed == true));

    // "NXGN 2037 (35)", "35 players": how many are on a shortlist. -1: not said
    internal static int Number(string s)
    {
        if (string.IsNullOrEmpty(s)) return -1;
        int n = -1; bool on = false;
        foreach (char c in s) { if (c is >= '0' and <= '9') { n = (on ? n * 10 : 0) + (c - '0'); on = true; if (n > 99999) return -1; } else if (on && c is not (',' or '.' or '\u00a0')) break; }
        return n;
    }

    internal static bool Same(string a, string b) => a != null && b != null && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    // The entry that adds to the shortlist of this name. By: it is named, so it can be no other; without that there is one entry, for the shortlist that is open, and that has to be the new
    // one before it is pressed. Nothing where several are offered and none has the name: another shortlist of his isn't filled by guess.
    internal static (NxgnItem Item, bool By) Entry(List<NxgnItem> all, string name)
    {
        NxgnItem At(List<NxgnItem> l, int d)
        {
            foreach (var i in l) { if (i.Goes && Same(i.Text, name)) return i; if (d < 4 && At(i.Under, d + 1) is { } x) return x; }
            return null;
        }
        if (At(all, 0) is { } by) return (by, true);
        var go = all.Where(i => i.Goes).ToList();
        return all.Count == 1 && go.Count == 1 && go[0].Under.Count == 0 ? (go[0], false) : (null, false);
    }

    internal static string Say(List<NxgnItem> l) => l.Count == 0 ? "nothing" : string.Join(", ", l.Select(i => $"'{i.Text}'{(i.Off ? " off" : "")}{(i.Under.Count > 0 ? " [" + Say(i.Under) + "]" : "")}"));

    // Is it done? before, now: how many were on the new shortlist. want: how many were given to FM; some may be left out by FM, or be on it already
    internal static bool Added(int before, int now, int want) => now >= want || now > Math.Max(0, before);

    // The buttons' words
    internal static (string Text, bool Can) Scout(NxgnFacts f)
    {
        int n = f.Known ? ToScout(f).Count : 0;
        return !f.Known ? ("Scout all", false) : n > 0 ? ($"Scout all {n}", true) : (f.Men.Exists(m => m.Ours != true) ? "All being scouted" : "Scout all", false);
    }
    // Everyone goes on a new shortlist, those on another one too: "Shortlist all 49" beside "3 shortlisted" read as a wrong count
    internal static (string Text, bool Can) Shortlist(NxgnFacts f) => f.State switch
    {
        NxgnList.Working => ("Adding\u2026", false),
        NxgnList.Done => ($"On shortlist {f.List}", false),
        NxgnList.Failed => ("FM didn't add them", false),
        _ => !f.Known || ToList(f).Count == 0 ? ("Create shortlist", false) : ($"Create shortlist of {ToList(f).Count}", true),
    };
}
