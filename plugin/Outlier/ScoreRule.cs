using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The data score (Nathan 23 Dec 04:45 to 04:54: goalkeepers "disproportionately high", no outfield player above 70, "It likely
// needs to be much more comprehensive"; "Build it as drawn", Fm Skin/screens/data-score/v1). No Unity or FM types, so
// Outlier.Tests checks it.
//
// Until 0.12 it was the weighted mean of a handful of percentiles. A mean of eleven figures that have little to do with one
// another lies near 50 for everybody (14 of the Eredivisie's 211 outfield players reached 70, none 80); a keeper's four go up
// and down together, so theirs ran from 5 to 97. Now:
//  1. each figure is ranked among the players of the same position in the player's own league (PeerPool), as before;
//  2. the ranks make areas (finishing, passing...), and the areas the raw score, by the position's shares;
//  3. few minutes pull it towards the middle: half of its distance counts at 300 minutes, three quarters at 900;
//  4. the score is where that stands among the position's players: about how many in 100 of them the player beats.
// The weights that pick what a pizza or a table shows (League.Template.W) are a different thing and stay as they were.
internal static class ScoreRule
{
    // ---- what is asked of FM a player ------------------------------------------------------------------------------------

    internal const int Outfield = 1, Keeper = 2, Both = 3;

    internal sealed class Raw
    {
        public readonly string Key, Field, Label, Short; public readonly int For; public readonly bool Low;
        public Raw(string key, string field, string label, string brief, int whose, bool low) { Key = key; Field = field; Label = label; Short = brief; For = whose; Low = low; }
    }

    private static Raw R(string key, string field, string label, int whose = Outfield, string brief = null, bool low = false) => new(key, field, label, brief ?? label, whose, low);
    private const string Season = "SeasonStatsSelectedCompetitionsData.";

    // In League.Measures' order: the first 18 are those shown everywhere, the rest are for the score (a keeper's pizza shows
    // some of them too). A total (mistakes, cards) is made one per 90 minutes by the figure that uses it.
    internal static readonly Raw[] Raws =
    {
        R("xG", "ExpectedGoalsPer90", "xG"), R("Sh", "ShotsPer90", "Shots"), R("xA", "ExpectedAssistsPer90", "xA"),
        R("KP", "KeyPassesPer90", "Key passes", brief: "KP"), R("Cr", "OpenPlayCrossesCompletedPer90", "Crosses"),
        R("Prog", "ProgressivePassesPer90", "Prog. passes", Both, "Prog P"), R("Drb", "DribblesMadePer90", "Dribbles", brief: "Drb"),
        R("Pas", "PassCompletedPer90", "Passes", Both), R("Pas%", Season + "PassCompletionPercentage", "Pass %", Both),
        R("Press", "PressuresCompletedPer90", "Pressures", brief: "Press"), R("PossW", "PossessionWonPer90", "Poss. won", Both, "Poss W"),
        R("Tck", "TacklesCompletedPer90", "Tackles", brief: "Tck"), R("Int", "InterceptionsPer90", "Interceptions", Both, "Int"),
        R("Hdr", "HeadersCompletedPer90", "Headers won", brief: "Hdr W"), R("Hdr%", Season + "HeaderCompletionPercentage", "Header %", brief: "Hdr %"),
        R("xGP", "ExpectedGoalsPreventedPer90", "xG prevented", Keeper, "xGP"), R("Sv%", "TotalSavePercentage", "Save %", Keeper, "Sv %"),
        R("CS", "CleanSheetsPer90", "Clean sheets", Keeper, "CS"),

        R("npxG", "NonPenaltyExpectedGoalsPer90", "Non-pen. xG"), R("G", "GoalsPer90", "Goals"), R("SoT", "ShotsOnTargetPer90", "On target"),
        R("Ast", "AssistsPer90", "Assists"), R("CC", "ChancesCreatedPer90", "Chances created"), R("OKP", "OpenPlayKeyPassesPer90", "Open-play KP"),
        R("CrA", "OpenPlayCrossesAttemptedPer90", "Crosses attempted"), R("Lost", "PossessionLostPer90", "Poss. lost", low: true),
        R("FW", Season + "FoulsAgainstPer90", "Fouls won"), R("PrsA", "PressuresAttemptedPer90", "Pressures attempted"),
        R("Spr", "SprintsPer90", "Sprints"), R("Dist", "DistanceRanPer90", "Distance"),
        R("Tck%", Season + "TackleCompletionPercentage", "Tackle %"), R("KTck", "KeyTacklesPer90", "Key tackles"),
        R("Clr", "ClearancesPer90", "Clearances", Both), R("Blk", "BlocksPer90", "Blocks"), R("KHdr", "KeyHeadersPer90", "Key headers"),
        R("Fls", Season + "FoulsPer90", "Fouls", low: true), R("Mis", Season + "GoalMistakes", "Mistakes", Both, low: true),
        R("YC", Season + "YellowCards", "Yellow cards", low: true), R("RC", "RedCards", "Red cards", low: true),
        R("xSv%", "TotalExpectedSavePercentage", "Expected save %", Keeper), R("Held%", Season + "SavesHeldPercentage", "Saves held %", Keeper, "Held %"),
        R("Con", "ConcededPer90", "Conceded", Keeper, low: true), R("Sav", "TotalSavesPer90", "Saves", Keeper),
        // for Key Findings' pizza of a keeper (PeerScaleRule), in no score. The penalties are the season's totals
        R("PenF", "PenaltiesFaced", "Penalties faced", Keeper), R("PenS", "PenaltiesSaved", "Penalties saved", Keeper),
    };

    internal const int Shown = 18;      // the first ones are on screens for every player

    // Asked of what FM calls the selected competitions: in every log so far the league's games (11 of a keeper's 17). The figures a 90 are of all competitions
    internal static bool OfLeague(int i) => Raws[i].Field.StartsWith(Season, StringComparison.Ordinal);

    // A season's appearances as FM writes them, "3 (8)" being 11; NaN: none in it
    internal static float Games(string s)
    {
        var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"^\s*(\d+)\s*(?:\((\d+)\))?\s*$");
        return m.Success ? int.Parse(m.Groups[1].Value) + (m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0) : float.NaN;
    }

    // Appearances and average rating for a table that has the minutes and figures of all competitions beside them: those of all competitions too. FM's league
    // figures stand in where it gives no others, or fewer games than the league's (a player who came during the season)
    internal static (float Apps, float Rating) InAll(float all, float allRating, float league, float leagueRating)
    {
        bool whole = !float.IsNaN(all) && (float.IsNaN(league) || all >= league);
        bool rated = whole && !float.IsNaN(allRating) && allRating > 0f;
        return (whole ? all : league, rated ? allRating : leagueRating);
    }

    internal static int At(string key)
    {
        for (int i = 0; i < Raws.Length; i++) if (Raws[i].Key == key) return i;
        throw new ArgumentException("no such figure: " + key);
    }

    // Is raw figure i asked for a player of this position? pos: FM's mask of the player's best position
    internal static bool Asked(int i, int pos) => (Raws[i].For & ((pos & 1) != 0 ? Keeper : Outfield)) != 0;

    // Has everything come that the player's kind is judged by? row: the figures in Raws' order, the position, the minutes (NaN:
    // not answered). A page that asks for all of them waits no longer than this: whether FM answers a keeper's figure for a
    // striker makes no odds to it.
    internal static bool Had(float[] row)
    {
        int n = Raws.Length;
        if (float.IsNaN(row[n]) || float.IsNaN(row[n + 1])) return false;
        int pos = float.IsInfinity(row[n]) ? 0 : (int)row[n];
        for (int i = 0; i < n; i++) if (float.IsNaN(row[i]) && Asked(i, pos)) return false;
        return true;
    }

    // ---- the areas and their figures -------------------------------------------------------------------------------------

    internal enum Area { Finishing, Creating, Crossing, Passing, Ball, Running, Winning, Box, Air, Discipline, Stopping, WithBall, Reliable, Handling, Out, Line }

    internal static readonly string[] Names =
    {
        "Finishing", "Creating", "Crossing", "Passing", "Ball carrying", "Pressing and work rate", "Winning possession", "Defending the box", "Aerial", "Discipline",
        "Shot stopping", "Distribution", "Reliability", "Handling", "Preventing goals", "Sweeping",
    };

    internal sealed class Fig
    {
        public readonly string Key; public readonly Area In; public readonly int Weight; public readonly bool Low; public readonly Func<float[], float> Of;
        public Fig(string key, Area a, int weight, Func<float[], float> of, bool low) { Key = key; In = a; Weight = weight; Of = of; Low = low; }
    }

    private static bool Known(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    private static Func<float[], float> Get(string key) { int i = At(key); return r => r[i]; }
    private static Func<float[], float> Else(string key, string other) { int i = At(key), j = At(other); return r => Known(r[i]) ? r[i] : r[j]; }
    // a share of tries that came off: none without a try
    private static Func<float[], float> Of(string won, string tried) { int i = At(won), j = At(tried); return r => Known(r[i]) && r[j] > 0f ? Math.Min(r[i] / r[j], 1f) : float.NaN; }
    // a success rate as FM gives it, left at 0 where it has none (OfferFigures.Rate)
    private static Func<float[], float> Rate(string rate, string won) { int i = At(rate), j = At(won); return r => OfferFigures.Rate(r[i], r[j]); }
    private static float Hundred(float v) => v > 0f && v <= 1f ? v * 100f : v;

    private static float Minutes(float[] row) => row.Length > Raws.Length + 1 ? row[Raws.Length + 1] : float.NaN;
    private static Func<float[], float> Per90(string total) { int i = At(total); return r => Known(r[i]) && Minutes(r) > 0f ? r[i] * 90f / Minutes(r) : float.NaN; }

    private static readonly int G_ = At("G"), Xg_ = At("xG"), Sh_ = At("Sh"), Sv_ = At("Sv%"), Xs_ = At("xSv%"), Yc_ = At("YC"), Rc_ = At("RC"), Held_ = At("Held%");
    private static float Above(float[] r) => Known(r[G_]) && Known(r[Xg_]) ? r[G_] - r[Xg_] : float.NaN;
    private static float AShot(float[] r) => Known(r[Xg_]) && r[Sh_] > 0f ? r[Xg_] / r[Sh_] : float.NaN;
    private static float Saved(float[] r) => Known(r[Sv_]) && Known(r[Xs_]) && r[Xs_] > 0f ? Hundred(r[Sv_]) - Hundred(r[Xs_]) : float.NaN;
    private static float Cards(float[] r) => Known(r[Yc_]) && Minutes(r) > 0f ? (r[Yc_] + 3f * (Known(r[Rc_]) ? r[Rc_] : 0f)) * 90f / Minutes(r) : float.NaN;
    private static float Held(float[] r) { return r[Held_] > 0f ? r[Held_] : float.NaN; }

    private static Fig F(Area a, string key, int weight, Func<float[], float> of = null, bool low = false) => new(key, a, weight, of ?? Get(key), low);

    internal static readonly Fig[] Figs =
    {
        F(Area.Finishing, "npxG", 3, Else("npxG", "xG")), F(Area.Finishing, "G", 2), F(Area.Finishing, "Sh", 1), F(Area.Finishing, "SoT%", 1, Of("SoT", "Sh")),
        F(Area.Finishing, "xG/Sh", 1, AShot), F(Area.Finishing, "G-xG", 1, Above),
        F(Area.Creating, "xA", 3), F(Area.Creating, "OKP", 2, Else("OKP", "KP")), F(Area.Creating, "CC", 2), F(Area.Creating, "Ast", 1),
        F(Area.Crossing, "Cr", 3), F(Area.Crossing, "Cr%", 2, Of("Cr", "CrA")),
        F(Area.Passing, "Prog", 3), F(Area.Passing, "Pas%", 2, Rate("Pas%", "Pas")), F(Area.Passing, "Pas", 1),
        F(Area.Ball, "Drb", 3), F(Area.Ball, "Lost", 2, low: true), F(Area.Ball, "FW", 1),
        F(Area.Running, "Press", 3), F(Area.Running, "Press%", 1, Of("Press", "PrsA")), F(Area.Running, "Spr", 1), F(Area.Running, "Dist", 1),
        F(Area.Winning, "Tck", 2), F(Area.Winning, "Tck%", 2, Rate("Tck%", "Tck")), F(Area.Winning, "Int", 2), F(Area.Winning, "PossW", 2), F(Area.Winning, "KTck", 1),
        F(Area.Box, "Clr", 2), F(Area.Box, "Blk", 2),
        F(Area.Air, "Hdr", 2), F(Area.Air, "Hdr%", 3, Rate("Hdr%", "Hdr")), F(Area.Air, "KHdr", 1),
        F(Area.Discipline, "Mis", 3, Per90("Mis"), true), F(Area.Discipline, "Fls", 2, low: true), F(Area.Discipline, "Cards", 1, Cards, true),

        F(Area.Stopping, "xGP", 3), F(Area.Stopping, "Sv+", 3, Saved), F(Area.Stopping, "Sv%", 1),
        F(Area.WithBall, "Pas%", 2, Rate("Pas%", "Pas")), F(Area.WithBall, "Prog", 2), F(Area.WithBall, "Pas", 1),
        F(Area.Reliable, "Mis", 3, Per90("Mis"), true),
        F(Area.Handling, "Held%", 2, Held),
        F(Area.Out, "Con", 1, low: true), F(Area.Out, "CS", 1),
        F(Area.Line, "PossW", 1), F(Area.Line, "Int", 1), F(Area.Line, "Clr", 1),
    };

    // ---- each position's shares of the areas, in %, as approved on 23 Dec 04:54; a role's the same way --------------------

    private static readonly Dictionary<string, int[]> Shares = new()
    {
        //              Fin Cre Crs Pas Bal Run Win Box Air Dis
        ["CB"] = Row(0, 0, 0, 15, 5, 7, 25, 15, 22, 11),
        ["FB"] = Row(0, 12, 15, 12, 10, 10, 22, 5, 5, 9),
        ["DM"] = Row(0, 8, 0, 22, 8, 12, 28, 7, 7, 8),
        ["CM"] = Row(8, 17, 0, 22, 10, 13, 18, 0, 4, 8),
        ["W"] = Row(20, 22, 12, 6, 22, 10, 5, 0, 0, 3),
        ["AM"] = Row(20, 27, 3, 14, 16, 10, 6, 0, 0, 4),
        ["ST"] = Row(45, 15, 0, 5, 12, 10, 0, 0, 10, 3),
        //              Stopping WithBall Reliable Handling Out Line
        ["GK"] = Row(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 45, 15, 12, 10, 10, 8),

        ["BPD"] = Row(0, 5, 0, 35, 10, 5, 18, 7, 12, 8),
        ["STP"] = Row(0, 0, 0, 5, 0, 10, 30, 20, 27, 8),
        ["WB"] = Row(3, 20, 22, 12, 14, 12, 10, 0, 2, 5),
        ["DLP"] = Row(0, 15, 0, 45, 7, 8, 13, 2, 2, 8),
        ["BWM"] = Row(0, 0, 0, 10, 3, 22, 42, 8, 7, 8),
        ["B2B"] = Row(10, 12, 0, 16, 10, 20, 18, 2, 6, 6),
        ["AP"] = Row(8, 35, 3, 27, 17, 4, 2, 0, 0, 4),
        ["IF"] = Row(35, 20, 0, 5, 25, 10, 0, 0, 0, 5),
        ["SS"] = Row(38, 18, 0, 8, 18, 13, 2, 0, 0, 3),
        ["TF"] = Row(32, 12, 0, 8, 5, 8, 0, 0, 32, 3),
        ["POA"] = Row(70, 8, 0, 3, 8, 4, 0, 0, 5, 2),
        ["PF"] = Row(30, 12, 0, 4, 8, 36, 7, 0, 0, 3),
    };
    private static int[] Row(params int[] s) { var r = new int[Names.Length]; Array.Copy(s, r, s.Length); return r; }

    internal static int[] Share(string set) => set != null && Shares.TryGetValue(set, out var s) ? s : null;
    internal static IEnumerable<string> Sets => Shares.Keys;

    // ---- the score -------------------------------------------------------------------------------------------------------

    internal const float HalfAt = 300f;     // minutes at which half of the distance from the middle counts
    private const double Least = 1.0 / 3;   // of the shares: a player FM has less of has no score

    // A player's percentile in each figure as the raw score, before it is set among the others. p: a percentile a figure, -1
    // none. NaN: FM has figures for under a third of the shares. counted: how many figures are in it.
    internal static double Of(int[] p, int[] shares, float minutes, out int counted)
    {
        counted = 0;
        double num = 0, den = 0;
        int f = 0;
        // the figures stand by area
        while (f < Figs.Length)
        {
            int a = (int)Figs[f].In, n = 0;
            double x = 0, w = 0;
            for (; f < Figs.Length && (int)Figs[f].In == a; f++) if (p[f] >= 0) { x += Figs[f].Weight * p[f]; w += Figs[f].Weight; n++; }
            if (shares[a] <= 0 || w <= 0) continue;
            num += shares[a] * (x / w); den += shares[a]; counted += n;
        }
        return den < 100 * Least ? double.NaN : Pulled(num / den, minutes);
    }

    // One area alone, NaN where FM has none of its figures
    internal static double Of(int[] p, Area a, float minutes)
    {
        double x = 0, w = 0;
        for (int f = 0; f < Figs.Length; f++) if (Figs[f].In == a && p[f] >= 0) { x += Figs[f].Weight * p[f]; w += Figs[f].Weight; }
        return w <= 0 ? double.NaN : Pulled(x / w, minutes);
    }

    private static double Pulled(double raw, float minutes)
    {
        double m = Known(minutes) && minutes > 0 ? minutes : HalfAt;
        return (raw - 50) * m / (m + HalfAt);
    }

    // A group's middle and spread; Spread 0: nothing to stand among
    internal readonly struct Scale_
    {
        public readonly double Mean, Spread;
        public Scale_(double mean, double spread) { Mean = mean; Spread = spread; }
    }

    internal static Scale_ Over(IEnumerable<double> raw)
    {
        int n = 0; double sum = 0, sq = 0;
        foreach (double x in raw) if (!double.IsNaN(x)) { n++; sum += x; sq += x * x; }
        if (n < Guards.TooFewPeers) return default;
        double mean = sum / n;
        return new Scale_(mean, Math.Sqrt(Math.Max(0, sq / n - mean * mean)));
    }

    // Where a raw score stands in its group, 0 to 100
    internal static double Stands(double raw, Scale_ s) => double.IsNaN(raw) || s.Spread < 1e-6 ? double.NaN : 100 * Normal((raw - s.Mean) / s.Spread);
    internal static int Whole(double score) => Math.Clamp((int)Math.Round(score), 1, 99);

    // The share of a normal spread that lies below z (Abramowitz and Stegun 26.2.17, right to 7 places)
    private static double Normal(double z)
    {
        double t = 1 / (1 + 0.2316419 * Math.Abs(z));
        double tail = Math.Exp(-z * z / 2) * 0.3989422804014327 * t * (0.319381530 + t * (-0.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
        return z >= 0 ? 1 - tail : tail;
    }

    // ---- in words --------------------------------------------------------------------------------------------------------

    internal static string Means(int score, string pos, string league) => $"Better than about {score} in 100 {Guards.Group(pos)} in {(string.IsNullOrEmpty(league) ? "the league" : league)}";

    // The areas of a set of shares, the biggest first
    internal static List<(Area Area, int Share)> Areas(string set)
    {
        var s = Share(set);
        return s == null ? new() : Enumerable.Range(0, s.Length).Where(i => s[i] > 0).OrderByDescending(i => s[i]).ThenBy(i => i).Select(i => ((Area)i, s[i])).ToList();
    }
}
