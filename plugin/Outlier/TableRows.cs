using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;

namespace Outlier;

// The height of the rows in FM's tables (Preferences > Outlier; Display.RowOf says how high). Only a page's own table: as wide and as high as
// one, not the small ones in tiles, whose rows are made to fit their tile. FM tells a table's rows their height from one number it can be given
// again at any time (FixedElementSize, and one for a controller), and lays the rows out anew itself. A table is seen as FM fills it, which is
// before its page is shown (Fade), so its rows are not seen changing. Normal: nothing is touched.
internal static class TableRows
{
    private sealed class T { public StreamedListView L; public float At, Fm, FmPad; public bool Asked, Changed; }
    private const float MinW = 900, MinH = 420, Wait = 2;
    private static readonly List<T> All = new();
    private static int _version = 1, _notes, _errors;
    private static string _now = "normal";

    // Every table FM fills (Calm's hook). Kept with Normal too, so that a change reaches the page behind Preferences.
    internal static void Bound(StreamedListView l)
    {
        if (l == null || _errors > 5 || MatchMode.Live) return;
        foreach (var t in All) if (t.L.Pointer == l.Pointer) { t.At = Time.realtimeSinceStartup; t.Asked = false; return; }
        if (l.TryCast<StreamedTable>() == null) return;
        // room for it: those not on screen go first; one that goes has FM's height again, which is read anew if it is ever filled again
        if (All.Count >= 60) All.RemoveAll(t => { try { if (t.L.panel != null) return false; Back(t); } catch { } return true; });
        if (All.Count >= 60) { try { Back(All[0]); } catch { } All.RemoveAt(0); }
        All.Add(new T { L = l, At = Time.realtimeSinceStartup });
    }

    internal static void Tick(float now)
    {
        if (_version != Display.Version) { _version = Display.Version; if (_now != Display.Rows.Now) { _now = Display.Rows.Now; foreach (var t in All) { t.Asked = false; t.At = now; } } }
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var t = All[i];
            if (t.Asked) continue;
            // a page FM keeps out of sight waits until it is back
            try { if (t.L.panel == null) t.At = now; t.Asked = Fit(t) || now - t.At > Wait; }
            catch (Exception e) { All.RemoveAt(i); if (_errors++ < 3) Out.Line("tablerows: " + Settings.FirstLine(e.Message)); }
        }
    }

    private static void Back(T t)
    {
        if (!t.Changed) return;
        t.L.FixedElementSize = t.Fm; t.L.FixedElementSizeControllerOrTouch = t.FmPad; t.L.ApplyResolvedElementSize(true); t.Changed = false;
    }

    // True: decided
    private static bool Fit(T t)
    {
        if (!t.Changed && _now == "normal") return true;
        if (t.L.panel == null) return false;
        var b = t.L.layout;
        if (float.IsNaN(b.width) || b.width < 1 || b.height < 1) return false;            // not laid out yet
        if (!t.Changed) { if (b.width < MinW || b.height < MinH) return true; t.Fm = t.L.m_fixedElementSize; t.FmPad = t.L.m_fixedElementSizeControllerOrTouch; }
        float to = Display.RowOf(t.Fm), pad = Display.RowOf(t.FmPad);
        if (to == t.L.m_fixedElementSize && pad == t.L.m_fixedElementSizeControllerOrTouch) return true;
        t.Changed = true;
        t.L.FixedElementSize = to; t.L.FixedElementSizeControllerOrTouch = pad;
        t.L.ApplyResolvedElementSize(true);
        if (_notes++ < 12) Out.Line($"tablerows: {t.L.name} {b.width:0} x {b.height:0}: rows of {t.Fm:0} now {to:0} ({_now})");
        return true;
    }
}
