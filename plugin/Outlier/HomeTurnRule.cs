using System;

namespace Outlier;

// After 0.37.0: how a page that FM closes gives way to Home under it (HomeTurn). Free of Unity and FM types, so Outlier.Tests checks it.
//
// The page stays on the screen until Home is there whole (at once where Home never went away), then it fades away over it. The fade goes by frames,
// as every fade here does (PageReveal), but a slow frame counts for more and it never lasts longer than Most by the clock: FM often works on
// while it goes back to Home, and a half-transparent page must not hang over it meanwhile.
internal sealed class HomeTurnRule
{
    internal enum Is { Off, Waits, Fades, Goes }     // Goes: nothing of it is seen any more, FM may take it away

    public const float Dur = 0.15f;
    public const float Frame = 0.05f;       // a longer frame counts as this much of the fade
    public const float Most = 0.35f;        // the fade, by the clock
    public const float Wait = 0.6f;         // for a Home that is being made
    public const float Longest = 3f;        // until FM takes away a page that has given way: it waits for whatever is loading

    public Is At { get; private set; }
    public float Alpha { get; private set; }
    public float Waited { get; private set; }
    public float Faded { get; private set; }
    public int Frames { get; private set; }
    public string Why { get; private set; } = "";
    private float _from, _t, _gone;
    private bool _looked;

    // FM is not to take it away yet
    public bool Keeps => At is Is.Waits or Is.Fades;

    // from: how much of the page is seen now (it may be coming in itself)
    public void Begin(float from)
    {
        At = Is.Waits; Alpha = _from = from; Waited = Faded = _t = _gone = 0; Frames = 0; Why = ""; _looked = false;
    }

    public void End() => At = Is.Off;

    // One frame. home: Home is the main screen that is up; whole: and all of it is there to be seen; pace: how fast (0: at once)
    public void Look(float dt, bool home, bool whole, float pace)
    {
        if (float.IsNaN(dt) || dt < 0f) dt = 0f;
        if (!_looked) { _looked = true; dt = 0f; }        // the frame FM closed it in
        switch (At)
        {
            case Is.Waits:
                Waited += dt;
                if (!home) { Why = "another screen came"; Go(Alpha); return; }
                if (!whole && Waited < Wait) return;
                Why = whole ? "" : "Home was not there in time";
                At = Is.Fades;
                if (pace <= 0f) Go(0f);
                return;                                  // the first frame of a fade is where it starts from
            case Is.Fades:                               // whatever comes under it now, it is on its way
                Frames++; Faded += dt; _t += Math.Min(dt, Frame);
                float t = pace <= 0f ? 1f : _t / (Dur * pace);
                if (t >= 1f || Faded >= Most) Go(0f);
                else Alpha = _from * (1f - t) * (1f - t);
                return;
            case Is.Goes: _gone += dt; return;
        }
    }

    private void Go(float alpha) { At = Is.Goes; Alpha = alpha; }

    // FM has not taken it: it is given back as it was
    public bool Stuck => At == Is.Goes && _gone >= Longest;
}
