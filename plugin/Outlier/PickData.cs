using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The figures of the player selected in the pop-up for picking one (PickPlayer.cs; Nathan 25 Dec 2026 16:21: "The graph should be data
// analysis relevant to the position/role being chosen for", 16:24: "It should use the cleaner outlier graphs"): Outlier's pizza of the eight
// figures of the role being filled, ranked among the players of the position being filled, not of the player's own. playerselect.py leaves the
// box, OlrPickData, and in it OlrPickKeys: the attributes the role asks for, which stay for a player with too few minutes.
internal static class PickData
{
    private const float Every = 0.2f, Label = 10.5f, Split = 4f, Head = 24f, Foot = 18f;

    private static VisualElement _top, _host, _keys, _panel;
    private static UnityEngine.UIElements.Label _note;
    private static TypedValue _player;
    private static float[] _values;
    private static OtherLeagues.Whose _whose;
    private static bool _settled;
    private static int _asked, _got, _errors, _lines, _mask, _drawn;
    private static double _role; private static bool _with;
    private static float _since, _next, _look, _from;
    private static readonly Still Quiet = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<object> Keep = new();

    internal static void Opened(VisualElement card) { Close(); _top = card; _next = _look = 0; _from = Time.realtimeSinceStartup; }

    // the pizza is there, or it is known that none comes, or nobody is selected: the pop-up waits no longer
    internal static bool Ready => _errors > 3 || _top == null || _settled || _note != null || Time.realtimeSinceStartup - _from > 0.6f;

    internal static void Close() { Drop(); if (_keys != null) Seen(_keys, true); _top = _host = _keys = null; }

    private static void Drop()
    {
        try { _panel?.RemoveFromHierarchy(); _note?.RemoveFromHierarchy(); } catch { }
        Fm.Release(Handles); Keep.Clear();
        _panel = null; _note = null; _player = null; _values = null; _settled = false;
    }

    internal static void Tick(float now)
    {
        if (_top == null || _errors > 3 || now < _next) return;
        try { Look(now); }
        catch (Exception e) { if (_errors++ < 3) Out.Line("pickdata: " + Settings.FirstLine(e.Message)); Close(); }
    }

    private static void Look(float now)
    {
        _next = _settled ? now + Every : now;
        if (_host == null || _host.panel == null)
        {
            // FM makes that side once somebody is selected
            Drop(); _next = now + 0.05f; _host = _top.Q("OlrPickData", (string)null); _keys = _host?.Q("OlrPickKeys", (string)null);
            if (_host == null) return;
            Seen(_keys, false);
        }
        if (now >= _look)
        {
            _look = now + Every;
            var stop = _top.hierarchy.parent;
            var p = Fm.Rewrap(Fm.Context(_host, "person", out _, true, stop));
            if (p == null) { if (_player != null) { Drop(); Seen(_keys, false); } return; }
            var at = Fm.Context(_host, "positionmask", out _, true, stop); double n = ClubAsk.Number(at);
            int mask = !double.IsNaN(n) ? (int)n : at == null ? 0 : Spots.Mask(ClubAsk.Str(at));
            double role = Fm.Num(Fm.Context(_host, "role", out _, true, stop)) ?? 0;
            bool with = ClubAsk.Yes(Fm.Context(_host, "inpossession", out _, true, stop));
            bool other = mask != _mask || role != _role || with != _with; _mask = mask; _role = role; _with = with;
            if (_player == null || !PickPlayer.Same(p, _player)) { Drop(); Seen(_keys, false); _player = p; Ask(p, now); return; }
            if (other && _settled) { Unsettle(); }
        }
        if (_values == null || _settled) return;
        if (!League.Ready) { Attributes("Statistics once the league has been read", false); return; }
        if (!(_got >= _asked || ScoreRule.Had(_values) || Quiet.Look(_got, now) && _got > 0 || now - _since > 1.5f)) return;
        var t = League.For(_mask) ?? Hover.Template(_values);
        if (t == null) { Attributes("No statistics", true); return; }
        float mins = _values[League.Measures.Length + 1];
        if (!(mins >= League.MinMinutes)) { Attributes($"Statistics after {League.MinMinutes} minutes", true); return; }
        var pool = OtherLeagues.For(_whose, t);
        if (pool == null) { if (now - _since > 0.3f) Attributes(OtherLeagues.Reading(_whose, t), false); return; }
        if (!(_host.contentRect.height > 60f)) { if (now - _since > 3f) Attributes("", true); return; }
        Fm.Release(Handles);
        Build(t, pool);
    }

    private static void Unsettle()
    {
        try { _panel?.RemoveFromHierarchy(); _note?.RemoveFromHierarchy(); } catch { }
        _panel = null; _note = null; Keep.Clear(); _settled = false;
    }

    private static void Seen(VisualElement e, bool yes) { try { if (e != null) e.style.visibility = yes ? StyleKeyword.Null : Visibility.Hidden; } catch { } }

    // the attributes the role asks for, and why there are no figures. last: it stays so for this player
    private static void Attributes(string why, bool last)
    {
        if (last) { _settled = true; Fm.Release(Handles); }
        if (_note != null) { if (_note.text != why) _note.text = why; return; }
        Seen(_keys, true);
        _note = KeyFindings.Lbl(_host, why, 12f, KeyFindings.Muted);
        var s = _note.style; s.position = Position.Absolute; s.right = 0; s.top = 8; s.whiteSpace = WhiteSpace.NoWrap;
    }

    private static void Ask(TypedValue player, float now)
    {
        var vals = new float[League.Fields.Length];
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

    private static void Build(League.Template t, PeerPool pool)
    {
        var values = League.Trusted(_values);
        string set = PickRule.Set(_role, _with, t.Short);
        var w = set == t.Short ? t : League.Roles.FirstOrDefault(r => r.Short == set) ?? new League.Template { Name = set == "SS" ? "Second striker" : t.Name, Short = set, W = t.W };
        var rows = PickRule.Measures(set).Select(i => (I: i, League.Measures[i].Label, V: values[i], P: League.Pct(t, i, values[i], pool))).ToList();
        if (rows.Count(r => r.P != null) < 3) { Attributes("No statistics for this position", true); return; }      // a goalkeeper up front
        BlackBox.Made("pickdata");
        try { _note?.RemoveFromHierarchy(); } catch { }
        _note = null; Seen(_keys, false); _settled = true;
        _panel = new VisualElement { name = "olr-pick-data", pickingMode = PickingMode.Ignore };
        var s = _panel.style; s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = 6; s.bottom = 0;
        _host.Add(_panel);

        var head = KeyFindings.Row(_panel); head.pickingMode = PickingMode.Ignore; head.style.alignItems = Align.Center; head.style.height = Head; head.style.flexShrink = 0;
        KeyFindings.HeadLbl(head, "Performance data").style.flexGrow = 1;
        if (League.Score(t, values, w, pool) is { } score)
        {
            KeyFindings.Lbl(head, "Data score", 12f, KeyFindings.Muted).style.marginRight = 8;
            Tip.Add(KeyFindings.Lbl(head, score.score.ToString(), 18f, KeyFindings.Hex(Scale.Band(score.score)), true), (_, __) => ScoreTip.Of("", t, values, w, pool));
        }

        float wide = _host.contentRect.width, high = _host.contentRect.height - Head - Foot;
        Func<string, float> letters = x => Sheet.Wide(x, Label) * 0.93f;
        float r = PizzaLabels.Round(rows.Select(x => x.Label).ToList(), Label, wide, high, letters, Split);
        var canvas = new VisualElement(); canvas.style.width = wide; canvas.style.height = high; canvas.style.flexShrink = 0; _panel.Add(canvas);
        int peers = League.Peers(t, pool);
        string against = Guards.PeerPhrase(peers, t.Short, pool.League, pool.Ours, League.MinMinutes);
        Tip.Info Says(int i) => Hover.PctTip(rows[i].Label + (rows[i].Label.EndsWith("%") || rows[i].Label == "Clean sheets" ? "" : " / 90"), rows[i].V, rows[i].P, against, Guards.Median(League.Spread(t, rows[i].I, pool)));
        Hover.Pizza(canvas, rows.Select(x => (x.Label, x.P)).ToList(), new Vector2(wide / 2f, high / 2f), r, Keep, Label, Says, Split, letters, new Glow(), _host);

        string among = $"Percentiles among {peers} {Guards.Group(t.Short, peers)}", whole = $"{among}, {pool.League}";
        var foot = KeyFindings.Lbl(_panel, string.IsNullOrEmpty(pool.League) || Sheet.Wide(whole, 11f) > wide ? among : whole, 11f, KeyFindings.Muted);
        foot.style.height = Foot; foot.style.flexShrink = 0; foot.style.unityTextAlign = TextAnchor.MiddleCenter; foot.style.whiteSpace = WhiteSpace.NoWrap;
        if (_drawn++ > 0) Fade.In(_panel, 0.1f, 0f);
        if (_lines++ < 12) Out.Line($"pickdata: position {_mask} ({t.Short}), role {_role:0} {(_with ? "in" : "out of")} possession, as {set}; {_got}/{_asked} values, {rows.Count(x => x.P != null)} of {rows.Count} ranked, box {wide:0} x {high:0}, pizza {r:0}");
    }
}
