using System;

namespace Outlier;

// After 0.51.0 (owner 29 Dec 2026, on 0.51: "There must be a way of smoothening those FM freezes."; "It's a noticeable stutter that's only present on fm's own screens and it needs
// to go."): how many of a list's rows FM makes in one frame. Free of Unity and FM types so Outlier.Tests checks it.
//
// FM makes a list's rows in one loop (VirtualisedList.VirtualisationController.BuildView): every row in sight is made, filled and laid out in the frame the page is turned on in, 0.1 to
// 0.2 s of one frame on Squad, Tactics, Squad Planner and the Player Database. The same loop only ever makes what is missing between what stands and what should be in sight: that is how it
// scrolls. So FM is told of a shorter piece first, and of a longer one in each of the next frames, while the page is still out of sight.
internal static class RowRule
{
    public const int First = 2, Most = 12;         // rows a frame: to begin with, and at the most
    public const int Few = 4;                      // a list that is missing no more than this is left alone (a tag, a pair of buttons)
    public const float Aim = 0.020f;               // a frame with new rows takes this long, or a quarter more than an ordinary one
    private const float Slow = 0.034f;

    // End: what FM is told is the end of what is in sight. New: the rows it makes for it. All: that is all of it
    public readonly struct Cut
    {
        public readonly int End, New; public readonly bool All;
        public Cut(int end, int made, bool all) { End = end; New = made; All = all; }
    }

    // start, end: what is in sight; from, to: the rows that stand. FM makes one row more on either side of what is in sight. left: rows there is time for in this frame.
    // going: the list was cut short before. Every row that stands and belongs there is kept, and a list has one row at the least
    public static Cut Of(int start, int end, int from, int to, int left, bool going)
    {
        int first = start > 0 ? start - 1 : 0, last = end + 1;
        if (end <= start) return new Cut(end, 0, true);
        int keepFrom = Math.Max(first, from), keepTo = Math.Min(last, to);
        if (keepTo <= keepFrom) keepFrom = keepTo = first;
        int missing = last - first - (keepTo - keepFrom);
        if (!going && missing <= Few) return new Cut(end, missing, true);
        int before = keepFrom - first;                                            // above what stands: FM makes these whatever the end is
        int reach = Math.Max(keepTo + Math.Max(0, left - before), first + 1);
        if (reach >= last) return new Cut(end, missing, true);
        int tell = Math.Max(reach - 1, start);
        return new Cut(tell, before + Math.Max(0, tell + 1 - keepTo), false);
    }

    // The rows FM keeps ready out of sight, half a list's height, from the moment the mouse is first on it: all at once, in that frame. Only these are missing, and more than a few of them:
    // how many there are to make. 0: FM is left alone. last: the end with those rows; from, to: what stands. Only for a list that stands at its top, as one does on a page just opened: further
    // down FM has worked out where the first of the rows above goes before it is asked for them, and with fewer of them all would stand in the wrong place
    public static int Ahead(int start, int end, int last, int from, int to)
    {
        if (start > 0 || from > 0 || to < Math.Min(last, end + 1)) return 0;      // the last: something in sight is missing
        return last - to > Few ? last - to : 0;
    }

    // How many rows the next frame has time for, by how long the frames with new rows took
    public sealed class Pace
    {
        public int Rows { get; private set; } = First;
        public float Row { get; private set; } = 0.005f;                          // what a row costs with its style, layout and words, in seconds
        public float Usual { get; private set; } = 1f / 60;                       // a frame without any

        public void Begin(int rows) => Rows = Math.Clamp(rows, 1, Most);

        // dt: the frame's length; made: the rows made in it; ours: nothing else of FM's went on in it
        public void Frame(float dt, int made, bool ours)
        {
            if (float.IsNaN(dt) || dt <= 0f) return;
            if (made <= 0) { if (dt < Slow) Usual += (dt - Usual) * 0.1f; return; }
            if (!ours) return;
            if (dt <= Usual * 1.15f) { Rows = Math.Min(Most, Math.Max(Rows, made * 2)); return; }      // no longer than any other: there is room for more
            float rest = Usual * 0.5f, cost = Math.Max(0.0002f, (dt - rest) / made);
            Row += (cost - Row) * 0.5f;
            Rows = Math.Clamp((int)((Math.Max(Aim, Usual * 1.25f) - rest) / Row), 1, Most);
        }
    }
}
