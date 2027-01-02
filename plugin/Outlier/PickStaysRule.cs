namespace Outlier;

// A right click on a player's Pkd box on Tactics (PickStays): when the rows stay as they are, and until when. No game types: tested in Outlier.Tests.
internal static class PickStaysRule
{
    internal const float Answers = 2f;           // seconds FM has to change something after the order; later changes aren't of it
    internal const float Leaves = 0.25f;         // the mouse is off the table for so long: it didn't just slip over its edge

    // Is this change in what a list is sorted by one that waits? Only in the list under the mouse, and only where FM has sorted it to the end: in the middle of sorting, each row's first value is needed
    internal static bool Waits(float sinceOrder, bool underMouse, int sorted, int rows) => sinceOrder >= 0 && sinceOrder <= Answers && underMouse && Whole(sorted, rows);
    internal static bool Whole(int sorted, int rows) => rows > 0 && sorted == rows;

    // May FM sort it now? Never under a mouse button that is held: a row may be on its way to the pitch. other: something else was changed (a swap, Undo, Quick Pick), and that is to be seen
    internal static bool Sorts(float off, bool held, bool other) => !held && (other || off >= Leaves);
}
