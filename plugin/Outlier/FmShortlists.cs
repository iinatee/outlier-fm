using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// Your shortlists in FM (the owner 2 Jan 2027, on 0.59.1: "You should be able to add the selected player(s) to any given shortlist, not just FM's own"): which there are, how many are on each and
// which one is open, as FM's own page of shortlists asks for them; and how that page opens another one. FM's action on a player knows the open one (FmOrder).
// FM is asked anew each time: an ask that is open doesn't hear of a change. The lists are your own words, so that none of them is in the log but the one that was chosen.
internal sealed class FmShortlists
{
    private const uint Select = 894724971;      // EventFmxSelectShortlist, sent to the search FM's page of shortlists shows
    private const float Rest = 0.15f, Patience = 4f;
    private ClubAsk _a; private List<Listing> _rows; private string _open = ""; private float _asked; private TypedValue _search;

    internal void End() { _a?.End(); _a = null; }
    internal void Pump() { if (_a is { Empty: false }) _a.Pump(Idle.ForPage(1)); }
    internal float Age(float now) => now - _asked;

    // way: also what is needed to open another one
    internal void Ask(float now, bool way = false)
    {
        End(); _asked = now; _rows = null; _open = ""; if (ClubOurs.Human is not { } human) return;
        var a = _a = new ClubAsk("recruit shortlists") { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true))) };
        a.List(human, "HumanShortlists", rows =>
        {
            if (_a != a) return; var l = new List<Listing>();
            foreach (var r in rows) { var of = Fm.Rewrap(r) ?? r; var s = new Listing { Of = of }; l.Add(s); a.Text(of, "DisplayString", t => s.Name = t.Trim()); a.Text(of, "CountString", t => { if (t != "") s.Count = Math.Max(0, NxgnRule.Number(t)); }); }
            _rows = l;
        });
        a.Text(human, "HumanSelectedShortlist.DisplayString", s => { if (_a == a) _open = s.Trim(); });
        if (way && _search == null) a.Ask(human, "HumanShortlistSearchType", t =>
        {
            var at = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true)), ("type", t)); a.Ask(human, "HumanPersonSearch", v => { if (v.Get() != null) _search = Fm.Rewrap(v); }, false, at);
        }, false);
    }

    // All of them, once FM has said them; null before
    internal List<Listing> All(float now)
    {
        if (_rows == null || now - _asked < Rest || _rows.Exists(s => s.Name == "") || _a is not { AllIn: true } && now - _asked < 1f) return null;
        bool one = false; foreach (var s in _rows) { s.Open = !one && NxgnRule.Same(s.Name, _open); one |= s.Open; } return _rows;
    }
    internal bool Late(float now) => now - _asked > Patience;

    internal bool CanOpen => _search != null;
    internal void Open(Listing s) => NxgnShortlist.Send(Select, _search, s.Of as TypedValue);
}
