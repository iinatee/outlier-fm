using System;

namespace Outlier;

// 0.10.17 (owner 22 Dec 2026 20:31, on 0.10.16: "I'd like it to feel smoother, but it's good."): when a screen FM has
// just opened is shown, free of Unity and FM types so Outlier.Tests checks it.
//
// Two things made screens settle in steps (his 0.10.16 log):
//  * the fade every screen opens with ran on the clock. FM takes 110 to 190 ms over the frame that opens a screen, so the
//    160 ms fade was over by the next one: the screen was simply there, empty;
//  * its words, tables and Outlier's own parts then came one after the other, 50 to 280 ms later, each when it was ready.
// Now a screen stays out of sight for the few frames FM needs to answer what it asked, and then fades in once, whole, by
// frames and not by the clock (Fade). What comes later than Cap fades in where it belongs.
//
// 0.14 (owner 23 Dec 2026 12:46, on 0.13: "Much smoother; I'd like this everywhere."): two waits for nothing are out.
//  * A screen that asks nothing, as Team Instructions at every switch between in and out of possession, stood 120 ms still before
//    it was shown. Where FM's asks can be followed and none of the screen's is open, three still frames are enough. Not when FM's
//    count went below what it was before the screen: then asks of the screen before were let go in the same frames as this one's
//    went out, and the count says nothing of it.
//  * A table with rows FM leaves empty never counts as full and kept its screen to the cap, however still it was. Once everything
//    has been still for as long as a screen without an answer waits, it is shown, whatever its tables say.
// And a screen that asks and is answered in every frame (the Data Hub, with Outlier's own reading behind it) isn't kept to the cap.
//
// After 0.37.0 (owner 26 Dec, on 0.37: "The transition between home and messages needs to be completely fluid."): Messages is Quick. With
// every ask answered and every row of its lists there it is shown: the still frames it was kept for after that, 30 to 45 ms at every visit, were
// for something that never came. (The first frame of its fade is still out of sight: what was just filled is laid out in it.)
//
// After 0.38.1 (owner 26 Dec, on 0.38: "all of FM's screens seem to have this" tiny pause): every page whose tables are full, with nothing open for
// three looks, is shown after QuietFull, however busy FM is with other things: 15 to 80 ms sooner. Only where it has tables: they say that it is filled.
//
// After 0.39.1 (owner 26 Dec, on 0.39.1: "Have every screen react how Messages>Home feels."): Fixtures has a table FM leaves some rows of empty at every visit, and
// was kept 80 to 100 ms for it each time. How many of its tables a page was shown without, all its asks answered, is remembered (Fade), and not waited for again:
// Short. Should one fill after all, it fades in by itself.
//
// After 0.51.0 (owner 29 Dec, on 0.51: "The game handles loading to those screens poorly."): on Transfers, Scouting, Targets and Training a page of Outlier's own lies over all of
// FM's, and was drawn within 0 to 80 ms. FM's under it has no table and asks nothing, so it stood out of sight for 0.09 to 0.115 s more until FM was still: at every visit, for what
// nobody sees. With Ours it is shown once that was laid out.
//
// After 0.51.0 (owner 29 Dec: "It's a noticeable stutter that's only present on fm's own screens and it needs to go."): the rows of its lists come a few a frame (RowPace), so for as long
// as there are more to come it isn't whole, whatever its asks and tables say (Coming), and the time that takes counts towards none of the waits here: RowsCap has its own.
//
// One Look a frame, with what Flow and the page's tables say.
internal sealed class PageReveal
{
    public const float Frame = 0.034f;       // a longer frame counts as this much: FM answers between frames, not in them
    public const float Quiet = 0.03f, QuietNoAnswer = 0.12f;
    public const float QuietIdle = 0.045f, IdleBusy = 0.11f;   // with every ask answered: still, or busy all the same
    public const float QuietFull = 0.03f;    // and with every table full
    private const int IdleLooks = 3, OursLooks = 2;
    public const float Cap = 0.28f, PartCap = 0.36f;
    public const float RealCap = 0.6f;       // by the clock, whatever the frames: FM can take many long ones in a row
    public const float RowsCap = 0.7f;       // by the clock: rows that take longer than this come in sight
    private const float Most = 0.7f;
    public bool Quick;                       // whole once its tables are full and nothing is open

    public bool Coming;                      // rows of its lists are still to come
    private float _rows;                     // how long that took, by the clock

    public bool Ours;                        // Outlier's own page is there, over all of it
    private int _ours;
    public int Short;                        // so many of its tables don't fill (Without, the last time)

    public float Age { get; private set; }
    public string Why { get; private set; } = "";
    public int Asked => _peak - _base;       // for the log: the most asks of the screen's that were open at once
    public int Open(int pending) => pending - _base;
    private readonly int _base;              // FM's open asks before the screen
    private int _peak, _low, _looks, _quietLooks, _tables, _full;
    private float _quiet, _real, _idle;      // _idle: how long no ask of the screen's has been open

    public PageReveal(int calm) { _base = _peak = _low = calm; }

    // dt: the frame's length; active: FM sent or answered something in it; pending: its open asks; tables, full: the
    // screen's tables with rows, those with every row filled; parts: Outlier's parts of the screen still being made;
    // known: FM's asks can be followed (Flow.Known)
    public bool Look(float dt, bool active, int pending, int tables, int full, int parts, bool known = true)
    {
        // the frame FM opened the screen in is not a wait
        float step = _looks++ == 0 ? 0f : Step(dt);
        if (Coming) { if (_looks > 1 && dt > 0f) _rows += dt; }
        else { Age += step; if (_looks > 1 && dt > 0f) _real += dt; }
        if (pending > _peak) _peak = pending;
        if (pending < _low) _low = pending;
        if (tables != _tables || full != _full) { _tables = tables; _full = full; active = true; }     // a table came or was filled
        if (active) { _quiet = 0f; _quietLooks = 0; } else { _quiet += step; _quietLooks++; }
        if (known && pending == _base && _low == _base) _idle += step; else _idle = 0f;
        if (Coming)
        {
            _quiet = _idle = 0f; _quietLooks = 0;
            return _rows >= RowsCap && Say("cap, rows still to come");
        }
        if (_real >= RealCap) return Say("cap, long frames");
        if (parts > 0) return Age >= PartCap && Say("cap, a part of Outlier's still open");
        if (Ours && ++_ours > OursLooks) return Say("Outlier's own page is there");
        if (Age >= Cap) return Say("cap");
        if (_looks > IdleLooks && _idle > 0f)
        {
            if (full > 0 && full + Math.Max(0, Short) >= tables && (Quick || _idle >= QuietFull)) return Say("filled, nothing open");
            if (_quietLooks >= IdleLooks && _quiet >= QuietIdle) return Say("still");
            if (_idle >= IdleBusy) return Say("filled, FM busy");
        }
        if (_looks < 3 || _quietLooks < 2) return false;
        if (tables > 0 && full * 2 <= tables && (full == 0 || full + Short < tables)) return _quiet >= QuietNoAnswer && Say("still, tables with empty rows");
        int asked = _peak - _base;
        bool answered = asked > 0 && _peak - pending >= asked * Most;
        if (answered && _quiet >= Quiet) return Say("filled");
        return _quiet >= QuietNoAnswer && Say("still");
    }

    // After 0.41.0: shown with every ask of its own answered: what its tables don't have by now isn't coming
    public bool Done => Why != "" && !Why.StartsWith("cap") && _idle > 0f;

    // For the next visit, once it is shown: the tables it was shown without. Below 0: that says nothing, FM was not done or nothing was filled
    public int Without(int pending) => Ours || Why.StartsWith("cap") || _full == 0 || pending > _base || _low < _base ? -1 : _tables - _full;

    private bool Say(string why) { Why = why; return true; }

    public static float Step(float dt) => float.IsNaN(dt) || dt <= 0f ? 0f : Math.Min(dt, Frame);

    // How far a fade is: 0 to 1, eased out
    public static float Ease(float t) { t = t < 0f ? 0f : t > 1f ? 1f : t; return 1f - (1f - t) * (1f - t) * (1f - t); }
}
