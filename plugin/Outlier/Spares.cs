using System;
using System.Collections.Generic;

namespace Outlier;

// What is used again because it can never be given back: the functions FM calls when it answers (Probe.cs, Ear). Il2CppInterop makes one of
// FM's functions out of one of ours in two halves, FM's and ours, each holding the other, so neither FM's collector nor .NET's ever lets go
// of it. One was made for every ask: 716,000 in 18 minutes of 0.57.0 (1 Jan 2027, the owner: Continue slower than in 0.56.0), and FM goes
// through everything it holds at every Continue (ContinueManagerModule.ContinueGame ends with GC.Collect, 27.2.1).
//
// FM takes an ask away before it answers it, so one that was called is free. It rests for some seconds all the same: should FM ever call
// one while it rests, then that isn't so, a figure could go to the wrong ask, and none is used again in this session. What becomes of an answer
// that comes later still: Replies. No Unity: tested.
internal sealed class Spares<T> where T : class
{
    internal const double Rest = 5;
    private readonly Queue<(T One, double At)> _rest = new();
    private bool _off;
    public bool Off => _off;
    public int Asked { get; private set; }
    public int Made { get; private set; }

    public T Take(double now, Func<T> make)
    {
        Asked++;
        if (_rest.Count > 0 && now - _rest.Peek().At >= Rest) return _rest.Dequeue().One;
        Made++; return make();
    }

    // FM has no more hold of it
    public void Back(T one, double now) { if (!_off) _rest.Enqueue((one, now)); }

    // FM called one that rests. True the first time
    public bool Stray() { if (_off) return false; _off = true; _rest.Clear(); return true; }
}
