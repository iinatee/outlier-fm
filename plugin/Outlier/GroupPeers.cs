using System.Collections.Generic;

namespace Outlier;

// The league's players with enough minutes by their part of the team (GroupRule), for the Data Hub's percentiles. Made from the league read when first asked
// for, and again after the next read. Player Analytics needs none of it: FM's graphs have just these players.
internal static class GroupPeers
{
    private static PeerPool _home, _pool;
    private static int _notes;

    internal static PeerPool Pool
    {
        get
        {
            if (ReferenceEquals(_home, League.Home)) return _pool;
            _home = League.Home; _pool = new PeerPool(_home.League, true);
            var said = new List<string>();
            foreach (string key in GroupRule.Keys)
            {
                var rows = new List<float[]>();
                foreach (var t in League.Templates) if (GroupRule.Of(t.Short) == key && _home.Rows(t.Short) is { } r) rows.AddRange(r);
                if (rows.Count == 0) continue;
                _pool.Set(key, rows, League.Measures.Length); said.Add($"{rows.Count} {Guards.Group(key)}");
            }
            if (said.Count > 0 && _notes++ < 6) Out.Line($"grouppeers: {string.Join(", ", said)} to compare with in the Data Hub");
            return _pool;
        }
    }

    internal static string Key(League.Template t) => t == null ? null : GroupRule.Of(t.Short);
    internal static int Count(League.Template t) => Key(t) is { } k ? Pool.Count(k) : 0;
    internal static int? Pct(League.Template t, int measure, float v) => Key(t) is { } k ? Pool.Pct(k, measure, v, League.Measures[measure].LowerIsBetter) : null;

    // A squad player's two best key measures and weakest, among their part of the team
    internal static (List<(string Label, int Pct)> Top, List<(string Label, int Pct)> Low) Stand(Squad.Player p)
    {
        var (top, low) = (new List<(string, int)>(), new List<(string, int)>());
        if (p.Template == null) return (top, low);
        var w = League.View(p.Template).W; int n = League.Measures.Length, k = 0;
        var (lab, pc, wt) = (new string[n], new int[n], new int[n]);
        for (int i = 0; i < n; i++) if (w[i] != 0 && Pct(p.Template, i, p.Values[i]) is { } at) { lab[k] = League.Measures[i].Label; pc[k] = at; wt[k++] = w[i]; }
        Guards.StandOut(lab, pc, wt, k, top, low);
        return (top, low);
    }
}
