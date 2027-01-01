using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.DealRule;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// The columns Find Players' list can have of its own (FindList), besides those there are of any player (PlayerCols): what each says, and
// how a cell is drawn. Boxes only.
internal static class RecruitCols
{
    private static ListCol C(string key, string name, string head, float want, float least, sbyte align, string group, float grows = 0, bool low = false, string tells = "", float most = 0) =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = want, Least = least, Align = align, Grows = grows, Low = low, Tells = tells, Most = most };
    internal static readonly ListCol[] Own =
    {
        C("name", "Player", "", 222, 196, -1, PlayerCols.Player, 0.0001f, most: 330), C("found", "Found by", "", 92, 90, -1, PlayerCols.Player), C("age", "Age", "", 30, 28, 1, PlayerCols.Player, low: true),
        C("club", "Club", "", 104, 104, -1, PlayerCols.Player, 1, most: 260), C("position", "Position", "", 120, 92, -1, PlayerCols.Player), C("minutes", "League minutes", "Minutes", 58, 56, 1, PlayerCols.Form),
        C("ability", "Ability now and in time", "Ability", 88, 84, -1, PlayerCols.Ability, tells: "Current stars, and in outline what they may become"), C("score", "Data score", "Score", 50, 48, 1, PlayerCols.Ability, tells: "Outlier's score out of 100, in the position, from 300 league minutes on"),
        C("scouts", "Scouts' grade", "Scouts", 46, 46, 0, PlayerCols.Ability), C("rank", "Rank in your squad", "", 142, 134, -1, PlayerCols.Ability, low: true), C("report", "Last report", "", 92, 78, -1, PlayerCols.Ability, low: true, tells: "How long ago your scouts last reported"),
        C("value", "Transfer value", "Value", 108, 96, 1, PlayerCols.Contract), C("wage", "Wage", "", 56, 52, 1, PlayerCols.Contract), C("ends", "Contract ends, year", "Ends", 41, 38, 1, PlayerCols.Contract, low: true),
    };
    // Is FM asked for it? The rest is in the reading the page is made from
    internal static bool Asked(ListCol c) => c.As is not (ColAs.Page or ColAs.Score or ColAs.Stat or ColAs.Sum);

    // What stands under a column, as the list is put in order by it (and what it says, where the list doesn't draw it itself)
    internal static ColVal Of(Recruiting f, RecruitView v, Need n, Prospect p, ListCol c)
    {
        static ColVal S(string s) => new() { Text = s }; static ColVal N_(double x, string s = null) => double.IsNaN(x) ? new() : new() { Num = x, Text = s ?? N(x) };
        switch (c.Key)
        {
            case "name": return S(p.P.Name); case "for": return N_(f.Needs.IndexOf(n), n.At.Pill); case "found": return S(p.Ours ? "" : RecruitRule.Source(p.By).Text); case "age": return N_(p.Age); case "club": return S(p.Club.Name); case "position": return S(p.Words);
            case "minutes": return N_(p.Mins >= 0 ? p.Mins : double.NaN); case "ability": return N_(p.Now.Known ? p.Now.Value * 10 + (p.Could.Known ? p.Could.Value : 0) : double.NaN, p.Now.Key); case "score": return N_(p.Score < 0 ? double.NaN : p.Score);
            case "scouts": return N_(TransferPlan.GradeAt(p.Grade) is > 0 and var g ? g : double.NaN, p.Grade); case "rank": return RecruitRule.Among(n, p) is { } a ? N_(a.Place + (a.ByStars ? 0.5 : 0), Place(a)) : new();
            case "report": return p.Days < 0 ? new() : N_(p.Days, p.Days == 0 ? "Today" : p.Days == 1 ? "Yesterday" : $"{p.Days} days ago"); case "value": return N_(p.Value, p.ValueText); case "wage": return N_(p.Wage, Pay(p, f)); case "ends": return p.End.Year > 0 ? N_(p.End.Year * 372 + p.End.Month * 31 + p.End.Day, p.End.Year.ToString(Inv)) : new();
        }
        if (c.As is ColAs.Stat or ColAs.Sum)
        {
            float At(string key) { int i = ScoreRule.At(key); return p.Vals == null || i < 0 || i >= p.Vals.Length || float.IsInfinity(p.Vals[i]) ? float.NaN : p.Vals[i]; }
            if (c.As == ColAs.Sum) { float s = At(c.Path) + At(c.Also); return float.IsNaN(s) ? new() : new() { Text = s.ToString("0.00", Inv), Num = s }; }
            int k = ScoreRule.At(c.Path); return PlayerCols.Stat(c.Path, At(c.Path), k >= 0 && k < p.Pct.Length && p.Pct[k] >= 0 ? p.Pct[k] : null);
        }
        return v.Of?.Invoke(p.Id, c.Key);
    }
    private static string Pay(Prospect p, Recruiting f) => double.IsNaN(p.Wage) ? "-" : OfferFigures.Short(p.Wage, f.Purse.Sign);

    // The data score, or why there is none, in words where the mouse is
    private static void Score(Bx r, ColAt c, float m, Prospect p)
    {
        var (s, why) = RecruitRule.ScoreCell(p);
        if (p.HasData) { T(r, c.X, m - 10, c.W, s, 14, Scale.Band(p.Score), true, 0); return; }
        float size = 12.5f; while (size > 11.5f && Wide(s, size) > c.W - 1) size -= 0.5f;
        var t = T(r, c.X, m - 9.5f, c.W, s, size, Mute, false, 0);
        t.TipTitle = "No data score yet"; t.Tip = new() { ("", why) };
    }

    internal static void Cells(Bx r, Recruiting f, RecruitView v, Need n, Prospect p, List<ColAt> cols, float m)
    {
        foreach (var c in cols)
        {
            void Say(string s, uint ink, float size = 14) { while (size > 11 && Wide(s, size) > c.W) size -= 0.5f; T(r, c.X, m - 9.5f, c.W, s, size, ink, false, c.C.Stands); }
            switch (c.C.Key)
            {
                case "club": ClubAt(r, c.X, m, c.W, p.Club); break;
                case "ability": if (p.Now.Known) Stars(r, c.X + Math.Max(0, (c.W - 72) / 2), m, p.Now, p.Could); else Say("Not scouted", Mute, 12.5f); break;
                case "score": Score(r, c, m, p); break;
                case "scouts": Grade(r, c.X + (c.W - 27) / 2, m, p.Grade); break;
                case "rank": if (RecruitRule.Among(n, p) is { } a) { Strip(r, c.X, m, 74, a); T(r, c.X + 80, m - 9.5f, c.W - 80, Place(a), 12.5f, Txt); } else Say("Unknown", Mute); break;
                case "wage": Say(Pay(p, f), Txt); break;
                case "report": Say(p.Grade == "" && p.Scouted ? "Current assignment" : Or(RecruitRule.Ago(p.Days)), p.Days is >= 0 and <= 1 ? Txt : Soft); break;
                case "ends": Say(p.End.Year > 0 ? p.End.Year.ToString(Inv) : "-", Soft); break;
                case "age": Say(double.IsNaN(p.Age) ? "-" : N(p.Age), Txt); break;
                default: PlayerCols.Cell(r, c.C, c.X, m, c.W, Of(f, v, n, p, c.C), !Asked(c.C) || v.Known?.Invoke(p.Id, c.C.Key) == true); break;
            }
        }
    }
}
