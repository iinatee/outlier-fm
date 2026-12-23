using System;
using System.Collections.Generic;

namespace Outlier;

// 0.12 (Nathan 23 Dec 2026 03:22, on 0.11: "Negotiations jitter in, fine otherwise."): the pages of one panel, and whether
// what is on a page still moves. Free of Unity and FM types so Outlier.Tests checks both.
//
// FM's talks are one panel with some pages in it: the promises, the terms, a staff member's terms; a transfer, a loan. It shows
// one by its display alone and makes what is on it at that moment, in a frame of 200 ms, and nothing says so beforehand: up to
// 0.11 the terms after the promises were on the screen for 0.3 s while FM laid them out and Outlier's parts came.
//
// So a page that has been out of sight for a while is kept dark (at no opacity) for as long as FM doesn't show it. When FM does,
// it is out of sight from its first frame, and Outlier decides when it is seen. The panel's side parts turn with its pages.
internal sealed class PageTurn
{
    public const float Away = 0.3f;     // FM takes a page off for a moment to fill it again: that is no turn

    private readonly int _pages;
    private readonly float[] _since;    // out of sight since then; NaN: on show
    private readonly bool[] _dark, _came;
    private bool _began;

    public PageTurn(int pages, int sides)
    {
        _pages = pages;
        _since = new float[pages + sides]; _dark = new bool[pages + sides]; _came = new bool[pages + sides];
    }

    public int Count => _since.Length;
    public int On { get; private set; } = -1;       // the page on show, or the last one that was
    public bool Dark(int i) => _dark[i];            // to be kept at no opacity
    public bool Came(int i) => _came[i];            // FM showed it just now, out of the dark

    // Once a frame. shown: does FM show it (the pages first, then the side parts)? The page that came in place of another, or
    // out of the dark; -1: none did. The first page of a panel is no turn: it comes with the panel.
    public int Look(Func<int, bool> shown, float now)
    {
        int to = -1;
        for (int i = 0; i < _since.Length; i++)
        {
            bool was = _began && float.IsNaN(_since[i]), dark = _dark[i];
            _came[i] = false;
            if (!shown(i))
            {
                if (was || !_began) _since[i] = now;
                _dark[i] = now - _since[i] >= Away;
                continue;
            }
            _since[i] = float.NaN; _dark[i] = false;
            if (was) continue;
            _came[i] = dark;
            if (i >= _pages || i == On) continue;
            if (On >= 0 || dark) to = i;
            On = i;
        }
        _began = true;
        return to;
    }
}

// Whether a page stands still: where everything on it was in the last frames, and what has moved since a moment.
internal sealed class Standstill
{
    public readonly record struct Spot(long Id, float X, float Y, float W, float H);

    public const int Looks = 2;         // the same this many times in a row after a change: a layout often takes two
    public const float Slack = 0.6f;    // units: rounding to the screen's dots

    private List<Spot> _was = new();
    private int _looks;

    public void Clear() { _was = new(); _looks = 0; }

    // Once a frame, with everything's place. True once it has stood still.
    public bool Look(List<Spot> now)
    {
        bool same = now.Count > 0 && now.Count == _was.Count;
        for (int i = 0; same && i < now.Count; i++) same = now[i].Id == _was[i].Id && Same(now[i], _was[i]);
        _looks = same ? _looks + 1 : 0;
        _was = now;
        return _looks >= Looks;
    }

    private static bool Same(Spot a, Spot b) =>
        Math.Abs(a.X - b.X) <= Slack && Math.Abs(a.Y - b.Y) <= Slack && Math.Abs(a.W - b.W) <= Slack && Math.Abs(a.H - b.H) <= Slack;

    public readonly record struct Change(int Moved, int Came, int Went, Spot From, Spot To)
    {
        public bool Any => Moved + Came + Went > 0;
    }

    // What is different between two looks, with the first thing that moved (or came)
    public static Change Between(List<Spot> was, List<Spot> now)
    {
        var old = new Dictionary<long, Spot>();
        var met = new HashSet<long>();   // one that is in a list twice is one: 0.12.0's log had seven of them come at every look
        foreach (var s in was) old[s.Id] = s;
        int moved = 0, came = 0;
        Spot from = default, to = default, fresh = default;
        foreach (var s in now)
        {
            if (!met.Add(s.Id)) continue;
            if (!old.Remove(s.Id, out var o)) { if (came++ == 0) fresh = s; continue; }
            if (Same(o, s)) continue;
            if (moved++ == 0) { from = o; to = s; }
        }
        return new Change(moved, came, old.Count, from, moved > 0 ? to : fresh);
    }
}
