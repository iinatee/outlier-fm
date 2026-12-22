namespace Outlier;

// The talks pages' rules without the game (Negotiation.cs): when a page is a new one, and what room Outlier's parts take. (When
// enough of FM's answers are in to show it: Answers.)
internal static class TalksRule
{
    // FM's switch between the promises, the terms and a staff member's terms says which page it shows. The first word of it can
    // come before the panel is known (was: -1): then the page is a turn all the same, unless it is the one already on show or
    // the opening still holds it out of sight. FM says it again at times: the same page is no turn.
    public static bool Turn(int was, int page, bool held, bool onShow) => page >= 0 && page != was && !held && !(was < 0 && onShow);

    // the squad table: its title, its labels, a row a player; the skin keeps room for some rows, fewer make it lower
    public const float Head = 36f, Labels = 24f, Row = 33f, Line = 1f;
    public static int Rows(float height) => float.IsNaN(height) ? 1 : System.Math.Max(1, (int)System.Math.Floor((height - Line - Head - Labels) / Row + 0.05f));
    // the skin's height less what isn't needed for the rows, nor for the facts beside them; NaN: the skin's own
    public static float Height(float room, int rows, int facts = 0)
    {
        if (float.IsNaN(room) || rows >= Rows(room)) return float.NaN;
        float h = System.Math.Max(room - (Rows(room) - System.Math.Max(1, rows)) * Row, Line + Head + facts * Row);
        return h >= room ? float.NaN : h;
    }

    // from this width on there is room for the verdict beside the table: a divider's gap, then the panel
    public const float Wide = 1000f, Apart = 47f;
    public static float Panel(float width) => (float)System.Math.Round(width * (width < Broad ? 0.36f : 0.34f));
    // beside the main page list (Rail.cs) the pages are narrower: the transfer page's table leaves out the minutes, so that the names
    // keep their room
    public const float Broad = 1300f, Minutes = 1200f;
    // the height of a fact: they fill the place, but don't drift apart
    public static float Fact(float height, int facts) => facts <= 0 ? Row : System.Math.Clamp((height - Line - Head) / facts, 26f, 40f);

    // the key figures over the place
    public const float Keys = 108f;

    // Is a page held back for a place of ours that isn't there? FM has some of its cards only for some players (a transfer budget's for
    // one it buys, 0.10.17 to 0.10.20 a contract of your own player stood still 2.5 s for it), and makes its cards over a few frames:
    // the rest are waited for a little. One that comes later is filled when it comes.
    public const float PlaceWait = 0.4f;
    public static bool Waits(bool forBuying, bool known, bool ours, float since) => since < PlaceWait && !(forBuying && known && ours);
}
