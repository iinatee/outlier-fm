using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The owner 23 Dec 03:33 and 14:19: the hover icon on a player's marker "moves slightly when hovered, and then stays in place".
//
// FM keeps the content of a hover card inside the marker until the card is shown for the first time, then takes it out for
// good. That has Unity lay the marker out again, and sizes can come out one dot larger or smaller than before. FM's pitch
// (FMTacticsPanel) listens to the size of every marker: when one changes, by however little, it works out the places and the
// scale of all of them again, so that none lies over another. So the first hover moved the marker, and what is in it, by a
// dot or less. Two things keep them still:
// - the cards' content is taken out as soon as the marker has its player, as FM leaves it after the first hover;
// - a change of size that is only rounding no longer has FM place the markers again.
internal static class PitchStill
{
    private const int Most = 300, Lines = 12;   // cards remembered, only for the lines in the log
    private const float Settled = 0.6f;      // after a card is shown: the marker has been laid out again if it is going to be

    private sealed class Marker { public VisualElement Root; public int Looks; public float At; }
    private sealed class Shot { public VisualElement Marker, Icon, Name; public Rect M, I, N; public float At; }

    private static readonly List<Marker> Waiting = new();
    private static readonly Dictionary<IntPtr, VisualElement> Cards = new();     // a card's Tooltip, and the marker it is in
    private static Shot _shot;
    private static int _errors, _shots, _taken, _ignored, _said, _walks;
    private static double _ms;
    private static bool _on;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(FMTacticsPanel), nameof(FMTacticsPanel.OnPositionContentGeometryChanged)),
            prefix: new HarmonyMethod(typeof(PitchStill), nameof(SizePrefix)));
        _on = true;
    }

    public static void NewSave() { Waiting.Clear(); Cards.Clear(); _shot = null; }

    private static bool SizePrefix(FMTacticsPanel __instance, GeometryChangedEvent __0)
    {
        try
        {
            Rect a = __0.oldRect, b = __0.newRect;
            if (!PitchFit.OnlyRounding(a.width, a.height, b.width, b.height, __instance.scaledPixelsPerPoint)) return true;
            _ignored++; return false;
        }
        catch { return true; }
    }

    // from PitchNames: a place on a pitch has got a player
    public static void Met(VisualElement inside)
    {
        if (!_on || _errors > 5) return;
        VisualElement e = inside;
        for (int i = 0; e != null && i < 40; i++, e = e.parent)
        {
            if (e.TryCast<FMPitchIndicator>() == null) continue;
            for (int k = 0; k < Waiting.Count; k++) if (Waiting[k].Root.Pointer == e.Pointer) { Waiting[k].Looks = 0; Waiting[k].At = 0f; return; }
            Waiting.Add(new Marker { Root = e });
            return;
        }
    }

    public static void Tick(float now)
    {
        if (_errors > 5) return;
        try
        {
            // not from FM's own hook: it is walking through the marker then. The second look is for parts FM makes a little later
            for (int i = Waiting.Count - 1, n = 0; i >= 0 && n < 2; i--)
            {
                var m = Waiting[i]; if (now < m.At) continue;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                n++; TakeOut(m.Root, m.Root, 0); m.At = now + 1f;
                _ms += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; _walks++;
                if (++m.Looks > 1) Waiting.RemoveAt(i);
            }
            if (Waiting.Count == 0 && _taken > 0 && _said < 6) { _said++; Out.Line($"pitchstill: {_taken} hover cards taken out of the markers, {_walks} looks of {_ms / Math.Max(1, _walks):0.00} ms"); _taken = _walks = 0; _ms = 0; }
            if (_shot != null && now - _shot.At > Settled) { Compare(_shot); _shot = null; }
        }
        catch (Exception e) { if (_errors++ < 3) Out.Line("pitchstill: " + Settings.FirstLine(e.Message)); }
    }

    private static void TakeOut(VisualElement e, VisualElement marker, int deep)
    {
        for (int i = 0, n = e.childCount; i < n && deep < 60; i++)
        {
            var c = e.ElementAt(i); if (c == null) continue;
            if (!c.ClassListContains("sitooltip")) { TakeOut(c, marker, deep + 1); continue; }
            var tip = c.TryCast<Tooltip>(); if (tip == null) continue;
            if (_shots < Lines) { if (Cards.Count >= Most) Cards.Clear(); Cards[tip.Pointer] = marker; }
            var root = tip.Root; var holder = root?.hierarchy.parent;
            if (holder == null || holder.Pointer != tip.Pointer) continue;     // out already, or in FM's frame now
            root.RemoveFromHierarchy(); _taken++;
        }
    }

    // from Hover's hook on FM showing a card: where the marker's parts are now, before anything is laid out again
    public static void Shown(Tooltip tip)
    {
        if (!_on || _shots >= Lines || tip == null || !Cards.TryGetValue(tip.Pointer, out var m) || m.panel == null) return;
        var icon = m.Q("OlrHoverIcon", (string)null); var name = m.Q("PlayerNameText", (string)null);
        if (icon == null || name == null) return;
        _shot = new Shot { Marker = m, Icon = icon, Name = name, M = m.worldBound, I = icon.worldBound, N = name.worldBound, At = Time.realtimeSinceStartup };
    }

    // The proof in the log: how far the hover moved the marker, its icon and its name, in dots of the screen
    private static void Compare(Shot s)
    {
        if (s.Marker.panel == null) return;
        if (++_shots >= Lines) Cards.Clear();
        float k = s.Marker.scaledPixelsPerPoint, own = s.Marker.layout.width;
        string D(Rect a, Rect b) => $"{(b.x - a.x) * k:0.00}, {(b.y - a.y) * k:0.00}, {(b.width - a.width) * k:0.00}, {(b.height - a.height) * k:0.00}";
        Out.Line($"pitchstill: a card opened; moved (x, y, width, height, in dots): marker {D(s.M, s.Marker.worldBound)}; icon {D(s.I, s.Icon.worldBound)}; name {D(s.N, s.Name.worldBound)}; "
            + $"FM's scale for it {(own > 0f ? s.Marker.worldBound.width / own : 0f):0.0000}; {_ignored} roundings kept from FM so far");
    }
}
