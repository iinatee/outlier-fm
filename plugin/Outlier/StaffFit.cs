using System;

namespace Outlier;

// How the staff box ("AGAINST THE LEAGUE", Staff.cs) fills its room, 0.7.84 (F11). The strip rows grow from 28 to 64
// units; under them, where the rows alone would leave a gap worth filling, the club-by-club table goes in, 1 to 3
// columns, its entries growing from 19 to 34 units. A column may be 200 units narrow (its bar left out under 250; over
// that the bar takes the column's spare width, so a wide column is a ranked bar chart rather than a stretched list),
// and where the whole league does not fit, the top of it does (ours always shown).
//
// Third review (19 Dec): UI Toolkit lays the box out by the flex rule (Yoga): the room left over is shared equally
// among everything that grows, each strip row up to RowMax; the table has no most, so what its entries cannot take
// stays empty under them. A most on the table itself made Yoga leave every grower at its least (yoga-layout 3.2.1:
// medical 25-30% empty), so the table has none. Predict works the shares out the same way (within a unit of Yoga's
// own layout over 1,134 box sizes), and Choose compares the outcomes: the least left empty (Tol apart counts as the
// same), then the whole league over the top of it, then the tallest strip rows (the box's main chart; one column
// of 18 had squeezed them to 33 units where two columns of 9 leave them at 64), then the most clubs shown.
// Pure C#, so it is tested without Unity (Outlier.Tests).
internal static class StaffFit
{
    internal const float RowMin = 28f, RowMax = 64f, RowWithTable = 36f;
    internal const float EntryMin = 19f, EntryMax = 34f;
    internal const float ColMin = 200f, ColGap = 24f, BarFrom = 250f;
    internal const float TableTop = 14f, TitleH = 18f, GridTop = 6f, Spare = 4f;
    internal const int MinPer = 5;           // a column of fewer entries is not worth the table's title
    internal const float Tol = 10f;          // empties this close count as the same
    internal const float TableWorth = 40f;   // a gap the rows alone leave up to this stays: a table would squeeze them for little

    internal readonly struct Fit
    {
        public readonly int Cols, PerCol, Shown;
        public readonly float Empty, RowH, EntryH;   // as Predict works them out
        public Fit(int cols, int perCol, int shown, float empty, float rowH = 0f, float entryH = 0f)
        { Cols = cols; PerCol = perCol; Shown = shown; Empty = empty; RowH = rowH; EntryH = entryH; }
        public bool Table => Cols > 0;
    }

    internal static int PerCol(int n, int cols) => cols <= 0 ? 0 : (n + cols - 1) / cols;

    // The table's own height (its top margin left out) with each entry at the given height.
    internal static float TableHeight(int perCol, float entry) => TitleH + GridTop + perCol * entry;

    // A column's width in a box of the given inner width.
    internal static float ColWidth(float width, int cols) => cols <= 0 ? 0f : (width - (cols - 1) * ColGap) / cols;

    // The box as laid out: free is the height left under the strip rows at RowMin each (the head, subtitle, first-row
    // margin and scale taken out), rows the strip rows, n the clubs, cols and per the table (0: none). Beside a table
    // each row starts at RowWithTable; the rest is shared equally among the rows (each to RowMax) and the table, whose
    // entries share its part (each to EntryMax).
    internal static Fit Predict(float free, int rows, int n, int cols, int per)
    {
        if (cols <= 0 || per <= 0)
        {
            float g = rows > 0 ? Math.Min(RowMax - RowMin, Math.Max(0f, free) / rows) : 0f;
            return new Fit(0, 0, 0, Math.Max(0f, free - Math.Max(0, rows) * (RowMax - RowMin)), rows > 0 ? RowMin + g : 0f, 0f);
        }
        int r = Math.Max(0, rows);
        float spare = free - r * (RowWithTable - RowMin) - (TableTop + TableHeight(per, EntryMin));
        float grow = Math.Max(0f, Math.Min(RowMax - RowWithTable, spare / (r + 1)));
        float extra = Math.Max(0f, spare - r * grow);
        float eg = Math.Min(EntryMax - EntryMin, extra / per);
        return new Fit(cols, per, Math.Min(n, per * cols), Math.Max(0f, extra - per * eg), RowWithTable + grow, EntryMin + eg);
    }

    // free, rows, n as Predict; width: the box's inner width. A table goes in only where the rows alone leave more than
    // TableWorth empty and it leaves at least Tol less; each column as many entries as fit (the whole league where it can).
    internal static Fit Choose(float free, float width, int rows, int n)
    {
        if (float.IsNaN(free) || float.IsNaN(width) || float.IsInfinity(free) || float.IsInfinity(width)) return new Fit(0, 0, 0, 0f);
        var none = Predict(free, rows, n, 0, 0);
        if (rows <= 0 || n < 2 || none.Empty <= TableWorth) return none;
        int maxCols = Math.Max(0, Math.Min(3, (int)Math.Floor((width + ColGap) / (ColMin + ColGap))));
        float room = free - rows * (RowWithTable - RowMin) - (TableTop + TitleH + GridTop + Spare);   // for the entries at their least
        var cands = new Fit[3];
        int nc = 0;
        float least = float.MaxValue;
        for (int k = 1; k <= maxCols; k++)
        {
            int per = Math.Min(PerCol(n, k), (int)Math.Floor(Math.Min(10000f, Math.Max(0f, room) / EntryMin)));
            if (per <= 0 || per < Math.Min(MinPer, PerCol(n, k))) continue;
            var f = Predict(free, rows, n, k, per);
            cands[nc++] = f;
            least = Math.Min(least, f.Empty);
        }
        bool found = false;
        var best = none;
        for (int i = 0; i < nc; i++)
        {
            var f = cands[i];
            if (f.Empty > least + Tol) continue;
            if (!found || Better(f, best, n)) { best = f; found = true; }
        }
        return found && best.Empty < none.Empty - Tol ? best : none;
    }

    // Of two tables that leave about the same empty: the whole league, then the taller strip rows, then more clubs.
    private static bool Better(Fit a, Fit b, int n)
    {
        bool aw = a.Shown >= n, bw = b.Shown >= n;
        if (aw != bw) return aw;
        if (Math.Abs(a.RowH - b.RowH) >= 1f) return a.RowH > b.RowH;
        return a.Shown > b.Shown;
    }
}
