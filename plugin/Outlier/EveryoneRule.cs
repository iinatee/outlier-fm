using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// In the Data Hub a player is compared with every player of the league, whatever the position (the owner, 1 Jan 2027, on 0.54: "Data hub comparisons
// should compare statistics amongst ALL players, not just players in the same position. Overall performance is more relevant than the player's role.").
// FM gives its Player Analytics graphs only the players of a tile's own group ("TACKLING - MIDFIELDERS"), so the dots come from Outlier's read of the
// league. Here: which of that read's figures a graph's axis shows, whether the graph is about that league and season at all, and the words that say who a
// player is compared with. A figure FM keeps for goalkeepers alone (saves) still has only goalkeepers to compare. No Unity or FM types here: it is tested.
internal static class EveryoneRule
{
    internal const string Key = "ALL";          // the pool's name for all positions together (PeerPool)
    internal const int Fewest = 20;             // fewer dots than that is no league

    private static bool Known(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    private static readonly int Mins = ScoreRule.Raws.Length + 1, Pos = ScoreRule.Raws.Length;
    private static PeerScaleRule.Of One(string key, bool low = false) { int i = ScoreRule.At(key); return new(r => r[i], low) { League = ScoreRule.OfLeague(i) }; }
    private static float Hundred(float v) => v > 0f && v <= 1f ? v * 100f : v;
    // what was tried, from what came off and the share of it that did
    private static PeerScaleRule.Of Tried(string won, string rate)
    {
        int w = ScoreRule.At(won), s = ScoreRule.At(rate);
        return new(r => Known(r[w]) && Known(r[s]) && r[s] > 0f ? r[w] / (Hundred(r[s]) / 100f) : float.NaN, false);
    }
    private static PeerScaleRule.Of Each(string what, string of, float times = 1f)
    {
        int w = ScoreRule.At(what), o = ScoreRule.At(of);
        return new(r => Known(r[w]) && r[o] > 0f && Known(r[o]) ? times * r[w] / r[o] : float.NaN, false);
    }

    private static readonly PeerScaleRule.Of Conversion = Each("G", "Sh", 100f);      // one of 100 already: 1 is one goal in a hundred shots, not all of them

    // The axes of FM's Player Analytics that Key Findings' pizzas don't have (PeerScaleRule), in LeagueFigures.Norm's letters
    private static readonly Dictionary<string, PeerScaleRule.Of> Axes = Build(
        (Tried("Tck", "Tck%"), "Tackles Attempted/90 Minutes"), (Tried("Hdr", "Hdr%"), "Headers Attempted/90 Minutes"),
        (new PeerScaleRule.Of(r => OfferFigures.Rate(r[ScoreRule.At("Hdr%")], r[ScoreRule.At("Hdr")]), false) { League = true }, "Headers Won Ratio (%)|Headers Won (%)"),
        (One("CrA"), "Crosses Attempted/90 Minutes"), (PeerScaleRule.For("Cr %", ""), "Cross Completion %"),
        (One("Lost", true), "Possession Lost/90 Minutes"), (One("Dist"), "Distance Covered/90 Minutes"), (One("Spr"), "High Intensity Sprints/90 Minutes"),
        (One("SoT"), "Shots on Target/90 Minutes"), (Each("xG", "Sh"), "Expected Goals per Shot"), (Conversion, "Conversion Rate (%)"),
        (new PeerScaleRule.Of(r => Known(r[ScoreRule.At("xGP")]) && Known(r[Mins]) ? r[ScoreRule.At("xGP")] * r[Mins] / 90f : float.NaN, false), "Expected Goals Prevented"));

    private static Dictionary<string, PeerScaleRule.Of> Build(params (PeerScaleRule.Of F, string Names)[] all)
    {
        var d = new Dictionary<string, PeerScaleRule.Of>();
        foreach (var (f, names) in all)
            foreach (string n in names.Split('|')) { d[LeagueFigures.Norm(n)] = f; d[LeagueFigures.Norm(n.Replace("/90 Minutes", "/90"))] = f; }
        return d;
    }

    // The league read's figure an axis shows. Null: Outlier doesn't read it, and the graph stays as FM gives it
    internal static PeerScaleRule.Of On(string axis) => string.IsNullOrWhiteSpace(axis) ? null : Axes.TryGetValue(LeagueFigures.Norm(axis), out var f) ? f : PeerScaleRule.For("", axis) ?? (axis.TrimEnd().EndsWith("/90") ? PeerScaleRule.For("", axis.TrimEnd() + " Minutes") : null);

    // A player's figure as that axis prints it; NaN: none
    internal static float At(PeerScaleRule.Of f, string axis, float[] row)
    {
        float v = f == null || row == null ? float.NaN : f == Conversion ? f.Get(row) : PeerScaleRule.Print(axis, f.Get(row));
        return Known(v) ? v : float.NaN;
    }

    // Is a graph's line ("Premier League, This Season") about this season of the league that was read? A graph with no line is as FM opens it, which is that
    internal static bool Here(string line, string league)
    {
        string s = (line ?? "").Trim();
        if (s == "") return true;
        int cut = s.LastIndexOf(',');
        if (cut < 0 || LeagueFigures.Norm(s.Substring(cut + 1)) != "thisseason") return false;
        return string.IsNullOrEmpty(league) || LeagueFigures.Norm(s.Substring(0, cut)) == LeagueFigures.Norm(league);
    }

    // Who has this figure: everybody, or only those whose job it is
    internal static string Who(IReadOnlyList<float[]> rows, Func<float[], float> of)
    {
        bool keepers = false, others = false;
        foreach (var r in rows)
        {
            if (!Known(of(r))) continue;
            if (Keeper(r)) keepers = true; else others = true;
            if (keepers && others) return "players";
        }
        return keepers ? "goalkeepers" : others ? "outfield players" : "players";
    }
    internal static bool Keeper(float[] r) => r.Length > Pos && Known(r[Pos]) && ((int)r[Pos] & 1) != 0;

    // The line of an opened graph: whose dots these are, and of which games
    // rates: one of the two figures is a share, which FM keeps of the league's games only
    internal static string Line(string league, int men, string who, int minutes, bool rates) =>
        $"{(string.IsNullOrEmpty(league) ? "Your league" : league)}, {men} {who} with {minutes}+ minutes, All competitions{(rates ? " (success rates: league games)" : "")}";
}
