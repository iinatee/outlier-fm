using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Last Match's opened graphs (LastMatchCard) with the match of the drawing the owner chose: xG, momentum and the shot areas are FM's, read off his screen;
// the scorers, the players' maps and what came of the shots are made up.
internal static class LastMatches
{
    internal const float W = 968, H = 640;
    private const uint Yellow = 0xFFDF2B, Pale = 0xC9D2DC;

    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("opened-heat-man", LastMatchCard.Build(Heat("7"), W, H));
        yield return ("opened-heat-team", LastMatchCard.Build(Heat(""), W, H));
        { var f = Heat("", true); f.Phase = 2; yield return ("opened-heat-theirs", LastMatchCard.Build(f, W, H)); }
        // a man who hardly played has no map, and as many as can come on in a match
        { var f = Heat("18"); f.Pic = null; f.Thirds = null; f.Says = ""; f.Empty = "No map available for this match"; for (int i = 0; i < 7; i++) f.Us.Men.Add(Man(30 + i, i == 3 ? "Bartholomeus van den Heuvel-Oosterhuis" : "Late Change " + i, true)); yield return ("opened-heat-many", LastMatchCard.Build(f, W, H)); }
        yield return ("opened-story", LastMatchCard.Build(Story(), W, H));
        yield return ("opened-story-many", LastMatchCard.Build(Many(), W, H));
        yield return ("opened-story-bare", LastMatchCard.Build(new OpenedFacts { Kind = "story", Us = { Name = "Roda JC Kerkrade", Ink = Yellow }, Them = { Name = "FC Groningen", Ink = Pale } }, W, H));
        yield return ("opened-shots", LastMatchCard.Build(Shots(false), W, H));
        yield return ("opened-shots-theirs", LastMatchCard.Build(Shots(true), W, H));
    }

    private static OpenedFacts Start(string kind)
    {
        var f = new OpenedFacts { Kind = kind, Us = { Name = "Roda JC Kerkrade", Short = "Roda", Ink = Yellow }, Them = { Name = "FC Groningen", Short = "Groningen", Ink = Pale } };
        int k = 0; foreach (string n in new[] { "1 Thabiso Bartlett", "13 Víctor Manuel Ortíz", "22 Aleksandar Spasojević", "5 Linson Martelo", "14 Yuri Willems", "2 Nicolò Capobianco", "4 Ivandro Flôr", "25 Damian Borowicz", "10 Moise Vlad Paul", "9 José Amorim", "7 Renzo", "17 Yahzion Winklaar", "18 Cristián Cáceres" })
        { int at = n.IndexOf(' '); f.Us.Men.Add(Man(int.Parse(n[..at]), n[(at + 1)..], k++ > 10)); }
        for (int i = 1; i < 15; i++) f.Them.Men.Add(Man(i, "Player Number " + i, i > 11));
        return f;
    }
    private static OpenedMan Man(int no, string name, bool sub) => new() { P = new Named { Name = name, Ref = "p" + no }, No = no, Sub = sub, Id = no.ToString() };

    private static OpenedFacts Heat(string man, bool theirs = false)
    {
        var f = Start("heat"); f.Man = man; f.Theirs = theirs; var grids = new List<float[]>(); var dice = new Random(7);
        foreach (var (along, across, much) in man != "" ? new[] { (0.55f, 0.35f, 0.7f), (0.82f, 0.4f, 1f) } : new[] { (0.08f, 0.5f, 1f), (0.3f, 0.3f, 0.8f), (0.35f, 0.7f, 0.8f), (0.5f, 0.45f, 1f), (0.55f, 0.6f, 0.9f), (0.6f, 0.2f, 0.7f), (0.75f, 0.8f, 0.6f), (0.85f, 0.5f, 0.9f) })
        {
            var g = new float[6500]; for (int a = 0; a < 65; a++) for (int l = 0; l < 100; l++) { float x = (l - along * 100) / 13, y = (a - across * 65) / 8; g[a * 100 + l] = much * MathF.Exp(-(x * x + y * y) / 2) * (0.8f + 0.2f * dice.NextSingle()); }
            grids.Add(g);
        }
        var map = LastMatchCard.MapOf(grids.Select(g => g.Select(v => (byte)(v * 255)).ToArray()).ToArray(), -1, 65, 100, false, f.Side.Ink, !theirs, "p" + man + theirs); f.Pic = map.Pic; f.Thirds = map.Thirds;
        f.Says = man == "" ? map.Says : "Renzo played 88 minutes, mostly as a Second Striker in possession and an attacking midfielder out of possession. He covered 12.9 kilometres in total with a match rating of 9.98.";
        return f;
    }

    internal static OpenedFacts Story()
    {
        var f = Start("story"); var s = f.Story; s.OursHome = false; s.Length = 95; s.Most = 3.94f;
        s.Ours = new() { (0f, 0f), (4.51f, 0.21f), (4.89f, 0.44f), (10.9f, 0.6f), (11.28f, 0.75f), (21.81f, 0.81f), (25.94f, 0.99f), (35.72f, 1.05f), (36.09f, 1.1f), (36.47f, 1.24f), (36.84f, 1.37f), (44.36f, 1.43f), (44.74f, 1.48f), (45.87f, 1.54f), (49.25f, 1.64f), (49.63f, 1.74f), (52.26f, 1.78f), (56.39f, 2.01f), (60.15f, 2.06f), (60.9f, 2.1f), (66.17f, 2.49f), (66.54f, 2.53f), (67.3f, 2.68f), (74.81f, 2.83f), (75.19f, 2.95f), (76.32f, 3f), (77.45f, 3.22f), (78.57f, 3.45f), (81.58f, 3.52f), (81.96f, 3.56f), (82.33f, 3.6f), (87.22f, 3.79f), (88.35f, 3.93f), (95f, 3.93f) };
        s.Theirs = new() { (0f, 0f), (0f, 0.16f), (0.38f, 0.3f), (2.26f, 0.33f), (38.72f, 0.38f), (44.36f, 0.63f), (44.74f, 0.88f), (47.37f, 0.94f), (47.75f, 1.01f), (52.63f, 1.02f), (61.28f, 1.24f), (62.41f, 1.42f), (85.34f, 1.54f), (95f, 1.54f) };
        s.Bars = new[] { -24f, 70f, 25f, 40f, 83f, 80f, 74f, 54f, 54f, 34f, 71f, 40f, 37f, 65f, 76f, 48f, 26f, -85f };
        foreach (var (m, ours, who) in new[] { (9, true, "Renzo"), (61, true, "José Amorim"), (62, false, "Van der Berg"), (67, true, "Renzo (pen)"), (78, true, "Moise Vlad Paul"), (88, true, "Renzo") }) { var line = ours ? s.Ours : s.Theirs; s.Goals.Add(new OpenedGoal(m, (float)LastMatchCard.Until(line, m), m, ours, who)); s.Scored.Add(m); }
        s.When = s.Goals.Select(g => g.Minute).ToList();
        s.Says = "We put out a fantastic performance according to xG, with an xG total that was far greater than our opponent's. Roda JC Kerkrade maintained stronger momentum when looking at the match overall."; return f;
    }
    // extra time, thirteen goals, no minutes for them, two long names
    private static OpenedFacts Many()
    {
        var f = Story(); var s = f.Story; f.Them.Name = "Borussia Verein für Leibesübungen 1900 Mönchengladbach"; f.Them.Short = "Mönchengladbach"; s.Length = 127; s.Goals.Clear(); s.Scored.Clear(); s.When = null; foreach (var l in new[] { s.Ours, s.Theirs }) l[^1] = (127, l[^1].Xg); s.Bars = s.Bars.Concat(new[] { 4f, -9f, 12f, 0f, -30f, 22f }).ToArray();
        for (int i = 0; i < 13; i++) { bool o = i % 3 != 1; float at = 4 + i * 9.5f; s.Goals.Add(new OpenedGoal(at, (float)LastMatchCard.Until(o ? s.Ours : s.Theirs, at), -1, o, i == 4 ? "Bartholomeus van den Heuvel-Oosterhuis (og)" : i % 2 == 0 ? "" : "Player " + i)); s.Scored.Add(at); }
        return f;
    }

    internal static OpenedFacts Shots(bool theirs)
    {
        var f = Start("shots"); f.Theirs = theirs; var s = f.Us.Shots;
        foreach (var (i, n, x) in new[] { (1, 1, 0.23), (2, 5, 0.19), (3, 2, 1.05), (4, 9, 1.96), (6, 4, 0.27), (9, 6, 0.25) }) { s.N[i] = n; s.Xg[i] = x; }
        s.Goals = 5; s.All = 27; s.Total = 3.94; s.Saved = 8; s.Blocked = 6; s.Missed = 8; s.Feet = 20; s.Head = 4; s.Direct = 3; s.Says = "We have been shooting very well.";
        var t = f.Them.Shots; t.N[4] = 3; t.Xg[4] = 1.2; t.N[8] = 1; t.Xg[8] = 0.03; t.N[12] = 2; t.Xg[12] = 0.04; t.Goals = 1; t.All = 6; t.Total = 1.55; t.Saved = 2; t.Missed = 3; t.Blocked = 0; return f;
    }
}
