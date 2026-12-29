using System;
using System.Collections.Generic;
using System.Linq;
using FM.Game;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.Interop;

namespace Outlier;

// "Shortlist all" on the NXGN message: a shortlist of its own, "NXGN 2037", with everyone on it who isn't ours.
//  1. FM is asked for your shortlists. One of that name is used again; otherwise one is made with the event FM's own "New Shortlist" window sends: to you, with the name
//     (CreateShortlistDialog, 27.2.1).
//  2. FM is asked for its action "Add Players To Shortlist" for these players, as FMActionButton asks (game.Action with id and records), and says what can be chosen in it.
//  3. The entry with the new list's name is sent on, as FM's button does (PluginContextActionsModule.HandleActionEvent). Where FM has a single entry and names no shortlist, the
//     new one is opened first, as FM's list of shortlists does it, and the one that was open before is opened again afterwards. Anything else: nothing is pressed (NxgnRule.Entry).
//  4. It is done when FM's count for the new shortlist says so. Each step waits for the one before it; one that stays without an answer ends it, and the button says so.
internal sealed class NxgnShortlist
{
    private const uint Create = 541611808, Select = 894724971, Add = 1097488485;      // EventFmxCreateShortlist, EventFmxSelectShortlist, PersonAddPlayersToShortlist
    private const float Patience = 4f, Rest = 0.35f;
    private enum Step { None, Look, Lists, Made, Open, Entries, Sent }

    private sealed class Short { public string Name = "", Count = ""; public TypedValue Of; }

    private readonly NxgnFacts _f; private readonly ClubAsk.Place _at; private readonly Action _changed;
    private Step _step; private float _from, _next, _asked;
    private ClubAsk _a; private List<Short> _lists;
    private ClubAsk.Place _with; private List<NxgnItem> _items; private TypedValue _action, _search, _before; private bool _opened, _listed;
    private int _want, _had;

    internal NxgnShortlist(NxgnFacts f, ClubAsk.Place at, Action changed) { _f = f; _at = at; _changed = changed; }
    internal void End() { Back(); _a?.End(); _a = null; _step = Step.None; }

    private static void Note(string s) => NxgnPage.Note("shortlist: " + s);
    private void To(Step s, float now) { _step = s; _from = now; _next = 0; }
    private ClubAsk Asks(ClubAsk.Place at = null) { _a?.End(); return _a = new ClubAsk("nxgn") { At = at ?? _at, Stays = true }; }

    internal void Look(float now) { if (_step != Step.None || ClubOurs.Human == null) return; To(Step.Look, now); AskLists(now); }

    internal void Begin(float now)
    {
        if (_f.State != NxgnList.No) return;
        if (ClubOurs.Human == null) { Note("not known who you are"); _f.State = NxgnList.Failed; return; }
        _f.State = NxgnList.Working; _want = NxgnRule.ToList(_f).Count; _had = 0; _opened = false; _before = null;
        Note($"{_want} players for '{_f.List}'"); To(Step.Lists, now); AskLists(now);
    }

    internal void Tick(float now)
    {
        if (_step == Step.None) return;
        _a?.Pump(Idle.ForPage(2));
        try { Next(now); }
        catch (Exception e) { Fail("a fault: " + Hover.FirstLine(e.Message)); }
    }

    private void Next(float now)
    {
        bool late = now - _from > Patience;
        switch (_step)
        {
            case Step.Look:
                if (!Answered(now) && !late) return;
                _step = Step.None;
                if (Mine() is { } done && NxgnRule.Number(done.Count) >= NxgnRule.ToList(_f).Count && NxgnRule.ToList(_f).Count > 0) { _f.State = NxgnList.Done; _changed(); }
                return;

            case Step.Lists:
                if (!Answered(now)) { if (late) Fail("FM doesn't say which shortlists there are"); return; }
                if (Mine() is { } there) { _had = Math.Max(0, NxgnRule.Number(there.Count)); Note($"'{_f.List}' is there already, with '{there.Count}'"); AskEntries(now); return; }
                if (_lists.Exists(s => s.Name == "") && !late) return;      // one of them may be it
                Send(Create, ClubOurs.Human, TypedValue.Create(_f.List)); Note($"asked FM to make it, beside {_lists.Count} others"); To(Step.Made, now); _next = now + Rest; _lists = null;
                return;

            case Step.Made:
                if (now < _next) return;
                if (_lists == null) { AskLists(now); return; }
                if (Mine() != null && Answered(now)) { Note($"FM has made it, {(now - _from) * 1000:0} ms"); AskEntries(now); return; }
                if (late) { Fail("FM didn't make it"); return; }
                if (now - _asked > 0.5f) { _lists = null; _next = now + 0.1f; }
                return;

            case Step.Entries:
                if (now - _asked < Rest || (!_listed || _items.Exists(Open)) && !late) return;
                Note("FM offers " + NxgnRule.Say(_items));
                var (item, by) = NxgnRule.Entry(_items, _f.List);
                if (item == null) { Fail("no entry for it"); return; }
                if (!by && !_opened)
                {
                    if (_search == null || Mine() is not { } mine) { Fail("the new one can't be opened in FM"); return; }
                    _opened = true; Send(Select, _search, mine.Of); Note("FM names no shortlist in it: the new one is opened first"); To(Step.Open, now); _next = now + Rest * 2; return;
                }
                Press(item); To(Step.Sent, now); _next = now + 0.6f; _lists = null;
                return;

            case Step.Open:
                if (now >= _next) AskEntries(now);
                return;

            case Step.Sent:
                if (now < _next) return;
                if (_lists == null) { AskLists(now); return; }
                if (Mine() is { } full && NxgnRule.Number(full.Count) is >= 0 and var n && NxgnRule.Added(_had, n, _want))
                {
                    Note($"FM's shortlist says '{full.Count}', {_had} before, {_want} asked for, {(now - _from) * 1000:0} ms after the press"); _f.Added = n; Back(); _step = Step.None; _f.State = NxgnList.Done; _changed(); return;
                }
                // FM may be asking something first (its window stands over the page): there is time for that
                if (now - _from > 30f) { Fail($"FM's shortlist still says '{Mine()?.Count}'"); return; }
                if (now - _asked > 0.7f) { _lists = null; _next = now + 0.1f; }
                return;
        }
    }

    // ---- FM's answers ----------------------------------------------------------------------------------------------------------------------------

    private void AskLists(float now)
    {
        _asked = now; _lists = null; var a = Asks(); var human = ClubOurs.Human;
        a.List(human, "HumanShortlists", rows =>
        {
            var l = new List<Short>();
            foreach (var r in rows) { var s = new Short { Of = Fm.Rewrap(r) ?? r }; l.Add(s); a.Text(s.Of, "DisplayString", t => s.Name = t); a.Text(s.Of, "CountString", t => s.Count = t); }
            _lists = l;
        });
        if (_before == null) a.Ask(human, "HumanSelectedShortlist", v => { if (_before == null && !_opened && v.Get() != null) _before = Fm.Rewrap(v); }, false);
        // FM's own page of shortlists sends which one is opened to this
        if (_search == null) a.Ask(human, "HumanShortlistSearchType", t =>
        {
            var at = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true)), ("type", t));
            a.Ask(human, "HumanPersonSearch", v => { if (v.Get() != null) _search = Fm.Rewrap(v); }, false, at);
        }, false);
    }
    private bool Answered(float now) => _lists != null && now - _asked > 0.15f && _a is { AllIn: true };
    private Short Mine() => _lists?.Find(s => NxgnRule.Same(s.Name, _f.List));

    // FM's action for these players and what can be chosen in it
    private void AskEntries(float now)
    {
        _asked = now; To(Step.Entries, now); _items = new(); _listed = false; _action = null;
        if (NxgnPage.ListOf(NxgnRule.ToList(_f)) is not { } men || Fm.AsTyped(GameReference.GetInstance()) is not { } game) { Fail("no players to add"); return; }
        _with = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("id", TypedValue.Create((int)Add)), ("records", men));
        var a = Asks(_with);
        a.Ask(game, "Action", v => { if (_action != null || v.Get() == null) return; _action = Fm.Rewrap(v); Entries(a, _action, "Items", _items, 0); });
    }
    private void Entries(ClubAsk a, TypedValue of, string path, List<NxgnItem> into, int depth) => a.List(of, path, rows =>
    {
        if (depth == 0) _listed = true;
        if (into.Count > 0) return;
        foreach (var r in rows)
        {
            var row = Fm.Rewrap(r) ?? r; var i = new NxgnItem(); into.Add(i);
            a.Text(row, "Text", s => i.Text = s); a.Ask(row, "Disabled", v => i.Off = ClubAsk.Yes(v), false);
            a.Num(row, "ID", n => i.Id = Whole(n)); a.Num(row, "Event", n => i.Event = Whole(n)); a.Ask(row, "ActionData", v => i.Data = Fm.Rewrap(v), false);
            if (depth < 3) Entries(a, row, "ChildList", i.Under, depth + 1);
        }
    }, depth == 0, most: 80);
    private static uint Whole(double n) => n is > 0 and <= uint.MaxValue ? (uint)n : n is < 0 and >= int.MinValue ? unchecked((uint)(int)n) : 0;
    // still being told
    private static bool Open(NxgnItem i) => i.Text == "" || i.Event == 0 && i.Under.Count == 0 || i.Under.Exists(Open);

    // ---- FM's own ways of doing it -----------------------------------------------------------------------------------------------------------------

    private static void Send(uint what, TypedValue to, TypedValue with)
    {
        var game = GameSubsystems.Get<GameInteropSubsystem>(); var on = to?.Get()?.TryCast<InteropReference>();
        if (game == null || on == null) throw new InvalidOperationException(game == null ? "FM doesn't listen" : "nothing to send it to");
        game.SendEvent(what, on, with);
    }

    private void Press(NxgnItem i)
    {
        if (_action?.Get()?.TryCast<InteropReference>() is not { } action) throw new InvalidOperationException("FM's action is gone");
        Note($"'{i.Text}' is pressed for {_want} players");
        PluginContextActionsModule.HandleActionEvent((ActionID)(i.Id != 0 ? i.Id : Add), i.Event, action, i.Data as TypedValue);
    }

    // The shortlist that was open before is opened again
    private void Back()
    {
        if (!_opened) return; _opened = false;
        try { if (_before != null && _search != null) Send(Select, _search, _before); } catch (Exception e) { Note("the one before isn't open again: " + Hover.FirstLine(e.Message)); }
    }

    private void Fail(string why) { Note("given up: " + why); Back(); _step = Step.None; _a?.End(); _a = null; if (_f.State == NxgnList.Working) { _f.State = NxgnList.Failed; _changed(); } }
}
