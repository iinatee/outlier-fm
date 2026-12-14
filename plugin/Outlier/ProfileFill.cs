using System;
using System.Collections.Generic;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Player profile, Performance Data tile, when FM has no report ("Not enough analysis to generate a
// full report.", e.g. a new signing with one league game): the tile was empty although the league read
// has the player's per-90 numbers. Outlier fills it with the same data strip as the hover card
// (header, pizza, boxed measure columns). FM's sentence is hidden while ours is shown.
// The census walk finds FM's sentence (SIText #text); the player comes from the tile's "player" binding.
internal static class ProfileFill
{
    private const string PanelName = "olr-profile-fill";
    private const string Sentence = "Not enough analysis";

    private static VisualElement _text, _host, _panel;
    private static TypedValue _player;
    private static float[] _values;
    private static int _asked, _got, _lensSeen, _notes;
    private static float _since, _next, _checkAt;
    private static bool _built;
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<object> Keep = new();
    private static readonly List<VisualElement> Hidden = new();

    public static bool Wants(VisualElement e)
    {
        if (e.name != "text") return false;
        try
        {
            var t = e.TryCast<TextElement>();
            return t != null && t.text != null && t.text.StartsWith(Sentence, StringComparison.Ordinal);
        }
        catch { return false; }
    }

    public static void Notice(VisualElement text)
    {
        if (_text != null && _text.Pointer == text.Pointer) return;
        Reset();
        _text = text;
        _host = text.hierarchy.parent;
        _player = null;
        _full = false;
    }

    // Nathan 13 Dec 23:59: "Use the outlier graphs instead here, not just as a replacement." The profile's
    // Performance Data tile is now always Outlier's data view (league percentiles, band-coloured pizza,
    // data score, peer group), the same as the hover card's DATA section; FM's average-only chart, table
    // and verdict make way. Called by PerfTable with the tile's content row.
    private static bool _full;

    // True while Outlier's data view owns the Performance Data tile holding e (PerfTable then draws nothing).
    internal static bool Owns(VisualElement e)
    {
        if (!_full || _host == null || _host.panel == null || e == null) return false;
        var tile = _host;
        for (int i = 0; i < 8 && tile != null; i++, tile = tile.hierarchy.parent)
            for (var a = e; a != null; a = a.hierarchy.parent) if (a.Pointer == tile.Pointer) return i <= 6;
        return false;
    }
    public static void Takeover(VisualElement row)
    {
        if (row == null || (_host != null && _host.Pointer == row.Pointer)) return;
        Reset();
        _text = row;
        _host = row;
        _player = null;
        _full = true;
        if (_notes++ < 12) Out.Line("profilefill: Performance Data tile taken over by Outlier's data view");
    }

    private static void Reset()
    {
        try { _panel?.RemoveFromHierarchy(); } catch { }
        _panel = null;
        foreach (var h in Hidden) { try { h.style.display = StyleKeyword.Null; } catch { } }
        Hidden.Clear();
        Keep.Clear();
        Fm.Release(Handles);
        _built = false;
    }

    public static void Tick(float now)
    {
        if (_text == null || now < _next) return;
        _next = now + 0.25f;
        try
        {
            if (_text.panel == null || _host == null) { Reset(); _text = _host = null; _player = null; return; }
            if (!League.Ready) return;
            if (now >= _checkAt)
            {
                // Re-checked every second: the profile's arrows move to another player in the same tile.
                _checkAt = now + 1f;
                var p = Fm.Context(_host, "player", out var where) ?? Fm.Context(_host, "person", out where);
                if (p == null) { if (_notes++ < 4) Out.Line("profilefill: no player binding above FM's sentence"); _checkAt = now + 5f; return; }
                if (_player == null || !Same(p, _player))
                {
                    Reset();
                    _player = p;
                    Ask(p, now);
                    if (_notes++ < 10) Out.Line($"profilefill: {(_full ? "Performance Data" : "FM has no report")}; reading the player from {where}");
                    return;
                }
            }
            if (_built && _lensSeen != League.LensVersion) { Reset(); _built = true; Build(); return; }
            if (!_built && (_got >= _asked || now - _since > 1.5f))
            {
                _built = true;
                Fm.Release(Handles);
                Build();
            }
        }
        catch (Exception e) { if (_notes++ < 10) Out.Line("profilefill: " + e.Message); Reset(); _text = _host = null; _player = null; }
    }

    private static bool Same(TypedValue a, TypedValue b)
    {
        try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; }
    }

    private static void Ask(TypedValue player, float now)
    {
        var fields = League.Fields;
        var vals = new float[fields.Length];
        for (int i = 0; i < vals.Length; i++) vals[i] = float.NaN;
        _values = vals;
        _asked = _got = 0;
        _since = now;
        for (int i = 0; i < fields.Length; i++)
        {
            int fi = i;
            _asked++;
            try
            {
                Handles.Add(Fm.Request(player, fields[i], v =>
                {
                    if (!float.IsNaN(vals[fi])) return;
                    _got++;
                    vals[fi] = (float)(Fm.Num(v) ?? double.NaN);
                    if (float.IsNaN(vals[fi])) vals[fi] = float.NegativeInfinity;
                }));
            }
            catch { _got++; }
        }
    }

    private static void Build()
    {
        _lensSeen = League.LensVersion;
        if (_values == null) return;
        int nm = League.Measures.Length;
        float pos = _values[nm];
        if (float.IsNaN(pos) || float.IsInfinity(pos)) { if (_notes++ < 10) Out.Line("profilefill: no position for this player"); return; }

        // FM's sentence and divider make way for the strip.
        for (int i = 0; i < _host.hierarchy.childCount; i++)
        {
            var c = _host.hierarchy[i];
            if (c == null || c.name == PanelName) continue;
            c.style.display = DisplayStyle.None;
            Hidden.Add(c);
        }
        _panel = new VisualElement { name = PanelName };
        _panel.pickingMode = PickingMode.Ignore;
        _panel.style.flexGrow = 1;
        _panel.style.marginLeft = 12; _panel.style.marginRight = 12; _panel.style.marginTop = 6; _panel.style.marginBottom = 12;
        _panel.style.paddingLeft = 14; _panel.style.paddingRight = 14; _panel.style.paddingTop = 10; _panel.style.paddingBottom = 12;
        _panel.style.backgroundColor = KeyFindings.Hex(0x121921);
        KeyFindings.Border(_panel, 1, KeyFindings.Hex(0x2B3644));
        KeyFindings.Radius(_panel, 6);
        _host.hierarchy.Add(_panel);
        if (_full)
        {
            _panel.style.marginLeft = 0; _panel.style.marginRight = 0; _panel.style.marginTop = 2; _panel.style.marginBottom = 4;
        }
        else
        {
            var note = KeyFindings.Lbl(_panel, "FM has too little analysis for its report yet. Outlier's view of his per-90 numbers so far:", 11.5f, KeyFindings.Muted);
            note.style.marginBottom = 6;
        }
        var d = Hover.Fill(_panel, _values, Keep, _full ? 200f : 180f);
        if (_notes++ < 12) Out.Line($"profilefill: built {d}, {_got}/{_asked} values, host {_host.layout}");
    }
}
