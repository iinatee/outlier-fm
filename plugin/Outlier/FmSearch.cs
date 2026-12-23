using System;
using System.Collections.Generic;
using System.Globalization;

namespace Outlier;

// What FM's own filters above the recruitment data list (Clear, Quick Filters, Edit Search) leave of it. Rules only, no Unity:
// RecruitData looks at FM's page and does what these say (FmSearchTests).
//
// Clear can be pressed: a filter is set, and the list shows only the players FM finds; Clear pressed: every player again. It
// holds from one visit of the page to the next, as in FM. The button in the title line turns it off here, until the filter changes.
//
// FM hands over the first 10,000 players of a search and no more (0.13: a wide filter left 0 and then 83 of 2,234 players, as
// those 10,000 were taken for all). So for a list of that length FM is asked once for the same search by transfer value, the
// highest first: its game sorts before it cuts, by what its table asks for. If others come than before, and what they are worth
// goes down the list, these are the 10,000 most valuable ones, and the list says so. The same ones, no answer or another order:
// every player stays, and the list says that FM's filters don't count. Never a cut list taken for a whole one.
internal sealed class FmSearch
{
    internal const int Most = 10000;
    // How long a look has to be the same before it counts, in seconds: FM's list and its button don't come together. Longer for a
    // list of nobody (FM may empty it first), and while the list is still the one from before the filter was set
    private const float Settled = 0.2f, SettledEmpty = 0.6f, SettledOld = 2.5f;
    private const int Tries = 2;
    internal enum Is { Off, On, Dearest, TooMany, Unread }
    internal enum Do { Nothing, Read, Sort, Check }      // Read: every player of FM's list, then Took; Sort: FM's search by value; Check: what some are worth, then Checked

    internal Is State { get; private set; }
    internal bool Paused { get; private set; }    // turned off here
    internal bool Busy => _reading || _sorting || _check != null;
    internal bool Sorting => _sorting;
    internal bool Settling { get; private set; }  // something new was seen: worth another look soon
    private HashSet<int> _only;
    // the players FM's filters leave, by FM's number; null: all
    internal HashSet<int> Now => State is Is.On or Is.Dearest && !Paused ? _only : null;

    private readonly HashSet<int> _known = new();     // FM's lists this result stands for, by their marks
    private HashSet<int> _wide;                       // the last list cut short, as FM first gave it
    private int _wideMark, _tries;
    private bool _reading, _sorting, _late;           // _late: FM sorts only what it has cut
    private bool _first;                              // nothing read yet on this visit
    // a filter that doesn't light Clear: the list has become shorter than it was with none, on one visit
    private bool _implied;
    private int _free = -1;
    private int? _freeMark;                           // the list without a filter
    private (HashSet<int> Nos, int Mark)? _check;     // by value, it seems
    private (bool Set, int Mark, int N)? _seen;       // the last look, and since when it has been the same
    private float _since;

    // A look at FM's page: whether Clear can be pressed, its list by its mark, and how long that is. stood: it has been like this
    // for a while, out of sight here
    internal Do Look(bool set, int mark, int n, float now, bool stood = false)
    {
        bool same = _seen == (set, mark, n);
        if (!same) { _seen = (set, mark, n); _since = now; }
        float had = now - _since, need = set && State == Is.Off && mark == _freeMark ? SettledOld : stood ? 0f : n == 0 ? SettledEmpty : Settled;
        Settling = had < Math.Min(need, SettledEmpty);
        if (had < need) return Do.Nothing;
        if (set) _implied = false;
        else if (n < Most && _free > n) _implied = true;
        else { if (State != Is.Off || Busy) Off(); _free = Math.Max(_free, n); _freeMark = mark; return Do.Nothing; }
        if (_reading || _check != null || _known.Contains(mark) || _sorting && mark == _wideMark) return Do.Nothing;
        _reading = true;
        return Do.Read;
    }

    // While FM is asked for another order: whether a list that came is one to read
    internal bool Wants(int mark) => _sorting && !_reading && _check == null && mark != _wideMark;

    // Every player of the list with this mark
    internal Do Took(int mark, HashSet<int> nos, int n = -1)
    {
        if (n < 0) n = nos.Count;
        _reading = false;
        if (_seen is not { Set: true } && !_implied) return Do.Nothing;       // cleared since
        if (n < Most) { _sorting = false; Stand(Is.On, nos, mark); return Do.Nothing; }
        if (_sorting)
        {
            if (mark == _wideMark) return Do.Nothing;
            _sorting = false;
            if (!_wide.SetEquals(nos)) { _check = (nos, mark); return Do.Check; }
            _late = true;
            Stand(Is.TooMany, null, mark); _known.Add(_wideMark);
            return Do.Nothing;
        }
        // FM's own order again. With no press of the mouse since, it can't be another filter, though a few players came or went
        if (_wide != null && State is Is.Dearest or Is.TooMany && (_wide.SetEquals(nos) || _tries > 0 && Alike(_wide, nos))) { _known.Add(mark); return Do.Nothing; }
        if (_late || _tries >= Tries) { Stand(Is.TooMany, null, mark); return Do.Nothing; }
        _wide = nos; _wideMark = mark; _tries++; _sorting = true;
        return Do.Sort;
    }

    // Whether what the players are worth goes down the list that came for the one by value. If not, it was another of FM's lists
    // (the new filter's in the old order, say), and the one there now is looked at anew
    internal void Checked(bool down)
    {
        if (_check is not { } c) return;
        _check = null;
        if (down) { Stand(Is.Dearest, c.Nos, c.Mark); _known.Add(_wideMark); }
        else if (_tries >= Tries) { Stand(Is.TooMany, null, _wideMark); _known.Add(c.Mark); }
        else _known.Clear();
    }

    // What twenty players down the list are worth (NaN: not known) goes down: in no order half of the pairs would be the wrong way round.
    // FM shows a range for a player it doesn't know well, so a few may be. Too few known: no
    internal static bool GoesDown(IReadOnlyList<double> worth)
    {
        int right = 0, wrong = 0, known = 0;
        for (int i = 0; i < worth.Count; i++)
        {
            if (double.IsNaN(worth[i])) continue;
            known++;
            for (int j = i + 1; j < worth.Count; j++) if (worth[i] > worth[j]) right++; else if (worth[i] < worth[j]) wrong++;
        }
        return known >= 8 && right > 0 && wrong <= 0.2 * (right + wrong);
    }

    // FM's list is by value as it is, by the user's own choice of order: that is checked too
    internal void Already() { if (_sorting) { _sorting = false; _check = (_wide, _wideMark); } }

    // FM didn't answer
    internal void Late() { if (_sorting) { _sorting = false; Stand(Is.TooMany, null, _wideMark); } }

    // Its rows are not players as known
    internal void Unread(int mark) { _reading = _sorting = false; _check = null; Stand(Is.Unread, null, mark); }

    // The user pressed a button of the mouse: a filter may have been changed
    internal void Pressed() => _tries = 0;

    // The button in the title line
    internal void Turn() => Paused = !Paused;

    // The list was written over as it was read
    internal void Gone() => _reading = false;

    internal void Stop() { _reading = _sorting = false; _check = null; _seen = null; }

    // The page opens again: what stood stands, until FM's own list says otherwise
    internal void Opened() { Stop(); _first = true; if (!_implied) _free = -1; }

    internal void Reset() { Off(); _late = false; _free = -1; _freeMark = null; _seen = null; _tries = 0; }

    private void Off() { State = Is.Off; _only = _wide = null; _check = null; _known.Clear(); _reading = _sorting = Paused = _implied = false; }

    // Turned off here it stays off for the same filter: the same players in another order, or nearly the same on the next visit
    private void Stand(Is state, HashSet<int> only, int mark)
    {
        bool same = State == state && (only == null || _only.SetEquals(only) || _first && Alike(_only, only));
        if (!same) Paused = false;
        State = state; _only = only; _first = false;
        if (!(same && state == Is.Dearest)) _known.Clear();
        _known.Add(mark);
    }

    private static bool Alike(HashSet<int> a, HashSet<int> b) { int n = 0; foreach (int x in a) if (b.Contains(x)) n++; return n >= 0.9 * Math.Max(a.Count, b.Count); }

    // FM's list told from another by its length and two dozen of its players, each in their place
    internal static int Mark(int n, Func<int, int> no)
    {
        var h = new HashCode();
        h.Add(n);
        for (int i = 0, k = Math.Min(n, 24); i < k; i++) h.Add(no(k == n ? i : (int)((long)i * (n - 1) / (k - 1))));
        return h.ToHashCode();
    }

    // ---- words -----------------------------------------------------------------------------------------------------------

    private static string Num(int n) => n.ToString("#,0", CultureInfo.InvariantCulture);

    internal string Button => State is not (Is.On or Is.Dearest) ? "" : Paused ? "Use FM's filters" : "FM's filters on  \u00d7";

    // beside the number of players, in place of what the figures are
    internal string Line => Paused ? "" : State switch
    {
        Is.Dearest => $"of the {Num(Most)} most valuable players FM's filters find",
        Is.TooMany => "FM's filters find too many players to use here: narrow them",
        Is.Unread => "FM's filters can't be used here",
        Is.Off when Busy => "reading what FM's filters find",
        _ => "",
    };

    internal string Tip => State switch
    {
        Is.TooMany => $"FM passes on {Num(Most)} players of a search at most, and its filters find more. Which of the players here are among them can't be told, so all of them stay. With a narrower filter, such as an age or a position, they count.",
        Is.Dearest => $"Only the players that the filters above find. FM passes on {Num(Most)} at most, and they find more, so these are the most valuable of them: cheaper ones may be missing.",
        Is.Unread => "FM's list could not be read, so all players stay.",
        _ => "Only the players that the filters above find: Quick Filters and Edit Search. Clear them there, or turn them off for this list alone.",
    };

    // why nobody is left; "" when FM's filters have no part in it
    internal string Empty => Now is not { } on ? "" : State == Is.Dearest ? $"None of the {Num(Most)} most valuable players FM's filters find is in the leagues and choices above."
        : on.Count == 0 ? "FM's filters find nobody." : on.Count == 1 ? "FM's filters find 1 player, who isn't in the leagues and choices above."
        : $"FM's filters find {Num(on.Count)} players, and none of them is in the leagues and choices above.";
}
