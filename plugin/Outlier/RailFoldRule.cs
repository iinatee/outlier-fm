namespace Outlier;

// The page list as a strip of icons that opens over the page while the mouse is on it (at 16:9, and where it is picked in Preferences; RailFold.cs; the owner 27 Dec 2026 22:19, "Build
// all as drawn"). When it opens and closes. No game types, so the tests can run it.
internal sealed class RailFoldRule
{
    // Opens: a mouse on its way to somewhere else crosses the strip in less. Closes: one that slips off the edge for a moment keeps it
    internal const float Opens = 0.12f, Closes = 0.2f;
    // How wide the strip and the open list are (navigation.uss)
    internal const float Strip = 44f, List = 196f;

    internal bool Open { get; private set; }
    // Its answer is still to come: the next frame has to be asked too
    internal bool Waits => _in >= 0f || _out >= 0f;
    private float _in = -1f, _out = -1f;

    // over: the mouse is on it. free: nothing else lies there. held: something that belongs to the open list is still going on (a menu, a
    // bookmark that is dragged, a page that is on its way under it). True when it has just opened or closed
    internal bool Look(bool over, bool free, bool held, float now)
    {
        if (over)
        {
            _out = -1f;
            if (Open || !free) { _in = -1f; return false; }
            if (_in < 0f) _in = now;
            if (now - _in < Opens) return false;
            _in = -1f; Open = true; return true;
        }
        _in = -1f;
        if (!Open || held) { _out = -1f; return false; }
        if (_out < 0f) _out = now;
        if (now - _out < Closes) return false;
        _out = -1f; Open = false; return true;
    }

    internal void Shut() { Open = false; _in = _out = -1f; }

    // How far a view that lies over the open list (a large graph: FM draws it above the bar) keeps clear of it
    internal const float Aside = List - Strip;

    // The unread messages on the icon: there is room for two numerals
    internal static string Count(string s) => s.Length > 2 ? "99+" : s;
}
