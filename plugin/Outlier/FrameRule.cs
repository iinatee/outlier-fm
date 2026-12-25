using System;

namespace Outlier;

// After 0.33 (Nathan 25 Dec 2026 18:41 "Can you find a way to heighten the 60fps cap of the game and smoothen transitions further", 18:47 "Add menu
// frame rate options if you can. 60, 120, 144, 180 (same for mid match)"): what a frame rate asks of Unity, and which frames Outlier works in.
// No Unity or FM types here. FrameRate and Beat do it.
internal static class FrameRule
{
    // Unity's two settings for one rate. On a monitor whose own rate is that or a whole multiple of it the pictures go out with the monitor's
    // (VSync 1: with each of its, 2: with every second ...), which is the evenest. Any other rate is timed by Unity. More than the monitor
    // shows is its own rate. FM does the same with its Frame Rate setting (URPQualityManager.TrySetFrameRate, 27.2.1).
    // sync: false where the graphics driver has turned VSync off: everything is timed then, or nothing would hold the game back at all.
    internal static (int VSync, int Target) Plan(int rate, double monitor, bool sync = true)
    {
        if (double.IsNaN(monitor) || monitor < 24) return (0, rate);
        int most = (int)Math.Round(monitor);
        if (rate > most) rate = most;
        if (!sync) return (0, rate);
        if (rate >= monitor * 0.98) return (1, rate);
        int n = (int)Math.Round(monitor / rate);
        return n <= 4 && Math.Abs(monitor / n - rate) < rate * 0.01 ? (n, rate) : (0, rate);
    }

    // Outlier reads, waits and looks about 60 times a second, as it always has: its waits count these beats, and its share of a second stays
    // what it was. With 60 frames a second or fewer each frame is one. In the frames between two beats only what moves goes on.
    internal sealed class Pace
    {
        internal const float Length = 1f / 60f;
        private const float Slow = 0.0135f;      // up to 74 frames a second every frame is a beat
        private float _usual = Length, _due, _took;
        public float Took { get; private set; }  // from the last beat to this one

        // One frame, which took dt seconds; now: something has just been opened, and is looked at in this frame. True: a beat
        public bool Frame(float dt, bool now)
        {
            if (float.IsNaN(dt) || dt < 0) dt = 0;
            _took += dt; _due += dt;
            _usual += (Math.Min(dt, Length) - _usual) * 0.1f;
            if (!now && _usual <= Slow && _due < Length - _usual / 2) return false;
            _due = now || _usual > Slow ? 0 : Math.Min(_due - Length, _usual);
            Took = _took; _took = 0;
            return true;
        }
    }
}
