using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Made-up answers for Performance Feedback's five tabs (tests: FeedbackTests; pictures: Program.cs). Full: as the owner approved them
// (screens/feedback/v1). Long: the longest sentences and lists FM has. Few: the first week of a career. Silent: nothing answered.
internal static class Feedbacks
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 842)
    {
        foreach (var (n, f, v) in All()) yield return ("feedback-" + n, FeedbackPlan.Build(f, v, w, h));
    }

    private static readonly string[] Men = { "Mauricio Reyna", "Renzo", "José Amorim", "Mike Paul", "Yuri Willems", "Thabiso Bartlett", "Aleksandar Spasojević", "Ivandro Flôr", "Damian Borowicz", "Stefan Rodić", "Nicolò Capobianco", "Gilberto", "Linson Martelo", "Moise Vlad Paul", "Maël Breant", "Yahzion Winklaar", "Sergio Misffut", "Victor Manuel Ortiz", "Farshad Ghorbani", "Eduardo Perez", "Trujillo", "Cristián Cáceres", "Daniel Van Hout", "Pablo Andrés", "Grigorio Luis Sica", "Sergio Convertino", "Yuma Murofushi", "Arturo Ridolfi" };
    private static Named N(string s, string r = "", byte kind = 0) => new() { Name = s, Raw = s, Ref = r, Kind = kind };
    private static void V(Verdict v, int g, string t) { v.Grade = g; v.Text = t; }
    private static void R(Remarks r, params string[] all) { r.In = true; foreach (string s in all) r.All.Add((s.TrimStart('-'), !s.StartsWith("-"))); }

    internal static FeedbackFacts Bare(Fb t) => FeedbackRule.Unsaid(t);

    private const string Style = "Happy with the impact the Control Possession style has had in recent matches. They are particularly pleased with the number of goals scored when this style is in use.",
        Shape = "The fans are very happy with the impact the 5-2-2-1 DM AM formation has had in recent matches. They are particularly pleased with the number of goals scored when this style is in use.",
        Endless = "To summarise, the board are very pleased with your overall leadership of the team, and would like to put on record how much they value the way in which the club has been represented on and off the pitch. Last season's successes still contribute to our appraisal of your current performance, although they do expect the same standards to be kept up over the months to come and will look at it again at the end of the season.";

    internal static FeedbackFacts Overall(bool many)
    {
        var f = Bare(Fb.Overall); f.Areas.Clear();
        V(f.Board, 8, many ? Endless : "To summarise, the board are very pleased with your overall leadership of the team. Last season's successes still contribute to our appraisal of your current performance.");
        V(f.Fans, 9, "To summarise, the supporters are very pleased with your overall leadership of the team.");
        void A(string n, int b, string bt, int s, string st) { var x = new Verdict(); var y = new Verdict(); V(x, b, many ? bt + " " + Style : bt); V(y, s, many ? st + " " + Shape : st); f.Areas.Add((n, x, y)); }
        A("Club Vision", 6, "The board are pleased with the progress towards our overall vision, and also recognise the improvements made to the club's stature.", 8, "The supporters are pleased with the progress made towards the club's vision.");
        A("Match", 6, "The board are pleased with the team's recent results.", 9, "The supporters are very pleased with the team's recent results.");
        A("Recruitment", 6, "The board are pleased with your performance in the transfer market.", 5, "The supporters are content with your performance in the transfer market.");
        A("Tactics", 7, Style, 9, Shape);
        A("Squad", 12, "The board could not be happier with your strong support and backing from the players.", 3, "The supporters are unhappy with the players in the squad.");
        R(f.BoardGood, "Very pleased with your level of support in the squad.", "Delighted with the financial aspect of the Grigorio Luis Sica signing.", "Delighted with the financial aspect of the Pablo Andrés signing.");
        R(f.BoardBad, "Concerned about the finances involved in the deal to loan out Kepa Goñi.");
        R(f.FansGood, "Delighted with the victory over FC Utrecht.", "Very pleased with the form of Mauricio Reyna.", "Pleased with the José Amorim signing.");
        R(f.FansBad);
        if (many) for (int i = 0; i < 7; i++) { R(f.BoardGood, $"Delighted with the financial aspect of the {Men[i]} signing, and with how quickly the player has settled."); R(f.FansBad, $"Disappointed to see {Men[i + 9]} leave."); }
        return f;
    }

    internal static FeedbackFacts Deals(int n, int outs)
    {
        var f = Bare(Fb.Recruitment); f.InKnown = f.OutKnown = true;
        V(f.Board, 6, "The board are pleased with your performance in the transfer market."); V(f.Fans, 5, "The supporters are content with your performance in the transfer market.");
        double[] fees = { 135e6, 0, 12.5e6, 0, 14e6, 5.75e6, 4.1e6, 67e6, 3.2e6, -2, -3, double.NaN }, wages = { 100e3, 2.5e3, 8.5e3, 1690, 19880, 10e3, 12660, 124e3, 9e3 };
        string[] who = { "José Amorim", "Pablo Andrés", "Grigorio Luis Sica", "Sergio Convertino", "Cristián Cáceres", "Sergio Misffut", "Yuma Murofushi", "Nicolò Capobianco", "Arturo Ridolfi" }, from = { "Portugal", "Spain", "Argentina", "Argentina", "Chile", "Spain", "Japan", "Italy", "Bosnia and Herzegovina" };
        int[] gb = { 7, 10, 10, 10, 5, 9, 7, 7, 6 }, gs = { 9, 5, 8, 5, 8, 9, 5, 11, 2 };
        string[] w = { "", "furious", "angry", "unhappy", "concerned", "content", "pleased", "pleased", "pleased", "very pleased", "delighted", "delighted", "delighted" };
        void Many(List<DealSaid> to, int count, string what)
        {
            for (int i = 0; i < count; i++)
            {
                int k = i % 9; string name = i < 9 && what == "sign" ? who[k] : Men[(i * 5 + 2) % Men.Length];
                var d = new DealSaid { P = N(name), Nation = i % 13 == 12 ? "" : from[k], Fee = fees[i % (count > 9 ? 12 : 9)], Wage = wages[k], WageNow = wages[k] / 1.15, WageText = OfferFigures.Exact(wages[k], "\u00a3") + " p/w", Loan = i % 11 == 10 };
                V(d.Board, gb[k], $"The board are {w[gb[k]]} with the deal to {what} {name}."); V(d.Fans, gs[k], $"The supporters are {w[gs[k]]} with the deal to {what} {name}.");
                to.Add(d);
            }
        }
        Many(f.In, n, "sign"); Many(f.Out, outs, "sell");
        return f;
    }

    internal static FeedbackFacts Matches(int n, bool dull = false)
    {
        var f = Bare(Fb.Match); f.MatchesKnown = true; f.OurInk = 0xF2CF1D;
        V(f.Board, 6, "The board are pleased with the team's recent results."); V(f.Fans, 9, "The supporters are very pleased with the team's recent results.");
        if (n == 0) { V(f.Board, 0, "The board have not seen enough of the team to judge."); V(f.Fans, 0, "The supporters have not seen enough of the team to judge."); return f; }
        Named us = N("Roda JC Kerkrade", "roda", 1), ed = N("Eredivisie", "ed", 2);
        var next = new MatchSaid { Next = true, Day = "9/10/2033", When = "In 3 days", Opp = N("FC Groningen", "groningen", 1), HomeSide = N("FC Groningen", "groningen", 1), AwaySide = us, Comp = ed, Ground = "Euroborg", BoardExpect = "The Roda JC Kerkrade board expect the team to win the next match.", FansExpect = "The Roda JC Kerkrade supporters expect the team to win the next match.", OppInk = 0x0A8A3C };
        R(next.BoardHopes, "Hope the team can carry on reaping the rewards of potent attacking football.", "Hope the team can maintain the possession-heavy strategy that's making it hard for the opposition to create chances.", "Hope the team can carry on with the style of play that's impressing fans and neutrals alike.", "Hope the team persist with pressing football as it's yielding results.");
        R(next.FansHopes, "Looking forward to more attacking football.", "Hope to see the possession football carry on.", "Hope the team keep pressing high up the pitch.");
        f.Matches.Add(next);
        var all = new (string C, string R, bool H, string D, int A, int B, int G, int S)[] { ("FC Utrecht", "utrecht", true, "18/9/2033", 2, 0, 9, 10), ("Napoli", "napoli", false, "13/9/2033", 2, 0, 11, 11), ("Barcelona", "barca", true, "8/9/2033", 2, 0, 12, 12), ("SC Cambuur", "cambuur", false, "4/9/2033", 3, 1, 8, 8), ("RKC Waalwijk", "rkc", true, "28/8/2033", 1, 2, 4, 2) };
        for (int i = 0; i < n - 1; i++)
        {
            var m = all[i % 5]; string day = i < 5 ? m.D : $"{28 - i}/{(i % 2 == 0 ? 7 : 6)}/2033", name = i == 6 ? "Borussia Mönchengladbach" : m.C;
            var o = N(name, m.R, 1);
            var q = new MatchSaid { Day = day, Opp = o, HomeSide = m.H ? us : o, AwaySide = m.H ? o : us, Comp = ed, Ground = "Parkstad Limburg Stadion", Crowd = 29386, OppInk = 0xC8363A };
            double[] a = { m.A, 17, 8, 9, 63 }, b = { m.B, 6, 2, 14, 37 };
            for (int k = 0; k < 5; k++) { (m.H ? q.Home : q.Away)[k] = a[k]; (m.H ? q.Away : q.Home)[k] = b[k]; }
            (m.H ? q.HomeGoals : q.AwayGoals).AddRange(n > 8 ? new[] { "Mauricio Reyna 3', 23', 44'", "Aleksandar Spasojević 61' (pen)", "Sergio Misffut 77'", "Victor Manuel Ortiz 82'", "Nicolò Capobianco 90'+4" } : new[] { "Mauricio Reyna 23'", "Sergio Misffut 61'" });
            V(q.Board, m.G, $"The board are very pleased with the {m.A}-{m.B} win against {name}."); V(q.Fans, m.S, n > 8 || i == 0 ? $"Supporter spokesperson Bart Nentjes has reported that the fans are pleased with Roda JC Kerkrade's {m.A}-{m.B} VriendenLoterij Eredivisie victory over {name}.  Bart believes the fans were delighted to see the team continue to play such attacking football, and that they expect more of the same in the weeks to come." : $"The supporters are delighted with the {m.A}-{m.B} win against {name}.");
            if (dull) { R(q.BoardGood); R(q.BoardBad); R(q.FansGood); R(q.FansBad); }
            else
            {
                R(q.BoardGood, "Delighted to see so many chances being created.", "Pleased with the clean sheet.", "Pleased with the possession football on show."); R(q.BoardBad);
                R(q.FansGood, "Delighted with the performance of Mauricio Reyna.", "Very pleased with the attacking football on show."); R(q.FansBad, "Disappointed that the lead was not made safe earlier.");
                if (n > 8) for (int k = 0; k < 7; k++) { R(q.BoardGood, "Pleased with the way in which the team kept looking for another goal in the closing stages of the match."); R(q.FansBad, "Disappointed with the number of set pieces given away."); }
            }
            f.Matches.Add(q);
        }
        return f;
    }

    internal static FeedbackFacts Tactics(bool posts, bool figures, bool many = false)
    {
        var f = Bare(Fb.Tactics); f.PostsKnown = f.ShapesKnown = true; f.League = "Eredivisie";
        V(f.Board, 7, Style); V(f.Fans, 9, Shape);
        string[][] said = { Array.Empty<string>(), new[] { "Delighted to see a high-quality level of passing.", "Happy with the possession football being played because of the number of goals being scored." }, new[] { "Delighted to see some really positive results.", "Delighted to see such entertaining football.", "Happy with the entertainment provided and they can clearly see it on the pitch." }, new[] { "Delighted to see so many goals being scored.", "Pleased to see so many chances being created.", "Very happy with the attacking football being played and the number of shots on goal as a result." }, new[] { "Delighted to see a dynamic pressing game.", "-Unhappy with the number of goals being let in from set pieces." } };
        for (int i = 0; i < 5; i++) { R(f.Tactics[i].Said, said[i]); if (many) R(f.Tactics[i].Said, said[(i + 2) % 5].Concat(said[3]).ToArray()); }
        if (posts)
            foreach (var (n, t, l) in new[] { ("Mark Jansen", "The passing this season has been a joy to watch. Long may it continue.", "3.8K"), ("Sanne Vos", "Goals every single week. That is what we pay to see at Parkstad Limburg.", "2.1K"), ("Pieter Hoeks", "Would like to see us close games out sooner, but no complaints about the style.", "940"), ("Luuk Bakker", "The press is relentless. Teams cannot get out of their own half against us.", "715"), ("Emma Kuipers", "Five at the back and still the best attack in the league. Brilliant.", "402") })
                for (int k = 0; k < (many ? 3 : 1); k++) f.Posts.Add(new Post { Name = n, Text = many ? t + " " + t : t, Likes = l });
        if (figures)
        {
            // his own team's, as Team Instructions and this tab showed them on 23 Dec (0.13)
            foreach (var (a, o, w, v, at, m, p) in new (int, int, string, string, float, float, int)[] { (0, 0, "Points a game", "3.0", float.NaN, float.NaN, 1),
                (1, 0, "Pass completion", "89.9%", 0.76f, 0.73f, 0), (1, 1, "Crosses completed", "18.8%", 0.68f, 0.5f, 0), (1, 2, "Passes let into your third", "59.3", 1f, 0.5f, 0),
                (3, 3, "Goals per game", "3.5", 1f, 0.5f, 1), (2, 1, "Goals in your games", "3.8", 0.86f, 0.5f, 2), (2, 2, "Dribbles per game", "10.2", 0.36f, 0.5f, 0),
                (3, 0, "Shots per game", "25.5", 1f, 0.5f, 0), (3, 1, "Shots on target", "49.0%", 0.55f, 0.5f, 0), (3, 2, "xG per game, no penalties", "3.0", 1f, 0.5f, 0),
                (4, 0, "Their passes per defensive action", "12.2", 0.82f, 0.5f, 0), (4, 1, "Possession won per game", "82.5", 0.64f, 0.5f, 0), (4, 2, "Tackles won", "79.5%", 0.68f, 0.58f, 0), (4, 3, "xG against per game", "0.54", 1f, 0.5f, 0), (4, 4, "Conceded per game", "0.33", 0.92f, 0.5f, 1) })
                if (a != 1 || o != 2) f.Figures.Add(new TeamFigure { Area = a, Order = o, What = w, Value = v, At = at, Mid = m, Place = p, Of = 18 });
            f.Shapes[1].Add(new OppPlan.Shape { Name = "5-2-2-1 DM AM", Min = 810, Ccc = 19.8f }); f.Shapes[0].Add(new OppPlan.Shape { Name = "5-2-2-1 DM AM", Min = 810, Ccc = 7.2f });
            if (many) for (int k = 0; k < 2; k++) f.Shapes[k].Add(new OppPlan.Shape { Name = "4-2-3-1 DM AM Wide", Min = 230, Ccc = 3 });
        }
        return f;
    }

    internal static FeedbackFacts Squad(int n, bool many = false)
    {
        var f = Bare(Fb.Squad); f.MenKnown = true;
        V(f.Board, 12, "The board could not be happier with your strong support and backing from the players."); V(f.Fans, 8, "The supporters are pleased with the players in the squad.");
        f.Backing.Level = "Excellent"; f.Backing.Of100 = 94; f.Backing.Text = "The players are fully behind you and your methods.";
        f.Air.Level = "Very Good"; f.Air.Step = 6; f.Air.Text = "There is a very good atmosphere in the dressing room.";
        R(f.Backing.Said, "Happy with how you handle the squad.", "Impressed by your recent results.", "Pleased with the promises you have kept.");
        R(f.Air.Said, "Morale is high after recent wins.", "The squad is close and settled.", "Training is going well.", "-Some players want to play more often.");
        if (many) for (int i = 0; i < 5; i++) R(f.Air.Said, "The leaders of the dressing room are helping the younger players to settle at the club.", "-Some players feel that they are not being given the chances which they were promised.");
        for (int i = 0; i < n; i++)
        {
            var m = new ManSaid { P = N(i == 5 ? "Pierre-Emerick Vandenbroucke-Sánchez" : Men[i % Men.Length]) }; double v = 7.95 - 0.055 * (i % 28);
            foreach (double d in new[] { -0.3, 0.2, 0.1, -0.15, 0.25 }) m.Last.Add(i % 9 == 8 && d < 0 ? 0 : v + d);
            if (i == n - 1) { m.Last.Clear(); m.Rating = double.NaN; } else { int g = v >= 7.3 ? 12 : v >= 6.85 ? 8 : v >= 6.55 ? 5 : 3; V(m.Fans, g, FeedbackRule.Feeling(g) + "."); }
            f.Men.Add(m);
        }
        return f;
    }

    internal static IEnumerable<(string, FeedbackFacts, FeedbackView)> All()
    {
        var v = new FeedbackView();
        yield return ("full-1-overall", Overall(false), v);
        yield return ("full-2-recruitment", Deals(9, 58), v);
        yield return ("full-3-match", Matches(6), v);
        var next = Matches(6);
        yield return ("full-4-match-next", next, new FeedbackView { Match = next.Matches[0].Key });
        yield return ("full-5-tactics", Tactics(true, true), v);
        yield return ("full-6-squad", Squad(28), v);
        yield return ("long-1-overall", Overall(true), v);
        yield return ("long-2-recruitment", Deals(9, 58), new FeedbackView { Out = true });
        yield return ("long-3-match", Matches(26), v);
        yield return ("long-5-tactics", Tactics(true, true, true), v);
        yield return ("long-6-squad", Squad(61, true), v);
        yield return ("few-2-recruitment", Deals(2, 0), v);
        yield return ("few-2-nobody", Deals(2, 0), new FeedbackView { Out = true });
        yield return ("few-3-match", Matches(2, true), v);
        yield return ("few-3-none", Matches(0), v);
        yield return ("few-5-no-posts", Tactics(false, true), v);
        yield return ("few-5-bare", Tactics(false, false), v);
        yield return ("few-6-squad", Squad(3), v);
        foreach (Fb t in Enum.GetValues(typeof(Fb))) yield return ("silent-" + ((int)t + 1) + "-" + t.ToString().ToLowerInvariant(), Bare(t), v);
    }
}
