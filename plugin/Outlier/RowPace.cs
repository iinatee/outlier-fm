using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using View = SI.UI.VirtualisedList.View;

namespace Outlier;

// After 0.51.0 (owner 29 Dec 2026, on 0.51: "It's a noticeable stutter that's only present on fm's own screens and it needs to go."): the rows of FM's lists a few a frame, as Outlier's own
// pages have always been made, not all of them in the one frame FM turns a page on in (RowRule).
//
//  * While a page is out of sight (Fade), FM is told of the first two rows of each list, and of a few more in each frame after. The page before it stands meanwhile, everything on the
//    screen keeps moving, and the page is shown once its last row is there (PageReveal.Coming).
//  * As the mouse is first on a list, FM makes the rows it keeps ready below and above, half the list's height each way, in that same frame: another stop, as you begin to use the page. They
//    are out of sight, so they come a few a frame too.
//  * After 0.52.0 (its first run: 100 to 128 ms in one frame at every visit to Squad once its list had been scrolled): a scroll bar that moves means the same to FM as the mouse, and a list that is
//    put back to where it stood (PageLeft) moved it. So all those rows out of sight were made at once, on a page nobody could see. On such a page FM is made to wait for the mouse again.
//
// Every row is FM's own, made by FM's own loop and in FM's order; only how far it goes in one call is less. What FM thinks is in sight (VisibleView) is told once, when all of it is there: it hangs its
// empty text, page numbers and the like on it. A list that is short, cut to fit (Truncate), in pages, or in a row of another is left alone. Whatever goes wrong, FM's next call goes through as it is.
// Hook: VirtualisedList.VirtualisationController.BuildView. [Views] RowsInTurn. Log: "rowpace:".
internal static class RowPace
{
    private const string Part = "rowpace";
    private const float Longest = 1.5f;                       // a list that isn't whole by then gets the rest at once
    private const int Notes = 60;

    private sealed class Wait
    {
        public VirtualisedList List; public View Before; public IntPtr Page; public float At;
        public bool Ahead, Free; public float Share, Step, Percent;       // Ahead: only rows out of sight; Share: so much of FM's half a list, Step more each time
        public int Made, Idle;
    }
    private static readonly List<Wait> Waits = new();
    private static readonly List<StreamedListView> Again = new();            // these are to wait for the mouse again, once they are whole
    private static readonly RowRule.Pace Speed = new();
    private static int _left = RowRule.First, _made, _faults, _notes;
    private static bool _own, _others, _off;                  // whose call it is; FM made rows by itself in this frame
    private static float _asked = -10f;

    // of the page being made, for the log
    private static int _rows, _lists, _frames, _aheadNotes, _quietNotes;
    private static float _from, _long, _first; private static double _ms;
    private static string _page = "";

    internal static bool Moving => Waits.Count + Again.Count > 0;
    internal static bool Off => _off || Settings.PartOff(Part);              // what is under way is finished in one go then

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(VirtualisedList.VirtualisationController), nameof(VirtualisedList.VirtualisationController.BuildView)),
            prefix: new HarmonyMethod(typeof(RowPace), nameof(Before)), postfix: new HarmonyMethod(typeof(RowPace), nameof(After)));
        Out.Line("rowpace: the rows of FM's lists come a few a frame while a page is out of sight");
    }

    // FM is asked for a page: until it announces it, its lists are known by being hidden
    internal static void Asked() => _asked = Time.realtimeSinceStartup;

    // Has this page rows to come?
    internal static bool Coming(VisualElement page)
    {
        if (page == null) return false;
        foreach (var w in Waits)
        {
            if (w.Ahead) continue;
            if (w.Page == IntPtr.Zero && Held(w.List) is { } on) Belongs(w, on);
            if (w.Page == page.Pointer) return true;
        }
        return false;
    }

    // The page out of sight this is in: one FM has announced, or one that is made ready beforehand (PageAhead)
    private static VisualElement Held(VisualElement e) => Fade.HeldPage(e) ?? PageKeep.MakesFor(e);

    // As many rows a frame as the page had time for on the last visit
    private static readonly Dictionary<string, int> Known = new();
    private static void Belongs(Wait w, VisualElement page)
    {
        w.Page = page.Pointer;
        if (_page != "") return;
        _page = page.name ?? "";
        if (Known.TryGetValue(_page, out int rows)) Speed.Begin(rows);
    }

    // two whole numbers side by side, as FM hands it on
    private static View Of(int start, int end) { long both = (uint)start | (long)end << 32; return System.Runtime.CompilerServices.Unsafe.As<long, View>(ref both); }

    private static Wait Of(VirtualisedList list) { foreach (var w in Waits) if (w.List.Pointer == list.Pointer) return w; return null; }

    internal struct Turn { public VirtualisedList List; public float Percent; public int New; public long At; }

    private static void Before(VirtualisedList.VirtualisationController __instance, ref View __0, out Turn __state)
    {
        __state = default;
        try
        {
            var list = __instance.List;
            if (list == null) return;
            var w = Waits.Count > 0 ? Of(list) : null;
            if (w is { Free: true }) { Done(w, list); return; }
            if (w == null && (Off || MatchMode.Live)) return;
            bool opening = Fade.HoldsPage || PageKeep.Makes || Time.realtimeSinceStartup - _asked < 1f;
            int start = __0._Start_k__BackingField, end = __0._End_k__BackingField;
            var has = list._ActiveView_k__BackingField;
            int from = has._Start_k__BackingField, to = has._End_k__BackingField;
            bool spare = list._OverprovisionEnabled_k__BackingField;         // the rows out of sight, too: not before the mouse was on the list
            bool under = w is { Ahead: false }, takes = under || w == null && opening && end - start > RowRule.Few && Takes(__instance, list);
            if (takes && spare && Waiting(list)) spare = false;
            if (under || takes && !spare)
            {
                var cut = RowRule.Of(start, end, from, to, _own ? _left : Math.Min(_left, RowRule.First), w != null);      // with FM at its own work there is less room
                if (cut.New > 0)
                {
                    _left = Math.Max(0, _left - cut.New); _made += cut.New; if (!_own) _others = true;
                    __state.List = list; __state.New = cut.New; __state.Percent = -1f; __state.At = Stopwatch.GetTimestamp();
                }
                if (cut.All) { if (w != null) { w.Made += cut.New; Done(w, list); } return; }
                if (w == null)
                {
                    w = new Wait { List = list, Before = list.m_view, At = Time.realtimeSinceStartup };
                    if (_lists++ == 0) { _from = w.At; _rows = _frames = 0; _long = _first = 0f; _ms = 0; _page = ""; Speed.Begin(RowRule.First); }
                    if (Held(list) is { } on) Belongs(w, on);
                    Waits.Add(w);
                }
                w.Made += cut.New;
                __0 = Of(start, cut.End);
                list.m_view = __0;                      // as if it had been told: it asks its listeners when this changes
                return;
            }
            if (end <= start || !spare) return;
            // Where rows differ in height FM works out first where the uppermost one goes, and only then asks for it: with fewer of them all would stand in the wrong place. Where they are all of
            // one height it goes by what stands (FixedSizeVirtualisationController.SetView)
            bool anywhere = start <= 0 || __instance.TryCast<FixedSizeVirtualisationController>() != null;
            if (w == null)
            {
                if (!anywhere) return;
                int first = start > 0 ? Math.Max(0, __instance.OverprovisionStart(start)) : 0, last = __instance.OverprovisionEnd(end), missing = RowRule.Ahead(start, end, first, last, from, to);
                if (missing == 0 || !Alone(list)) return;
                var (share, step) = RowRule.Spread(start, end, first, last, Speed.Rows);
                w = new Wait { List = list, Ahead = true, At = Time.realtimeSinceStartup, Percent = list._OverprovisionPercent_k__BackingField, Share = share, Step = step };
                Waits.Add(w);
                if (_aheadNotes++ < 12) Out.Line($"rowpace: #{Name(list)}: {missing} rows out of sight{(start > 0 ? $", from row {start}" : "")}, {Speed.Rows} a frame");
            }
            if (w.Share >= 1f || !anywhere) { Waits.Remove(w); return; }         // all of FM's
            __state.List = list; __state.Percent = w.Percent; _made++; _others = true;      // how many exactly is FM's to say: nothing to learn a pace from
            list._OverprovisionPercent_k__BackingField = w.Percent * w.Share;
        }
        catch (Exception x) { Fail(x); }
    }

    private static void After(Turn __state)
    {
        if (__state.List == null) return;
        try
        {
            if (__state.Percent >= 0f) { __state.List._OverprovisionPercent_k__BackingField = __state.Percent; return; }
            _rows += __state.New; _ms += (Stopwatch.GetTimestamp() - __state.At) * 1000.0 / Stopwatch.Frequency;
        }
        catch (Exception x) { Fail(x); }
    }

    // The whole of it is made in this call: FM tells its listeners, from what they knew before the first piece
    private static void Done(Wait w, VirtualisedList list)
    {
        Waits.Remove(w);
        if (!w.Ahead) list.m_view = w.Before;
    }

    // Is it one of the lists of a page out of sight, and not one in another's row?
    private static bool Takes(VirtualisedList.VirtualisationController by, VirtualisedList list)
    {
        if (list._Truncate_k__BackingField || by.m_tableFocusScrollType == TableFocusScrollType.Pagination) return false;
        if (Held(list) == null && list.resolvedStyle.visibility != Visibility.Hidden) return false;
        return Alone(list);
    }

    // FM's list around it is to wait for the mouse, the keyboard or a scroll bar, as it did before its own moved (StreamedListView.StopDeferringOverprovision, WaitForInteraction).
    // False: it has none, or FM always wants those rows
    private static bool Waiting(VirtualisedList list)
    {
        StreamedListView of = null; int up = 0;
        for (var a = list.hierarchy.parent; a != null && up < 12; a = a.hierarchy.parent, up++) if (a.TryCast<StreamedListView>() is { } v) { of = v; break; }
        if (of == null || of.ListElement is not { } its || its.Pointer != list.Pointer) return false;
        list._OverprovisionEnabled_k__BackingField = false;
        if (!Again.Exists(v => v.Pointer == of.Pointer)) { Again.Add(of); if (_quietNotes++ < 12) Out.Line($"rowpace: #{Name(list)}: moved out of sight, the rows beyond wait for the mouse"); }
        return true;
    }

    private static bool Alone(VirtualisedList list)
    {
        IntPtr kind = Il2CppClassPointerStore<VirtualisedList>.NativeClassPtr; int up = 0;
        for (var a = list.hierarchy.parent; a != null && up < 80; a = a.hierarchy.parent, up++) if (IL2CPP.il2cpp_object_get_class(a.Pointer) == kind) return false;
        return true;
    }

    // Every frame, before FM lays anything out: how long the last one took, and the next few rows
    internal static void Frame(float dt)
    {
        Speed.Frame(dt, _made, !_others);
        if (_lists > 0) { _frames++; if (_frames == 1) _first = dt; else if (dt > _long) _long = dt; }
        _made = 0; _others = false; _left = Speed.Rows;
        if (_lists > 0 && !Waits.Exists(w => !w.Ahead)) Note();
    }

    internal static void Tick(float now)
    {
        for (int i = 0; i < Waits.Count && _left > 0; i++)
        {
            var w = Waits[i];
            try
            {
                if (w.List.panel == null) { Waits.RemoveAt(i--); continue; }      // its page is gone
                if (w.List._IsBuildingView_k__BackingField) continue;
                if (PageKeep.Waits(w.Page)) { w.At += Time.unscaledDeltaTime; continue; }      // made ready beforehand, and somebody has just asked for another
                if (Off || MatchMode.Live || now - w.At > Longest || w.Idle > 4) w.Free = true;
                int made = w.Made;
                if (w.Ahead) { w.Share += w.Step; _left = 0; }
                _own = true; try { w.List.UpdateView(); } finally { _own = false; }
                if (w.Free || i >= Waits.Count || Waits[i] != w) { Waits.Remove(w); i--; }
                else if (!w.Ahead && w.Made == made) w.Idle++; else w.Idle = 0;
            }
            catch (Exception x) { Waits.Remove(w); i--; Fail(x); }
        }
        for (int i = Again.Count - 1; i >= 0; i--)
        {
            var v = Again[i];
            try
            {
                if (v.panel != null && v.ListElement is { } list) { if (Of(list) != null) continue; v.WaitForInteraction(); }      // one that was let go of waits as FM fills it again
                Again.RemoveAt(i);
            }
            catch (Exception x) { Again.RemoveAt(i); Fail(x); }
        }
    }

    private static void Note()
    {
        if (_notes++ < Notes)
            Out.Line($"rowpace: #{_page}: {_rows} rows of {_lists} lists in {_frames} frames, {(Time.realtimeSinceStartup - _from) * 1000:0} ms; the first {_first * 1000:0} ms, then {_long * 1000:0} ms at most; "
                + $"{_ms / Math.Max(1, _rows):0.0} ms to make a row, {Speed.Row * 1000:0.0} ms with its layout, {Speed.Rows} a frame, a frame without {Speed.Usual * 1000:0.0} ms");
        if (_page != "" && _frames > 2) { if (Known.Count > 200) Known.Clear(); Known[_page] = Speed.Rows; }
        _lists = 0; _page = "";
    }

    private static string Name(VisualElement e) { int up = 0; for (var a = e; a != null && up < 12; a = a.hierarchy.parent, up++) if (!string.IsNullOrEmpty(a.name) && a.name != "View") return a.name; return ""; }

    private static void Fail(Exception x)
    {
        if (_faults++ < 3) Out.Line("rowpace: " + Hover.FirstLine(x.Message));
        if (_faults >= 3 && !_off) { _off = true; Out.Line("rowpace: off for this session: FM makes its rows as it always did"); }
    }
}
