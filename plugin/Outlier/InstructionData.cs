using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The player's data on their instructions (Nathan 23 Dec 00:49: "Replace the attribute wheel with an outlier analysis chart"): the
// percentile pizza of the player pop-up, with the data score and who it is against. tactics.py leaves the place for it, a box
// named OlrPlayerData under the player, beside a switch between "nobody plays there" and the player (OlrWhoSwitch). FM turns that
// when the card has its player (Fade's hook), which is where the card is met; nothing is searched for. While the card is open the
// player is looked at a few times a second, because FM's list of positions at the top changes them in place.
internal static class InstructionData
{
    private const string Switch = "OlrWhoSwitch", Place = "OlrPlayerData", Mine = "olr-instruction-data";
    private const float Every = 0.2f, Least = 150f, Label = 10.5f;

    private static VisualElement _host, _panel, _waitBox;
    private static UnityEngine.UIElements.Label _wait;
    private static TypedValue _player;
    private static float[] _values;
    private static OtherLeagues.Whose _whose;
    private static bool _built, _seen, _flat;
    private static int _asked, _got, _lens, _errors, _lines;
    private static float _since, _next, _look, _met;
    private static readonly Still Quiet = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<object> Keep = new();

    // from Fade's hook on FM turning a switch
    public static void Turned(BindableSwitchElement turner)
    {
        if (_errors > 5 || turner.name != Switch || !Settings.On("InstructionsChart")) return;
        var host = turner.hierarchy.parent?.Q(Place, (string)null);
        if (host == null || (_host != null && _host.Pointer == host.Pointer)) { _look = 0; return; }
        Drop(); _host = host; _look = _next = 0; _met = Time.realtimeSinceStartup; _flat = false;
        if (!_seen) { _seen = true; Out.Line("instructiondata: the first card is there"); }
    }

    // nothing more of ours is to come on the card: it is shown whole, not in pieces (Fade.Card)
    public static bool Ready()
    {
        if (_errors > 5 || !Settings.On("InstructionsChart")) return true;
        if (_host == null || _host.panel == null) return false;
        return _built || _wait != null || _player == null && _met > 0 && Time.realtimeSinceStartup - _met > 0.2f;
    }

    public static void NewSave() { Drop(); _host = null; }

    private static void Drop()
    {
        try { _panel?.RemoveFromHierarchy(); _waitBox?.RemoveFromHierarchy(); } catch { }
        Fm.Release(Handles);
        Keep.Clear();
        _panel = _waitBox = null; _wait = null; _player = null; _values = null; _built = false;
    }

    public static void Tick(float now)
    {
        if (_host == null || _errors > 5 || now < _next) return;
        try { Look(now); }
        catch (Exception e) { if (_errors++ < 3) Out.Line("instructiondata: " + Settings.FirstLine(e.Message)); Drop(); _host = null; }
    }

    private static void Look(float now)
    {
        _next = _built || !League.Ready ? now + Every : now;       // every frame only until the chart is there
        if (_host.panel == null)       // closed, or not up yet. FM may bring the same card back without turning its switch again
        {
            if (_player != null) Drop();
            _met = 0; _next = now + Every; return;
        }
        if (!League.Ready) return;
        if (now >= _look)
        {
            _look = now + Every;
            // the person themselves, not FM's holder of them: FM may put the next player in the same one, and an empty one is nobody
            var p = Fm.Rewrap(Fm.Context(_host, "person", out _, true, Above(_host)));
            if (p == null)             // nobody plays there
            {
                if (_player != null) Drop();
                if (_met > 0 && now - _met > 3f) { _met = 0; if (_lines++ < 8) Out.Line("instructiondata: the card is up, no player on it"); }
                _next = _look; return;
            }
            _met = 0;
            if (_player == null || !Same(p, _player)) { Drop(); _player = p; Ask(p, now); return; }
        }
        if (_values == null) return;
        if (_built)
        {
            if (_lens != League.LensVersion) Build();
            return;
        }
        if (!(_got >= _asked || ScoreRule.Had(_values) || Quiet.Look(_got, now) && _got > 0 || now - _since > 1.5f)) return;
        var t = Hover.Template(_values);
        var pool = OtherLeagues.For(_whose, t);
        if (pool == null)       // their league is being read, a second or two the first time
        {
            if (now - _since < 0.3f) return;
            if (_wait == null) (_waitBox, _wait) = Loader.Wait(_host, "", 165f, false);
            string s = OtherLeagues.Reading(_whose, t);
            if (_wait.text != s) _wait.text = s;
            return;
        }
        if (!(_host.contentRect.height > 0f))                      // not laid out yet
        {
            if (!_flat && now - _since > 3f) { _flat = true; Out.Line($"instructiondata: the card gives the chart no room ({_host.contentRect.width:0} x {_host.contentRect.height:0})"); }
            return;
        }
        Fm.Release(Handles);
        _built = true;
        Build();
    }

    // The card names its player on a remapper round the place (tactics.py, player_scope). What is above that isn't asked: with
    // nobody on the card, a page further up could answer with a person of its own.
    private static VisualElement Above(VisualElement e)
    {
        while (e != null && e.TryCast<BindingRemapper>() == null) e = e.hierarchy.parent;
        return e?.hierarchy.parent;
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
        _values = vals; _asked = _got = 0; _since = now; Quiet.Clear();
        _whose = OtherLeagues.Ask(player, Handles);
        League.Asks(vals, (fi, what) =>
        {
            _asked++;
            try
            {
                Handles.Add(Fm.Request(player, what, v =>
                {
                    if (!float.IsNaN(vals[fi])) return;
                    if (ReferenceEquals(vals, _values)) _got++;
                    vals[fi] = (float)(Fm.Num(v) ?? double.NaN);
                    if (float.IsNaN(vals[fi])) vals[fi] = float.NegativeInfinity;
                }));
            }
            catch { _got++; }
        });
    }

    private static void Build()
    {
        BlackBox.Made("instructiondata");
        _lens = League.LensVersion;
        try { _panel?.RemoveFromHierarchy(); _waitBox?.RemoveFromHierarchy(); } catch { }
        _waitBox = null; _wait = null; Keep.Clear();
        int nm = League.Measures.Length;
        var values = League.Trusted(_values);
        var t = Hover.Template(values);
        var pool = OtherLeagues.For(_whose, t) ?? League.Home;
        _panel = new VisualElement { name = Mine, pickingMode = PickingMode.Ignore };
        _panel.style.flexGrow = 1;
        _host.Add(_panel);

        var head = new VisualElement { pickingMode = PickingMode.Ignore };
        var hs = head.style; hs.flexDirection = FlexDirection.Row; hs.alignItems = Align.Center; hs.height = 26; hs.flexShrink = 0;
        _panel.Add(head);
        var title = new UnityEngine.UIElements.Label("Data") { pickingMode = PickingMode.Ignore };
        title.AddToClassList("condensed-md-regular"); title.AddToClassList("tile-title-color");
        var ts = title.style; ts.marginLeft = 0; ts.paddingLeft = 0; ts.flexGrow = 1;
        head.Add(title);
        if (t == null) { Line("No position to compare this player in."); return; }

        float mins = values[nm + 1];
        int peers = League.Peers(t, pool);
        var w = League.View(t);
        var score = League.Score(t, values, w, pool);
        if (score != null && mins >= League.MinMinutes)
        {
            KeyFindings.Lbl(head, "Data score", 12f, KeyFindings.Muted).style.marginRight = 8;
            var big = KeyFindings.Lbl(head, score.Value.score.ToString(), 20f, KeyFindings.Hex(Scale.Band(score.Value.score)), true);
            Tip.Add(big, (_, __) => ScoreTip.Of("", t, values, w, pool));
        }
        else KeyFindings.Lbl(head, mins < League.MinMinutes ? $"Under {League.MinMinutes} minutes: no score yet" : "No score", 12f, KeyFindings.Muted);
        string against = Guards.PeerPhrase(peers, t.Short, pool.League, pool.Ours, League.MinMinutes);
        Line("Against " + against);

        var rows = new List<(string Label, float V, int? P, int I)>();
        for (int i = 0; i < nm; i++)
            if (w.W[i] != 0) rows.Add((League.Measures[i].Label, values[i], League.Pct(t, i, values[i], pool), i));
        var room = _host.contentRect;
        float wide = room.width + 2f * Past;
        // the list under it stands whole; the chart takes all the rest (Nathan 23 Dec 16:02: "Expand the pizza chart to fill the space on the
        // left"), as large as the names beside it let it be
        float row = rows.Count > 10 ? 18f : 20f, high = Mathf.Max(Least, room.height - 26f - 34f - ListTop - (rows.Count + 1) * row);
        float r = PizzaLabels.Round(rows.Select(x => x.Label).ToList(), Label, wide, high, s => Sheet.Wide(s, Label) * 0.93f, Split);
        high = Mathf.Min(high, 2f * (r + PizzaLabels.Above));
        var canvas = new VisualElement();
        var cs = canvas.style; cs.width = wide; cs.height = high; cs.flexShrink = 0; cs.marginLeft = -Past;
        _panel.Add(canvas);
        Tip.Info Says(int i) => Hover.PctTip(rows[i].Label + (rows[i].Label.EndsWith("%") || rows[i].Label == "Clean sheets" ? "" : " / 90"), rows[i].V, rows[i].P, against,
            League.Average(t, rows[i].I, pool));
        var glow = new Glow();
        Hover.Pizza(canvas, rows.Select(x => (x.Label, x.P)).ToList(), new Vector2(wide / 2f, high / 2f), r, Keep, Label, Says, Split, s => Sheet.Wide(s, Label) * 0.93f, glow, _host, avg: rows.Select(x => League.AverageAt(t, x.I, pool)).ToArray());
        Listed(rows, glow, Says, room.height - 26f - 34f - high, row);
        Fade.In(_panel, 0.12f, 0f);
        if (_lines++ < 8) Out.Line($"instructiondata: {t.Short}, {rows.Count} measures, score {score?.score.ToString() ?? "-"}, {_got}/{_asked} values, box {room.width:0} x {room.height:0}, pizza {r:0}");
    }

    // Under the chart what it is made of, the best first (Nathan 23 Dec 12:46: "tidying needed"; the lower half was empty): as many as have room
    private static void Listed(List<(string Label, float V, int? P, int I)> rows, Glow glow, Func<int, Tip.Info> says, float room, float high)
    {
        int n = Mathf.Min(rows.Count, Mathf.FloorToInt((room - high - ListTop + 0.5f) / high));
        if (n < 3) return;
        var top = Of(_panel, "", "Per 90", "Percentile", KeyFindings.Muted, KeyFindings.Muted, 12f, high);
        top.style.marginTop = ListTop;
        foreach (var r in rows.OrderByDescending(x => x.P ?? -1).Take(n))
        {
            string v = float.IsNaN(r.V) || float.IsInfinity(r.V) ? "-" : Hover.Num(r.V) + (r.Label.EndsWith("%") ? "%" : "");
            var row = Of(_panel, r.Label, v, r.P == null ? "-" : Tip.Ord(r.P.Value), KeyFindings.Soft, r.P == null ? KeyFindings.Muted : KeyFindings.Hex(Scale.Band(r.P.Value)), 13f, high);
            int at = rows.IndexOf(r);
            glow.Row(r.Label, row, () => { var i = says(at); i.Place = Glow.Clear(_host, row); return i; });
        }
    }

    private const float ListTop = 6f, Split = 4f, Past = 12f;        // the room over the list; the chart may use the card's own margin at either side: its labels need it

    private static VisualElement Of(VisualElement at, string name, string value, string rank, Color plain, Color lit, float size, float high)
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = row.style; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.height = high; s.flexShrink = 0;
        at.Add(row);
        var a = KeyFindings.Lbl(row, name, size, plain).style; a.flexGrow = 1; a.flexShrink = 1; a.flexBasis = 0; a.whiteSpace = WhiteSpace.NoWrap;
        var b = KeyFindings.Lbl(row, value, size, plain).style; b.width = 64; b.flexShrink = 0; b.unityTextAlign = TextAnchor.MiddleRight; b.whiteSpace = WhiteSpace.NoWrap;
        var c = KeyFindings.Lbl(row, rank, size, lit).style; c.width = 70; c.flexShrink = 0; c.unityTextAlign = TextAnchor.MiddleRight; c.whiteSpace = WhiteSpace.NoWrap;
        return row;
    }

    // a line under the heading; it may take two
    private static void Line(string text)
    {
        var l = KeyFindings.Lbl(_panel, text, 12f, KeyFindings.Muted);
        var s = l.style; s.whiteSpace = WhiteSpace.Normal; s.flexShrink = 0; s.minHeight = 34;
    }
}
