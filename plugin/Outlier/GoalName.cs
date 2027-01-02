using System;
using System.Linq;
using FM.Match;
using FM.UI;
using UnityEngine;

namespace Outlier;

// The player on FM's pop-up after a goal (GoalScoredPopup and its look in each competition). All of them show MatchLowerThirdPlayer1, with the assist in MatchLowerThirdPlayer2, which
// FMMatchUIComponent fills from a line of commentary. Where the figures have the goal with somebody else of that side, he is put there instead, so number, name and goals this season
// are his in every look of it. Own goals are left as FM has them. Log: "goalname:".
internal static class GoalName
{
    private const int Goal = 2;             // FMMatchUIComponent.LowerThirdEventTypes
    private static FMMatchUIComponent _fm; private static MatchNow.Match _m; private static GoalRule _rule = new(); private static readonly int[] Seen = { -1, -1 };
    private static bool _open; private static int _opens;      // whether FM has any pop-up in replays isn't known: none came in the run of 2 Jan 2027, where all goals were replays
    private static bool _failed, _on, _done, _home; private static float _from, _hurryAt, _findAt; private static int _notes, _named, _helped; private static ClubAsk _ask;

    private static void Note(string s) { if (_notes++ < 40) Out.Line("goalname: " + s); }

    // Every frame of a match
    internal static void Tick(MatchNow.Match m, float now)
    {
        if (_failed) return;
        try
        {
            if (_m != m) { _m = m; _rule = new(); Seen[0] = Seen[1] = -1; _on = false; _fm = null; _ask?.End(); _ask = null; }
            for (int i = 0; i < 2; i++)
            {
                if (m.S[i].Pitch is not { } p || p.Version == Seen[i]) continue;
                Seen[i] = p.Version; foreach (var q in p.Rows) _rule.See(i == 0, q.No, q.Goals, q.Assists, now);
            }
            if (_fm == null) { if (now < _findAt) return; _findAt = now + 1; _fm = UnityEngine.Object.FindFirstObjectByType<FMMatchUIComponent>(); if (_fm == null) return; }
            if (_fm.m_matchUIState is not { } s) return;
            if (s.m_lowerThirdVisible.m_value is var open && open != _open) { _open = open; if (open && _opens++ < 20) Out.Line($"goalname: FM's pop-up of kind {s.m_lowerThirdType.m_value}{(m.Replay ? ", in a replay" : "")}"); }
            bool on = s.m_lowerThirdVisible.m_value && s.m_lowerThirdType.m_value == Goal;
            if (on != _on) { _on = on; if (on) { _from = now; _hurryAt = 0; _done = false; _home = s.m_lowerThirdIsHomeTeam.m_value; Asked(m); } else { _ask?.End(); _ask = null; if (!_done) Note("gone before the figures said who scored"); _rule.Told(_home); } }
            if (!on || _done) return; _ask?.Pump(long.MaxValue);
            if (s.m_lowerThirdBoolean.m_value) { _done = true; Note("an own goal, left as FM has it"); return; }
            Look(m, s, now);
        }
        catch (Exception e) { _failed = true; Note("left alone: " + Hover.FirstLine(e.Message)); }
    }

    // Whom FM has put on it, by their shirt numbers
    private static void Asked(MatchNow.Match m)
    {
        _ask?.End(); _named = _helped = 0; var a = _ask = new ClubAsk("goalname") { Stays = true, At = m.At };
        a.Num(m.V, "MatchLowerThirdPlayer1.SquadNumber", n => { if (a == _ask) _named = (int)n; }); a.Num(m.V, "MatchLowerThirdPlayer2.SquadNumber", n => { if (a == _ask) _helped = (int)n; });
    }

    private static void Look(MatchNow.Match m, FMMatchUIComponent.MatchUIState s, float now)
    {
        var side = m.Of(_home); int named = _named, who = named > 0 ? _rule.Scorer(_home, named, now) : 0;
        // the figures come round every few seconds: asked for at once while it is open
        if (who == 0) { if (now >= _hurryAt) { _hurryAt = now + 0.5f; m.Step++; side.Pitch?.Hurry(); } return; }
        _done = true; string after = $"{(now - _from) * 1000:0} ms after it came";
        if (who == named) { Note($"number {named} is right, {after}"); return; }
        if (RefOf(side, who) is not { } right) { Note($"number {named} on it, the figures have number {who}, but FM's player isn't known"); return; }
        int helped = _helped, helper = _rule.Helper(_home, now);
        Put(s, right);
        // his assist: whoever has a new one. He himself never stands there as well
        if (helper > 0 && helper != helped && helper != who && RefOf(side, helper) is { } other) Put2(s, other); else if (helped == who) Put2(s, null);
        Note($"number {named} on it, number {who} scored: put right {after}; assist {helped} on it, {helper} by the figures");
    }

    // The value first, and only then the word to FM's page that it is another one: FM reads it again there
    private static void Put(FMMatchUIComponent.MatchUIState s, MatchPlayerReference to) { var v = s.m_lowerThirdPlayer1; v.m_value = to; Fm.SetValue(s, "m_lowerThirdPlayer1", v); v.Notify(); }
    private static void Put2(FMMatchUIComponent.MatchUIState s, MatchPlayerReference to) { var v = s.m_lowerThirdPlayer2; v.m_value = to; Fm.SetValue(s, "m_lowerThirdPlayer2", v); v.Notify(); }

    private static MatchPlayerReference Ref(object row) { try { return (row as SI.Core.TypedValue)?.Get()?.TryCast<MatchPlayerReference>(); } catch { return null; } }
    private static MatchPlayerReference RefOf(MatchNow.SideOf side, int no) => side.Squad?.Rows.Where(q => q.No == no).Select(q => Ref(q.Row)).FirstOrDefault(x => x != null);
}
