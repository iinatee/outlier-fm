using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// When the figures of a match are asked for (0.21). The owner on 0.20, 24 Dec 2026: "It doesn't actually show any data". FM works a figure out as an
// ask for it is opened and not again while anybody has it open (Fm.Repeated), so on the match page all of them stood as they were at kick-off.
// Here a group of figures goes round: every one asked for, the answers waited for, every one let go, and a pause until the next round, which only
// comes once the match has moved on. A frame does as many as it has time for. No Unity or FM types here (tests: MatchBeatTests.cs).
internal sealed class MatchBeat
{
    internal sealed class Figure
    {
        public string Name = ""; public Action Ask, Let;
        public bool Open, Came, Fresh; public int Dry;                        // Dry: rounds in a row without an answer
        public string Was = "", Is = "";                                      // for the log: before this round and after it
    }
    private enum At { Rest, Asking, Open, Letting }

    internal const float Patience = 0.4f; internal const int Gap = 2, Drys = 3;   // the longest wait for a round's answers; frames between letting go and asking anew; after so many a silent figure isn't waited for
    public float Every, Hidden = 30f;                                         // seconds from round to round while its page is seen, and while it isn't
    public int Rounds, Changes;                                               // Changes: rounds that brought something new
    public readonly List<string> Last = new(), Silent = new(); public int Came;       // the last round: what changed ("Pass 3 > 5"), what gave no answer, how many did
    private readonly List<Figure> _all = new(); private At _at; private int _i, _free; private float _next, _open; private long _mark = long.MinValue; private bool _more;

    // frame: the game's count now, as what these are asked in place of may have been let go in it
    public MatchBeat(float every, int frame = -100) { Every = every; _free = frame; }
    public int Count => _all.Count;
    public bool Resting => _at == At.Rest;

    public Figure Add(string name, Action ask, Action let) { var f = new Figure { Name = name, Ask = ask, Let = let }; _all.Add(f); _more = true; return f; }
    // its page has come up, or something has happened: the next round begins as soon as the match has moved on since the last
    public void Hurry() => _next = 0;
    // whether the last round had an answer to every figure of this name
    public bool Answered(string name) => Rounds > 0 && !Silent.Contains(name);

    // An answer, as words. False: the same as before
    public bool Heard(Figure f, string says)
    {
        f.Came = true; f.Dry = 0;
        if (f.Fresh && f.Is == says) return false;
        f.Is = says; f.Fresh = true; return true;
    }

    // mark: where the match is; frame: the game's count; time: whether this frame has any left. True: a round is over
    public bool Tick(float now, int frame, long mark, bool seen, Func<bool> time)
    {
        if (_at == At.Rest)
        {
            if (_all.Count == 0 || frame < _free + Gap) return false;
            if (Rounds > 0 && !_more && (mark == _mark || now < _next)) return false;
            _at = At.Asking; _i = 0; _mark = mark; _next = now + (seen ? Every : Hidden); _more = false;
            foreach (var f in _all) { f.Came = false; f.Was = f.Is; }
        }
        if (_at == At.Asking)
        {
            do { var f = _all[_i++]; f.Open = true; f.Ask(); } while (_i < _all.Count && time());
            if (_i < _all.Count) return false;
            _at = At.Open; _open = now; return false;
        }
        if (_at == At.Open)
        {
            if (now - _open < Patience && _all.Any(f => f.Open && !f.Came && f.Dry < Drys)) return false;
            _at = At.Letting; _i = 0;
        }
        do { var f = _all[_i++]; if (f.Open) { f.Open = false; f.Let(); } } while (_i < _all.Count && time());
        if (_i < _all.Count) return false;
        _at = At.Rest; _free = frame; Rounds++; Came = 0; Last.Clear(); Silent.Clear();
        foreach (var f in _all) { if (f.Came) Came++; else { Silent.Add(f.Name); f.Dry++; } if (f.Is != f.Was) Last.Add($"{f.Name} {(f.Was == "" ? "-" : f.Was)} > {f.Is}"); }
        if (Last.Count > 0) Changes++;
        return true;
    }

    public void End() { foreach (var f in _all) if (f.Open) { f.Open = false; f.Let(); } _all.Clear(); _at = At.Rest; }
}
