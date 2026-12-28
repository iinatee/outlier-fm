using System;

namespace Outlier;

// After 0.38.1: how the page that is left gives way to the one that is coming (PageStay). Free of Unity and FM types, so Outlier.Tests checks it.
//
// It stays as it is until the next page is there whole, and nothing of it is seen any more in that frame: the screen is never empty, there are never two pages at once, and
// (after 0.42.0, the owner 27 Dec 2026: "I don't think pages need to dim.") neither is ever less bright than it is. A page FM closes is gone then, and FM may take it in that same
// frame, for only then it changes the name and the tabs in the bar. A main screen that stays open under the next page is simply let go of.
internal sealed class PageStayRule
{
    internal enum Is { Off, Gives, Goes }     // Goes: nothing of it is seen any more, FM may take it

    public const float Wait = 1.5f;         // for FM to have the next page ready
    public const float Hold = 2.2f;         // and for it to be seen, from then on: over the longest hold there is (1.8 s)
    public const float Longest = 3f;        // until FM takes a page away that has given way
    public const float Leaves = 0.35f;      // FM comes for a page as it announces the next, or a little later where it is still making others: or it leaves it open after all

    public Is At { get; private set; }
    public float Alpha { get; private set; }
    public bool Closes { get; private set; }    // FM closes it for the next one; else it stays open under it
    public bool Wanted { get; private set; }    // FM has come for it
    public string Why { get; private set; } = "";
    private float _whole, _since, _gone;     // _whole: how much of it was seen to begin with
    private bool _here;

    // FM is not to take it away yet
    public bool Keeps => At == Is.Gives;
    public bool Stuck => At == Is.Goes && _gone >= Longest;

    // from: how much of it is seen now (it may have been coming in itself)
    public void Begin(float from, bool closes)
    {
        At = Is.Gives; Alpha = _whole = from; Closes = closes; Wanted = false; Why = "";
        _since = _gone = 0; _here = false;
    }

    // Another page is coming in place of the one that was: this one is still what is seen
    public void Next(bool closes)
    {
        Closes = closes || Wanted; _since = 0; _here = false; Why = "";
    }

    // FM comes for it
    public void Asked() => Wanted = Closes = true;

    public void End() { At = Is.Off; Alpha = _whole; }

    // One frame. next: 1 once the next page is there whole, below 0: FM hasn't announced it yet; gone: it is closed again
    public void Look(float step, float next, bool gone)
    {
        if (float.IsNaN(step) || step < 0f) step = 0f;
        switch (At)
        {
            case Is.Gives:
                _since += step;
                if (gone) { None("the page was closed again"); return; }
                if (next < 0f) { if (_since >= Wait) None("the page was not there in time"); return; }
                if (!_here) { _here = true; _since = 0f; }
                if (next < 1f && _since < Hold) return;
                if (next < 1f) Why = "the page was not seen in time";
                if (Closes) Go(); else End();
                return;
            case Is.Goes:
                _gone += step;
                if (!Wanted && _gone >= Leaves) { Why = "FM leaves it open"; End(); }
                return;
        }
    }

    // There is no next page
    private void None(string why) { Why = why; if (Wanted) Go(); else End(); }
    private void Go() { At = Is.Goes; Alpha = 0f; _gone = 0f; }
}
