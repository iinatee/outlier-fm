using System.Collections.Generic;

namespace Outlier;

// 0.8.0 (WTS ideas 1 and 3): the two decisions behind the settle gate (Fade.Reveal) and the failing-part stop
// (Settings.Failed), kept free of Unity and FM types so Outlier.Tests checks them without the game.
internal static class Guards
{
    // ---- settle gate ----
    // One frame of a held panel: its box (x, y, width, height) and its children's signature now, against last frame's.
    // Returns whether it may fade in now, and why ("still", "cap: not laid out", "cap: still moving"); still counts the
    // frames in a row it hasn't moved. A box under 1 unit, or NaN, is not laid out yet.
    public static bool SettleStep(float[] prev, float prevSig, float[] now, float sig, ref int still, float held, float cap,
        out string why)
    {
        bool valid = !float.IsNaN(now[2]) && !float.IsNaN(now[3]) && now[2] >= 1f && now[3] >= 1f;
        bool same = valid && prev != null && !float.IsNaN(prevSig) && !float.IsNaN(sig)
            && Close(now[0], prev[0]) && Close(now[1], prev[1]) && Close(now[2], prev[2]) && Close(now[3], prev[3])
            && Close(sig, prevSig);
        still = same ? still + 1 : 0;
        if (still >= 1) { why = "still"; return true; }
        if (held >= cap) { why = valid ? "cap: still moving" : "cap: not laid out"; return true; }
        why = null;
        return false;
    }

    private static bool Close(float a, float b) => System.Math.Abs(a - b) < 0.5f;

    // ---- hold until complete (0.10.13) ----
    // Whether a held page stays out of sight for one more frame: not past the cap, and never when the question itself fails.
    public static bool HoldStep(System.Func<bool> ready, float held, float cap)
    {
        if (!(held < cap)) return false;
        try { return !ready(); } catch { return false; }
    }

    // ---- how solid a percentile is (0.8.1, WTS idea 5) ----
    // Under TooFewPeers a measure gets no percentile at all (League.Pct); under SmallPeers it gets one, flagged.
    public const int SmallPeers = 20, TooFewPeers = 5;

    // "" when the peer group is big enough, else the words to show beside the peer count.
    public static string SampleTag(int peers) => peers < TooFewPeers ? "too few peers" : peers < SmallPeers ? "small sample" : "";

    // 0.10.14 (owner 22 Dec 01:20: "Analysis still states eredivise; what is the comparison shown?"): who a percentile is
    // against, said in full: how many players, of which position, in whose league.
    public static string Group(string pos, int n = 2)
    {
        string s = pos switch
        {
            "GK" => "goalkeepers", "CB" => "centre-backs", "FB" => "full-backs", "DM" => "holding mids", "CM" => "central mids",
            "W" => "wingers", "AM" => "attacking mids", "ST" => "strikers",
            "DEF" => "defenders", "MID" => "midfielders", "ATT" => "attackers",       // GroupRule
            _ => "players",
        };
        return n == 1 ? s.Substring(0, s.Length - 1) : s;
    }

    // "your league, Eredivisie"; "their league, Premier League"
    public static string InLeague(string league, bool ours) => (ours ? "your league" : "their league") + (string.IsNullOrEmpty(league) ? "" : ", " + league);

    // "50 centre-backs in your league, Eredivisie (300+ min)", under a pizza or in a tip.
    public static string PeerPhrase(int peers, string pos, string league, bool ours, int minMinutes)
    {
        string tag = SampleTag(peers);
        return $"{peers} {Group(pos, peers)} in {InLeague(league, ours)} ({minMinutes}+ min)" + (tag.Length > 0 ? " \u00b7 " + tag : "");
    }

    // The line over a player's data: "DATA · 439 MIN · AGAINST 50 CENTRE-BACKS IN YOUR LEAGUE (EREDIVISIE)". lens: another
    // position's measures, its short name. A long league name stands without "their league", so that the line stays one line.
    // titled: "DATA" stands before the line as a title of its own.
    public static string DataCaption(string pos, string lens, int minutes, int peers, string league, bool ours, bool titled = false)
    {
        string tag = SampleTag(peers), where = string.IsNullOrEmpty(league) ? InLeague("", ours) : league.Length > 24 ? league : $"{InLeague("", ours)} ({league})";
        return ($"{(titled ? "" : "Data \u00b7 ")}{(string.IsNullOrEmpty(lens) ? "" : $"{lens} measures \u00b7 ")}{(minutes < 0 ? "-" : minutes.ToString())} min \u00b7 against {peers} {Group(pos, peers)} in {where}" +
                (tag.Length > 0 ? ", " + tag : "")).ToUpperInvariant();
    }

    // The same said as a sentence, on the profile: "664 minutes, against 22 attacking mids in your league (Eredivisie)".
    // need: under so many minutes there is no score yet, which stands at the end of the line: nothing of the sample as well.
    public static string ProfileCaption(string pos, string lens, int minutes, int peers, string league, bool ours, int need = 0)
    {
        string tag = minutes >= 0 && minutes < need ? "" : SampleTag(peers), where = string.IsNullOrEmpty(league) ? InLeague("", ours) : league.Length > 24 ? league : $"{InLeague("", ours)} ({league})";
        string s = $"{(minutes < 0 ? "Minutes not known" : minutes == 1 ? "1 minute" : minutes + " minutes")}, against {peers} {Group(pos, peers)} in {where}";
        return s + (string.IsNullOrEmpty(lens) ? "" : $", by {lens} measures") + (tag.Length > 0 ? $" ({tag})" : "");
    }

    // ---- a peer distribution strip (0.8.1, WTS idea 6) ----
    // Places on a 0..1 strip, better to the right (a lower-is-better measure is turned round): every peer, their
    // median and the player. The range is the peers' and the player's lowest to highest; all equal = the middle.
    // Returns false (nothing to draw) for fewer than TooFewPeers peers. player is -1 when the value is missing.
    public static bool Strip(float[] sorted, float value, bool lowerBetter, out float[] peers, out float median, out float player)
    {
        peers = null; median = player = -1f;
        if (sorted == null || sorted.Length < TooFewPeers) return false;
        bool has = !float.IsNaN(value) && !float.IsInfinity(value);
        float lo = sorted[0], hi = sorted[sorted.Length - 1];
        if (has) { if (value < lo) lo = value; if (value > hi) hi = value; }
        float span = hi - lo;
        float At(float x)
        {
            float t = span > 1e-6f ? (x - lo) / span : 0.5f;
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            return lowerBetter ? 1f - t : t;
        }
        peers = new float[sorted.Length];
        for (int i = 0; i < sorted.Length; i++) peers[i] = At(sorted[i]);
        median = At((float)Middle(sorted).Value.Mid);
        if (has) player = At(value);
        return true;
    }

    // What every graph compares with: the median (owner 27 Dec 2026, on 0.43.0: "Switch everything from mean to median. Show the 50% as a
    // dotted line and then include 25% and 75% when enlarged."). The mean is only said, beside the median, under the mouse ("You can include
    // both mean and median when the statistic is hovered"). Low and High: a quarter of all are at or under Low, a quarter at or over High.
    internal readonly struct Mids
    {
        public readonly double Low, Mid, High, Mean;
        public Mids(double low, double mid, double high, double mean) { Low = low; Mid = mid; High = high; Mean = mean; }
        public Mids With(System.Func<double, double> f) => new(f(Low), f(Mid), f(High), f(Mean));
    }

    // Null: nothing to take the middle of
    public static Mids? Middle(System.Collections.Generic.IEnumerable<double> all)
    {
        var l = new System.Collections.Generic.List<double>(); double sum = 0;
        if (all != null) foreach (double x in all) if (!double.IsNaN(x) && !double.IsInfinity(x)) { l.Add(x); sum += x; }
        if (l.Count == 0) return null;
        l.Sort();
        double At(double q) { double p = q * (l.Count - 1); int i = (int)p; return i + 1 < l.Count ? l[i] + (l[i + 1] - l[i]) * (p - i) : l[i]; }
        return new(At(0.25), At(0.5), At(0.75), sum / l.Count);
    }
    public static Mids? Middle(System.Collections.Generic.IEnumerable<float> all)
    {
        if (all == null) return null;
        var l = new System.Collections.Generic.List<double>(); foreach (float x in all) l.Add(x);
        return Middle(l);
    }

    // A figure among those of others, for a bar: a part of the most anyone has, with their median. He may be of another league than they and have more, or not be
    // one of them. Of: how many there are with him. Null: too few of them, or no figure of his
    public static (Mids All, float Part, int Rank, int Of)? Among(float[] peers, float v, bool lowerIsBetter)
    {
        if (peers == null || peers.Length < TooFewPeers || float.IsNaN(v) || float.IsInfinity(v)) return null;
        float most = v; int better = 0; bool one = false; foreach (var x in peers) { most = System.Math.Max(most, x); if (lowerIsBetter ? x < v : x > v) better++; one |= x == v; }
        if (!(most > 0)) return null; if (Middle(peers) is not { } all) return null; return (all, System.Math.Max(0, v / most), better + 1, peers.Length + (one ? 0 : 1));
    }

    // ---- best and weakest in one line (0.8.1, WTS idea 7) ----
    // 0.9.6: the Squad Data "stands out" (top two: highest percentile, a heavier weight breaks a tie, then measure
    // order) and "weak spot" (lowest percentile among weights 2+, first in measure order), as plain loops over arrays.
    // The LINQ it replaces (OrderByDescending/ThenByDescending over value tuples) was compiled on first use: the
    // squad read's finishing frame spent 7.3 ms in scoring 33 players (0.9.2 run).
    public static void StandOut(string[] label, int[] pct, int[] w, int n, List<(string, int)> top, List<(string, int)> low)
    {
        int a = -1, b = -1;
        for (int i = 0; i < n; i++)
        {
            if (a < 0 || Before(pct, w, i, a)) { b = a; a = i; }
            else if (b < 0 || Before(pct, w, i, b)) b = i;
        }
        if (a >= 0) top.Add((label[a], pct[a]));
        if (b >= 0) top.Add((label[b], pct[b]));
        // 0.13: not one of the two above (a keeper's save % stood under both), then rather a measure of weight 1
        int lo = -1;
        for (int least = 2; lo < 0 && least > 0; least--)
            for (int i = 0; i < n; i++) if (i != a && i != b && w[i] >= least && (lo < 0 || pct[i] < pct[lo])) lo = i;
        if (lo >= 0) low.Add((label[lo], pct[lo]));
    }

    // i ranks before j (i comes later in measure order than j when this is asked, so a full tie keeps j first)
    private static bool Before(int[] pct, int[] w, int i, int j) => pct[i] > pct[j] || (pct[i] == pct[j] && w[i] > w[j]);

    // The same rule as the Squad Data view's "stands out" and "weak spot": best = highest percentile (a heavier weight
    // breaks a tie), weakest = lowest percentile among the other measures, those weighted 2 or more first. Null when there are
    // fewer than two measures with a percentile.
    public static (string Best, int BestP, string Weak, int WeakP)? BestWeakest(IList<(string Label, int P, int W)> m)
    {
        if (m == null || m.Count < 2) return null;
        int bi = -1, wi = -1;
        for (int i = 0; i < m.Count; i++)
        {
            if (bi < 0 || m[i].P > m[bi].P || (m[i].P == m[bi].P && m[i].W > m[bi].W)) bi = i;
        }
        // 0.13: never the best again; where every heavier measure is that one, the weakest of the lighter ones
        for (int least = 2; wi < 0 && least > 0; least--)
            for (int i = 0; i < m.Count; i++) if (i != bi && m[i].W >= least && (wi < 0 || m[i].P < m[wi].P)) wi = i;
        if (bi < 0 || wi < 0) return null;
        return (m[bi].Label, m[bi].P, m[wi].Label, m[wi].P);
    }

    // ---- names out of the logs (0.8.1, WTS idea 25) ----
    // Each of names (longest first, so "Jong Ajax" goes before "Ajax") replaced by "[name]" where it stands as a whole
    // word: no letter or digit just before or after, so "AZ" never hits inside "HAZARD".
    public static string Scrub(string s, string[] names)
    {
        if (string.IsNullOrEmpty(s) || names == null || names.Length == 0) return s;
        System.Text.StringBuilder sb = null;
        string cur = s;
        foreach (var n in names)
        {
            if (string.IsNullOrEmpty(n) || n.Length > cur.Length) continue;
            int at = cur.IndexOf(n, System.StringComparison.Ordinal);
            if (at < 0) continue;
            sb ??= new System.Text.StringBuilder(cur.Length);
            sb.Clear();
            int from = 0;
            while (at >= 0)
            {
                int end = at + n.Length;
                bool whole = (at == 0 || !char.IsLetterOrDigit(cur[at - 1])) && (end >= cur.Length || !char.IsLetterOrDigit(cur[end]));
                if (whole) { sb.Append(cur, from, at - from).Append("[name]"); from = end; }
                at = cur.IndexOf(n, whole ? end : at + 1, System.StringComparison.Ordinal);
            }
            if (from == 0) continue;
            sb.Append(cur, from, cur.Length - from);
            cur = sb.ToString();
        }
        return cur;
    }

    // The list Scrub takes: distinct, at least 2 characters, longest first.
    public static string[] NameList(IEnumerable<string> names)
    {
        var set = new HashSet<string>();
        foreach (var n in names) { var t = n?.Trim(); if (t != null && t.Length >= 2) set.Add(t); }
        var a = new List<string>(set);
        a.Sort((x, y) => y.Length != x.Length ? y.Length.CompareTo(x.Length) : string.CompareOrdinal(x, y));
        return a.ToArray();
    }

    // ---- a part that keeps failing ----
    public sealed class FailCount
    {
        private readonly int _limit;
        private readonly float _window;
        private readonly Queue<float> _at = new();
        public FailCount(int limit, float window) { _limit = limit; _window = window; }

        // One failure at time now: true when there have been limit failures within the window (counting this one).
        public bool Add(float now)
        {
            _at.Enqueue(now);
            while (_at.Count > 0 && now - _at.Peek() > _window) _at.Dequeue();
            return _at.Count >= _limit;
        }
    }
}
