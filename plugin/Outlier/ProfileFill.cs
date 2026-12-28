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
// 0.7.61 (owner 20:59, profile pizza: "it's the 'Poss. won' and 'Pressures' being so close to the bottom that make it
// look tight"): the strip was built 200 px high whatever the box, and the box (FM's tile) leaves it about 177, so the
// pizza's bottom labels ran onto the box's edge. The strip is now built, measured once laid out, and rebuilt at the
// height the box really has (at most 3 times), so the pizza sits centred with its top and bottom labels the same
// distance from the box; it stays out of sight until it fits.
internal static class ProfileFill
{
    private const string PanelName = "olr-profile-fill";
    private const string Sentence = "Not enough analysis";

    private static VisualElement _text, _host, _panel, _body;
    private static TypedValue _player;
    private static float[] _values;
    private static OtherLeagues.Whose _whose;   // 0.10.14: who the player is ranked against
    private static PeerPool _pool;
    private static Label _wait; private static VisualElement _waitBox;
    private static int _asked, _got, _lensSeen, _notes;
    private static float _since, _next, _checkAt;
    private static bool _built, _fitting;
    private static readonly Still _still = new();   // 0.10.15
    private static int _misses;
    private static float _h, _fitH, _fitSince;
    private static int _fitTries;
    private const float MinH = 140f, MaxH = 230f;
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<object> Keep = new();
    private static readonly List<VisualElement> Hidden = new();

    // 0.7.78 (code sweep 18 Dec): the census reads an element's name once and hands it to every check; 0.7.80: and its
    // text (null when it isn't a text element), read once for every check that wants it
    public static bool Wants(string name, string text) =>
        name == "text" && text != null && text.StartsWith(Sentence, StringComparison.Ordinal);

    public static void Notice(VisualElement text)
    {
        if (_text != null && _text.Pointer == text.Pointer) return;
        Reset();
        _text = text;
        _host = text.hierarchy.parent;
        _player = null; _misses = 0; _next = _checkAt = 0;
        _full = false;
    }

    // The owner 13 Dec 23:59: "Use the outlier graphs instead here, not just as a replacement." The profile's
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
        _player = null; _misses = 0; _next = _checkAt = 0;
        _full = true;
        if (_notes++ < 12) Out.Line("profilefill: Performance Data tile taken over by Outlier's data view");
    }

    private static void Reset()
    {
        try { _panel?.RemoveFromHierarchy(); _waitBox?.RemoveFromHierarchy(); } catch { }
        _panel = null;
        _wait = null; _waitBox = null;
        _body = null;
        _fitting = false;
        foreach (var h in Hidden) { try { h.style.display = StyleKeyword.Null; } catch { } }
        Hidden.Clear();
        Keep.Clear();
        Fm.Release(Handles);
        _built = false;
    }

    public static void Tick(float now)
    {
        if (_fitting) Fit(now);   // every frame until the strip fits its box (one or two frames)
        if (_text == null || now < _next) return;
        _next = _built || !League.Ready ? now + 0.25f : now;   // 0.10.15: every frame until it is there
        try
        {
            if (_text.panel == null || _host == null) { Reset(); _text = _host = null; _player = null; return; }
            if (!League.Want()) return;
            if (now >= _checkAt)
            {
                // Re-checked every second: the profile's arrows move to another player in the same tile.
                _checkAt = now + 1f;
                var p = Fm.Context(_host, "player", out var where) ?? Fm.Context(_host, "person", out where);
                if (p == null) { if (_notes++ < 4) Out.Line("profilefill: no player binding above FM's sentence"); _checkAt = now + (_misses++ < 20 ? 0.05f : 5f); return; }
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
            if (!_built && (_got >= _asked || ScoreRule.Had(_values) || _still.Look(_got, now) && _got > 0 || now - _since > 1.5f))
            {
                var t = _values == null ? null : Hover.Template(_values);
                _pool = OtherLeagues.For(_whose, t);
                if (_pool == null)
                {
                    // their league's players in this position are being read, a second or two the first time
                    _next = now;
                    if (_full && now - _since > 0.3f)
                    {
                        if (_wait == null) (_waitBox, _wait) = Loader.Wait(_host, "", 180f, false);   // 0.10.18
                        string s = OtherLeagues.Reading(_whose, t);
                        if (_wait.text != s) _wait.text = s;
                    }
                    return;
                }
                try { _waitBox?.RemoveFromHierarchy(); } catch { }
                _wait = null; _waitBox = null;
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
        _asked = _got = 0; _still.Clear();
        _since = now;
        _whose = OtherLeagues.Ask(player, Handles);
        _pool = null;
        League.Asks(vals, (fi, what) =>
        {
            _asked++;
            try
            {
                Handles.Add(Fm.Request(player, what, v =>
                {
                    if (!float.IsNaN(vals[fi])) return;
                    _got++;
                    vals[fi] = (float)(Fm.Num(v) ?? double.NaN);
                    if (float.IsNaN(vals[fi])) vals[fi] = float.NegativeInfinity;
                }));
            }
            catch { _got++; }
        });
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
        // 23 Dec (as drawn): in the Performance Data tile no box within the tile's own
        if (!_full)
        {
            _panel.style.marginLeft = 12; _panel.style.marginRight = 12; _panel.style.marginTop = 6; _panel.style.marginBottom = 12;
            _panel.style.paddingLeft = 14; _panel.style.paddingRight = 14; _panel.style.paddingTop = 10; _panel.style.paddingBottom = 12;
            _panel.style.backgroundColor = KeyFindings.Hex(Olr.Well);
            KeyFindings.Border(_panel, 1, KeyFindings.Hex(Olr.Rule));
            KeyFindings.Radius(_panel, 6);
        }
        _host.hierarchy.Add(_panel);
        float h = _fitH > 0 ? _fitH : Estimate();
        var d = Content(h);
        if (d == "no template") { _fitting = false; }
        else
        {
            _panel.style.opacity = 0f;   // shown by Fit once the strip is the box's height
            _fitting = true; _fitTries = 0; _fitSince = Time.realtimeSinceStartup;
        }
        if (_notes++ < 12) Out.Line($"profilefill: built {d}, {_got}/{_asked} values, host {_host.layout}, strip {h:0} px high to start");
    }

    // The panel's content: FM's note (when FM has no report), then the data strip with its body h px high.
    private static string Content(float h)
    {
        _panel.Clear();
        Keep.Clear();
        if (!_full)
        {
            var note = KeyFindings.Lbl(_panel, "FM has too little analysis for its report yet. Outlier's view of the player's per-90 numbers so far:", 11.5f, KeyFindings.Muted);
            note.style.marginBottom = 6;
        }
        _h = h;
        var d = Hover.Fill(_panel, _values, Keep, h, _pool, Wide());
        _body = _panel.childCount > 0 ? _panel[_panel.childCount - 1] : null;   // Fill adds the body last
        return d;
    }

    private static float Wide() { try { float w = _host.contentRect.width; return float.IsNaN(w) ? 0f : w; } catch { return 0f; } }

    // The strip's height before layout: the host's content height less the header row (about 33 + 8), and where the panel has
    // a box of its own its margins (6 + 12), borders (2), padding (10 + 12) and FM's note (about 21).
    private static float Estimate()
    {
        float hh = float.NaN;
        try { hh = _host.contentRect.height; } catch { }
        if (float.IsNaN(hh) || hh < 100f) return _full ? 210f : 160f;
        float est = hh - 41f - (_full ? 0f : 18f + 2f + 22f + 21f);
        return Mathf.Floor(Mathf.Clamp(est, MinH, MaxH));
    }

    // Once laid out: the room the box leaves below the header (its content bottom less the body's top). A strip more
    // than 1.5 px off is rebuilt at that height (up to 3 times), then shown. Shown anyway after a second.
    private static void Fit(float now)
    {
        try
        {
            if (_panel == null || _body == null) { _fitting = false; return; }
            if (_panel.panel == null)
            {
                // off screen for now (the profile closed or is being rebuilt): never leave the strip invisible
                if (now - _fitSince > 1f) { _fitting = false; _panel.style.opacity = StyleKeyword.Null; }
                return;
            }
            var cr = _panel.contentRect;
            var bl = _body.layout;
            float avail = cr.y + cr.height - bl.y;
            bool laidOut = !float.IsNaN(avail) && cr.height > 20f && !float.IsNaN(bl.y);
            if (!laidOut && now - _fitSince < 1f) return;
            if (laidOut)
            {
                float want = Mathf.Floor(Mathf.Clamp(avail, MinH, MaxH));
                if (Mathf.Abs(want - _h) > 1.5f && _fitTries < 3 && now - _fitSince < 1f)
                {
                    _fitTries++;
                    Content(want);
                    return;
                }
                _fitH = _h;
            }
            _fitting = false;
            _panel.style.opacity = StyleKeyword.Null;
            if (_notes++ < 16)
                Out.Line(laidOut
                    ? $"profilefill: strip fitted: body {_h:0} px high, box content {cr.height:0.#} with the body starting {bl.y - cr.y:0.#} down, {avail - _h:0.#} px spare, {_fitTries} rebuild(s), pizza R up to {62f * _h / 176f:0.#}"
                    : "profilefill: strip shown unfitted (no layout within a second)");
        }
        catch (Exception e)
        {
            _fitting = false;
            try { if (_panel != null) _panel.style.opacity = StyleKeyword.Null; } catch { }
            if (_notes++ < 16) Out.Line("profilefill: fit: " + e.Message);
        }
    }
}
