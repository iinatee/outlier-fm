namespace Outlier;

// How wide a page's own tabs in the top bar are (BarTabs.cs). No game types, so the tests can run it.
internal static class BarTabsRule
{
    // Beside each name: as FM's tabs there (navigation.uss, .olr-nav-sub), and the least before names would run together
    internal const float Side = 13f, Least = 6f;

    // The room beside each name, so that all of them end before Search. A long club name pushes the tabs to the right.
    internal static float SideFor(float words, int tabs, float room)
    {
        if (tabs <= 0 || !(words > 0f) || !(room > 0f)) return Side;      // not laid out yet (also NaN)
        float each = (float)System.Math.Floor((room - words) / (2f * tabs));
        return each >= Side ? Side : each <= Least ? Least : each;
    }
}
