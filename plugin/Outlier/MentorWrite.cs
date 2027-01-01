using System;
using System.Collections.Generic;
using System.Linq;
using FM.GamePlugin;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using UnityEngine;

namespace Outlier;

// Training > Mentoring: what was pressed is passed on to FM as its own editor does it (SetMentoringGroupContent): the group is opened for a change, given its players, and its name last,
// which keeps it. A new one is asked for first and known by a number that wasn't there before. The page shows what is wanted at once; then the groups are read anew, and only what FM says
// counts: where it hasn't done it the page goes back to what is, says so, and after two such in a row the next press opens FM's own page. What is pressed meanwhile waits its turn. Never
// during a match.
internal static class MentorWrite
{
    private const uint Edit = 0x70767076, Players = 0x40, Name = 0x4A, Make = 0x3F, Gone = 0x3E;

    private static List<MentorSet> _wants, _target; private static readonly Queue<MentorRule.Step> Steps = new(); private static readonly Queue<(uint What, Func<TypedValue> To, Func<TypedValue> With, string Says)> Line = new();
    private static readonly Stack<List<MentorSet>> Undone = new(); private static readonly Dictionary<string, string> Is = new(); private static readonly Dictionary<string, TypedValue> Made = new();
    private static MentorRule.Step _makes; private static HashSet<string> _had; private static ClubAsk _looks; private static float _next, _askAt, _until, _sentAt = -1f; private static int _tries, _no, _notes, _gen;
    internal static int Failed; internal static int Undos => Undone.Count; internal static bool Busy => _wants != null; internal static bool CanSet => Failed < 2;
    private static void Note(string s) { if (_notes++ < 60) Out.Line("mentoring: " + s); }

    internal static void NewSave() { Stop(); Undone.Clear(); Is.Clear(); Made.Clear(); Failed = 0; _anew.Clear(); _before = null; }
    internal static void DayWent() { Undone.Clear(); }
    private static void Stop() { _gen++; _wants = _target = null; Steps.Clear(); Line.Clear(); _makes = null; _looks?.End(); _looks = null; _sentAt = -1f; }

    internal static string NewId() => "new:" + ++_no;
    private static List<MentorSet> Known(List<MentorSet> all) { var o = all.Select(g => g.Copy()).ToList(); foreach (var g in o) if (Is.TryGetValue(g.Id, out string id)) g.Id = id; return o; }

    // What the page shows now: FM's groups, or what was pressed and FM is being told
    internal static List<MentorSet> Now(TrainFacts f) => Known(MentorRule.Of(f));
    internal static void Want(List<MentorSet> wants, bool back = false)
    {
        var f = TrainingRead.F; if (MatchMode.Live || !f.GroupsIn) return; var was = Now(f); wants = Known(wants); if (MentorRule.Same(was, wants)) return;
        if (!Busy) { _depth = Undone.Count; _back = back ? wants : null; } if (!back) Undone.Push(was); _wants = wants; f.Groups = MentorRule.As(wants, f); TrainingRead.Mentored();
    }
    private static int _depth; private static List<MentorSet> _back;      // where FM doesn't do it: how much there was to take back before, and what was being taken back
    internal static void Undo() { if (Undone.Count > 0) Want(Undone.Pop(), true); }

    // FM has said anew what groups there are: what is wanted stands over it while FM is being told
    internal static void Read(TrainFacts f) { if (_wants != null) { Real = f.Groups; f.Groups = MentorRule.As(Known(_wants), f); } else Real = f.Groups; }
    private static List<TrainGroup> Real = new();
    private static List<MentorSet> Has() => MentorRule.Of(new TrainFacts { Groups = Real });

    // The assistant's own choice, by FM's button: heard, looked at a few times (FM may ask first), and can be taken back as a whole
    private static readonly List<float> _anew = new(); private static List<MentorSet> _before;
    internal static void Assistant(float now) { Note("FM's assistant is asked to assign the groups"); _before = Now(TrainingRead.F); _anew.Clear(); _anew.AddRange(new[] { now + 0.8f, now + 2f, now + 5f, now + 10f }); }

    internal static void Step(float now)
    {
        if (_anew.Count > 0 && now >= _anew[0]) { _anew.RemoveAt(0); if (!Busy) TrainingRead.Again("groups"); }
        if (_before != null && !Busy && !TrainingRead.Reading("groups") && !TrainingRead.IsOld("groups") && !MentorRule.Same(_before, Now(TrainingRead.F))) { Undone.Push(_before); _before = null; TrainingRead.Version++; }
        if (_wants == null || MatchMode.Live) return;
        try
        {
            if (Line.Count > 0) { if (now < _next) return; _next = now + 0.02f; Send(Line.Dequeue()); if (Line.Count == 0 && _makes != null) { _askAt = now + 0.05f; _until = now + 3f; } return; }
            if (_makes != null) { Found(now); return; }
            if (Steps.Count > 0) { Take(Steps.Dequeue()); return; }
            if (_sentAt < 0)
            {
                // the next one starts from what FM really has
                if (TrainingRead.Reading("groups")) return; _target = Known(_wants); foreach (var s in MentorRule.Steps(Has(), _target)) Steps.Enqueue(s); if (Steps.Count == 0) { Over(true); return; }
                Note($"to do: {string.Join(", ", Steps.Select(s => $"{s.What} {s.To.Who.Count}"))}"); _tries = 0; _sentAt = 0f; return;
            }
            if (_sentAt == 0f) { _sentAt = now; _askAt = now + 0.15f; return; }
            if (_askAt > 0) { if (now < _askAt) return; _askAt = -1f; _readAt = now; TrainingRead.Again("groups"); TrainingRead.Want("groups", now); return; }
            if (TrainingRead.When("groups") < _readAt) { if (now - _readAt > 9f) Fail("no answer"); return; }
            if (MentorRule.Same(Has(), _target)) { Note($"FM has it, {(now - _sentAt) * 1000:0} ms after it was told"); Failed = 0; Over(MentorRule.Same(_target, Known(_wants))); return; }
            if (++_tries < 4) { _askAt = now + 0.35f * _tries; return; } Fail("it says otherwise");
        }
        catch (Exception e) { Fail(Hover.FirstLine(e.Message)); }
    }
    private static float _readAt;

    // all: nothing else was pressed meanwhile. Else what is wanted now is next
    private static void Over(bool all) { _sentAt = -1f; if (!all) return; _wants = _target = null; TrainingRead.F.Groups = Real; TrainingRead.Mentored(); }
    private static void Fail(string why)
    {
        Failed++; Note($"FM did not do it ({why}), failure {Failed} in a row"); Stop(); while (Undone.Count > _depth) Undone.Pop(); if (_back != null) Undone.Push(_back); _back = null; TrainingRead.F.Groups = Real; TrainingRead.Mentored(); TrainingRead.Again("groups");
        TrainingWrite.Tell(Failed < 2 ? "FM did not take the change" : "FM did not take the change. The next press opens FM's own page.");
    }

    private static void Take(MentorRule.Step s)
    {
        string id = s.To.Id; if (s.What == MentorRule.Do.Make) { _had = Real.Select(g => g.Id).Concat(Is.Values).ToHashSet(); _makes = s; Line.Enqueue((Make, Training, () => null, "a new group")); return; }
        if (s.What == MentorRule.Do.Drop) { var no = Real.Find(g => g.Id == id)?.IdValue as TypedValue; Line.Enqueue((Gone, Training, () => no ?? throw new InvalidOperationException("the group has no number"), "a group is deleted")); return; }
        Fill(s, (Real.Find(g => g.Id == id)?.Src as TypedValue) ?? (Made.TryGetValue(id, out var m) ? m : null));
    }
    private static void Fill(MentorRule.Step s, TypedValue group)
    {
        var kin = TrainingRead.F.Kin; Line.Enqueue((Edit, () => group, () => null, "a group is opened"));
        Line.Enqueue((Players, () => group, () => List(s.To.Who.Select(w => kin.TryGetValue(w, out var m) ? m.Src as TypedValue : null).ToList()), $"its {s.To.Who.Count} players")); Line.Enqueue((Name, () => group, () => TypedValue.Create(s.To.Name), "its name"));
    }
    // FM's own form for several at once (NxgnPage.ListOf)
    private static TypedValue List(List<TypedValue> men)
    {
        if (men.Contains(null)) throw new InvalidOperationException("a player FM gave nothing for"); var l = new Il2CppSystem.Collections.Generic.List<TypedValue>(); foreach (var m in men) l.Add(m); return Fm.AsTyped(l);
    }
    private static TypedValue Training() => TrainingWrite.Team_;
    private static void Send((uint What, Func<TypedValue> To, Func<TypedValue> With, string Says) s)
    {
        var game = GameSubsystems.Get<GameInteropSubsystem>(); var on = s.To()?.Get()?.TryCast<InteropReference>(); if (game == null || on == null) throw new InvalidOperationException(game == null ? "FM doesn't listen" : $"nothing to send it to: {s.Says}");
        game.SendEvent(s.What, on, s.With()); Note("sent: " + s.Says);
    }

    // The group FM has made: one with a number that wasn't there, in its list or as the one that is chosen
    private static void Found(float now)
    {
        if (now > _until) { Fail("no new group came"); return; } if (now < _askAt) { _looks?.Pump(long.MaxValue); return; } _askAt = now + 0.25f; _looks?.End(); int gen = _gen; var makes = _makes; var a = _looks = new ClubAsk("mentoring") { Stays = true, At = TrainingRead.Place() };
        void Look(TypedValue g, string how) => a.Ask(g, "UniqueId", v =>
        {
            string id = TrainingRead.Number(v); if (gen != _gen || _makes != makes || makes == null || id is "" or "0" or "-1" || _had.Contains(id)) return; var own = Fm.Rewrap(g); if (own?.Get() == null) return;
            Note($"the new group is {how}"); Is[makes.To.Id] = id; Made[id] = own; _makes = null; Fill(makes, own);
        });
        a.List(ClubOurs.Team, "MentoringGroups", rows => { foreach (var r in rows) Look(r, "in the list"); }, most: 20); a.Ask(ClubOurs.Team, "TeamTraining.SelectedMentoringGroup", v => { if (v.Get() != null) Look(Fm.Rewrap(v), "the chosen one"); }); a.Pump(long.MaxValue);
    }
}
