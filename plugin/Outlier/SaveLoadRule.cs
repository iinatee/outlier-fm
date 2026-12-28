using System;
using System.Collections.Generic;

namespace Outlier;

// When what Outlier holds of a save has to go, free of Unity and FM types so Outlier.Tests checks it.
//
// The owner 27 Dec 2026 on 0.45.1, after loading an Arsenal save 11 s after a match with Roda: "Some serious oddities here." (the Continue
// panel showed Roda's week) and "Also odd?" (Home fell back to FM's own page). FM puts up a loading screen as a match ends too, and until then
// every loading screen within 60 s of a match was taken for that one, so a save loaded in that minute cleared nothing. Now:
//  * the match's own is the first one that opens in the moment the match ends (log of 0.45.1: the same millisecond), and only that one
//  * FM's Load Game screen says that a save is coming: the next close is that save's, whatever else is going on
//  * and should no loading screen tell of it, another manager or another team does (Who)
internal sealed class SaveLoadRule
{
    public const float Moment = 1.5f;          // a match's own loading screen opens within this of its end
    public const float Patience = 20f;         // the Load Game screen came and no loading screen closed: cleared all the same
    public const float Forgets = 600f;         // and after this it is no longer waited for

    private float _open = -1f, _asked = -1f, _used = -1000f;
    private bool _ofMatch, _early;
    private readonly Dictionary<string, string> _who = new();

    public bool Asked => _asked >= 0f;
    // A loading screen is up that is not a match's as it begins
    public bool Loading(float now) => _open >= 0f && now - _open < 180f;
    public float OpenedAt => _open;

    // FM's Load Game screen: a save has been picked
    public void Picked(float now) { _asked = now; _early = false; }

    // A match began: what was picked before it came to nothing
    public void Match() { _asked = -1f; }

    public void Opened(float now, bool live, float ended)
    {
        if (live && !Asked || _open >= 0f) return;
        _open = now;
        _ofMatch = !live && now - ended < Moment && _used != ended;
        if (_ofMatch) _used = ended;
    }

    // A loading screen closes. Outside: it isn't a match's as it begins. Why: a save's, so everything goes; null: it isn't
    public (bool Outside, string Why, float From) Closed(float now, bool live)
    {
        float open = _open; bool of = _ofMatch, asked = Asked && now - _asked < Forgets;
        _open = -1f; _ofMatch = false; _asked = -1f;
        bool outside = open >= 0f && (!live || asked);
        string why = asked ? "a save was loaded" : outside && !of ? "FM closed a loading screen" : null;
        if (why != null) _who.Clear();                       // whoever is named next is this save's
        return (outside, why, open >= 0f ? open : now);
    }

    // Once a frame outside a match: the Load Game screen came long ago and FM has told of no loading screen. The close still counts if it comes
    public string Waited(float now)
    {
        if (!Asked) return null;
        if (now - _asked >= Forgets) { _asked = -1f; return null; }
        if (_early || _open >= 0f || now - _asked < Patience) return null;
        _early = true; _who.Clear();
        return "a save was picked and no loading screen closed";
    }

    // Who FM says you are and which team is yours, each time a page opens. Another than before: a new manager, a new job, or a save whose load
    // went by unseen. "": FM doesn't say (between jobs), and the last stands
    public string Who(string what, string said)
    {
        if (string.IsNullOrEmpty(said)) return null;
        bool had = _who.TryGetValue(what, out string was);
        _who[what] = said;
        return had && was != said ? $"another {what} than before" : null;
    }
}
