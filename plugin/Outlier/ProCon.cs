using System;
using System.Collections.Generic;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 23 Dec, after 0.16 (owner 17:12: "Better, but give me more, and tidy it up"), on a player's Overview (playerpage.state):
//  * the hint of a pro or con. FM's own stood over the headings and the other icons, and its title ran out of its edge. Here it
//    stands under all of the icons, its words whole. They are two texts FM fills in each icon (playerpage.pro_con).
//  * "In your squad": as high as the rows that fit whole, and the player the page is about in sight.
// It asks FM for nothing but why there is no list, when there is none. [Views] ProsCons.
internal static class ProCon
{
    private const string Icons = "OlrProsCons", Squad = "OlrSquad";
    public static bool Wants(string nm) => nm is Icons or Squad;

    private static readonly List<(VisualElement Disc, TextElement Short, TextElement Long)> Discs = new();
    private static IntPtr _block;
    private static float _read;
    private static VisualElement _squad, _room, _list;
    private static TextElement _where;
    private static ScrollView _sv;
    private static TypedValue _player;
    private static string _place;
    private static float _since, _next, _checkAt, _set = -1f;
    private static bool _seen, _broken, _told;
    private static int _notes, _pages;
    private static TextElement _empty;      // FM's words for no list
    private static TypedValue _report;
    private static bool? _ours, _scouted;
    private static float _whyAt;
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Asks = new();

    private static void Note(string s) { if (_notes++ < 12) Out.Line("procon: " + s); }

    public static void Notice(VisualElement e)
    {
        if (_broken) return;
        try
        {
            // on the block that is always there: FM makes the lists in it once it knows there is something in them
            if (e.name == Icons) { Tip.Add(e, (mouse, _) => Hint(e, mouse)); return; }
            if (_squad != null && _squad.Pointer == e.Pointer) return;
            Forget(); _squad = e; _room = _list = null; _where = null; _sv = null; _player = null; _place = null; _set = -1f; _seen = _told = false; _pages = 0;
            _since = Time.realtimeSinceStartup; _next = _checkAt = 0f;
        }
        catch (Exception x) { Fault(x); }
    }

    private static void Fault(Exception e) { _broken = true; _squad = null; Out.Line("procon: off for this session: " + Hover.FirstLine(e.Message)); }

    private static VisualElement Named(VisualElement e, string name, int depth)
    {
        if (e.name == name) return e;
        if (depth >= 20) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Named(e.hierarchy[i], name, depth + 1) is { } hit) return hit;
        return null;
    }

    private static void All(VisualElement e, string name, int depth, List<VisualElement> into)
    {
        if (e.name == name) { into.Add(e); return; }
        if (depth >= 20) return;
        for (int i = 0; i < e.hierarchy.childCount; i++) All(e.hierarchy[i], name, depth + 1, into);
    }

    // ---- the hint

    private static Tip.Info Hint(VisualElement all, Vector2 local)
    {
        var at = all.LocalToWorld(local);
        if (_block != all.Pointer) { _block = all.Pointer; Discs.Clear(); _read = -9f; }
        for (int look = 0; look < 2; look++)
        {
            for (int i = 0; i < Discs.Count; i++)
            {
                var (disc, shortly, sentence) = Discs[i];
                if (disc.panel == null || !disc.worldBound.Contains(at)) continue;
                var (title, note) = ProConRule.Words(shortly?.text, sentence?.text);
                if (title == "") return null;
                var whole = all.worldBound; bool pro = at.x < whole.center.x;      // pros left, cons right
                return new Tip.Info { Rest = i.ToString(), Title = title, Note = note, Accent = KeyFindings.Hex(pro ? Olr.GoodText : Olr.BadText), Below = pro ? whole : new Rect(whole.center.x + 8f, whole.y, whole.width / 2f, whole.height) };
            }
            // FM makes the icons when it has them, and more of them for the next player
            float now = Time.realtimeSinceStartup;
            if (look > 0 || now - _read < 0.5f) return null;
            _read = now; Discs.Clear();
            var found = new List<VisualElement>();
            All(all, "OlrProCon", 0, found);
            foreach (var f in found)
                if (f.hierarchy.childCount > 0) Discs.Add((f.hierarchy[0], Named(f, "OlrProShort", 0)?.TryCast<TextElement>(), Named(f, "OlrProLong", 0)?.TryCast<TextElement>()));
        }
        return null;
    }

    // ---- the squad list

    public static void Tick(float now)
    {
        if (_squad == null || now < _next) return;
        try
        {
            if (_squad.panel == null) { _squad = null; Forget(); return; }
            _next = now - _since < 1.5f || !_seen ? now : now + 0.25f;       // every frame until it stands
            if (_list == null)
            {
                _room = Named(_squad, "OlrSquadRoom", 0); _list = _room == null ? null : Named(_room, "OlrSquadList", 0);
                if (_list == null)      // nobody to compare with, or not there yet
                {
                    if (_room != null) Why(now);
                    // 0.17 had no answer from FM at all, and nothing in the log said so
                    if (!_told && now - _since > 3f) { _told = true; Note(_room == null ? "squad list: its place isn't there" : _room.hierarchy.childCount == 0 ? "squad list: FM hasn't answered" : "squad list: none from FM: " + ProConRule.Nobody(Report)); }
                    _next = now + (now - _since < 1.5f ? 0f : 1f); return;
                }
                _where = Named(_squad, "OlrSquadPlace", 0)?.TryCast<TextElement>();
            }
            if (_list.panel == null) { _list = null; _set = -1f; return; }
            float high = ProConRule.Height(_room.layout.height);
            if (high > 0 && high != _set)
            {
                _set = high; var s = _list.style;
                s.flexGrow = 0; s.flexShrink = 0; s.flexBasis = StyleKeyword.Auto; s.height = high; _seen = false; _pages = 0;
            }
            if (now >= _checkAt)
            {
                _checkAt = now + 0.5f; if (_room.panel != null) Why(now);      // the arrows may lead to a player without a list, on the same page
                var p = Fm.Context(_squad, "player", out _); string place = _where?.text;
                if (p != null && (_player == null || !Same(p, _player)) || place != _place) { _player = p ?? _player; _place = place; _seen = false; _pages = 0; _since = now; }
            }
            if (!_seen && _set > 0 && now - _since > 0.05f) See(now);
        }
        catch (Exception e) { Fault(e); }
    }

    // the club's own players are the coaches' to report on; null: FM hasn't said yet
    private static bool? Report => _ours == true || _scouted == true ? true : _ours == false && _scouted == false ? false : null;

    private static void Forget() { Fm.Release(Asks); _empty = null; _report = null; _ours = _scouted = null; _whyAt = 0f; }

    // No list: which of the two reasons it is, in FM's own line. Asked for once FM has made that line, and anew for the next player on
    // the same page.
    private static void Why(float now)
    {
        if (_empty != null && _empty.panel == null) _empty = null;
        if ((_empty ??= Words(_room, 0)) == null) return;
        var r = _report != null && now < _whyAt ? null : Fm.Context(_empty, "report", out _, true);
        if (r != null) _whyAt = now + 0.4f;
        if (r != null && (_report == null || !Same(r, _report)))
        {
            Fm.Release(Asks); _report = r; _ours = _scouted = null;
            Asks.Add(Fm.Request(r, "UseCoachReportLayout", v => { if (v != null && Same(r, _report)) _ours = ClubAsk.Yes(v); }));
            Asks.Add(Fm.Request(r, "HasScoutedInfo", v => { if (v != null && Same(r, _report)) _scouted = ClubAsk.Yes(v); }));
        }
        string says = ProConRule.Nobody(Report);
        if (_empty.text != says && !string.IsNullOrEmpty(_empty.text)) _empty.text = says;      // empty: FM hasn't written it yet
    }

    private static TextElement Words(VisualElement e, int depth)
    {
        if (e.TryCast<TextElement>() is { } t) return t;
        if (depth >= 5 || e.name == "OlrSquadList") return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Words(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }

    private static bool Same(TypedValue a, TypedValue b) { try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; } }

    // FM makes only the rows in view (and a few more): page by page until the one it has lit up is there
    private static void See(float now)
    {
        _sv ??= Scroller(_list, 0);
        if (_sv == null) { _seen = now - _since > 3f; return; }
        float view = _sv.layout.height, whole = _sv.contentContainer.layout.height;
        if (float.IsNaN(view) || view < 1 || whole < 1) { _seen = now - _since > 3f; return; }
        var rows = new List<VisualElement>(); All(_list, "OlrSquadRow", 0, rows);
        if (rows.Count == 0) { _seen = now - _since > 3f; if (_seen) Note($"squad list: no rows, {view:0} high"); return; }
        float y = _sv.scrollOffset.y, most = Math.Max(0f, whole - view);
        foreach (var r in rows)
        {
            if (r.hierarchy.childCount == 0 || !r.hierarchy[0].ClassListContains("player-comparison-row-highlighted")) continue;
            float at = r.worldBound.y - _sv.contentContainer.worldBound.y, to = Math.Min(most, ProConRule.Scroll(y, view, at));
            if (Math.Abs(to - y) > 0.5f) _sv.scrollOffset = new Vector2(0, to);
            _seen = true; Note($"squad list: {whole / ProConRule.RowH:0} players, {view / ProConRule.RowH:0.#} rows in view, the player is number {at / ProConRule.RowH + 1:0}");
            return;
        }
        if (now - _since < 0.3f) return;                   // the light comes a frame or two after the rows
        if (y < most - 0.5f && _pages++ < 12) { _sv.scrollOffset = new Vector2(0, Math.Min(most, y + view)); return; }
        if (y > 0.5f) _sv.scrollOffset = Vector2.zero;     // not one of them: the best at the top
        _seen = true; Note($"squad list: {whole / ProConRule.RowH:0} players, the player is not among them");
    }

    private static ScrollView Scroller(VisualElement e, int depth)
    {
        if (e.TryCast<ScrollView>() is { } s) return s;
        if (depth >= 5) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Scroller(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }
}
