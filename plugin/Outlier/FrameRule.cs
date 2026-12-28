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

    // The clock everything that moves goes by. The time of day read when Outlier's turn comes is early or late by whatever FM did before it in that
    // frame, and after some hours no finer than 1 or 2 ms: at 180 frames a second, 5.6 ms each, the steps came out uneven. And a frame in which FM builds
    // a pop-up takes 100 ms, a fade's whole length: what moved behind it jumped. This one goes on by each frame's own length, and by no more
    // than two frames of 60 a second for a long one.
    internal sealed class Clock
    {
        internal const float Longest = 1f / 30f;
        public double At { get; private set; }
        public float Step { get; private set; }      // of this frame
        public void Frame(float dt) { Step = float.IsNaN(dt) || dt <= 0 ? 0 : Math.Min(dt, Longest); At += Step; }
    }

    // How evenly one movement went: a frame is long where it took more than twice the movement's shortest and could be seen (12 ms)
    internal sealed class Even
    {
        public bool On { get; private set; }
        public int Frames { get; private set; }
        public int Long { get; private set; }
        public float Took { get; private set; }
        public float Worst { get; private set; }
        public double Own { get; private set; }      // Outlier's own work in the longest
        private float _least;
        public bool Uneven => Long > 0;

        // dt: how long the frame before this one took, own: Outlier's work in it. True: it is the longest so far
        public bool Frame(bool moves, float dt, double own)
        {
            if (!On) { if (moves) { On = true; Frames = Long = 0; Took = Worst = 0; Own = 0; _least = float.MaxValue; } return false; }      // the frame before the first step is not part of it
            On = moves; Frames++; Took += dt; _least = Math.Min(_least, dt);
            if (dt > 0.012f && dt > 2 * _least) Long++;
            if (dt <= Worst) return false;
            Worst = dt; Own = own; return true;
        }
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
