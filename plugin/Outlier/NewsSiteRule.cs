using System;

namespace Outlier;

// After 0.50.0 (owner 28 Dec 2026, on 0.50: "Loading "News" needs to be smoother and more fluid"): when a page of News is there (NewsSite). Free of Unity and FM types, so Outlier.Tests checks it.
internal static class NewsSiteRule
{
    public const int Same = 2;                  // looks in a row that find the same pictures, all of them there
    public const int Late = 24;                 // pictures still to come that fade in where they belong, at most
    public const float LateMost = 1f, LateFade = 0.12f, Gone = 2f;      // one that hasn't come after Gone isn't waited for again

    // FM's pages of News: NewsHomeSite, NewsForYouSite, NewsTransfersHubSite and so on. Not a story in Messages, nor Breaking News
    public static bool Page(string name) => name != null && name.StartsWith("News", StringComparison.Ordinal) && name.EndsWith("Site", StringComparison.Ordinal);

    // A picture of it from before the game went on shows the stories of that day: they would stand there for a third of a second and then be others
    public static bool Old(string name, int taken, int today) => taken != today && Page(name);

    // Whether every picture in sight has come: said once a frame while the page is held back. Its rows get theirs a frame or two after they are made, so
    // one look that finds none missing says nothing
    internal sealed class Wait
    {
        private int _all = -1, _same;
        public int All => Math.Max(0, _all);
        public int Most { get; private set; }       // the most that were still to come at once
        public bool Seen(int all, int coming)
        {
            if (coming > Most) Most = coming;
            _same = coming == 0 && all == _all ? _same + 1 : coming == 0 ? 1 : 0;
            _all = all;
            return _same >= Same;
        }
    }
}
