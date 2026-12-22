namespace Outlier;

// The talks pages' rules without the game (Negotiation.cs): when a page is a new one, when enough of FM's answers are in to
// show it, and how high the squad table's place is.
internal static class TalksRule
{
    // FM's switch between the promises, the terms and a staff member's terms says which page it shows. The first word of it can
    // come before the panel is known (was: -1): then the page is a turn all the same, unless it is the one already on show or
    // the opening still holds it out of sight. FM says it again at times: the same page is no turn.
    public static bool Turn(int was, int page, bool held, bool onShow) => page >= 0 && page != was && !held && !(was < 0 && onShow);

    // FM answers most questions within some frames, first empty and right a moment later at times, and a few never. A page
    // waits for what it shows, not for the rest, and not for long.
    public const float Quiet = 0.08f, Short = 0.45f, Longest = 2f;
    public static bool Answered(int needed, int got, float sinceAsked, float sinceLast) =>
        sinceAsked > Longest || (got >= needed ? sinceLast > Quiet : sinceAsked > Short && sinceLast > Quiet * 2);

    // the squad table: its title, its labels, a row a player; the skin keeps room for some rows, fewer make it lower
    public const float Head = 36f, Labels = 24f, Row = 33f, Line = 1f;
    public static int Rows(float height) => float.IsNaN(height) ? 1 : System.Math.Max(1, (int)System.Math.Floor((height - Line - Head - Labels) / Row + 0.05f));
    // the skin's height less the rows not needed; NaN: the skin's own
    public static float Height(float room, int rows) => float.IsNaN(room) || rows >= Rows(room) ? float.NaN : room - (Rows(room) - System.Math.Max(1, rows)) * Row;
}
