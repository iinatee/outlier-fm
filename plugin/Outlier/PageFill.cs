using System;

namespace Outlier;

// 0.10.14: when Portal > Competitions is complete enough to show (CompPage), free of Unity and FM types so Outlier.Tests
// checks it. FM's answers come in bursts, so a page can stand still for a moment while it is half filled: it counts as
// complete once every column has its name, its table and its top performers, and otherwise only after standing still (a
// competition that has not started has no table, and one text instead): a moment when most of its lists are full, longer
// when they are not.
// 0.10.15: a complete page is shown at once, and one with most of its lists full after MostlyStill instead of 0.35 s; a frame
// FM was busy in counts as one frame (Answers.Frame), for answers come between frames.
internal sealed class PageFill
{
    public const float MostlyStill = 0.1f, StillPartly = 0.35f;
    private long _was = -1;
    private float _still, _last;
    public float NamedAt { get; private set; } = -1f;

    // One look at the page, once a frame: its columns, how many show their name, its lists on show, how many of them have
    // every row filled, and all rows with text. lists wanted: two a column (the table or ties, and the top performers).
    public bool Look(int columns, int named, int lists, int full, int rows, float now)
    {
        long sig = ((((long)columns * 31 + named) * 101 + lists) * 101 + full) * 10007 + rows;
        if (sig != _was) { _was = sig; _still = 0; }
        else _still += Math.Min(Math.Max(0, now - _last), Answers.Frame);
        _last = now;
        if (columns <= 0 || named < columns) return false;
        if (NamedAt < 0) NamedAt = now;
        if (lists >= columns * 2 && full == lists) return true;
        return _still >= (lists > 0 && full * 2 > lists ? MostlyStill : StillPartly);
    }
}
