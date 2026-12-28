using System;
using System.Collections.Generic;

namespace Outlier;

// A player's ability in the tactic, from the abilities in their two roles (TacticStars). FM's own figure is the average of the two, worked
// out from finer figures than the stars it shows: every pair in the owner's pictures of 22 to 25 Dec 2026 and the eleven of 0.33's log
// (25 Dec 18:30) agrees with the roles rounded down to the half star and their average to the nearest. So where the two shown lie an odd
// number of halves apart the average is certain, and where not FM's is that or half a star more (4 of 11 were): Recall has those it gave.
// FM counts in half stars, 11 to 20 beside the first team and 1 to 10 beside the youth team (DealRule.Stars). No game types: tested in
// Outlier.Tests.
internal static class TacticStarsRule
{
    // NaN where one of the two isn't known, or they are counted beside different teams
    public static double Both(double with, double without)
    {
        if (!Known(with) || !Known(without) || with > 10 != without > 10) return double.NaN;
        return Math.Floor((Math.Round(with) + Math.Round(without) + 1) / 2);
    }
    public static bool Known(double figure) => figure >= 1 && figure <= 20;

    // the least and the most a player may be worth: FM gives both the same for one it knows well
    public static DealRule.Stars Of((double Lo, double Hi) with, (double Lo, double Hi) without) => new(Both(with.Lo, without.Lo), Both(with.Hi, without.Hi));

    // What FM's own figure is noted under: the club it is judged beside, the player, their two places and roles and the ability in each.
    // When one of them changes it is another one. null: FM didn't say who it is
    public static string Key(int team, int player, double spotIn, double roleIn, double spotOut, double roleOut, (double Lo, double Hi) with, (double Lo, double Hi) without)
    {
        var all = new[] { spotIn, roleIn, spotOut, roleOut, with.Lo, with.Hi, without.Lo, without.Hi };
        if (team < 0 || player < 0) return null;
        foreach (double d in all) if (double.IsNaN(d)) return null;
        return FormattableString.Invariant($"{team} {player} {spotIn:0}:{roleIn:0} {spotOut:0}:{roleOut:0} {with.Lo:0}-{with.Hi:0} {without.Lo:0}-{without.Hi:0}");
    }

    // FM's own figures, from when it had them; the last ones noted stay
    public sealed class Recall
    {
        private const int Most = 600;
        private readonly Dictionary<string, (int Lo, int Hi, long At)> _all = new(); private long _at;
        public int Count => _all.Count;
        // whether it is new
        public bool Note(string key, double lo, double hi)
        {
            int l = (int)Math.Round(lo), h = (int)Math.Round(hi); bool same = _all.TryGetValue(key, out var was) && was.Lo == l && was.Hi == h;
            _all[key] = (l, h, ++_at); if (_all.Count > Most) Thin(); return !same;
        }
        public bool Has(string key, double lo, double hi) => _all.TryGetValue(key, out var was) && was.Lo == (int)Math.Round(lo) && was.Hi == (int)Math.Round(hi);
        public DealRule.Stars Of(string key) => key != null && _all.TryGetValue(key, out var x) ? new(x.Lo, x.Hi) : default;
        public double Half(string key) => key != null && _all.TryGetValue(key, out var x) ? x.Hi : double.NaN;
        private void Thin() { var old = new List<KeyValuePair<string, (int Lo, int Hi, long At)>>(_all); old.Sort((a, b) => a.Value.At.CompareTo(b.Value.At)); for (int i = 0; i < Most / 4; i++) _all.Remove(old[i].Key); }
        public string Write()
        {
            var l = new List<KeyValuePair<string, (int Lo, int Hi, long At)>>(_all); l.Sort((a, b) => a.Value.At.CompareTo(b.Value.At));
            var sb = new System.Text.StringBuilder(); foreach (var x in l) sb.Append(x.Key).Append('\t').Append(x.Value.Lo).Append('\t').Append(x.Value.Hi).Append('\n');
            return sb.ToString();
        }
        public static Recall Read(string text)
        {
            var r = new Recall();
            foreach (string line in text.Split('\n'))
            {
                var p = line.TrimEnd('\r').Split('\t');
                if (p.Length == 3 && p[0] != "" && int.TryParse(p[1], out int lo) && int.TryParse(p[2], out int hi) && Known(lo) && Known(hi)) r.Note(p[0], lo, hi);
            }
            return r;
        }
    }

    // How long until a marker's parts are looked for again (seconds): FM makes them some frames after the marker, or, where a setting
    // hides the ability, not before that is changed
    public static float Wait(int tries) => tries < 40 ? 0f : tries < 50 ? 0.1f : tries < 60 ? 0.5f : 3f;

    // Whether our stars stand where FM draws none: only while FM has no figure for the player, and, unless it says so somewhere (told: its
    // word there or on the player's marker), after a moment, as a cell that is scrolled into sight is empty for a frame or two
    public static bool Fills(bool missing, bool known, float empty, bool told) => missing && known && (told || empty >= 0.25f);

    // For the log: how many of FM's own figures ours agree with, and by how much the others are out (in half stars)
    public static string Compare(IReadOnlyList<(double Fm, double Ours)> all)
    {
        int both = 0, same = 0; var off = new List<string>();
        foreach (var (fm, ours) in all)
        {
            if (!Known(fm) || !Known(ours)) continue;
            both++;
            if (Math.Abs(fm - ours) < 0.01) same++; else off.Add($"{Say(fm)} not {Say(ours)}");
        }
        return both == 0 ? "no player has both" : $"the same for {same} of {both}" + (off.Count > 0 ? $" (FM has {string.Join(", ", off)})" : "");
    }
    public static string Say(double figure) => Known(figure) ? ((figure > 10 ? figure - 10 : figure) / 2).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "-";
}
