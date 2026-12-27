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
// the club has a tactic more. FM doesn't tell: it works a figure out as an ask for it is opened, and not again while anybody has it open (MatchBeat). 0.46.0 and 0.46.1 kept their ask
// open and never heard of the third tactic. So FM is asked as its window of saved tactics opens and again once that has gone, each time anew (Pulse), and the two are compared. The names of
// the three places are asked for too, as no part of FM's page has those open. The press on Load Tactic is the second way, for when the answers show nothing. Nothing else is written to FM.
// Part of [Views] TacticSetup. Log: "tacticsetup:", each press in the window, what was under it, and what FM said (never a name).
internal static class TacticLoaded
{
    internal const string Window = "AddOnLoadBrowser"; private const string Button = "OlrLoadThis";
    private const uint LeaveNew = unchecked((uint)InteropEventIDs.EventFmxTacticCreatorCancel);
    private static TacticLoadedRule _rule = new();
    private static TypedValue _tactics;
    private static Pulse _asks; private static TacticLoadedRule.Facts _facts = new(); private static int _rounds;
    private static bool _failed; private static float _sentAt = -1f, _pressedAt = -1f; private static int _lines, _presses; private static string _said = "";
    private static VisualElement _window, _button;
    private static Action<PointerDownEvent> _press; private static EventCallback<PointerDownEvent> _heard;      // one for all windows, kept for good: FM's elements call it

    private static void Say(string s) { if (_lines++ < 80) Out.Line("tacticsetup: " + s); }

    // The page was opened
    internal static void Watch(TypedValue tactics) { Forget(); if (!_failed) _tactics = tactics; }
    internal static void Forget() { Let(); Quiet(); _rule = new(); _tactics = null; _sentAt = -1f; }

    private static void Let()
    {
        try { if (_window != null && _heard != null) _window.UnregisterCallback(_heard, TrickleDown.TrickleDown); } catch { }
        _window = _button = null;
    }
    private static void Quiet() { _asks?.End(); _asks = null; }

    // A new set of asks: nothing of an earlier one is kept, and none is open between two rounds
    private static void Asks()
    {
        Quiet(); var f = _facts = new(); _rounds = 0; _said = "";
        var a = _asks = new Pulse("tacticsetup", "the club's tactics", 0.25f, ClubAsk.PlaceOf(null, null, null)) { Silent = true };
        a.Num(_tactics, "TacticCount", n => f.Count = (int)n); a.Num(_tactics, "CurrentTacticSlot", n => f.InUse = (int)n); a.Num(_tactics, "TacticCreatorCurrentStage", n => f.Step = (int)n);
        a.Yes(_tactics, "HasTactic", b => f.Has = b); a.Yes(_tactics, "IsCreatingTactic", b => f.Making = b);
        for (int i = 0; i < 3; i++) { int k = i; a.Yes(_tactics, $"TacticSlot{k + 1}Valid", b => f.Taken[k] = b); a.Text(_tactics, $"TacticSlot{k + 1}Name", s => f.Names[k] = s); }
    }
    // True once a round of them is over
    private static bool Round(float now)
    {
        _asks.Tick(now, Idle.ForPage(), Beat.Count, "", true);
        if (_asks.Rounds == _rounds) return false;
        _rounds = _asks.Rounds; return true;
    }

    // From FM opening a panel (Fade): its window of saved tactics. Other pages open it too: whether this was ours is seen from FM's first answers
    internal static void Opened(VisualElement window)
    {
        if (_tactics == null || _failed) return;
        Let(); _window = window; _presses = 0; _pressedAt = -1f; _rule.Opened(); Asks();
        if (_heard == null) { _press = Heard; _heard = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(_press); }
        window.RegisterCallback(_heard, TrickleDown.TrickleDown);
    }

    private static void Heard(PointerDownEvent e)
    {
        try
        {
            if (_window == null) return;
            float now = Time.realtimeSinceStartup; Vector2 at = e.position;
            if (_button?.panel == null) _button = _window.Q(Button, (string)null);
            bool able = _button?.enabledInHierarchy == true, under = _button?.worldBound.Contains(at) == true;
            if (e.button == 0) { _pressedAt = now; _rule.Pressed(able && under, now); }
            if (_presses++ >= 12) return;
            string on = ""; int n = 0;
            for (var v = e.target?.TryCast<VisualElement>(); v != null && n < 4; v = v.hierarchy.parent, n++) on += $"{(n == 0 ? "" : " < ")}#{v.name} {v.GetIl2CppType().Name}";
            var r = _button?.worldBound ?? default;
            Say($"a press in FM's window of saved tactics at {at.x:0},{at.y:0}, button {e.button}, on {on}; Load Tactic {(_button == null ? "not found" : $"at {r.x:0},{r.y:0} {r.width:0}x{r.height:0}, {(able ? "" : "not ")}able to be pressed, {(under ? "" : "not ")}under it")}");
        }
        catch (Exception x) { Say("a press in FM's window of saved tactics could not be read: " + Hover.FirstLine(x.Message)); }
    }

    // True while there is something to do in every frame
    internal static bool Look(float now)
    {
        if (_tactics == null) return false;
        if (_sentAt >= 0f && now - _sentAt > 1f) { Say(TacticSetup.FirstStep ? "FM stayed on the set-up page; its Cancel leads to the tactic" : "FM left the set-up page"); _sentAt = -1f; }
        if (!_rule.Waits) return false;
        if (_window != null && TacticSetup.Shown(_window))
        {
            if (_rule.Known) return false;
            if (!Round(now)) return true;
            _rule.Before(_facts); Say($"FM's window of saved tactics is open; FM says: {_facts.Said()}");
            if (!TacticSetup.FirstStep && !_facts.FirstStep) { Say("it was not opened from the set-up"); Stop(); }
            return false;
        }
        if (!_rule.Gone)
        {
            _rule.Closed(now); Let();
            Say($"FM's window of saved tactics was closed, {(_pressedAt < 0f ? "no press heard in it" : $"{now - _pressedAt:0.00} s after the last press in it, {(_rule.ByLoad ? "on Load Tactic" : "not on Load Tactic")}")}{(_rule.Known ? "" : "; FM had not said yet how things stood")}");
            Asks(); return true;
        }
        bool round = Round(now); var facts = _rounds > 0 ? _facts : null;
        if (round && _facts.Said() is var said && said != _said) { _said = said; Say($"asked anew {_rule.Since(now):0.00} s after it closed, FM says: {said}{(_rule.New(_facts) is { Count: > 0 } o ? "; new: " + string.Join(", ", o) : "; nothing new")}"); }
        bool go = _rule.Loaded(facts, TacticSetup.FirstStep || _facts.FirstStep, now);
        if (!go) { if (_rule.Waits) return _rounds == 0; Say($"no tactic was loaded, as far as FM says; asked {_rounds} times"); Stop(); return false; }
        bool told = _rule.New(_facts).Count > 0; Stop();
        try
        {
            var to = _tactics.Get()?.TryCast<TacticReference>(); var game = GameSubsystems.Get<GameInteropSubsystem>();
            if (to == null || game == null) { Say($"a tactic was loaded, but {(to == null ? "there is nothing to tell FM about" : "FM doesn't listen")}"); return false; }
            Say($"a tactic was loaded ({(told ? "FM's answers" : "the press")} tell): on to it"); _sentAt = now;
            game.SendEvent(LeaveNew, to, null);
        }
        catch (Exception e) { _failed = true; _tactics = null; Out.Line("tacticsetup: can't go on to the loaded tactic: " + Hover.FirstLine(e.Message)); }
        return false;
    }
    private static void Stop() { Let(); Quiet(); _rule = new(); }
}
