using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// Scout Reports (RecruitPages has when it is drawn, FindPlan.Reports what is on it, ReportRule what a decision does): what a decision needs of FM. FM's own
// buttons send it (Shortlist, Scout: FmButton), and the page says at once what was decided and goes on. A few seconds later FM is asked whether it has
// done so; where it hasn't, the page takes it back and says it. The same for those who are ticked on Find Players. Also the number on the tab and the
// way to it. Nothing of a decision is written by us but who was turned down and whose report is settled (FindRead.Keep). Log: "recruit:".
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
        if (verb is "rule" or "undo") { if (FmButton.TooSoon(now)) return FindPress.Did.None; FmButton.Decided = now; }      // a double click isn't a second decision
        var back = verb == "undo" ? marks.Last : null; var did = s == Reports ? ReportPress.Do(f, V, verb, of) : FindPress.Do(V, verb, of, f);
        if (did.HasFlag(FindPress.Did.Ruled) && marks.Last is { } r) { Note($"{(s == Reports ? "scout reports" : "find players")}: {r.Ids.Count} {ReportRule.Said(r.Fate).ToLowerInvariant()}, {r.New.Count} of them new"); Sure(f, r, marks); }
        if (did.HasFlag(FindPress.Did.Undone) && back != null) { Note($"taken back: {back.Ids.Count} {ReportRule.Said(back.Fate).ToLowerInvariant()}"); if (_sure.Find(c => ReferenceEquals(c.R, back)) is { } c) EndSure(c); }
        return did;
    }

    // ---- did FM do it? ------------------------------------------------------------------------------------------------------------------------

    private const float Long = 8f, First = 1.2f;       // how long FM has for it; when it is asked for the first time
    private sealed class Check { public Ruling R; public Ticked Of; public ClubAsk A; public float From; public readonly Dictionary<string, bool> Done = new(); public Recruiting F; }
    private static readonly List<Check> _sure = new();        // one for each decision of the last seconds: somebody who decides quickly hears of every one of them
    private static void EndSure(Check c) { c.A?.End(); _sure.Remove(c); }
    private static void NoDecision() { foreach (var c in _sure.ToList()) EndSure(c); _toTab = -1f; Waiting = ""; _countAt = 0; _manyOf = ""; _many = null; }
    private static void Sure(Recruiting f, Ruling r, Ticked of)
    {
        if (r.Fate != Fate.No && r.New.Count > 0) _sure.Add(new Check { R = r, Of = of, F = f, From = Time.realtimeSinceStartup });
    }
    private static void Decisions(Recruiting f, float now)
    {
        if (_sure.Count == 0 || FmButton.Going(now)) return;
        for (int i = _sure.Count - 1; i >= 0; i--) if (now - _sure[i].From >= First) Decision(_sure[i], f, now);
    }
    private static void Decision(Check c, Recruiting f, float now)
    {
        if (c.A == null)
        {
            c.A = new ClubAsk("recruit decided") { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true) };
            foreach (string id in c.R.New) if (c.F.Found.Find(p => p.Id == id)?.P.Ref is Il2CppSystem.Object o && Fm.AsTyped(o) is { } src) { string who = id; c.Done[who] = false; c.A.Ask(src, c.R.Fate == Fate.Short ? "IsShortlisted" : "IsBeingScouted", v => c.Done[who] = ClubAsk.Yes(v)); }
        }
        if (!c.A.Empty) c.A.Pump(Idle.ForPage(1)); bool all = c.Done.Values.All(d => d); if (!all && now - c.From < Long) return;
        var not = c.Done.Where(d => !d.Value).Select(d => d.Key).ToList(); Note($"FM has {c.Done.Count - not.Count} of {c.Done.Count} {ReportRule.Said(c.R.Fate).ToLowerInvariant()} after {now - c.From:0.0} s"); EndSure(c);
        if (not.Count == 0) return; ReportRule.Refused(f ?? c.F, V.Find, c.Of, c.R, not); FindRead.Keep(V.Find); _change++;
    }

    // Several players as the one thing FM's button is for: FM's own menu on a selection gets such a list too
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
