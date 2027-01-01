using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The figures of the player selected in the pop-up for picking one (PickPlayer.cs; the owner 25 Dec 2026 16:21: "The graph should be data
// analysis relevant to the position/role being chosen for", 16:24: "It should use the cleaner outlier graphs"): Outlier's pizza of the eight
// figures of the role being filled, ranked among the players of the position being filled, not of the player's own. playerselect.py leaves the
// box, OlrPickData, and in it OlrPickKeys: the attributes the role asks for, which stay for a player with too few minutes.
internal static class PickData
{
    private const float Every = 0.2f, Label = 10.5f, Big = 12f, Split = 4f, Head = 24f, Foot = 18f;

    private static VisualElement _top, _host, _keys, _panel;
    private static UnityEngine.UIElements.Label _note;
    private static PickMen.Man _man; private static TextElement _named; private static VisualElement _old;
    private static bool _settled; private static string _why, _sig; private static FMSpiderChart _chart; private static float _keysSince; private static int _keyLines;
    private static int _errors, _lines, _mask;
    private static double _role; private static bool _with;
    private static float _since, _next, _look, _from, _soon;
    private static readonly List<object> Keep = new();

    internal static void Opened(VisualElement card) { Close(); _top = card; _next = _look = 0; _from = Time.realtimeSinceStartup; }

    // the pizza is there, or it is known that none comes, or nobody is selected: the pop-up waits no longer
    internal static bool Ready => _errors > 3 || _top == null || _settled || _note != null || Time.realtimeSinceStartup - _from > 0.6f;

    internal static void Close() { Drop(); if (_keys != null) { Behind(false); Seen(_keys, true); } _chart = null; _top = _host = _keys = null; _named = null; _mask = 0; _role = 0; }

    private static void Drop() { Away(); _man = null; _settled = false; _why = null; }

    internal static void Tick(float now)
    {
        if (_top == null || _errors > 3 || now < _next) return;
        try { Look(now); }
        catch (Exception e) { if (_errors++ < 3) Out.Line("pickdata: " + Settings.FirstLine(e.Message)); Close(); }
    }

    // somebody is about to be selected: look at every frame for a moment
    internal static void Soon(float now) => _soon = now + 1f;

    private static void Look(float now)
    {
        _next = now < _soon || !_settled ? now : now + Every;
        if (_host == null || _host.panel == null)
        {
            // FM makes that side once somebody is selected
            Drop(); _next = now + 0.03f; _host = _top.Q("OlrPickData", (string)null); _keys = _host?.Q("OlrPickKeys", (string)null); _named = null; _chart = null;
            if (_host == null) return;
            Seen(_keys, false);
        }
        var stop = _top.hierarchy.parent;
        if (now >= _look)
        {
            _look = now + Every;
            var at = Fm.Context(_host, "positionmask", out _, true, stop); double n = ClubAsk.Number(at);
            int mask = !double.IsNaN(n) ? (int)n : at == null ? 0 : Spots.Mask(ClubAsk.Str(at));
            double role = Fm.Num(Fm.Context(_host, "role", out _, true, stop)) ?? 0;
            bool with = ClubAsk.Yes(Fm.Context(_host, "inpossession", out _, true, stop));
            if (mask != _mask || role != _role || with != _with) { _mask = mask; _role = role; _with = with; Unsettle(); }
            if (League.For(_mask) is { } to) PickList.For(to, PickRule.Set(_role, _with, to.Short));
        }
        if (_named == null || _named.panel == null) _named = Name(_top.Q("OlrPickNamed", (string)null));
        string name = _named == null ? "" : Fm.Text(_named.text ?? "").Trim();
        if (name == "") { if (_man != null) { Drop(); Seen(_keys, false); } return; }
        if (_man == null || name != _man.Name || now < _soon && !_man.Ours)
        {
            var man = PickMen.Of(name, () => Fm.Rewrap(Fm.Context(_host, "person", out _, true, stop)));
            if (man == null) return;
            if (man != _man) { Unsettle(); _man = man; _since = now; }
        }
        if (_settled) { if (_why != null) Keys(); return; }
        if (!League.Want()) { Attributes("Statistics once the league has been read", false); return; }
        if (!PickMen.Come(_man, now)) { if (now - _since > 0.4f) Attributes("Reading statistics", false); return; }
        var t = League.For(_mask) ?? Hover.Template(_man.Values);
        if (t == null) { Attributes("No statistics", true); return; }
        if (!(_man.Minutes >= League.MinMinutes)) { Attributes($"Statistics after {League.MinMinutes} minutes", true); return; }
        var pool = PickMen.Pool(_man, t);
        if (pool == null) { if (now - _since > 0.3f) Attributes(OtherLeagues.Reading(_man.Whose, t), false); return; }
        if (!(_host.contentRect.height > 60f)) { if (now - _since > 3f) Attributes("", true); return; }
        Build(t, pool);
    }

    private static TextElement Name(VisualElement e)
    {
        if (e == null) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (e.hierarchy[i].TryCast<TextElement>() is { } t) return t;
        return null;
    }

    // what is drawn stays until what replaces it is ready, in the same frame wherever the figures are here already
    private static void Unsettle() { _settled = false; _old = _panel ?? _old; _panel = null; _sig = null; _keysSince = Time.realtimeSinceStartup; try { _note?.RemoveFromHierarchy(); } catch { } _note = null; }
    private static void Away() { try { _old?.RemoveFromHierarchy(); _panel?.RemoveFromHierarchy(); _note?.RemoveFromHierarchy(); } catch { } _old = _panel = null; _note = null; _sig = null; Lent.Over(Keep); }

    // FM's chart of the attributes keeps being filled, but only ours is seen
    private static void Behind(bool yes) { try { if (_keys != null) _keys.style.opacity = yes ? 0f : StyleKeyword.Null; } catch { } }

    // not only unseen: the chart's names see to their own visibility, and stood over the pizza's in 0.34
    private static void Seen(VisualElement e, bool yes) { try { if (e != null) e.style.display = yes ? StyleKeyword.Null : DisplayStyle.None; } catch { } }

    // the attributes the role asks for, and why there are no figures. last: it stays so for this player
    private static void Attributes(string why, bool last)
    {
        if (last) _settled = true;
        if (_why == null) { _keysSince = Time.realtimeSinceStartup; Behind(true); Seen(_keys, true); }
        _why = why; Keys();
    }

    // Drawn as the statistics are (owner 25 Dec 2026 22:25, on 0.35: "Attributes just need a tidy when used": FM's own chart had its top name cut off
    // and uneven gaps). FM's stays under it for the figures; should those not come, it is shown as it is.
    private static void Keys()
    {
        float now = Time.realtimeSinceStartup;
        _chart ??= Spider(_keys, 0);
        var all = Charts.Attributes(_chart);
        if (all == null || !(_host.contentRect.height > 60f))
        {
            if (now - _keysSince < 1f || _note != null) return;
            Away(); Behind(false);
            _note = KeyFindings.Lbl(_host, _why, 12f, KeyFindings.Muted);
            var s = _note.style; s.position = Position.Absolute; s.right = 12; s.top = 9; s.whiteSpace = WhiteSpace.NoWrap;
            return;
        }
        string sig = _why + "|" + string.Join("|", all.Select(a => a.Name + a.V)); if (sig == _sig && _panel != null) return;
        Away(); Behind(true); _sig = sig;
        var head = Panel("Key attributes"); KeyFindings.Lbl(head, _why, 12f, KeyFindings.Muted);
        var (wide, high) = Room();
        // the name with its value, as in FM's chart; measured without the colour
        Func<string, float> letters = x => Sheet.Wide(Plain(x), Big) * 0.95f + 2f;
        var ink = all.Select(a => Scale.Attr(a.V)).ToArray();
        var names = all.Select((a, i) => $"{a.Name} <color=#{ink[i]:X6}><b>{a.V}</b></color>").ToList();
        float r = PizzaLabels.Round(names, Big, wide, high, letters, Split);
        var canvas = Canvas(wide, high);
        Tip.Info Says(int i) { var t = new Tip.Info { Title = all[i].Name, Accent = KeyFindings.Hex(ink[i]) }; t.Row("Attribute", all[i].V.ToString(), KeyFindings.Hex(ink[i])); return t; }
        Hover.Pizza(canvas, names.Select((n, i) => (n, (int?)(all[i].V * 5))).ToList(), new Vector2(wide / 2f, high / 2f), r, Keep, Big, Says, Split, letters, new Glow(), _host, all.Select(a => a.Name).ToArray(), null, ink);
        if (_keyLines++ < 6) Out.Line($"pickdata: {all.Count} key attributes, box {wide:0} x {high:0}, pizza {r:0}");
    }

    private static string Plain(string s) { int a; while ((a = s.IndexOf('<')) >= 0) { int b = s.IndexOf('>', a); if (b < 0) break; s = s.Remove(a, b - a + 1); } return s; }

    private static FMSpiderChart Spider(VisualElement e, int deep)
    {
        if (e == null || deep > 12) return null;
        if (e.TryCast<FMSpiderChart>() is { } c) return c;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Spider(e.hierarchy[i], deep + 1) is { } hit) return hit;
        return null;
    }

    private static VisualElement Panel(string title)
    {
        _panel = new VisualElement { name = "olr-pick-data", pickingMode = PickingMode.Ignore };
        var s = _panel.style; s.position = Position.Absolute; s.left = 12; s.right = 12; s.top = 4; s.bottom = 2;
        _host.Add(_panel);
        var head = KeyFindings.Row(_panel); head.pickingMode = PickingMode.Ignore; head.style.alignItems = Align.Center; head.style.height = Head; head.style.flexShrink = 0;
        KeyFindings.HeadLbl(head, title).style.flexGrow = 1;
        return head;
    }

    private static (float, float) Room() => (_host.contentRect.width, _host.contentRect.height - Head - Foot);
    private static VisualElement Canvas(float wide, float high) { var c = new VisualElement(); c.style.width = wide; c.style.height = high; c.style.flexShrink = 0; _panel.Add(c); return c; }

    private static void Build(League.Template t, PeerPool pool)
    {
        var values = _man.Values;
        string set = PickRule.Set(_role, _with, t.Short);
        var w = PickMen.Shares(set, t);
        var rows = PickRule.Measures(set).Select(i => (I: i, League.Measures[i].Label, V: values[i], P: League.Pct(t, i, values[i], pool))).ToList();
        if (rows.Count(r => r.P != null) < 3) { Attributes("No statistics for this position", true); return; }      // a goalkeeper up front
        BlackBox.Made("pickdata");
        Away(); Seen(_keys, false); _why = null; _settled = true;
        var head = Panel("Performance data");
        if (League.Score(t, values, w, pool) is { } score)
        {
            KeyFindings.Lbl(head, "Data score", 12f, KeyFindings.Muted).style.marginRight = 8;
            Tip.Add(KeyFindings.Lbl(head, score.score.ToString(), 18f, KeyFindings.Hex(Scale.Band(score.score)), true), (_, __) => ScoreTip.Of("", t, values, w, pool));
        }

        var (wide, high) = Room();
        Func<string, float> letters = x => Sheet.Wide(x, Label) * 0.93f;
        float r = PizzaLabels.Round(rows.Select(x => x.Label).ToList(), Label, wide, high, letters, Split);
        var canvas = Canvas(wide, high);
        int peers = League.Peers(t, pool);
        string against = Guards.PeerPhrase(peers, t.Short, pool.League, pool.Ours, League.MinMinutes);
        Tip.Info Says(int i) => Hover.PctTip(rows[i].Label + (rows[i].Label.EndsWith("%") || rows[i].Label == "Clean sheets" ? "" : " / 90"), rows[i].V, rows[i].P, against, League.Middle(t, rows[i].I, pool));
        Hover.Pizza(canvas, rows.Select(x => (x.Label, x.P)).ToList(), new Vector2(wide / 2f, high / 2f), r, Keep, Label, Says, Split, letters, new Glow(), _host, mid: rows.Select(x => League.MedianAt(t, x.I, pool)).ToArray());

        string among = $"Percentiles among {peers} {Guards.Group(t.Short, peers)}", whole = $"{among}, {pool.League}";
        var foot = KeyFindings.Lbl(_panel, string.IsNullOrEmpty(pool.League) || Sheet.Wide(whole, 11f) > wide ? among : whole, 11f, KeyFindings.Muted);
        foot.style.height = Foot; foot.style.flexShrink = 0; foot.style.unityTextAlign = TextAnchor.MiddleCenter; foot.style.whiteSpace = WhiteSpace.NoWrap;
        if (_lines++ < 12) Out.Line($"pickdata: position {_mask} ({t.Short}), role {_role:0} {(_with ? "in" : "out of")} possession, as {set}; {(_man.Ours ? "the squad's figures" : $"{_man.Got}/{_man.Asked} values")} in {(Time.realtimeSinceStartup - _since) * 1000:0} ms, {rows.Count(x => x.P != null)} of {rows.Count} ranked, box {wide:0} x {high:0}, pizza {r:0}");
    }
}
