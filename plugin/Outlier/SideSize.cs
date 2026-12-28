using System;
using System.Collections.Generic;
using FM.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The whole page list at 16:9 (Preferences > Outlier > Side list: Expanded). Beside 196 units of list a page has 1,484 of 1,680, two columns of tiles short of
// what FM's pages are made for, and a page that is too narrow is cut. So everything is drawn a little smaller (nine tenths), as FM's own Interface Scaling
// does it: the size FM's screens are laid out for (PanelSettings.referenceResolution) goes up. FM's setting itself is neither read nor changed; when FM
// works its size out again, the width is short again and this follows. Shorter than needed after three tries: the list is a strip (SideSizeRule.Failed).
internal static class SideSize
{
    private static readonly SideSizeRule Rule = new();
    // What each of FM's panels had, and what it was given
    private static readonly Dictionary<IntPtr, (PanelSettings Of, Vector2Int Was, Vector2Int Is, float ScaleWas, float ScaleIs)> Had = new();
    private static int _notes;
    private static bool _off;

    internal static bool Failed => _off || Rule.Failed;
    internal static void Again() => Rule.Again();
    private static void Note(string s) { if (_notes++ < 20) Out.Line("sidesize: " + s); }

    internal static void Look(bool whole, float width, float now)
    {
        if (_off) return;
        try
        {
            if (!whole) { if (Had.Count > 0) Back(); return; }
            bool failed = Rule.Failed; float k = Rule.Look(true, width, now, width < SideSizeRule.Need && Stands());
            if (k > 1f) Wider(k, width);
            else if (Rule.Failed && !failed) { Note($"the screen is {width:0} wide and {SideSizeRule.Need:0} are needed: the list stays a strip"); Back(); }
        }
        catch (Exception e) { _off = true; Note("off, the list stays a strip: " + Settings.FirstLine(e.Message)); try { Back(); } catch { } }
    }

    // Is what was set last still there, on all of them?
    private static bool Stands()
    {
        foreach (var h in Had.Values) if (h.Of == null || h.Of.referenceResolution != h.Is || h.Of.scale != h.ScaleIs) return false;
        return Had.Count > 0;
    }

    private static void Wider(float k, float width)
    {
        var all = Resources.FindObjectsOfTypeAll<FMDocumentManager>(); var fm = all.Length > 0 ? all[0] : null;
        if (fm?.MainPanelSettings == null) { Note("FM's screen was not found"); return; }
        var of = new List<PanelSettings> { fm.MainPanelSettings };
        if (fm.m_registeredPanelSettings is { } more) for (int i = 0; i < more.Count; i++) if (more[i] is { } p && !of.Exists(o => o.Pointer == p.Pointer)) of.Add(p);
        foreach (var p in of)
        {
            var r = p.referenceResolution; float s = p.scale; var to = r; float ts = s;
            if (p.scaleMode == PanelScaleMode.ScaleWithScreenSize) to = new Vector2Int((int)Math.Ceiling(r.x * k), (int)Math.Ceiling(r.y * k)); else ts = s / k;
            bool ours = Had.TryGetValue(p.Pointer, out var h) && h.Is == r && h.ScaleIs == s;       // else FM has set it since
            Had[p.Pointer] = (p, ours ? h.Was : r, to, ours ? h.ScaleWas : s, ts);
            if (to != r) p.referenceResolution = to;
            if (ts != s) p.scale = ts;
            Note($"{p.name}: {(to != r ? $"{r.x} x {r.y} is {to.x} x {to.y}" : $"scale {s:0.###} is {ts:0.###}")} ({p.scaleMode}), the screen was {width:0} wide of {SideSizeRule.Need:0}");
        }
        PagePicture.Clear("everything has another size"); Beat.Wake();
    }

    // As FM had it; what FM has set itself meanwhile stays
    private static void Back()
    {
        foreach (var h in Had.Values)
        {
            if (h.Of == null) continue;
            if (h.Of.referenceResolution == h.Is) h.Of.referenceResolution = h.Was;
            if (h.Of.scale == h.ScaleIs) h.Of.scale = h.ScaleWas;
        }
        Had.Clear(); Note("FM's own size again"); PagePicture.Clear("everything has another size"); Beat.Wake();
    }
}
