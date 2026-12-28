using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FM.UI;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.68, the owner 15 Dec 20:08: "If all graphs are Eredivise, can 'Eredivise, This Season' be removed and the graph
// extended to fill the additional space? that would also fix the cut off icons on the scatter graphs."
// On a Data Hub tab page (under FM's DataHubTabsContent switch; not Key Findings, Outlier's views or FM's cards), each
// graph tile's competition line is hidden while every tile on the page that has one shows the same line. Its parent
// gets the class olr-nocaption, which the skin uses (Screens, ultrawide.uss) to let a scatter chart take the freed
// height, up to 132 units; a pizza's frame grows by itself and a zone map moves up. One tile with another competition
// on the page shows every line again.
// The lines are found from the graphs Outlier already watches (Projection: scatters and pizzas; ZoneMaps: pitches),
// and hidden before Outlier first draws the graph (Projection waits the frame the layout needs), so the usual case has
// no jump: a line is hidden from first sight unless another tile on the page already shows a different one.
// 0.7.69 (owner 21:11: "You also might as well remove 'Eredivise...' from Team analytics"; the 0.7.68 log said the
// team page's tiles showed different competitions: 'Eredivisie, This Season' on 21 and ''Eredivisie'', This Season on
// 4, and no pizza was counted):
//  * lines are compared without quote marks: FM writes a zone map's line as ''[competition]'', [period] (the text
//    function of ZoneMapTile_4x4), drawn as "Eredivisie", This Season: the same competition as the other tiles';
//  * a graph first seen before it was in its tile (the team pizzas: FM makes their names while the tile is still on its
//    way into the grid) is handed over again by Projection when it draws it, and a graph on screen but not yet under
//    its page and tile is looked at again for a second.
internal static class Captions
{
    public const string NoCaption = "olr-nocaption";
    private const string SwitchName = "DataHubTabsContent";
    private const float CheckEvery = 0.25f, PendingMax = 10f;

    private sealed class Cap
    {
        public VisualElement Text, Parent, Chart, Box;
        public string Kind, Last;
        public bool Hidden;
    }

    private sealed class Pg
    {
        public VisualElement Page;
        public string Name;
        public readonly List<Cap> Caps = new();
        public bool Mixed, Logged, SizeLogged;
        public string Common;
        public float CheckAt, SizeAt, GoneAt = -1f;
        public uint Ver;   // 0.7.81: the panel's version after the last look at the page (0: look again)
    }

    private static readonly Dictionary<IntPtr, Pg> Pages = new();
    private static readonly Dictionary<IntPtr, Cap> ByText = new();
    private static readonly List<(VisualElement El, string Kind, float At)> Pending = new();
    private static readonly Dictionary<IntPtr, int> Changed = new();
    private static readonly HashSet<IntPtr> Done = new();   // graphs placed, or found to have no line here
    private static readonly Regex Tags = new("<[^>]*>", RegexOptions.Compiled);
    private static readonly Regex Quotes = new("[\"'\u2018\u2019\u201A\u201B\u201C\u201D\u201E\u00AB\u00BB`\u00B4]", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);
    private const float RetryFor = 1f, HoldFor = 0.5f;
    private static int _notes, _sizeNotes, _errNotes, _missNotes;
    private static void Note(string s) { if (_notes++ < 10) Out.Line("captions: " + s); }   // 0.7.69: 10 (6 were all used by 0.7.68's run)

    // From Projection (a scatter or pizza first seen) and ZoneMaps (a pitch first seen): its tile's line is looked for
    // once the graph is on screen.
    public static void Seen(VisualElement chart, string kind)
    {
        try
        {
            if (chart == null || MatchMode.Live) return;
            Done.Remove(chart.Pointer);   // a new graph (FM may reuse an old one's address): looked at afresh
            foreach (var (el, _, _) in Pending) if (el.Pointer == chart.Pointer) return;   // already waiting
            if (Pending.Count >= 120) Pending.RemoveAt(0);
            Pending.Add((chart, kind, Time.realtimeSinceStartup));
        }
        catch { }
    }

    // Projection asks before it draws a graph: true in the frame a line above it was hidden or shown and the next
    // (the graph's new size comes with the layout after it), and while its line is still to be looked for.
    public static bool Settling(VisualElement chart)
    {
        if (chart == null) return false;
        var key = chart.Pointer;
        if (Changed.TryGetValue(key, out var f) && Beat.Count - f < 2) return true;
        float now = Time.realtimeSinceStartup;
        foreach (var (el, _, at) in Pending) if (el.Pointer == key) return now - at < HoldFor;   // never holds a graph long
        return false;
    }

    // Projection, about to draw a graph in its tile: true when its line has been looked for (placed, or none there), or
    // is waiting to be.
    public static bool Known(VisualElement chart)
    {
        if (chart == null) return true;
        var key = chart.Pointer;
        if (Done.Contains(key)) return true;
        foreach (var (el, _, _) in Pending) if (el.Pointer == key) return true;
        return false;
    }

    // 0.7.84: the competition and period line of a graph's tile ("Eredivisie, This Season") as it reads now, null when
    // none is known for it (yet) or it reads nothing at the moment. LeagueFigures keeps the clubs' figures by it.
    // (Review: not the line as last checked, which is up to 0.25 s old: a tile FM changed in place would have fed its
    // new figures under the old line.)
    public static string LineOf(VisualElement chart)
    {
        if (chart == null) return null;
        var key = chart.Pointer;
        foreach (var kv in Pages)
            foreach (var c in kv.Value.Caps)
                if (c.Chart != null && c.Chart.Pointer == key) return TextOf(c.Text);
        return null;
    }

    public static void Tick(float now)
    {
        if (Pending.Count > 0) Resolve(now);
        if (Pages.Count == 0) return;
        List<IntPtr> gone = null;
        foreach (var kv in Pages)
        {
            var pg = kv.Value;
            try
            {
                // off screen (the Data Hub left): kept 2 minutes, in case FM puts the same page back (its lines keep
                // the state they had, and are read again once it is back)
                if (pg.Page.panel == null)
                {
                    if (pg.GoneAt < 0) pg.GoneAt = now;
                    else if (now - pg.GoneAt > 120f) (gone ??= new()).Add(kv.Key);
                    continue;
                }
                pg.GoneAt = -1f;
                if (now >= pg.SizeAt && pg.SizeAt > 0) LogSizes(pg);
                if (now < pg.CheckAt) continue;
                pg.CheckAt = now + (HubKeep.Within(pg.Page) ? 2f : CheckEvery);
                // 0.7.81 (0.7.80 run: 1.5 MB of garbage a minute on a still page): nothing at all on screen has changed since
                // the last look (the panel's version counts every text, style, layout and hierarchy change), so this one
                // would find the same; a line added since (Place) clears it
                uint v = Ui.Ver(pg.Page);
                if (v != 0 && v == pg.Ver) continue;
                if (pg.Page.resolvedStyle.display == DisplayStyle.None) { pg.Ver = v; continue; }   // FM's tab switch shows another page
                Check(pg, now);
                pg.Ver = Ui.Ver(pg.Page);   // after its own changes, if it made any
            }
            catch (Exception e) { if (_errNotes++ < 3) Out.Line("captions: " + e.Message); }
        }
        if (gone != null)
            foreach (var k in gone)
            {
                foreach (var c in Pages[k].Caps) ByText.Remove(c.Text.Pointer);
                Pages.Remove(k);
            }
        if (Changed.Count > 300) Changed.Clear();
    }

    // Graphs seen since the last frame: the ones on screen now are placed (page, tile, line); the rest wait (10 s).
    // At most 0.6 ms a frame (a climb from a graph to its page is ~25 elements); Projection draws one graph a frame and
    // waits for the ones still here.
    private static readonly System.Diagnostics.Stopwatch Sw = new();
    private static void Resolve(float now)
    {
        Sw.Restart();
        for (int i = 0; i < Pending.Count && Sw.Elapsed.TotalMilliseconds < 0.6; i++)
        {
            var (el, kind, at) = Pending[i];
            bool done = true;
            try
            {
                if (el.panel == null) done = now - at > PendingMax;
                else done = Place(el, kind, now) || now - at > RetryFor;   // on screen but not in its tile yet: again next frame
            }
            catch (Exception e) { if (_errNotes++ < 3) Out.Line("captions: " + e.Message); }
            if (done) { Pending.RemoveAt(i); i--; }
        }
    }

    // True when the graph is settled here (its line placed, or none to place); false when it is not under its page and
    // tile yet.
    private static bool Place(VisualElement chart, string kind, float now)
    {
        // the page (the tab switch's child the graph is in), and nothing of Outlier's or one of FM's cards on the way
        VisualElement page = null, tile = null;
        string tab = null;
        if (Done.Count > 4000) Done.Clear();
        for (var a = chart.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            string n = a.name ?? "";
            if (n == "olr-expand" || n == "olr-keyfindings" || n.EndsWith("_KeyFindings", StringComparison.Ordinal)) { Done.Add(chart.Pointer); return true; }
            if (a.TryCast<BaseCardTemplateImpl>() != null) { Done.Add(chart.Pointer); return true; }
            if (tile == null && n == "layout-tile-base-container") tile = a;
            if (tab == null)
            {
                if (ManPage.Grid(a)) { tab = "a player's own page"; page = a; break; }
                if (n.Contains("PlayerAnalytics")) tab = "player analytics";
                else if (n.Contains("TeamAnalysis") || n.Contains("TeamAnalytics")) tab = "team analytics";
            }
            var par = a.hierarchy.parent;
            if (par != null && par.name == SwitchName) { page = a; break; }
        }
        if (page == null || tile == null) return false;
        Done.Add(chart.Pointer);
        var cap = Find(chart, tile, kind);
        if (cap == null)
        {
            if (_missNotes++ < 2) Out.Line($"captions: no competition line found in a {kind} tile (FM's layout not the one this was written for); left as it is");
            return true;
        }
        if (ByText.TryGetValue(cap.Text.Pointer, out var known)) { known.Chart = chart; return true; }   // the tile bound again
        if (!Pages.TryGetValue(page.Pointer, out var pg))
        {
            pg = new Pg { Page = page, Name = tab ?? (string.IsNullOrEmpty(page.name) ? "a Data Hub page" : "#" + page.name) };
            Pages[page.Pointer] = pg;
        }
        pg.Caps.Add(cap);
        pg.Ver = 0;   // 0.7.81: the page is looked at again with its new line
        ByText[cap.Text.Pointer] = cap;
        // its state at once: hidden, unless the page already shows lines (another competition on it), or this line
        // already reads differently from the page's
        string t = TextOf(cap.Text);
        cap.Last = t;
        if (!pg.Mixed && t != null && pg.Common != null && t != pg.Common) { pg.Mixed = true; pg.CheckAt = 0; }
        Set(cap, !pg.Mixed);
        pg.CheckAt = Mathf.Min(pg.CheckAt, now + 0.05f);
        return true;
    }

    // The line in a tile, by FM's layout of each graph kind (gameworld templates, FM 27.2.1):
    //   scatter (ScatterGraphTile_4x4): FM's #Title, which the skin's layout patch gives the class olr-scatter-caption,
    //     beside the chart in the tile's column;
    //   pizza (SpiderGraph-large): #states-templates-4x4-empty-0 > SIVisible (polygonobservation.Competition) > SIText;
    //   flat zone map (ZoneMapTile_4x4): #Frame's second child, the body-sm SIText under the graph's name;
    //   box zone map (FirstContactZoneMapTile_4x4): #Frame's first child, a heading-md SIText.
    private static Cap Find(VisualElement chart, VisualElement tile, string kind)
    {
        VisualElement from = chart;
        for (var a = chart.hierarchy.parent; a != null && a.Pointer != tile.Pointer; from = a, a = a.hierarchy.parent)
        {
            string n = a.name ?? "";
            int cc = a.hierarchy.childCount;
            if (kind == "scatter")
            {
                for (int i = 0; i < cc; i++)
                {
                    var c = a.hierarchy[i];
                    if (c != null && c.ClassListContains("olr-scatter-caption")) return new Cap { Text = c, Parent = a, Chart = chart, Box = from, Kind = kind };
                }
            }
            else if (kind == "pizza")
            {
                if (n != "states-templates-4x4-empty-0" || cc == 0) continue;
                // the line: the SIText in the child beside the graph's #Frame (FM's SIVisible on
                // polygonobservation.Competition), looked for two levels down
                for (int i = 0; i < cc; i++)
                {
                    var c = a.hierarchy[i];
                    if (c == null || c.Pointer == from.Pointer || c.name == "Frame") continue;
                    var t = FirstText(c, 2);
                    if (t != null) return new Cap { Text = t, Parent = a, Chart = chart, Box = from, Kind = kind };
                }
                return null;
            }
            else if (n == "Frame" && cc >= 2)
            {
                var c0 = a.hierarchy[0];
                var c1 = a.hierarchy[1];
                bool t0 = c0?.TryCast<SIText>() != null, t1 = c1?.TryCast<SIText>() != null;
                if (kind == "flat" && t0 && t1 && c1.ClassListContains("body-sm")) return new Cap { Text = c1, Parent = a, Chart = chart, Box = from, Kind = kind };
                if (kind == "box" && t0 && !t1 && c0.ClassListContains("heading-md")) return new Cap { Text = c0, Parent = a, Chart = chart, Box = from, Kind = kind };
            }
        }
        return null;
    }

    private static VisualElement FirstText(VisualElement e, int depth)
    {
        if (e == null) return null;
        if (e.TryCast<SIText>() != null) return e;
        if (depth <= 0) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var t = FirstText(e.hierarchy[i], depth - 1); if (t != null) return t; }
        return null;
    }

    // Every line on the page read again: all the same (or none read yet) = hidden, two or more = all shown.
    private static void Check(Pg pg, float now)
    {
        pg.Caps.RemoveAll(c =>
        {
            bool dead;
            try { dead = c.Text.panel == null; } catch { dead = true; }
            if (dead) ByText.Remove(c.Text.Pointer);
            return dead;
        });
        if (pg.Caps.Count == 0) { pg.Common = null; pg.Mixed = false; return; }
        var seen = new Dictionary<string, int>();
        foreach (var c in pg.Caps)
        {
            var t = TextOf(c.Text);
            if (t != null) c.Last = t;
            if (c.Last == null) continue;
            seen.TryGetValue(c.Last, out int k);
            seen[c.Last] = k + 1;
        }
        bool mixed = seen.Count >= 2;
        string common = seen.Count == 1 ? seen.Keys.First() : null;
        bool changed = mixed != pg.Mixed;
        pg.Mixed = mixed;
        if (common != null) pg.Common = common;
        int moved = 0;
        foreach (var c in pg.Caps) if (Set(c, !mixed)) moved++;
        if (moved > 0) Projection.CheckSoon(now);
        if (seen.Count > 0 && (!pg.Logged || changed))
        {
            pg.Logged = true;
            var kinds = string.Join(", ", pg.Caps.GroupBy(c => c.Kind).Select(g => $"{g.Key} {g.Count()}"));
            if (mixed)
                Note($"{pg.Name}: tiles show different competitions ({string.Join(", ", seen.Select(kv => $"'{kv.Key}' on {kv.Value}"))}): every line shown ({kinds})");
            else
            {
                Note($"{pg.Name}: every tile's line is '{pg.Common}' ({pg.Caps.Count} tiles: {kinds}, {seen.Values.Sum()} read): hidden, graphs take the room");
                if (!pg.SizeLogged) pg.SizeAt = now + 0.6f;
            }
        }
    }

    // Hidden: FM's line out of the layout, its parent marked for the skin. Shown: both undone. True when it changed.
    private static bool Set(Cap c, bool hide)
    {
        try
        {
            bool now = c.Text.style.display.keyword == StyleKeyword.Undefined && c.Text.style.display.value == DisplayStyle.None;
            if (hide == c.Hidden && hide == now) return false;
            if (hide)
            {
                c.Text.style.display = DisplayStyle.None;
                c.Parent.AddToClassList(NoCaption);
            }
            else
            {
                c.Text.style.display = StyleKeyword.Null;
                c.Parent.RemoveFromClassList(NoCaption);
            }
            bool was = c.Hidden;
            c.Hidden = hide;
            Changed[c.Chart.Pointer] = Beat.Count;
            return was != hide;
        }
        catch { return false; }
    }

    // What the line shows (FM's styled text, else the text FM handed it before styling).
    private static string TextOf(VisualElement e)
    {
        try
        {
            var te = e.TryCast<TextElement>();
            if (te == null) return null;
            string s = te.text;
            if (string.IsNullOrWhiteSpace(s))
            {
                var st = e.TryCast<SIText>();
                s = st?.m_preStyledText;
            }
            if (string.IsNullOrWhiteSpace(s)) return null;
            // compared without quote marks (a zone map's ''Eredivisie'', This Season is the others' Eredivisie, This Season)
            s = Spaces.Replace(Quotes.Replace(Fm.Text(Tags.Replace(s, "")), ""), " ").Trim();
            return s.Length > 0 ? s : null;
        }
        catch { return null; }
    }

    // The proof in the log, once per page kind: how tall the scatter charts (and pizza frames) are with their lines
    // hidden (the skin lets a scatter take the room, up to 132 units; 110 with the line).
    private static readonly HashSet<string> SizeNames = new();
    private static void LogSizes(Pg pg)
    {
        pg.SizeAt = 0;
        if (pg.SizeLogged || SizeNames.Contains(pg.Name) || _sizeNotes >= 4) return;
        var hs = new List<float>();
        var pz = new List<float>();
        foreach (var c in pg.Caps)
        {
            if (!c.Hidden) continue;
            try
            {
                var h = c.Box.layout.height;
                if (float.IsNaN(h) || h <= 0) continue;
                if (c.Kind == "scatter") hs.Add(h); else if (c.Kind == "pizza") pz.Add(h);
            }
            catch { }
        }
        if (hs.Count == 0 && pz.Count == 0) return;
        pg.SizeLogged = true;
        SizeNames.Add(pg.Name);
        _sizeNotes++;
        string sc = hs.Count > 0 ? $"scatter charts {hs.Min():0}-{hs.Max():0} units tall with the line hidden (the skin's 132 and the room of FM's two axis names)" : "no scatter";
        string pf = pz.Count > 0 ? $"; pizza frames {pz.Min():0}-{pz.Max():0} units tall" : "";
        Out.Line($"captions: {pg.Name}: {sc}{pf}");
    }
}
