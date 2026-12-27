namespace Outlier;

// Whether FM's window of saved tactics, opened from the set-up page, was closed by a load (TacticLoaded.cs). FM closes it at once when Load Tactic is
// pressed, and the page stays as it is. How many tactics the club has can't be waited for: with the page open a second time FM did not say that there
// was one more (0.46.0, 27 Dec 2026). No Unity or FM types here, so the tests run it.
internal sealed class TacticLoadedRule
{
    internal const float Press = 3f;        // the window closes within this of the press that loads (FM reads the file first)
    internal const float Settle = 0.3f;     // the page is left this long after the window closed, once FM says there is one more
    internal const float Unsaid = 1f;       // and after this, when FM says nothing: it has the tactic by then
    internal const float Longest = 5f;      // a club without tactics: how long FM has to say that there is one now. The page is never left for none

    private bool _open; private int _had; private float _load = -1f, _gone = -1f;

    internal bool Waits => _open;
    // The window came up; how many tactics there are (-1: not said)
    internal void Opened(int count) { _open = true; _had = count; _load = _gone = -1f; }
    // The window was pressed: on Load Tactic, able to be pressed, or anywhere else
    internal void Pressed(bool load, float now) { if (_open && _gone < 0f) _load = load ? now : -1f; }
    // It went, and by a load
    internal bool ByLoad => _gone >= 0f && _load >= 0f && _gone - _load <= Press;

    // window: it is still there. page: the first step is still open. count, has: what FM says of the club's tactics. True once for each load
    internal bool Loaded(bool window, bool page, int count, bool has, float now)
    {
        if (!_open) return false;
        if (window) { _gone = -1f; return false; }
        if (_gone < 0f) _gone = now;
        float since = now - _gone; bool more = _had >= 0 && count > _had;
        if (since > Longest) { _open = false; return false; }
        if (!page || !(count > 0 || has) || since < (more ? Settle : Unsaid) || !more && !ByLoad) return false;
        _open = false; return true;
    }
}
