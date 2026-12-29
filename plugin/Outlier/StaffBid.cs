using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.Core;
using SI.Bindable.Events;
using UnityEngine;

namespace Outlier;

// "Bid" beside a member of staff opens the staff offers, on that person (the owner on 0.52: "Clicking a staff's 'Bid' icon brings you to the player transfers
// screen"). FM's list of what each badge opens has one page for a bid, the players' transfers, whoever it is about. Where only staff stand the badge is ours and
// goes there at once (builder/staffflags.py). This is for the rest, where staff stand in a template of the players': FM opens its page as ever, is asked whether
// that is a player, and only if it says no do the staff offers open over it. A player's badge is never held up.
internal static class StaffBid
{
    private const uint Players = 1361953024, Staff = 221703168;
    private const string StaffPage = "5b1da81abc068404b903a010d4677b5d";
    internal const string Person = "selectedplayer";                   // FM's name for whose bid it is, and ours on the staff offers
    private const float Wait = 1.5f;                                   // an answer later than this comes to nothing: the owner has moved on
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static TypedValue _who;
    private static float _at;
    private static int _plays = -1, _notes;                            // -1: not said yet
    private static bool _broken;

    private static void Note(string s) { if (_notes++ < 20) Out.Line("staffbid: " + s); }

    // HomeTurn, for every page FM is asked for
    internal static void Asked(OpenPanelEvent e)
    {
        if (_broken) return;
        try
        {
            uint uid = MarkPages.Uid(e.PanelID?.AssetGUID); if (uid == 0) return;                // a card or a menu over it: what was asked still counts
            Let();                                                     // another page: an answer about the last one is of no use
            if (uid != Players || MatchMode.Live || e.Arguments is not { } args) return;
            TypedValue who = null;
            for (int i = 0; i < args.Count; i++)
                if (args[i] is { } a && string.Equals(a.name, Person, StringComparison.OrdinalIgnoreCase)) { var key = a.key; if (key.IsValid()) who = Fm.Rewrap(Fm.B.Get(ref key)); }
            if (who?.Get() == null) return;
            _who = who; _at = Time.realtimeSinceStartup;
            Handles.Add(Fm.Request(who, "IsPlayer", v => { if (_who == who && v != null && !v.IsNull) _plays = ClubAsk.Yes(v) ? 1 : 0; }));
        }
        catch (Exception x) { _broken = true; Out.Line("staffbid: off for this session: " + Hover.FirstLine(x.Message)); }
    }

    // Not in the answer itself: FM may give it at once, before it has opened its own page
    internal static void Tick(float now)
    {
        if (_who == null) return;
        if (_plays < 0 && now - _at < Wait) return;
        var who = _who; bool staff = _plays == 0; Let();
        if (_broken || !staff || ClubOurs.Club == null) return;
        try { Note("a bid about a member of staff: the staff offers"); MarkPages.Show(Staff, StaffPage, ("club", ClubOurs.Club), (Person, who)); }
        catch (Exception x) { _broken = true; Out.Line("staffbid: off for this session: " + Hover.FirstLine(x.Message)); }
    }

    private static void Let() { _who = null; _plays = -1; if (Handles.Count > 0) Fm.Release(Handles); }
}
