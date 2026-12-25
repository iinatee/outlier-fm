using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// A pizza of one player's figures, as FM gives them in Key Findings, on Outlier's own scale: the percentile among the players of the
// position in the player's league, 50 the middle one (Nathan 22 and 25 Dec 2026). FM's figures are of the league's games, Outlier's of all
// competitions (0.34: no player was ever found by them), so a pizza on this scale shows ours, those the squad table under it has. They are known by name here: which of the
// league read's figures (ScoreRule.Raws) each one is, or is made of. Whose pizza it is the page's list says (FindingMen); else the one of the squad
// named in its sentence, or else the one whose own figures these are. No Unity or FM types here: it is tested.
internal static class PeerScaleRule
{
    internal sealed class Of
    {
        public readonly Func<float[], float> Get; public readonly bool Low, Total, Few;      // Total: FM's is a sum, ours a 90. Few: a share of so few tries that many have none to rank
        public bool League;      // of the league's games only, as FM keeps it; the rest are of all competitions
        public Of(Func<float[], float> get, bool low, bool total = false, bool few = false) { Get = get; Low = low; Total = total; Few = few; }
    }

    private static bool Known(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    private static Of One(string key, bool low = false, bool total = false) { int i = ScoreRule.At(key); return new(r => r[i], low, total) { League = ScoreRule.OfLeague(i) }; }
    private static Of Rate(string rate, string won) { int i = ScoreRule.At(rate), j = ScoreRule.At(won); return new(r => OfferFigures.Rate(r[i], r[j]), false) { League = ScoreRule.OfLeague(i) }; }
    private static readonly int Sh = ScoreRule.At("Sh"), SoT = ScoreRule.At("SoT"), Pas = ScoreRule.At("Pas"), PasPct = ScoreRule.At("Pas%"), Con = ScoreRule.At("Con"), Xgp = ScoreRule.At("xGP"), PenF = ScoreRule.At("PenF"), PenS = ScoreRule.At("PenS"), Cr = ScoreRule.At("Cr"), CrA = ScoreRule.At("CrA"), Mins = ScoreRule.Raws.Length + 1;
    internal const int MinCrosses = 10;       // tried in the season, for a share of them to say something
    internal const int MinPenalties = 3;      // one or two faced say nothing of a keeper: 0, 50 or 100 %
    private static float Hundred(float v) => v > 0f && v <= 1f ? v * 100f : v;

    // by FM's short name and by its whole one, in LeagueFigures.Norm's letters
    private static readonly Dictionary<string, Of> Named = Build(
        (One("Sh"), "ShT/90|Shots/90 Minutes|Shots/90"),
        (Rate("Pas%", "Pas"), "Pas %|Pass Completion (%)|Pass Completion Ratio (%)"),
        (One("Ast"), "Asts/90|Assists/90 Minutes"), (One("Drb"), "Drb/90|Dribbles/90 Minutes"),
        (new Of(r => r.Length > Mins && Known(r[Cr]) && r[CrA] * r[Mins] / 90f >= MinCrosses ? 100f * Math.Min(1f, r[Cr] / r[CrA]) : float.NaN, false), "Cr %|Cross Completion (%)|Crosses Completed Ratio (%)"),
        (One("KP"), "K Ps/90|Key Passes/90 Minutes"), (One("Prog"), "Pr Passes/90|Progressive Passes/90 Minutes"),
        (One("G"), "Gls/90|Goals/90 Minutes"), (One("npxG"), "np-xG/90|Non Penalty xG/90 Minutes|Non Penalty Expected Goals/90 Minutes"),
        (One("xA"), "OP-xA/90|OP-xA|Open Play Expected Assists/90 Minutes|Open Play Expected Assists"), (One("Clr"), "Clr/90|Clearances/90 Minutes"),
        (One("Hdr"), "Hdr W/90|Headers Won/90 Minutes"), (One("Tck"), "Tck/90|Tackles/90 Minutes"), (Rate("Tck%", "Tck"), "Tck %|Tackles Won Ratio (%)|Tackles Won (%)"),
        (One("Int"), "Int/90|Interceptions/90 Minutes"), (One("Fls", true), "Fls/90|Fouls Made/90 Minutes|Fouls/90 Minutes"), (One("Blk"), "Blk/90|Blocks/90 Minutes"),
        (One("CS"), "Cln/90|Clean Sheets/90 Minutes"), (One("xA"), "xA/90|Expected Assists/90 Minutes"),
        (One("CS", total: true), "Cln|Cln Sh|Clean Sheets"), (One("Con", true), "Conc/90|Conceded/90 Minutes|Goals Conceded/90 Minutes"),
        (new Of(r => Known(r[Con]) && Known(r[Xgp]) ? r[Con] + r[Xgp] : float.NaN, true), "xG Conceded/90|Expected Goals Conceded/90 Minutes"),
        (One("Sv%"), "Sav %|Save Percentage (%)|Save %"), (One("Sav"), "Saves/90|Saves/90 Minutes|Total Saves/90 Minutes"),
        (new Of(r => Known(r[PenS]) && Known(r[PenF]) && r[PenF] >= MinPenalties ? 100f * Math.Min(1f, r[PenS] / r[PenF]) : float.NaN, false, few: true), "Pens S %|Penalties Saved (%)|Penalties Saved Ratio (%)"),
        (One("xGP"), "xGP/90|Expected Goals Prevented/90 Minutes"), (One("PossW"), "Poss W/90|Possession Won/90 Minutes"),
        (new Of(r => Known(r[SoT]) && r[Sh] > 0f ? 100f * Math.Min(1f, r[SoT] / r[Sh]) : float.NaN, false), "Sh Tar %|Shots On Target Ratio (%)|Shots On Target (%)"),
        (new Of(r => Known(r[Pas]) && Known(r[PasPct]) && r[PasPct] > 0f ? r[Pas] / (Hundred(r[PasPct]) / 100f) : float.NaN, false), "Ps A/90|Passes Attempted/90 Minutes"));

    private static Dictionary<string, Of> Build(params (Of F, string Names)[] all)
    {
        var d = new Dictionary<string, Of>();
        foreach (var (f, names) in all) foreach (string n in names.Split('|')) d[LeagueFigures.Norm(n)] = f;
        return d;
    }

    internal static Of For(string shortName, string name) =>
        Named.TryGetValue(LeagueFigures.Norm(name), out var a) ? a : Named.TryGetValue(LeagueFigures.Norm(shortName), out var b) ? b : null;

    // What a figure is called where ours is of another make than FM's: clean sheets a 90 for their sum, every expected assist for those from open play
    internal static (string Short, string Name)? Ours(string shortName, string name)
    {
        var of = For(shortName, name);
        return of == null ? null : of == For("Cln", "") ? ("Cln/90", "Clean Sheets per 90") : of == For("OP-xA/90", "") ? ("xA/90", "Expected Assists per 90") : null;
    }

    // As it is printed: a share is one of 100
    internal static float Print(string shortName, float v) => (shortName ?? "").Contains('%') ? Hundred(v) : v;

    // Which of these lists of figures is this one, each in its place; -1: none
    internal static int Same(IReadOnlyList<double> figs, IReadOnlyList<IReadOnlyList<double>> all)
    {
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] == null || all[i].Count != figs.Count || figs.Count == 0) continue;
            bool same = true;
            for (int k = 0; k < figs.Count && same; k++) same = Math.Abs(figs[k] - all[i][k]) <= 1e-3 * Math.Max(1.0, Math.Abs(figs[k]));
            if (same) return i;
        }
        return -1;
    }

    // Do FM's figure and the one of our read say the same? A share is one of 100 or of 1
    private static bool Level(double fm, float ours) => Known(ours) && (Math.Abs(fm - ours) <= Math.Max(0.06, Math.Abs(fm) * 0.02) || ours <= 1f && Math.Abs(fm - ours * 100) <= 0.6);

    // Which of these players the figures are of, by place in the list; -1: not known. named: is it the one the tile's sentence names?
    internal static int Whose(IReadOnlyList<(string Short, string Name, double Value)> figs, IReadOnlyList<float[]> rows, Func<int, bool> named)
    {
        var known = figs.Select(f => (Of: For(f.Short, f.Name), f.Value)).Where(f => f.Of != null && !f.Of.Total && !f.Of.Few).ToList();
        int best = -1, most = 0, second = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] == null) continue;
            int n = known.Count(f => f.Value != 0 && Level(f.Value, f.Of.Get(rows[i])));
            if (named(i)) n += 100;
            if (n > most) { second = most; most = n; best = i; } else if (n > second) second = n;
        }
        // named alone, or level in half of the figures and in more than anybody else
        return most >= 100 ? (second >= 100 ? -1 : best) : most >= 3 && most * 2 >= known.Count(f => f.Value != 0) && most > second ? best : -1;
    }

    // What stands in the slice of a figure that can't be ranked for this keeper (penalties saved %, with under three faced or under five such keepers in the
    // league; Nathan 25 Dec 2026: "Replace it, don't just remove"): the first of these the pizza doesn't show yet and that has a rank
    private static readonly (string Short, string Name, string Key)[] Spare = { ("xGP/90", "Expected Goals Prevented per 90", "xGP"), ("Pr Passes/90", "Progressive Passes per 90", "Prog"), ("Poss W/90", "Possession Won per 90", "PossW") };
    internal static (string Short, string Name, float Value)? Instead(IReadOnlyList<(string Short, string Name)> shown, float[] own, IReadOnlyList<float[]> peers)
    {
        var has = shown.Select(f => For(f.Short, f.Name)).ToList();
        foreach (var (s, n, k) in Spare)
        {
            var of = For(s, "");
            if (!has.Contains(of) && Place(of, own, peers) != null) return (s, n, own[ScoreRule.At(k)]);
        }
        return null;
    }

    // A figure's percentile among the peers' rows, and the middle one of theirs. Null: under Guards.TooFewPeers have it, or all the same
    internal static (int Pct, float Median, int Of)? Place(Of f, float[] own, IReadOnlyList<float[]> peers)
    {
        if (f == null || own == null || peers == null) return null;
        float v = f.Get(own); if (!Known(v)) return null;
        var all = peers.Select(f.Get).Where(Known).OrderBy(x => x).ToList();
        if (all.Count < Guards.TooFewPeers || all[0] == all[^1]) return null;
        return (Scale.Percentile(all, v, f.Low, 1e-6f), all[all.Count / 2], all.Count);
    }
}
