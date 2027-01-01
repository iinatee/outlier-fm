using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitPlan;

namespace Outlier;

// The columns of the data list in Player Database as the player chooses them (ColumnRule; after 0.53: "right click and add/remove columns at will"). Until then they are RecruitPlan.Columns':
// those go with the positions that are picked, so the first change starts from what is shown at that moment (ColumnBook.Comes). A measure stands as it always has here, with its bar; whatever
// else there is of any player (PlayerCols) is asked of FM for the players on the screen, so the list can't be put in order by it. No Unity or FM types (ColumnTests).
internal static class DataCols
{
    private const float As15 = 15f / 13;      // the list's letters are larger than those PlayerCols is made for
    internal const float ExtraPad = 14;       // before what stands in a column of PlayerCols
    private static ListCol C(string key, string name, string head, float want, float least, string group, float grows = 0, float most = 0, string tells = "") =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = want, Least = least, Grows = grows, Most = most, Tells = tells };
    internal static readonly ColList OfData = new("players", new[] { "name", "club", "age", "minutes", "position", "score", "best1", "best2", "best3", "weak", "scouts", "value", "wage", "ends" }, new[]
    {
        C("name", "Player", "", 242, 214, PlayerCols.Player, 0.6f, 340), C("club", "Club", "", 196, 150, PlayerCols.Player, 0.4f, 280), C("age", "Age", "", 46, 42, PlayerCols.Player), C("position", "Position", "", 88, 70, PlayerCols.Player),
        C("minutes", "League minutes", "Mins", 50, 48, PlayerCols.Form), C("score", "Data score", "Score", 80, 62, PlayerCols.Ability, tells: "Outlier's score out of 100"), C("scouts", "Scouts' grade", "Scouts", 62, 58, PlayerCols.Ability),
        C("best1", "Strength", "", 154, 154, PlayerCols.Ability, tells: "What the player does best against the others in the position"), C("best2", "Second strength", "", 154, 154, PlayerCols.Ability), C("best3", "Third strength", "", 154, 154, PlayerCols.Ability), C("weak", "Weakness", "", 154, 154, PlayerCols.Ability),
        C("value", "Transfer value", "Value", 134, 126, PlayerCols.Contract), C("wage", "Wage", "", 72, 64, PlayerCols.Contract), C("ends", "Contract ends, year", "Ends", 62, 52, PlayerCols.Contract),
    }.Concat(PlayerCols.Right.Select(c => c.As == ColAs.Stat ? Measure(c) : c.As_(c.Want * As15 + ExtraPad + 4, c.Least * As15 + ExtraPad + 4))));
    // Wide enough for its heading, where that has no shorter one (Heading_), with the arrow
    private static ListCol Measure(ListCol c)
    {
        var r = ScoreRule.Raws[ScoreRule.At(c.Path)]; float head = r.Short != r.Label ? 0 : (float)Math.Ceiling(Sheet.Wide(r.Label, 12.5f, true) + 15 + HeadPad + 3);
        var m = c.As_(Math.Max(99, head), Math.Max(90, head)); m.Name = r.Label + (c.Path is "G" or "Ast" ? " every 90 minutes" : ""); return m;
    }

    // Is FM asked for it? The rest is in what the list has read
    internal static bool Asked(ListCol c) => c.As is not (ColAs.Page or ColAs.Score or ColAs.Stat or ColAs.Sum);

    internal static string Key(Column c) => c.Col switch
    {
        Col.Player => "name", Col.Mins => "minutes", Col.Pos => "position", Col.Best => "best" + (c.At + 1), Col.Measure => "s:" + ScoreRule.Raws[c.At].Key.ToLowerInvariant(), Col.Extra => c.Of.Key, _ => c.Col.ToString().ToLowerInvariant(),
    };
    private static Col? Plain(string key) => key switch
    {
        "name" => Col.Player, "club" => Col.Club, "age" => Col.Age, "minutes" => Col.Mins, "position" => Col.Pos, "score" => Col.Score, "scouts" => Col.Scouts, "value" => Col.Value, "wage" => Col.Wage, "ends" => Col.Ends, "weak" => Col.Weak, _ => null,
    };

    // The chosen columns in a width. They stand side by side without a gap: what Fit leaves between them goes to the one before
    internal static List<Column> Columns(IEnumerable<ListCol> chosen, float width)
    {
        var at = ColumnRule.Fit(chosen, width, 0, false); var o = new List<Column>(); int best = 0;
        for (int i = 0; i < at.Count; i++)
        {
            var (c, x, own) = at[i]; float w = i + 1 < at.Count ? at[i + 1].X - x : own;
            if (Plain(c.Key) is { } p) o.Add(new(p, 0, x, w)); else if (c.Key.StartsWith("best", StringComparison.Ordinal)) o.Add(new(Col.Best, best++, x, w)); else if (c.As == ColAs.Stat) o.Add(new(Col.Measure, ScoreRule.At(c.Path), x, w)); else o.Add(new(Col.Extra, 0, x, w, c));
        }
        return o;
    }
    internal static string At(IReadOnlyList<Column> cols, float x) { foreach (var c in cols) if (x >= c.X && x < c.X + c.W) return Key(c); return ""; }
    // The strengths stand in the order of the best, whichever of their columns are shown: which of the chosen ones it is that stands there, so that the menu takes that one away
    internal static string Meant(string key, IEnumerable<ListCol> shown) => key.StartsWith("best", StringComparison.Ordinal) ? shown.Where(c => c.Key.StartsWith("best", StringComparison.Ordinal)).ElementAtOrDefault(key[4] - '1')?.Key ?? key : key;

    // What the reading itself says under one of PlayerCols' (xG and xA together)
    internal static ColVal Sum(ListCol c, Who w)
    {
        float V(string key) { int i = ScoreRule.At(key); return i < w.V.Length ? w.V[i] : float.NaN; } float s = V(c.Path) + V(c.Also); return float.IsNaN(s) || float.IsInfinity(s) ? new() : new() { Text = s.ToString("0.00", Sheet.Inv), Num = s };
    }
}
