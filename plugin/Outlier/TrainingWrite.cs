using System;
using System.Collections.Generic;
using System.Linq;
using FM.GamePlugin;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using UnityEngine;

namespace Outlier;

// 0.49: what a press on the Training pages asks of FM. Everything goes the way FM's own pages send it: the same events, to the same things, with FM's own values in them. A session
// is set as FM's editor does it (TrainingScheduleEditor): the week is opened for a change, the slot chosen, the session confirmed for it, and the week kept; one event a frame, in that
// order. Then the calendar is read anew, and only what FM says there counts (TrainingRule.Done): where it hasn't done it the week is let go, the page says so, and after two such
// presses in a row the next one opens FM's own page. Never during a match.
internal static class TrainingWrite
{
    // FM's numbers of its events and of what goes with them
    private const uint Begin = 0x48E1D4D3, Select = 0x586E726A, Confirm = 0xE3F4EA7E, Commit = 0xF4DC5D1F, Cancel = 0xF4DC5D27, Schedule = 0x614F6E72, CopyWeek = 0x39626C4F, PasteWeek = 0x596E6120,
        AssignAll = 0x72616169, PlayerLevel = 0x67787731, RangeLevel = 0x64393268, CoachOn = 0x43775941, CoachOff = 0x6C556F79, CoachAll = 0x324D4C4B, GroupOff = 0x3E;
    private const uint Date = 1131498817, SlotNo = 1382758229, Type = 1330735726, Data = 1702257780, ByHuman = 1832409396, Whole = 1698255955;

    private static readonly Queue<(uint What, Func<InteropReference> To, Func<TypedValue> With, string Says)> Line = new();
    private static TypedValue _calendar, _training, _byHuman, _own; private static float _askedAt = -100f, _next;
    private static int _notes; private static void Note(string s) { if (_notes++ < 60) Out.Line("training: " + s); }

    // What is under way: the calendar's change, and when FM is asked whether it has done it
    private static List<TrainingRule.Change> _change; private static float _lookAt = -1, _since; private static int _looks; private static string _month = "", _week = ""; private static bool _plan, _back; private static Dictionary<string, (int, string)> _was;
    private static readonly Stack<(List<TrainingRule.Change> Change, string Week, Dictionary<string, (int, string)> Was)> Undone = new();
    internal static int Failed; internal static int Undos => Undone.Count; internal static bool Sending => Line.Count > 0 || _lookAt >= 0; internal static string Said = ""; private static float _saidAt;

    internal static void NewSave() { Line.Clear(); _calendar = _training = _byHuman = _own = null; _askedAt = -100f; _change = null; _lookAt = -1; Undone.Clear(); Failed = 0; Said = ""; _after.Clear(); }
    internal static void DayWent() { Undone.Clear(); _askedAt = -100f; }

    internal static void Ready(float now)
    {
        if (_calendar != null && _training != null || now - _askedAt < 3f || ClubOurs.Human == null) return; _askedAt = now;
        Fm.Once("game.GameCurrentManager.TrainingCalendar", v => { if (v?.Get() != null) _calendar = Fm.Rewrap(v); }); Fm.Once("game.GameCurrentManagerClubTeam.TeamTraining", v => { if (v?.Get() != null) _training = Fm.Rewrap(v); });
        Fm.Once("game.GameCurrentManager.TrainingCalendar.GeneralTrainingHumanControlled", v => { if (v?.Get() != null) _byHuman = Fm.Rewrap(v); }); Fm.Once("game.GameCurrentManager.CustomTrainingSchedule", v => { if (v?.Get() != null) _own = Fm.Rewrap(v); });
    }
    internal static bool CanSet => _calendar != null && Failed < 2;

    private static InteropReference As(object v) => (v as TypedValue)?.Get()?.TryCast<InteropReference>();
    private static TypedValue Of(params (uint Key, TypedValue Value)[] all) { var r = new DynamicReference(); foreach (var (k, v) in all) if (v != null) r.Add(k, v); return Fm.AsTyped(r); }
    private static void Send(uint what, Func<InteropReference> to, Func<TypedValue> with, string says) => Line.Enqueue((what, to, with, says));
    private static InteropReference Calendar() => As(_calendar);
    private static InteropReference Training() => As(_training);

    // ---- the calendar ----------------------------------------------------------------------------------------------------------------------------------------------------------

    private static TypedValue Session(int type)
    {
        foreach (var k in TrainingRead.F.Kinds) if (k.All.Find(s => s.Type == type) is { Value: TypedValue v }) return v;
        foreach (var w in TrainingRead.F.Weeks) foreach (var d in w.Days) foreach (var s in d.Slots) if (s.Type == type && s.Of is TypedValue v) return v;
        return null;
    }

    // back: it takes a change back, and isn't one to be taken back itself
    internal static bool Put(List<TrainingRule.Change> c, bool back = false)
    {
        if (c.Count == 0 || Sending || _calendar == null || MatchMode.Live) return false; var f = TrainingRead.F; if (TrainingRule.Slot(f.Weeks, $"{c[0].Day}:0", out _, out var week) == null) return false;
        var steps = new List<(TypedValue At, TypedValue To)>();
        foreach (var x in c)
        {
            var s = TrainingRule.Slot(f.Weeks, $"{x.Day}:{x.Slot}", out var d, out _); var to = Session(x.To);
            if (s?.No is not TypedValue no || d.When is not TypedValue date || to == null) { Tell($"FM gave no {(to == null ? "value for " + x.ToName : "place for that day")}"); Note($"not sent: {TrainingRule.Says(c)}"); return false; }
            steps.Add((Of((Date, date), (SlotNo, no), (Type, s.Of as TypedValue ?? Session(x.Was))), to));
        }
        var first = steps[0].At; Send(Begin, Calendar, () => first, "open the week");
        foreach (var (at, to) in steps) { Send(Select, Calendar, () => at, "choose the slot"); Send(Confirm, Calendar, () => Of((Type, to)), "confirm the session"); }
        Send(Commit, Calendar, () => null, "keep the week"); Note($"{(back ? "taking back" : "setting")} {TrainingRule.Says(c)}");
        _was = null; Wait(c, week.Key, false, back); TrainingRule.Guess(f.Weeks, c); TrainingRead.Version++; Said = ""; return true;
    }
    private static void Wait(List<TrainingRule.Change> c, string week, bool plan, bool back) { _change = c; _week = week; _plan = plan; _back = back; _month = "month:" + TrainingRead.ShownMonth; _lookAt = float.MaxValue; _looks = 0; _since = Time.realtimeSinceStartup; }

    // A schedule for a whole week: FM does it at the press
    internal static bool Use(string week, int k)
    {
        var f = TrainingRead.F; var w = f.Weeks.Find(x => x.Key == week); var plan = TrainingRead.PlansOf == week ? f.Plans.SelectMany(g => g.All).ElementAtOrDefault(k) : null;
        if (w == null || plan?.Data is not TypedValue data || w.When is not TypedValue date || Sending || _calendar == null || MatchMode.Live) return false; _was = TrainingRule.Shot(w);
        Send(Schedule, Calendar, () => Of((Data, data), (Date, date), (ByHuman, _byHuman ?? TypedValue.Create(true)), (Whole, TypedValue.Create(false))), $"the schedule {plan.Name} for the week of {week}"); Note($"schedule {plan.Name} for {week}");
        Wait(new(), week, true, false); w.Name = plan.Name; TrainingRead.Version++; Said = ""; return true;
    }
    internal static bool Paste(string from, string to)
    {
        var f = TrainingRead.F; var a = f.Weeks.Find(x => x.Key == from); var b = f.Weeks.Find(x => x.Key == to); if (b?.When is not TypedValue date || Sending || _calendar == null || MatchMode.Live) return false; _was = TrainingRule.Shot(b);
        Send(PasteWeek, Calendar, () => date, $"paste the week of {from} on {to}"); Note($"pasting {from} on {to}"); Wait(new(), to, true, false); if (a != null) b.Name = a.Name; TrainingRead.Version++; Said = ""; return true;
    }
    // (FM allows Paste only once a week is copied: the calendar's word on it is read anew)
    internal static void Copy(string week) { if (TrainingRead.F.Weeks.Find(x => x.Key == week)?.When is not TypedValue date || MatchMode.Live) return; Send(CopyWeek, Calendar, () => date, $"copy the week of {week}"); foreach (var w in TrainingRead.F.Weeks) if (w.Edit) w.Paste = true; TrainingRead.Version++; }
    internal static bool Undo()
    {
        if (Undone.Count == 0 || Sending) return false; var (c, week, was) = Undone.Pop(); var w = TrainingRead.F.Weeks.Find(x => x.Key == week); if (w == null) return false;
        return Put(TrainingRule.Back(was == null ? c : TrainingRule.Since(was, w)), true);
    }

    private static void Tell(string s) { Said = s; _saidAt = Time.realtimeSinceStartup; TrainingRead.Version++; }

    // ---- the players, the coaches ------------------------------------------------------------------------------------------------------------------------------------------------

    private static readonly List<(float At, string Part)> _after = new();
    private static void After(string part, float wait = 0.5f) { _after.RemoveAll(x => x.Part == part); _after.Add((Time.realtimeSinceStartup + wait, part)); }
    internal static void Reread(string part, float wait = 0.6f) => After(part, wait);

    internal static void Everyone() { if (MatchMode.Live) return; Send(AssignAll, Training, () => null, "the assistant sets everyone's individual training"); After("men", 1f); }
    internal static void Level(TrainMan m, int i)
    {
        if (MatchMode.Live || i < 0 || i >= m.Choices.Count || m.Choices[i].Value is not TypedValue row || m.Training is not TypedValue t) return;
        Send(PlayerLevel, () => As(t), () => row, $"intensity {m.Choices[i].Name}"); m.Intensity = m.Choices[i].Name; TrainingRead.Version++; After("men", 0.8f);
    }
    internal static void Level(TrainCondition c, int i, List<TrainLevel> all)
    {
        if (MatchMode.Live || i < 0 || i >= all.Count) return; var x = c.Choices.Find(q => q.No == all[i].No); if (x?.Value is not TypedValue row) { Note($"no value for intensity {all[i].Name} at condition {c.No}"); return; }
        Send(RangeLevel, Training, () => row, $"condition {c.No}: {x.Name}"); c.Level = x.No; TrainingRead.Version++; After("levels", 0.8f);
    }
    internal static void Coach(TrainCell c) { if (MatchMode.Live || !c.Edit || c.Data is not TypedValue data) return; Send(c.On ? CoachOff : CoachOn, Training, () => data, c.On ? "a coach is taken off" : "a coach is put on"); c.On = !c.On; TrainingRead.Version++; After("coaches"); }
    internal static void Coaches() { if (MatchMode.Live) return; Send(CoachAll, Training, () => null, "the assistant assigns the coaches"); After("coaches", 1f); }
    internal static void Drop(TrainGroup g) { if (MatchMode.Live || g.IdValue is not TypedValue id) return; Send(GroupOff, Training, () => id, "a mentoring group is deleted"); After("groups", 0.8f); }
    internal static bool Own() { if (MatchMode.Live || _own == null) return false; Send(0x43796537, () => As(_own), () => null, "a schedule of one's own"); return true; }

    // ---- each frame --------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static void Step(float now)
    {
        if (Said != "" && now - _saidAt > 9f) { Said = ""; TrainingRead.Version++; }
        for (int i = _after.Count - 1; i >= 0; i--) if (now >= _after[i].At && Line.Count == 0) { TrainingRead.Again(_after[i].Part); _after.RemoveAt(i); }
        if (Line.Count > 0)
        {
            if (now < _next) return; _next = now + 0.02f; var (what, to, with, says) = Line.Dequeue();
            try
            {
                var game = GameSubsystems.Get<GameInteropSubsystem>(); var on = to(); if (game == null || on == null) throw new InvalidOperationException(game == null ? "FM doesn't listen" : "nothing to send it to");
                game.SendEvent(what, on, with()); if (_told++ < 24) Note($"sent: {says}");
            }
            catch (Exception e) { Line.Clear(); Note($"{says}: {Hover.FirstLine(e.Message)}"); if (_lookAt >= 0) Fail(true); }
            if (Line.Count == 0 && _lookAt == float.MaxValue) _lookAt = now + 0.25f;
            return;
        }
        if (_lookAt < 0 || now < _lookAt || _lookAt == float.MaxValue) return;
        if (!_reading) { _reading = true; TrainingRead.Again(_month); _lookAt = now + 0.05f; _readAt = now; TrainingRead.Want(_month, now); return; }
        if (TrainingRead.When(_month) < _readAt) { _lookAt = now + 0.05f; if (now - _readAt > 9f) Fail(false); return; }
        _reading = false; _looks++; var week = TrainingRead.F.Weeks.Find(w => w.Key == _week); bool done = _plan ? week != null && _was != null && TrainingRule.Since(_was, week).Count > 0 : TrainingRule.Done(TrainingRead.F.Weeks, _change);
        if (!done && _looks < 4) { _lookAt = now + 0.4f * _looks; if (!_plan) TrainingRule.Guess(TrainingRead.F.Weeks, _change); return; }
        if (!done && !_plan) { Fail(false); return; }
        // (a week that already was as the schedule has it is no failure, and there is nothing to take back)
        Note($"FM has it, {(now - _since) * 1000:0} ms after the press{(done ? "" : ": nothing in the week is different")}"); if (done && !_back) Undone.Push((_change, _week, _plan ? _was : null)); Failed = 0; Over();
    }
    private static bool _reading; private static float _readAt; private static int _told;
    private static void Over() { _lookAt = -1; _change = null; _reading = false; TrainingRead.Again("tactic"); foreach (string k in new[] { "advice:" + _week }) TrainingRead.Again(k); TrainingRead.Version++; }
    private static void Fail(bool unsent)
    {
        Failed++; Note($"FM did not do it{(unsent ? " (not all of it was sent)" : "")}, failure {Failed} in a row"); Line.Clear();
        try { if (Calendar() is { } c && !_plan) GameSubsystems.Get<GameInteropSubsystem>()?.SendEvent(Cancel, c, null); } catch { }
        Tell(Failed < 2 ? "FM did not take the change" : "FM did not take the change. The next press opens FM's own page."); string month = _month; Over(); TrainingRead.Again(month);
    }
}
