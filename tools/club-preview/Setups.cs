using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Create New Tactic (TacticSetupPlan.cs): the pictures of all styles and formations on one sheet, and the box at the right in the last two steps
internal static class Setups
{
    internal static readonly (int Id, string Name)[] Shapes =
    {
        (21, "4-2-3-1 Wide"), (29, "4-2-3-1 DM AM Wide"), (4, "4-3-3 DM Wide"), (3, "4-4-2"), (7, "4-4-2 Diamond Narrow"), (32, "4-1-4-1 DM"), (16, "4-4-1-1"), (33, "4-4-1-1 2DM"), (5, "4-2-4 Wide"),
        (24, "4-2-2-2 DM Narrow"), (12, "4-3-2-1 Narrow"), (6, "3-5-2"), (9, "3-4-3"), (11, "3-4-2-1"), (65, "3-2-4-1"), (30, "5-1-2-2 DM WB"), (41, "5-2-1-2 WB"), (59, "5-2-2-1 WB"), (2, "5-3-2 WB"),
        (15, "5-4-1 Diamond WB"), (38, "5-4-1"), (51, "4-2-4-0 DM Wide"), (43, "2-3-5"), (25, "3-1-3-1-2 DM"), (50, "4-1-4-1 DM Asymmetric AM (R)"), (55, "4-2-3-1-0 DM"), (36, "4-3-3 Narrow"),
    };
    private static readonly (string Name, string Plays, double Stars)[] Men =
    {
        ("Dean Henderson", "GK", 3.5), ("Walter Benítez", "GK", 3), ("Tyrick Mitchell", "D/WB (L)", 3.5), ("Marc Guéhi", "D (C)", 4), ("Maxence Lacroix", "D (C)", 3.5), ("Chris Richards", "D (RC)", 3.5),
        ("Daniel Muñoz", "D/WB/M (R)", 4), ("Nathaniel Clyne", "D (RLC)", 2), ("Borna Sosa", "D/WB/M (L)", 2.5), ("Adam Wharton", "DM, M (C)", 4), ("Will Hughes", "DM, M (C)", 3), ("Daichi Kamada", "M/AM (C)", 3),
        ("Jefferson Lerma", "D/DM/M (C)", 3), ("Cheick Doucouré", "DM", 3), ("Yeremy Pino", "AM (RL)", 3.5), ("Eberechi Eze", "AM (LC)", 4.5), ("Ismaïla Sarr", "AM (RL), ST (C)", 4), ("Jean-Philippe Mateta", "ST (C)", 4),
        ("Edward Nketiah", "ST (C)", 3), ("Justin Devenny", "M (LC)", 2),
    };
    internal static List<TacticSetupRule.Person> Squad(bool longer = false, int most = 99) => Men.Take(most).Select((m, i) => new TacticSetupRule.Person
    {
        P = new Named(longer ? "Aleksandar " + new[] { "Hudson-Odoi", "Spasopoulos-Mitrović", "Papastathopoulos", "Oxlade-Chamberlain" }[i % 4] : m.Name) { Ref = "p" + i }, Can = Posn.Parse(m.Plays), Best = Posn.First(m.Plays), Stars = m.Stars,
    }).ToList();

    internal static TacticSetupPlan.Look Look(int a, int? b, List<TacticSetupRule.Person> squad, string style = "Gegenpress")
    {
        string Of(int id) => Shapes.First(s => s.Id == id).Name;
        var x = TacticSetupRule.Places(a, Of(a)); int[] y = null;
        if (b is { } o) { var to = TacticSetupRule.Places(o, Of(o)); y = TacticSetupRule.Partner(x, to); }
        return new() { With = b == null, In = x, Out = y, Squad = squad, Men = TacticSetupRule.Eleven(squad, x), Style = style, InName = Of(a), OutName = b is { } p ? Of(p) : "" };
    }

    private static Bx Sheet_()
    {
        var page = new Bx { W = 1300, H = 1180, Kids = new() };
        for (int i = 0; i < 10; i++)
        {
            int id = i; var b = page.Add(new Bx { Key = "s" + i, X = 10 + i * 128, Y = 10, W = 123, H = 184, Fill = TacticSetupPlan.Grass, Round = 4 });
            b.Draw = p => TacticSetupPlan.Draw(p, TacticSetupRule.StyleOf(id), 123, 184); Sheet.T(page.Add(new Bx { Key = "sn" + i, X = 10 + i * 128, Y = 196, W = 126, H = 20 }), 0, 0, 126, TacticSetupRule.StyleOf(id).Name, 12);
        }
        for (int i = 0; i < Shapes.Length; i++)
        {
            var (id, name) = Shapes[i]; bool with = i % 2 == 0; float x = 10 + i % 10 * 128, y = 240 + i / 10 * 190; var dots = TacticSetupRule.Dots(id, name);
            var b = page.Add(new Bx { Key = "f" + i, X = x, Y = y, W = 112, H = 152, Fill = TacticSetupPlan.Grass, Round = 4 }); b.Draw = p => TacticSetupPlan.Draw(p, dots, with, 112, 152);
            Sheet.T(page.Add(new Bx { Key = "fn" + i, X = x, Y = y + 154, W = 126, H = 20 }), 0, 0, 126, name, 12);
        }
        return page;
    }

    private static TacticSetupPlan.Look Only(TacticSetupPlan.Look l) { l.Only = true; return l; }

    // The cards whole, as tacticsetup.py lays them out: the picture, a name, what the plugin writes. The last of each row is the chosen one
    private static Bx Words()
    {
        var page = new Bx { W = 1300, H = 1150, Kids = new() }; page.Add(new Bx { Key = "key", X = 900, Y = 0, W = 360, H = 36, Kids = TacticSetupPlan.Key(360, 36).Kids });
        Bx Card(string key, float x, float y, float w, float pw, string name, float says, Action<IPen> draw, Bx words, bool on)
        {
            var c = page.Add(new Bx { Key = key, X = x, Y = y, W = w, H = 206, Fill = on ? 0x3F6690u : Olr.Tile, Edge = Olr.Edge, Round = 6 });
            c.Add(new Bx { X = 10, Y = 10, W = pw, H = 184, Fill = TacticSetupPlan.Grass, Round = 4, Draw = draw, Sig = key });
            float tw = w - 2 - 20 - pw - 10; c.Add(new Bx { X = 20 + pw, Y = 10, W = tw, H = 40, Text = name, Size = says < 100 ? 14 : 13, Ink = Olr.White, Bold = true, Wrap = true });
            c.Add(new Bx { X = 20 + pw, Y = 194 - says, W = tw, H = says, Kids = words.Kids }); return c;
        }
        for (int i = 0; i < 10; i++)
        {
            var s = TacticSetupRule.StyleOf(i); bool on = i % 4 == 3;
            Card("s" + i, i % 4 * 316, 44 + i / 4 * 218, 304, 123, s.Name, 80, p => TacticSetupPlan.Draw(p, s, 123, 184), TacticSetupPlan.Says(s, 149, 80, on), on);
        }
        return page;
    }

    // The last two steps as they stand in FM, without FM's strip over them: the cards at the left, the box at the right
    private static Bx Step(bool with)
    {
        var men = Squad(); var page = new Bx { W = 2038, H = 800, Kids = new() }; var side = TacticSetupPlan.Side(with); int chosen = with ? 29 : 33;
        Bx Box(string key, float x, float w, string head) { var b = page.Add(new Bx { Key = key, X = x, W = w, H = 800, Fill = Olr.Tile, Edge = Olr.Edge, Round = 8 }); b.Add(new Bx { W = w, H = 38, Fill = Olr.Bar, Round = 8 });
            b.Add(new Bx { Y = 37, W = w, H = 2, Fill = side.Fill }); Sheet.T(b, 16, 8, w - 32, head, 16, side.Word, true).Narrow = true; return b; }
        var left = Box("left", 0, 1312, with ? "IN POSSESSION FORMATIONS" : "OUT OF POSSESSION FORMATIONS");
        var right = Box("right", 1324, 714, Shapes.First(s => s.Id == chosen).Name);
        void Card(int i, float x, float y, int id)
        {
            string name = Shapes.First(s => s.Id == id).Name; bool on = id == chosen; var l = with ? Look(id, null, men) : Look(29, id, men);
            var c = page.Add(new Bx { Key = "c" + i, X = x, Y = y, W = 240, H = 206, Fill = on ? side.Fill : Olr.Bar, Edge = on ? side.Edge : Olr.Edge, Round = 6 });
            c.Add(new Bx { X = 10, Y = 10, W = 112, H = 184, Fill = TacticSetupPlan.Grass, Round = 4, Draw = p => TacticSetupPlan.Draw(p, TacticSetupRule.Dots(id, name), with, 112, 184), Sig = "c" + id });
            c.Add(new Bx { X = 132, Y = 10, W = 96, H = 184, Kids = TacticSetupPlan.Says(name, with ? TacticSetupRule.Suits(l.Men, l.In, men).In : TacticSetupRule.Own(l.Men, l.Out), with ? null : TacticSetupRule.Moves(l.In, l.Out), with, 96, 184, on).Kids });
        }
        Sheet.T(left, 16, 50, 500, with ? "Recommended for Vertical Tiki-Taka" : "Recommended for 4-2-3-1 DM AM Wide", 16, side.Word, true).Narrow = true; Sheet.T(left, 16, 302, 500, "Other formations", 16, side.Word, true).Narrow = true;
        var first = with ? new[] { 29, 4, 7 } : new[] { 3, 33, 4 }; var rest = with ? new[] { 65, 24, 5, 12, 6, 41, 9, 11, 30 } : new[] { 32, 7, 12, 41, 36, 9, 30 };
        for (int i = 0; i < first.Length; i++) Card(i, 16 + i * 252, 82, first[i]);
        for (int i = 0; i < rest.Length; i++) Card(10 + i, 16 + i % 5 * 252, 334 + i / 5 * 218, rest[i]);
        right.Add(new Bx { X = 16, Y = 52, W = 682, H = 734, Kids = TacticSetupPlan.Page(with ? Look(29, null, men, "Vertical Tiki-Taka") : Look(29, 33, men, "Vertical Tiki-Taka"), 682, 734).Kids });
        return page;
    }

    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("setup-step2", Step(true)); yield return ("setup-step3", Step(false));
        yield return ("setup-cards", Sheet_()); yield return ("setup-says", Words());
        yield return ("setup-first-in", TacticSetupPlan.First(Only(Look(21, null, Squad())), 712, 790)); yield return ("setup-first-out", TacticSetupPlan.First(Only(Look(21, 3, Squad())), 712, 790));
        foreach (var (w, h, size) in new[] { (680f, 756f, ""), (680f, 668f, "-low"), (680f, 600f, "-16x9") })
        {
            foreach (int a in new[] { 29, 6, 15, 36 }) yield return ($"setup-in{size}-{a}", TacticSetupPlan.Page(Look(a, null, Squad()), w, h));
            yield return ($"setup-in{size}-long", TacticSetupPlan.Page(Look(3, null, Squad(true)), w, h));
            yield return ($"setup-out{size}", TacticSetupPlan.Page(Look(29, 3, Squad()), w, h));
            yield return ($"setup-out{size}-far", TacticSetupPlan.Page(Look(65, 15, Squad(true), "Direct Counter-Attack"), w, h));
        }
        yield return ("setup-in-none", TacticSetupPlan.Page(Look(4, null, new()), 680, 756)); yield return ("setup-in-few", TacticSetupPlan.Page(Look(4, null, Squad(false, 9)), 680, 756));
        yield return ("setup-out-same", TacticSetupPlan.Page(Look(3, 3, Squad()), 680, 756));
    }
}
