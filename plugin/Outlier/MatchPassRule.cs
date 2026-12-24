namespace Outlier;

// From the match page to Set Pieces, Penalties or Opposition Instructions (Nathan 24 Dec 2026 18:44 on 0.23.0: "Transitioning to set pieces, penalties and opposition is
// buggy. The live match panel holds for a bit."). FM has their buttons only once Tactics is open, so Tactics is opened first; that is nobody's to see. Causes in
// 0.23.0: the match page went the moment FM made Tactics, a third of a second before anything of Outlier's stood in its place, and FM's own live pitch, which
// lies in the match page and isn't a part of it, was forgotten and stood there alone; the button was looked for ten times a second only; all of our Tactics page
// was drawn on the way. No Unity or FM types here.
//
//  * One press at a time, the next as soon as FM can take it; again where FM lost one; given up after a while, and Tactics is what he gets.
//  * Any other of those pages that comes ends it: he pressed something else.
internal sealed class MatchPass
{
    internal enum Do { Nothing, Tactics, Page, There, Lost }
    internal const float Again = 0.8f, Give = 4f, Stands = 2f;
    private float _from, _way = -1, _page = -1, _came = -1; private int _ways, _pages;
    public bool On { get; private set; }
    public float From => _from;
    public int Presses => _ways + _pages;

    public void Start(float now) { On = true; _from = now; _way = _page = _came = -1; _ways = _pages = 0; }
    public void End() => On = false;
    // FM has opened one of its pages over the match
    public void Came(bool tactics, float now) { if (On && !tactics && _came < 0) _came = now; }

    // way: FM's button for Tactics can be pressed; page: that of the page he wants; stands: what he sees now isn't the match page any more
    public Do Look(float now, bool way, bool page, bool stands)
    {
        if (!On) return Do.Nothing;
        if (_came >= 0) { if (!stands && now - _came < Stands) return Do.Nothing; On = false; return Do.There; }
        if (now - _from > Give) { On = false; return Do.Lost; }
        if (page) { if (_pages > 0 && (now - _page < Again || _pages > 2)) return Do.Nothing; _pages++; _page = now; return Do.Page; }
        if (way) { if (_ways > 0 && (now - _way < Again || _ways > 2)) return Do.Nothing; _ways++; _way = now; return Do.Tactics; }
        return Do.Nothing;
    }
}

// Whether the match page is out of sight
internal static class MatchCover
{
    internal const float Between = 1f;
    // ours: a page of Outlier's lies over it; fms: one of FM's own does, and veiled: it is held out of sight till it is ready; tab: he has pressed another of the
    // pages in FM's bar, and how long ago what lay there went. The match page isn't shown for that moment
    internal static bool Hides(bool was, bool ours, bool fms, bool veiled, bool tab, float gone) => ours || fms && !veiled || was && tab && gone < Between;
}
