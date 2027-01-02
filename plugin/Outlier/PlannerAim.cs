using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// Where FM would put a change of the squad plan, made sure of before one is sent (PlannerWrite). An order names neither the season nor the position. FM takes both from the first ask for the planner's
// CurrentPlan that is open, whoever asked. In 0.58.1 that was another one than the Squad Planner's own, and a winger went to the goalkeepers.
//
// Two proofs, and nothing is sent without both:
//  - every ask for CurrentPlan that is open (Bindings' own list of what is open) is for this season, this tactic and this position. So it doesn't matter which of them FM finds first;
//  - one of our own, for just that place, is among them, and FM answers it with the very players the page has there.
// Ours is closed with its place at once, never left to .NET's collector: an old one would send the next change astray.
internal static class PlannerAim
{
    private static ClubAsk.Place _place; private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> _live = new(); private static int _gen, _season, _tactic, _list;
    internal static List<string> Full;                 // who is in that place's list, all of them, in FM's order. null: FM hasn't answered
    internal static int Found, Astray, Dumb; internal static string Who = ""; internal static int OpenNow => _live.Count;
    private static bool Ours;                          // our own ask was among those found: then the looking works

    internal static void Open(int season, int list)
    {
        Close(); int gen = ++_gen; (_season, _tactic, _list) = (season, PlannerRead.F.Tactic, list); _place = PlannerRead.Plan(season, _tactic, PlannerRead.F.Lists[list].MaskOf as TypedValue);
        var on = Fm.Hold(_place.Key, PlannerRead.Planner); if (!on.IsValid()) throw new InvalidOperationException("no place to ask the plan from");
        _live.Add(Fm.Live(on, "CurrentPlan.Players", v => { if (gen == _gen && Fm.AsList(v) is { } l) Full = Enumerable.Range(0, Fm.N(l)).Select(i => Fm.AsTyped(l[i]) is { } t ? PlannerRead.Id(t) : "").Where(s => s != "").ToList(); }));
    }
    internal static void Close() { _gen++; Full = null; Begin(); if (_place != null) Fm.Drop(_place.Key, _live); _place = null; _live.Clear(); }

    // ---- every ask for CurrentPlan that is open -------------------------------------------------------------------------------------------------------------------------------------

    private static int _i; internal static void Begin() { _i = Found = Astray = Dumb = 0; Ours = false; Who = ""; }
    // null: not through yet (a little each frame). true: every one is for this place, ours among them
    internal static bool? Clear(long until)
    {
        var b = Fm.B; var all = b.m_data;
        for (int n = all.Count; _i < n; _i++)
        {
            if ((_i & 31) == 31 && Stopwatch.GetTimestamp() > until) { _i++; return null; }
            var d = all[_i]; if (d == null || !d.HasOpenChannel) continue; var key = d.opener; if (!b.TryGetNode(ref key, out var node) || node == null || !string.Equals(node.Name, "CurrentPlan", StringComparison.OrdinalIgnoreCase)) continue;
            Found++; double s = Named(key, "squadplantype"), t = Named(key, "tacticindex"), p = Named(key, "positionindex"); if (_place != null && b.IsDescendentOf(key, _place.Key)) Ours = true;
            if (double.IsNaN(s) || double.IsNaN(p)) Dumb++; else if (PlannerRule.Meant(PlannerRead.F, _season, _tactic, _list, s, t, p)) continue; else Astray++; if (Who.Length < 90) Who += $"{(Who == "" ? "" : "; ")}season {s}, tactic {t}, position {p}";
        }
        return Ours && Astray == 0 && Dumb == 0;
    }
    private static double Named(Bindings.Key from, string name) { var span = Fm.Span(name); var k = Fm.B.FindContext(ref from, ref span); return k.IsValid() && Fm.B.Get(ref k) is { } v ? ClubAsk.Number(v) : double.NaN; }
    internal static string Says => $"{Found} open for a plan{(Ours ? "" : ", ours not among them")}{(Who == "" ? "" : ", elsewhere: " + Who)}; {(Full == null ? "FM names no players" : Full.Count + " players")}";
}
