using System;
using FM.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.18 (owner 23 Dec 19:49: "The initial progression into continuing still stutters. It needs to handle the transition between FM and
// outlier screens seamlessly.", "I want to return to the home page after returning from each continue."): one Continue from the press to the
// page after it. On 0.18 (seven of his Continues, FM's click trail beside probe.log) FM stood still for 0.7 to 0.9 s from the press on with
// the old page frozen, then showed that page for another quarter of a second, and only then its card, which Outlier's panel waited for.
//
//  * Press: FM's own answer to it is held back for some frames. The panel, made before, comes up over everything in a tenth of a second,
//    Outlier's answered asks are let go (Fm.LetAnswered), and FM gets the press. What FM needs to work passes under a panel that is whole.
//  * FM's card then shows out of sight below. The panel stays the same one.
//  * FM hides its card: the panel stays while Home comes up under it, and fades out once that stands. If FM asks for something, or has
//    opened a screen not known as mere reading (ContinueRule), it is left where it is and the panel goes at once.
//  * A press that opens something else (messages, a match, team selection) is not touched. A dialog of FM's is never covered.
// A held press is always handed on: after HoldMost at the latest, and on any fault. [Views] ContinueStart, ContinueHome.
internal static partial class ContinueCard
{
    private enum At { Off, Coming, Called, Card, After, Going }
    private const float InDur = 0.1f, OutDur = 0.18f, HoldMost = 0.5f, NoCard = 0.5f, NoCardMost = 2.5f, WorkMost = 0.6f, HomeLeast = 0.12f, HomeMost = 0.9f, Dim = 0.80f, DimLow = 0.34f;

    private static At _at;
    private static float _alpha, _spent, _holdFrom;                 // _spent: seconds in this step, a stalled frame counted as a short one
    private static ContinueManagerModule _held, _module; private static ContinueGameEvent _press;
    private static bool _pass, _byHand, _home;
    private static int _state = -1, _bound = -1, _whole, _callFrame, _runs, _let;
    private static bool _hooked;
    private static string _opened = "";
    private static float _calledAt, _longest, _pressAt; private static double _inCall, _letMs;
    private static VisualElement _layer;                            // FM's card, out of sight

    private static int State => _hooked ? _state : _bound;
    private static bool Early => Settings.On("ContinueStart");
    // The panel stands over the page while Home is read below it
    internal static bool Homing => _at is At.After or At.Going;

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(ContinueManagerModule), nameof(ContinueManagerModule.ProcessCurrentContinueFlowState), new[] { typeof(ContinueGameEvent) }), prefix: new HarmonyMethod(typeof(ContinueCard), nameof(PressPrefix)));
        }
        catch (Exception e) { Note("the press is not seen, the panel comes with FM's card: " + Settings.FirstLine(e.Message)); }
        try
        {
            h.Patch(AccessTools.Method(typeof(ContinueManagerModule), nameof(ContinueManagerModule.SetContinueState)), postfix: new HarmonyMethod(typeof(ContinueCard), nameof(StatePostfix)));
        }
        catch (Exception e) { Note("FM's own state of the button is not seen: " + Settings.FirstLine(e.Message)); }
    }

    private static void StatePostfix(ContinueManagerModule.ContinueFlowState newState) { _state = (int)newState; _hooked = true; }

    // False: FM gets the press later
    private static bool PressPrefix(ContinueManagerModule __instance, ContinueGameEvent __0)
    {
        if (_pass) return true;
        try
        {
            if (_held != null) return false;                        // pressed twice
            return !Catch(__instance, __0);
        }
        catch (Exception e)
        {
            _held = null; _press = null;
            Note("press: " + Hover.FirstLine(e.Message));
            try { Cut("a fault at the press"); } catch { }
            return true;
        }
    }

    private static bool Catch(ContinueManagerModule module, ContinueGameEvent press)
    {
        long flags = (long)module.m_gameStateFlags;
        bool on = ContinueRule.GoesOn(State, flags);
        if (_runs < 12) Note($"Continue pressed: state {_state} (the button says {_bound}), flags {flags}{(on ? "" : ": it opens a screen, left to FM")}");
        if (!on || !Early || !Wanted || _own == null || MatchMode.Live || _at is not (At.Off or At.Going)) return false;
        if (!PutUp(0f)) return false;
        Calm.Screen("Continue pressed");
        _held = module; _module = module; _press = press;
        _holdFrom = _pressAt = Time.realtimeSinceStartup; _whole = 0; _let = 0; _letMs = 0;
        Go(At.Coming);
        return true;
    }

    private static void Go(At at) { _at = at; _spent = 0; }

    // The panel, whole, over everything FM has on screen. from: how much of it is seen at first
    private static bool PutUp(float from)
    {
        if (!Mounted() && !Mount()) return false;
        bool there = _at == At.Going;                               // still going from the last one: on from where it is
        // what came with the last Continue is not new any more
        _own.F.Notes.Clear(); _own.F.NotesN = 0; _own.F.Scores.Clear();
        _opened = ""; _byHand = false; _home = false; _runs++; _longest = 0; _inCall = 0; _calledAt = 0;
        long at = System.Diagnostics.Stopwatch.GetTimestamp(); int was = _view.Made;
        _up = true; _closeAt = 0; _upAt = Time.realtimeSinceStartup; _own.F.Unread = Menus.Ours?.Unread ?? -1;
        Paint();
        _view.Pump(60);                                             // whole from the first frame
        _host.style.display = DisplayStyle.Flex; _host.pickingMode = PickingMode.Position; _host.BringToFront();
        Alpha(there ? Math.Max(_alpha, from) : from);
        if (_said++ < 12) Note($"{LayoutRule.Continue.Names[_look]} up: {_view.Made - was} elements made for it in {Ms(at):0.0} ms");
        return true;
    }
    private static double Ms(long from) => (System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    private static void Alpha(float a) { _alpha = a; _host.style.opacity = a; }

    // The press goes to FM, whatever has become of the panel
    private static void HandOn()
    {
        var m = _held; var e = _press;
        if (m == null && e == null) return;
        _held = null; _press = null;
        if (m == null) { Note("FM's Continue is gone since the press"); return; }       // (Unity's: the object was taken away)
        long at = System.Diagnostics.Stopwatch.GetTimestamp();
        _pass = true;
        try { m.ProcessCurrentContinueFlowState(e); }
        catch (Exception x) { Note("FM on the press: " + Hover.FirstLine(x.Message)); }
        finally { _pass = false; }
        _inCall = Ms(at); _calledAt = Time.realtimeSinceStartup; _callFrame = Beat.Count;
    }

    // ---- each frame ------------------------------------------------------------------------------------------------------------------------

    private static void Run(float now)
    {
        float dt = Math.Min(Time.unscaledDeltaTime, 0.034f);      // the panel's fade goes on in the frames between two beats too (Between)
        _spent += Math.Min(Beat.Delta, 0.034f);
        if (_host?.panel == null && _at != At.Off) { HandOn(); Off(); return; }
        switch (_at)
        {
            case At.Coming:
                CrewPages.DayGoes(); SeasonKeep.DayGoes();
                if (_alpha < 1) Alpha(Math.Min(1f, _alpha + dt / InDur)); else _whole++;
                long at = System.Diagnostics.Stopwatch.GetTimestamp();
                bool all; _let += Fm.LetAnswered(3, out all);
                if (_whole >= 2 && !all) _let += Fm.LetAnswered(30, out all);
                _letMs += Ms(at);
                // two frames whole, so the last of them is on the screen while FM works
                if (_whole < 2 && now - _holdFrom < HoldMost) return;
                Alpha(1);
                HubKeep.DayGoes(); PageKeep.DayGoes(); ReadsGo();
                Go(At.Called);
                _still = Fm.Open;
                HandOn();
                return;
            case At.Called:
                if (Beat.Count - _callFrame is > 0 and < 30 && Time.unscaledDeltaTime > _longest) _longest = Time.unscaledDeltaTime;
                if (_live == null && Beat.Count - _callFrame > 1) Listen();
                Live(now);
                // FM opened no card: it is at work without one, or there was nothing to do
                if (_spent > NoCard && !Works() || _spent > NoCardMost) { Told("no card of FM's"); ProcTime.DayWent(); Ended(); }
                return;
            case At.Card:
                if (_alpha < 1) Alpha(Math.Min(1f, _alpha + dt / InDur));
                Live(now);
                if (ProcTime.Up) _spent = 0; else if (_spent > 1f) Ended();
                return;
            case At.After:
                Live(now);
                After();
                return;
            case At.Going:
                Alpha(Math.Max(0f, _alpha - dt / OutDur));
                if (_alpha <= 0) Off();
                return;
        }
    }

    // What is being read in the background is given back too, answered or not: each reading begins again once the day is over (0.57.0: a
    // league of Find Players was under way at two presses, 9,301 and 7,030 asks open, and FM took about 150 ms longer than with 1,600)
    private static void ReadsGo()
    {
        long at = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var (who, go) in new (string, Action)[] { ("the leagues", OtherLeagues.DayGoes), ("the leagues' players", RecruitStore.DayGoes), ("Find Players", RecruitPages.DayGoes) })
            try { go(); } catch (Exception e) { Note($"{who}: {Hover.FirstLine(e.Message)}"); }
        try { _back = Fm.LetReleased(); } catch (Exception e) { Note($"asks given back: {Hover.FirstLine(e.Message)}"); }
        _backMs = Ms(at);
    }
    private static int _back, _still; private static double _backMs;

    internal static bool Comes => _at == At.Coming;              // pressed, and FM doesn't have it yet
    internal static bool Pressed => _at is At.Coming or At.Called;      // Continue is pressed, and FM has no card up for it yet
    internal static bool Moving => _at is At.Coming or At.Card && _alpha < 1 || _at == At.Going;
    // The panel coming and going, in a frame between two beats. What follows on it is for the next beat
    internal static void Between()
    {
        if (_host?.panel == null) return;
        float dt = Math.Min(Time.unscaledDeltaTime, 0.034f);
        Alpha(_at == At.Going ? Math.Max(0f, _alpha - dt / OutDur) : Math.Min(1f, _alpha + dt / InDur));
    }

    private static bool Works()
    {
        try { return _module != null && _module.IsProcessing || ContinueRule.AtWork(State); } catch { return false; }
    }

    private static void Told(string how)
    {
        if (_calledAt <= 0 || _runs > 12) return;
        Note($"FM had the press {(_calledAt - _inCall / 1000 - _pressAt) * 1000:0} ms after it came, with the panel up; {_let} answered asks let go in {_letMs:0.0} ms, {_back} of readings under way in {_backMs:0.0} ms, {_still} still open; FM worked {_inCall:0} ms on it, its longest frame after that {_longest * 1000:0} ms; {how} {(Time.realtimeSinceStartup - _calledAt) * 1000:0} ms later");
        _calledAt = 0;
    }

    // ProcTime: FM shows its card
    internal static void Shown(VisualElement card, float now)
    {
        if (_broken) return;
        try
        {
            Tiles(card);
            if (!Wanted || _own == null) { Leave(); if (Wanted && _said++ < 6) Note("nothing read yet: FM's tiles shown"); return; }
            Told("FM's card came");
            _home = false;
            if (_at is At.Off or At.Going) { if (!PutUp(0f)) { Leave(); return; } Listen(); }
            else if (_live == null) Listen();
            _tiles.style.display = DisplayStyle.None;
            _layer = card.hierarchy.parent is { name: "ProcessingCard" } p ? p : card;
            _layer.style.opacity = 0f;                              // its ground would lie on the panel's
            Go(At.Card);
        }
        catch (Exception e) { Fault(e); }
    }

    // ProcTime: FM begins to hide its card
    internal static void Ends() { try { if (_at == At.Card) Ended(); } catch (Exception e) { Fault(e); } }
    // ProcTime: the card is gone
    internal static void Hidden() { try { if (_at == At.Card) Ended(); Bare(); } catch (Exception e) { Fault(e); } }

    private static void Ended() { if (_byHand) Go(At.Going); else Go(At.After); }

    // Fade's hook for every screen FM opens
    internal static void Opened(VisualElement panel)
    {
        if (_at == At.Off || panel == null) return;
        string name = panel.name ?? "";
        if (ContinueRule.Over(name)) { Cut("FM opened " + name); return; }
        if (_home && name != "PortalScreen" && _runs <= 12) Note($"FM opened {name} after Home");
        if (_home || _at is At.Coming or At.Going || ContinueRule.Passing(name)) return;
        _opened = name;
    }

    // The game has stopped: Home, or what FM asks for
    private static void After()
    {
        if (!_home)
        {
            if (Works() && _spent < WorkMost) return;
            if (!Settings.On("ContinueHome")) { Go(At.Going); return; }
            bool go = ContinueRule.Home(State, _opened, out string why);
            if (_runs <= 12) Note($"the game has stopped: state {State}, FM opened {(_opened == "" ? "nothing" : _opened)}: {(go ? "to Home" : "left there, " + why)}");
            if (!go || !(_opened == "" && HomeSite.InView) && !Rail.Press("PortalButton")) { if (go) Note("no Home in the page list"); Go(At.Going); return; }
            _home = true; _spent = 0;
            return;
        }
        if (_spent >= HomeLeast && HomeSite.Stands || _spent >= HomeMost) { if (_runs <= 12) Note($"Home {(HomeSite.Stands ? "stood" : "was still filling")} {_spent * 1000:0} ms later"); Go(At.Going); }
    }

    // ---- away with it ----------------------------------------------------------------------------------------------------------------------

    // At once, without a fade: a dialog, a match
    internal static void Cut(string why)
    {
        if (_at == At.Off) return;
        if (_runs <= 12) Note("the panel gives way: " + why);
        bool held = _held != null;
        Off();
        if (held) HandOn();
    }

    private static void Off()
    {
        Go(At.Off); _home = false;
        Down(); Bare();
        if (_host != null) { _host.style.display = DisplayStyle.None; _host.pickingMode = PickingMode.Ignore; _alpha = 0; }
        if (_look != Layouts.Continue || !Wanted) Leave();
    }

    // FM's card as FM has it
    private static void Bare()
    {
        if (_layer == null || _at == At.Card) return;
        try { _layer.style.opacity = StyleKeyword.Null; } catch { }
        _layer = null;
    }
}
