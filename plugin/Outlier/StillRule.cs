namespace Outlier;

// How long the rows of Edit Search stand still as they were once FM brings its list anew (EditSearchStill). FM fills every row again then, over some
// frames: what is seen of that is rows that go empty and come back. So they stay as they were until the new ones have their names and say the same
// for two frames running. No Unity types here (StillRuleTests).
internal sealed class StillRule
{
    internal const int Frames = 3, Same = 2;                     // as few as they take: the list, its asks, their answers
    internal const float Longest = 0.35f, InAll = 2.5f;          // after the last list, and in all: FM sends one after the other while a + is held

    private float _first, _last; private int _frames, _same, _all; private string _was;

    internal bool Up { get; private set; }                       // rows are being filled
    internal bool Still { get; private set; }                    // and aren't seen. Not for longer than InAll: then they are, until they are whole once
    internal int Lists { get; private set; }                     // that came while it was up
    internal int Took => _all;                                   // frames in all
    internal bool Whole { get; private set; }                    // it ended because the rows were there, not because it took too long

    // A list came. True: it begins with this one
    internal bool Comes(float now)
    {
        bool begins = !Up;
        if (begins) { Up = Still = true; _first = now; Lists = 0; _all = 0; Whole = false; }
        Lists++; _last = now; _frames = _same = 0; _was = null;
        return begins;
    }

    // Once a frame after that. says: what stands in the rows; named: each has its name. True: it is over
    internal bool Goes(float now, string says, bool named)
    {
        if (!Up) return false;
        _frames++; _all++;
        _same = says == _was ? _same + 1 : 0; _was = says;
        if (_frames < Frames) return false;
        Whole = named && _same >= Same;
        if (!Whole && now - _last < Longest) { if (now - _first >= InAll) Still = false; return false; }
        Up = Still = false;
        return true;
    }

    internal void Ends() => Up = Still = false;

    // Where a list stands after FM brought it anew, which begins at its top: where it stood, or at its end for the one that was just added. room: how
    // far it can go. null: leave it
    internal static float? Place(float stood, bool added, float room, float at)
    {
        float to = added ? room : System.Math.Min(stood, room);
        if (to < 0f) to = 0f;
        return System.Math.Abs(to - at) > 1f ? to : null;
    }
}
