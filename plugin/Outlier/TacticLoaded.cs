using System;
using FM.GamePlugin;
using FM.UI;
using SI.Core;

namespace Outlier;

// A tactic loaded from Create New Tactic is gone to (Nathan 27 Dec 2026, of 0.45.1, where FM stays on the set-up page until Cancel is pressed: "Have it go there automatically when
// loaded."). FM's Cancel is one event to the tactics, with nothing in it: it ends the making of a new one, and the page of the tactic in use comes back. The same event is sent here once
// the club has one tactic more while the first step is open (TacticLoadedRule), so not when a load failed, and not for Create Tactic. Nothing else is written to FM. Without the event
// the page stays, with FM's Cancel on it, as before. Part of [Views] TacticSetup. Log: "tacticsetup: a tactic was loaded".
internal static class TacticLoaded
{
    private const uint LeaveNew = unchecked((uint)InteropEventIDs.EventFmxTacticCreatorCancel);
    private static TacticLoadedRule _rule = new();
    private static TypedValue _tactics;
    private static int _count = -1, _step = -1; private static bool _making, _failed, _told;
    private static float _sentAt = -1f;

    // The page was opened: what FM says of the club's tactics, now and whenever it changes
    internal static void Watch(ClubAsk ask, TypedValue tactics)
    {
        Forget(); if (_failed) return; _tactics = tactics;
        ask.Ask(tactics, "TacticCount", v => _count = Whole(v), false);
        ask.Ask(tactics, "TacticCreatorCurrentStage", v => _step = Whole(v), false);
        ask.Ask(tactics, "IsCreatingTactic", v => _making = ClubAsk.Yes(v), false);
    }
    private static int Whole(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? -1 : (int)n; }

    internal static void Forget() { _rule = new(); _tactics = null; _count = _step = -1; _making = _told = false; _sentAt = -1f; }

    internal static void Look(float now)
    {
        if (_tactics == null) return;
        if (_sentAt >= 0f && now - _sentAt > 1f) { _sentAt = -1f; if (_making) Out.Line("tacticsetup: FM stayed on the set-up page; its Cancel leads to the tactic"); }
        if (!_told && _count >= 0 && _step >= 0) { _told = true; Out.Line($"tacticsetup: {_count} tactics, step {_step}{(_making ? "" : ", none being made")}"); }
        if (!_rule.Loaded(_count, _making, _step, now)) return;
        try
        {
            var to = _tactics.Get()?.TryCast<TacticReference>(); var game = GameSubsystems.Get<GameInteropSubsystem>();
            if (to == null || game == null) { Out.Line($"tacticsetup: a tactic was loaded, but {(to == null ? "there is nothing to tell FM about" : "FM doesn't listen")}"); return; }
            Out.Line($"tacticsetup: a tactic was loaded ({_count} now): on to it"); _sentAt = now;
            game.SendEvent(LeaveNew, to, null);
        }
        catch (Exception e) { _failed = true; _tactics = null; Out.Line("tacticsetup: can't go on to the loaded tactic: " + Hover.FirstLine(e.Message)); }
    }
}
