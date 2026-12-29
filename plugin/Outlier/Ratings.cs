using System;
using System.Collections.Generic;
using System.Globalization;

namespace Outlier;

// 0.10.7 (owner 21 Dec 22:59: "Average rating colours need a fix - they should be coloured the same as their percentile
// ranking when compared to other players in the league"): where a rating stands among the league's averages. FM colours it by
// the whole number alone (6.00 to 6.99 one colour, 7.00 to 7.99 the next), so nearly every player had one of two colours.
//
// 0.10.13 (owner 21 Dec 23:56, on 0.10.12 in the game: "Rating colours gone", "Why is average rating orange. Some of those are
// decent performances"): one figure has one colour, wherever it stands. A single match had FM's five bands (6.00 to 6.99
// orange) beside averages by percentile, so a 6.90 was orange here and yellow there; and until the league was read, half a
// minute after a save loads, ratings were grey. Now every rating, average or one match's, has the step of the league's
// limits, and those are always there: this read's, else the last one's (kept in a file for the next session), else an
// ordinary league's.
//
// The league read hands over every player's average and minutes. A rating is looked up by the two decimals it is shown with.
//
// No Unity types here (tests).
internal static class Ratings
{
    internal const int MinPlayers = 20;
    // who the others are: 300+ minutes, as for every percentile; in a season's first weeks, 90+
    private static readonly int[] Minutes = { 300, 90 };
    // the lowest rating, in hundredths, of each step from the second up (15th, 30th, 45th, 60th, 75th, 90th percentile, the
    // best alone): the Eredivisie in October, 226 players
    private static readonly int[] Ordinary = { 656, 668, 677, 688, 700, 720, 838 };

    private static int[] _pct;                                  // by the rating in hundredths, 0.00 to 10.00
    private static int[] _from = Ordinary;
    private static int[] _next;                                 // a new read's limits, waiting for the next screen (Adopt)
    internal static bool Ready => _pct != null;
    internal static int Players { get; private set; }
    internal static int MinMinutes { get; private set; }
    internal static int Version { get; private set; }

    // No league to compare with: no percentiles to name. The limits stay, so the colours do.
    internal static void Clear() { _pct = null; Players = 0; Version++; }

    // now: false leaves the colours on screen as they are until Adopt (0.10.15, the owner 22 Dec 18:51: ratings "change colours.
    // They need to be instant": the read ends some seconds after a save loads, and moved a rating near a limit then).
    internal static void Read(IReadOnlyCollection<(float Rating, float Minutes)> all, bool now = true)
    {
        foreach (int least in Minutes)
        {
            var at = new int[1001];                             // players on each rating
            int n = 0;
            foreach (var (r, m) in all)
            {
                int h = Hundredths(r);
                if (h <= 0 || !(m >= least)) continue;
                at[h]++; n++;
            }
            if (n < MinPlayers) continue;
            var pct = new int[1001];
            for (int h = 0, below = 0; h <= 1000; below += at[h], h++) pct[h] = Scale.Percentile(below, at[h], n);
            var from = new int[Ordinary.Length];
            for (int i = 0; i < from.Length; i++) { int p = Scale.Percentiles.From[i + 1], h = Array.FindIndex(pct, x => x >= p); from[i] = h < 0 ? 1001 : h; }
            _pct = pct; _next = from; Players = n; MinMinutes = least;
            if (now) Adopt();
            return;
        }
        Clear();
    }

    internal static bool Waiting => _next != null;
    // The last read's limits from here on: FM is opening another page (RatingInk.Turn). True when a colour can differ.
    internal static bool Adopt()
    {
        if (_next == null) return false;
        bool moved = !_next.AsSpan().SequenceEqual(_from);
        _from = _next; _next = null;
        if (moved) Version++;
        return moved;
    }

    private static int Hundredths(float r) => r > 0f && r <= 10f ? (int)Math.Round(r * 100.0, MidpointRounding.AwayFromZero) : -1;

    // null: no rating, or no league to compare it with
    internal static int? Pct(float rating) { int h = Hundredths(rating); return _pct == null || h <= 0 ? null : _pct[h]; }

    // The step of the percentile scale a rating has, a match's or an average. null: no rating.
    internal static int? Step(float rating)
    {
        int h = Hundredths(rating);
        if (h <= 0) return null;
        int s = 0;
        while (s < _from.Length && h >= _from[s]) s++;
        return s;
    }

    // ---- kept for the next session ("6.56 6.68 6.77 6.88 7.00 7.20 8.38"): the colours are right before the league is read

    internal const string File = "ratings.txt";
    internal static string Save() => string.Join(" ", Array.ConvertAll(_next ?? _from, F));
    internal static bool Load(string line)
    {
        var parts = (line ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != Ordinary.Length) return false;
        var from = new int[parts.Length];
        for (int i = 0; i < from.Length; i++)
        {
            if (!float.TryParse(parts[i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float f)) return false;
            from[i] = (int)Math.Round(f * 100.0, MidpointRounding.AwayFromZero);
            if (from[i] < 100 || from[i] > 1001 || i > 0 && from[i] < from[i - 1]) return false;
        }
        _from = from; _next = null; Version++;
        return true;
    }
    internal static void Forget() { _from = Ordinary; _next = null; Clear(); }   // tests

    private static string F(int h) => (h / 100f).ToString("0.00", CultureInfo.InvariantCulture);

    // ---- FM's own cells --------------------------------------------------------------------------------------------

    // A figure as FM writes it ("7.15", "7,15", "14", and "12-15" for an attribute not fully known: its middle). NaN: none.
    internal static float Parse(string s)
    {
        s = (s ?? "").Trim().Replace(',', '.').Replace('\u2013', '-');
        if (s.Length == 0 || s.Length > 11) return float.NaN;
        int dash = s.IndexOf('-', 1 < s.Length ? 1 : 0);
        if (dash > 0)
        {
            float a = Parse(s.Substring(0, dash)), b = Parse(s.Substring(dash + 1));
            return (a + b) / 2f;
        }
        return char.IsDigit(s[0]) && float.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float f) ? f : float.NaN;
    }

    // Does a table's column hold ratings, averages or a match's? By FM's names for them: average-rating, average-club-rating,
    // international-average-rating, average-rating-for-scope, loan-average-rating, last-five-matches-rating, matchrating,
    // stats-last-match-rating, rating, rating-compact ... and form-with-value, the last five matches with their average. Not
    // these: training's, stars, a reputation, a member of staff's.
    private static readonly string[] Other = { "training", "star-", "reprating", "job-" };
    internal static bool Column(string id)
    {
        id = (id ?? "").ToLowerInvariant();
        return id == "form-with-value" || id.Contains("rating") && !Array.Exists(Other, id.Contains);
    }

    // Does it hold the small bars of a player's last five matches (FormBars)? A league table's "form" is wins and defeats: no
    // such bars are found in it.
    private static readonly string[] Bars = { "form", "form-with-value", "club-form", "club-form-small-bars", "international-form" };
    internal static bool BarColumn(string id) => Array.IndexOf(Bars, (id ?? "").ToLowerInvariant()) >= 0;

    // ---- training's ratings -----------------------------------------------------------------------------------------
    // The owner, 29 Dec 2026 19:04: "Training ratings need more of a gradient. You'd usually praise someone with 8.00+". They were coloured as a match's until then, and nearly every one
    // of 7.20 and more had the same green. Training has nothing to do with the league's averages: its limits are fixed, three tenths apart, in hundredths, and the last step begins at 8.00
    internal static readonly int[] TrainingFrom = { 620, 650, 680, 710, 740, 770, 800 };

    // The step of the percentile scale a training rating has. null: no rating
    internal static int? TrainingStep(float rating)
    {
        int h = Hundredths(rating); if (h <= 0) return null; int s = 0; while (s < TrainingFrom.Length && h >= TrainingFrom[s]) s++;
        // a set with one colour for its last two steps ("Four colours"): that colour is kept for the ones to praise
        return s == Scale.Steps - 2 && Scale.Percentiles.Plain(s) == Scale.Percentiles.Plain(s + 1) ? s - 1 : s;
    }

    // The colour of a training rating, wherever one shows: Training's pages (TrainingPeople.Rating) and FM's own bubbles (InkRule.Rgb). null: no rating
    internal static uint? TrainingInk(float rating) => TrainingStep(rating) is int s ? Scale.Percentiles.At(s) : null;

    // A rating's pill outside a table: is it training's (TrainingInk)? Told by the names FM gives the elements
    // around it, nearest first (the pill's own container, then its parents); every template of 27.2.1 with a pill was gone
    // through. TrainingReviewBlock has no names: CellColour.Review.
    internal static bool Training(IReadOnlyList<string> around)
    {
        string At(int i) => i < around.Count ? around[i] : "";
        for (int i = 0; i < around.Count; i++)
            if (around[i] == "TrnRating" || around[i] == "Rating" && At(i + 1) == "Border" && At(i + 2) == "NonPhoneLayout") return true;
        // the youth teams' averages: YouthPerformanceTile_4x4, YouthPerformanceTrainingReviewBlock
        return At(0) == "data_display-average_rating-default-default" && At(1) == "" && At(2) == "Frame" && At(3) == "Frame" && At(4) == "Frame" && At(5) != "Frame";
    }
}
