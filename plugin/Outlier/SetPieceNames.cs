using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The names under the letters on the Set Pieces pitch (tactics.py, set_piece_spot): FM places the letters where the routine has the
// players, often side by side, so a name goes to the side of its letter where it lies over nothing (NameSpots). A name is met when FM
// turns the switch OlrSpotSwitch (Fade's hook); nothing is searched for. A name without room for it (a crowded goalmouth) isn't shown: the lists beside say who it is. Without this every name stands under its letter.
internal static class SetPieceNames
{
    private const string Turner = "OlrSpotSwitch", Holder = "OlrSpot", Name = "OlrSpotName", Room = "BaseStyle";
    private const float Every = 0.15f, Wide = 160f;     // Wide: OlrSpot's width (tactics.py SPOT_NAME)
    private const int Most = 48;

    private sealed class One { public VisualElement Letter, Holder, Room; public TextElement Te; public bool Out; }

    private static readonly List<One> All = new(), Seen = new();
    private static readonly HashSet<IntPtr> Met = new();
    private static float _next;
    private static int _errors, _lines;
    private static float _last;

    public static void NewSave() { All.Clear(); Seen.Clear(); Met.Clear(); _last = 0f; }

    // from Fade's hook on FM turning a switch
    public static void Turned(BindableSwitchElement turner)
    {
        if (_errors > 5 || turner.name != Turner || !Settings.On("SetPieceNames")) return;
        var te = turner.Q(Name, (string)null)?.TryCast<TextElement>();
        if (te == null) return;              // nobody
        _last = 0f; _next = 0f;
        if (!Met.Add(te.Pointer)) return;
        VisualElement h = turner; while (h != null && h.name != Holder) h = h.parent;
        VisualElement r = h; while (r != null && r.name != Room) r = r.parent;
        if (h?.parent == null || r == null) { Met.Remove(te.Pointer); return; }
        if (All.Count >= Most) { All.RemoveAll((Predicate<One>)(o => o.Te.panel == null)); Met.Clear(); foreach (var o in All) Met.Add(o.Te.Pointer); Met.Add(te.Pointer); }
        All.Add(new One { Letter = h.parent, Holder = h, Room = r, Te = te });
    }

    public static void Tick(float now)
    {
        if (All.Count == 0 || _errors > 5 || now < _next) return;
        _next = now + Every;
        try { Look(); }
        catch (Exception e) { if (_errors++ < 3) Out.Line("setpiecenames: " + Settings.FirstLine(e.Message)); }
    }

    private static void Look()
    {
        Seen.Clear(); float mark = 0f; VisualElement room = null;
        for (int i = 0; i < All.Count; i++)
        {
            var o = All[i];
            if (o.Te.panel == null) continue;                               // the page is closed
            if (room == null) room = o.Room;
            if (o.Room.Pointer != room.Pointer) continue;                    // one pitch at a time: the one on screen
            var b = o.Letter.worldBound; float w = o.Te.layout.width;
            if (!(b.width > 0f) || !(w > 0f)) continue;
            mark = mark * 1.7f + b.x + 3f * b.y + 7f * w; Seen.Add(o);
        }
        if (Seen.Count == 0 || Mathf.Abs(mark - _last) < 0.01f) return;      // nothing moved, nobody changed
        _last = mark;
        int n = Seen.Count; float[] x = new float[n], y = new float[n], wide = new float[n], high = new float[n];
        var at = room.worldBound; float k = 1f;
        for (int i = 0; i < n; i++)
        {
            var o = Seen[i]; var b = o.Letter.worldBound; float own = o.Letter.layout.width; k = own > 0f ? b.width / own : 1f;
            x[i] = (b.x - at.x) / k; y[i] = (b.y - at.y) / k; wide[i] = o.Te.layout.width; high[i] = o.Te.layout.height;
        }
        var side = NameSpots.Place(x, y, wide, high, at.width / k, at.height / k); int moved = 0, out_ = 0;
        for (int i = 0; i < n; i++)
        {
            var o = Seen[i]; bool none = side[i] == NameSpots.None;
            if (none != o.Out) { o.Out = none; o.Holder.style.visibility = none ? Visibility.Hidden : Visibility.Visible; }
            if (none) { out_++; continue; }
            var p = NameSpots.At(side[i], wide[i], high[i]); if (side[i] != NameSpots.Below) moved++;
            o.Holder.style.left = p.X - (Wide - wide[i]) / 2f - 1f; o.Holder.style.top = p.Y - 1f;
        }
        if (_lines < 8) { _lines++; Out.Line($"setpiecenames: {n} names, {moved} beside or over the letter, {out_} without room left out"); }
    }
}
