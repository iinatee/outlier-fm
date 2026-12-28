using System;
using FM.Graphics.Crowd;
using SI.Core;
using UnityEngine;

namespace Outlier;

// Has FM build its crowd again where it left out a change of the graphics settings during a match (CrowdRule says why and when), in the way FM does it itself:
// the marks from the wish, then its own Rebuild. And the log says what each change asked for and how long the stands were empty for it
internal static class CrowdKeep
{
    private const float Look = 1f; private const int Marks = 0x7000F, People = 0xF;
    private static CrowdController _at; private static CrowdRule _rule; private static CrowdWish _last; private static bool _off, _building, _long; private static float _next, _since; private static int _notes;

    // Every frame of a match
    internal static void Frame(float now)
    {
        if (_off) return;
        try
        {
            if (_at == null || _at.WasCollected)
            {
                if (now < _next) return; _next = now + Look; _at = UnityEngine.Object.FindFirstObjectByType<CrowdController>(); if (_at == null) return;
                _rule = new CrowdRule(); _last = default; _building = false;
            }
            if (!_at.isActiveAndEnabled || _at.m_emptyStands || _at.m_crowdMatchData is not { } d || d.ConfigCache is not { } c) return;
            var wish = new CrowdWish(c.CrowdAttendanceScalar, c.AllowHighFidelityCrowd, c.AllowCrowdReceiveShadows, c.AllowCrowdPeople, c.AllowCrowdSeats, c.RequiresGIPasses);
            int marks = (int)d.m_crowdOptions & Marks; bool building = _at.m_isBuilding;
            if (wish != _last) { _last = wish; Say(Text(wish) + (building ? ", while FM builds the crowd" : "")); }
            if (building && !_building) { _since = now; _long = false; }
            else if (!building && _building) Say(FormattableString.Invariant($"built in {now - _since:0.0} s"));
            else if (building && !_long && now - _since > 15) { _long = true; Say("FM has been building the crowd for 15 s"); }
            _building = building;
            if (!_rule.Step(wish, (marks & People) != 0, (marks & ~People) != 0, building, now)) return;
            Say("FM left the last change out: built again"); d.CheckCrowdOverrides(); _at.StartCoroutine(_at.Rebuild());
        }
        catch (Exception e) { _off = true; Say("off for this session: " + Hover.FirstLine(e.Message)); }
    }

    private static string Text(CrowdWish w) => FormattableString.Invariant($"3D quality {SaveSettings.GetInt("CurrentQualityTierSave", -2)}: {(w.People ? "people" : "no people")}, {(w.Seats ? "seats" : "no seats")}, share {w.Share:0.##}, {(w.Fine ? "fine" : "plain")}, {(w.Shaded ? "in shadow" : "no shadow")}, {(w.Lit ? "Radiant GI" : "no GI")}");
    private static void Say(string s) { if (_notes++ < 80) Out.Line("crowd: " + s); }
}
