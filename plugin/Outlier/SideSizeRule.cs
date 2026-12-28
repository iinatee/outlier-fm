using System;

namespace Outlier;

// The whole page list at 16:9 (SideSize.cs): how much smaller everything is drawn. FM's pages need 20 columns of tiles, 1,649 units, beside the list's 196;
// a 16:9 screen has 1,680 at FM's largest size, more at its smaller ones. No game types, so the tests can run it.
internal sealed class SideSizeRule
{
    internal const float Page = 1650f, Need = RailFoldRule.List + Page;
    internal const float Wait = 0.4f;           // FM lays all of it out anew before the width is read again
    internal const float Most = 1.2f;           // smaller than this isn't read any more
    private const int Tries = 3, Rounds = 6;    // FM sets its own size again after a change of its settings or of the window: from the start then, a few times

    private const float Long = 5f; private const int Looks = 30;     // what was asked for stands and the width is still the old one: so long, and so many looks, is waited

    internal bool Failed { get; private set; }
    private int _tries, _rounds, _looks; private float _at = -1f, _from = -1f, _since = -1f;     // _from: the width it was asked at last; _since: that width is still read since

    // How many times wider the screen is to be, in units; 0: nothing to do now. stands: what was asked for last is still set. While a save loads, one frame can
    // take longer than Wait: the width was read before anything was laid out anew, and all of it was made smaller twice (28 Dec 2026, at every load)
    internal float Look(bool whole, float width, float now, bool stands = false)
    {
        if (!whole || Failed || !(width > 100f)) return 0f;
        if (width >= Need - 0.5f) { _tries = 0; return 0f; }
        if (_at >= 0f && now - _at < Wait) return 0f;
        if (stands && Math.Abs(width - _from) < 1f)
        {
            if (_since < 0f) _since = now;
            if (++_looks >= Looks && now - _since >= Long) Failed = true;
            return 0f;
        }
        float k = (Need + 0.5f) / width;
        if (k > Most || _tries >= Tries || _tries == 0 && _rounds >= Rounds) { Failed = true; return 0f; }
        if (_tries++ == 0) _rounds++;
        _at = now; _from = width; _looks = 0; _since = -1f; return k;
    }

    internal void Again() { Failed = false; _tries = _rounds = _looks = 0; _at = _since = -1f; }        // _from stays: what it was asked at last is still so
}
