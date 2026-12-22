using System;

namespace Outlier;

// 0.10.17 (Nathan 22 Dec 2026 20:31, on 0.10.16: "I'd like it to feel smoother, but it's good."): when a screen FM has
// just opened is shown, free of Unity and FM types so Outlier.Tests checks it.
//
// Two things made screens settle in steps (his 0.10.16 log):
//  * the fade every screen opens with ran on the clock. FM takes 110 to 190 ms over the frame that opens a screen, so the
//    160 ms fade was over by the next one: the screen was simply there, empty;
//  * its words, tables and Outlier's own parts then came one after the other, 50 to 280 ms later, each when it was ready.
// Now a screen stays out of sight for the few frames FM needs to answer what it asked, and then fades in once, whole, by
// frames and not by the clock (Fade). What comes later than Cap fades in where it belongs.
//
// One Look a frame, with what Flow and the page's tables say.
internal sealed class PageReveal
{
    public const float Frame = 0.034f;       // a longer frame counts as this much: FM answers between frames, not in them
    public const float Quiet = 0.03f, QuietNoAnswer = 0.12f;
    public const float Cap = 0.28f, PartCap = 0.36f;
    public const float RealCap = 0.6f;       // by the clock, whatever the frames: FM can take many long ones in a row
    private const float Most = 0.7f;

    public float Age { get; private set; }
    public string Why { get; private set; } = "";
    private readonly int _base;              // FM's open asks before the screen
    private int _peak, _looks, _quietLooks;
    private float _quiet, _real;

    public PageReveal(int calm) { _base = _peak = calm; }

    // dt: the frame's length; active: FM sent or answered something in it; pending: its open asks; tables, full: the
    // screen's tables with rows, those with every row filled; parts: Outlier's parts of the screen still being made
    public bool Look(float dt, bool active, int pending, int tables, int full, int parts)
    {
        // the frame FM opened the screen in is not a wait
        float step = _looks++ == 0 ? 0f : Step(dt);
        Age += step;
        if (_looks > 1 && dt > 0f) _real += dt;
        if (pending > _peak) _peak = pending;
        if (active) { _quiet = 0f; _quietLooks = 0; } else { _quiet += step; _quietLooks++; }
        if (_real >= RealCap) return Say("cap, long frames");
        if (parts > 0) return Age >= PartCap && Say("cap, a part of Outlier's still open");
        if (Age >= Cap) return Say("cap");
        if (_looks < 3 || _quietLooks < 2) return false;
        if (tables > 0 && full * 2 <= tables) return false;
        int asked = _peak - _base;
        bool answered = asked > 0 && _peak - pending >= asked * Most;
        if (answered && _quiet >= Quiet) return Say("filled");
        return _quiet >= QuietNoAnswer && Say("still");
    }

    private bool Say(string why) { Why = why; return true; }

    public static float Step(float dt) => float.IsNaN(dt) || dt <= 0f ? 0f : Math.Min(dt, Frame);

    // How far a fade is: 0 to 1, eased out
    public static float Ease(float t) { t = t < 0f ? 0f : t > 1f ? 1f : t; return 1f - (1f - t) * (1f - t) * (1f - t); }
}
