using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// Scout Reports (RecruitPages has when it is drawn, FindPlan.Reports what is on it, ReportRule what a decision does): what a decision needs of FM. The page says at once what was decided and
// goes on. A scout is FM's own button (FmButton); the shortlist, those you aren't interested in, and every way back are sent as FM's own menus send them, one after the other (FmOrder). A moment
// later FM is asked whether it has done so; where it hasn't, the page takes it back and says it. The same for those who are ticked on Find Players, and for the buttons of the one beside its
// list. Also the number on the tab and the way to it. Who was turned down and FM hasn't on its list, and whose report is settled, is written by us (FindRead.Keep). Log: "recruit:".
internal static partial class RecruitPages
{
    private static Bx Reported(Recruiting f, float w, float h)
    {
        V.Of = Cols.Of; V.Known = Cols.Known; V.Many = Together; V.Find.Rep.Stamp = _change;
        return FindPlan.Reports(f, V, w, h);
    }

    // ---- a press ---------------------------------------------------------------------------------------------------------------------------

    private static FindPress.Did Press(Slot s, Recruiting f, string verb, string of)
    {
        float now = Time.realtimeSinceStartup; var q = V.Find; var marks = s == Reports ? q.Rep.Marks : q.Marks;
        // a row: Ctrl and Shift as in FM's lists; twice on the same one opens its report
        if (verb == "mark") { var keys = UnityEngine.InputSystem.Keyboard.current; verb = ReportRule.Way(keys?.ctrlKey.isPressed == true, keys?.shiftKey.isPressed == true); if (verb != "mark") marks.Hit = ""; else if (ReportRule.Twice(marks, of, now) && s == Reports) verb = "row"; }
        if (verb == "open" && of.StartsWith("to:", StringComparison.Ordinal)) _listsAt = -1f;      // (one may have been made in FM meanwhile, or be open there)
        if (verb is "rule" or "undo" or "off" or "no" or "into") { if (FmButton.TooSoon(now)) return FindPress.Did.None; FmButton.Decided = now; }      // a double click isn't a second decision
        var back = verb == "undo" ? marks.Last : null; var put = verb == "off" && V.Find.Put.TryGetValue(of.Substring(Math.Min(2, of.Length)), out var on) ? on : default; var did = s == Reports ? ReportPress.Do(f, V, verb, of) : FindPress.Do(V, verb, of, f);
        if (did.HasFlag(FindPress.Did.Ruled) && marks.Last is { } r) { Note($"{(s == Reports ? "scout reports" : "find players")}: {r.Ids.Count} {ReportRule.Said(r.Fate).ToLowerInvariant()}{(r.To == "" ? "" : $" in '{r.To}'")}, {r.New.Count} of them new"); Sure(f, r, marks, now); }
        if (did.HasFlag(FindPress.Did.Undone) && back != null) TakeBack(f, back.Fate, back.New.Except(back.Here).ToList(), marks, back.To);
        // off the shortlist they were put on here, and off the open one where they were on one before
        if (did.HasFlag(FindPress.Did.Off)) { string who = of.Substring(2), to = of[0] == 's' ? put.To ?? "" : ""; if (to != "") TakeBack(f, Fate.Short, new() { who }, marks, to); if (to == "" || put.Had) TakeBack(f, of[0] == 's' ? Fate.Short : Fate.Watch, new() { who }, marks); }
        if (verb == "no" && did.HasFlag(FindPress.Did.Turned) && !V.Find.No(of)) TakeBack(f, Fate.No, new() { of }, marks);
        return did;
    }

    // ---- to FM, and did FM do it? -----------------------------------------------------------------------------------------------------------

    private const uint Discard = 2053984359, OffDiscard = 1231121764;      // PersonAddPlayersToClubDiscardList, PersonRemovePlayersFromClubDiscardList: "Add To / Remove From Not Interested Club Action" in FM's menus
    private const float Long = 8f, First = 1.2f;       // how long FM has for it; when it is asked for the first time
    // Who: whom FM is told of; Ids: those of them whose answer still counts (somebody decides on the same player again meanwhile). Id: FM's action, 0 where its button has sent it. Out: it is sent, or given up
    private sealed class Check
    {
        public Ruling R; public Ticked Of; public Recruiting F; public Fate Fate; public bool Back, Out; public List<string> Who, Ids; public uint Id; public FmOrder O; public string To = ""; public FmShortlists L; public int Rose = -1;      // To: the shortlist that was chosen, L: what FM says of it, Rose: by how many it has grown, or shrunk
        public ClubAsk A; public float At, From, Next, Until; public readonly Dictionary<string, bool> Has = new();
    }
    private static readonly List<Check> _sure = new();        // one for each decision of the last seconds, in their order: somebody who decides quickly hears of every one of them
    private static void EndSure(Check c) { c.O?.End(); c.A?.End(); c.L?.End(); _sure.Remove(c); }
    private static void NoDecision() { foreach (var c in _sure.ToList()) EndSure(c); _toTab = -1f; Waiting = ""; _countAt = 0; _manyOf = ""; _many = null; _lists?.End(); _lists = null; _listsAt = -1f; }
    private static void Sure(Recruiting f, Ruling r, Ticked of, float now)
    {
        if (r.New.Count == 0) return; foreach (var c in _sure) if (c.Fate == r.Fate && c.To == r.To) c.Ids.RemoveAll(r.New.Contains);
        _sure.Add(new Check { R = r, Of = of, F = f, Fate = r.Fate, To = r.To, Who = r.New.ToList(), Ids = r.New.ToList(), Id = r.Fate switch { Fate.Short => RecruitDraw.Do.Shortlist, Fate.No => Discard, _ => 0 }, Out = r.Fate == Fate.Watch, From = now, Next = now + First, Until = now + Long });
    }
    // The way back of a decision, or of what was so before. What FM hasn't heard of yet it never hears of. (Sent, but not out yet: the shortlist from before is still being opened again, and FM has the players)
    private static void TakeBack(Recruiting f, Fate fate, List<string> ids, Ticked of, string to = "")
    {
        foreach (var c in _sure.ToList()) if (c.Fate == fate && c.To == to) { if (!c.Back && !c.Out && c.O?.Sent != true && c.Who.TrueForAll(ids.Contains)) { ids.RemoveAll(c.Who.Contains); EndSure(c); } else c.Ids.RemoveAll(ids.Contains); }
        Note($"taken back: {ReportRule.Said(fate).ToLowerInvariant()}, {ids.Count} for FM to undo"); if (ids.Count == 0) return;
        _sure.Add(new Check { Of = of, F = f, Fate = fate, To = to, Back = true, Who = ids, Ids = ids.ToList(), Id = fate switch { Fate.Short => RecruitDraw.Do.OffShortlist, Fate.Watch => RecruitDraw.Do.StopScout, _ => OffDiscard } });
    }
    private static void Decisions(Recruiting f, float now)
    {
        if (_sure.Count == 0 || FmButton.Going(now)) return;
        if (_sure.Find(c => !c.Out) is { } next) Order(next, now);
        for (int i = _sure.Count - 1; i >= 0; i--) if (_sure[i].Out && now >= _sure[i].Next) Decision(_sure[i], f, now);
    }
    // One at a time: what is taken back mustn't get to FM before what it takes back
    private static void Order(Check c, float now)
    {
        if (c.O == null)
        {
            var who = c.Who.Select(id => c.F.Found.Find(p => p.Id == id)).Where(p => p?.Tag != null).ToList(); var on = who.Count == 1 ? who[0].Tag is Il2CppSystem.Object o ? Fm.AsTyped(o) : null : who.Count > 1 ? Together(who) as TypedValue : null;
            if (on == null) { Note("nobody FM knows to tell it of"); EndSure(c); return; } c.O = new FmOrder(c.Id, $"{(c.Back ? "no longer " : "")}{ReportRule.Said(c.Fate).ToLowerInvariant()}{(c.To == "" ? "" : $" in '{c.To}'")}, {who.Count}", on, now, c.To);
        }
        if (!c.O.Step(now)) return; c.Out = true; c.From = now; c.Next = now + First; c.Until = now + (c.O.Sent ? Long : 2.5f);      // (nothing to send: it may be so already)
    }
    private static void Decision(Check c, Recruiting f, float now)
    {
        if (c.Ids.Count == 0) { EndSure(c); return; } if (c.To != "") { Grown(c, f, now); return; }
        if (c.A == null) { c.O?.End(); c.At = now; Look(c); } if (!c.A.Empty) c.A.Pump(Idle.ForPage(1));
        bool Is(string id, bool has) => c.Has.TryGetValue(id, out bool h) && h == has; bool all = c.Ids.TrueForAll(id => Is(id, !c.Back));
        // an ask that is open isn't told of a change: FM is asked again until it says so. Its list of those turned down is read whole each time, so that less often
        if (!all && now < c.Until) { if (now - c.At >= (c.Fate == Fate.No ? 3f : 1f)) { c.A.End(); c.A = null; } return; }
        // where FM says nothing of it: a shortlist or a scout doesn't count as done, and nobody is said to be still there
        var not = c.Ids.Where(id => c.Back ? Is(id, true) : c.Fate == Fate.No ? Is(id, false) : !Is(id, true)).ToList(); int mute = c.Ids.Count(id => !c.Has.ContainsKey(id));
        Note($"FM has {(c.Back ? "let go of " : "")}{c.Ids.Count - not.Count} of {c.Ids.Count} {ReportRule.Said(c.Fate).ToLowerInvariant()} after {now - c.From:0.0} s{(mute == 0 ? "" : $", it says nothing of {mute}")}"); var ids = c.Ids; EndSure(c);
        if (c.Fate == Fate.No && !c.Back && FindRead.Taken(V.Find, ids.Where(id => Is(id, true)))) _change++;
        if (not.Count == 0) return; if (c.Back) ReportRule.Stays(f ?? c.F, V.Find, c.Of, c.Fate, not); else ReportRule.Refused(f ?? c.F, V.Find, c.Of, c.R, not); FindRead.Keep(V.Find); _change++;
    }
    // A shortlist that was chosen: whether somebody is on it FM doesn't say of a player, only of each list how many are on it. Some of them may have been on it before
    private static void Grown(Check c, Recruiting f, float now)
    {
        if (c.L == null) { c.O.End(); c.L = new FmShortlists(); c.L.Ask(now); } c.L.Pump(); int want = c.Who.Count;
        if (c.L.All(now)?.Find(l => NxgnRule.Same(l.Name, c.To)) is { } l) c.Rose = Math.Max(c.Rose, OrderRule.Moved(c.O.Had, l.Count, c.Back)); if (c.Rose < want && now < c.Until) { if (c.L.Age(now) >= 1f) c.L.Ask(now); return; }
        Note($"'{c.To}' had {c.O.Had} and has {(c.Rose < 0 ? "not been told again" : $"{c.Rose} {(c.Back ? "fewer" : "more")}")}, {want} asked for, after {now - c.From:0.0} s"); var ids = c.Ids; _listsAt = -1f; EndSure(c);
        if (c.Rose > 0) { if (!c.Back && c.Rose < want) { c.R.Rose = c.Rose; _change++; } return; }
        if (c.Back) { if (c.Rose < 0) return; ReportRule.Stays(f ?? c.F, V.Find, c.Of, c.Fate, ids); } else ReportRule.Refused(f ?? c.F, V.Find, c.Of, c.R, ids); FindRead.Keep(V.Find); _change++;
    }
    private static void Look(Check c)
    {
        var a = c.A = new ClubAsk("recruit decided") { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true) };
        if (c.Fate == Fate.No)
        {
            FindRead.TurnedDown(a, l => { foreach (string id in c.Ids) if (l.Contains(id)) c.Has[id] = true; }, l => { foreach (string id in c.Ids) c.Has[id] = l.Contains(id); }); return;
        }
        foreach (string id in c.Ids) if (c.F.Found.Find(p => p.Id == id)?.P.Ref is Il2CppSystem.Object o && Fm.AsTyped(o) is { } src) { string who = id; a.Ask(src, c.Fate == Fate.Short ? "IsShortlisted" : "IsBeingScouted", v => c.Has[who] = ClubAsk.Yes(v)); }
    }

    // ---- your shortlists --------------------------------------------------------------------------------------------------------------------------

    // Which there are, for the menu: asked for each time one of the two pages comes up and when the menu is opened (_listsAt -1), and let go of once FM has said it
    private static FmShortlists _lists; private static float _listsAt = -1f;
    private static void Shortlists(float now, bool shown)
    {
        if (shown && _listsAt < 0 && ClubOurs.Human != null) { _listsAt = now; _lists ??= new(); _lists.Ask(now); } if (_lists == null) return; _lists.Pump();
        if (_lists.All(now) is { } all) { string Said(List<Listing> l) => l == null ? "" : string.Join("|", l.Select(s => $"{s.Name} {s.Count} {s.Open}")) + "."; bool other = Said(all) != Said(V.Find.Lists); V.Find.Lists = all; _lists.End(); _lists = null; if (other) _change++; }
        else if (_lists.Late(now)) { Note("FM doesn't say which shortlists there are"); _lists.End(); _lists = null; }
    }

    // Several players as the one thing FM's button, or its action, is for: FM's own menu on a selection gets such a list too
    private static string _manyOf = ""; private static object _many;
    private static object Together(List<Prospect> who)
    {
        string of = string.Join(",", who.Select(p => p.Id)); if (of == _manyOf) return _many; _manyOf = of; _many = null;
        try { var l = new Il2CppSystem.Collections.Generic.List<TypedValue>(); foreach (var p in who) if (p.Tag is Il2CppSystem.Object o && Fm.AsTyped(o) is { } v) l.Add(v); _many = l.Count == 0 ? null : Fm.AsTyped(l); }
        catch (Exception e) { Note("several at once: " + Hover.FirstLine(e.Message)); }
        return _many;
    }

    // ---- the tab -------------------------------------------------------------------------------------------------------------------------------

    internal static string Waiting = "";               // how many are still to be decided on, for the tab (Rail.Figures)
    private static int _countAt;
    private static void Counted(Recruiting f)
    {
        int at = HashCode.Combine(f?.GetHashCode() ?? 0, f?.FoundIn, _change); if (at == _countAt) return; _countAt = at;
        int n = f is { FoundIn: true } && f.Needs.Count > 0 ? ReportRule.News(f, V.Find).Count : 0; string now = n == 0 ? "" : n.ToString(Sheet.Inv); if (now == Waiting) return; Waiting = now; Rail.Fresh();
    }

    // From any page: the row Scouting, and its tab once it is there. In another language than English by its place, once the tabs are Scouting's
    private static float _toTab = -1f;
    private static bool ToReports() { if (Rail.PressTab("Scout Reports", Finder.Seen ? 1 : -1)) return true; if (!Rail.Press("RecruitmentButton")) return false; _toTab = Time.realtimeSinceStartup + 3f; return true; }
    private static void ToTab(float now)
    {
        if (_toTab < 0) return; if (now > _toTab) { _toTab = -1f; Note("no tab Scout Reports to go to"); return; } if (Rail.PressTab("Scout Reports", Finder.Seen && now > _toTab - 2.4f ? 1 : -1)) _toTab = -1f;
    }
}
