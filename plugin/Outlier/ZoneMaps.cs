using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.67 (Nathan 15 Dec 19:27, on "Replace FM's Defensive Actions bars and Set Piece pitch map with Outlier versions?":
// "Yes, make Outlier versions"). The Data Hub's zone maps are drawn by Outlier, from FM's same data:
// - on FM's flat pitch (ZoneMapTile: "Defensive Actions" and the other zone maps), each zone is a bar rising from the
//   touchline, its height FM's figure (shares of one whole, as Defensive Actions', against the largest so the zones
//   compare at a glance; anything else against 100%), over Outlier's own pitch lines;
// - in the box (FirstContactZoneMapTile: "Set Piece First Contacts"), each zone of the penalty area is filled, on
//   Outlier's own penalty area (0.10.23: DrawBox);
// the box in the scale's colour for its share of balls won, the bars in steel
// (0.10.3: where the play is, not how good it is), with FM's figure on a chip. Each zone's place, figure and intensity are read from FM's own zone
// list as FM lays it out (ZoneMapSegmentSmall rows: SIStyleSetter > bar > SIText). FM's pitch picture and bars are
// out of sight from the moment FM binds the list (visibility on the picture, opacity on the bars, so FM's layout is
// kept), and Outlier's plot sits inside the picture. Values are printed, so there is no hover tip (Nathan 13 Dec
// 20:24). Only under the Data Hub's tab switch (Team/Player Analytics): not in a match, FM's cards or Outlier's own
// views. A map Outlier can't read within 3 s gets FM's back. Logged as "zones:".
// 0.7.70 (Nathan 20:08 "graph extended to fill the space"; coordinator 21:11 "let the graphs take the freed space"):
// on the flat pitch FM's zones are spread over the picture (ZoneText.Spread), so the plot fills it when Screens makes
// the picture bigger where the competition line is hidden (B71); FM's own zone row keeps its fixed item width.
internal static class ZoneMaps
{
    private enum Kind { Flat, Box }

    // a zone in the picture's own coordinates (plain floats: Unity's Rect members are game calls)
    private sealed class Zone
    {
        public float X0, Y0, X1, Y1, V;
        public int K;
        public string Label = "";
        public float W => X1 - X0;
        public float H => Y1 - Y0;
    }

    private sealed class Z
    {
        public Kind K;
        public VisualElement List, Pitch, Plot;
        public TextElement Title, Name; public Label Says;      // a flat map's: the tile's heading, FM's name of the graph, our line under the heading
        public float FirstSeen, ShownAt = -1f, HiddenAt, DirtyAt, NextRead, CheckAt, SettleUntil, EmptySince = -1f, NoClassSince = -1f;
        public bool Dirty = true, GivenBack, Counted, Faded, VisSaved, ClassOnSetter;
        public sbyte Elig = -1;
        public StyleKeyword VisKw = StyleKeyword.Null;
        public Visibility VisVal;
        public string Sig;
        public float W, H;                      // FM's picture
        public float AX0, AY0, AX1, AY1;        // FM's zone list in it
        public readonly List<object> Keep = new();
    }

    private const float HoldMax = 3f, FadeIn = 0.15f, CheckEvery = 0.5f, Settle = 5f, EmptyWait = 1.5f, ClassWait = 0.6f;
    private const string SwitchName = "DataHubTabsContent", PlotName = "olr-zones";
    private static readonly string[] PitchClasses = { "zonalmap_pitch-flat-288px", "zonalmap_pitch-432px", "zonalmap_pitch-zoom-188px", "zonalmap_pitch-zoom-thematic-large" };
    private static readonly string[] IntensityClass = { "", "zone-map-bar-intensity-1", "zone-map-bar-intensity-2", "zone-map-bar-intensity-3", "zone-map-bar-intensity-4", "zone-map-bar-intensity-5", "zone-map-bar-intensity-6", "zone-map-bar-intensity-7", "zone-map-bar-intensity-8" };
    private static readonly Dictionary<IntPtr, Z> Maps = new();
    private static readonly Held<bool> Rejected = new(60f, 2000);   // 0.7.78: holds each list (Held.cs)
    private static int _errNotes, _drawNotes, _backNotes, _sumNotes, _classNotes;

    // Outlier's colours (KeyFindings' palette, Charts' bands)
    private static Color Hex(uint rgb, float a = 1f) => KeyFindings.Hex(rgb, a);
    private static Color Surface => Hex(Olr.Well, 0.55f); private static Color LineCol => Hex(Olr.Edge, 0.95f); private static Color Track => new(1f, 1f, 1f, 0.035f);
    private static Color ChipBg => Hex(Olr.Well, 0.92f); private static Color ChipText => Hex(Olr.Text); private static Color Goal => Hex(Olr.Soft, 0.85f);
    private static Color BarColour(int k) => Hex(ZoneText.Share(k), 0.92f);

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.BindToData)),
            postfix: new HarmonyMethod(typeof(ZoneMaps), nameof(ListBound)));
        h.Patch(AccessTools.Method(typeof(WrappedObjectList), nameof(WrappedObjectList.BindToData)),
            postfix: new HarmonyMethod(typeof(ZoneMaps), nameof(WrappedBound)));
        h.Patch(AccessTools.Method(typeof(WrappedObjectList), nameof(WrappedObjectList.SetList)),
            postfix: new HarmonyMethod(typeof(ZoneMaps), nameof(WrappedBound)));
        Out.Line("zones: the Data Hub's zone maps (Defensive Actions, Set Piece First Contacts and the like) are drawn by Outlier, FM's out of sight from its first frame");
    }

    // FM binds a list: the zone list on the flat pitch, or the zone list inside the box picture
    private static void ListBound(StreamedListView __instance)
    {
        try { if (!MatchMode.Live && __instance != null && __instance.ClassListContains("zone_map_container")) See(__instance, Kind.Flat); else if (!MatchMode.Live && __instance != null && __instance.ClassListContains("olr-sp-said")) SetPiecePage.Bound(__instance); }
        catch (Exception e) { if (_errNotes++ < 6) Out.Line("zones: " + e.Message); }
    }

    private static void WrappedBound(WrappedObjectList __instance)
    {
        try { if (!MatchMode.Live && __instance != null && __instance.ClassListContains("first-contact-zone-bars") && !SetPiecePage.Pop(__instance)) See(__instance, Kind.Box); }
        catch (Exception e) { if (_errNotes++ < 6) Out.Line("zones: " + e.Message); }
    }

    private static bool IsPitch(VisualElement e)
    {
        if (e == null) return false;
        foreach (var c in PitchClasses) if (e.ClassListContains(c)) return true;
        return false;
    }

    // FM's pitch picture: on the flat pitch the zone list is the picture's sibling, in the box it is the picture's child.
    private static VisualElement PitchOf(VisualElement list, Kind k)
    {
        var parent = list.hierarchy.parent;
        if (parent == null) return null;
        if (k == Kind.Box) return IsPitch(parent) ? parent : null;
        for (int i = 0; i < parent.hierarchy.childCount; i++)
        {
            var s = parent.hierarchy[i];
            if (s != null && s.Pointer != list.Pointer && IsPitch(s)) return s;
        }
        return null;
    }

    private static void See(VisualElement list, Kind k)
    {
        var key = list.Pointer;
        float now = Time.realtimeSinceStartup;
        if (Rejected.Contains(key, now)) return;
        if (Maps.TryGetValue(key, out var z))
        {
            // FM bound it again (new data, a tile refilled): read again at once; FM's stays out of sight
            z.Dirty = true;
            z.DirtyAt = z.NextRead = now;
            z.SettleUntil = now + Settle;
            z.NoClassSince = -1f;
            if (z.GivenBack) { z.GivenBack = false; z.HiddenAt = now; }
            Hide(z);
            return;
        }
        var pitch = PitchOf(list, k);
        // a layout Outlier doesn't know, or (already on screen) outside the Data Hub's analytics: FM's stays
        if (pitch == null || (list.panel != null && !Eligible(list))) { Reject(key, list); return; }
        if (Maps.Count > 60) Prune();
        z = new Z
        {
            K = k, List = list, Pitch = pitch, FirstSeen = now, HiddenAt = now, DirtyAt = now, NextRead = now,
            SettleUntil = now + Settle, Elig = list.panel != null ? (sbyte)1 : (sbyte)-1,
        };
        Maps[key] = z;
        Hide(z);
        Fit(z);
        Captions.Seen(pitch, k == Kind.Box ? "box" : "flat");   // 0.7.68: its tile's competition line
    }

    // 0.17: in a tile Outlier places (TileRows) the picture is as large as its tile lets it be, in its own shape. Off: what else
    // the tile holds from top to bottom, FM's title, name, verdict and paddings (from the page's dumps: a flat map of 202 in a tile of
    // 321.6, a box of 168 in the same).
    private const float FlatOff = 120f, BoxOff = 153.5f, SideOff = 24f;

    private static void Fit(Z z)
    {
        if (!TileRows.Room(z.Pitch, out float w, out float h)) return;
        var (pw, ph) = z.K == Kind.Flat ? TileLayout.Fit(w - SideOff, h - FlatOff, 280f / 176f, 1.15f) : TileLayout.Fit(w - SideOff, h - BoxOff, 290f / 168f, 1.2f);
        z.Pitch.style.width = pw; z.Pitch.style.height = ph;
        for (var a = z.Pitch.hierarchy.parent; z.K == Kind.Flat && a != null; a = a.hierarchy.parent)
            if (a.ClassListContains("olr-zone-area")) { a.style.height = ph; break; }
        z.CheckAt = 0f;
    }

    internal static void Fit()
    {
        foreach (var z in Maps.Values) try { Fit(z); } catch (Exception e) { if (_errNotes++ < 6) Out.Line("zones: " + e.Message); }
    }

    private static void Reject(IntPtr key, VisualElement el)
    {
        Rejected.Set(key, el, true, Time.realtimeSinceStartup);
    }

    // FM's picture out of sight (Outlier's plot inside it sets its own visibility) and FM's bars too (opacity: FM's rows
    // may set their own visibility), each keeping its place in FM's layout.
    private static void Hide(Z z)
    {
        var v = z.Pitch.style.visibility;
        if (!z.VisSaved) { z.VisKw = v.keyword; z.VisVal = v.value; z.VisSaved = true; }
        if (v.keyword != StyleKeyword.Undefined || v.value != Visibility.Hidden) z.Pitch.style.visibility = Visibility.Hidden;
        var o = z.List.style.opacity;
        if (o.keyword != StyleKeyword.Undefined || o.value != 0f) z.List.style.opacity = 0f;
        if (z.K == Kind.Box) SetPieceNotes.Quiet(z.Pitch, true);
    }

    // Outlier lets go: FM's picture and bars back as FM had them.
    private static void GiveBack(Z z)
    {
        RemovePlots(z.Pitch);
        z.Plot = null;
        z.Sig = null;
        try
        {
            z.Pitch.style.visibility = z.VisSaved && z.VisKw == StyleKeyword.Undefined ? new StyleEnum<Visibility>(z.VisVal)
                : new StyleEnum<Visibility>(z.VisSaved ? z.VisKw : StyleKeyword.Null);
        }
        catch { }
        try { z.List.style.opacity = StyleKeyword.Null; } catch { }
        if (z.K == Kind.Box) SetPieceNotes.Quiet(z.Pitch, false);
        z.VisSaved = false;
    }

    private static void RemovePlots(VisualElement pitch)
    {
        try
        {
            for (int i = pitch.hierarchy.childCount - 1; i >= 0; i--)
            {
                var c = pitch.hierarchy[i];
                if (c != null && c.name == PlotName) c.RemoveFromHierarchy();
            }
        }
        catch { }
    }

    // Maps no longer on screen are forgotten: one Outlier drew keeps Outlier's drawing (it comes back with its page),
    // one it never drew gets FM's back.
    private static void Prune()
    {
        var gone = new List<IntPtr>();
        foreach (var kv in Maps)
        {
            try { if (kv.Value.List.panel != null) continue; } catch { }
            gone.Add(kv.Key);
        }
        foreach (var key in gone)
        {
            var z = Maps[key];
            if (z.Plot == null) { try { GiveBack(z); } catch { } }
            Maps.Remove(key);
        }
    }

    // Under the Data Hub's tab switch, and not in Key Findings, Outlier's own views, or one of FM's cards.
    private static bool Eligible(VisualElement e)
    {
        for (var a = e.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            string n = a.name ?? "";
            if (n == "olr-expand" || n == "olr-keyfindings" || n.EndsWith("_KeyFindings", StringComparison.Ordinal)) return false;
            if (a.TryCast<BaseCardTemplateImpl>() != null) return false;
            if (n == SwitchName || ManPage.Grid(a)) return true;
        }
        return false;
    }

    // ---- per screen, what the log proves: maps drawn, how soon, and frames that showed FM's map (should be 0) ----
    private static int _bDrawn, _bFm, _bBack, _bEmpty;
    private static float _bMin = float.MaxValue, _bMax, _bLast;

    // 0.19: is a map in this part of the page still to be drawn?
    internal static bool Drawing(VisualElement part)
    {
        foreach (var z in Maps.Values)
        {
            if (z.Plot != null || z.GivenBack || z.Elig == 0 || z.Pitch.panel == null || z.List.panel == null) continue;
            for (var a = z.Pitch.hierarchy.parent; a != null; a = a.hierarchy.parent) if (a.Pointer == part.Pointer) return true;
        }
        return false;
    }

    private static void Summary(float now, bool pending)
    {
        if ((_bDrawn == 0 && _bFm == 0 && _bBack == 0) || pending || now - _bLast < 0.6f) return;
        if (_sumNotes++ < 5)
            Out.Line($"zones: {_bDrawn} maps drawn by Outlier {(_bDrawn > 0 ? $"{_bMin:0}-{_bMax:0}" : "-")} ms after FM laid them out (FM's hidden from its bind){(_bEmpty > 0 ? $" ({_bEmpty} with no zones from FM)" : "")}; frames showing FM's map: {_bFm}{(_bBack > 0 ? $"; {_bBack} given back to FM after {HoldMax:0} s" : "")}");
        _bDrawn = _bFm = _bBack = _bEmpty = 0;
        _bMin = float.MaxValue; _bMax = 0;
    }

    public static void Tick(float now)
    {
        Rejected.Sweep(now);   // 0.7.78: turned-down lists let go by time, whatever screen is up
        if (Maps.Count == 0) return;
        bool pending = false, worked = false;
        int left = TileRows.Hidden ? 4 : 1;   // 0.19: quicker where the page isn't seen before all is there
        List<IntPtr> dead = null;
        foreach (var kv in Maps)
        {
            var z = kv.Value;
            try
            {
                if (z.GivenBack) continue;   // FM's own until FM binds it again
                if (!z.Dirty)
                {
                    // drawn: every 0.5 s, the picture's size and Outlier's plot still in it (and for 5 s after FM bound it,
                    // a full read again)
                    if (now < z.CheckAt || worked) continue;
                    z.CheckAt = now + CheckEvery;
                    if (z.List.panel == null) continue;   // its page is away
                    Named(z);
                    var l = z.Pitch.layout;
                    float lw = l.width, lh = l.height;
                    if (!float.IsNaN(lw) && (MathF.Abs(lw - z.W) > 0.5f || MathF.Abs(lh - z.H) > 0.5f) || now < z.SettleUntil || z.Plot == null || z.Plot.hierarchy.parent == null)
                    {
                        z.Dirty = true;
                        z.DirtyAt = z.NextRead = now;
                    }
                    else continue;
                }
                if (z.Plot == null)
                {
                    if (z.List.panel == null || z.Pitch.panel == null)
                    {
                        // bound but never shown: forgotten after 30 s, FM's given back in case it is shown later
                        if (now - z.FirstSeen > 30f) { GiveBack(z); (dead ??= new()).Add(kv.Key); }
                        continue;
                    }
                    if (z.Elig < 0) z.Elig = Eligible(z.List) ? (sbyte)1 : (sbyte)0;
                    if (z.Elig == 0)
                    {
                        // bound before it was on screen, and it turns out to be elsewhere: FM's
                        GiveBack(z);
                        Reject(kv.Key, z.List);
                        (dead ??= new()).Add(kv.Key);
                        continue;
                    }
                    var pl = z.Pitch.layout;
                    float pw = pl.width;
                    if (!float.IsNaN(pw) && pw > 0)
                    {
                        if (z.ShownAt < 0) z.ShownAt = now;
                        pending = true;
                        // the check, from what is on screen: FM's picture showing and no Outlier plot
                        if (z.Pitch.resolvedStyle.visibility == Visibility.Visible && z.Pitch.resolvedStyle.display != DisplayStyle.None) _bFm++;
                    }
                    else
                    {
                        // not on screen yet (not laid out, or its page hidden): read once it is; the 3 s hold starts then
                        z.HiddenAt = now;
                        continue;
                    }
                }
                if (now < z.NextRead || worked) continue;
                worked = --left <= 0;   // one map a frame
                Hide(z);
                var zones = Read(z, out string why);
                if (zones == null)
                {
                    if (z.Plot != null)
                    {
                        // Outlier's last drawing stays meanwhile; FM silent for 3 s: look again only at the next check
                        if (now - z.DirtyAt > HoldMax) { z.Dirty = false; z.CheckAt = now + CheckEvery; }
                        else z.NextRead = now + 0.1f;
                        continue;
                    }
                    if (now - z.HiddenAt > HoldMax)
                    {
                        // never readable: FM's map back rather than an empty tile
                        GiveBack(z);
                        z.GivenBack = true;
                        _bBack++; _bLast = now;
                        if (_backNotes++ < 3) Out.Line($"zones: FM's map given back after {HoldMax:0} s ({why})");
                    }
                    else z.NextRead = now + 0.02f;   // the other maps get their frames in between
                    continue;
                }
                if (zones.Count == 0)
                {
                    // FM may fill its list a moment after binding it; still empty after 1.5 s = no zones (FM shows an
                    // empty pitch too): Outlier's empty pitch
                    if (z.EmptySince < 0) z.EmptySince = now;
                    if (now - z.EmptySince < EmptyWait) { z.NextRead = now + 0.1f; continue; }
                }
                else z.EmptySince = -1f;
                if (zones.Exists(q => q.K == 0))
                {
                    // FM's intensity class can come a moment after its figure; after 0.6 s the figures set the colours
                    if (z.NoClassSince < 0) z.NoClassSince = now;
                    if (now - z.NoClassSince < ClassWait) { z.NextRead = now + 0.05f; continue; }
                    float max = 0;
                    foreach (var q in zones) max = MathF.Max(max, q.V);
                    foreach (var q in zones) q.K = ZoneText.StepByFigure(q.V, max);
                    if (_classNotes++ < 1) Out.Line("zones: FM's intensity was not on its zone bars; colours from FM's figures instead");
                }
                else z.NoClassSince = -1f;
                z.Dirty = false;
                z.CheckAt = now + CheckEvery;
                if (z.K == Kind.Flat && zones.Count > 0) SpreadFlat(z, zones);
                string sig = Sig(z, zones);
                if (sig == z.Sig && z.Plot != null && z.Plot.hierarchy.parent != null) continue;
                z.Sig = sig;
                Draw(z, zones);
                Named(z, ZoneText.Shares(Values(zones)));
                if (!z.Faded) { z.Faded = true; Fade.Reveal(z.Plot, FadeIn); }
                if (!z.Counted)
                {
                    z.Counted = true;
                    float ms = (now - (z.ShownAt >= 0 ? z.ShownAt : z.FirstSeen)) * 1000f;   // from the tile being laid out
                    _bDrawn++; _bLast = now;
                    if (zones.Count == 0) _bEmpty++;
                    if (ms < _bMin) _bMin = ms;
                    if (ms > _bMax) _bMax = ms;
                    if (_drawNotes++ < 3)
                    {
                        var parts = new List<string>();
                        foreach (var q in zones) parts.Add($"{q.Label} ({q.K})");
                        string how = z.K == Kind.Flat && zones.Count > 0 ? (ZoneText.Shares(Values(zones)) ? "; shares, bars against the largest" : "; bars against 100%") : "";
                        Out.Line($"zones: drawn by Outlier: {(z.K == Kind.Flat ? "pitch" : "box")} map {z.W:0}x{z.H:0}, {zones.Count} zones (FM's figure and intensity): {string.Join(", ", parts)}{how}; {ms:0} ms after FM laid it out");
                    }
                }
            }
            catch (Exception e)
            {
                (dead ??= new()).Add(kv.Key);
                if (_errNotes++ < 6) Out.Line("zones: " + e.Message);
                try { GiveBack(z); } catch { }   // never leave FM's map hidden under a half-built plot
            }
        }
        if (dead != null) foreach (var k in dead) Maps.Remove(k);
        Summary(now, pending);
    }

    // 0.7.70: FM's row of zones spread over the picture it sits in (ZoneText.Spread), in place
    private static void SpreadFlat(Z z, List<Zone> zones)
    {
        int n = zones.Count;
        float[] x0 = new float[n], y0 = new float[n], x1 = new float[n], y1 = new float[n];
        for (int i = 0; i < n; i++) { x0[i] = zones[i].X0; y0[i] = zones[i].Y0; x1[i] = zones[i].X1; y1[i] = zones[i].Y1; }
        if (!ZoneText.Spread(x0, y0, x1, y1, z.W, z.H)) return;
        for (int i = 0; i < n; i++) { zones[i].X0 = x0[i]; zones[i].Y0 = y0[i]; zones[i].X1 = x1[i]; zones[i].Y1 = y1[i]; }
    }

    private static float[] Values(List<Zone> zones)
    {
        var v = new float[zones.Count];
        for (int i = 0; i < v.Length; i++) v[i] = zones[i].V;
        return v;
    }

    private static string Sig(Z z, List<Zone> zones)
    {
        var sb = new StringBuilder(160);
        var ci = CultureInfo.InvariantCulture;
        sb.Append(z.W.ToString("0", ci)).Append('x').Append(z.H.ToString("0", ci));
        foreach (var q in zones)
            sb.Append('|').Append(q.Label).Append(':').Append(q.K).Append('@').Append(q.X0.ToString("0.0", ci)).Append(',').Append(q.Y0.ToString("0.0", ci))
              .Append(',').Append(q.X1.ToString("0.0", ci)).Append(',').Append(q.Y1.ToString("0.0", ci));
        return sb.ToString();
    }

    // FM's zones as FM laid them out: each SIStyleSetter in FM's list is one zone (ZoneMapSegmentSmall: its first child
    // is the bar, FM's intensity class zone-map-bar-intensity-N on it, FM's figure in the text inside). Null (with why)
    // while FM hasn't laid them out or written their figures; empty when FM's list has no zones.
    private static List<Zone> Read(Z z, out string why)
    {
        why = null;
        var pl = z.Pitch.layout;
        float pw = pl.width, ph = pl.height;
        if (float.IsNaN(pw) || pw < 40 || ph < 30) { why = "FM's pitch not laid out"; return null; }
        z.W = pw; z.H = ph;
        var rs = z.Pitch.resolvedStyle;
        float bl = rs.borderLeftWidth, bt = rs.borderTopWidth;
        var lb = z.List.worldBound;
        if (!Local(z.Pitch, lb, bl, bt, out z.AX0, out z.AY0, out z.AX1, out z.AY1) || z.AX1 - z.AX0 < 10 || z.AY1 - z.AY0 < 10) { why = "FM's zone list not laid out"; return null; }
        // walked every read: FM's list makes its rows as it lays itself out (more of them once it has its size)
        var setters = Setters(z.List);
        var zones = new List<Zone>(setters.Count);
        int unsized = 0;
        foreach (var s in setters)
        {
            if (s.resolvedStyle.display == DisplayStyle.None) continue;   // a row FM keeps aside
            var bar = s.hierarchy.childCount > 0 ? s.hierarchy[0] : s;
            var q = new Zone();
            // a row with no size (FM's spare rows sit in a hidden holder) or outside the list (scrolled away, which FM
            // clips) is not shown by FM either
            if (!Local(z.Pitch, bar.worldBound, bl, bt, out q.X0, out q.Y0, out q.X1, out q.Y1) || q.W < 2 || q.H < 2) { unsized++; continue; }
            if (q.X1 <= z.AX0 + 1f || q.X0 >= z.AX1 - 1f || q.Y1 <= z.AY0 + 1f || q.Y0 >= z.AY1 - 1f) continue;
            q.X0 = MathF.Max(q.X0, z.AX0); q.Y0 = MathF.Max(q.Y0, z.AY0); q.X1 = MathF.Min(q.X1, z.AX1); q.Y1 = MathF.Min(q.Y1, z.AY1);
            string t = TextOf(FirstText(bar, 0));
            if (t == null) { why = "FM's figures not written yet"; return null; }
            q.Label = t;
            q.V = ZoneText.Number(t);
            q.K = IntensityOf(z, bar, s);
            zones.Add(q);
        }
        if (zones.Count == 0 && unsized > 0) { why = "FM's zones not laid out"; return null; }
        // FM's order on screen: left to right (a column's zones top to bottom)
        zones.Sort((x, y) => MathF.Abs(x.X0 - y.X0) < 2f ? x.Y0.CompareTo(y.Y0) : x.X0.CompareTo(y.X0));
        return zones;
    }

    // A world rect in the picture's coordinates (Outlier's plot sits inside its border)
    private static bool Local(VisualElement pitch, Rect wb, float bl, float bt, out float x0, out float y0, out float x1, out float y1)
    {
        x0 = y0 = x1 = y1 = 0;
        var a = pitch.WorldToLocal(wb.min);
        var b = pitch.WorldToLocal(wb.max);
        if (float.IsNaN(a.x) || float.IsNaN(a.y) || float.IsNaN(b.x) || float.IsNaN(b.y)) return false;
        x0 = a.x - bl; y0 = a.y - bt; x1 = b.x - bl; y1 = b.y - bt;
        return x1 > x0 && y1 > y0;
    }

    // FM's zone rows in its list (bounded walk: the list holds a scroll view and one small template per zone)
    private static List<VisualElement> Setters(VisualElement list)
    {
        var found = new List<VisualElement>();
        var st = new Stack<(VisualElement, int)>();
        st.Push((list, 0));
        int seen = 0;
        while (st.Count > 0 && seen++ < 400)
        {
            var (e, d) = st.Pop();
            if (e == null || d > 12) continue;
            if (d > 0 && e.TryCast<SIStyleSetter>() != null) { found.Add(e); continue; }
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--) st.Push((e.hierarchy[i], d + 1));
        }
        return found;
    }

    private static int IntensityOf(Z z, VisualElement bar, VisualElement setter)
    {
        var first = z.ClassOnSetter ? setter : bar;
        var second = z.ClassOnSetter ? bar : setter;
        for (int k = 8; k >= 1; k--) if (first.ClassListContains(IntensityClass[k])) return k;
        for (int k = 8; k >= 1; k--) if (second.ClassListContains(IntensityClass[k])) { z.ClassOnSetter = !z.ClassOnSetter; return k; }
        return 0;
    }

    private static TextElement FirstText(VisualElement e, int d)
    {
        if (e == null || d > 4) return null;
        var t = e.TryCast<TextElement>();
        if (t != null) return t;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var f = FirstText(e.hierarchy[i], d + 1); if (f != null) return f; }
        return null;
    }

    // FM's figure as shown, else the text FM handed it before styling (SIText.m_preStyledText)
    private static string TextOf(TextElement te)
    {
        if (te == null) return null;
        string s = null;
        try { s = te.text; } catch { }
        if (string.IsNullOrWhiteSpace(s))
        {
            var si = te.TryCast<SIText>();
            if (si != null) { try { s = si.m_preStyledText; } catch { s = null; } }
        }
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = Fm.Text(ZoneText.StripTags(s));
        return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }

    // 0.21: FM heads every flat map "Team Analytics" and writes the graph's name under it, unlike all other graphs of the page. The name is
    // the tile's heading now, and in its old place, as high as it was, stands what the figures are and which way we play.
    private static void Named(Z z, bool? shares = null)
    {
        if (z.K != Kind.Flat) return;
        if (z.Title == null)
        {
            VisualElement column = null, tile = z.Pitch.hierarchy.parent;
            for (; tile != null && tile.name != "layout-tile-base-container"; tile = tile.hierarchy.parent) if (column == null && tile.name == "Frame") column = tile;
            var name = column != null && column.hierarchy.childCount > 2 ? column.hierarchy[0].TryCast<SIText>() : null;
            var title = tile?.Q("title-text", (string)null)?.TryCast<TextElement>();
            if (title == null || name == null || !name.ClassListContains("heading-md")) return;
            z.Title = title; z.Name = name;
            for (int i = column.hierarchy.childCount - 1; i >= 0; i--) if (column.hierarchy[i].name == SaysName) column.hierarchy[i].RemoveFromHierarchy();
            z.Says = KeyFindings.Lbl(column, "", 13.5f, Soft); z.Says.name = SaysName;
            var s = z.Says.style; s.height = 24.28f; s.marginBottom = 7.9f; s.flexShrink = 0f; s.whiteSpace = WhiteSpace.NoWrap; s.unityTextAlign = TextAnchor.MiddleLeft;
            z.Says.RemoveFromHierarchy(); column.hierarchy.Insert(2, z.Says);           // after FM's name and its competition line, which Captions finds by their places
        }
        string said = TextOf(z.Name);
        if (said == null) return;                                                       // not written yet: FM's heading stays till then
        string head = said.ToUpperInvariant();
        if (z.Title.text != head) z.Title.text = head;                                  // FM may write its own again
        if (z.Name.style.display.keyword != StyleKeyword.Undefined || z.Name.style.display.value != DisplayStyle.None) z.Name.style.display = DisplayStyle.None;
        if (shares is { } all) z.Says.text = (all ? "Share by area of the pitch" : "By area of the pitch") + ", attacking right  \u2192";
    }

    private const string SaysName = "olr-zone-says";

    // ---- Outlier's drawing ----
    private const float ChipH = 17f, ChipGap = 3f;

    private static void Draw(Z z, List<Zone> zones)
    {
        RemovePlots(z.Pitch);
        z.Plot = null;
        z.Keep.Clear();
        var plot = new VisualElement { name = PlotName };
        plot.pickingMode = PickingMode.Ignore;
        var s = plot.style;
        s.position = Position.Absolute;
        s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
        s.visibility = Visibility.Visible;   // FM's picture around it is out of sight
        z.Pitch.hierarchy.Add(plot);
        z.Plot = plot;
        float pw = z.W, ph = z.H;
        if (z.K == Kind.Box) { DrawBox(z, plot, zones); SetPieceNotes.Under(z.Pitch, Values(zones)); return; }
        // the pitch lines' area: where FM's zones are (Outlier's lines follow them exactly)
        float ax0 = z.AX0, ay0 = z.AY0, ax1 = z.AX1, ay1 = z.AY1;
        if (zones.Count > 0)
        {
            ax0 = ay0 = float.MaxValue; ax1 = ay1 = float.MinValue;
            foreach (var q in zones) { ax0 = MathF.Min(ax0, q.X0); ay0 = MathF.Min(ay0, q.Y0); ax1 = MathF.Max(ax1, q.X1); ay1 = MathF.Max(ay1, q.Y1); }
        }
        else
        {
            // no zones from FM: Outlier's empty pitch over the picture as a full one would be (0.7.70)
            ax0 = 0f; ax1 = pw;
            ay1 = MathF.Max(ay1, ph - MathF.Max(ay0, 0f));
        }
        var tops = new float[zones.Count];
        var h = ZoneText.BarHeights(Values(zones), Heights(zones), ChipH + ChipGap + 2f, 3f);
        for (int i = 0; i < zones.Count; i++) tops[i] = zones[i].Y1 - h[i];
        KeyFindings.Paint(plot, (p, r) =>
        {
            FlatPitch(p, pw, ph, ax0, ay0, ax1, ay1);
            for (int i = 0; i < zones.Count; i++)
            {
                var q = zones[i];
                Box(p, q.X0, q.Y0, q.X1, q.Y1, Track, 2f);
                if (q.Y1 - tops[i] > 0) Box(p, q.X0, tops[i], q.X1, q.Y1, BarColour(q.K), 2.5f, true);
            }
        }, z.Keep);
        // FM's figures on Outlier chips: above each bar, or inside its top if there is no room above
        for (int i = 0; i < zones.Count; i++)
        {
            var q = zones[i];
            Chip(plot, q, ZoneText.ChipTop(q.Y0, q.Y1, tops[i], ChipH, ChipGap));
        }
    }

    // 0.10.23 (Nathan 23 Dec 00:17, Set Piece Analysis: the sentence ran over the pitch's foot, the figures had no key). The
    // half pitch gave the three zones a sixth of the picture. The picture now holds a line saying what the figures are, then
    // the penalty area alone, as large as it fits (ZoneText.BoxPlan), each zone named and coloured by its share on the scale
    // whose key stands beside the tabs.
    private static void DrawBox(Z z, VisualElement plot, List<Zone> zones)
    {
        float pw = z.W, ph = z.H;
        bool told = SetPieceNotes.On && SetPieceNotes.Page(z.Pitch);        // the page of set pieces says under the map what it shows
        var b = ZoneText.BoxPlan(pw, ph, told ? 0f : KeyH);
        float lw = z.AX1 - z.AX0, lh = z.AY1 - z.AY0;
        foreach (var q in zones)   // FM's zones keep their shares of its list, which is its penalty area
        {
            q.X0 = b.X0 + (q.X0 - z.AX0) / lw * (b.X1 - b.X0); q.X1 = b.X0 + (q.X1 - z.AX0) / lw * (b.X1 - b.X0);
            q.Y0 = b.Y0 + (q.Y0 - z.AY0) / lh * (b.Y1 - b.Y0); q.Y1 = b.Y0 + (q.Y1 - z.AY0) / lh * (b.Y1 - b.Y0);
        }
        KeyFindings.Paint(plot, (p, r) =>
        {
            foreach (var q in zones) Box(p, q.X0 + 1.5f, q.Y0 + 1.5f, q.X1 - 1.5f, q.Y1 - 1.5f, Hex(Scale.Band((int)MathF.Round(q.V)), 0.42f), 3f);
            BoxPitch(p, pw, b);
        }, z.Keep);
        var key = KeyFindings.Lbl(plot, told ? "" : "% of first contacts won in each zone", 12f, Soft);
        var ks = key.style;
        ks.position = Position.Absolute; ks.left = 0; ks.right = 0; ks.top = 0; ks.height = KeyH - 4f;
        ks.whiteSpace = WhiteSpace.NoWrap;
        ks.unityTextAlign = pw > 400f ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;   // a narrow picture stands in from the tile's title
        for (int i = 0; i < zones.Count; i++)
        {
            var q = zones[i];
            string name = ZoneText.BoxZone(i, zones.Count);
            float all = name == null ? ChipH : ChipH + NameH, top = (q.Y0 + q.Y1 - all) / 2f + 4f;   // under the six-yard line's middle
            Chip(plot, q, top);
            if (name == null) continue;
            var l = KeyFindings.Lbl(plot, name, 11f, ChipText);
            var ls = l.style;
            ls.position = Position.Absolute; ls.left = q.X0; ls.width = q.W; ls.top = top + ChipH; ls.height = NameH;
            ls.whiteSpace = WhiteSpace.NoWrap;
            ls.unityTextAlign = TextAnchor.MiddleCenter;
        }
    }

    private const float KeyH = 22f, NameH = 18f;
    private static Color Soft => Hex(Olr.Soft);

    private static void Chip(VisualElement plot, Zone q, float top)
    {
        var col = new VisualElement();
        col.pickingMode = PickingMode.Ignore;
        var cs = col.style;
        cs.position = Position.Absolute;
        cs.left = q.X0; cs.width = q.W; cs.top = top; cs.height = ChipH;
        cs.flexDirection = FlexDirection.Row;
        cs.justifyContent = Justify.Center;
        cs.alignItems = Align.Center;
        plot.Add(col);
        var chip = new VisualElement();
        chip.pickingMode = PickingMode.Ignore;
        var ch = chip.style;
        ch.height = ChipH; ch.paddingLeft = 5; ch.paddingRight = 5; ch.flexShrink = 0;
        ch.backgroundColor = ChipBg;
        ch.justifyContent = Justify.Center;
        ch.alignItems = Align.Center;
        KeyFindings.Radius(chip, 4);
        col.Add(chip);
        var l = KeyFindings.Lbl(chip, q.Label, 11.5f, ChipText, true);
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        l.style.whiteSpace = WhiteSpace.NoWrap;
    }

    private static float[] Heights(List<Zone> zones)
    {
        var v = new float[zones.Count];
        for (int i = 0; i < v.Length; i++) v[i] = zones[i].H;
        return v;
    }

    private static Vector2 V(float x, float y) => new(x, y);

    private static void Box(Painter2D p, float x0, float y0, float x1, float y1, Color c, float radius, bool topOnly = false)
    {
        if (x1 - x0 <= 0 || y1 - y0 <= 0) return;
        p.fillColor = c;
        Rounded(p, x0, y0, x1, y1, radius, topOnly);
        p.Fill();
    }

    private static void Rounded(Painter2D p, float x0, float y0, float x1, float y1, float radius, bool topOnly)
    {
        float rr = MathF.Min(radius, MathF.Min((x1 - x0) / 2f, (y1 - y0) / 2f));
        p.BeginPath();
        p.MoveTo(V(x0 + rr, y0));
        p.LineTo(V(x1 - rr, y0));
        p.ArcTo(V(x1, y0), V(x1, y0 + rr), rr);
        if (topOnly) p.LineTo(V(x1, y1));
        else { p.LineTo(V(x1, y1 - rr)); p.ArcTo(V(x1, y1), V(x1 - rr, y1), rr); }
        if (topOnly) p.LineTo(V(x0, y1));
        else { p.LineTo(V(x0 + rr, y1)); p.ArcTo(V(x0, y1), V(x0, y1 - rr), rr); }
        p.LineTo(V(x0, y0 + rr));
        p.ArcTo(V(x0, y0), V(x0 + rr, y0), rr);
        p.ClosePath();
    }

    private static void Stroke(Painter2D p, float x0, float y0, float x1, float y1)
    {
        p.BeginPath();
        p.MoveTo(V(x0, y0)); p.LineTo(V(x1, y0)); p.LineTo(V(x1, y1)); p.LineTo(V(x0, y1));
        p.ClosePath();
        p.Stroke();
    }

    private static void Line(Painter2D p, float x0, float y0, float x1, float y1) { p.BeginPath(); p.MoveTo(V(x0, y0)); p.LineTo(V(x1, y1)); p.Stroke(); }

    private static void Spot(Painter2D p, float x, float y, float r)
    {
        p.fillColor = LineCol;
        p.BeginPath();
        p.Arc(V(x, y), r, Angle.Degrees(0), Angle.Degrees(360));
        p.ClosePath();
        p.Fill();
    }

    // A whole pitch lying flat (goals left and right) on the picture's surface, to scale (105 x 68 m) in the area FM's
    // zones cover.
    private static void FlatPitch(Painter2D p, float pw, float ph, float ax0, float ay0, float ax1, float ay1)
    {
        Box(p, 0, 0, pw, ph, Surface, 3f);
        if (ax1 - ax0 < 20 || ay1 - ay0 < 20) { ax0 = 4; ay0 = 4; ax1 = pw - 4; ay1 = ph - 4; }
        float x0 = ax0 + 0.5f, y0 = ay0 + 0.5f, x1 = ax1 - 0.5f, y1 = ay1 - 0.5f;
        float sx = (x1 - x0) / 105f, sy = (y1 - y0) / 68f, cx = (x0 + x1) / 2f, cy = (y0 + y1) / 2f;
        p.strokeColor = LineCol;
        p.lineWidth = 1f;
        Stroke(p, x0, y0, x1, y1);
        Line(p, cx, y0, cx, y1);
        p.BeginPath(); p.Arc(V(cx, cy), 9.15f * (sx + sy) / 2f, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); p.Stroke();
        Spot(p, cx, cy, 1.4f);
        float a = MathF.Acos((16.5f - 11f) / 9.15f) * 180f / MathF.PI;   // the D: the 9.15 m circle round the spot, outside the area
        for (int side = -1; side <= 1; side += 2)
        {
            float gx = side < 0 ? x0 : x1;
            float bx = gx - side * 16.5f * sx, ex = gx - side * 5.5f * sx, px = gx - side * 11f * sx;
            float bh = 40.32f * sy / 2f, eh = 18.32f * sy / 2f, gh = 7.32f * sy / 2f;
            Stroke(p, MathF.Min(gx, bx), cy - bh, MathF.Max(gx, bx), cy + bh);
            Stroke(p, MathF.Min(gx, ex), cy - eh, MathF.Max(gx, ex), cy + eh);
            Spot(p, px, cy, 1.2f);
            p.BeginPath();
            if (side < 0) p.Arc(V(px, cy), 9.15f * sx, Angle.Degrees(-a), Angle.Degrees(a));
            else p.Arc(V(px, cy), 9.15f * sx, Angle.Degrees(180f - a), Angle.Degrees(180f + a));
            p.Stroke();
            p.strokeColor = Goal; p.lineWidth = 2f;
            Line(p, gx, cy - gh, gx, cy + gh);
            p.strokeColor = LineCol; p.lineWidth = 1f;
        }
    }

    // The penalty area (40.32 x 16.5 m) hanging from a goal line across the picture, with the six-yard box, the spot, the D
    // and the goal to its scale
    private static void BoxPitch(Painter2D p, float pw, ZoneText.Plan b)
    {
        float m = b.Metre, cx = (b.X0 + b.X1) / 2f, y0 = b.Y0, sy = y0 + 11f * m, rr = 9.15f * m;
        p.strokeColor = LineCol;
        p.lineWidth = 1f;
        Line(p, 0, y0, pw, y0);
        Stroke(p, b.X0, y0, b.X1, b.Y1);
        float ew = 9.16f * m;
        Stroke(p, cx - ew, y0, cx + ew, y0 + 5.5f * m);
        Spot(p, cx, sy, 1.2f);
        float a = MathF.Asin(5.5f / 9.15f) * 180f / MathF.PI;
        p.BeginPath(); p.Arc(V(cx, sy), rr, Angle.Degrees(a), Angle.Degrees(180f - a)); p.Stroke();
        p.strokeColor = Goal; p.lineWidth = 2f;
        Line(p, cx - 3.66f * m, y0, cx + 3.66f * m, y0);
        p.strokeColor = LineCol; p.lineWidth = 1f;
    }
}
