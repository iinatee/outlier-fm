using System;

namespace Outlier;

// A press on one of our buttons before FM has made its own for it: it waits for FM's, for a moment, and goes to it then (FmButton.Then). While it waits the page is left as it is, so nothing but
// this asks the button to go on with being made: once a frame it is looked at from here
internal sealed class PressWish<T> where T : class
{
    internal const float For = 1.5f;
    private T _who; private float _at, _looked;
    internal bool Any => _who != null;
    internal bool Is(T who) => who != null && ReferenceEquals(_who, who);
    internal void Make(T who, float now) { _who = who; _at = now; _looked = -1f; }
    internal void Off() => _who = null;
    // Whether a press still waits. up: its button is on the page; look: a step of making it, which takes the press (Off) once FM's is there; lost: it didn't come in time, or never will
    internal bool Waits(float now, Func<T, bool> up, Action<T> look, Action<T> lost)
    {
        if (_who is not { } who) return false;
        if (now - _at is < 0 or >= For || !up(who)) { _who = null; lost(who); return false; }
        if (now == _looked) return true;
        _looked = now; look(who); return _who != null;
    }
}
