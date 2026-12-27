using System;

namespace Outlier;

// After 0.38.1: how the page that is left gives way to the one that is coming (PageStay). Free of Unity and FM types, so Outlier.Tests checks it.
//
// After 0.41.0 (PageChange): from the moment FM has begun on the next page, the one on the screen sinks to a part of itself, quickly, and stands still by the time FM's
// long frames come. It is never empty and never two pages at once: in the frame in which the next page is there whole, nothing of this one is seen any more.
// A page FM closes is gone then, and FM may take it in that same frame, for only then it changes the name and the tabs in the bar. A main screen that stays open under the
// next page is whole again under it.
internal sealed class PageStayRule
{
    internal enum Is { Off, Gives, Goes, Comes }     // Goes: nothing of it is seen any more, FM may take it. Comes: back again, no other page came

    public const float Least = PageChange.Low;      // how much of it stays until the next page is there
    public const float Return = 0.12f;
    public const float Wait = 1.5f;         // for FM to have the next page ready
    public const float Hold = 2.2f;         // and for it to be seen, from then on: over the longest hold there is (1.8 s)
    public const float Longest = 3f;        // until FM takes a page away that has given way
    public const float Leaves = 0.35f;      // FM comes for a page as it announces the next, or a little later where it is still making others: or it leaves it open after all

    public Is At { get; private set; }
    public float Alpha { get; private set; }
    public bool Closes { get; private set; }    // FM closes it for the next one; else it stays open under it
    public bool Wanted { get; private set; }    // FM has come for it
    public bool Swapped { get; private set; }   // the next page has taken its place
    public string Why { get; private set; } = "";
    private float _whole, _from, _t, _since, _low, _gone;     // _whole: how much of it was seen to begin with
    private bool _here;

    // FM is not to take it away yet
    public bool Keeps => At == Is.Gives;
    public bool Stuck => At == Is.Goes && _gone >= Longest;

    // from: how much of it is seen now (it may have been coming in itself)
    public void Begin(float from, bool closes)
    {
        At = Is.Gives; Alpha = _from = _whole = from; Closes = closes; Wanted = Swapped = false; Why = "";
        _t = _since = _gone = 0; _here = false;
    }

    // Another page is coming in place of the one that was: this one is still what is seen
    public void Next(bool closes)
    {
        if (At == Is.Comes) { _from = Alpha; _t = 0; At = Is.Gives; }          // on from where it is, in either direction
        Closes = closes || Wanted; _since = 0; _here = false; Why = "";
    }

    // FM comes for it
    public void Asked() { Wanted = Closes = true; if (At == Is.Comes) Go(); }

    public void End() { At = Is.Off; Alpha = _whole; }

    // One frame. next: 1 once the next page is there whole, below 0: FM hasn't announced it yet; gone: it is closed again; pace: how fast (0: at once)
    public void Look(float step, float next, bool gone, float pace)
    {
        if (float.IsNaN(step) || step < 0f) step = 0f;
        switch (At)
        {
            case Is.Gives:
                _t += step; _since += step;
                if (gone) { None("the page was closed again"); return; }
                Alpha = PageChange.Going(_from, _t, pace);
                if (next < 0f) { if (_since >= Wait) None("the page was not there in time"); return; }
                if (!_here) { _here = true; _since = 0f; }
                if (next < 1f && _since < Hold) return;
                if (next < 1f) Why = "the page was not seen in time";
                Swapped = true;
                if (Closes) Go(); else End();
                return;
            case Is.Goes:
                _gone += step;
                if (!Wanted && _gone >= Leaves) { Why = "FM leaves it open"; Back(); }
                return;
            case Is.Comes:
                _t += step;
                float b = pace <= 0f ? 1f : _t / (Return * pace);
                if (b >= 1f) End(); else Alpha = _low + (_whole - _low) * PageReveal.Ease(b);
                return;
        }
    }

    // There is no next page
    private void None(string why) { Why = why; if (Wanted) Go(); else Back(); }
    private void Go() { At = Is.Goes; Alpha = 0f; _gone = 0f; }
    private void Back() { At = Is.Comes; _low = Alpha; _t = 0f; }
}
