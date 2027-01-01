using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The columns of the lists that draw themselves on FM's pages (Contracts, Finances > Wages, Transfer History), as the player chooses them (ColumnRule). Until something is chosen each
// stands as it always has. A column of any player's (PlayerCols) is asked of FM by ColumnRead. No Unity or FM types here (ColumnTests).
internal static class OwnCols
{
    private static ListCol C(string key, string name, string head, float want, float least, string group, sbyte align = -1, float grows = 0, float most = 0, string tells = "") =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = Math.Max(want, grows > 0 ? 0 : Head(head == "" ? name : head)), Least = Math.Max(least, grows > 0 ? 0 : Head(head == "" ? name : head)), Align = align, Grows = grows, Most = most, Tells = tells };
    private static float Head(string s) => (float)Math.Ceiling(Sheet.Wide(s, 12, true)) + 14;

    // Columns of any player's between a list's own, which stand side by side: letters of a size, and what is before them. read: with Outlier's figures, which are of one's own players only
    internal static IEnumerable<ListCol> Any(float size, float pad, bool read) => PlayerCols.Right.Where(c => read || !(c.As is ColAs.Score or ColAs.Stat or ColAs.Sum)).Select(c =>
    { float k = size / 13, h = (float)Math.Ceiling(Sheet.Wide(c.Heading, 12, true)) + pad + 4; return c.As_(Math.Max(c.Want * k + pad + 4, h), Math.Max(c.Least * k + pad + 4, h)); });
    internal static bool Asked(ListCol c) => c.As != ColAs.Page;
    internal const float Pad = 14;

    // ---- Recruitment > Contracts: the wages of five seasons are one column; without it the sums under the list go too

    internal static readonly ColList OfContracts = new("contracts", new[] { "name", "age", "expires", "seasons", "share" }, new[]
    {
        C("name", "Player", "", 290, 200, PlayerCols.Player, grows: 0.0001f, most: 340), C("age", "Age", "", 48, 44, PlayerCols.Player, 1), C("expires", "Contract ends", "", 118, 104, PlayerCols.Contract),
        C("seasons", "Wages by season", "", 700, 480, PlayerCols.Contract, 1, 1, 4000, "This season and the next four"), C("share", "Share of the wages now", "Share now", 128, 124, PlayerCols.Contract, 1),
    }.Concat(Any(13, Pad, true)));

    // ---- Finances > Wages, the players of a squad status

    internal static readonly ColList OfWages = new("wages", new[] { "name", "position", "age", "playing", "wage", "part", "advised", "expires", "left" }, new[]
    {
        C("name", "Player", "", 240, 190, PlayerCols.Player, grows: 1, most: 420), C("position", "Position", "", 120, 90, PlayerCols.Player), C("age", "Age", "", 60, 46, PlayerCols.Player, 1), C("playing", "Squad status", "", 170, 130, PlayerCols.Contract),
        C("wage", "Basic wage", "Basic", 110, 84, PlayerCols.Contract, 1), C("part", "Share of the group's wages", "Of the group", 170, 160, PlayerCols.Contract, 1), C("advised", "Share of the advised maximum", "Of advised maximum", 220, 164, PlayerCols.Contract, 1),
        C("expires", "Contract ends", "", 130, 100, PlayerCols.Contract, 1), C("left", "Years left on contract", "Years left", 110, 74, PlayerCols.Contract, 1),
    }.Concat(Any(13, Pad, true)));

    // ---- Recruitment > Transfer History: three lists, each with a choice of its own. The date comes before the name, so the name isn't the first

    internal const string Deal = "Transfer", Season = "This season";
    private static ColList Deals(string id, bool arrivals, bool fee) => new(id, new[] { "date", "name", "age", "position", "club", "apps", "goals", "assists", "average" }.Concat(fee ? new[] { "fee" } : Array.Empty<string>()).ToArray(), new[]
    {
        C("date", "Date", "", 70, 62, Deal), C("name", "Player", "", 210, 165, PlayerCols.Player, grows: 1, most: 320), C("age", "Age", "", 34, 34, PlayerCols.Player, 1), C("position", "Position", "", 104, 92, PlayerCols.Player),
        C("club", arrivals ? "Club they came from" : "Club they went to", arrivals ? "From" : "To", 180, 130, Deal, grows: 1, most: 300),
        C("apps", "Appearances", "Apps", 56, 50, Season, 1), C("goals", "Goals", "", 50, 44, Season, 1), C("assists", "Assists", "", 56, 50, Season, 1), C("average", "Average rating", "Rating", 58, 52, Season, 1),
        C("best", "Player of the match", "PoM", 50, 44, Season, 1), C("yellow", "Yellow cards", "Yellow", 54, 50, Season, 1), C("red", "Red cards", "Red", 44, 40, Season, 1),
    }.Concat(fee ? new[] { C("fee", "Fee", "", 92, 86, Deal, 1), C("addons", "Fee with every add-on", "With add-ons", 104, 96, Deal, 1), C("board", "Board verdict", "Board", 64, 54, Deal, 1) } : Array.Empty<ListCol>())
     .Concat(fee && !arrivals ? new[] { C("profit", "Profit", "", 92, 82, Deal, 1) } : Array.Empty<ListCol>()).Concat(Any(14, Pad, false)), "name");
    internal static readonly ColList DealsIn = Deals("deals-in", true, true), DealsSold = Deals("deals-sold", false, true), DealsLoan = Deals("deals-loan", false, false);
    internal static ColList Of(TransferPlan.Part p) => p switch { TransferPlan.Part.In => DealsIn, TransferPlan.Part.Sold => DealsSold, _ => DealsLoan };
    internal static string Key(TransferPlan.Col c) => c switch { TransferPlan.Col.Player => "name", TransferPlan.Col.Rating => "average", _ => c.ToString().ToLowerInvariant() };
    internal static TransferPlan.Col? Plain(string key) => key switch { "name" => TransferPlan.Col.Player, "average" => TransferPlan.Col.Rating, _ => Enum.GetValues<TransferPlan.Col>().Where(c => Key(c) == key).Select(c => (TransferPlan.Col?)c).FirstOrDefault() };

    // ---- where they stand: side by side, what Fit leaves between two goes to the one before

    internal static List<ColAt> Placed(IEnumerable<ListCol> chosen, float width)
    {
        var at = ColumnRule.Fit(chosen, width, 0, false); for (int i = 0; i + 1 < at.Count; i++) at[i] = at[i] with { W = at[i + 1].X - at[i].X }; return at;
    }
    internal static string At(IReadOnlyList<ColAt> cols, float x) { foreach (var c in cols) if (x >= c.X && x < c.X + c.W) return c.C.Key; return ""; }

    // A list in the order of a column; what has no value is last, and equals stay as they stood
    internal static List<T> Sorted<T>(IEnumerable<T> all, Func<T, ColVal> of, bool low, bool back)
    {
        var l = ColumnRule.Sorted(all, of, low); if (!back) return l; var has = l.Where(m => of(m) is { } v && (v.Any || !double.IsNaN(v.Num))).ToList(); has.Reverse(); return has.Concat(l.Where(m => !(of(m) is { } v && (v.Any || !double.IsNaN(v.Num))))).ToList();
    }
}
