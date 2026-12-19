using System;

namespace Outlier;

// How the staff box ("AGAINST THE LEAGUE", Staff.cs) fills its room, 0.7.84 (F11). The strip rows grow from 28 to 64
// units; under them, where it leaves less of the box empty, the club-by-club table goes in, 1 to 3 columns, its entries
// growing from 19 to 30 units. Second review: with fixed 19-unit entries and only columns of 240 or more, recruitment
// and medical left 30-60% of a narrow box empty (and some of a wide one). Now a column may be 200 units narrow (its bar
// left out under 250; over that the bar takes the column's spare width, so a wide column is a ranked bar chart rather
// than a stretched list), the entries take up what the rows leave, and where the whole league does not fit, the top of
// it does (ours always shown). Pure C#, so it is tested without Unity (Outlier.Tests).
internal static class StaffFit
{
    internal const float RowMin = 28f, RowMax = 64f, RowWithTable = 32f;
    internal const float EntryMin = 19f, EntryMax = 30f;
    internal const float ColMin = 200f, ColGap = 24f, BarFrom = 250f;
    internal const float TableTop = 14f, TitleH = 18f, GridTop = 6f, Spare = 4f;
    internal const int MinPer = 5;   // a column of fewer entries is not worth the table's title

    internal readonly struct Fit
    {
        public readonly int Cols, PerCol, Shown;
        public readonly float Empty;
        public Fit(int cols, int perCol, int shown, float empty) { Cols = cols; PerCol = perCol; Shown = shown; Empty = empty; }
        public bool Table => Cols > 0;
    }

    internal static int PerCol(int n, int cols) => cols <= 0 ? 0 : (n + cols - 1) / cols;

    // The table's own height (its top margin left out) with each entry at the given height.
    internal static float TableHeight(int perCol, float entry) => TitleH + GridTop + perCol * entry;

    // A column's width in a box of the given inner width.
    internal static float ColWidth(float width, int cols) => cols <= 0 ? 0f : (width - (cols - 1) * ColGap) / cols;

    // free: the height left under the strip rows at their least (RowMin each); width: the box's inner width; rows: the
    // strip rows; n: the clubs the table would rank. Empty is what stays empty with the rows and the entries at their
    // most. A table goes in only where it leaves less empty than the rows alone (equal: no table, the strips have the
    // room) and each row keeps RowWithTable. Of tables that leave the same, the whole league over the top of it, then
    // the fewest columns (wider, names whole), then the most clubs shown.
    internal static Fit Choose(float free, float width, int rows, int n)
    {
        if (float.IsNaN(free) || float.IsNaN(width) || float.IsInfinity(free) || float.IsInfinity(width)) return new Fit(0, 0, 0, 0f);
        float grow = Math.Max(0, rows) * (RowMax - RowMin);
        var best = new Fit(0, 0, 0, Math.Max(0f, free - grow));
        if (rows <= 0 || n < 2) return best;
        int maxCols = Math.Max(0, Math.Min(3, (int)Math.Floor((width + ColGap) / (ColMin + ColGap))));
        float room = free - rows * (RowWithTable - RowMin) - (TableTop + TitleH + GridTop + Spare);   // for the entries at their least
        for (int k = 1; k <= maxCols; k++)
        {
            int per = Math.Min(PerCol(n, k), (int)Math.Floor(room / EntryMin));
            if (per < Math.Min(MinPer, PerCol(n, k))) continue;
            int shown = Math.Min(n, per * k);
            float empty = Math.Max(0f, free - grow - (TableTop + TableHeight(per, EntryMax)));
            bool better = empty < best.Empty - 0.5f
                || best.Table && Math.Abs(empty - best.Empty) <= 0.5f && (shown == n && best.Shown < n || shown < n && best.Shown < n && shown > best.Shown);
            if (better) best = new Fit(k, per, shown, empty);
        }
        return best;
    }
}
