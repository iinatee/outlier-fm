using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The badges under Coach Report on a player's page, each with what it means (overview.profile and flag_row have the template's part: FM's list with
// a row for each badge, its title, and its reason as a text that isn't seen). Here the reason is put beside the title, in the room there is
// (FlagRule). It asks FM for nothing. [Views] ProsCons.
internal static class FlagRows
{
    private const string Name = "OlrFlags";
    public static bool Wants(string nm) => nm == Name;

    private sealed class Line { public VisualElement Row; public string Title = "", Reason = ""; public bool Whole = true; }
    private static readonly List<Line> Shown = new();
    private static readonly List<(VisualElement El, StyleLength Was)> Moved = new();
    private static VisualElement _room, _wrapped;
    private static uint _ver;
    private static float _at, _since;
    private static string _sig;
    private static bool _broken;
    private static int _notes;

    public static void Notice(VisualElement e)
    {
        if (_broken || _room != null && _room.Pointer == e.Pointer) return;
        _room = e; _sig = null; _ver = 0; _at = 0; _since = Time.realtimeSinceStartup; Shown.Clear(); Moved.Clear(); _wrapped = null;
        Tip.Add(e, (mouse, _) => Hint(e, mouse));
    }

    public static void Tick(float now)
    {
        if (_broken || _room == null) return;
        try
        {
            if (_room.panel == null) { _room = null; Shown.Clear(); return; }
            // FM fills the rows when it has them, and again for the next player: looked at when anything on the page has changed
            uint ver = Ui.Ver(_room);
            if (ver != 0 && ver == _ver || now - _since > 1.5f && now - _at < 0.1f) return;
            _at = now;
            Look();
            _ver = Ui.Ver(_room);
        }
        catch (Exception e) { _broken = true; _room = null; Out.Line("flagrows: off for this session: " + Hover.FirstLine(e.Message)); }
    }

    private static void Look()
    {
        float wide = _room.layout.width, high = _room.layout.height;
        if (float.IsNaN(wide) || wide < 60 || float.IsNaN(high) || high < 1) return;
        var words = new List<VisualElement>(); All(_room, "OlrFlag", 0, words);
        var all = new List<(VisualElement Words, TextElement Title, string Name, string Reason)>();
        var sig = new StringBuilder().Append((int)wide).Append('x').Append((int)high);
        foreach (var w in words)
        {
            // a row FM keeps for the next player isn't shown
            if (w.worldBound.height < 1 && w.resolvedStyle.display == DisplayStyle.None) continue;
            var title = First(w, "OlrFlagTitle")?.TryCast<TextElement>(); if (title == null) continue;
            string name = title.text ?? "", why = First(w, "OlrFlagWhy")?.TryCast<TextElement>()?.text ?? "";
            if (name == "" && why == "") continue;
            all.Add((w, title, name, why)); sig.Append('|').Append(w.Pointer).Append(name).Append('/').Append(why);
        }
        if (sig.ToString() == _sig) return;
        _sig = sig.ToString(); Shown.Clear();
        // FM's own widths and order again, for a player with fewer
        foreach (var (el, was) in Moved) try { el.style.width = was; } catch { }
        Moved.Clear();
        if (_wrapped != null) { try { _wrapped.style.flexDirection = StyleKeyword.Null; _wrapped.style.flexWrap = StyleKeyword.Null; } catch { } _wrapped = null; }
        if (all.Count == 0) return;
        var (cols, rows) = FlagRule.Lay(all.Select(q => (q.Name, q.Reason)).ToList(), wide, high);
        VisualElement list = null;
        for (int i = 0; i < all.Count; i++)
        {
            var (w, title, name, reason) = all[i]; var r = rows[i];
            var row = w.hierarchy.parent;                       // FM's row: the badge, then the words
            var rs = row.style; rs.paddingLeft = 0; rs.paddingRight = 0; rs.alignItems = Align.FlexStart; rs.minHeight = FlagRule.RowH; rs.width = Length.Percent(100);
            if (row.hierarchy.childCount > 0) { var b = row.hierarchy[0].style; b.width = FlagRule.Badge - 4; b.flexShrink = 0; if (row.hierarchy[0].hierarchy.childCount > 0) row.hierarchy[0].hierarchy[0].style.marginLeft = 0; }
            var ws = w.style; ws.flexBasis = 0; ws.flexShrink = 1; ws.minWidth = 0; ws.flexDirection = r.Under ? FlexDirection.Column : FlexDirection.Row; ws.marginLeft = r.Title ? 4 : 0; ws.minHeight = r.Lines * FlagRule.RowH;
            var ts = title.style; ts.display = r.Title ? DisplayStyle.Flex : DisplayStyle.None; ts.height = FlagRule.RowH; ts.unityTextAlign = TextAnchor.MiddleLeft; ts.marginLeft = 0; ts.paddingLeft = 0;
            var say = First(w, "OlrFlagSays")?.TryCast<Label>();
            if (say == null) { say = KeyFindings.Lbl(w, "", FlagRule.Size, KeyFindings.Soft); say.name = "OlrFlagSays"; say.pickingMode = PickingMode.Ignore; }
            var ss = say.style; ss.display = r.Text == "" ? DisplayStyle.None : DisplayStyle.Flex; ss.whiteSpace = WhiteSpace.Normal; bool one = r.Under ? r.Lines == 2 : r.Lines == 1; ss.height = one ? FlagRule.RowH : StyleKeyword.Auto; ss.unityTextAlign = one ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft; ss.flexShrink = 1; ss.minWidth = 0;
            ss.flexGrow = r.Under ? 0 : 1; ss.flexBasis = r.Under ? StyleKeyword.Auto : 0; ss.marginLeft = r.Under ? 0 : FlagRule.Gap; ss.paddingTop = r.Under || one ? 0 : 1; ss.color = KeyFindings.Soft;
            if (say.text != r.Text) say.text = r.Text;
            Shown.Add(new Line { Row = row, Title = ProConRule.Plain(name), Reason = FlagRule.Whole(reason), Whole = r.Whole });
            list ??= Holder(row, all.Count > 1 ? all[1].Words.hierarchy.parent : null);
            // more of them than there are lines: two beside each other, or only the badges
            for (var c = row.hierarchy.parent; cols != 1 && c != null && list != null && c.Pointer != list.Pointer; c = c.hierarchy.parent)
            {
                // FM's own list, scroll view and item in each of its rows are as wide as that row
                Moved.Add((c, c.style.width)); bool whole = c.hierarchy.parent.Pointer != list.Pointer;
                c.style.width = whole ? Length.Percent(100) : cols == 2 ? Length.Percent(50) : new StyleLength(FlagRule.Badge);
            }
        }
        if (list != null && cols != 1) { list.style.flexDirection = FlexDirection.Row; list.style.flexWrap = Wrap.Wrap; _wrapped = list; }
        if (_notes++ < 6) Out.Line($"flagrows: {all.Count} badges in {wide:0} x {high:0}, {(cols == 1 ? "a row each" : cols == 2 ? "two beside each other" : "badges only")}, {rows.Count(q => !q.Whole)} with more under the mouse; FM's words: {string.Join(" | ", all.Select((q, i) => $"{q.Name} / {(q.Reason.Length > 120 ? q.Reason.Substring(0, 120) + "..." : q.Reason)} > {rows[i].Text}")).Replace("\r", "").Replace("\n", " ~ ")}");
    }

    // what holds all of the rows: the nearest element above the first that is above the second as well
    private static VisualElement Holder(VisualElement a, VisualElement b)
    {
        if (b == null) return null;
        for (var p = a.hierarchy.parent; p != null && p.Pointer != _room.Pointer; p = p.hierarchy.parent)
            for (var q = b.hierarchy.parent; q != null && q.Pointer != _room.Pointer; q = q.hierarchy.parent) if (q.Pointer == p.Pointer) return p;
        return null;
    }

    // only for what didn't go into the row
    private static Tip.Info Hint(VisualElement room, Vector2 local)
    {
        var at = room.LocalToWorld(local);
        for (int i = 0; i < Shown.Count; i++)
        {
            var l = Shown[i];
            if (l.Whole || l.Row.panel == null || !l.Row.worldBound.Contains(at)) continue;
            return new Tip.Info { Rest = i.ToString(), Title = l.Title, Note = l.Reason == l.Title ? null : l.Reason, Below = l.Row.worldBound };
        }
        return null;
    }

    private static VisualElement First(VisualElement e, string name, int depth = 0)
    {
        if (e.name == name) return e;
        if (depth >= 6) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], name, depth + 1) is { } hit) return hit;
        return null;
    }

    private static void All(VisualElement e, string name, int depth, List<VisualElement> into)
    {
        if (e.name == name) { into.Add(e); return; }
        if (depth >= 16) return;
        for (int i = 0; i < e.hierarchy.childCount; i++) All(e.hierarchy[i], name, depth + 1, into);
    }
}
