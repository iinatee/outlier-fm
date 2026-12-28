using System;
using System.Collections.Generic;

namespace Outlier;

// 0.7.78 (code sweep 18 Dec): a decision about an FM element, kept by the element's address. IL2CPP's collector hands
// a freed address to the next object of that size, so a new chart could be taken for an old one Outlier had turned
// down, and FM's graph left showing. An entry here keeps its element alive (no other object can have its address
// meanwhile) for at most maxAge seconds (swept by time, so an element whose screen has gone is let go even if it is
// never asked about again), after which the element is looked at afresh; a full map drops its oldest.
internal sealed class Held<T>
{
    private readonly Dictionary<IntPtr, (object El, T V, float At)> _m = new();
    private readonly float _maxAge;
    private readonly int _cap;
    private float _sweptAt;

    public Held(float maxAge, int cap) { _maxAge = maxAge; _cap = cap; }

    public int Count => _m.Count;

    // Entries past their age go, looked for at most twice per maxAge (no calls into the game: a few microseconds)
    public void Sweep(float now)
    {
        if (now - _sweptAt < _maxAge * 0.5f || _m.Count == 0) return;
        _sweptAt = now;
        List<IntPtr> old = null;
        foreach (var kv in _m) if (now - kv.Value.At >= _maxAge) (old ??= new()).Add(kv.Key);
        if (old != null) foreach (var k in old) _m.Remove(k);
    }

    public bool TryGet(IntPtr key, float now, out T v)
    {
        Sweep(now);
        if (_m.TryGetValue(key, out var e))
        {
            if (now - e.At < _maxAge) { v = e.V; return true; }
            _m.Remove(key);
        }
        v = default;
        return false;
    }

    public bool Contains(IntPtr key, float now) => TryGet(key, now, out _);

    public void Set(IntPtr key, object el, T v, float now)
    {
        Sweep(now);
        if (_m.Count >= _cap && !_m.ContainsKey(key)) Prune(now);
        _m[key] = (el, v, now);
    }

    public void Clear() => _m.Clear();

    private void Prune(float now)
    {
        var old = new List<IntPtr>();
        foreach (var kv in _m) if (now - kv.Value.At >= _maxAge) old.Add(kv.Key);
        foreach (var k in old) _m.Remove(k);
        if (_m.Count < _cap) return;
        // still full: the oldest half goes
        var byAge = new List<(IntPtr K, float At)>();
        foreach (var kv in _m) byAge.Add((kv.Key, kv.Value.At));
        byAge.Sort((a, b) => a.At.CompareTo(b.At));
        for (int i = 0; i < byAge.Count / 2; i++) _m.Remove(byAge[i].K);
    }
}
