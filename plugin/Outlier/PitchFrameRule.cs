namespace Outlier;

// The two frames of a player's picture on the Tactics pitch, in units. No game types: tested in Outlier.Tests.
//
// The round one is the template's own (pitch.py, tactics.py: the same numbers, tests/test_pitch.py). The upright one is for pictures that are
// cut as a card themselves (owner 1 Jan 2027): a square picture, 250 a side, with the card at 37 to 215 across and 14 to 235 down and nothing
// round it. So the picture stands in the frame enlarged and moved, and only the card's part of it shows.
internal static class PitchFrameRule
{
    internal const float Face = 38, Edge = 1.5f, Pencil = -4, PencilUp = 5.5f;
    // the upright frame: as far up as the round one, and its foot behind the box under it (from 31.5 down): no edge and no round corners there
    internal const float Wide = 28.5f, High = 34.5f, Round = 4, PencilBeside = -6, PencilOver = High - Face + PencilUp;
    internal const float Side = 37.5f, Left = (Wide - 2 * Edge - Side) / 2, Top = -2.25f;      // the square picture inside the edge
    internal const float RingInk = 0.75f;
}
