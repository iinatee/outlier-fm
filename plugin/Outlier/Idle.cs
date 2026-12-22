using System.Diagnostics;
using UnityEngine;

namespace Outlier;

// 0.8.0 (WTS idea 2, "idle-time prewarm on a frame budget"): one budget per frame for Outlier's background reads (the
// league read and the squad read), instead of up to 2 ms each in the same frame (4 ms at worst).
//
// A frame is idle when FM's last frame was under 50 ms (FM isn't straining: not a screen being built, not a busy
// moment). An idle frame gives the reads BudgetMs between them; the first reader of the frame takes what it needs and
// the second gets the rest. A busy frame gives nothing, so the reads wait for the next idle one. So that a slow PC,
// where every frame is long, never stalls them, a read is let through at least every MaxGap seconds anyway.
// Each read still sends at least one player when it is let through (as before): its asks can't be split.
//
// What already pauses the reads stays as it was: Calm (FM filling a screen, the Continue card up) and MatchMode (no
// game-world work during a match). Readers keep their own clocks running only while they are let through: a read held
// here moves its deadline on, as it does for Calm.
internal static class Idle
{
    public const double BudgetMs = 1.0;
    public const double FirstMs = 2.0;   // 0.10.14: the first league read after a save loads, for which every rating and percentile waits
    private const float BusyFrame = 0.05f, MaxGap = 0.5f;
    private static long _frameEnd;       // Stopwatch time the frame's budget runs out (0: no budget this frame)
    private static bool _open, _calm, _forcedThis;
    private static float _lastGrant = -100f;
    private static int _busyFrames, _idleFrames, _forced, _notes;
    private static float _sumAt;

    // Start of Outlier's frame (Probe.Tick).
    public static void BeginFrame(float now)
    {
        _frameEnd = 0;
        _forcedThis = false;
        _calm = Time.unscaledDeltaTime < BusyFrame;
        _open = _calm || now - _lastGrant > MaxGap;
        if (_calm) _idleFrames++; else _busyFrames++;
        Summary(now);
    }

    // A background read wants to send FM more this frame. True with the Stopwatch time to stop by (the frame's budget
    // left), or false: wait for another frame. The first ask of a frame starts the budget's clock.
    public static bool Take(float now, out long until, double ms = BudgetMs)
    {
        until = 0;
        if (!_open) return false;
        long t = Stopwatch.GetTimestamp();
        if (_frameEnd == 0) _frameEnd = t + (long)(Stopwatch.Frequency * ms / 1000.0);
        else if (t >= _frameEnd) return false;   // the first reader used the frame's budget
        until = _frameEnd;
        _lastGrant = now;
        if (!_calm && !_forcedThis) { _forcedThis = true; _forced++; }
        return true;
    }

    // 0.10.15: the asks of a part of Outlier's that is on screen and waited for, sent at once: the Stopwatch time to stop by.
    // Not held back while FM is busy (a screen it opens is exactly when they are wanted), and beside the reads' budget.
    public const double PageMs = 6.0;
    public static long ForPage(double ms = PageMs) => Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * ms / 1000.0);

    // One line a few times a session: how many frames were idle (their share tells whether the budget is ever starved).
    private static void Summary(float now)
    {
        if (_sumAt == 0) _sumAt = now + 300f;
        if (now < _sumAt || _notes >= 4) return;
        _sumAt = now + 600f;
        _notes++;
        int all = _busyFrames + _idleFrames;
        if (all == 0) return;
        Out.Line($"idle: {_idleFrames * 100 / all}% of {all} frames idle (background reads up to {BudgetMs:0.0} ms a frame, the first league read {FirstMs:0.0}); {_busyFrames} busy frames, {_forced} of them let a read through (none for {MaxGap:0.0} s before)");
    }
}
