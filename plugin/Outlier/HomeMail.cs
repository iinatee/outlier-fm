using System;
using System.Collections.Generic;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.48.0 (seen once: after a night the list stood half-way down on Home, six new messages out of sight): FM's own message list on Home shows the newest message once new ones have
// come. FM keeps one place for the list on Home and the one on the Messages page together (both are PortalMessagesTabContent, SharedPersistenceID "PortalMessages", for the whole
// session), so Home stood where the user had scrolled to there, and new messages came in above. Whoever scrolls the list on Home, or presses in it, keeps their place. The Messages page
// is left alone. After 0.48.2, where this did nothing: every message's row holds a list of its own for its tags (#Tags), with a scroll view and an upright bar of its own, and all of
// those stand before the outer list's bar in the tree. The first bar was one of them, always at the top. So the message list itself is looked for now.
// Log: "homemail:", what the list looked like once after new messages, every time it is put to the newest, and how it ended.
internal static class HomeMail
{
    private static readonly HomeMailRule Rule = new();
    private static int _notes, _faults;
    private static bool _told;                   // what the list looked like has been said since the last new messages
    private static float _from = -1f;            // Home has been looked at since then
    private static bool Off => _faults >= 3;

    // Mail: more are unread than before
    internal static void Came() { Rule.Came(); _told = false; _from = -1f; }
    internal static void NewSave() => Rule.Reset();

    // HomeSite, every beat with Home up. tile: FM's Messages on Home
    internal static void Hand(VisualElement tile)
    {
        if (Off || tile?.panel == null) return;
        try
        {
            if (Mouse.current is not { } m || !m.leftButton.isPressed && m.scroll.ReadValue().y == 0f || ProcTime.Up || Beneath.Page != null) return;
            var at = PointerDeviceState.GetPointerPosition(0, ContextType.Player);
            if (tile.worldBound.Contains(new Vector2(at.x, at.y))) Rule.Hand();
        }
        catch (Exception e) { Fault(e); }
    }

    // and a few times a second
    internal static void Look(VisualElement tile, float now)
    {
        if (Off || tile == null) return;
        try
        {
            bool days = ProcTime.Up || ContinueCard.On, seen = Beneath.Page == null && ClubStage.Showing(tile), due = Rule.Due;
            var bar = due ? Bar(tile) : null;
            float value = bar?.value ?? 0f, low = bar?.lowValue ?? 0f, high = bar?.highValue ?? 0f, down = bar == null ? -1f : value - low;
            bool put = Rule.Look(seen, days, float.IsNaN(down) || float.IsInfinity(down) ? -1f : down, now);
            if (!due) return;
            if (put) bar.value = low;
            if (seen && !days && !_told)
            {
                if (_from < 0f) _from = now;
                if (bar != null || now - _from >= HomeMailRule.Stands)
                {
                    _told = true;
                    Note(bar == null ? $"new messages came, but no message list is on show on Home ({Count(tile, "unity-scroll-view")} scroll views in the tile)"
                        : $"new messages came: the list on Home, {Place(bar, tile)}, stood at {value:0} of {low:0} to {high:0} ({Count(tile, "unity-scroller--vertical")} upright bars in the tile)");
                }
            }
            if (put) Note($"the list stood {down:0} down: to the newest{(seen && !days ? "" : days ? ", while the game went on" : ", before Home was looked at")}, now at {bar.value:0}");
            if (!Rule.Due) Note(Rule.End switch
            {
                HomeMailRule.Ending.Top => $"the newest message is on top, put there {Rule.Puts} times since Home was looked at",
                HomeMailRule.Ending.Hand => $"left at {value:0}: the user has scrolled the list or pressed in it",
                _ => $"left at {value:0}: FM put it back {Rule.Puts} times",
            });
        }
        catch (Exception e) { Fault(e); }
    }

    // The upright scroll bar of the message list that is on show (FM has one for each of the four tabs). A list's scroll view stands before those in its rows
    private static Scroller Bar(VisualElement tile)
    {
        var all = UQueryExtensions.Query(tile, null, "unity-scroll-view").ToList(); var views = new List<(bool, bool)>();
        for (int i = 0; i < all.Count && i < 60; i++)
        {
            bool messages = Messages(all[i]);
            views.Add((messages, messages && ClubStage.Showing(all[i])));
            if (HomeMailRule.Pick(views) is >= 0 and var at) return all[at].TryCast<ScrollView>()?.verticalScroller;
        }
        return null;
    }

    // The list right round a scroll view is FM's message list
    private static bool Messages(VisualElement view)
    {
        var a = view.hierarchy.parent;
        for (int n = 0; a != null && n < 6; n++, a = a.hierarchy.parent) if (a.TryCast<StreamedListView>() is { } list) return list.TryCast<MessagesStreamedObjectList>() != null;
        return false;
    }

    private static int Count(VisualElement tile, string of) => UQueryExtensions.Query(tile, null, of).ToList().Count;
    private static string Place(VisualElement e, VisualElement tile)
    {
        string s = ""; int named = 0;
        for (var a = e.hierarchy.parent; a != null && a.Pointer != tile.Pointer && named < 4; a = a.hierarchy.parent) if (!string.IsNullOrEmpty(a.name)) { s = "#" + a.name + (named++ == 0 ? "" : " ") + s; }
        return s.Length == 0 ? "without a name" : s;
    }

    private static void Note(string what) { if (_notes++ < 60) Out.Line("homemail: " + what); }
    private static void Fault(Exception e) { if (_faults++ < 3) Out.Line($"homemail: {(Off ? "off for this session: " : "")}{Settings.FirstLine(e.Message)}"); }
}
