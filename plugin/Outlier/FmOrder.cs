using System;
using System.Collections.Generic;
using FM.Game;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.Interop;

namespace Outlier;

// One of FM's actions for a player or for several (onto the shortlist, off it, onto FM's list of those you aren't interested in, off it, no scout any more), sent the way FM's own menu sends it.
// To 0.59.0 a button of FM's lay under ours and was pressed. Where the action has a list of how long it is for, FM makes a drop-down of it instead: the press opened that, unseen, and nothing
// was ever sent (run of 0.59.0: 0 of 1 shortlisted, 0 of 3). So FM is asked what there is to choose (game.Action with id and records, as its FMActionButton asks), OrderRule takes the entry,
// and it goes where every one of FM's own buttons and menus goes: PluginContextActionsModule.HandleActionEvent. Without the question FM has for some of them ("Cancel assignment ..."): that is
// what FM itself does after Yes, and each of these can be taken back (read in FM's code, 27.2.1). Whether FM has done it is asked afterwards (RecruitReports). Log: "recruit: FM offers".
// A shortlist that was chosen: where FM names it among the entries, that one. Where it only has the open one, the chosen one is opened first, as FM's own page of shortlists does it, FM is asked
// anew what there is to choose, and the one that was open before is opened again. Nothing is ever sent for a list that isn't the chosen one.
internal sealed class FmOrder
{
    private const float Rest = 0.08f, Again = 0.8f, Patience = 5f, Settles = 0.4f;      // how long an answer may still grow; when FM is asked anew, as an open ask doesn't hear of a change; when it is given up
    private readonly uint _id; private readonly string _what; private readonly TypedValue _who; private readonly float _from;
    private ClubAsk _a; private ClubAsk.Place _with; private float _asked; private TypedValue _action; private List<NxgnItem> _items; private bool _listed, _over; private string _open;
    private static int _told;
    // Another shortlist than your own choice is open in FM for a moment: what the pages read of the open one would be that one's players (RecruitPages waits)
    internal static bool Abroad => _abroad != null; private static FmOrder _abroad; private void Home() { if (_abroad == this) _abroad = null; }
    internal bool Sent { get; private set; }

    // to: the shortlist that was chosen; "" the one that is open. Had: how many were on it before (-1: FM hasn't said)
    private enum At_ { Looks, Opens, Offers, Returns } private readonly string _to; private At_ _at; private float _since; private FmShortlists _lists; private Listing _before; private bool _said; internal int Had { get; private set; } = -1;

    internal FmOrder(uint id, string what, TypedValue who, float now, string to = "") { _id = id; _what = what; _who = who; _from = _since = now; _to = to; }
    internal void End() { Return(); Home(); _a?.End(); _a = null; _lists?.End(); }

    private static void Note(string s) { if (_told++ < 40) Out.Line("recruit: " + s); }

    // A moment of it. True: it is over, sent or given up (Sent)
    internal bool Step(float now)
    {
        if (_over) return true;
        try
        {
            if (_to != "") return Chosen(now); if (_a == null) Ask(now); _a.Pump(Idle.ForPage(1)); bool late = now - _from > Patience, told = _listed && _items.Count > 0 && !OrderRule.Comes(_items);
            if (!late && (!told || now - _asked < Rest)) { if (now - _asked > Again) Ask(now); return false; }
            // more than one shortlist to choose from: the one that is open in FM
            if (told && !late && _open == null && OrderRule.Asks(_items)) { if (now - _asked < 0.5f) return false; _open = ""; }
            var i = _items == null ? null : OrderRule.Pick(_items, _open ?? ""); Note($"FM offers for {_what}: {(_items is { Count: > 0 } ? NxgnRule.Say(_items) : "nothing")}{(string.IsNullOrEmpty(_open) ? "" : $", '{_open}' is open")}, {(now - _from) * 1000:0} ms"); _over = true;
            if (i == null || _action?.Get()?.TryCast<InteropReference>() is not { } action) { Note($"{_what}: nothing in it to send"); return true; }
            Send(action, i);
        }
        catch (Exception e) { _over = true; Return(); Home(); Note($"{_what}: {Hover.FirstLine(e.Message)}"); }
        return true;
    }
    private void Send(InteropReference action, NxgnItem i) { PluginContextActionsModule.HandleActionEvent((ActionID)(i.Id != 0 ? i.Id : _id), i.Event, action, i.Data as TypedValue, false); Sent = true; Note($"{_what}: '{i.Text}' is sent"); }

    // ---- a shortlist that was chosen ------------------------------------------------------------------------------------------------------------

    private void To(At_ at, float now) { _at = at; _since = now; }
    private bool Chosen(float now)
    {
        if (_lists == null) { _lists = new FmShortlists(); _lists.Ask(now, true); } if (_a == null) Ask(now); _a.Pump(Idle.ForPage(1)); _lists.Pump(); bool late = now - _since > Patience, told = _listed && _items.Count > 0 && !OrderRule.Comes(_items) && now - _asked >= Rest;
        var all = _lists.All(now); var mine = all?.Find(l => NxgnRule.Same(l.Name, _to));
        switch (_at)
        {
            case At_.Looks:
                if (all == null) { if (late) return GiveUp(now, "FM doesn't say which shortlists there are"); if (_lists.Age(now) > Again) _lists.Ask(now, true); return false; } if (mine == null) return GiveUp(now, $"there is no '{_to}' among the {all.Count} shortlists");
                // (of somebody who is on the open one already FM may have nothing to choose: then the chosen one is opened all the same)
                if (!told && (mine.Open || now - _since < 1f)) { if (late) return GiveUp(now, "FM doesn't say what there is to choose"); if (now - _asked > Again) Ask(now); return false; }
                _before = all.Find(l => l.Open); Had = mine.Count; var i = told ? OrderRule.Chosen(_items, _to, mine.Open) : null; if (!_said) Note($"FM offers for {_what}: {(told ? NxgnRule.Say(_items) : "nothing")}, {(now - _from) * 1000:0} ms; '{_to}' has {Had}{(mine.Open ? ", it is open" : "")}"); _said = true;
                if (i != null || mine.Open) { _before = null; return i != null ? Sends(i, now) : GiveUp(now, "nothing in it to send"); } if (!_lists.CanOpen || _before == null) { if (late) { _before = null; return GiveUp(now, "no way to open it in FM and come back"); } if (_lists.Age(now) > Again) _lists.Ask(now, true); return false; }
                _abroad = this; _lists.Open(mine); Note($"FM names no shortlist in it: '{_to}' is opened first"); To(At_.Opens, now); _lists.Ask(now); return false;
            case At_.Opens:
                if (mine is { Open: true }) { Note($"'{_to}' is open in FM after {(now - _since) * 1000:0} ms"); To(At_.Offers, now); Ask(now); return false; }
                if (late) return GiveUp(now, $"FM didn't open '{_to}'"); if (_lists.Age(now) > 0.4f) _lists.Ask(now); return false;
            case At_.Offers:
                if (told && now - _asked >= Settles) return OrderRule.Chosen(_items, _to, true) is { } j ? Sends(j, now) : GiveUp(now, "nothing in it to send"); if (late) return GiveUp(now, "FM doesn't say what there is to choose"); if (!told && now - _asked > Again) Ask(now); return false;
            default: if (now - _since < Settles) return false; if (_before != null) { Return(); _since = now; return false; } Home(); _over = true; return true;      // (the next decision is for the list that was open before: FM has to be back there first)
        }
    }
    private bool Sends(NxgnItem i, float now) { if (_action?.Get()?.TryCast<InteropReference>() is not { } action) return GiveUp(now, "FM's action is gone"); Send(action, i); return Ends(now); }
    private bool GiveUp(float now, string why) { Note($"{_what}: {why}"); return Ends(now); }
    private bool Ends(float now) { if (_before == null) { _over = true; return true; } To(At_.Returns, now); return false; }
    // The shortlist that was open before is open again
    private void Return() { if (_before is not { } b) return; _before = null; try { _lists.Open(b); Note("the shortlist that was open before is opened again"); } catch (Exception e) { Note("the shortlist before isn't open again: " + Hover.FirstLine(e.Message)); } }

    // ---- what FM has to choose from -----------------------------------------------------------------------------------------------------------------

    private void Ask(float now)
    {
        _a?.End(); _asked = now; _listed = false; _action = null; _items = new(); if (Fm.AsTyped(GameReference.GetInstance()) is not { } game) throw new InvalidOperationException("FM's game isn't there");
        _with = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("id", TypedValue.Create((int)_id)), ("records", _who)); var a = _a = new ClubAsk("recruit order") { At = _with, Stays = true }; var items = _items;
        a.Ask(game, "Action", v => { if (_action != null || _a != a || v.Get() == null) return; _action = Fm.Rewrap(v); Entries(a, _action, "Items", items, 0); });
        if (_to == "" && _id is (RecruitDraw.Do.Shortlist or RecruitDraw.Do.OffShortlist) && ClubOurs.Human != null) a.Text(ClubOurs.Human, "HumanSelectedShortlist.DisplayString", s => { if (s != "") _open = s; }, false);
    }
    private void Entries(ClubAsk a, TypedValue of, string path, List<NxgnItem> into, int depth) => a.List(of, path, rows =>
    {
        if (_a != a) return; if (depth == 0) _listed = true; if (into.Count > 0) return;
        foreach (var r in rows)
        {
            var row = Fm.Rewrap(r) ?? r; var i = new NxgnItem(); into.Add(i); if (MenuRows.Fill(i, row)) continue;
            a.Text(row, "Text", s => i.Text = s); a.Ask(row, "Disabled", v => i.Off = ClubAsk.Yes(v), false); a.Num(row, "ID", n => i.Id = MenuRows.Whole(n)); a.Num(row, "Event", n => i.Event = MenuRows.Whole(n)); a.Ask(row, "ActionData", v => i.Data = Fm.Rewrap(v), false);
            if (depth < 3 && i.Under.Count == 0) Entries(a, row, "ChildList", i.Under, depth + 1);
        }
    }, depth == 0, most: 80);
}
