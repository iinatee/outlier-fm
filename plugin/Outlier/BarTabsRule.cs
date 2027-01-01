namespace Outlier;

// How wide a page's own tabs in the top bar are (BarTabs.cs). No game types, so the tests can run it.
internal static class BarTabsRule
{
    // Beside each name: as FM's tabs there (navigation.uss, .olr-nav-sub), the least before a short name takes a long one's place,
    // and the least of all, with which eight end before Search beside the longest club name the bar shows (240)
    internal const float Side = 13f, Least = 6f, Tightest = 4f;

    // The room beside each name, so that all of them end before Search. A long club name pushes the tabs to the right.
    internal static float SideFor(float words, int tabs, float room)
    {
        if (tabs <= 0 || !(words > 0f) || !(room > 0f)) return Side;      // not laid out yet (also NaN)
        float each = (float)System.Math.Floor((room - words) / (2f * tabs));
        return each >= Side ? Side : each <= Tightest ? Tightest : each;
    }

    // "Competition Analytics|Competition": the name in full, and the one for a row that has no room for it (null: it has none)
    internal static (string Full, string Short) Forms(string name)
    {
        int at = name.IndexOf('|');
        if (at <= 0) return (name, null);
        return (name[..at], at + 1 < name.Length ? name[(at + 1)..] : null);
    }

    // words: all names in full. With the least between them they would run into Search.
    internal static bool Brief(float words, int tabs, float room) => room > 0f && words + 2f * tabs * Least > room;

    // The Data Hub's names (HubHeader), FM's seven parts by its own numbers and Outlier's two; what comes after the line stands where the whole doesn't fit.
    // 16:9: eight names in full ran under the search icon (0.47.0, 28 Dec 2026); nine are short but for three (room there 730, the bar at 21:9 has 1421: 0.47.1's log)
    internal static readonly string[] HubWide = { "Key Findings", "Last Match", "Team Analytics", "Player Analytics", "Formation Analysis", "Goal Analysis", "Set Piece Analysis", "Competition Analytics|Competition", "Over Time" };
    internal static readonly string[] HubClose = { "Key Findings", "Last Match", "Team Analytics|Team", "Player Analytics|Players", "Formation Analysis|Formations", "Goal Analysis|Goals", "Set Piece Analysis|Set Pieces", "Competition Analytics|Competition", "Over Time" };
    internal static int[] HubRow(bool competition, bool over) { var l = new System.Collections.Generic.List<int> { 0, 1, 2, 3 }; if (competition) l.Add(7); l.AddRange(new[] { 4, 5, 6 }); if (over) l.Add(8); return l.ToArray(); }
}
