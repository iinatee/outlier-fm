using System.Collections.Generic;
using System.Linq;
namespace Outlier;

// Made-up press conferences for the pictures and the tests (PressRoomPlan.cs)
internal static class PressRooms
{
    static Named P(string n, string pic) => new() { Name = n, Raw = n, Ref = pic };
    static readonly string[] Who = { "Dan Almond|TalkSPORT|Neutral|almond", "Jim Ward|ITV Sport|Neutral|ward", "George Mills|BBC London 94.9|Expressionless|mills", "Ben Wylie|FourFourTwo|Expressionless|wylie", "Olivia Bunker|BBC Radio 5 Live|Expressionless|bunker", "Joe Rogers|Sporting Life|Neutral|rogers", "Tom Wilding|Sky Sports|Expressionless|wilding", "Chloe Robinson-Brown|Sky Sports News|Neutral|robinson", "Sergio Llor|OneFootball|Expressionless|llor" };
    const string Clubs = "Man_City mci 8 0 2 14 24 1|Arsenal ars 7 2 1 9 23 1|Liverpool liv 6 2 2 13 20 1|Tottenham tot 5 2 3 4 17 1|Fulham ful 4 4 2 4 16 2|Coventry cov 4 4 2 -3 16 0|Crystal_Palace cry 4 3 3 1 15 0|Man_Utd mun 3 5 2 1 14 0|Leeds_Utd lee 3 4 3 0 13 0|Brighton bri 4 1 5 -8 13 0|Chelsea che 3 3 4 2 12 0|Nottm_Forest nfo 3 3 4 -1 12 0|Brentford bre 3 3 4 -1 12 0|Ipswich_Town ips 2 5 3 -4 11 0|Everton eve 2 4 4 0 10 0|Sunderland sun 2 4 4 -3 10 0|Newcastle new 2 4 4 -5 10 0|Bournemouth bou 1 5 4 -5 8 9|Aston_Villa avl 1 3 6 -8 6 9|Hull_City hul 1 3 6 -10 6 9";
    static Dictionary<string, Named> Club = Clubs.Split('|').Select(s => s.Split(' ')).ToDictionary(p => p[1], p => P(p[0].Replace('_', ' '), "e_" + p[1]));
    static Say G(string name, params string[] l) { var h = new Say { Text = name, Head = true, Path = "g" + name }; foreach (var s in l) h.In.Add(new Say { Text = s, Path = "x" }); return h; }
    static void Table(DayFacts f, bool start) { var l = Clubs.Split('|').Select(s => s.Split(' ')).ToList(); if (start) l = l.OrderBy(p => p[0]).ToList(); int n = 0; foreach (var p in l) f.Table.Add(new CompRow { Pos = ++n, Team = Club[p[1]], Ours = p[1] == "cry", Zone = start ? 0 : int.Parse(p[7]), Played = start ? "0" : "10", Won = start ? "0" : p[2], Drawn = start ? "0" : p[3], Lost = start ? "0" : p[4], Diff = start ? "0" : p[5], Points = start ? "0" : p[6] }); f.League = P("Premier League", ""); }
    static Named J(int i) => P(Who[i].Split('|')[0], i == 4 ? "j_big" : "j_" + Who[i].Split('|')[3]);
    static RoomFacts Start(int asks)
    {
        var r = new RoomFacts { Mood = "Expressionless", Boss = P("Sam Carter", "j_boss"), Born = "21 years old (8/11/2004)" }; for (int i = 0; i < 9; i++) { var p = Who[i].Split('|'); r.Writers.Add(new Writer { P = J(i), Paper = p[1], Mood = p[2], Asks = i == asks }); }
        var f = r.Day; f.Settled = f.Known = f.Ready = true; f.MoreName = "Additional actions"; f.More.Add(new Say { Text = "x" }); return r;
    }
    static void Asks(RoomFacts r, int i, string q) { var f = r.Day; f.Asker = P(Who[i].Split('|')[0], i == 4 ? "j_big" : "j_" + Who[i].Split('|')[3]); f.Paper = Who[i].Split('|')[1]; f.AskerSaid = r.Writers[i].Mood; f.AskerLevel = r.Writers[i].Level; f.Question = q; }
    static void Next(RoomFacts r, string s) { foreach (var g in s.Split('|')) { var p = g.Split(','); r.Next.Add(new Game { Opp = Club[p[0]], Home = p[1] == "H", Day = p[2] }); } }
    static RoomFacts First()
    {
        var r = Start(4); var f = r.Day; Asks(r, 4, "Where do you think you can take this club?"); f.Asked = f.Of = 9; Table(f, true); Next(r, "bou,H,22/8/2026|new,A,29/8/2026|ful,H,12/9/2026|lee,A,19/9/2026|mci,H,26/9/2026|bre,A,3/10/2026|eve,H,17/10/2026|hul,A,24/10/2026|che,A,31/10/2026|liv,H,7/11/2026|cov,A,21/11/2026|ars,H,28/11/2026|avl,A,5/12/2026|sun,H,12/12/2026|tot,A,19/12/2026|ips,H,26/12/2026");
        f.Says.AddRange(new[] { G("Positive", "We want to be the very best we can possibly be", "I genuinely believe this club is set up for success and that our long-term vision lays out the steps we need to take to get there"), G("Neutral", "As far as our performances allow"), G("Convince", "Everyone likes to talk about projects and long-term goals but we need to get things right from the start; day by day, piece by piece", "I don't buy into the long-term vision talk; I might not be here to see it happen if I don't take things one day at a time") });
        r.Career.AddRange(new[] { ("Reputation", "Local"), ("Coaching qualifications", "Continental A Licence"), ("Club manager jobs", "1"), ("National manager jobs", "0"), ("Longest time at a club", "1 day"), ("Shortest time at a club", "0 days") });
        r.Past.AddRange(new[] { (J(3), "What attracted you to the job at Crystal Palace?", "The size of the club and the supporters made it an easy decision."), (J(2), "The supporters have high hopes after last season. Do you feel the pressure?", "There is always pressure in this job, and I'd rather have expectations than none."), (J(5), "Have you spoken to the players yet?", "I met them this morning and they're a good group."), (J(8), "Will you be bringing your own coaches with you?", "I'll speak to the people already here before I decide anything."), (J(1), "What did the chairman ask of you?", "That stays between me and the chairman."), (J(0), "Are you expecting to bring in new players before the season starts?", "I'll look at the squad I have first, and we'll go from there."), (J(6), "You're one of the youngest managers in the division. Is that a disadvantage?", "Age doesn't come into it. We'll be judged on results."), (J(7), "What sort of football can the supporters expect to see?", "I want us to be on the front foot and to play with intensity.") });
        return r;
    }
    static RoomFacts Before()
    {
        var r = Start(1); var f = r.Day; r.Mood = "Pleased"; foreach (var (i, m, l) in new[] { (1, "Pleased", 7), (3, "Pleased", 7), (6, "Annoyed", 1), (7, "Pleased", 7) }) { r.Writers[i].Mood = m; r.Writers[i].Level = l; }
        Asks(r, 1, "Coventry are a point ahead of you in the table. How important is it that you come away with something on Saturday?"); f.Asked = 4; f.Of = 6; Table(f, false); Next(r, "cov,A,21/11/2026|ars,H,28/11/2026|avl,A,5/12/2026|sun,H,12/12/2026|tot,A,19/12/2026|ips,H,26/12/2026|mun,A,30/12/2026");
        foreach (string s in "liv,H,1 - 3,7/11/2026|che,A,1 - 1,31/10/2026|hul,A,2 - 0,24/10/2026|eve,H,1 - 0,17/10/2026|bre,A,1 - 2,3/10/2026|mci,H,0 - 2,26/9/2026|lee,A,1 - 1,19/9/2026".Split('|')) { var p = s.Split(','); var g = new Game { Opp = Club[p[0]], Home = p[1] == "H", Score = p[2], Day = p[3], Over = true }; g.Result = ClubRead.Result(g.Score); f.Last.Add(g); }
        f.Says.AddRange(new[] { G("Positive", "It's a big match for us and we're going there to win it. The players know what three points would mean.", "We've been good away from home and I see no reason why that should change on Saturday."), G("Neutral", "It's one match of many. The table doesn't mean a lot in November."), G("Negative", "I'm more concerned about our own performances than about where Coventry are in the table.") });
        r.Career.AddRange(new[] { ("Reputation", "Regional"), ("Coaching qualifications", "Continental A Licence"), ("Club manager jobs", "1"), ("National manager jobs", "0"), ("Longest time at a club", "141 days"), ("Shortest time at a club", "141 days") });
        r.Past.AddRange(new[] { (J(0), "Liverpool were too strong for you last time out. Have the players recovered from that defeat?", "They have. We've trained well this week and everybody is looking forward to the match."), (J(6), "Is your job under threat if results don't improve?", "That's not a question I'm going to answer."), (J(7), "Do you have any fresh injury concerns ahead of the weekend?", "No, everybody came through training.") });
        return r;
    }
    // Every state the page can be in: before FM has said anything, the first conference (no match played), one before a match, an answer just given, FM's further actions open,
    // the last question answered, a national side without a league, and one with many journalists
    internal static IEnumerable<(string, Bx)> Pages(float w = 2258, float h = 885)
    {
        string n = w < MatchGrid.LeastW ? "-169" : ""; Bx P(RoomFacts r) => MatchGrid.PressRoom(r, w, h);
        yield return ("press-room-first" + n, P(First())); yield return ("press-room-before" + n, P(Before()));
        var e = new RoomFacts(); e.Day.Ready = e.Day.Settled = false; yield return ("press-room-empty" + n, P(e));
        var s = Before(); s.Day.Said = s.Day.Says[0].In[0].Text; yield return ("press-room-said" + n, P(s));
        var m = Before(); m.Day.Open = "more"; m.Day.More.Clear(); foreach (string x in new[] { "Add a comment of your own", "Send your assistant manager to finish it", "Storm out" }) m.Day.More.Add(new Say { Text = x, Path = "more:0" }); yield return ("press-room-more" + n, P(m));
        var d = Before(); d.Day.Done = true; d.Day.Question = ""; d.Day.Says.Clear(); d.Day.More.Clear(); d.Day.Asked = d.Day.Of; yield return ("press-room-done" + n, P(d));
        var c = Before(); c.NoTable = true; c.Day.Table.Clear(); c.Day.Last.Clear(); c.Next.Clear(); c.Past.Clear(); yield return ("press-room-nation" + n, P(c));
        var l = Before(); for (int i = 0; i < 14; i++) l.Writers.Add(new Writer { P = J(i % 9), Paper = "Yorkshire Evening Post", Mood = "Disappointed", Level = 2 }); for (int i = 0; i < 6; i++) l.Past.Add(l.Past[i % 3]); yield return ("press-room-many" + n, P(l));
    }
}
