using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Player comparison (template OnThePitchComparisonMainBlock), Statistics tab: Outlier's data
// comparison on top of FM's lists, as on the data kit's comparison board. Two percentile pizzas
// (each player against their own position's peers in the user's league) either side of a table of the
// measures that count for either player, with both data scores.
internal static class Compare
{
    private const string PanelName = "olr-compare-data";
    private sealed class Side
    {
        public TypedValue Player;
        public string Name = "", Where = "";
        public float[] Values;
        public int Asked, Got;
        public OtherLeagues.Whose Whose; public PeerPool Pool;
    }

    private static VisualElement _block, _stats, _panel;
    private static Side _l, _r;
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<object> Keep = new();
    private static float _since, _next;
    private static bool _built;
    private static int _notes;
    private static TypedValue _lv, _rv;

    // From the census walk: the comparison block's right-player switch.
    public static void Notice(VisualElement sw)
    {
        if (_block != null && _block.Pointer == sw.Pointer) return;
        _block = sw;
        _stats = null; _lv = _rv = null; _misses = 0; _next = _checkAt = 0;
        Reset();
    }

    private static void Reset()
    {
        try { _panel?.RemoveFromHierarchy(); _wait?.RemoveFromHierarchy(); } catch { }
        _panel = _wait = null;
        Keep.Clear();
        Fm.Release(Handles);
        _l = _r = null;
        _built = false;
    }

    public static void Tick(float now)
    {
        if (_block == null || now < _next) return;
        _next = _built || !League.Ready ? now + 0.25f : now;   // 0.10.15: every frame until it is there
        try
        {
            if (_block.panel == null) { _block = null; Reset(); return; }
            if (!League.Ready) return;
            if (_stats == null || _stats.panel == null) _stats = Find(_block, "Statistics", 0);
            if (_stats == null) { _next = now + 0.1f; return; }

            // Who is being compared (re-checked every second: the user can swap either player).
            if (_l == null || now >= _checkAt)
            {
                _checkAt = now + 1f;
                var lv = Fm.Context(_stats, "selectedleftplayer", out var lw) ?? Fm.Context(_stats, "comparisonperson", out lw);
                var rv = Fm.Context(_stats, "selectedrightplayer", out var rw);
                if (lv == null || rv == null)
                {
                    if (_notes++ < 6) Out.Line($"compare: players not found (left {(lv != null ? lw : "none")}, right {(rv != null ? rw : "none")})");
                    _next = now + (_misses++ < 20 ? 0.05f : 3f);
                    return;
                }
                bool same = _lv != null && _rv != null && Same(lv, _lv) && Same(rv, _rv);
                if (!same || _l == null)
                {
                    Reset();
                    _lv = lv; _rv = rv;
                    _l = Ask(lv, lw); _r = Ask(rv, rw);
                    _since = now; _still.Clear(); _misses = 0;
                    return;
                }
            }
            if (_built && _lensSeen != League.LensVersion)
            {
                try { _panel?.RemoveFromHierarchy(); } catch { }
                _panel = null;
                Keep.Clear();
                Build();
            }
            if (!_built && (_l.Got >= _l.Asked && _r.Got >= _r.Asked || _l.Name != "" && _r.Name != "" && ScoreRule.Had(_l.Values) && ScoreRule.Had(_r.Values) || _still.Look(_l.Got * 1000L + _r.Got, now) && _l.Got > 0 && _r.Got > 0 || now - _since > 2f))
            {
                // 0.10.14: each player against their own league's (read the first time one of its players is looked at)
                _l.Pool = OtherLeagues.For(_l.Whose, Hover.Template(_l.Values));
                _r.Pool = OtherLeagues.For(_r.Whose, Hover.Template(_r.Values));
                if (_l.Pool == null || _r.Pool == null) { _next = now; if (_wait == null && now - _since > 0.3f) Wait(); return; }
                _built = true;
                Fm.Release(Handles);
                Build();
            }
        }
        catch (Exception e) { if (_notes++ < 10) Out.Line("compare: " + e.Message); _block = null; Reset(); }
    }

    // The panel's place is kept from the start: what is under it doesn't move down when the figures come.
    private static VisualElement _wait;
    private static void Wait()
    {
        _wait = new VisualElement { name = PanelName + "-wait" };
        var s = _wait.style;
        s.flexShrink = 0; s.marginBottom = 12; s.height = 246;
        s.alignItems = Align.Center; s.justifyContent = Justify.Center;
        s.backgroundColor = Hex(Olr.Well);
        Border(_wait, 1, Hex(Olr.Rule));
        Radius(_wait, 8);
        _wait.pickingMode = PickingMode.Ignore;
        var who = _r.Pool == null ? _r : _l;
        Loader.Into(_wait, 210f);
        Lbl(_wait, OtherLeagues.Reading(who.Whose, Hover.Template(who.Values)), 12, Muted).style.marginTop = 14;
        _stats.hierarchy.Insert(0, _wait);
    }

    private static float _checkAt;
    private static readonly Still _still = new();   // 0.10.15
    private static int _misses;
    private static int _lensSeen;

    private static bool Same(TypedValue a, TypedValue b)
    {
        try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; }
    }

    // The Statistics tab's content container (class base-template-grow), not the tab button of the
    // same name in #TabButtons (0.5.6 put the panel in the button row).
    private static VisualElement Find(VisualElement e, string name, int d)
    {
        if (e == null || d > 25 || e.name == "TabButtons") return null;
        if (e.name == name && e.ClassListContains("base-template-grow")) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var f = Find(e.hierarchy[i], name, d + 1);
            if (f != null) return f;
        }
        return null;
    }

    private static Side Ask(TypedValue player, string where)
    {
        var s = new Side { Player = player, Where = where, Whose = OtherLeagues.Ask(player, Handles) };
        var fields = League.Fields;
        s.Values = new float[fields.Length];
        for (int i = 0; i < fields.Length; i++) s.Values[i] = float.NaN;
        League.Asks(s.Values, (fi, what) =>
        {
            s.Asked++;
            bool done = false;
            try
            {
                Handles.Add(Fm.Request(player, what, v =>
                {
                    if (done) return;
                    done = true;
                    s.Got++;
                    float x = (float)(Fm.Num(v) ?? double.NaN);
                    s.Values[fi] = float.IsNaN(x) ? float.NegativeInfinity : x;
                }));
            }
            catch { s.Got++; }
        });
        s.Asked++;
        bool named = false;
        try { Handles.Add(Fm.Request(player, "Name", v => { if (named) return; named = true; s.Got++; s.Name = Fm.Text(v?.AsString() ?? ""); })); }
        catch { s.Got++; }
        return s;
    }

    private static void Build()
    {
        int nm = League.Measures.Length;
        League.Template T(Side s) => Hover.Template(s.Values);
        foreach (var s in new[] { _l, _r }) s.Values = League.Trusted(s.Values);   // 0.10.14: no figure where FM left a success rate at 0
        _lensSeen = League.LensVersion;
        var lt = T(_l); var rt = T(_r);
        if (lt == null && rt == null) { if (_notes++ < 10) Out.Line("compare: no data template for either player"); return; }
        var lw = League.View(lt); var rw = League.View(rt);
        var measures = Enumerable.Range(0, nm).Where(i => (lw != null && lw.W[i] > 0) || (rw != null && rw.W[i] > 0)).ToList();
        int? P(League.Template t, Side s, int i) => t == null ? null : League.Pct(t, i, s.Values[i], s.Pool);

        _panel = new VisualElement { name = PanelName };
        _panel.style.flexShrink = 0;
        _panel.style.marginBottom = 12;
        _panel.style.backgroundColor = Hex(Olr.Well);
        Border(_panel, 1, Hex(Olr.Rule));
        Radius(_panel, 8);
        _panel.style.paddingLeft = 16; _panel.style.paddingRight = 16; _panel.style.paddingTop = 10; _panel.style.paddingBottom = 10;
        _panel.pickingMode = PickingMode.Ignore;

        var top = Row(_panel);
        top.style.alignItems = Align.Center;
        top.style.marginBottom = 4;
        var accent = new VisualElement();
        accent.style.width = 3; accent.style.height = 12; accent.style.marginRight = 8;
        accent.style.backgroundColor = Hex(Olr.Accent);
        top.Add(accent);
        var cap = HeadLbl(top, "DATA COMPARISON");
        cap.style.flexGrow = 1;
        Lbl(top, Against(_l.Pool, _r.Pool), 11.5f, Muted);
        KeyFindings.LensChips(top, Keep);

        var body = Row(_panel);
        body.style.alignItems = Align.Center;
        Head(body, _l, lt, true);
        var glow = new Glow();        // a measure's two slices and its row
        Piz(body, lt, _l, measures, P, glow);
        Table(body, measures, lt, rt, P, glow);
        Piz(body, rt, _r, measures, P, glow);
        Head(body, _r, rt, false);

        try { _wait?.RemoveFromHierarchy(); } catch { }
        _wait = null;
        _stats.hierarchy.Insert(0, _panel);
        _panel.style.minHeight = 246;
        if (_notes++ < 10) Out.Line($"compare: {_l.Name} ({lt?.Short}, from {_l.Where}) vs {_r.Name} ({rt?.Short}, from {_r.Where}), {measures.Count} measures, {_l.Got + _r.Got}/{_l.Asked + _r.Asked} values");
    }

    // Who the two are ranked against, in words
    private static string Against(PeerPool l, PeerPool r) =>
        (ReferenceEquals(l, r) ? $"Percentiles against players in the same position in {Guards.InLeague(l.League, l.Ours)}"
                               : $"Percentiles against players in the same position in each player's own league: {l.League}, {r.League}") + $" \u00b7 {League.MinMinutes}+ minutes";

    private static void Head(VisualElement body, Side s, League.Template t, bool left)
    {
        var c = new VisualElement();
        c.style.width = 170; c.style.flexShrink = 0;
        c.style.alignItems = left ? Align.FlexStart : Align.FlexEnd;
        body.Add(c);
        var n = Lbl(c, s.Name, 15, Text, true);
        Clip(n);
        n.style.alignSelf = Align.Stretch;
        n.style.unityTextAlign = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        Lbl(c, t?.Name ?? "No template", 12, Soft).style.marginTop = 2;
        int nm = League.Measures.Length;
        float mins = s.Values[nm + 1];
        Lbl(c, float.IsNaN(mins) || float.IsInfinity(mins) ? "- min" : $"{(int)mins} min", 12, mins >= League.MinMinutes ? Soft : Hex(Olr.Dim)).style.marginTop = 2;
        var sc = t == null ? null : League.Score(t, s.Values, League.View(t), s.Pool);
        Lbl(c, League.Lens == null || t == null ? "Data score" : $"Data score as {League.Lens.Short}", 12, Muted).style.marginTop = 8;
        if (sc != null && mins >= League.MinMinutes)
        {
            var big = Lbl(c, sc.Value.score.ToString(), 30, Band(sc.Value.score), true);
            Tip.Add(big, (_, __) => ScoreTip.Of(s.Name, t, s.Values, League.View(t), s.Pool));
        }
        else Lbl(c, mins < League.MinMinutes ? "too few min" : "-", 13, Muted).style.marginTop = 4;
    }

    private static void Piz(VisualElement body, League.Template t, Side s, List<int> measures, Func<League.Template, Side, int, int?> P, Glow glow)
    {
        var canvas = new VisualElement();
        canvas.style.width = 312; canvas.style.height = 206; canvas.style.flexShrink = 0;
        body.Add(canvas);
        if (t == null) return;
        var w = League.View(t);
        var idx = measures.Where(i => w.W[i] > 0).ToList();
        var slices = idx.Select(i => (League.Measures[i].Label, P(t, s, i))).ToList();
        Hover.Pizza(canvas, slices, new Vector2(156, 103), 66, Keep, 10f,
            k => Hover.PctTip($"{s.Name} \u00b7 {slices[k].Label}", s.Values[idx[k]], slices[k].Item2, Guards.PeerPhrase(League.Peers(t, s.Pool), t.Short, s.Pool.League, s.Pool.Ours, League.MinMinutes), League.Average(t, idx[k], s.Pool)), glow: glow, panel: body, avg: idx.Select(i => League.AverageAt(t, i, s.Pool)).ToArray());
    }

    private static void Table(VisualElement body, List<int> measures, League.Template lt, League.Template rt, Func<League.Template, Side, int, int?> P, Glow glow)
    {
        var t = new VisualElement();
        t.style.flexGrow = 1;
        t.style.minWidth = 380;
        t.style.marginLeft = 8; t.style.marginRight = 8;
        Border(t, 1, Hex(Olr.Rule));
        Radius(t, 6);
        t.style.overflow = Overflow.Hidden;
        t.style.backgroundColor = Hex(Olr.Well);
        body.Add(t);
        var head = Row(t);
        head.style.height = 21; head.style.alignItems = Align.Center;
        head.style.backgroundColor = Hex(Olr.Bar);
        head.style.paddingLeft = 10; head.style.paddingRight = 10;
        Cell(head, 60, "Value", Olr.ColSize, Muted, TextAnchor.MiddleLeft);
        Cell(head, 40, "PCT", 10.5f, Muted, TextAnchor.MiddleCenter);
        Cell(head, 0, "Measure", Olr.ColSize, Muted, TextAnchor.MiddleCenter);
        Cell(head, 40, "PCT", 10.5f, Muted, TextAnchor.MiddleCenter);
        Cell(head, 60, "Value", Olr.ColSize, Muted, TextAnchor.MiddleRight);
        foreach (var i in measures)
        {
            float lv = _l.Values[i], rv = _r.Values[i];
            var lp = P(lt, _l, i); var rp = P(rt, _r, i);
            bool lowBetter = League.Measures[i].LowerIsBetter;
            bool lWins = !float.IsNaN(lv) && !float.IsInfinity(lv) && !float.IsNaN(rv) && !float.IsInfinity(rv) && (lowBetter ? lv < rv : lv > rv);
            bool rWins = !float.IsNaN(lv) && !float.IsInfinity(lv) && !float.IsNaN(rv) && !float.IsInfinity(rv) && (lowBetter ? rv < lv : rv > lv);
            var r = Row(t);
            r.style.height = 19; r.style.alignItems = Align.Center;
            r.style.paddingLeft = 10; r.style.paddingRight = 10;
            r.style.borderTopWidth = 1; r.style.borderTopColor = Hex(Olr.Lifted);
            glow.Row(League.Measures[i].Label, r, () => new Tip.Info { Quiet = true });      // the row says it all itself
            var lcell = Cell(r, 60, Num(lv), 12.5f, lp != null ? Band(lp.Value) : lWins ? Text : Soft, TextAnchor.MiddleLeft);
            lcell.style.unityFontStyleAndWeight = lWins ? FontStyle.Bold : FontStyle.Normal;
            Edge(lcell, lWins, rWins, true);
            var lc = Box(r, 40); if (lp != null) Badge(lc, lp.Value.ToString(), Band(lp.Value), Deep, 30, 16, 10.5f);
            string lab = League.Measures[i].Label + (League.Measures[i].Label.EndsWith("%") || League.Measures[i].Label == "Clean sheets" ? "" : " / 90");
            Cell(r, 0, lab, 12, Hex(Olr.Second), TextAnchor.MiddleCenter);
            var rc = Box(r, 40); if (rp != null) Badge(rc, rp.Value.ToString(), Band(rp.Value), Deep, 30, 16, 10.5f);
            var rcell = Cell(r, 60, Num(rv), 12.5f, rp != null ? Band(rp.Value) : rWins ? Text : Soft, TextAnchor.MiddleRight);
            rcell.style.unityFontStyleAndWeight = rWins ? FontStyle.Bold : FontStyle.Normal;
            Edge(rcell, rWins, lWins, false);
        }
    }

    // 0.8.1 (WTS idea 16, mock-up v2's colours): each row reads across: an edge in the scale's good on the better player's
    // value, in its low on the other's (none on a tie or a missing value). An inner 3-unit edge on the outer side, so the
    // value's text and the band colour it carries stay as they were.
    private static void Edge(Label cell, bool wins, bool loses, bool left)
    {
        if (!wins && !loses) return;
        var c = Hex(wins ? Scale.Good : Scale.Low);
        var st = cell.style;
        if (left) { st.borderLeftWidth = 3; st.borderLeftColor = c; st.paddingLeft = 6; }
        else { st.borderRightWidth = 3; st.borderRightColor = c; st.paddingRight = 6; }
    }

    private static string Num(float v) => float.IsInfinity(v) ? "-" : KeyFindings.Num(v);

    private static Label Cell(VisualElement row, float w, string text, float size, Color col, TextAnchor a)
    {
        var l = Lbl(row, text, size, col);
        l.style.unityTextAlign = a;
        if (w > 0) { l.style.width = w; l.style.flexShrink = 0; } else { l.style.flexGrow = 1; Clip(l); }
        return l;
    }

    private static VisualElement Box(VisualElement row, float w)
    {
        var c = new VisualElement();
        c.style.width = w; c.style.flexShrink = 0;
        c.style.alignItems = Align.Center; c.style.justifyContent = Justify.Center;
        row.Add(c);
        return c;
    }
}
