using System;

namespace Outlier;

// Sums for the lower end of the page list (Rail.cs): how high the bookmarks are and how many of the last pages fit under them.
// No game types, so the tests can run it.
internal static class RailRoom
{
    // The height the bookmarks' rows need. FM only makes the rows in view, so their count is all of them only while they
    // fit; past that the list's own scroll height tells (it never says less than the view, so it can't be asked first).
    public static float Rows(int inView, float scroll, float view, float row) => scroll > view + 1f ? scroll : inView * row;

    // room: what the main pages leave; want: the bookmarks with their heading. Own: they take just what they need and `Free` is
    // left under them; otherwise they fill the room (and scroll if they must), with nothing under them.
    public static (bool Own, float Free) Share(float room, float want, float title, float row)
    {
        float free = room - want;
        return want >= 0f && free >= title + 2f * row ? (true, free) : (false, 0f);
    }

    public static int Recent(float free, float title, float row, int most) => free <= 0f ? 0 : Math.Max(0, Math.Min(most, (int)((free - title) / row)));
}
