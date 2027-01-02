using System;
using System.Collections.Generic;
using FM.GamePlugin;
using HarmonyLib;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.59.2 (owner 2 Jan 2027: "Right clicking the Pkd row to remove players from the tactic is slow and buggy - it might not work at all.").
//
// A right click on the Pkd box is FM's own: it takes the player out of the eleven, or picks one who isn't in it. The order reaches the game with the click, and the pitch shows it at once. Not so the table:
//  * FM sends all of it anew after each such change (StreamedListView.SetList) and sorts it from the start. It is sorted by Pkd, so his row goes to the end, out of sight, and every row under his moves up: the
//    next man's, with a position in its box too, comes up under the mouse. That looks as if nothing had happened, and the next click takes out the next man, or puts the first one back.
//  * While it sorts, FM keeps the mouse off the table: a click in that time does nothing.
//  * A row that has another man than before is unbound and bound anew (StreamedTable.OnRebindItem). With most rows moved that is one frame of 90 to 160 ms (the log of 0.60.0).
// 0.60.0 held back a change in what a row is sorted by. That could never work: once a list is sorted, FM stops asking for those figures (ClearSortingState), and only the next list sent sorts it again.
//
// Now the rows stay where they are while the mouse is on the table. The new list is taken, but in the places the rows had (PickStaysRule.Places) in place of sorting it: FM finds the same man in each row and
// leaves it alone, and the box changes in its place. It says "Pick", and another right click picks him again. FM sorts once the mouse has left the table, or as soon as anything else is changed.
// Any other sorting, by a heading or of a list with others in it, goes through at once and ends this.
// Hooks: GamePlugin.SendEvent, StreamedListView.SetList, StreamedListView.ApplySorting. Not in a match. [Views] PickedRowsStay. Log: "pickstays:".
internal static class PickStays
{
    private const uint Order = unchecked((uint)InteropEventIDs.EventFmxTeamSelectionClearOrPickPlayerAuto);
    private const int Lines = 40;
    private const int NewList = 2, NewSorting = 4, NewOrder = 16;      // what of a list is to be worked out again (StreamedListView.DirtyFlags)

    private static float _at = -1f;              // the last right click on a Pkd box; under 0: none, and nothing here does anything
    private static float _on, _off, _first, _long;      // on the table for the last time; since when it isn't; how long FM took for the first change; the longest frame since the click
    private static StreamedListView _list;
    private static int _orders, _sent, _lines; private static string _other, _seen; private static bool _broken, _flag;

    // the list that is being replaced: its men, and the number of each from the top of the table
    private static IntPtr _whose; private static readonly List<TypedValue> Men = new(); private static readonly List<int> Were = new();

    public static void Install(Harmony h)
    {
        var plugin = typeof(GameInteropSubsystem).Assembly.GetType("FM.GamePlugin.GamePlugin") ?? throw new TypeLoadException("FM's way to the game wasn't found");
        h.Patch(AccessTools.Method(plugin, "SendEvent"), prefix: new HarmonyMethod(typeof(PickStays), nameof(Told)));
        h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.SetList)), prefix: new HarmonyMethod(typeof(PickStays), nameof(Sent)));
        h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.ApplySorting)), prefix: new HarmonyMethod(typeof(PickStays), nameof(Sorted)));
    }

    public static void NewSave() => Drop();

    private static float Now => Time.realtimeSinceStartup;
    private static void Forget() { _whose = IntPtr.Zero; Men.Clear(); Were.Clear(); }
    private static void Drop() { _at = -1f; _list = null; _orders = _sent = 0; _long = 0; _other = null; _seen = null; _flag = false; Forget(); }
    private static void Note(string s) { if (_lines++ < Lines) Out.Line("pickstays: " + s); }
    private static void Fail(Exception x) { Drop(); _broken = true; Out.Line("pickstays: off: " + Hover.FirstLine(x.Message)); }

    // The game is told something
    private static void Told(uint __0)
    {
        if (_broken) return;
        if (__0 == Order)
        {
            if (MatchMode.Live) return;
            _at = Now; _orders++; if (_list == null) { _sent = 0; _long = 0; _other = null; }
        }
        else if (_list != null && PageKeepRule.Changes(__0, true)) _other ??= ((InteropEventIDs)unchecked((int)__0)).ToString().Replace("EventFmx", "");
    }

    // A list is about to be replaced: who stands where in it
    private static void Sent(StreamedListView __instance)
    {
        if (_at < 0f) return;
        try
        {
            if (((int)__instance.Dirty & NewList) != 0) { if (_whose != __instance.Pointer) Forget(); return; }      // one came already that isn't sorted yet: the order is that of the one before
            Forget();
            if (!Ours(__instance)) return;
            var from = __instance.SourceData; var order = __instance.m_indices; int n = from == null ? 0 : Fm.N(from);
            if (n == 0 || order == null || order.Count != n) { Seen($"the table had {n} rows, {order?.Count ?? 0} of them in their places"); return; }
            for (int i = 0; i < n; i++) { Men.Add(Fm.AsTyped(from[i])); Were.Add(order[i]); }
            if (_list == null && __instance.m_isSorting) { Forget(); Seen("FM was still sorting the table before"); return; }
            _whose = __instance.Pointer;
        }
        catch (Exception x) { Fail(x); }
    }

    // A list is about to be sorted from the start. False: it isn't, its rows are in their places already
    private static bool Sorted(StreamedListView __instance)
    {
        if (_at < 0f) return true;
        try
        {
            if (_whose != __instance.Pointer) { if (_list != null && _list.Pointer == __instance.Pointer) { Note("FM sorts the table anew by itself"); Drop(); } return true; }
            int what = (int)__instance.Dirty; var to = __instance.SourceData; var order = __instance.m_indices; int n = to == null ? 0 : Fm.N(to);
            if ((what & NewList) == 0 || (what & NewSorting) != 0 || order == null || order.Count != n) { Seen($"the table came anew with another sorting ({what}), {n} rows"); Forget(); _list = null; return true; }
            var men = new TypedValue[n];
            bool Same(int i, int k)
            {
                var a = Men[i]; var b = men[k] ??= Fm.AsTyped(to[k]);
                return a != null && b != null && (a.Pointer == b.Pointer || a.Equals(b));
            }
            int had = Men.Count; var places = PickStaysRule.Places(Were, had, n, Same, Now - _at <= PickStaysRule.Answers, out int found); Forget();
            if (places == null || places.Count != n) { Seen($"the table came anew with others in it: {found} of {had} are in the {n}"); _list = null; return true; }
            __instance.ClearSortingState();
            for (int i = 0; i < n; i++) order[i] = places[i];
            __instance.Dirty = (StreamedListView.DirtyFlags)((int)__instance.Dirty | NewOrder);
            if (_list == null) { _list = __instance; _first = Now - _at; _on = Now; }
            _sent++; _seen = $"{found} of {n} rows with the same player";
            return false;
        }
        catch (Exception x) { Fail(x); return true; }
    }

    private static void Seen(string s) => _seen = s;             // for the log, if nothing comes of it

    // Is this the table that was clicked: the one whose rows stay, or right after the click the one the mouse is on
    private static bool Ours(StreamedListView list)
    {
        if (_list != null) return _list.Pointer == list.Pointer;
        if (Now - _at > PickStaysRule.Answers || list.panel == null || PageKeep.Beside(list)) return false;
        if (Under(list)) { _flag = false; return true; }
        return _flag = list.m_pointerOverList;                   // FM's own word, where the two don't agree
    }

    private static bool Under(VisualElement e)
    {
        if (e.panel == null || PageKeep.Beside(e)) return false;
        var at = PointerDeviceState.GetPointerPosition(0, ContextType.Player);
        return e.worldBound.Contains(new Vector2(at.x, at.y));
    }

    public static void Tick(float now)
    {
        if (_at < 0f) return;
        try
        {
            if (now - _at < 1f) _long = Math.Max(_long, Time.unscaledDeltaTime);
            if (_list == null)
            {
                if (now - _at <= PickStaysRule.Answers) return;
                Note($"{_orders} right clicks on Pkd, and the rows weren't kept: {_seen ?? "no table under the mouse came anew"} within {PickStaysRule.Answers:0} s"); Drop();
                return;
            }
            if (_list.panel == null) { Drop(); return; }          // its page is gone
            if (_flag ? _list.m_pointerOverList : Under(_list)) _on = now;
            _off = now - _on;
            var m = UnityEngine.InputSystem.Mouse.current; bool held = m != null && (m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed);
            if (!PickStaysRule.Sorts(_off, held, _other != null) && !MatchMode.Live) return;
            var list = _list; if (!list.HasOnlyLocalSorting()) list.ResetIndices();      // a list the game itself sorts
            Note($"{_orders} right clicks on Pkd; the first was answered after {_first * 1000:0} ms, longest frame {_long * 1000:0} ms; the table came {_sent} times ({_seen}); sorted {(_other != null ? "after " + _other : "once the mouse was off the table")}, {now - _at:0.0} s after the last click");
            Drop();
            list.ApplySorting();
        }
        catch (Exception x) { Fail(x); }
    }
}
