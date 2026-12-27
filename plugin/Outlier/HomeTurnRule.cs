using System;

namespace Outlier;

// After 0.37.0: how a page that FM closes gives way to Home under it (HomeTurn). Free of Unity and FM types, so Outlier.Tests checks it.
//
// The page stays on the screen until Home is there whole, at once where Home never went away, and is gone in that frame. Up to 0.41 it faded away over Home for 0.15 s, so
// that both were seen (Nathan 27 Dec 2026: "Remnants of the prior screen flash when transitioning."). Now Home comes up out of the ground as every page does (PageChange).
internal sealed class HomeTurnRule
{
    internal enum Is { Off, Waits, Goes }     // Goes: nothing of it is seen any more, FM may take it away

    public const float Wait = 0.6f;         // for a Home that is being made
    public const float Longest = 3f;        // until FM takes away a page that has given way: it waits for whatever is loading

    public Is At { get; private set; }
    public float Alpha { get; private set; }
    public float Waited { get; private set; }
    public bool Swapped { get; private set; }   // Home has taken its place
    public string Why { get; private set; } = "";
    private float _gone;
    private bool _looked;

    // FM is not to take it away yet
    public bool Keeps => At == Is.Waits;

    // from: how much of the page is seen now (it may be coming in itself)
    public void Begin(float from)
    {
        At = Is.Waits; Alpha = from; Waited = _gone = 0; Why = ""; _looked = Swapped = false;
    }

    public void End() => At = Is.Off;

    // One frame. home: Home is the main screen that is up; whole: and all of it is there to be seen
    public void Look(float dt, bool home, bool whole)
    {
        if (float.IsNaN(dt) || dt < 0f) dt = 0f;
        if (!_looked) { _looked = true; dt = 0f; }        // the frame FM closed it in
        switch (At)
        {
            case Is.Waits:
                Waited += dt;
                if (!home) { Why = "another screen came"; At = Is.Goes; return; }
                if (!whole && Waited < Wait) return;
                Why = whole ? "" : "it was not there in time";
                At = Is.Goes; Alpha = 0f; Swapped = true;
                return;
            case Is.Goes: _gone += dt; return;
        }
    }

    // FM has not taken it: it is given back as it was
    public bool Stuck => At == Is.Goes && _gone >= Longest;
}
