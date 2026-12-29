using System;
using System.Collections.Generic;

namespace Outlier;

// After 0.50.0 (owner 28 Dec 2026, on 0.50: "Loading "News" needs to be smoother and more fluid"): when a page of News is there, and what of it is fetched
// before it is opened (NewsSite). Free of Unity and FM types, so Outlier.Tests checks it.
internal static class NewsSiteRule
{
    public const int Same = 2;                  // looks in a row that find the same pictures, all of them there
    public const int Late = 24;                 // pictures still to come that fade in where they belong, at most
    public const float LateMost = 1f, LateFade = 0.12f, Gone = 2f;      // one that hasn't come after Gone isn't waited for again
    public const int Leads = 3, Top = 10, Side = 5;                     // what News > Home shows at 21:9 without scrolling
    private const double TooLong = 45;          // ms of one story made ready beside the screen
    private const int TooOften = 2;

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

    // Whether what FM has said of the lists will do to begin with. All of them have some; or no more is coming: a list can be empty, and FM's first answer can be none and the next the stories
    public static bool Enough(bool allIn, int leads, int top, int other, int transfers, float waited) =>
        waited >= 6f || allIn && (leads >= Leads && top > 0 && other > 0 && transfers > 0 || waited >= 2f);

    // The order they are made ready in: the large ones first, then what stands highest on the page. As (list, place in it); lists: 0 the three large ones, 1 top stories,
    // 2 other stories, 3 transfers
    public static List<(int List, int At)> Order(int leads, int top, int other, int transfers)
    {
        var o = new List<(int, int)>();
        for (int i = 0; i < Math.Min(leads, Leads); i++) o.Add((0, i));
        for (int i = 0; i < Math.Max(Top, Side); i++)
        {
            if (i < Math.Min(top, Top)) o.Add((1, i));
            if (i < Math.Min(other, Side)) o.Add((2, i));
            if (i < Math.Min(transfers, Side)) o.Add((3, i));
        }
        return o;
    }

    // Made in moments in which nothing moves; where one of them takes longer than a few frames on this computer, none are any more
    internal sealed class Pace
    {
        private int _long;
        public int Made { get; private set; }
        public double Sum { get; private set; }
        public double Longest { get; private set; }
        public bool Off => _long >= TooOften;
        public void Took(double ms, bool first)
        {
            Made++; Sum += ms;
            if (first) return;              // the first of a kind loads FM's template as well
            if (ms > Longest) Longest = ms;
            if (ms > TooLong) _long++;
        }
    }
}
