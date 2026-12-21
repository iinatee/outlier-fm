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

    // ---- how solid a percentile is (0.8.1, WTS idea 5) ----
    // Under TooFewPeers a measure gets no percentile at all (League.Pct); under SmallPeers it gets one, flagged.
    public const int SmallPeers = 20, TooFewPeers = 5;

    // "" when the peer group is big enough, else the words to show beside the peer count.
    public static string SampleTag(int peers) => peers < TooFewPeers ? "too few peers" : peers < SmallPeers ? "small sample" : "";

    // "17 goalkeeper peers in Eredivisie (300+ min) · small sample": the comparison under a pizza or in a tip.
    public static string PeerPhrase(int peers, string template, string scope, int minMinutes)
    {
        string tag = SampleTag(peers);
        string where = string.IsNullOrEmpty(scope) ? "the league" : scope;
        return $"{peers} {template} peers in {where} ({minMinutes}+ min)" + (tag.Length > 0 ? " \u00b7 " + tag : "");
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
