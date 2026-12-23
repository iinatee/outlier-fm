using System;

namespace Outlier;

// 0.12: how high a row of FM's tiles is made so that the rows fill the page (RowFill). Free of Unity and FM types, so that
// Outlier.Tests checks it. FM's tiles stand in square cells of 66 with 16 between them and 12 round them all: as many whole
// rows as go into the page, put in its middle. A page beside the list is 889 high and ten rows are 828: 30 stayed empty over
// the tiles and 30 under them, besides FM's own 12.
internal static class RowFit
{
    public const int Most = 16;                                    // a page FM gives far fewer rows than fit keeps its look
    public const float PageW = 1600f, PageH = 650f;                // smaller than this: a card or a pop-up, not a page

    // cell: FM's height of a cell; gap: between two; around: over and under all rows together; height: of the page
    public static int Cell(int cell, int gap, int around, int rows, float height)
    {
        if (cell <= 0 || rows <= 0 || float.IsNaN(height) || height <= 0f) return cell;
        int free = (int)Math.Floor(height + 0.25f) - High(cell, gap, around, rows);
        return free < rows ? cell : cell + Math.Min(free / rows, Most);
    }

    // A grid that stands alone in a scrolling part of its page (Data Hub > Last Match): its rows are made to fit what is seen of that
    // part, also a little lower than FM's, down to Least, so that the page never scrolls by a hair.
    public const int Least = 58;
    public static int Whole(int cell, int gap, int around, int rows, float height)
    {
        if (cell <= 0 || rows <= 0 || float.IsNaN(height) || height <= 0f) return cell;
        int free = (int)Math.Floor(height + 0.25f) - High(0, gap, around, rows), fit = free / rows;
        return fit < Least ? cell : Math.Min(fit, cell + Most);
    }

    public static int High(int cell, int gap, int around, int rows) => rows * (cell + gap) - gap + around;

    public static bool Page(float width, float height) => width >= PageW && height >= PageH;
}
