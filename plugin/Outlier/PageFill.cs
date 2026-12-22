namespace Outlier;

// 0.10.14: when Portal > Competitions is complete enough to show (CompPage), free of Unity and FM types so Outlier.Tests
// checks it. FM's answers come in bursts, so a page can stand still for a moment while it is half filled: it counts as
// complete once every column has its name, its table and its top performers, and otherwise only after standing still for
// longer (a competition that has not started has no table, and one text instead).
internal sealed class PageFill
{
    public const float Still = 0.04f, StillPartly = 0.35f;
    private long _was = -1;
    private float _since;
    public float NamedAt { get; private set; } = -1f;

    // One look at the page: its columns, how many show their name, its lists on show, how many of them have every row
    // filled, and all rows with text. lists wanted: two a column (the table or ties, and the top performers).
    public bool Look(int columns, int named, int lists, int full, int rows, float now)
    {
        long sig = ((((long)columns * 31 + named) * 101 + lists) * 101 + full) * 10007 + rows;
        if (sig != _was) { _was = sig; _since = now; }
        if (columns <= 0 || named < columns) return false;
        if (NamedAt < 0) NamedAt = now;
        bool all = lists >= columns * 2 && full == lists;
        return now - _since >= (all ? Still : StillPartly);
    }
}
