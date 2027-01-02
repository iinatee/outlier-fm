using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using FM.Game;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.Interop;

namespace Outlier;

// "Create shortlist of 49" on the NXGN message, FM's side of it; what is done when is in NxgnMaking. Read in FM's code and pages, 27.2.1:
//  * A new shortlist is the event of FM's own "New Shortlist" window (CreateShortlistDialog), to you, with the name. It doesn't say for whom: FM looks for an ask for your HumanShortlists that is
//    open just then, takes the team and "isplayerrecruitment" from where it was asked, and without one makes a shortlist for STAFF, which no player can go on. FM's page has such an ask open
//    beneath its window. Ours are over with their answer, so one is held open here for as long as it takes (HoldLists), and no other may be open that means the staff ones (Held).
//  * FM's action "Add To Shortlist" names each of your players' shortlists that one of the players isn't on yet, and under each how long for. The entry carries the shortlist's name to FM, so none
//    has to be opened first. Players it can't be done for are passed over. It is sent as FM's menu sends it, without a question (FmOrder).
internal sealed class NxgnShortlist : INxgnFm
{
    private const uint Create = 541611808, Add = 1097488485;      // EventFmxCreateShortlist, PersonAddPlayersToShortlist
    private const string Name = "HumanShortlists", Players = "isplayerrecruitment";

    private readonly NxgnFacts _f; private readonly ClubAsk.Place _at; private readonly NxgnMaking _making; private readonly FmShortlists _lists = new();
    internal NxgnShortlist(NxgnFacts f, ClubAsk.Place at) { _f = f; _at = at; _making = new NxgnMaking(this, f, Note); }

    private static void Note(string s) => NxgnPage.Note("shortlist: " + s);
    internal void Look(float now) => _making.Look(now);
    internal void Begin(float now) => _making.Begin(now);
    internal void Tick(float now) { if (!_making.Busy) return; _lists.Pump(); _a?.Pump(Idle.ForPage(2)); _making.Tick(now); }
    internal void End() { _making.End(); LetLists(); _lists.End(); _a?.End(); _a = null; }

    // ---- which there are -------------------------------------------------------------------------------------------------------------------------

    public void AskLists(float now) { if (ClubOurs.Human == null) throw new InvalidOperationException("not known who you are"); _lists.Ask(now); }
    public List<Listing> Lists(float now) => _lists.All(now);

    // ---- a new one -------------------------------------------------------------------------------------------------------------------------------

    private Bindings.Key _held; private readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> _live = new(); private bool _told, _ours; private int _gen, _i, _found, _astray; private bool? _clear;
    public void HoldLists()
    {
        LetLists(); int gen = ++_gen; _told = false; Afresh(); _clear = null;
        _held = Fm.Hold(_at.Key, ClubOurs.Human); if (!_held.IsValid()) throw new InvalidOperationException("no place to ask from");
        _live.Add(Fm.Live(_held, Name, v => { if (gen == _gen && v?.Get() != null) _told = true; }));
    }
    public void LetLists() { _gen++; Fm.Release(_live); if (_held.IsValid()) Fm.Leave(_held); _held = default; }

    // FM has answered ours, so it knows of it; and each one that is open (Bindings' own list of them, as in PlannerAim) is for players, so it doesn't matter which FM finds first
    public bool? Held()
    {
        if (!_told) return null; var b = Fm.B; var all = b.m_data; long until = Idle.ForPage(2);
        for (int n = all.Count; _i < n; _i++)
        {
            if ((_i & 31) == 31 && Stopwatch.GetTimestamp() > until) { _i++; return _clear; }
            var d = all[_i]; if (d == null || !d.HasOpenChannel) continue; var key = d.opener; if (!b.TryGetNode(ref key, out var node) || node == null || !string.Equals(node.Name, Name, StringComparison.OrdinalIgnoreCase)) continue;
            _found++; if (b.IsDescendentOf(key, _held)) _ours = true; var span = Fm.Span(Players); var k = b.FindContext(ref key, ref span); if (!(k.IsValid() && b.Get(ref k) is { } v && ClubAsk.Yes(v))) _astray++;
        }
        bool clear = _astray == 0; if (_clear != clear) Note($"{_found} open for the shortlists in FM{(_ours ? ", ours among them" : ", ours NOT among them")}{(clear ? "" : $", {_astray} of them not for players")}");
        _clear = clear; Afresh(); return clear;
    }
    private void Afresh() { _i = _found = _astray = 0; _ours = false; }

    public void Make(string name) => Send(Create, ClubOurs.Human, TypedValue.Create(name));
    internal static void Send(uint what, TypedValue to, TypedValue with)
    {
        var game = GameSubsystems.Get<GameInteropSubsystem>(); var on = to?.Get()?.TryCast<InteropReference>();
        if (game == null || on == null) throw new InvalidOperationException(game == null ? "FM doesn't listen" : "nothing to send it to");
        game.SendEvent(what, on, with);
    }

    // ---- everybody onto it ------------------------------------------------------------------------------------------------------------------------

    private ClubAsk _a; private ClubAsk.Place _with; private List<NxgnItem> _items; private TypedValue _action; private bool _listed;
    public void AskEntries(float now)
    {
        _a?.End(); _items = new(); _listed = false; _action = null; var items = _items;
        if (NxgnPage.ListOf(NxgnRule.ToList(_f)) is not { } men || Fm.AsTyped(GameReference.GetInstance()) is not { } game) throw new InvalidOperationException("no players to add");
        _with = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("id", TypedValue.Create((int)Add)), ("records", men));
        var a = _a = new ClubAsk("nxgn") { At = _with, Stays = true };
        a.Ask(game, "Action", v => { if (_action != null || _a != a || v.Get() == null) return; _action = Fm.Rewrap(v); Under(a, _action, "Items", items, 0); });
    }
    public List<NxgnItem> Entries(float now) => _listed ? _items : null;
    private void Under(ClubAsk a, TypedValue of, string path, List<NxgnItem> into, int depth) => a.List(of, path, rows =>
    {
        if (_a != a) return; if (depth == 0) _listed = true; if (into.Count > 0) return;
        foreach (var r in rows)
        {
            var row = Fm.Rewrap(r) ?? r; var i = new NxgnItem(); into.Add(i); if (MenuRows.Fill(i, row)) continue;
            a.Text(row, "Text", s => i.Text = s); a.Ask(row, "Disabled", v => i.Off = ClubAsk.Yes(v), false); a.Num(row, "ID", n => i.Id = MenuRows.Whole(n)); a.Num(row, "Event", n => i.Event = MenuRows.Whole(n)); a.Ask(row, "ActionData", v => i.Data = Fm.Rewrap(v), false);
            if (depth < 3 && i.Under.Count == 0) Under(a, row, "ChildList", i.Under, depth + 1);
        }
    }, depth == 0, most: 80);

    public void Press(NxgnItem i)
    {
        if (_action?.Get()?.TryCast<InteropReference>() is not { } action) throw new InvalidOperationException("FM's action is gone");
        if (i.Data is not TypedValue with) throw new InvalidOperationException("the entry says nothing of its shortlist");      // (FM would take the first shortlist for it)
        string to = Goes(with); Note(to == null ? "what the entry carries can't be read" : to == "" ? "the entry carries no name" : NxgnRule.Same(to, _f.List) ? "the entry carries its name" : "the entry carries another name");
        PluginContextActionsModule.HandleActionEvent((ActionID)(i.Id != 0 ? i.Id : Add), i.Event, action, with, false);
    }
    // The one text in what an entry carries is its shortlist's name; beside it are two numbers. null: not to be read
    private static string Goes(TypedValue with)
    {
        try { if (with.Get()?.TryCast<Record>() is not { } r) return null; string name = ""; foreach (var kv in r) if (kv.Value is { } v && Fm.Num(v) == null && ClubAsk.Str(v) is { Length: > 0 } s) name = s; return name; }
        catch { return null; }
    }
}
