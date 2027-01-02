using System;
using System.Collections.Generic;
using System.Linq;
using FM.GamePlugin;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using UnityEngine;

namespace Outlier;

// Training > Mentoring: what was pressed is passed on to FM as its own editor does it (SetMentoringGroupContent): what was being chosen for the group is cleared, its players are ticked (they
// are written into the group's SelectedPlayers, as the editor's table does with its ticked rows), then FM is told to keep them, and its name last. FM takes no notice of players that come with
// that order itself: it keeps those that are ticked, and nobody ticked is nothing to do (0.56.0). The writing has to go to the value itself: 0.57.0 wrote with the key a Request gives back,
// which is the group's own, so the ticks never got to FM (Fm.Hold, Fm.Live). FM is told to keep them only when it has counted them all. A new group is asked for first and known by a number that
// wasn't there before. FM is only told of groups of three (MentorRule.ForFm); one that isn't full yet is kept here. The page shows what is wanted at once; then the groups are read anew, and only
// what FM says counts. Where it hasn't done it everything is put back as it was before the press, a group made for it deleted again, and the page says so, with FM's own editor a press away;
// after two such in a row the next press opens it. What is pressed meanwhile waits its turn. Never during a match.
internal static class MentorWrite
{
    // FM's numbers: ClearMentoringGroupCache, EditMentoringGroup, EditMentoringGroupName, AddMentoringGroup, DeleteMentoringGroup, RevertMentoringGroupChanges (its editor's Cancel)
    private const uint Clear = 0x70767076, Players = 0x40, Name = 0x4A, Make = 0x3F, Gone = 0x3E, Revert = 0x6E323861;

    private static List<MentorSet> _wants, _target, _start, _drafts = new(), _draftsWas = new(); private static List<string> _order;
    private static readonly Queue<MentorRule.Step> Steps = new(); private static readonly Queue<(uint What, Func<TypedValue> To, Func<TypedValue> With, string Says)> Line = new();
    private static readonly Stack<List<MentorSet>> Undone = new(); private static readonly Dictionary<string, string> Is = new(); private static readonly Dictionary<string, TypedValue> Made = new();
    private static MentorRule.Step _makes, _fills, _ticks; private static List<TypedValue> _men; private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> _table = new(); private static ClubAsk.Place _tableAt; private static bool _tableIn, _ticked; private static int _count = -1; private static TypedValue _group; private static HashSet<string> _had = new(); private static ClubAsk _looks; private static List<TypedValue> _offer;
    private static float _next, _askAt, _until, _sentAt = -1f, _readAt, _need = -1f; private static int _tries, _no, _notes, _gen, _rounds; private static bool _putsBack;
    internal static int Failed; internal static int Undos => Undone.Count; internal static bool Busy => _wants != null; internal static bool CanSet => Failed < 2;
    internal static bool Refused;      // FM didn't save what was pressed last: the page says so until something else is pressed, with the way to FM's own editor
    private static void Note(string s) { if (_notes++ < 90) Out.Line("mentoring: " + s); }

    internal static void NewSave() { Stop(); Undone.Clear(); _making = ""; Is.Clear(); Made.Clear(); Failed = 0; Refused = false; Said = ""; _anew.Clear(); _before = null; _drafts = new(); _draftsWas = new(); _order = null; Real = new(); }
    internal static void DayWent() { Undone.Clear(); }
    private static void Quiet() { _gen++; Steps.Clear(); Line.Clear(); _makes = _fills = _ticks = null; _group = null; _offer = null; _men = null; Let(); _looks?.End(); _looks = null; _sentAt = -1f; }
    private static void Stop() { Quiet(); _wants = _target = _start = null; _putsBack = false; _need = -1f; _rounds = 0; }

    internal static string NewId() => "new:" + ++_no;
    // FM's number of a group that had another, or none, when it was pressed
    internal static string Known(string id) { for (int i = 0; i < 50 && Is.TryGetValue(id, out string now) && now != id; i++) id = now; return id; }
    private static List<MentorSet> Known(List<MentorSet> all) { var o = all.Select(g => g.Copy()).ToList(); foreach (var g in o) g.Id = Known(g.Id); return o; }

    // What the page shows now: FM's groups with those that aren't full yet, or what was pressed and FM is being told
    internal static List<MentorSet> Now(TrainFacts f) => Known(MentorRule.Of(f));
    internal static void Want(List<MentorSet> wants, bool back = false)
    {
        var f = TrainingRead.F; if (MatchMode.Live || !f.GroupsIn || _putsBack) return; var was = Now(f); wants = Known(wants); if (MentorRule.Same(was, wants)) return;
        Refused = false; Said = ""; _before = null; _anew.Clear(); if (!Busy) { _depth = Undone.Count; _backTo = back ? wants : null; _start = Has(); _draftsWas = _drafts; } if (back) _making = ""; else { var (making, goes) = MentorRule.Making(was, wants, Known(_making)); if (!goes || Undone.Count == 0) Undone.Push(was); _making = making; } _order = wants.Select(g => g.Id).ToList();
        // nothing in it for FM yet: it is on the page, and that is all
        if (!Busy && MentorRule.Steps(Has(), MentorRule.ForFm(Has(), wants)).Count == 0) { _drafts = MentorRule.Drafts(Has(), wants); _start = null; Show(f); return; }
        _wants = wants; f.Groups = MentorRule.As(wants, f); TrainingRead.Mentored();
    }
    private static string _making = "";      // the group that is being made by hand: what is on top of Undone is from before its first player
    private static int _depth; private static List<MentorSet> _backTo;      // where FM doesn't do it: how much there was to take back before, and what was being taken back
    internal static void Undo() { if (Undone.Count > 0 && !_putsBack) Want(Undone.Pop(), true); }

    // FM has said anew what groups there are
    internal static void Read(TrainFacts f) { Real = f.Groups; foreach (var g in Real) Is.Remove(g.Id); f.Groups = MentorRule.As(Page(), f); }
    private static List<MentorSet> Page() => _putsBack ? MentorRule.With(Known(_wants), Known(_draftsWas), _order) : _wants != null ? Known(_wants) : Ours();
    private static void Show(TrainFacts f) { f.Groups = Real; f.Groups = MentorRule.As(Ours(), f); TrainingRead.Mentored(); }
    private static List<MentorSet> Ours() => MentorRule.With(Has(), Known(_drafts), _order?.Select(Known).ToList());
    private static List<TrainGroup> Real = new();
    private static List<MentorSet> Has() => MentorRule.Of(new TrainFacts { Groups = Real });
    // A reading that FM didn't answer in full: what was known of such a group stands
    internal static TrainGroup Was(string id) => Real.Find(g => g.Id == id);

    // The assistant's own choice, by FM's button: heard, looked at a few times (FM may ask first), and can be taken back as a whole
    private static readonly List<float> _anew = new(); private static List<MentorSet> _before;
    // 0.58.2 in FM: the assistant made no groups, and nothing was said of it. FM's own code for this says nothing either where it finds none, so the page does
    internal static string Said = ""; private const string Asking = "Asking your assistant\u2026"; private static float _askedAt;
    internal static void Assistant(float now) { Note("FM's assistant is asked to assign the groups"); Refused = false; Said = Asking; _askedAt = now; TrainingRead.Version++; _before = Now(TrainingRead.F); _anew.Clear(); _anew.AddRange(new[] { now + 0.8f, now + 2f, now + 5f, now + 10f }); }

    internal static void Step(float now)
    {
        if (_anew.Count > 0 && now >= _anew[0]) { _anew.RemoveAt(0); if (!Busy) TrainingRead.Again("groups"); }
        if (_before != null && !Busy && !TrainingRead.Reading("groups") && !TrainingRead.IsOld("groups") && !MentorRule.Same(_before, Now(TrainingRead.F))) { Undone.Push(_before); _making = ""; _before = null; Said = ""; Note($"the assistant's groups are there, {(now - _askedAt) * 1000:0} ms after the press: {Says(Has())}"); TrainingRead.Version++; }
        else if (Said == Asking && !Busy && TrainingRead.When("groups") >= _askedAt + 2f && !TrainingRead.Reading("groups") && !TrainingRead.IsOld("groups"))
        {
            Said = MentorRule.NoneMade(Has().Count); TrainingRead.Version++; Note($"the assistant made no other groups; FM's {(TrainingPeople.ClubJudge == null ? "assistant isn't known here" : "assistant is there")}; by FM's rule there is one to make among: {(MentorRule.Fits(TrainingRead.F) is { Count: > 0 } s ? string.Join(", ", s) : "nobody")}");
        }
        if (_wants == null || MatchMode.Live) return;
        try
        {
            if (Line.Count > 0) { if (now < _next) return; _next = now + 0.02f; Send(Line.Dequeue()); if (Line.Count == 0 && _makes != null) { _askAt = now + 0.05f; _until = now + 3f; } if (Line.Count == 0 && _fills != null) Offers(now); return; }
            if (_makes != null) { Found(now); return; }
            if (_fills != null) { Filled(now); return; }
            if (_ticks != null) { Ticked(now); return; }
            if (Steps.Count > 0) { Take(Steps.Dequeue()); return; }
            if (_sentAt < 0) { Plan(now); return; }
            if (_sentAt == 0f) { _sentAt = now; _askAt = now + 0.15f; return; }
            if (_askAt > 0) { if (now < _askAt) return; _askAt = -1f; Ask(now); return; }
            if (TrainingRead.When("groups") < _readAt) { if (now - _readAt > 9f) Fail("no answer"); return; }
            if (MentorRule.Same(Has(), _target))
            {
                if (MentorRule.Steps(Has(), MentorRule.ForFm(Has(), Known(_wants))).Count > 0 && ++_rounds < 12) { _sentAt = -1f; return; }      // the groups that had to go first are gone, or more was pressed
                Note($"FM has it, {(now - _sentAt) * 1000:0} ms after it was told"); if (!_putsBack) Failed = 0; Over(); return;
            }
            if (++_tries < 4) { _askAt = now + 0.35f * _tries; return; } Fail("it says otherwise: " + Says(Has()));
        }
        catch (Exception e) { Fail(Hover.FirstLine(e.Message)); }
    }
    private static void Ask(float now) { _readAt = now; TrainingRead.Again("groups"); TrainingRead.Want("groups", now); }
    private static string Says(List<MentorSet> all) => string.Join(", ", all.Select(g => $"{g.Id} has {g.Who.Count}"));

    // The next of it, from what FM really has. Groups that go do so first, alone, and are seen to be gone: only then are their players free for another
    private static void Plan(float now)
    {
        if (_need >= 0) { if (_need == 0f) { _need = now; Ask(now); return; } if (TrainingRead.When("groups") < _readAt) { if (now - _readAt > 9f) Fail("no answer"); return; } _need = -1f; }
        if (TrainingRead.Reading("groups")) return; var has = Has(); _target = MentorRule.ForFm(has, Known(_wants)); var all = MentorRule.Steps(has, _target); if (all.Count == 0) { Over(); return; }
        var go = all.Where(s => s.What == MentorRule.Do.Drop).ToList(); if (go.Count > 0 && go.Count < all.Count) { _target = has.Where(g => go.All(s => s.To.Id != g.Id)).ToList(); all = go; } foreach (var s in all) Steps.Enqueue(s);
        Note($"to do{(_putsBack ? " to put it back" : "")}: {string.Join(", ", all.Select(s => $"{s.What} {s.To.Who.Count}"))}; FM's groups: {Says(has)}"); _tries = 0; _sentAt = 0f;
    }

    private static void Over()
    {
        bool failed = _putsBack; _drafts = failed ? _draftsWas : MentorRule.Drafts(Has(), Known(_wants)); if (failed) Note("all is as it was before the press"); Stop(); Show(TrainingRead.F);
    }
    private static void Fail(string why)
    {
        bool twice = _putsBack; var group = _group; var start = _start ?? new(); if (!twice) Failed++; Note($"FM did not do it ({why}){(twice ? " as it was to be put back" : $", failure {Failed} in a row")}");
        // what was being chosen for a group is let go, as FM's Cancel does it
        if (group != null) try { Send((Revert, () => group, () => null, "the change is cancelled")); } catch (Exception e) { Note(Hover.FirstLine(e.Message)); }
        while (Undone.Count > _depth) Undone.Pop(); if (_backTo != null && !twice) Undone.Push(_backTo); _backTo = null;
        if (twice)
        {
            // what can't be put back is at least shown as it is, empty groups with their Delete
            Failed = Math.Max(Failed, 2); _drafts = _draftsWas; Stop(); Show(TrainingRead.F); TrainingRead.Again("groups"); Refused = true; TrainingRead.Version++; return;
        }
        Quiet(); _putsBack = true; _wants = start; _need = 0f; _rounds = 0; var f = TrainingRead.F; f.Groups = Real; f.Groups = MentorRule.As(Page(), f); TrainingRead.Mentored();
        Refused = true; TrainingRead.Version++;
    }

    private static void Take(MentorRule.Step s)
    {
        string id = s.To.Id; if (s.What == MentorRule.Do.Make) { _had = Real.Select(g => g.Id).ToHashSet(); _makes = s; Line.Enqueue((Make, Training, () => null, "a new group")); return; }
        if (s.What == MentorRule.Do.Drop) { var no = Real.Find(g => g.Id == id)?.IdValue as TypedValue; Line.Enqueue((Gone, Training, () => no ?? throw new InvalidOperationException("the group has no number"), "a group is deleted")); return; }
        Fill(s, (Real.Find(g => g.Id == id)?.Src as TypedValue) ?? (Made.TryGetValue(id, out var m) ? m : null));
    }
    private static void Fill(MentorRule.Step s, TypedValue group) { _fills = s; _group = group; _offer = null; Line.Enqueue((Clear, () => group, () => null, "a group is opened")); }

    // Who FM's editor would offer for the group: its own values of the players are sent, as the editor sends those of the rows that are ticked
    private static void Offers(float now)
    {
        _looks?.End(); int gen = _gen; var a = _looks = new ClubAsk("mentoring") { Stays = true, At = TrainingRead.Place() }; _until = now + 1f; _offer = null;
        a.List(_group, "PlayersAvailableForMentoring", rows => { if (gen == _gen) _offer = rows.Select(r => Fm.Rewrap(r) ?? r).ToList(); }, most: 80); a.Pump(long.MaxValue);
    }
    private static void Filled(float now)
    {
        if (_offer == null && now < _until) { _looks?.Pump(long.MaxValue); return; } var s = _fills; var group = _group; var kin = TrainingRead.F.Kin; int of = 0; var men = new List<TypedValue>();
        foreach (string w in s.To.Who)
        {
            if (!kin.TryGetValue(w, out var m) || m.Src is not TypedValue src) throw new InvalidOperationException("a player FM gave nothing for");
            var own = ClubAsk.Record(src) is { Kind: >= 0 } no ? _offer?.Find(r => ClubAsk.Record(r) == no) : null; if (own != null) of++; men.Add(own ?? src);
        }
        Note($"FM offers {(_offer == null ? "no list of players" : _offer.Count + " players")}, {of} of the {men.Count} among them"); _fills = null; _looks?.End(); _looks = null;
        _ticks = s; _men = men; _tableIn = _ticked = _valid = false; _count = -1; _until = now + 0.5f; Let(); int turn = ++_turn; _tableAt = TrainingRead.Place();      // (held: it goes when nobody has it any more)
        // the group on a node of ours, and on it what the editor's table has: who is ticked, how many FM counts, and whether its Confirm could be pressed. FM says the last two again with every tick
        _held = Fm.Hold(_tableAt.Key, group); if (!_held.IsValid()) throw new InvalidOperationException("no place for the group");
        _table.Add(Fm.Live(_held, Ticks, v => { if (turn == _turn && v?.Get() != null) _tableIn = true; }));
        _table.Add(Fm.Live(_held, "Count", v => { if (turn == _turn && ClubAsk.Number(v) is var n && !double.IsNaN(n)) _count = (int)n; }));
        _table.Add(Fm.Live(_held, "IsValid", v => { if (turn == _turn) _valid = Fm.Num(v) is > 0; }));
    }
    private static void Let() { _turn++; Fm.Release(_table); if (_held.IsValid()) Fm.Leave(_held); _held = default; _tableAt = null; }
    // The players are ticked: written where the editor's table writes its ticked rows. FM then counts them, and only when it has them all is it told to keep them
    private const string Ticks = "SelectedPlayers"; private static Bindings.Key _held; private static bool _valid; private static int _turn;
    private static void Ticked(float now)
    {
        if (!_ticked)
        {
            if (!_tableIn && now < _until) return; int was = _count; var key = _table[0].Key; if (!key.IsValid()) throw new InvalidOperationException("no place for the ticks"); Fm.B.Set(ref key, List(_men), Bindings.SetFlags.Default); _ticked = true; _tickedAt = now; _until = now + 2f;
            Note($"{_men.Count} players are ticked{(_tableIn ? "" : ", though FM said nothing of those ticked before")}; FM counted {was} before, the list now has {Fm.N(Fm.AsList(Fm.B.Get(ref key)))}"); return;
        }
        if (_count != _men.Count && now < _until) return;
        Note($"FM counts {_count} ticked, {(now - _tickedAt) * 1000:0} ms later{(_valid ? ", and would let them be confirmed" : ", and doesn't say they can be confirmed")}"); if (_count != _men.Count) { Fail($"{_count} of the {_men.Count} are ticked"); return; }
        var s = _ticks; var group = _group; var men = _men; _ticks = null; _men = null;      // (the group stays open until FM has kept them, as in its editor)
        Line.Enqueue((Players, () => group, () => List(men), $"keep its {men.Count} players")); Line.Enqueue((Name, () => group, () => TypedValue.Create(s.To.Name), "its name"));
    }
    private static float _tickedAt;
    // FM's own form for several at once (NxgnPage.ListOf)
    private static TypedValue List(List<TypedValue> men) { var l = new Il2CppSystem.Collections.Generic.List<TypedValue>(); foreach (var m in men) l.Add(m); return Fm.AsTyped(l); }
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
            Note($"the new group is {how}"); string was = Known(makes.To.Id); if (was != id) Is[was] = id; foreach (var t in _target) if (t.Id == makes.To.Id) t.Id = id; Made[id] = own; _had.Add(id); _makes = null; Fill(makes, own);
        });
        a.List(ClubOurs.Team, "MentoringGroups", rows => { foreach (var r in rows) Look(r, "in the list"); }, most: 20); a.Ask(ClubOurs.Team, "TeamTraining.SelectedMentoringGroup", v => { if (v.Get() != null) Look(Fm.Rewrap(v), "the chosen one"); }); a.Pump(long.MaxValue);
    }
}
