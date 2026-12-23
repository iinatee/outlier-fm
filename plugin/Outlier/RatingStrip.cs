using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.9 (WTS idea 20, Nathan 21 Dec 22:08 "All five, in the doc's order"): a player's last 20 match ratings as a strip
// of small bars on the profile, under its own heading (#OlrAvgRating, playerpage.py; until 23 Dec beside an average the
// header has too). Each bar's height and colour is its rating (KeyFindings.RatingCol, as an average of the same figure); an unrated
// match is a flat grey tick. Hover a bar: that match (date, teams, rating) and the strip's average, last five, best and
// worst. Figures are FM's own: Player.Form.PlayerFormFixturesList, the list behind FM's Performance > Form
// chart (MatchRating, Fixture.FixtureDate, Fixture.hometeam.Name / awayteam.Name). Read paced (Idle), re-read when the
// profile's arrows move to another player; a fault takes it away for the session. [Views] RatingStrip.
internal static class RatingStrip
{
    private const string RowName = "OlrAvgRating";
    public static bool Wants(string nm) => nm == RowName;

    private sealed class M
    {
        public TypedValue Src;
        public readonly RatingForm.Match R = new();
    }
    private const float H = 40f, Bar = 24f, Gap = 3f;

    private static VisualElement _row, _strip;
    private static Label _none;
    private static TypedValue _player;
    private static int _notes, _gotVer, _builtVer = -1, _ratVer, _state, _listsIn;
    private static float _next, _checkAt, _askedAt, _builtAt, _since;
    private static bool _broken, _shown, _listGot;
    private static readonly List<M> Rows = new();
    private static readonly Queue<M> ToAsk = new();
    private static readonly Answers _ans = new("ratingstrip");   // 0.10.15
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static List<RatingForm.Match> _order = new();

    private static void Note(string s) { if (_notes++ < 20) Out.Line("ratingstrip: " + s); }

    public static void Notice(VisualElement row)
    {
        if (_broken) return;
        if (_row != null && _row.Pointer == row.Pointer && _row.panel != null) return;
        Drop();
        _row = row;
        _since = Time.realtimeSinceStartup;
        _next = 0; _checkAt = 0;
    }

    private static void Reset()
    {
        Fm.Release(Handles);
        Rows.Clear(); ToAsk.Clear(); _order = new();
        _ans.Clear(); _listGot = false;
        _player = null; _state = 0; _listsIn = 0; _builtVer = -1;
        if (_strip != null) _strip.style.display = DisplayStyle.None;
        Unsay();
        _shown = false;
    }

    private static void Unsay() { try { _none?.RemoveFromHierarchy(); } catch { } _none = null; }

    private static void Drop()
    {
        Reset();
        try { _strip?.RemoveFromHierarchy(); } catch { }
        _row = _strip = null;
    }

    public static void Tick(float now)
    {
        if (_row == null) return;
        try
        {
            if (_row.panel == null) { Drop(); return; }
            if (ToAsk.Count > 0)
            {
                long until = Idle.ForPage();   // 0.10.15: on screen and waited for
                bool first = true;
                while (ToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until)) { first = false; Ask(ToAsk.Dequeue()); }
                if (ToAsk.Count == 0) _next = 0;
            }
            if (now < _next) return;
            _next = _builtVer >= 0 ? now + 0.25f : now;   // 0.10.15: every frame until the bars are there
            if (now >= _checkAt)
            {
                // re-checked every second: the profile's arrows move to another player on the same page (as ProfileFill)
                _checkAt = now + 1f;
                var p = Fm.Context(_row, "player", out var where) ?? Fm.Context(_row, "person", out where);
                if (p == null)
                {
                    if (now - _since > 5f) { Note("no player above the row: nothing shown"); _checkAt = now + 5f; }
                    else if (now - _since < 1f) _checkAt = now + 0.03f;   // 0.10.15: FM binds the row a frame or two later
                    return;
                }
                if (_player == null || !Same(p, _player))
                {
                    Reset();
                    _player = p;
                    _state = 1;
                    _askedAt = now;
                    bool done = false, got = false;
                    Handles.Add(Fm.Request(_player, "Form.PlayerFormFixturesList", v =>
                    {
                        if (got) return;
                        if (!done) { done = true; _listsIn++; }
                        if (v == null) return;
                        got = true; _gotVer++;
                        var l = Fm.AsList(v);
                        int n = Fm.N(l);
                        for (int i = 0; i < Math.Min(n, 40); i++)
                        {
                            var row = Fm.AsTyped(l[i]);
                            if (row == null) continue;
                            var m = new M { Src = row };
                            m.R.Index = i;
                            Rows.Add(m);
                            ToAsk.Enqueue(m);
                        }
                        _next = 0;
                        _ans.Clear(); _listGot = true;
                    }));
                    Note($"player from {where}: form list asked");
                    return;
                }
            }
            if (_state != 1) return;
            if (_listsIn < 1 && now - _askedAt < 3f || !_listGot && now - _askedAt < 0.3f) return;   // FM may answer null first
            if (ToAsk.Count > 0) return;
            // 0.10.15: a figure FM never sends no longer holds the bars for 3 s (Answers)
            if (_builtVer < 0 && !_ans.Settled(now, true, 3f)) return;
            if (_builtVer == _gotVer && _ratVer == Ratings.Version) return;   // the league read moves the colours' limits
            if (_builtVer >= 0 && now - _builtAt < 0.5f) return;
            _builtVer = _gotVer; _ratVer = Ratings.Version; _builtAt = now;
            Build();
        }
        catch (Exception e)
        {
            _broken = true;
            try { _strip?.RemoveFromHierarchy(); } catch { }
            Fm.Release(Handles);
            _row = null;
            Out.Line("ratingstrip: off for this session: " + Hover.FirstLine(e.Message));
        }
    }

    private static bool Same(TypedValue a, TypedValue b)
    {
        try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; }
    }

    private static void Ask(M m)
    {
        void Q(string path, Action<TypedValue> sink)
        {
            bool done = false, got = false;   // a value after a first null answer is still taken
            _ans.Sent(path);
            Handles.Add(Fm.Request(m.Src, path, v => { if (got) return; if (!done) { done = true; _ans.In(path); } if (v == null) return; got = true; _gotVer++; try { sink(v); } catch { } }));
        }
        string S(TypedValue v) { try { return Fm.Text(v?.AsString() ?? ""); } catch { return ""; } }
        Q("MatchRating", v => { var x = Fm.Num(v); m.R.Rating = x == null ? float.NaN : RatingForm.Norm(x.Value); });
        Q("Fixture.FixtureDate", v =>
        {
            string s = v?.AsString() ?? "";
            m.R.DateKey = RatingForm.DateKey(s);
            var d = ContractPlan.GameDate(s);
            m.R.Date = d.Year > 0 ? $"{d.Day}/{d.Month}/{d.Year}" : S(v);
        });
        Q("Fixture.hometeam.Name", v => m.R.Home = S(v));
        Q("Fixture.awayteam.Name", v => m.R.Away = S(v));
    }

    // ---- drawing -------------------------------------------------------------------------------------------------------

    private static void Build()
    {
        if (_row == null) return;
        _order = RatingForm.Order(Rows.Select(m => m.R), false);
        if (_strip == null || _strip.hierarchy.parent == null || _strip.hierarchy.parent.Pointer != _row.Pointer)
        {
            try { _strip?.RemoveFromHierarchy(); } catch { }
            _strip = new VisualElement { name = "olr-rating-strip" };
            var s = _strip.style;
            s.flexDirection = FlexDirection.Row;
            s.alignItems = Align.FlexEnd;
            s.flexGrow = 1; s.flexShrink = 1; s.minWidth = 0;
            s.height = H;
            s.display = DisplayStyle.None;
            _strip.pickingMode = PickingMode.Position;
            _row.hierarchy.Add(_strip);
            Tip.Add(_strip, (lp, rect) => BarTip(lp, rect));
        }
        _strip.Clear();
        if (_order.Count == 0)
        {
            _strip.style.display = DisplayStyle.None;
            if (_none == null) { _none = Lbl(_row, "No matches rated yet", 13, Muted); _none.style.alignSelf = Align.Center; }
            Note("no matches in the form list: said so"); return;
        }
        Unsay();
        _strip.style.maxWidth = _order.Count * (Bar + Gap);   // few matches: the bars keep their width, and the pointer finds the right one
        for (int i = 0; i < _order.Count; i++)
        {
            var m = _order[i];
            var slot = new VisualElement();
            slot.style.flexGrow = 1; slot.style.flexBasis = 0; slot.style.maxWidth = Bar;
            slot.style.height = H; slot.style.justifyContent = Justify.FlexEnd;
            slot.style.marginRight = i < _order.Count - 1 ? Gap : 0;
            slot.pickingMode = PickingMode.Ignore;
            var bar = new VisualElement();
            bar.pickingMode = PickingMode.Ignore;
            if (float.IsNaN(m.Rating)) { bar.style.height = 1; bar.style.backgroundColor = Hex(0x4A5666); }
            else { bar.style.height = RatingForm.Height(m.Rating, H); bar.style.backgroundColor = RatingCol(m.Rating); Radius(bar, 1.5f); }
            slot.Add(bar);
            _strip.Add(slot);
        }
        if (!_shown) { _shown = true; _strip.style.display = DisplayStyle.Flex; Fade.Reveal(_strip, 0.16f); }
        var sum = RatingForm.Sum(_order);
        Note($"built: {_order.Count} matches ({sum.Rated} rated), order by {(_order.All(m => m.DateKey > 0) ? "date" : "FM's list")}, average {RatingForm.Fmt(sum.Avg)}, last five {RatingForm.Fmt(sum.Last5)}; "
            + $"first {_order[0].Date} {RatingForm.Fmt(_order[0].Rating)}, last {_order[^1].Date} {RatingForm.Fmt(_order[^1].Rating)}");
    }

    private static Tip.Info BarTip(Vector2 lp, Rect rect)
    {
        if (_order.Count == 0 || rect.width <= 0) return null;
        int i = Math.Clamp((int)(lp.x / (rect.width / _order.Count)), 0, _order.Count - 1);
        var m = _order[i];
        var sum = RatingForm.Sum(_order);
        var t = new Tip.Info { Title = $"Last {_order.Count} matches", Accent = Hex(0x9DB9DA) };
        string teams = m.Home != "" || m.Away != "" ? $"{m.Home} v {m.Away}" : "";
        t.Row(m.Date != "" ? m.Date : $"Match {i + 1}", float.IsNaN(m.Rating) ? "no rating" : RatingForm.Fmt(m.Rating), float.IsNaN(m.Rating) ? Muted : RatingCol(m.Rating));
        if (teams != "") t.Row("", teams, Soft);
        t.Row($"Average of the {sum.Rated} rated", RatingForm.Fmt(sum.Avg), float.IsNaN(sum.Avg) ? Muted : RatingCol(sum.Avg));
        t.Row("Last five", RatingForm.Fmt(sum.Last5), float.IsNaN(sum.Last5) ? Muted : RatingCol(sum.Last5));
        t.Row("Best / worst", $"{RatingForm.Fmt(sum.Best)} / {RatingForm.Fmt(sum.Worst)}");
        return t;
    }
}
