namespace Outlier;

// Whether a tactic was just loaded into the set-up page that is open (TacticLoaded.cs). FM's page stays as it is after a load; what changes is how many
// tactics the club has. No Unity or FM types here, so the tests run it.
internal sealed class TacticLoadedRule
{
    // Nobody can load a tactic this soon after the page opened: what FM says until then is only how many there were
    internal const float Opening = 1f;
    // How long the club has to have the new one before the page is left. Create Tactic also brings one more, and FM leaves the page by itself then
    internal const float Settle = 0.3f;

    private int _had = -1; private float _known = -1f, _more = -1f;

    // What FM says now: how many tactics (-1: not said yet), whether one is being made, and the step of the page (-1: not said). True once for each load
    internal bool Loaded(int count, bool making, int step, float now)
    {
        if (count < 0) return false;
        if (_known < 0f) _known = now;
        // Load Tactic is only in the first step
        if (_had < 0 || count < _had || !making || step != 0 || now - _known < Opening) { _had = count; _more = -1f; return false; }
        if (count > _had) { _had = count; _more = now; }
        if (_more < 0f || now - _more < Settle) return false;
        _more = -1f; return true;
    }
}
