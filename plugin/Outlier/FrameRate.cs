using System;
using UnityEngine;

namespace Outlier;

// After 0.33: how many frames a second FM draws, in its menus and in a match (Preferences > Outlier > Display). What holds FM at 60 is its own
// setting Frame Rate (Preferences, 3D; 60 as it comes), for menus and matches alike, which it hands to Unity when it starts, when its
// graphics settings or the window's size change, and never in between. Outlier hands over its own after it: so FM's has no effect while this is on, and
// there is nothing the two could go back and forth over. FM's saved setting is not touched. [Views] FrameRate = false leaves it all to FM.
internal static class FrameRate
{
    private const float Every = 0.25f, Measured = 2f;
    private static bool _on, _live, _sync = true, _told;
    private static int _rate, _notes, _put, _fromFrame, _fast;
    private static float _next, _from;

    public static void Tick(float now)
    {
        bool live = MatchMode.Live; int rate = Display.Rate(live);
        bool other = live != _live || rate != _rate;
        if (!other && now < _next) return;
        _next = now + Every;
        int v = QualitySettings.vSyncCount, t = Application.targetFrameRate;
        // FM comes first: it sets a rate as it starts, except where its own setting is Automatic
        if (!_on && t <= 0 && now < 30f) return;
        double monitor = Screen.currentResolution.refreshRateRatio.value;
        var (vsync, target) = FrameRule.Plan(rate, monitor, _sync);
        if (v != vsync || t != target)
        {
            if (!_on || !other && _put++ < 6) Note($"FM had set {t} (vsync {v})");
            QualitySettings.vSyncCount = vsync; Application.targetFrameRate = target;
            other = true;
        }
        if (other)
        {
            _on = Beat.On = true; _live = live; _rate = rate; _told = false; _fast = 0;
            Note($"{(live ? "match" : "menus")}: {target} frames a second (chosen {rate}, monitor {monitor:0.#} Hz, vsync {vsync})");
            Again(now);
            return;
        }
        float over = now - _from;
        if (over < Measured) return;
        float got = (Time.frameCount - _fromFrame) / over;
        Again(now);
        if (!_told) { _told = true; Note($"{got:0} frames a second drawn"); }
        // more than there should be, twice in a row: the driver ignores VSync, and nothing holds the game back
        if (vsync == 0 || got < target * 1.25f) { _fast = 0; return; }
        if (++_fast < 2) return;
        _sync = false; _next = 0;
        Note($"{got:0} frames a second drawn in place of {target}: VSync is off in the graphics driver, timed by Unity from now on");
    }

    private static void Again(float now) { _from = now; _fromFrame = Time.frameCount; }
    private static void Note(string s) { if (_notes++ < 40) Out.Line("framerate: " + s); }
}
