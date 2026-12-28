using System.Collections.Generic;

namespace Outlier;

// When FM's message list on Home goes to its newest message, and which of the lists there it is (HomeMail). Free of Unity and FM types, so Outlier.Tests checks it
internal sealed class HomeMailRule
{
    public const float Stands = 1.5f;      // the newest has been in sight for so long: done
    public const float Slack = 2f;         // so far down still counts as the top
    public const int Most = 6;             // FM may put the list back where it was, but not for ever

    internal enum Ending { None, Top, Hand, Tired }

    private bool _due, _own, _was, _looked;
    private float _top = -1f;
    private int _puts;

    public bool Due => _due;
    public int Puts => _puts;
    public Ending End { get; private set; }          // how the last one ended: the newest on top, left to the user, or given up

    // The list among the scroll views of the tile, in the order they stand in the tree. messages: it belongs to FM's message list itself, not to a list inside a row. -1: none
    public static int Pick(IReadOnlyList<(bool messages, bool shown)> views)
    {
        for (int i = 0; i < views.Count; i++) if (views[i].messages && views[i].shown) return i;
        return -1;
    }

    // More unread messages than before
    public void Came() { _due = true; _looked = false; _top = -1f; _puts = 0; End = Ending.None; }
    // The user has scrolled the list, or pressed in it: from now on it stays where they have it, until they leave Home or the game goes on
    public void Hand() => _own = true;
    public void Reset() { _due = _own = _was = _looked = false; _top = -1f; _puts = 0; End = Ending.None; }

    // seen: Home is what is on the screen; days: the game goes on; down: how far down the list stands, less than 0 where it isn't there. True: to the top with it
    public bool Look(bool seen, bool days, float down, float now)
    {
        if (days || seen && !_was) _own = false;
        _was = seen;
        if (!_due || down < 0f) return false;
        if (_own) return Ends(Ending.Hand);
        if (seen && !days && !_looked) { _looked = true; _puts = 0; }          // what FM did while nobody looked doesn't count
        if (down > Slack)
        {
            _top = -1f;
            if (_puts >= Most) return !seen || days ? false : Ends(Ending.Tired);
            _puts++;
            return true;
        }
        if (!seen || days) return false;             // not looked at yet
        if (_top < 0f) _top = now; else if (now - _top >= Stands) Ends(Ending.Top);
        return false;
    }
    private bool Ends(Ending how) { _due = false; End = how; return false; }
}
