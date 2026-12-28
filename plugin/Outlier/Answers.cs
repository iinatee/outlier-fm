using System;
using System.Collections.Generic;

namespace Outlier;

// 0.10.15 (Nathan 22 Dec 2026 18:51: "They need to be instant", "these screens should all be instant"): when the answers a
// page of Outlier's waits for are in, free of Unity and FM types so Outlier.Tests checks it.
//
// FM never answers some asks at all: a figure a player has none of, the club of a free agent, a name a record doesn't have.
// Pages that waited for every answer therefore always waited out their own limit: Finances > Wages 3 s of its 3.2, the
// transfer history 0.9 s of its 1.0 (his 0.10.14 log). FM's core answers in the order it is asked, in bursts a few frames
// apart, so a page is settled
//  * as soon as every ask is in, those of a kind FM has never answered on this page left out (Silent, for the session), or
//  * once some are in and nothing more has come for Quiet seconds and Looks looks, provided the page has what it can't do
//    without (enough), or
//  * at the cap, whatever came.
// A value that comes later is still taken: the page is drawn again with it.
//
// Use: Sent(kind) with each ask, In(kind) with its first answer (null or not), Settled(...) once a frame after the last ask.
internal sealed class Answers
{
    public const float Quiet = 0.07f, Frame = 0.034f;
    public const int Looks = 3;

    private static readonly Dictionary<string, HashSet<string>> SilentOn = new();
    internal static void NewSave() => SilentOn.Clear();        // what FM left unanswered may have been asked about the last save
    private readonly HashSet<string> _silent;
    private readonly List<string> _learned = new();   // those this one added
    private readonly Dictionary<string, (int Sent, int In)> _kinds = new();
    private int _sent, _in, _seen = -1, _looks;
    private float _still, _last = -1f, _from = -1f;

    public Answers(string page)
    {
        if (!SilentOn.TryGetValue(page, out _silent)) SilentOn[page] = _silent = new HashSet<string>();
    }

    public int Asked => _sent;
    public int Got => _in;
    public bool AllIn => _in >= _sent;

    public void Clear()
    {
        _kinds.Clear();
        _sent = _in = _looks = 0; _seen = -1; _still = 0; _last = _from = -1f;
    }

    public void Sent(string kind)
    {
        _sent++;
        var k = _kinds.TryGetValue(kind, out var v) ? v : default;
        _kinds[kind] = (k.Sent + 1, k.In);
        _seen = -1;   // more was asked: the wait starts again
    }

    public void In(string kind)
    {
        _in++;
        var k = _kinds.TryGetValue(kind, out var v) ? v : default;
        _kinds[kind] = (k.Sent, k.In + 1);
        _silent.Remove(kind);
    }

    // enough: the page has all it can't do without. cap: seconds from the first look after the last ask.
    public bool Settled(float now, bool enough, float cap)
    {
        if (_seen != _in)
        {
            if (_seen < 0) _from = now;
            _seen = _in; _looks = 0; _still = 0;
        }
        else
        {
            _looks++;
            // a frame FM was busy in counts as one frame: answers come between frames, not during them
            _still += Math.Min(Math.Max(0, now - _last), Frame);
        }
        _last = now;
        if (AllIn) return true;
        bool expected = true;
        foreach (var kv in _kinds) if (kv.Value.In < kv.Value.Sent && !_silent.Contains(kv.Key)) { expected = false; break; }
        if (expected && enough && _in > 0) return true;
        if (enough && _in > 0 && _looks >= Looks && _still >= Quiet) { Learn(); return true; }
        return now - _from >= cap;
    }

    private void Learn()
    {
        foreach (var kv in _kinds) if (kv.Value.In == 0 && _silent.Add(kv.Key)) _learned.Add(kv.Key);
    }

    // A time FM answered next to nothing (a reading that is not kept): what it left out then is waited for again.
    public void Unlearn()
    {
        foreach (var kind in _learned) _silent.Remove(kind);
        _learned.Clear();
    }

    // Of these kinds: how many were asked, and how many of those FM has not answered once.
    public (int Asked, int Open) Of(IEnumerable<string> kinds)
    {
        int asked = 0, open = 0;
        foreach (var kind in kinds) if (_kinds.TryGetValue(kind, out var v)) { asked++; if (v.In == 0) open++; }
        return (asked, open);
    }

    // The asks still open, for the log: "AverageRating 0 of 67".
    public string Missing()
    {
        var parts = new List<string>();
        foreach (var kv in _kinds) if (kv.Value.In < kv.Value.Sent) parts.Add($"{kv.Key} {kv.Value.In} of {kv.Value.Sent}");
        return parts.Count == 0 ? "none" : string.Join(", ", parts);
    }

    public static void Forget() => SilentOn.Clear();   // tests
}

// The same rule for a part that counts its answers itself: anything that moves when one comes is handed to Look once a frame;
// true once it has stood still for quiet seconds and Answers.Looks looks.
internal sealed class Still
{
    private long _was;
    private int _looks = -1;
    private float _still, _last;

    public void Clear() { _looks = -1; _still = 0; }

    public bool Look(long mark, float now, float quiet = Answers.Quiet)
    {
        if (_looks < 0 || mark != _was) { _was = mark; _looks = 0; _still = 0; }
        else { _looks++; _still += Math.Min(Math.Max(0, now - _last), Answers.Frame); }
        _last = now;
        return _looks >= Answers.Looks && _still >= quiet;
    }
}
