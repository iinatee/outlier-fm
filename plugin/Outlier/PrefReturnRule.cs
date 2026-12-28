namespace Outlier;

// When the page that Preferences took the place of is opened again (PrefReturn). Free of Unity and FM types, so Outlier.Tests checks it
internal sealed class PrefReturnRule
{
    public const float Settled = 0.3f;     // FM's history says which page is open once it is up
    public const float Recent = 0.4f;      // FM may take the page off a moment before Preferences comes
    public const float Gone = 0.2f;        // FM may take Preferences off a moment before the page the player asked for comes
    public const float Coming = 0.9f;      // how long FM has to bring the page back

    public enum Do { Nothing, Return, Again }

    // An entry of FM's history: the page's number, and whether it is one of the main screens
    public readonly record struct Entry(uint Uid, bool Main);

    private float _seen = float.NegativeInfinity, _gone = -1f, _asked = -1f;
    private int _page = -1;                // where in FM's history the page over the main screen stands; -1: none
    private bool _on, _armed, _moved;

    public int Page => _page;
    public bool Open => _on;
    public bool Waits => _on || _gone >= 0f || _asked >= 0f;

    // The page that lies over the main screen, as FM's history has it; -1 for a main screen
    public void Noted(int page) { if (!Waits) _page = page; }
    // Once a frame without Preferences: a page lies over the main screen
    public void Seen(float now) { if (!Waits) _seen = now; }

    public void Opened(float now)
    {
        if (_on) return;
        if (_gone >= 0f) { _gone = -1f; _on = true; return; }            // closed and opened again at once: the same page is still waited for
        _armed = _page >= 0 && now - _seen <= Recent;
        _on = true; _asked = -1f; _moved = false;
    }
    // The player went somewhere else, from Preferences or while the page was coming
    public void Other() { _armed = false; _gone = _asked = -1f; }
    // FM's history moved
    public void Moved() { if (_asked >= 0f) _moved = true; }
    public void Reset() { Other(); _on = _moved = false; _page = -1; _seen = float.NegativeInfinity; }

    // Whether what FM's history stands at once Preferences is gone is only what was left when it closed: the main screen that lay beneath,
    // Preferences itself or the page before it. Anything else is where the player went
    public static bool Left(Entry? now, uint beneath, uint page, uint prefs)
        => now is { } n && (n.Main ? beneath != 0 && n.Uid == beneath : n.Uid != 0 && (n.Uid == page || n.Uid == prefs));

    // FM is about to go to Home because a setting was changed. Not when a page is open: the one over the main screen, or the main screen itself. (Home open below: FM does nothing by itself)
    public static bool Stays(bool changed, string over, string main) => changed && main != "PortalScreen" && (over != "" || main != "");

    // Whether the layer Preferences opens in may be changed now: not while it is up or FM still takes it down
    public const float Down = 1f;
    public static bool MayLay(float lastSeen, float now) => now - lastSeen > Down;

    // Once a frame. shown: Preferences is on the screen; over: a page lies over the main screen
    public Do Frame(bool shown, bool over, float now)
    {
        if (_on)
        {
            if (shown) return Do.Nothing;
            _on = false;
            if (!_armed || over) { Other(); return Do.Nothing; }
            _gone = now;
            return Do.Nothing;
        }
        if (_gone >= 0f)
        {
            if (over) { Other(); return Do.Nothing; }
            if (now - _gone < Gone) return Do.Nothing;
            _gone = -1f; _armed = false; _asked = now; _moved = false;
            return Do.Return;
        }
        if (_asked < 0f) return Do.Nothing;
        if (over) { _asked = -1f; return Do.Nothing; }
        if (now - _asked < Coming) return Do.Nothing;
        _asked = -1f;
        return _moved ? Do.Nothing : Do.Again;                                // FM is on its way there, or the player elsewhere
    }
}
