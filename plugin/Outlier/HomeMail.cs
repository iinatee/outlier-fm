using System;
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
// is left alone. Log: "homemail:".
internal static class HomeMail
{
    private static readonly HomeMailRule Rule = new();
    private static int _notes, _faults;
    private static bool Off => _faults >= 3;

    // Mail: more are unread than before
    internal static void Came() => Rule.Came();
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
            bool days = ProcTime.Up || ContinueCard.On, seen = Beneath.Page == null && ClubStage.Showing(tile);
            var bar = Rule.Due ? Bar(tile) : null;
            float down = bar == null ? -1f : bar.value - bar.lowValue;
            if (!Rule.Look(seen, days, float.IsNaN(down) || float.IsInfinity(down) ? -1f : down, now)) return;
            bar.value = bar.lowValue;
            if (_notes++ < 12) Out.Line($"homemail: new messages came and the list on Home stood {down:0} down: to the newest");
        }
        catch (Exception e) { Fault(e); }
    }

    // The upright scroll bar of the list that is on show
    private static Scroller Bar(VisualElement tile)
    {
        var all = UQueryExtensions.Query(tile, null, "unity-scroller--vertical").ToList();
        for (int i = 0; i < all.Count && i < 12; i++) if (all[i].TryCast<Scroller>() is { } s && s.hierarchy.parent is { } of && ClubStage.Showing(of)) return s;
        return null;
    }

    private static void Fault(Exception e) { if (_faults++ < 3) Out.Line($"homemail: {(Off ? "off for this session: " : "")}{Settings.FirstLine(e.Message)}"); }
}
