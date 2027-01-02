using System;
using FM.GamePlugin;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.59.2 (owner 2 Jan 2027: "Right clicking the Pkd row to remove players from the tactic is slow and buggy - it might not work at all.").
//
// A right click on the Pkd box is FM's own: it takes the player out of the eleven, or picks one who isn't in it. His log has the order reach the game with the click. But the table is sorted by Pkd, so
// FM sorts it again in the next frames: his row goes to the end, out of sight, and the next man's row, with a position in its box too, comes up under the mouse. That looks as if nothing had happened,
// and the next click takes out the next man, or puts the first one back.
//
// Now the rows stay where they are while the mouse is on the table, and the box changes in its place: it says "Pick", and another right click picks him again. FM sorts once the mouse has left the table,
// or as soon as anything else is changed. Nothing is put in FM's order: its list isn't told of the new value until then (StreamedListView.OnSortingDataChanged), and is then asked to sort in the
// way it does by itself after such a change (ApplySorting). Any other sorting, by a heading or of a new list, goes through at once and ends this.
// Hooks: GamePlugin.SendEvent, StreamedListView.OnSortingDataChanged. Not in a match. [Views] PickedRowsStay. Log: "pickstays:".
internal static class PickStays
{
    private const uint Order = unchecked((uint)InteropEventIDs.EventFmxTeamSelectionClearOrPickPlayerAuto);
    private const int Lines = 30;

    private static float _at = -1f;              // the last right click on a Pkd box; under 0: none, and nothing here does anything
    private static float _on, _off, _first;      // on the table for the last time; since when it isn't; how long FM took for the first change
    private static StreamedListView _list; private static IntPtr _source;
    private static int _orders, _waits, _lines; private static string _other; private static bool _broken;

    public static void Install(Harmony h)
    {
        var plugin = typeof(GameInteropSubsystem).Assembly.GetType("FM.GamePlugin.GamePlugin") ?? throw new TypeLoadException("FM's way to the game wasn't found");
        h.Patch(AccessTools.Method(plugin, "SendEvent"), prefix: new HarmonyMethod(typeof(PickStays), nameof(Told)));
        h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.OnSortingDataChanged)), prefix: new HarmonyMethod(typeof(PickStays), nameof(Changed)));
    }

    public static void NewSave() => Drop();

    private static float Now => Time.realtimeSinceStartup;
    private static void Drop() { _at = -1f; _list = null; _source = IntPtr.Zero; _orders = _waits = 0; _other = null; }
    private static void Note(string s) { if (_lines++ < Lines) Out.Line("pickstays: " + s); }
    private static void Fail(Exception x) { Drop(); _broken = true; Out.Line("pickstays: off: " + Hover.FirstLine(x.Message)); }

    // The game is told something
    private static void Told(uint __0)
    {
        if (_broken) return;
        if (__0 == Order)
        {
            if (MatchMode.Live) return;
            _at = Now; _orders++; if (_list == null) { _waits = 0; _other = null; }
        }
        else if (_list != null && PageKeepRule.Changes(__0, true)) _other ??= ((InteropEventIDs)unchecked((int)__0)).ToString().Replace("EventFmx", "");
    }

    // What a row of a list is sorted by has come, or is another now. False: FM's list isn't told
    private static bool Changed(StreamedListView __instance)
    {
        if (_at < 0f) return true;
        try
        {
            if (_list != null && _list.Pointer != __instance.Pointer) return true;
            int rows = __instance.m_indices?.Count ?? 0, sorted = __instance.m_receivedSortingData;
            if (_list == null)
            {
                if (!PickStaysRule.Waits(Now - _at, Under(__instance), sorted, rows)) return true;
                _list = __instance; _source = Source(__instance); _first = Now - _at; _on = Now;
            }
            else if (!PickStaysRule.Whole(sorted, rows) || Source(__instance) != _source) { Note("FM sorts the table anew by itself"); Drop(); return true; }
            _waits++;
            return false;
        }
        catch (Exception x) { Fail(x); return true; }
    }

    private static IntPtr Source(StreamedListView list) => list.SourceData?.Pointer ?? IntPtr.Zero;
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
            if (_list == null)
            {
                if (now - _at <= PickStaysRule.Answers) return;
                Note($"{_orders} right clicks on Pkd, and no row of the table under the mouse was to go elsewhere within {PickStaysRule.Answers:0} s"); Drop();
                return;
            }
            if (_list.panel == null || Source(_list) != _source) { Drop(); return; }          // its page is gone, or it shows others
            if (Under(_list)) _on = now;
            _off = now - _on;
            var m = UnityEngine.InputSystem.Mouse.current; bool held = m != null && (m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed);
            if (!PickStaysRule.Sorts(_off, held, _other != null) && !MatchMode.Live) return;
            var list = _list; bool whole = PickStaysRule.Whole(list.m_receivedSortingData, list.m_indices?.Count ?? 0);
            Note($"{_orders} right clicks on Pkd; the first was answered after {_first * 1000:0} ms, {_waits} changes of place waited; sorted {(_other != null ? "after " + _other : "once the mouse was off the table")}, {now - _at:0.0} s after the last click");
            Drop();
            if (whole) list.ApplySorting();
        }
        catch (Exception x) { Fail(x); }
    }
}
