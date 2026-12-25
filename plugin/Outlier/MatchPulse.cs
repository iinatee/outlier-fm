using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;
using UnityEngine;

namespace Outlier;

// A group of a match's figures, asked for round after round while the match goes on (0.21; when: MatchBeat.cs). What never changes in a match (names,
// numbers, shirts, colours) stays with ClubAsk, which asks once. A figure given here must not be held open by a ClubAsk as well: FM would go on
// giving both the old one. Log: "<part>: <name>, round 3 at 12:27: 41 of 242 new, ...".
internal sealed class Pulse
{
    // FM hands an ask back to its callback, and collects those hardly ever: they are used again, the one that has rested longest first
    private static readonly Queue<Fm.Repeated> Spare = new();

    private readonly string _part, _name; private readonly MatchBeat _beat; private readonly List<Fm.Repeated> _asks = new(); private bool _over;
    private long _spent; private float _saidAt; private int _notes;
    public ClubAsk.Place At; public int Version;                              // Version: up by one with every round that brought something new

    public Pulse(string part, string name, float every, ClubAsk.Place at) { _part = part; _name = name; _beat = new MatchBeat(every, Time.frameCount); At = at; }
    public int Rounds => _beat.Rounds;
    public int Count => _beat.Count;
    public void Hurry() => _beat.Hurry();
    public bool Answered(string name) => _beat.Answered(name);

    // read: FM's answer as words, null where it says nothing; sink: only when it is another one than before
    private void Add(TypedValue from, string path, Func<TypedValue, string> read, Action<TypedValue> sink, ClubAsk.Place at)
    {
        if (from == null || _over) return;
        at ??= At; Fm.Repeated ask = null; MatchBeat.Figure f = null;
        void Came(TypedValue v) { if (_over || v == null || read(v) is not { } says) return; if (_beat.Heard(f, says)) sink(v); GC.KeepAlive(at); }
        f = _beat.Add(path, () =>
        {
            if (ask == null) { if (Spare.Count > 400) ask = Spare.Dequeue(); else ask = new Fm.Repeated(null); ask.Sink = Came; _asks.Add(ask); }
            ask.Ask(from, path, at.Key);
        }, () => ask?.Let());
    }

    public void Num(TypedValue from, string path, Action<double> sink, ClubAsk.Place at = null) =>
        Add(from, path, v => ClubAsk.Number(v) is var d && double.IsNaN(d) ? null : d.ToString("0.###", Sheet.Inv), v => sink(ClubAsk.Number(v)), at);
    // As a number where it is one, else as words
    public void Any(TypedValue from, string path, Action<TypedValue> sink, ClubAsk.Place at = null) =>
        Add(from, path, v => ClubAsk.Number(v) is var d && !double.IsNaN(d) ? d.ToString("0.###", Sheet.Inv) : ClubAsk.Str(v) is { Length: > 0 } x ? x : null, sink, at);
    public void Yes(TypedValue from, string path, Action<bool> sink, ClubAsk.Place at = null) =>
        Add(from, path, v => ClubAsk.Yes(v) ? "yes" : "no", v => sink(ClubAsk.Yes(v)), at);
    public void Text(TypedValue from, string path, Action<string> sink, ClubAsk.Place at = null) =>
        Add(from, path, v => ClubRead.Said(ClubAsk.Str(v)), v => sink(ClubRead.Said(ClubAsk.Str(v))), at);
    // One of FM's records (a player): another one is another number
    public void Record(TypedValue from, string path, Action<TypedValue> sink, ClubAsk.Place at = null) =>
        Add(from, path, v => ClubAsk.Record(v) is { Kind: >= 0 } r ? $"{r.Kind}/{r.No}" : null, sink, at);
    // A list: whether it is another one is for the caller to say (FM makes a new one each time)
    public void List(TypedValue from, string path, Action<List<TypedValue>> sink, ClubAsk.Place at = null, int most = 200)
    {
        List<TypedValue> was = null; int turn = 0;
        Add(from, path, v =>
        {
            if (Read(v, most) is not { } l) return null;
            if (was == null || !MatchNow.Same(l, was)) { was = l; turn++; }
            return $"{l.Count} (list {turn})";
        }, _ => sink(was), at);
    }
    private static List<TypedValue> Read(TypedValue v, int most)
    {
        var l = Fm.AsList(v); if (l == null) return null;
        var o = new List<TypedValue>(); for (int i = 0, n = Math.Min(Fm.N(l), most); i < n; i++) if (Fm.AsTyped(l[i]) is { } t) o.Add(Fm.Rewrap(t) ?? t);      // our own of each: FM takes its values back once the ask is let go
        return o;
    }

    // Quick: also as soon as something has been pressed on Tactics or a page like it (Match.Stirs), where the match may be standing still
    public bool Quick = true, Silent; private int _stirs = -1;                 // Silent: no lines in the log
    public void Tick(float now, long until, MatchNow.Match m, bool seen)
    {
        if (Quick && m.Stirs != _stirs) { _stirs = m.Stirs; _beat.Hurry(); }
        Tick(now, until, m.Step, m.Clock, seen);
    }

    // clock: where the match is, in words; mark: the same as a number. until: the Stopwatch time to stop by
    public void Tick(float now, long until, long mark, string clock, bool seen)
    {
        if (_over || _beat.Count == 0) return;
        long from = Stopwatch.GetTimestamp();
        bool round = _beat.Tick(now, Time.frameCount, mark, seen, () => Stopwatch.GetTimestamp() < until);
        _spent += Stopwatch.GetTimestamp() - from;
        if (!round) return;
        if (_beat.Last.Count > 0) Version++;
        // the first rounds, those that say it moves, then one now and then
        if (!Silent && (_notes < 6 || now - _saidAt > 120f))
        {
            _notes++; _saidAt = now;
            Out.Line($"{_part}: {_name}, round {_beat.Rounds} at {clock}: {_beat.Last.Count} of {_beat.Count} new{(_beat.Silent.Count > 0 ? $", {_beat.Silent.Count} without an answer ({string.Join(", ", _beat.Silent.Distinct().Take(6))})" : "")}, {_spent * 1000.0 / Stopwatch.Frequency:0.0} ms{(_beat.Last.Count > 0 ? ": " + string.Join(", ", _beat.Last.Take(6)) : "")}");
        }
        _spent = 0;
    }

    public void End()
    {
        if (_over) return;
        _over = true; _beat.End();
        foreach (var a in _asks) { a.Sink = null; Spare.Enqueue(a); }
        _asks.Clear();
    }
}
