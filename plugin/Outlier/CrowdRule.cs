namespace Outlier;

// What FM's crowd is to be drawn as (CrowdMatchData.CrowdConfigCache, 27.2.1): follows Graphics Quality, or the choices under Custom
internal readonly record struct CrowdWish(float Share, bool Fine, bool Shaded, bool People, bool Seats, bool Lit);

// FM's CrowdController.OnConfigurationChanged notes the new wish first and then, while it is still building the crowd for the change before, returns: neither
// the marks that say whether people are drawn nor the crowd itself follow (read in FM's code). So Very Low (no people) and at once High again left the
// stands empty until the next change (Nathan 26 Dec 2026: "They disappeared when changing too quickly between options"). This says when FM has to
// build once more for the wish it has noted. No Unity or FM types here.
internal sealed class CrowdRule
{
    internal const float Wait = 0.5f;            // FM begins to build at the end of the frame of a change: give it that chance first
    internal const int Tries = 3;                // for one wish
    private CrowdWish _built, _tried, _seen; private bool _known, _building, _changed; private float _off = -1; private int _tries;

    // Once a frame. people, seats: FM's marks as they stand now. True: have it build again, for this wish
    internal bool Step(CrowdWish wish, bool people, bool seats, bool building, float now)
    {
        bool ended = _building && !building; if (_known && wish != _seen) _changed = true; _seen = wish;
        if (!_known || (building && !_building)) { _known = true; _built = wish; }
        _building = building; if (building || !_changed) { _off = -1; return false; }   // a match whose settings nobody touched is FM's alone
        if (wish == _built && people == wish.People && seats == wish.Seats) { _off = -1; _tries = 0; return false; }
        if (_off < 0) _off = now;
        if (!ended && now - _off < Wait) return false;
        if (wish != _tried) { _tried = wish; _tries = 0; }
        if (_tries >= Tries) return false;
        _tries++; _off = -1; _built = wish; return true;
    }
}
