using System.Linq;

namespace Outlier;

// 0.13: what is under the mouse on a data score, as drawn (Fm Skin/screens/data-score/v1): how many of the position the player
// beats, then the areas that make it, each with its share and where the player stands in it (ScoreRule).
internal static class ScoreTip
{
    // t: the player's own position, whose players they are ranked among; w: whose shares (the lens or role in use; null: t's)
    internal static Tip.Info Of(string name, League.Template t, float[] values, League.Template w = null, PeerPool pool = null)
    {
        if (t == null || values == null) return null;
        pool ??= League.Home;
        return Of(name, t.Short, pool.ForScore(t.Short, values), values[League.Measures.Length + 1], w ?? t, pool);
    }

    internal static Tip.Info Of(string name, string pos, int[] figs, float minutes, League.Template w, PeerPool pool)
    {
        if (pool?.Score(pos, figs, minutes, w.Short) is not { } s) return null;
        var i = new Tip.Info { Title = string.IsNullOrEmpty(name) ? "Data score" : name, Accent = Colour(s.Score), Big = s.Score.ToString(), Lead = ScoreRule.Means(s.Score, pos, pool.League) + (w.Short == pos ? "" : $", scored as {w.Name}") };
        foreach (var (a, share, score) in pool.Areas(pos, figs, minutes, w.Short)) i.Bars.Add((ScoreRule.Names[(int)a], share, score));
        i.Note = $"The share is how much an area counts. {s.Counted} figures in all" + (minutes > 0 && minutes < 900 ? $"; {(int)minutes} minutes so far, and the fewer they are, the closer it stays to the middle." : ".");
        return i;
    }

    internal static UnityEngine.Color Colour(int score) => KeyFindings.Hex(Scale.Band(score));
}
