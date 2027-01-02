using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Scout Reports (the owner 1 Jan 2027, on 0.58.1: "The scout report where you got to look through each report and make a decision, or decide as a
// list was better and easier to use ... should be it's own screen", 2 Jan 00:12 "Build it as drawn"): which reports wait for a decision, in what
// order, and what a decision does, here and on Find Players' lists. What FM has to do goes to FM as its own menus send it (RecruitReports); here is what the pages say at once.
// ReportPage.cs draws it, FindTable.cs the lists. No Unity or FM types (tests: ReportRuleTests).

// On the shortlist; a scout stays on the player; not interested
internal enum Fate : byte { Short, Watch, No }

// What was decided last, for as long as it can be taken back. New: those for whom FM did something, and has to undo it. Here: those turned down whom FM didn't put on its own list. To: the
// shortlist that was chosen ("": the one that is open in FM); Had: who of them was on a shortlist before; Rose: by how many that list grew, where FM has said it
internal sealed class Ruling { public Fate Fate; public readonly List<string> Ids = new(), New = new(), Here = new(), Had = new(); public string Name = "", To = ""; public bool Failed; public int Rose = -1; }

// One of your shortlists in FM: how many are on it (-1: not said), and whether it is the one that is open there. Of: FM's own, to open it with
internal sealed class Listing { public string Name = ""; public int Count = -1; public bool Open; public object Of; }

// Who is selected in a list, who is in it just now from the top, and the last decision
internal sealed class Ticked
{
    public readonly List<string> On = new(); public List<string> Seen = new(); public Ruling Last;
    public readonly List<string> Missed = new(); public bool Still;      // Missed: who FM didn't take, of a decision before the last; Still: whom it has still, though that was taken back
    public string From = "", Hit = ""; public float HitAt;         // where Shift begins; who was pressed a moment ago, for a double click
    public void None() { On.Clear(); From = Hit = ""; }
    public void Clear() { None(); Seen = new(); Last = null; Missed.Clear(); Still = false; }
}

internal sealed class ReportView
{
    public bool List;                                              // as a list; else one at a time
    public string Pos = "", Focus = "", Open = "", Sel = "", Auto = "";       // which are looked at, by position and focus ("": all); what hangs open; the report (Auto: only for being the first, nobody was pressed)
    public int Order;                                              // ReportRule.Orders
    public string Sort = ""; public bool Turn;                     // the list's column, and turned round
    public readonly Ticked Marks = new();
    public List<string> Stood = new(); public string StoodOf = ""; public int Round;      // as they stand: nothing moves under the mouse. Round: another one each time the page is opened
    public readonly HashSet<string> Again = new();                 // as FindView has it, for the order here
    public int Stamp = -1; internal object Of_; internal int At_; internal List<ReportRule.Item> All_;      // all of them as they were judged last, and for which facts: the page, its reading and its columns ask one after the other (-1: judged each time)
    internal void NewSave() { Pos = Focus = Open = Sel = Auto = Sort = StoodOf = ""; Order = 0; Turn = false; Marks.Clear(); Stood = new(); Again.Clear(); Of_ = null; All_ = null; }
}

internal static class ReportRule
{
    internal const int NewFor = 30;                                // days a report waits to be decided on
    internal const string Other = "-";                             // of the focuses: none of them
    internal static readonly string[] Orders = { "Best first", "Newest first", "Lowest price first" };

    internal sealed class Item { public FindRule.Seek S; public FindRule.Case C; public Prospect P => C.P; public Need N => S.N; }

    // ---- who waits --------------------------------------------------------------------------------------------------------------------------

    private static int Today(Recruiting f) => f.Today.Year > 0 ? (int)MeetRule.Days(f.Today) : 0;
    // Was it decided that the scouts go on with the player: it stays so while they do, and until there is a newer report than the one it was decided on
    private static bool Settled(Recruiting f, FindView v, Prospect p) => v.Done.TryGetValue(p.Id, out int day) && (p.Scouted || p.Days < 0 || Today(f) == 0 || Today(f) - p.Days <= day);
    internal static bool Waits(Recruiting f, FindView v, Prospect p) => (p.By & (By.Scouts | By.Focus)) != 0 && (p.Grade != "" || p.Now.Known) && (p.Days is >= 0 and <= NewFor || p.Days < 0 && p.Grade != "") && !p.Listed && !v.No(p.Id) && !Settled(f, v, p);
    // The reports nobody has decided on, each player once
    internal static List<(Need N, Prospect P)> News(Recruiting f, FindView v)
    {
        var l = new List<(Need, Prospect)>(); var on = new HashSet<string>(); foreach (var n in f.Kinds) foreach (var p in n.Targets) if (Waits(f, v, p) && on.Add(p.Id)) l.Add((n, p)); return l;
    }
    // Of the places in one position the one that needs someone most: where nobody is picked, else whose player is the weakest
    internal static Need Against(Recruiting f, Need kind) => f.Needs.Where(n => n.At.Mask == kind.At.Mask).OrderBy(n => n.Man == null || n.Open ? 0 : 1).ThenBy(n => n.Man is { Now.Known: true } m ? m.Now.Value : 99).ThenBy(n => n.Slot).FirstOrDefault() ?? kind;

    // ---- in what order ------------------------------------------------------------------------------------------------------------------------

    internal static List<Item> All(Recruiting f, FindView v)
    {
        var r = v.Rep; if (r.Stamp != -1 && r.All_ != null && ReferenceEquals(r.Of_, f) && r.At_ == r.Stamp) return r.All_;
        var seeks = new Dictionary<Need, FindRule.Seek>(ReferenceEqualityComparer.Instance); var l = new List<Item>();
        foreach (var (n, p) in News(f, v)) { if (!seeks.TryGetValue(n, out var s)) seeks[n] = s = new FindRule.Seek(f, Against(f, n), v); l.Add(new Item { S = s, C = s.Of(p) }); }
        l = Ordered(l, r, f.Done); (r.Of_, r.At_, r.All_) = (f, r.Stamp, l); return l;
    }
    private static IEnumerable<Item> By_(IEnumerable<Item> l, int order)
    {
        static double Or(double x, double none) => double.IsNaN(x) ? none : x;
        var o = order switch { 1 => l.OrderBy(i => i.P.Days < 0 ? int.MaxValue : i.P.Days), 2 => l.OrderBy(i => Or(FindRule.Fee(i.P), double.MaxValue)), _ => l.OrderBy(_ => 0) };
        return o.ThenByDescending(i => TransferPlan.GradeAt(i.P.Grade)).ThenByDescending(i => i.C.Level).ThenByDescending(i => i.C.Total).ThenBy(i => i.P.P.Name, StringComparer.Ordinal);
    }
    private static List<Item> Ordered(List<Item> l, ReportView r, bool done)
    {
        string of = $"{r.Order}|{r.Round}|{done}"; List<string> Now() => By_(l, r.Order).Select(i => i.P.Id).ToList(); if (r.StoodOf != of)
        {
            // everything has been read while the page is open: the report that is looked at isn't changed for another under the mouse, it stays the first
            bool open = r.StoodOf.StartsWith($"{r.Order}|{r.Round}|", StringComparison.Ordinal); r.StoodOf = of; r.Stood = Now(); r.Again.Clear();
            if (open && r.Auto != "" && r.Auto == r.Sel && r.Stood.Remove(r.Sel)) r.Stood.Insert(0, r.Sel);
        }
        else { var on = new HashSet<string>(r.Stood); if (r.Again.Count > 0 || !l.TrueForAll(i => on.Contains(i.P.Id))) FindRule.Join(r.Stood, Now(), r.Again); }
        var at = new Dictionary<string, int>(); for (int i = 0; i < r.Stood.Count; i++) at.TryAdd(r.Stood[i], i); return l.OrderBy(i => at[i.P.Id]).ToList();
    }

    // ---- which of them ------------------------------------------------------------------------------------------------------------------------

    private static bool Of(Item i, string focus) => focus == "" || (focus == Other ? Focus(i.P) == "" : i.P.Hunts.Exists(h => h.Name == focus));
    internal static string Focus(Prospect p) => p.Hunts.Select(h => h.Name).FirstOrDefault(s => s != "") ?? "";
    internal static List<Item> Left(List<Item> all, ReportView r) => all.Where(i => (r.Pos == "" || i.N.At.Key == r.Pos) && Of(i, r.Focus)).ToList();
    // What there is to choose from, each with how many reports it has, whatever the other choice is
    internal static List<(string Key, string Name, int Count)> Positions(List<Item> all) => all.GroupBy(i => i.N.At).OrderBy(g => g.Key.Y).ThenBy(g => g.Key.X).Select(g => (g.Key.Key, g.Key.Pill, g.Count())).ToList();
    internal static List<(string Key, string Name, int Count)> Focuses(List<Item> all)
    {
        var l = all.SelectMany(i => i.P.Hunts.Select(h => h.Name).Where(s => s != "").Distinct()).GroupBy(s => s).OrderBy(g => g.Key, StringComparer.CurrentCulture).Select(g => (g.Key, g.Key, g.Count())).ToList();
        int none = all.Count(i => Focus(i.P) == ""); if (none > 0) l.Add((Other, "No focus", none)); return l;
    }

    // ---- who is selected --------------------------------------------------------------------------------------------------------------------------
    // As in FM's own lists (the owner 2 Jan 2027: "Rows should interact like FM lists"): a click takes this row alone, Ctrl puts it to the others or takes it away, Shift takes all between the
    // row pressed last and this one, both together add those. The tick box is Ctrl's

    internal static string Way(bool ctrl, bool shift) => shift ? ctrl ? "addto" : "upto" : ctrl ? "add" : "mark";
    // True: somebody else is selected now
    internal static bool Mark(Ticked m, string way, string id)
    {
        int at = m.Seen.IndexOf(id), from = way is "upto" or "addto" ? m.Seen.IndexOf(m.From) : -1; if (at < 0) return false; var was = m.On.ToList();
        if (way == "add") { if (!m.On.Remove(id)) m.On.Add(id); m.From = id; return true; }
        if (way != "addto") m.On.Clear(); if (from < 0) m.From = id; foreach (string q in from < 0 ? new List<string> { id } : m.Seen.GetRange(Math.Min(from, at), Math.Abs(at - from) + 1)) if (!m.On.Contains(q)) m.On.Add(q);
        return !was.SequenceEqual(m.On);
    }
    // The second press of two on the same row, which opens it. The row is another element by then, so that it goes by the time
    private const float Double = 0.45f;
    internal static bool Twice(Ticked m, string id, float now) { bool two = m.Hit == id && now - m.HitAt <= Double; (m.Hit, m.HitAt) = (two ? "" : id, now); return two; }

    // ---- a decision ---------------------------------------------------------------------------------------------------------------------------

    internal static string Said(Fate f) => f switch { Fate.Short => "Shortlisted", Fate.Watch => "Still watched", _ => "Not interested" };
    private static Prospect Who(Recruiting f, string id) => f.Found.Find(p => p.Id == id);
    // Who takes the place of those who go: the next one in the list, else the one before. of: who was looked at; else after the last of them
    internal static string Next(List<string> seen, IReadOnlyCollection<string> gone, string of = "")
    {
        int last = of == "" ? -1 : seen.IndexOf(of); if (last < 0) for (int i = 0; i < seen.Count; i++) if (gone.Contains(seen[i])) last = i;
        for (int i = last + 1; i < seen.Count; i++) if (!gone.Contains(seen[i])) return seen[i]; for (int i = last - 1; i >= 0; i--) if (!gone.Contains(seen[i])) return seen[i]; return "";
    }
    internal static Ruling Decide(Recruiting f, FindView v, Ticked m, Fate fate, IEnumerable<string> ids, string to = "")
    {
        var r = new Ruling { Fate = fate, To = to };
        foreach (string id in ids.Distinct().ToList())
        {
            if (Who(f, id) is not { } p) continue; if (r.Ids.Count == 0) r.Name = p.P.Name; r.Ids.Add(id); if (m.Still) { m.Missed.Clear(); m.Still = false; } m.Missed.Remove(id);
            switch (fate)
            {
                case Fate.Short: if (p.Listed && to == "") break; if (p.Listed) r.Had.Add(id); p.Listed = true; r.New.Add(id); if (to != "") v.Put[id] = (to, r.Had.Contains(id)); break;
                case Fate.Watch: if (!p.Scouted) { p.Scouted = true; r.New.Add(id); } v.Done[id] = Today(f); break;
                default: if (!v.No(id)) { v.Turned.Add(id); v.Back.Remove(id); r.New.Add(id); } v.With.Remove(id); break;
            }
        }
        if (r.Ids.Count == 0) return null; if (r.Ids.Count > 1) r.Name = $"{r.Ids.Count} players"; m.None(); return m.Last = r;
    }
    // Those FM said no to are as they were, and the page says so. Nobody left of them: the decision is gone. Of one before the last they are named beside it until they are decided on again.
    // Who was turned down stays turned down: that counts here without FM too, and the page says that it is only here
    internal static void Refused(Recruiting f, FindView v, Ticked m, Ruling r, IReadOnlyCollection<string> ids)
    {
        if (r.Fate == Fate.No) { r.Here.AddRange(ids.Where(id => !r.Here.Contains(id))); return; }
        if (!ReferenceEquals(m.Last, r)) { if (m.Still) m.Missed.Clear(); m.Still = false; m.Missed.AddRange(ids.Where(id => !m.Missed.Contains(id))); }
        foreach (string id in ids) { Back(f, v, r, id); r.Failed |= r.New.Remove(id) | r.Ids.Remove(id); }
        Names(f, r);
    }
    // FM didn't take back what it was told to: they are as FM has them, and named. (Who is on FM's own list of those turned down is looked at again here all the same)
    internal static void Stays(Recruiting f, FindView v, Ticked m, Fate fate, IReadOnlyCollection<string> ids)
    {
        foreach (string id in ids) if (Who(f, id) is { } p) { if (fate == Fate.Short) p.Listed = true; else if (fate == Fate.Watch) p.Scouted = true; }
        m.Missed.Clear(); m.Missed.AddRange(ids); m.Still = true;
    }
    // "FM didn't take Karel Dekker", "FM still has 3 players"; "": there is nothing to say. brief: by the last name, where there is no room
    internal static string Missed(Recruiting f, Ticked m, bool brief = false)
    {
        if (m.Missed.Count == 0) return ""; string who = m.Missed.Count > 1 ? $"{m.Missed.Count} players" : Who(f, m.Missed[0]) is { } p ? brief ? p.Last : p.P.Name : "one player"; return (m.Still ? "FM still has " : "FM didn\u2019t take ") + who;
    }
    // The same of the last decision: "shortlisted", "not interested, only in Outlier"
    internal static string Fared(Ruling r) => r.Ids.Count == 0 ? r.To != "" ? "FM added nobody to " + r.To : "FM didn\u2019t take it" : Said(r.Fate) + (r.To == "" ? "" : $" in {r.To}{(r.Rose > 0 && r.Rose < r.Ids.Count ? $", {r.Rose} new" : "")}") + (r.Here.Count == 0 ? r.Failed ? ", not all of them" : "" : r.Here.Count < r.Ids.Count ? ", some only in Outlier" : ", only in Outlier");
    // The shortlist somebody was put on from here ("": not known, or the one that is open)
    internal static string On(FindView v, string id) => v.Put.TryGetValue(id, out var p) ? p.To : "";
    private static void Back(Recruiting f, FindView v, Ruling r, string id)
    {
        v.Again.Add(id); v.Rep.Again.Add(id);
        var p = Who(f, id); switch (r.Fate) { case Fate.Short: if (p != null) p.Listed = r.Had.Contains(id); v.Put.Remove(id); break; case Fate.Watch: if (p != null) p.Scouted = false; v.Done.Remove(id); break; default: v.Turned.Remove(id); v.Fms.Remove(id); v.Back.Add(id); break; }
    }
    // FM's own list of those you aren't interested in has been read. whole: every name of it came; late: who was put on it since it was asked for. Who is on it is turned down for as long as FM has
    // them there, no longer by us; who was taken back here while FM still has them stays taken back. True: something is another now
    internal static bool OfFms(FindView v, HashSet<string> fms, bool whole, ICollection<string> late)
    {
        if (whole) v.Back.IntersectWith(fms); var now = new HashSet<string>(fms); now.ExceptWith(v.Back); now.UnionWith(whole ? v.Fms.Where(late.Contains) : v.Fms);
        int was = v.Turned.Count; v.Turned.ExceptWith(now); if (v.Fms.SetEquals(now)) return v.Turned.Count != was; v.Fms.Clear(); v.Fms.UnionWith(now); return true;
    }
    // Off the shortlist, or the scout called off, by the player's own button. The last decision, where it was the one that put them there, is without them
    internal static bool Off(Recruiting f, FindView v, Ticked m, Fate fate, string id)
    {
        if (Who(f, id) is not { } p || !(fate == Fate.Short ? p.Listed : fate == Fate.Watch && p.Scouted)) return false; if (fate == Fate.Short) { p.Listed = false; v.Put.Remove(id); } else p.Scouted = false;
        m.Missed.Remove(id); if (m.Last is not { } r || r.Fate != fate || !r.Ids.Remove(id)) return true; r.New.Remove(id); if (r.Ids.Count == 0) m.Last = null; else Names(f, r); return true;
    }
    private static void Names(Recruiting f, Ruling r) { if (r.Ids.Count > 1) r.Name = $"{r.Ids.Count} players"; else if (r.Ids.Count == 1 && Who(f, r.Ids[0]) is { } p) r.Name = p.P.Name; }
    // The last decision taken back: each as it was before it. The first of them
    internal static string Undo(Recruiting f, FindView v, Ticked m)
    {
        if (m.Last is not { } r) return ""; foreach (string id in r.New) Back(f, v, r, id); if (r.Fate == Fate.Watch) foreach (string id in r.Ids) { v.Done.Remove(id); v.Again.Add(id); v.Rep.Again.Add(id); } m.Last = null; return r.Ids.FirstOrDefault() ?? "";
    }
    // Who of these FM has something to do for: on the shortlist, or with a scout, already, needs nothing
    internal static List<Prospect> ToDo(Recruiting f, Fate fate, IEnumerable<string> ids) => ids.Select(id => Who(f, id)).Where(p => p?.Tag != null && !(fate == Fate.Short ? p.Listed : fate == Fate.Watch && p.Scouted)).ToList();

    // ---- kept between sessions: "id:day", by career (TurnedBook). The newest, as an older one says nothing any more
    internal static IEnumerable<string> Keep(FindView v) => v.Done.OrderByDescending(d => d.Value).Take(300).Select(d => $"{d.Key}:{d.Value}");
    internal static void Take(FindView v, IEnumerable<string> kept) { foreach (string s in kept) { int at = s.LastIndexOf(':'); if (at > 0 && int.TryParse(s.Substring(at + 1), out int day)) v.Done.TryAdd(s.Substring(0, at), day); } }
}

// What a press on Scout Reports changes, and on what both pages' lists have in common: who is selected, and decisions
internal static class ReportPress
{
    internal static FindPress.Did Do(Recruiting f, RecruitView v, string verb, string of)
    {
        var r = v.Find.Rep; const FindPress.Did yes = FindPress.Did.Changed; int n = int.TryParse(of, out int i) ? i : -1; bool had = r.Open != ""; if (verb != "open") r.Open = "";
        switch (verb)
        {
            case "list": if (of is not ("0" or "1") || r.List == (of == "1")) return had ? yes : FindPress.Did.None; r.List = of == "1"; r.Marks.None(); v.Pick.Open = false; return yes | FindPress.Did.Keep;
            case "open": r.Open = r.Open == of ? "" : of; v.Pick.Open = false; return had || of != "" ? yes : FindPress.Did.None;
            case "pos": r.Pos = of; r.Sel = ""; return yes;
            case "focus": r.Focus = of; r.Sel = ""; return yes;
            case "order": if (n < 0 || n >= ReportRule.Orders.Length) return FindPress.Did.None; if (r.Order != n) { r.Order = n; r.Sel = ""; } return yes;
            case "all": r.Pos = r.Focus = r.Sel = ""; return yes;
            case "sel": if (r.Sel == of && !had) return FindPress.Did.None; r.Sel = of; return yes;
            // the list's row; one at a time begins with the one that was pressed
            case "mark": case "add": case "upto": case "addto": if (!ReportRule.Mark(r.Marks, verb, of)) return had ? yes : FindPress.Did.None; if (r.Marks.On.Contains(of)) r.Sel = of; return yes;
            // out of the list: this report, one at a time
            case "row": r.Sel = of; r.List = false; r.Marks.None(); v.Pick.Open = false; return yes | FindPress.Did.Keep;
            case "step": { int at = r.Marks.Seen.IndexOf(r.Sel) + (of == "-1" ? -1 : 1); if (at < 0 || at >= r.Marks.Seen.Count) return FindPress.Did.None; r.Sel = r.Marks.Seen[at]; return yes; }
            case "sort": (r.Sort, r.Turn) = Sorted(r.Sort, r.Turn, of); return yes;
            default:
                var did = Common(f, v.Find, r.Marks, verb, of, out string back); if (did == FindPress.Did.None) return had ? yes : did;
                if (verb is "rule" or "into") r.Sel = ReportRule.Next(r.Marks.Seen, r.Marks.Last.Ids); else if (back != "") r.Sel = back; return did;
        }
    }
    // A heading: as it is natural for the column, then the other way round, then as the list stands of its own
    internal static (string, bool) Sorted(string now, bool turn, string of) => of == "" ? ("", false) : now != of ? (of, false) : !turn ? (of, true) : ("", false);

    internal static FindPress.Did Common(Recruiting f, FindView v, Ticked m, string verb, string of, out string back)
    {
        back = "";
        switch (verb)
        {
            case "mark": case "add": case "upto": case "addto": return ReportRule.Mark(m, verb, of) ? FindPress.Did.Changed : FindPress.Did.None; case "tick": return ReportRule.Mark(m, "add", of) ? FindPress.Did.Changed : FindPress.Did.None;
            case "tickall": if (m.Seen.Count == 0) return FindPress.Did.None; if (m.Seen.TrueForAll(m.On.Contains)) m.None(); else { m.None(); m.On.AddRange(m.Seen); } return FindPress.Did.Changed;
            // "s:id" the shortlist, "w:id" a scout stays on, "n:id" not interested; "*": those that are selected
            case "rule":
            {
                if (f == null || of.Length < 3 || of[1] != ':') return FindPress.Did.None; var ids = of.Substring(2) == "*" ? m.On.ToList() : new List<string> { of.Substring(2) };
                return ReportRule.Decide(f, v, m, of[0] switch { 's' => Fate.Short, 'w' => Fate.Watch, _ => Fate.No }, ids) == null ? FindPress.Did.None : FindPress.Did.Changed | FindPress.Did.Turned | FindPress.Did.Ruled;
            }
            // "id|name", or "*|name": onto the shortlist of that name (an id has a colon in it: "l:123")
            case "into":
            {
                int c = of.IndexOf('|'); if (f == null || c < 1 || c == of.Length - 1) return FindPress.Did.None; string who = of.Substring(0, c);
                return ReportRule.Decide(f, v, m, Fate.Short, who == "*" ? m.On.ToList() : new List<string> { who }, of.Substring(c + 1)) == null ? FindPress.Did.None : FindPress.Did.Changed | FindPress.Did.Turned | FindPress.Did.Ruled;
            }
            // "s:id" off the shortlist, "w:id" no scout any more
            case "off": return f == null || of.Length < 3 || of[1] != ':' || of[0] is not ('s' or 'w') || !ReportRule.Off(f, v, m, of[0] == 's' ? Fate.Short : Fate.Watch, of.Substring(2)) ? FindPress.Did.None : FindPress.Did.Changed | FindPress.Did.Turned | FindPress.Did.Off;
            case "undo": if (f == null || m.Last == null) return FindPress.Did.None; back = ReportRule.Undo(f, v, m); return FindPress.Did.Changed | FindPress.Did.Turned | FindPress.Did.Undone;
        }
        return FindPress.Did.None;
    }
}
