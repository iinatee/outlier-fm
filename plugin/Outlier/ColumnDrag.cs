using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// A column is moved by its heading (owner 1 Jan 2027: "I should be able to click and drag"): taken with the left button and let go between two others. A press without a move is what it always was
// (sorted by it). The page says where its headings stand at that moment (Strip); what is to be done is told as the menu's own presses are ("cols:put:wage>age"). Listens where all of the list lies.
internal sealed class ColumnDrag
{
    internal sealed class Strip { public List<Grip> Grips; public float X, Top, Bottom, Foot; }      // on the screen; X: where the grips count from; Foot: how far down the line goes
    // The strip of a list that draws itself: its headings stand side by side in head, from pad on; foot: what the line goes down to
    internal static Strip Of(VisualElement head, VisualElement foot, float pad, IEnumerable<(string Key, string Name, float W, bool Acts)> cols, string first, bool leads)
    {
        if (head?.panel == null) return null; var o = head.worldBound; float x = pad; var l = new List<Grip>(); foreach (var (key, name, w, acts) in cols) { l.Add(new(key, name, x, w, acts ? "sort:" + key : null, leads && key == first)); x += w; }
        return new() { Grips = l, X = o.x, Top = o.y, Bottom = o.yMax, Foot = Math.Max(o.yMax, foot?.panel != null ? foot.worldBound.yMax : 0) };
    }
    // A heading's ground: a little lighter than the page, and lit under the mouse
    internal static void Ground(VisualElement cell, bool on)
    {
        cell.AddToClassList("HasSIClickable"); cell.pickingMode = PickingMode.Position; var edge = Hex(Olr.Tile); var bg = on ? Hex(Olr.Picked) : Hex(Olr.White, 0.06f); cell.style.backgroundColor = bg; Border(cell, 1, edge); Radius(cell, 4); Tip.Hot(cell, bg, on ? bg : Hex(Olr.White, 0.16f), edge, edge);
    }
    private const float Far = 6;
    private readonly VisualElement _on; private readonly string _part; private readonly Func<Vector2, Strip> _find; private readonly Action<string> _do; private readonly List<object> _keep = new();
    private Strip _strip; private Grip _grip; private Vector2 _from; private VisualElement _tag, _line; private string _to; private static int _notes;

    internal ColumnDrag(VisualElement on, string part, Func<Vector2, Strip> find, Action<string> does)
    {
        _on = on; _part = part; _find = find; _do = does;
        void Listen<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { try { what(e); } catch (Exception x) { Lift(); if (_notes++ < 8) Out.Line($"columns: {_part}: drag: {Hover.FirstLine(x.Message)}"); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); _keep.Add(safe); _keep.Add(d); on.RegisterCallback(d, TrickleDown.TrickleDown);
        }
        Listen<PointerDownEvent>(e =>
        {
            Lift(); if (e.button != 0) return; var at = (Vector2)e.position; if (_find(at) is not { } s) return; int i = s.Grips.FindIndex(g => at.x - s.X >= g.X && at.x - s.X < g.X + g.W); if (i < 0 || s.Grips[i] is { Stays: true, Do: null }) return;
            _strip = s; _grip = s.Grips[i]; _from = at; e.StopPropagation();
        });
        Listen<PointerMoveEvent>(e => { if (_strip == null) return; if ((e.pressedButtons & 1) == 0) Lift(); else Carry((Vector2)e.position); });
        Listen<PointerUpEvent>(e =>
        {
            if (_strip == null || e.button != 0) return; bool moved = _tag != null; var g = _grip; string to = _to; Lift(); e.StopPropagation();
            if (!moved) { if (g.Do != null && ((Vector2)e.position - _from).magnitude < Far * 2) _do(g.Do); } else if (to != null) _do($"cols:put:{g.Key}>{to}");
        });
    }

    private void Carry(Vector2 at)
    {
        var o = _on.worldBound;
        if (_tag == null)
        {
            if (_grip.Stays || (at - _from).magnitude < Far) return; Tip.Again();
            _line = new VisualElement { name = "olr-column-line", pickingMode = PickingMode.Ignore }; var l = _line.style; l.position = Position.Absolute; l.width = 3; l.backgroundColor = Hex(Olr.Accent); Radius(_line, 1.5f); _on.hierarchy.Add(_line);
            _tag = new VisualElement { name = "olr-column-drag", pickingMode = PickingMode.Ignore }; ClubStage.Dress(_tag); var q = _tag.style; q.position = Position.Absolute; q.paddingLeft = q.paddingRight = 10; q.paddingTop = q.paddingBottom = 4; q.backgroundColor = Hex(Olr.Picked); Border(_tag, 1, Hex(Olr.Accent)); Radius(_tag, 5);
            Lbl(_tag, _grip.Name, 13f, Color.white, true).style.whiteSpace = WhiteSpace.NoWrap; _on.hierarchy.Add(_tag);
        }
        _tag.style.left = at.x - o.x + 12; _tag.style.top = at.y - o.y + 10; var (to, x) = ColumnRule.Lands(_strip.Grips, _grip.Key, at.x - _strip.X); _to = to;
        _line.style.display = to == null ? DisplayStyle.None : DisplayStyle.Flex; _tag.style.opacity = to == null ? 0.6f : 1f; if (to == null) return;
        _line.style.left = _strip.X + x - 1.5f - o.x; _line.style.top = _strip.Top - o.y; _line.style.height = Math.Max(20, _strip.Foot - _strip.Top);
    }
    internal bool On => _tag != null;
    internal void Lift() { _strip = null; _to = null; foreach (var e in new[] { _tag, _line }) try { e?.RemoveFromHierarchy(); } catch { } _tag = _line = null; }
}
