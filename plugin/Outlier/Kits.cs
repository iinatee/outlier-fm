using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Fixture Schedule match report (rework thread's MatchReportTile_8x4, remapper #OlrKits): the split bars
// take each club's primary colour. When the two primaries are too close to tell apart, the away halves take
// the away club's secondary colour, or neutral slate #5B6B80 if that also clashes or is near-white.
// Applied inline on the away-half setters (under #custom-slidable-bar-right) once the tile has bound.
// Logged as "kits:".
internal static class Kits
{
    private static readonly Dictionary<IntPtr, float> Seen = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static int _notes, _applyNotes, _seenNotes, _tileNotes;
    private static void Note(string s) { if (_notes++ < 30) Out.Line("kits: " + s); }
    private static readonly Color Slate = new(0x5B / 255f, 0x6B / 255f, 0x80 / 255f, 1f);

    // 0.7.39 (A1214-D08 attempt 2, B10: no "kits:" line at all, so no element named OlrKits was ever met): the
    // match report block FM names #MatchReport is the anchor now; the remapper is also accepted by its class.
    public static bool Wants(VisualElement e) => Wants(e, e.name);
    // 0.7.78: the census's one read of the name
    // 0.7.79: the row class is looked for only below a match report tile the census walk has met (the check was a call
    // into the game and a new game string for every element of every screen); the report's rows are all inside it
    public static bool Wants(VisualElement e, string name) => name == "OlrKits" || name == "MatchReport"
        || Census.InMatchReport && e.ClassListContains("olr-mr-row") && Fm.Cls(e).Contains("BindingRemapper");

    public static void Notice(VisualElement tile)
    {
        float now = Time.realtimeSinceStartup;
        bool first = !Seen.TryGetValue(tile.Pointer, out var at);
        if (!first && now - at < 4f) return;
        if (Seen.Count > 200) Seen.Clear();
        Seen[tile.Pointer] = now;
        // 0.7.63: no remapper listing (a type-name lookup on every element of the tile: B60's 19.5 ms census frame)
        if (first && _tileNotes++ < 6) Note($"match report tile #{tile.name} found ({tile.worldBound.width:0}x{tile.worldBound.height:0})");
        var homes = new List<VisualElement>(); var aways = new List<VisualElement>();
        int setters = 0;
        foreach (var e in Walk(tile, 0))
        {
            bool l = e.name == "custom-slidable-bar-left", r = e.name == "custom-slidable-bar-right";
            if (!l && !r) continue;
            foreach (var c in Walk(e, 0))
            {
                if (!(c.ClassListContains("base-template-grow") && Fm.Cls(c).Contains("SIStyleSetter"))) continue;
                setters++;
                // 0.7.38 (A1214-D08): the setter itself can stay transparent; FM's colour lands on the bar child
                // (.left-right-progress-bar-child). The coloured element is the one read and recoloured.
                var k = Carrier(c);
                if (k != null) (l ? homes : aways).Add(k);
            }
        }
        if (homes.Count == 0 || aways.Count == 0)
        {
            Exit(tile, $"tile found, {setters} kit setters under the bar halves, coloured halves: home {homes.Count}, away {aways.Count}; nothing to compare yet");
            return;
        }
        // FM's own colour (our inline override cleared first, so the comparison sees the club colours).
        Color home = homes[0].resolvedStyle.backgroundColor;
        Color away = FmColour(aways[0]);
        bool clash = Clash(home, away);
        if (_seenNotes++ < 4) Note($"match report bars: home {Hex(home)} x{homes.Count}, away {Hex(away)} x{aways.Count} -> {(clash ? "CLASH" : "distinct")}");
        if (!clash) { Clear(aways); return; }
        var fx = Fm.Context(tile, "fixture", out _);
        if (fx == null) { Exit(tile, "no fixture value on the tile; away halves go slate"); Apply(aways, Slate, "slate (no fixture value)", home, away); return; }
        bool done = false;
        Handles.Add(Fm.Request(fx, "AwayTeam.Club.SecondaryColor", v =>
        {
            if (done) return;
            done = true;
            var c2 = Parse(v, out string raw);
            if (c2 == null) { Apply(aways, Slate, $"slate (secondary unreadable: {raw})", home, away); return; }
            var s = c2.Value;
            bool white = s.r > 0.85f && s.g > 0.85f && s.b > 0.85f;
            if (Clash(home, s) || white) Apply(aways, Slate, $"slate (secondary {Hex(s)} {(white ? "near-white" : "also clashes")})", home, away);
            else Apply(aways, s, $"away secondary {Hex(s)}", home, away);
        }));
        if (Handles.Count > 200) Fm.Release(Handles);
    }

    // The element that shows a half's colour: the setter, else its first descendant with a visible background.
    private static VisualElement Carrier(VisualElement setter)
    {
        foreach (var e in Walk(setter, 0))
            if (e.resolvedStyle.backgroundColor.a >= 0.05f || _applied.ContainsKey(e.Pointer)) return e;
        return null;
    }

    // Once per tile (and once more if the reason changes): why the rule did not run.
    private static readonly Dictionary<IntPtr, string> Exits = new();
    private static void Exit(VisualElement tile, string why)
    {
        if (Exits.TryGetValue(tile.Pointer, out var w) && w == why) return;
        Exits[tile.Pointer] = why;
        if (Exits.Count > 50) Exits.Clear();
        Note(why);
    }

    // FM's colour for an away half: if we recoloured it and FM hasn't since, the colour FM had before.
    private static Color FmColour(VisualElement e)
    {
        var now = e.resolvedStyle.backgroundColor;
        if (_applied.TryGetValue(e.Pointer, out var ours) && Near(now, ours) && _fm.TryGetValue(e.Pointer, out var fm)) return fm;
        _applied.Remove(e.Pointer);
        return now;
    }
    private static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;
    private static readonly Dictionary<IntPtr, Color> _applied = new();
    private static readonly Dictionary<IntPtr, Color> _fm = new();

    private static void Apply(List<VisualElement> aways, Color c, string why, Color home, Color away)
    {
        foreach (var a in aways)
        {
            if (!_applied.ContainsKey(a.Pointer)) _fm[a.Pointer] = a.resolvedStyle.backgroundColor;
            a.style.backgroundColor = c;
            _applied[a.Pointer] = c;
        }
        if (_applyNotes++ < 8) Note($"primaries clash (home {Hex(home)}, away {Hex(away)}): {aways.Count} away halves -> {why}");
    }

    private static void Clear(List<VisualElement> aways)
    {
        foreach (var a in aways)
            if (_applied.Remove(a.Pointer) && _fm.TryGetValue(a.Pointer, out var fm)) a.style.backgroundColor = fm;
    }

    // Close in RGB (distance under ~60 of 255) or same hue family at similar lightness.
    private static bool Clash(Color a, Color b)
    {
        float dr = (a.r - b.r) * 255, dg = (a.g - b.g) * 255, db = (a.b - b.b) * 255;
        if (Mathf.Sqrt(dr * dr + dg * dg + db * db) < 60f) return true;
        Color.RGBToHSV(a, out var ha, out var sa, out var va);
        Color.RGBToHSV(b, out var hb, out var sb, out var vb);
        float dh = Mathf.Abs(ha - hb); dh = Mathf.Min(dh, 1 - dh);
        return sa > 0.25f && sb > 0.25f && dh < 0.04f && Mathf.Abs(va - vb) < 0.15f;
    }

    internal static Color? Parse(SI.Core.TypedValue v, out string raw)
    {
        raw = Fm.Describe(v);
        try
        {
            var o = v?.Get();
            if (o != null)
            {
                try { var c = o.Unbox<Color>(); return c; } catch { }
                try { var c32 = o.Unbox<Color32>(); return (Color)c32; } catch { }
            }
        }
        catch { }
        var m = Regex.Match(raw ?? "", @"#?([0-9A-Fa-f]{6})\b");
        if (m.Success && ColorUtility.TryParseHtmlString("#" + m.Groups[1].Value, out var h)) return h;
        var f = Regex.Matches(raw ?? "", @"\d+(\.\d+)?");
        if (f.Count >= 3)
        {
            float x = float.Parse(f[0].Value, CultureInfo.InvariantCulture), y = float.Parse(f[1].Value, CultureInfo.InvariantCulture), z = float.Parse(f[2].Value, CultureInfo.InvariantCulture);
            if (x <= 1 && y <= 1 && z <= 1 && raw.Contains(".")) return new Color(x, y, z, 1);
            if (x <= 255 && y <= 255 && z <= 255) return new Color(x / 255f, y / 255f, z / 255f, 1);
        }
        return null;
    }

    private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth)
    {
        if (e == null || depth > 40) yield break;
        yield return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1)) yield return c;
    }
}
