using System;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Outlier;

// From FM's pitch to our bench (owner 2 Jan 2027: "You should be able to drag a player from the pitch to the bench in order to sub them off when mid match."). On the
// pitch the drag is FM's own, as it also changes places there. While it lasts the bench shows whom he can be changed with; once he is over the bench FM's drag is called off
// and ours goes on from there, the same as from your team's table. FM's table, which lies unseen under our bench, can't be dropped on in between.
internal static partial class MatchShape
{
    private sealed class Carry { public int No, Free; public Drag D; public bool Ours; public VisualElement Veiled; public DragAndDropSubsystem Hub; }
    private static Carry _carry; private static int _carried;
    internal static bool Carrying => _carry != null;

    // A press on a marker on FM's pitch: it may be the start of a drag
    private static void Pressed(Page p, Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase on)
    {
        Unhand(); if (!p.Grid || _swap != null || _s?.Field is not { } f || on?.TryCast<VisualElement>() is not { } e) return;
        for (int deep = 0; e != null && deep < 40 && e.Pointer != p.Pitch.Pointer; deep++, e = e.hierarchy.parent)
            for (int i = 0; i < f.Marks.Count; i++) if (f.Marks[i].Pointer == e.Pointer) { if (f.Slot[i] >= 0 && f.No[i] > 0) _carry = new Carry { No = f.No[i] }; return; }
    }

    // What was held is let go, FM's table is as it was
    private static void Unhand()
    {
        if (_carry is not { } c) return; _carry = null; Bare(c);
        if (c.D != null && _drag == c.D) { Lifted(c.D); _drag = null; }
    }
    private static void Bare(Carry c) { if (c.Veiled is not { } t) return; c.Veiled = null; try { t.style.visibility = StyleKeyword.Null; } catch { } }

    // Every frame from the press on
    internal static void Carried()
    {
        if (_carry is not { } c) return;
        try
        {
            if (_p is not { Grid: true, Shown: true } p || _s is not { } s || p.Host == null || p.Panel.panel == null || c.D != null && _drag != c.D) { Unhand(); return; }
            bool held = Mouse.current is { } m && m.leftButton.isPressed; var q = PointerDeviceState.GetPointerPosition(0, ContextType.Player); var at = new Vector3(q.x, q.y, 0);
            if (c.Ours)
            {
                // the page hears of the mouse by itself; this is for a release it isn't told of
                if (held) { c.Free = 0; Dragged(p, at, 1); } else if (++c.Free > 2) { var d = c.D; Unhand(); Let(p, d, at); }
                return;
            }
            c.Hub ??= GameSubsystems.Get<DragAndDropSubsystem>(); bool fms = c.Hub is { IsDragging: true };
            if (c.D == null)
            {
                if (!fms) { if (!held) Unhand(); return; }
                if (_swap != null || s.F.Of(c.No) is not { } man || !MatchGrid.Leaves(s.F, man)) { Unhand(); return; }
                c.D = _drag = new Drag { Man = man, On = true, Fms = true, From = at }; Aiming(p, _drag); _drag.Tag.pickingMode = PickingMode.Ignore; _drag.Beside.style.display = DisplayStyle.None;
                var o = p.Panel.worldBound; var aims = MatchGrid.Aims(man, false, _drag.All, null, o.width / p.K, o.height / p.K); aims.Key = "aims"; _drag.Aims.Show(new Bx { Kids = new() { aims } }.Zoom(p.K)); _drag.Aims.Pump(20);
                if (p.Table?.panel != null) { c.Veiled = p.Table; p.Table.style.visibility = Visibility.Hidden; }
            }
            var h = p.Host.worldBound; bool over = MatchGrid.OnSeats(s.F, (at.x - h.x) / p.K, (at.y - h.y) / p.K, p.W / p.K, p.H / p.K);
            // let go on the pitch, or called off; over the bench only if it all went quicker than a frame
            if (!fms) { var d = c.D; Unhand(); if (!held && over) { Say("let go at once"); Let(p, d, at); } return; }
            if (!over) { c.D.Aims.Pump(4); return; }
            c.Hub.CancelDrag(); if (c.Hub.IsDragging) { Note("FM doesn't let go of him over the bench"); Unhand(); return; }
            Bare(c); c.Ours = true; c.D.Fms = false; c.D.Tag.pickingMode = PickingMode.Position; c.D.Beside.style.display = DisplayStyle.Flex; Say("taken over from FM"); Aimed(p, c.D, at);
            void Say(string how) { if (_carried++ < 6) Note($"{c.No} from FM's pitch over the bench: {how}"); }
        }
        catch (Exception x) { Unhand(); Note("drag from the pitch: " + Hover.FirstLine(x.Message)); }
    }
}
