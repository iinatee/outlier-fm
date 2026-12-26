using System;

namespace Outlier;

// After 0.38.1: how the page that is left gives way to the one that is coming (PageStay). Free of Unity and FM types, so Outlier.Tests checks it.
//
// From the moment FM has begun on the next page, the one on the screen gives way: quickly at first and then ever slower, to half of it. So something
// moves at once, and FM's longest frame, in which it fills the page, comes when nothing moves much any more. It is never empty: only when the next
// page is there whole and fades in does this one go, in step with it.
// A page FM closes is gone then. A main screen that stays open under the next page is whole again under it.
internal sealed class PageStayRule
{
    internal enum Is { Off, Gives, Goes, Comes }     // Goes: nothing of it is seen any more, FM may take it. Comes: back again, no other page came

    public const float Least = 0.5f;        // how much of it stays until the next page is there
    public const float Dim = 0.25f;
    public const float Return = 0.12f;
    public const float Wait = 1.5f;         // for FM to have the next page ready
    public const float Hold = 2.2f;         // and for it to be seen, from then on: over the longest hold there is (1.8 s)
    public const float Longest = 3f;        // until FM takes a page away that has given way
    public const float Leaves = 0.35f;      // FM comes for a page as it announces the next, or a little later where it is still making others: or it leaves it open

    public Is At { get; private set; }
    public float Alpha { get; private set; }
    public bool Closes { get; private set; }    // FM closes it for the next one; else it stays open under it
    public bool Wanted { get; private set; }    // FM has come for it
    public string Why { get; private set; } = "";
    private float _from, _t, _since, _low, _gone;
    private bool _here;

    // FM is not to take it away yet
    public bool Keeps => At == Is.Gives;
    public bool Stuck => At == Is.Goes && _gone >= Longest;

    // from: how much of it is seen now (it may have been coming in itself)
    public void Begin(float from, bool closes)
    {
        At = Is.Gives; Alpha = _from = from; Closes = closes; Wanted = false; Why = "";
        _t = _since = _gone = 0; _here = false;
    }

    // Another page is coming in place of the one that was: this one is still what is seen
    public void Next(bool closes)
    {
        if (At == Is.Comes)
        {
            float gone = _from <= 0f ? 0f : (1f - Alpha / _from) / (1f - Least);          // on from where it is, in either direction
            _t = Dim * (1f - (float)Math.Cbrt(1f - Math.Clamp(gone, 0f, 1f)));
            At = Is.Gives;
        }
        Closes = closes || Wanted; _since = 0; _here = false; Why = "";
    }

    // FM comes for it
    public void Asked() { Wanted = Closes = true; if (At == Is.Comes) Go(); }

    public void End() { At = Is.Off; Alpha = _from; }

    // One frame. next: how much of the next page is seen, below 0: FM hasn't announced it yet; gone: it is closed again; pace: how fast (0: at once)
    public void Look(float step, float next, bool gone, float pace)
    {
        if (float.IsNaN(step) || step < 0f) step = 0f;
        switch (At)
        {
            case Is.Gives:
                _t += step;
                float d = pace <= 0f ? 1f : 1f - (1f - Least) * PageReveal.Ease(_t / (Dim * pace));
                _since += step;
                if (gone) { None("the page was closed again"); return; }
                if (next < 0f)
                {
                    if (_since >= Wait) None("the page was not there in time"); else Alpha = _from * d;
                    return;
                }
                if (!_here) { _here = true; _since = 0f; }
                if (Closes && !Wanted)
                {
                    if (_since >= Leaves) { Why = "FM leaves it open"; Back(); } else Alpha = _from * d;
                    return;
                }
                if (next < 1f && _since >= Hold) Why = "the page was not seen in time";
                if (next >= 1f || Why != "") { if (Closes) Go(); else End(); return; }
                Alpha = _from * (Closes ? d * (1f - next) : d + (1f - d) * next);
                return;
            case Is.Goes: _gone += step; return;
            case Is.Comes:
                _t += step;
                float b = pace <= 0f ? 1f : _t / (Return * pace);
                if (b >= 1f) End(); else Alpha = _low + (_from - _low) * PageReveal.Ease(b);
                return;
        }
    }

    // There is no next page
    private void None(string why) { Why = why; if (Wanted) Go(); else Back(); }
    private void Go() { At = Is.Goes; Alpha = 0f; _gone = 0f; }
    private void Back() { At = Is.Comes; _low = Alpha; _t = 0f; }
}
