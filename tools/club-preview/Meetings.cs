using System.Collections.Generic;
using System.Linq;
namespace Outlier;

// Made-up talks with players for the pictures and the tests (MeetingPlan.cs)
internal static class Meetings
{
    static Named P(string n, string pic) => new() { Name = n, Raw = n, Ref = pic };
    static Say G(string name, params string[] l) { var h = new Say { Text = name, Head = true, Path = "opt:" + name }; foreach (var s in l) h.In.Add(new Say { Text = s, Path = $"opt:{name}/{h.In.Count}" }); return h; }
    static DealRule.Stars S(int halves) => DealRule.Stars.Halves(halves, halves);
    static readonly Named Him = P("Jean-Philippe Mateta", "m_big"), Boss = P("Alex Reed", "m_boss"), Agent = P("Giorgos Kechagias", "g_agent");
    const string One = "I'm going to be exploring my options when my contract expires; I owe it to myself to see what might be available", Two = "We're ambitious and we want to achieve great things, but we need you to be a part of that.", Three = "I like what I'm hearing, but words are easy. I'd want to see it in a new contract.";
    static MeetFacts Start(MeetKind kind) { var r = new MeetFacts { Kind = kind, Today = (2026, 8, 1) }; var f = r.Day; f.Settled = f.Known = f.Ready = f.OursHome = true; r.Room.Boss = Boss; return r; }

    static MeetFacts Man()
    {
        var r = Start(MeetKind.Player); var f = r.Day; f.Asker = Him; f.Paper = "Highly influential player"; f.AskerSaid = "Pessimistic"; f.AskerLevel = 2; f.Question = One;
        r.In.Add(new Sat { P = Him, Nature = "Balanced", Standing = "Highly influential player", Mood = "Pessimistic", Level = 2, Speaks = true }); r.In.Add(new Sat { P = P("Tom Cox", "m_agent"), Sort = "Agent", Mood = "Unhappy", Level = 2 });
        var m = r.Man = new MeetMan { P = Him, Plays = "ST (C)", Mask = 16384, Age = 29, Nation = "France", Nature = "Balanced", Morale = "Good", Value = "\u00a324M - \u00a329M", Now = S(7), May = S(7), From = (2024, 8, 5), Until = (2027, 6, 30), Left = "11 months", Wage = "\u00a355K p/w", Time = "Star Player", Clause = "None", Suitors = 2, Status = "Not set", Felt = true, Promised = true };
        foreach (var y in new[] { "2025/26|33|14|3|6.98", "2024/25|37|14|2|7.02", "2023/24|35|16|5|7.11" }.Select(s => s.Split('|'))) m.Years.Add(new MeetSeason { Year = y[0], Club = "Crystal Palace", Games = y[1], Goals = y[2], Assists = y[3], Rating = y[4] });
        foreach (string s in new[] { "Playing time", "Manager's handling of the team", "Club facilities", "Form last season" }) m.Pleased.Add(P(s, null)); foreach (string s in new[] { "Length of contract", "Club's transfer activity" }) m.Worried.Add(P(s, null));
        foreach (var (n, a, b, until) in new[] { ("Jean-Philippe Mateta", 7, 7, "30/6/2027"), ("J\u00f8rgen Strand Larsen", 7, 8, "30/6/2030"), ("Eddie Nketiah", 6, 6, "30/6/2029"), ("Zach Marsh", 2, 5, "30/6/2028") }) r.Squad.Add(new Rival { P = P(n, null), Mask = 16384, Now = S(a), May = S(b), Until = until });
        f.Says.AddRange(new[] { G("Threaten", "Look, if you're not going to commit your future to this club, I won't be able to involve you moving forward."),
            G("Convince", "I would really implore you to commit your future to this club as soon as possible. I want you here.", "I thought you were really interested in extending your time here?", "Why would you want to leave? You're happy here, right?", "It's at times like this when I ask players to think about what the club has done for them and to be loyal. I hope you understand that.", "If I'm honest I think you're being led astray by your agent. Surely you want to stay here?", "I don't think the market is there for you to move on. Staying here is comfortably your best bet.", "The grass isn't always greener, it'd be a risk if you left.", Two),
            G("Accept", "I understand the desire to explore your options, and won't try and convince you to do otherwise if that's what you wish to do.") }); return r;
    }
    static MeetFacts Over()
    {
        var r = Man(); var f = r.Day; f.Done = true; f.Question = ""; f.Says.Clear(); f.AskerSaid = r.In[0].Mood = "Pleased"; f.AskerLevel = r.In[0].Level = 7; r.In[1].Mood = "Neutral"; r.In[1].Level = 4; r.In[0].Speaks = false; r.Man.Promises.Add(new MeetPromise { Said = "Offer a new contract", Days = 92 });
        r.Past.AddRange(new[] { (Him, One, false), (Boss, Two, true), (Him, Three, false), (Boss, "I'll have an offer for you within the next three months.", true), (Him, "That's all I wanted to hear. I'll wait for it.", false) });
        r.Ended.Add(("Notable highlights", new() { ("Jean-Philippe Mateta is willing to talk about a new contract", ""), ("Tom Cox was not convinced", "") })); r.Ended.Add(("Promises", new() { ("Offer Jean-Philippe Mateta a new contract", "3 months left") })); r.Ended.Add(("Actions", new() { ("Jean-Philippe Mateta will not look for another club for now", "") })); return r;
    }
    const string Clubs = "Man_City mci 8 1 2 14 25 1|Arsenal ars 7 2 2 9 23 1|Liverpool liv 7 2 2 15 23 1|Tottenham tot 5 3 3 4 18 1|Fulham ful 4 5 2 4 17 2|Coventry cov 4 4 3 -4 16 0|Crystal_Palace cry 4 4 3 1 16 0|Man_Utd mun 4 5 2 2 17 0|Leeds_Utd lee 3 5 3 0 14 0|Brighton bri 4 2 5 -8 14 0|Chelsea che 3 4 4 2 13 0|Nottm_Forest nfo 3 4 4 -1 13 0|Brentford bre 3 4 4 -1 13 0|Ipswich_Town ips 2 6 3 -4 12 0|Everton eve 2 5 4 0 11 0|Sunderland sun 2 5 4 -3 11 0|Newcastle new 3 4 4 -4 13 0|Bournemouth bou 1 6 4 -5 9 9|Aston_Villa avl 1 4 6 -8 7 9|Hull_City hul 1 4 6 -10 7 9";
    static readonly Dictionary<string, Named> Club = Clubs.Split('|').Select(s => s.Split(' ')).ToDictionary(p => p[1], p => P(p[0].Replace('_', ' '), "e_" + p[1]));
    static MeetFacts Team()
    {
        var r = Start(MeetKind.Team); r.Room.Mood = "Tense"; var f = r.Day; f.MoreName = "Additional actions"; f.More.Add(new Say { Text = "End the meeting", Path = "exit:0" }); f.Us.H.Team = Club["ars"];
        foreach (var p in "Raya|GK|1|Highly influential|45|Calm|5;Saliba|D (C)|4|Highly influential|30|Concerned|2;Gabriel|D (C)|4|Highly influential|45|Annoyed|1;J. Timber|D (RLC)|4|Highly influential|30|Neutral|4;Calafiori|D (LC)|4|Influential|30|Neutral|4;Lewis-Skelly|D (L)|4|Influential|45|Pleased|7;Konsa|D (C)|4||90|Neutral|4;Mosquera|D (RC)|4||0|Concerned|2;Hincapié|D (LC)|4||30|Neutral|4;Zubimendi|DM|11|Influential|45|Pleased|7;Bruno G.|DM|11|Highly influential|30|Pleased|7;Rice|DM|11|Team leader|0|Concerned|2;Merino|DM|11|Influential|0|Neutral|4;Ødegaard|M/AM C|13|Team leader|30|Annoyed|1;Eze|M (C)|13|Highly influential|45|Neutral|4;Madueke|M (R)|13|Influential|30|Neutral|4;Tzolis|M (L)|13||45|Pleased|7;Havertz|M/AM C|19|Highly influential|65|Pleased|7;Gyökeres|ST (C)|24|Influential|30|Concerned|2;Arrizabalaga|GK|1||30|Neutral|4".Split(';').Select(s => s.Split('|'))) r.In.Add(new Sat { P = P(p[0], "a_" + p[0]), Plays = p[1], Standing = p[3], Glad = double.Parse(p[4]), Mood = p[5], Level = int.Parse(p[6]), Speaks = p[0] == "\u00d8degaard" }); r.In = MeetRule.Up(r.In);
        f.Asker = P("Martin \u00d8degaard", "a_Odegaard"); f.Paper = "Team leader"; f.AskerSaid = "Annoyed"; f.AskerLevel = 1; f.Question = "We hear you, but some of us feel we've been left on our own in the last few matches. What are you going to change?";
        f.Says.AddRange(new[] { G("Convince", "Nothing about how we play. It has worked before and it will work again if everybody sticks to it.", "I'll take a look at how we set up away from home. That part is on me."), G("Praise", "I've seen how hard you all work every day, and that's why I know the results will come."), G("Criticise", "I'd rather talk about what you're going to change. The last two performances weren't good enough.") });
        r.Past.AddRange(new[] { (Boss, "I've called you together because our results haven't been good enough lately.", true), (P("Declan Rice", "a_Rice"), "We know. Nobody in here is happy with it either.", false), (Boss, "Then I want to see a reaction, starting on Saturday.", true) });
        int n = 0; foreach (var p in Clubs.Split('|').Select(s => s.Split(' ')).OrderByDescending(p => int.Parse(p[6])).ThenByDescending(p => int.Parse(p[5]))) { n++; f.Table.Add(new CompRow { Pos = n, Team = Club[p[1]], Ours = p[1] == "ars", Zone = n <= 4 ? 1 : n == 5 ? 2 : n >= 18 ? 9 : 0, Played = "11", Won = p[2], Drawn = p[3], Lost = p[4], Diff = p[5], Points = p[6] }); } f.League = P("Premier League", "");
        foreach (var p in "new,A,0 - 2,21/11/2026|ful,H,1 - 1,7/11/2026|mci,A,0 - 1,31/10/2026|bre,H,2 - 0,24/10/2026|lee,A,3 - 1,17/10/2026|sun,H,2 - 0,3/10/2026|hul,A,4 - 0,26/9/2026".Split('|').Select(s => s.Split(','))) { var g = new Game { Opp = Club[p[0]], Home = p[1] == "H", Score = p[2], Day = p[3], Over = true }; g.Result = ClubRead.Result(g.Score); f.Last.Add(g); }
        foreach (var p in "cry,A,28/11/2026|liv,H,5/12/2026|cov,A,12/12/2026|che,H,19/12/2026|eve,A,26/12/2026|bou,H,30/12/2026|tot,A,2/1/2027".Split('|').Select(s => s.Split(','))) r.Room.Next.Add(new Game { Opp = Club[p[0]], Home = p[1] == "H", Day = p[2] }); return r;
    }
    static MeetFacts Agents(bool later)
    {
        var r = Start(MeetKind.Agent); var f = r.Day; f.Asker = Agent; f.Paper = "Dani Garc\u00eda's agent"; r.Sort = "Regional Agent"; r.Bond = "No relationship with you"; r.Wanted = true;
        r.Man = new MeetMan { P = P("Dani Garc\u00eda", "g_man"), Club = P("Atromitos", null), Plays = "DM, M (C)", Age = 36, Nation = "Spain", Value = "\u00a3250K - \u00a3800K", Wage = "\u00a34.9K p/w", Until = (2027, 6, 30), Report = "You need to request a member of your scouting staff to compile a report on this player." };
        const string ask = "We're very keen on signing Dani Garc\u00eda and want to know what it'll take to get a deal done.";
        if (!later) { f.Question = "What can I do for you?"; f.Says.AddRange(new[] { G("Very Interested", ask), G("Interested", "We're keen on signing Dani Garc\u00eda and would like to know more about what the demands would be."), G("Slightly Interested", "We're looking at a few players right now, but we'd be keen to know if Dani Garc\u00eda is interested in joining us and what the demands might be."), G("Curious", "Dani Garc\u00eda has come up on our radar and we were wondering if he might be available and would have any interest in joining our club?") }); return r; }
        f.Question = "He'd be interested in the move. This is what he would be looking for."; f.Says.AddRange(new[] { G("Positive", "That sounds reasonable. We'll be in touch with his club."), G("Negative", "That's more than we had in mind. Thanks for your time.") }); r.Past.AddRange(new[] { (Agent, "What can I do for you?", false), (Boss, ask, true) }); foreach (string s in new[] { "Regular Starter", "Wage of about \u00a38K p/w", "Contract until 2028", "Agent fee of about \u00a325K" }) r.Wants.Add(P(s, null)); return r;
    }
    static MeetFacts Chat(bool over)
    {
        var r = Man(); r.Kind = MeetKind.Chat; var f = r.Day; f.AskerSaid = "Pleased"; f.AskerLevel = 7; f.Says.Clear(); f.Question = "What did you want to talk about?"; f.Says.AddRange(new[] { G("Praise", "You've been excellent in training this week. Keep it going.", "I wanted to say well done for your display on Saturday."), G("Criticise", "I expect more from you than I saw on Saturday.") }); f.More.Add(new Say { Text = "Nothing for now", Path = "exit:0" });
        if (over) { f.Done = true; f.Question = ""; f.Says.Clear(); f.More.Clear(); r.Sum = "Jean-Philippe Mateta is pleased that his work in training has been noticed."; r.Past.AddRange(new[] { (Him, "What did you want to talk about?", false), (Boss, "You've been excellent in training this week. Keep it going.", true), (Him, "Thank you, boss. That means a lot.", false) }); } return r;
    }

    // Every state the pages can be in: before FM has said anything, a talk's start, an answer given, its end; a meeting's start, FM's further actions open, one with many players and none
    // of the league, its end; an agent's window before and after a question, with much to say; a short talk and its end
    internal static IEnumerable<(string, Bx)> Pages(float w = 2258, float h = 885)
    {
        string n = w < MatchGrid.LeastW ? "-169" : ""; (string, Bx) P(string name, MeetFacts r) => ("meeting-" + name + n, r.Window ? MatchGrid.MeetWindow(r) : MatchGrid.Meeting(r, w, h));
        yield return P("player", Man()); yield return P("over", Over()); yield return P("team", Team()); foreach (var kind in new[] { MeetKind.Player, MeetKind.Team, MeetKind.Agent, MeetKind.Chat }) { var e = new MeetFacts { Kind = kind }; e.Day.Ready = false; yield return P("empty-" + kind.ToString().ToLowerInvariant(), e); }
        var said = Man(); said.Day.Said = Two; yield return P("said", said);
        var bare = Man(); bare.Man = new MeetMan { P = Him }; bare.Squad.Clear(); bare.In.RemoveAt(1); yield return P("bare", bare);
        var more = Team(); more.Day.Open = "more"; more.Day.More.Add(new Say { Text = "Tell them it's up to them", Path = "more:0" }); yield return P("more", more);
        var many = Team(); foreach (var q in Team().In.Take(16)) many.In.Add(new Sat { P = q.P, Plays = q.Plays, Mood = q.Mood, Level = q.Level, Standing = q.Standing, Glad = q.Glad }); many.Day.Table.Clear(); many.Room.NoTable = true; many.Day.Last.Clear(); many.Day.Question = ""; many.Day.Asker = Boss; many.Day.Paper = ""; many.Day.AskerSaid = ""; many.Past.Clear(); yield return P("many", many);
        var end = Team(); end.Day.Done = true; end.Day.Question = ""; end.Day.Says.Clear(); end.Day.More.Clear(); end.Ended.Add(("Notable highlights", Enumerable.Range(1, 9).Select(i => ($"Player {i} feels that you listened to what he had to say and looks forward to the next few matches with more confidence than before the meeting", "")).ToList())); end.Ended.Add(("Player targets", new() { ("Martin \u00d8degaard: Score or assist in the next three matches", "3 matches left") })); yield return P("end", end);
        yield return P("agent", Agents(false)); yield return P("agent-later", Agents(true)); yield return P("chat", Chat(false)); yield return P("chat-over", Chat(true));
        var much = Agents(true); for (int i = 0; i < 3; i++) much.Wants.AddRange(much.Wants.Take(4).ToList()); much.Man.Report = much.Man.Report.Replace("compile", "watch him and compile"); much.Day.Says.AddRange(Agents(false).Day.Says); yield return P("agent-much", much);
    }
}
