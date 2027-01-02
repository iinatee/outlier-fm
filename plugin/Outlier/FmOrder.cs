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
internal sealed class FmOrder
{
    private const float Rest = 0.08f, Again = 0.8f, Patience = 5f;      // how long an answer may still grow; when FM is asked anew, as an open ask doesn't hear of a change; when it is given up
    private readonly uint _id; private readonly string _what; private readonly TypedValue _who; private readonly float _from;
    private ClubAsk _a; private ClubAsk.Place _with; private float _asked; private TypedValue _action; private List<NxgnItem> _items; private bool _listed, _over; private string _open;
    private static int _told;
    internal bool Sent { get; private set; }

    internal FmOrder(uint id, string what, TypedValue who, float now) { _id = id; _what = what; _who = who; _from = now; }
    internal void End() { _a?.End(); _a = null; }

    private static void Note(string s) { if (_told++ < 40) Out.Line("recruit: " + s); }

    // A moment of it. True: it is over, sent or given up (Sent)
    internal bool Step(float now)
    {
        if (_over) return true;
        try
        {
            if (_a == null) Ask(now); _a.Pump(Idle.ForPage(1)); bool late = now - _from > Patience, told = _listed && _items.Count > 0 && !OrderRule.Comes(_items);
            if (!late && (!told || now - _asked < Rest)) { if (now - _asked > Again) Ask(now); return false; }
            // more than one shortlist to choose from: the one that is open in FM
            if (told && !late && _open == null && OrderRule.Asks(_items)) { if (now - _asked < 0.5f) return false; _open = ""; }
            var i = _items == null ? null : OrderRule.Pick(_items, _open ?? ""); Note($"FM offers for {_what}: {(_items is { Count: > 0 } ? NxgnRule.Say(_items) : "nothing")}{(string.IsNullOrEmpty(_open) ? "" : $", '{_open}' is open")}, {(now - _from) * 1000:0} ms"); _over = true;
            if (i == null || _action?.Get()?.TryCast<InteropReference>() is not { } action) { Note($"{_what}: nothing in it to send"); return true; }
            PluginContextActionsModule.HandleActionEvent((ActionID)(i.Id != 0 ? i.Id : _id), i.Event, action, i.Data as TypedValue, false); Sent = true; Note($"{_what}: '{i.Text}' is sent");
        }
        catch (Exception e) { _over = true; Note($"{_what}: {Hover.FirstLine(e.Message)}"); }
        return true;
    }

    private void Ask(float now)
    {
        _a?.End(); _asked = now; _listed = false; _action = null; _items = new(); if (Fm.AsTyped(GameReference.GetInstance()) is not { } game) throw new InvalidOperationException("FM's game isn't there");
        _with = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("id", TypedValue.Create((int)_id)), ("records", _who)); var a = _a = new ClubAsk("recruit order") { At = _with, Stays = true }; var items = _items;
        a.Ask(game, "Action", v => { if (_action != null || _a != a || v.Get() == null) return; _action = Fm.Rewrap(v); Entries(a, _action, "Items", items, 0); });
        if (_id == RecruitDraw.Do.Shortlist && ClubOurs.Human != null) a.Text(ClubOurs.Human, "HumanSelectedShortlist.DisplayString", s => { if (s != "") _open = s; }, false);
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
