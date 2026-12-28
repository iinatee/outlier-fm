using System;
using System.Text.RegularExpressions;

namespace Outlier;

// What ProCon.cs works out without the game: the words of a pro's or con's hint, and how the squad list beside them is fitted.
internal static class ProConRule
{
    private static readonly Regex Link = new("\u0001[^\u0001\u0002]*\u0002([^\u0001]*)\u0001?"), Tag = new("<[^<>]{1,60}>"), Gaps = new(@"\s+");

    // FM's names in a sentence are links ("\x01<data>\x02Borowicz\x01"), and some words are in tags
    public static string Plain(string s) => Gaps.Replace(Tag.Replace(Link.Replace(s ?? "", "$1"), ""), " ").Trim();

    // The short words are the title, the sentence stands under them; where FM has the same words for both, they stand once
    public static (string Title, string Note) Words(string shortly, string sentence)
    {
        string a = Plain(shortly), b = Plain(sentence);
        if (a == "") return (b, null);
        return (a, b == "" || string.Equals(a.TrimEnd('.', '\u2026'), b.TrimEnd('.', '\u2026'), StringComparison.OrdinalIgnoreCase) ? null : b);
    }

    // Why the squad list is empty (test run of 0.48.0). FM ranks a player among your own by the scouting report on them, and gives no
    // list without one, however many you have in the position; with one, there is nobody. Not known: as FM's side of it says.
    public static string Nobody(bool? report) => report == false ? "Needs a scouting report" : "Nobody to compare with";

    public const float RowH = 23f;      // playerpage.SQUAD_H

    // how high the list may be: whole rows only
    public static float Height(float room) => float.IsNaN(room) || room < RowH ? 0f : (float)Math.Floor((room + 0.5f) / RowH) * RowH;

    // where the list has to stand for its row at (from its top) to be seen: as it is if it is, or that row last
    public static float Scroll(float now, float view, float at) => at < now - 0.5f ? at : at + RowH > now + view + 0.5f ? at + RowH - view : now;
}
