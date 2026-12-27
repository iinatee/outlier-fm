using System;
using System.Collections.Generic;
using FM.GamePlugin;
using FM.Match;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A shout taken back before it is given (Nathan 27 Dec 2026, of 0.43: "I want to be able to cancel shouts if I accidentally select one."). FM keeps a chosen shout until "a suitable
// moment to communicate your message"; until then its bar reads "Shouting", and nothing happens on a press there. FM can take it back, but offers it only in the window it opens when a
// goal falls while a shout waits (FMMatchUIComponent.CancelShoutsOnClick): one event to the match's tactic, with nothing in it. The same event is sent here, from a cross beside
// "Shouting". A shout that has been given is given: FM has nothing for that.
internal static class ShoutBack
{
    private const uint CancelShout = unchecked((uint)InteropEventIDs.EventFmxCancelTeamTouchlineTalk);      // 547776B8 in FM's own call
    private static VisualElement _switch, _part; private static float _findAt, _sentAt = -1; private static bool _failed; private static int _notes;
    private static FMMatchUIComponent _match;

    private static void Note(string s) { if (_notes++ < 20) Out.Line("shout: " + s); }

    internal static void Tick(VisualElement root, float now)
    {
        if (_failed || root == null || now < _findAt) return; _findAt = now + 0.2f;
        try
        {
            if (_switch?.panel == null) { _switch = root.panel?.visualTree.Q("shouts-pending-switch", (string)null); _part = null; } if (_switch == null) return;
            if (_part?.panel == null && _switch.Q((string)null, "tactical-tweaks-badge") is { } badge) { _part = badge.hierarchy.parent; Crossed(badge); }
            if (_sentAt < 0) return;
            if (!Waits) { Note($"FM took the shout back after {(now - _sentAt) * 1000:0} ms"); _sentAt = -1; }
            else if (now - _sentAt > 3) { Note("FM still says that the shout waits, 3 s after it was asked to take it back"); _sentAt = -1; }
        }
        catch (Exception e) { _failed = true; Note("left alone: " + Hover.FirstLine(e.Message)); }
    }

    private static bool Waits => _part is { panel: not null } e && e.areAncestorsAndSelfDisplayed;

    // The cross alone takes it back, and has a round ground while the mouse is on it (Nathan 27 Dec 2026, of 0.44: "Needs a hover over the X - only clicking the X should cancel it.")
    private const float Wide = 21; private static VisualElement _cross; private static readonly List<object> Kept = new();
    private static void Crossed(VisualElement badge)
    {
        if (badge.Q("olr-shout-back", (string)null) is { } there) { _cross = there; return; }
        var c = new VisualElement { name = "olr-shout-back", pickingMode = PickingMode.Position }; var s = c.style; s.width = s.height = Wide; s.marginLeft = 5; s.marginRight = -4; s.flexShrink = 0; s.alignSelf = Align.Center;
        s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = Wide / 2;
        foreach (float turn in new[] { 45f, -45f })
        {
            var b = new VisualElement { pickingMode = PickingMode.Ignore }; var q = b.style; q.position = Position.Absolute; q.left = (Wide - 13) / 2; q.top = (Wide - 2) / 2; q.width = 13; q.height = 2; q.backgroundColor = Color.white;
            q.rotate = new Rotate(new Angle(turn, AngleUnit.Degree)); c.Add(b);
        }
        Kept.Clear(); ClubView.Light(Kept, c, new Color(1, 1, 1, 0.3f)); badge.Add(c); _cross = c;
    }

    // On the cross, while a shout waits
    internal static bool Press(VisualElement root, Vector3 at) => !_failed && _sentAt < 0 && root != null && Waits && _cross?.panel != null && _cross.worldBound.Contains((Vector2)at);

    internal static void Cancel()
    {
        try
        {
            if (_match == null) _match = UnityEngine.Object.FindFirstObjectByType<FMMatchUIComponent>();
            var tactic = _match != null ? _match.m_tacticReference : null; var game = GameSubsystems.Get<GameInteropSubsystem>();
            if (tactic == null || game == null) { Note($"can't be taken back: {(tactic == null ? "no tactic" : "FM doesn't listen")}"); return; }
            game.SendEvent(CancelShout, tactic, null); _sentAt = Time.realtimeSinceStartup; Note("asked FM to take it back");
        }
        catch (Exception e) { _failed = true; Note("can't be taken back: " + Hover.FirstLine(e.Message)); }
    }
}
