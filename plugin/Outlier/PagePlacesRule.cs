using System;
using System.Collections.Generic;

namespace Outlier;

// After 0.55.0 (PagePlaces): when the lists of a page that has come again are put back to where they were left, and when that is over. Free of Unity and FM types, so Outlier.Tests checks it.
//
// One Look a beat. The page's tab first, where it was on another one, and then its lists, before any of it is seen; once it is there they are looked after for a moment, for a list that fills late or
// that is made again as more is read comes at its beginning. Whoever scrolls or presses something has the page from then on.
internal sealed class PagePlacesRule
{
    internal const float Opens = 6f;             // the page is there by then, or it never comes
    internal const float Tab = 0.15f;            // FM makes another tab's part of the page
    internal const float Rest = 0.05f;           // what was put back is laid out and drawn
    internal const float Late = 0.6f;            // a list that isn't long enough by then doesn't keep the page out of sight any longer
    internal const float Stands = 4f, Longest = 12f;      // and by then all is there; for a list still being read (the players of a league) it is waited longer

    private enum Is { Comes, Sets, Watches, Over }
    private Is _at = Is.Comes; private readonly float _from; private float _there, _tab = -1f, _put = -1f; private bool _long;
    internal PagePlacesRule(float from) => _from = from;

    internal bool Through => _at is Is.Watches or Is.Over;      // nothing here keeps the page out of sight
    internal bool Over => _at == Is.Over;
    internal bool All { get; private set; }                     // every list was where it had been before it was seen, for the log

    // there: the page is there, all of it; touched: somebody has scrolled or pressed something since it is to be seen. tab: puts the page's tab. True: it was another one, and FM has more to make.
    // lists: puts the lists. True: all of them are where they were
    internal void Look(float now, bool there, bool touched, Func<bool> tab, Func<bool> lists)
    {
        switch (_at)
        {
            case Is.Comes:
                if (!there) { if (now - _from > Opens) _at = Is.Over; return; }
                _there = now; _at = Is.Sets; if (tab()) { _tab = now; return; }
                goto case Is.Sets;
            case Is.Sets:
                if (_tab >= 0f && now - _tab < Tab) return;
                if (!lists()) _put = -1f; else { if (_put < 0f) _put = now; if (now - _put >= Rest) { All = true; _at = Is.Watches; return; } }
                if (now - _there >= Late) _at = Is.Watches;
                return;
            case Is.Watches:
                if (touched || now - _there >= (_long ? Stands : Longest)) { _at = Is.Over; return; }
                _long = lists();
                return;
        }
    }

    // Two ways a page's lists were left: to the eye the same?
    internal const float Near = 2f;
    internal static bool Same(IReadOnlyList<(string Place, int Number)> a, IReadOnlyList<float> atA, IReadOnlyList<(string Place, int Number)> b, IReadOnlyList<float> atB)
    {
        bool Has(IReadOnlyList<(string, int)> of, IReadOnlyList<float> at, IReadOnlyList<(string, int)> to, IReadOnlyList<float> then)
        {
            for (int i = 0; i < of.Count; i++) { float was = 0f; for (int k = 0; k < to.Count; k++) if (to[k].Equals(of[i])) was = then[k]; if (Math.Abs(at[i] - was) > Near) return false; }
            return true;
        }
        return Has(a, atA, b, atB) && Has(b, atB, a, atA);      // one that isn't named stood at its beginning
    }
    // Is this place the list of that name? (PageLeft.Lists: the names a list stands in, from the inside out)
    internal static bool In(string place, string list) => !string.IsNullOrEmpty(list) && ((place ?? "") + "/").Contains("/" + list + "/", StringComparison.Ordinal);

    // Is what was kept of a page's lists good for this visit? back: FM's Back goes to that very visit. FM opens the fixtures at the next match, and News has other stories, once the game has gone on;
    // and what is new among the messages is at the top
    internal static bool Holds(string page, int then, int today, bool back)
        => page != null && page != "PortalMessagesTool" && (then == today || !page.StartsWith("Calendar", StringComparison.Ordinal) && (back || !page.StartsWith("News", StringComparison.Ordinal)));
}
