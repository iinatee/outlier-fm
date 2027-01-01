namespace Outlier;

// How often a list of FM's is given again in our own way. FM brings its list anew with every change of one of its rules, "Change all" once
// for each attribute: what follows a press is the user's doing and no reason to stop (0.56.0: after some presses the attributes stood
// under Conditions again for as long as the page was open). A list that comes anew all the time with nothing pressed is left to FM for a
// while: 2 s, then 10 s, then until the page is opened again. Rules only (GiveAgainTests).
internal sealed class GiveAgain
{
    internal const float After = 1.5f, Span = 5f;
    private static readonly float[] Rests = { 2f, 10f };
    private readonly int _most;
    private int _n, _rests; private float _since = float.NegativeInfinity, _until = float.NegativeInfinity;

    internal GiveAgain(int most) => _most = most;

    internal bool Resting(float now) => now < _until;
    internal string Rest => _rests == 0 ? "" : _rests <= Rests.Length ? $"for {Rests[_rests - 1]:0} s" : "until it is opened again";

    // Once more. pressed: when the user last pressed something, now while it is held. false: too often, and FM's own list stays for a while
    internal bool More(float now, float pressed)
    {
        if (now - pressed <= After) return true;
        if (now - _since > Span) { _since = now; _n = 0; }
        if (++_n <= _most) return true;
        _until = _rests < Rests.Length ? now + Rests[_rests] : float.PositiveInfinity; _rests++; _since = float.NegativeInfinity;
        return false;
    }
}
