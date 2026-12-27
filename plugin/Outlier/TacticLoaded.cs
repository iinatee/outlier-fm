using System;
using FM.GamePlugin;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A tactic loaded from Create New Tactic is gone to (Nathan 27 Dec 2026, of 0.45.1, where FM stays on the set-up page until Cancel is pressed: "Have it go there automatically when
// loaded."). FM's Cancel is one event to the tactics, with nothing in it: it ends the making of a new one, and the page of the tactic in use comes back. The same event is sent here once
// FM's window of saved tactics, opened from the first step, was closed by its Load Tactic (TacticLoadedRule); that button's name is ours (tacticsetup.loads). Nothing else is written to
// FM. Without the event the page stays, with FM's Cancel on it, as before. Part of [Views] TacticSetup. Log: "tacticsetup: a tactic was loaded".
internal static class TacticLoaded
{
    internal const string Window = "AddOnLoadBrowser"; private const string Button = "OlrLoadThis";
    private const uint LeaveNew = unchecked((uint)InteropEventIDs.EventFmxTacticCreatorCancel);
    private static TacticLoadedRule _rule = new();
    private static TypedValue _tactics;
    private static int _count = -1, _step = -1; private static bool _making, _has, _failed, _windowGone;
    private static float _sentAt = -1f; private static string _said = ""; private static int _lines;
    private static VisualElement _window, _button;
    private static Action<PointerDownEvent> _press; private static EventCallback<PointerDownEvent> _heard;      // one for all windows, kept for good: FM's elements call it

    private static void Say(string s) { if (_lines++ < 60) Out.Line("tacticsetup: " + s); }

    // The page was opened: what FM says of the club's tactics, now and whenever it changes
    internal static void Watch(ClubAsk ask, TypedValue tactics)
    {
        Forget(); if (_failed) return; _tactics = tactics;
        ask.Ask(tactics, "TacticCount", v => _count = Whole(v), false);
        ask.Ask(tactics, "HasTactic", v => _has = ClubAsk.Yes(v), false);
        ask.Ask(tactics, "TacticCreatorCurrentStage", v => _step = Whole(v), false);
        ask.Ask(tactics, "IsCreatingTactic", v => _making = ClubAsk.Yes(v), false);
    }
    private static int Whole(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? -1 : (int)n; }

    internal static void Forget() { Let(); _rule = new(); _tactics = null; _count = _step = -1; _making = _has = false; _sentAt = -1f; _said = ""; }

    private static void Let()
    {
        try { if (_window != null && _heard != null) _window.UnregisterCallback(_heard, TrickleDown.TrickleDown); } catch { }
        _window = _button = null;
    }

    // From FM opening a panel (Fade): its window of saved tactics. Other pages open it too
    internal static void Opened(VisualElement window)
    {
        if (_tactics == null || _failed) return;
        if (!Page) { Say("FM's window of saved tactics was opened, not from the set-up"); return; }
        Let(); _window = window; _windowGone = false; _rule.Opened(_count);
        if (_heard == null)
        {
            _press = e => { try { if (_window != null && e.button == 0) _rule.Pressed(On(e.position), Time.realtimeSinceStartup); } catch { } };
            _heard = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(_press);
        }
        window.RegisterCallback(_heard, TrickleDown.TrickleDown);
        Say($"FM's window of saved tactics is open: {Said()}");
    }

    private static bool On(Vector2 at)
    {
        if (_button?.panel == null) _button = _window.Q(Button, (string)null);
        return _button != null && _button.enabledInHierarchy && _button.worldBound.Contains(at);
    }

    // The first step is on the screen; FM's own word for it where that can't be seen
    private static bool Page => TacticSetup.FirstStep || _making && _step == 0;
    private static string Said() => $"{_count} tactics{(_has ? "" : ", none in use")}, {(_making ? $"one being made, step {_step}" : "none being made")}";

    internal static void Look(float now)
    {
        if (_tactics == null) return;
        if (_sentAt >= 0f && now - _sentAt > 1f) { _sentAt = -1f; if (Page) Say("FM stayed on the set-up page; its Cancel leads to the tactic"); }
        if (_count >= 0 && _step >= 0 && Said() is var said && said != _said) { _said = said; Say(said); }
        if (!_rule.Waits) return;
        bool there = _window != null && TacticSetup.Shown(_window);
        bool go = _rule.Loaded(there, Page, _count, _has, now);
        if (!there && !_windowGone) { _windowGone = true; Let(); Say($"FM's window of saved tactics was closed{(_rule.ByLoad ? " by Load Tactic" : "")}"); }
        if (there) return;
        if (!go) { if (!_rule.Waits && _rule.ByLoad) Say($"nothing to go to after a load: {Said()}"); return; }
        try
        {
            var to = _tactics.Get()?.TryCast<TacticReference>(); var game = GameSubsystems.Get<GameInteropSubsystem>();
            if (to == null || game == null) { Say($"a tactic was loaded, but {(to == null ? "there is nothing to tell FM about" : "FM doesn't listen")}"); return; }
            Say($"a tactic was loaded ({Said()}): on to it"); _sentAt = now;
            game.SendEvent(LeaveNew, to, null);
        }
        catch (Exception e) { _failed = true; _tactics = null; Out.Line("tacticsetup: can't go on to the loaded tactic: " + Hover.FirstLine(e.Message)); }
    }
}
