using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Match days to try the match day pages with (also in Outlier.Tests): The owner's own in his shots of 0.17 (Groningen away), the same after
// the talk, one with everything longer than any likely, one with hardly anything, and the pages before FM has answered.
internal static class MatchDays
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2258, float h = 891)
    {
        foreach (var (n, f) in All())
            for (int p = 0; p < 3; p++)
            {
                if (p == 2 && (n is "roda" or "long" or "heard")) Press(f);
                yield return ($"day-{"nti"[p]}-{n}", p == 0 ? MatchDayPlan.Build(f, w, h) : MatchGrid.Speak(f, p == 1, w, Math.Min(h, 883)));
            }
        foreach (var (n, talk, f) in MatchReports.Spoken()) yield return (n, MatchGrid.Speak(f, talk, w, Math.Min(h, 883)));
        foreach (var (n, g) in Gaps()) yield return ("card-gaps-" + n, TeamGapsPlan.Page(g, w, h + 54));
        // the box and the two cards lie over the whole screen (945 high)
        foreach (var (n, f) in All().Where(q => q.Item1 is not "alone" and not "after" and not "given" and not "group" and not "heard" and not "wordy"))
        {
            yield return ("card-box-" + n, MatchCardsPlan.Box(f, w, h + 54));
            f.Heading = "Instant Result"; string title = f.Title; f.Title = "Are you sure you want to leave this match to your staff?"; f.Plan = n is "bare" or "new" ? "" : "Do not use match plan"; yield return ("card-instant-" + n, MatchCardsPlan.Instant(f, w, h + 54)); f.Title = title;
            yield return ("card-home-" + n, MatchCardsPlan.LineUp(f, true, w, h + 54)); yield return ("card-away-" + n, MatchCardsPlan.LineUp(f, false, w, h + 54));
            yield return ("card-table-" + n, MatchCardsPlan.League(f, w, h + 54));
        }
    }
    // The team talk alone ("talk" and, if wanted, the page's size)
    internal static IEnumerable<(string, Bx)> Talks(float w, float h)
    {
        foreach (var q in Pages(w, h)) if (q.Item1.StartsWith("day-t-")) yield return q; foreach (bool half in new[] { false, true }) { var f = half ? MatchReports.Spoken().First(q => q.Item1 == "day-t-half").Item3 : Roda(); f.Open = MatchGrid.FactsOpen; yield return (half ? "day-t-half-facts" : "day-t-facts", MatchGrid.Speak(f, true, w, h)); f.Open = "more"; yield return (half ? "day-t-half-more" : "day-t-more", MatchGrid.Speak(f, true, w, h)); }
    }
    // Team Selection while somebody picked can't play (screens/fm-windows/v1): as it opens, all replaced, one of them not taken by FM, a place in the eleven that is empty, a long list
    internal static IEnumerable<(string, GapFacts)> Gaps()
    {
        GapMan G(string name, string pic, string plays, double stars, int status = 0, string injury = "", string how = "") => new() { P = W(name, pic), Plays = plays, Status = status, Hurt = status == 1, Injury = injury, Long = how, Best = DealRule.Stars.Halves(stars * 2, stars * 2) };
        GapFacts F(bool longer = false)
        {
            var reyna = G("Mauricio Reyna", "f_reyna", "WB (L)", 4, 1, "Pulled hamstring", "3 weeks"); var gho = G(longer ? "Aleksandar Papastathopoulos-Mitrovi\u0107" : "Farshad Ghorbani", "f_ghorbani", "DM, M (C)", 2.5, 1, longer ? "Fractured cheekbone and a dislocated shoulder" : "Twisted ankle", "10 days");
            var willems = G("Youri Willems", "f_willems", "WB/AM (L)", 4); var romio = G("Romio Matsunagane", "f_matsunagane", "DM, M (RLC)", 2); var pinaev = G("Andrey Pinaev", "f_pinaev", "M (L), AM (RL)", 1); var keeper = G("Kad\u00fa", "", "GK", 2);
            var who = new Dictionary<int, GapMan> { [5] = reyna, [6] = longer ? null : G("Damian Borowicz", "", "DM", 3), [14] = willems, [15] = gho }; if (longer) { who[7] = G("Moise Vlad Paul", "f_paul", "AM (C)", 3, 3); who[8] = G("Renzo", "f_renzo", "AM (C)", 3, 2); who[0] = G("Thabiso Bartlett", "f_bartlett", "GK", 3, 4); }
            willems.As[5] = DealRule.Stars.Halves(8, 8); romio.As[5] = DealRule.Stars.Halves(3, 3); pinaev.As[5] = DealRule.Stars.Halves(4, 4); romio.As[6] = pinaev.As[7] = keeper.As[0] = DealRule.Stars.Halves(5, 6);
            var f = new GapFacts { Auto = true, Said = longer ? "Mauricio Reyna, Aleksandar Papastathopoulos-Mitrovi\u0107, Moise Vlad Paul, Renzo and Thabiso Bartlett are unavailable for this match, and there are not enough players selected to play it." : "Mauricio Reyna and Farshad Ghorbani are injured, and are unavailable for this match." };
            f.Rows.AddRange(GapRule.Find(who, new Dictionary<int, int> { [0] = 1, [5] = 64, [6] = 128, [7] = 8192, [8] = 8192 })); GapRule.Plan(f.Rows, who, who.Values.Where(m => m != null).Concat(new[] { romio, pinaev, keeper }).ToList());
            return f;
        }
        yield return ("opens", F()); yield return ("long", F(true));
        var n = F(); n.Auto = false; yield return ("notable", n);
        var last = G("Andrey Pinaev", "f_pinaev", "M (L), AM (RL)", 1); var d = F(); foreach (var g in d.Rows) g.Done = true;
        d.Rows.Add(new GapPlace { Slot = 14, Label = "S4", Was = d.Rows[0].For, For = last, Stars = last.Best, Done = true, After = d.Rows[0], Moved = "Moved to WB (L)" }); yield return ("done", d);
        var e = F(); e.Rows[0].Done = true; e.Rows[1].Failed = "Not changed. Pick on Tactics"; yield return ("failed", e);
        var b = F(); b.Rows[0].Busy = true; yield return ("busy", b);
    }
    internal static IEnumerable<(string, DayFacts)> All() => new[] { ("roda", Roda()), ("after", After()), ("given", Given()), ("group", OneGroup()), ("heard", Heard()), ("wordy", Wordy()), ("break", Break()), ("long", Long()), ("alone", Alone()), ("clubs", Clubs(20)), ("bare", Bare()), ("new", new DayFacts()) };

    private static Named W(string name, string pic = "", byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };
    private static int Mask(string s) => s switch { "DCL" => 16 | Spots.LeftOf, "DCR" => 16 | Spots.RightOf, "DML" => 128 | Spots.LeftOf, "DMR" => 128 | Spots.RightOf, "MCL" => 1024 | Spots.LeftOf, "MCR" => 1024 | Spots.RightOf, "AML2" => 8192 | Spots.LeftOf, "AMR2" => 8192 | Spots.RightOf, "STL" => 65536, "STR" => 32768, _ => Spots.Mask(s) };
    // "1 Bartlett|Thabiso Bartlett|GK|GK|f_bartlett|7.32|32333|3|79": number, shirt, name, where he stands, FM's words, picture, average, last five, standing, mood
    private static DayMan M(string s)
    {
        var p = s.Split('|'); var q = p[0].Split(' ', 2);
        var m = new DayMan { No = int.Parse(q[0]), Shirt = q[1], P = W(p[1], p[4]), Pos = p[2] == "" ? 0 : Mask(p[2]), Plays = p[3], Rating = p[5] == "" ? double.NaN : double.Parse(p[5], Sheet.Inv) };
        if (p.Length > 6) foreach (char c in p[6]) m.Last.Add(c == '0' ? 0 : c == '1' ? 6.6 : c == '2' ? 7.0 : 7.7);
        if (p.Length > 7) { m.Weight = int.Parse(p[7]); m.Standing = new[] { "", "Influential", "Highly influential", "Team leader" }[m.Weight]; }
        if (p.Length > 8) m.Mood = double.Parse(p[8]);
        if (p.Length > 9 && p[9] != "") { m.Hurt = true; m.Injury = p[9]; }
        return m;
    }
    private static readonly string[] Ours = {
        "1 Bartlett|Thabiso Bartlett|GK|GK|f_bartlett|7.32|32333|3|79", "5 Martelo|Linson Martelo|DCR|D (C)|f_martelo|7.00|21213|3|79", "22 Spasojevi\u0107|Aleksandar Spasojevi\u0107|DC|D (C)|f_spasojevic|7.16|22132|0|100", "4 Fl\u00f4r|Ivandro Fl\u00f4r|DCL|D (C)|f_flor|7.10|32333|3|100",
        "13 Ort\u00edz|V\u00edctor Manuel Ort\u00edz|WBR|WB (R)|f_ortiz|7.38|13333|2|100", "2 Capobianco|Nicol\u00f2 Capobianco|DMR|DM|f_capobianco|6.92|32121|2|39", "25 Borowicz|Damian Borowicz|DML|DM|f_borowicz|6.92|12132|0|59", "14 Willems|Yuri Willems|WBL|WB (L)|f_willems|6.80|11113|1|39",
        "10 Paul|Moise Vlad Paul|AMR2|AM (C)|f_paul|7.34|12131|1|59", "7 Renzo|Renzo|AML2|AM (C)|f_renzo|7.48|33113|1|39", "9 Amorim|Jos\u00e9 Amorim|ST|ST (C)|f_amorim|7.60|13233|0|39" };
    private static readonly string[] Bench = {
        "30 Trujillo|Juan Fernando Trujillo||GK|f_trujillo|6.68|11113|0|19", "3 Gilberto|Gilberto||D (RC), M (C)|f_gilberto|7.16|33133|3|100", "28 Pinaev|Andrey Pinaev||M (L), AM (RL)||6.92|11333|0|19", "18 C\u00e1ceres|Cristi\u00e1n C\u00e1ceres||ST (C)|t_caceres|6.64|11131|0|19",
        "17 Winklaar|Yahzion Winklaar||D/WB (R)|f_winklaar|6.74|11111|3|39", "35 Perez|Eduardo Perez||AM (RC)|f_perez|6.64|11111|0|79", "8 Rodi\u0107|Stefan Rodi\u0107||DM, M (C)|f_rodic|7.10|31113|0|19|Groin strain", "45 Conesa|Jos\u00e9 Conesa||D (RC)||7.60|32331|0|-90|Bruised ankle",
        "55 Matsunagane|Romio Matsunagane||DM, M (RLC)||6.68|11111|0|19", "40 Kad\u00fa|Kad\u00fa||GK||||0|19", "6 Breant|Ma\u00ebl Breant||DM|f_breant|6.92|13113|0|100", "27 Misffut|Sergio Misffut||M/AM (C)|f_misffut|7.14|31112|0|79" };
    private static readonly string[] Theirs = {
        "1 Santander|Cristian Santander|GK|GK|g_santander|", "17 Castillo|Mateo Castillo|DR|D (R)|g_castillo|", "5 Blokzijl|Thijmen Blokzijl|DCR|D (C)|g_blokzijl|", "15 van der Laan|Elvis van der Laan|DCL|D (C)|g_vdlaan|", "16 Strika|Matej Strika|DL|D (L)||", "8 Aankour|Habib Aankour|DM|DM|g_aankour|",
        "6 Onuoha|Eze Onuoha|MCR|M (C)|g_onuoha|", "7 Thiago|Thiago Helguera|MCL|M (C)|g_thiago|", "32 Koster|Mauro Koster|AMC|AM (C)||", "18 Svanb\u00e4ck|Adrian Svanb\u00e4ck|STR|ST (C)|g_svanback|", "19 Norchayev|Husain Norchayev|STL|ST (C)|g_norchayev|" };
    private const string TheirBench = "13 Maarten Paes,12 Damyan Nikolov,30 Isiah Adelij,2 Karim Nasreddine,36 Jaydavon Wolf,4 Mateusz Zajko,47 Luca Martino,48 Olvido Ho-A-Tham,31 Yassir Echchgraoui,40 Marcel Jacobs,50 Vladimir Ljubi\u010di\u0107,33 Durdu Ta\u015ftan";
    private const string Eredivisie = "ajax Ajax 8 7 1 0 +13 22|az AZ 8 6 1 1 +16 19|roda Roda_JC_Kerkrade 6 6 0 0 +19 18|twente FC_Twente 8 5 1 2 +5 16|psv PSV_Eindhoven 8 4 1 3 +2 13|sittard Fortuna_Sittard 8 3 3 2 +3 12|feye Feyenoord 7 2 5 0 +2 11|ado ADO_Den_Haag 8 2 4 2 -1 10|gron FC_Groningen 7 3 1 3 -2 10|cambuur Cambuur 8 3 1 4 -5 10|heer sc_Heerenveen 8 3 1 4 -9 10|nac NAC 8 2 3 3 +2 9|nec N.E.C. 8 2 2 4 -5 8|rkc RKC_Waalwijk 8 2 1 5 -5 7|willem Willem_II 8 2 1 5 -8 7|volendam FC_Volendam 8 1 2 5 -7 5|gae Go_Ahead_Eagles 8 1 1 6 -11 4|utrecht FC_Utrecht 8 0 3 5 -9 3";
    private static Game G(string day, bool home, string score, string opp = "FC Groningen", string pic = "gron") { var g = new Game { Day = day, Opp = W(opp, pic), Home = home, Score = score, Over = true, Comp = W("Eredivisie", "", 2) }; g.Result = ClubRead.Result(score); return g; }
    private static readonly string[] Lines = { "We're doing well and we're on a good run, so let's keep that going, shall we?", "This is a match we should be winning. Make sure we do.", "Enjoy the match, go out and play your own game.", "We're favourites and we should be winning this comfortably.", "Don't let our good run of form come to an end here. Keep it going.", "The fans expect a win, don't let them down.", "There's no pressure on any of us today. Go out and play with that freedom.", "Stick to the plan, stay patient, and we'll be fine." };

    internal static DayFacts Roda()
    {
        var f = new DayFacts
        {
            Settled = true, Known = true, Picked = true, OursHome = false, Time = "16:45", Day = "Sunday 9 October", Ground = "the Euroborg", Sky = "wet, 11\u00b0C", League = W("Eredivisie", "", 2), Ref = W("Edwin van de Graaf", "ref"), Yellows = "2", Reds = "0", Win = 22, Draw = 25, Lose = 53,
            Groups = new[] { "Squad", "Defenders", "Midfielders", "Attackers", "Individuals" }, MoreName = "Hand over to",
            Asker = W("Eduardo Carreira", "carreira"), Paper = "Eurosport", AskerSaid = "Pleased", AskerLevel = 7, Asked = 1, Of = 3, Question = "You have won the last six matches against FC Groningen. Is that sort of run important and can you keep it going on Sunday?",
        };
        f.Home.H = new HomeSide { Team = W("FC Groningen", "gron", 0, "Groningen"), One = 0x0E8F58, Two = 0xE6ECE9, Place = "9th, 10 points", Form = new() { 1, -1, 1, 1, -1 } };
        f.Away.H = new HomeSide { Team = W("Roda JC Kerkrade", "roda", 0, "Roda"), One = 0xE9C31B, Two = 0x15181B, Place = "3rd, 18 points", Form = new() { 1, 1, 1, 1, 1 } };
        f.Home.Back = 0xF4F7F5; f.Home.Fore = 0x0B6B40; f.Away.Back = 0xE9C31B; f.Away.Fore = 0x15140A;
        f.Home.Boss = "Rick Kruys"; f.Home.Captain = "Elvis van der Laan"; f.Home.Scorer = "Adrian Svanb\u00e4ck, 5"; f.Home.Shape = "4-4-2 Diamond Narrow"; f.Away.Shape = "5-2-2-1 Europe"; f.Away.Best = "Mauricio Reyna, 8.38";
        f.Home.H.Out.Add(ReportPlan.Read("Nahuel L\u00f3pez out (foot stress fracture)", "")); f.Home.H.Out.Add(ReportPlan.Read("Elmo van de Beld doubtful (torn groin)", ""));
        f.Away.H.Out.Add(ReportPlan.Read("Mauricio Reyna out (12 days to 5 weeks)", "")); f.Away.H.Out.Add(ReportPlan.Read("Farshad Ghorbani out (7 days to 2 weeks)", ""));
        f.Away.Eleven.AddRange(Ours.Select(M)); f.Away.Bench.AddRange(Bench.Select(M)); f.Home.Eleven.AddRange(Theirs.Select(M));
        f.Home.Bench.AddRange(TheirBench.Split(',').Select(s => { var q = s.Split(' ', 2); return new DayMan { No = int.Parse(q[0]), P = W(q[1]) }; }));
        f.Home.Eleven[3].Captain = f.Away.Eleven[7].Captain = true;
        int n = 0; foreach (var m in f.Away.Eleven.Concat(f.Away.Bench)) m.Row = n++;
        foreach (var (id, name) in new[] { (1, "Champions League"), (2, "Europa League"), (8, "Bottom play-off"), (9, "Relegation") }) f.Zones.Add(new CompZone { Id = id, Name = name });
        f.LeagueOne = 0x2A1C6E; f.LeagueTwo = 0x7A66F0;
        n = 0; foreach (string r in Eredivisie.Split('|')) { var q = r.Split(' '); n++; f.Table.Add(new CompRow { Pos = n, Team = W(q[1].Replace('_', ' '), q[0] == "gron" ? "gron" : "c_" + q[0]), Played = q[2], Won = q[3], Drawn = q[4], Lost = q[5], Diff = q[6], Points = q[7], Ours = n == 3, Zone = n < 4 ? 1 : n == 4 ? 2 : n == 16 ? 8 : n > 16 ? 9 : 0 }); }
        f.Meetings.AddRange(new[] { G("1/5/2033", true, "2 - 1"), G("9/10/2032", false, "1 - 0"), G("6/3/2032", true, "3 - 0"), G("23/11/2031", false, "3 - 0"), G("22/5/2031", true, "2 - 0"), G("23/3/2031", false, "1 - 2"), G("2/11/2030", false, "3 - 1"), G("15/3/2030", true, "0 - 1"), G("28/9/2029", false, "1 - 1"), G("4/5/2029", false, "0 - 2"), G("11/11/2028", true, "2 - 2"), G("3/3/2028", true, "2 - 1") });
        f.Theirs.AddRange(new[] { G("2/10/2033", true, "2 - 1", "Go Ahead Eagles", "c_gae"), G("25/9/2033", false, "0 - 3", "AZ", "c_az"), G("18/9/2033", true, "1 - 0", "FC Volendam", "c_volendam"), G("13/9/2033", false, "2 - 0", "Willem II", "c_willem"), G("8/9/2033", false, "1 - 4", "Ajax", "c_ajax") });
        f.Last.AddRange(new[] { G("18/9/2033", true, "2 - 0", "FC Utrecht", "c_utrecht"), G("13/9/2033", false, "2 - 0", "Napoli", "c_napoli"), G("8/9/2033", true, "2 - 0", "Barcelona", "c_barca") });
        f.Advice.Add(new Advice { Who = W("Rodrigo M\u00e9ndez"), Text = "It's important to mark Eze Onuoha tightly to improve our chances of winning.", Do = "Always mark tightly", Row = "0", Can = true });
        f.Against.Add(new Against { P = W("Eze Onuoha", "g_onuoha"), Said = "Suggested: mark tightly" }); f.Against.Add(new Against { P = W("Adrian Svanb\u00e4ck", "g_svanback"), Said = "5 goals, their top scorer" });
        for (int i = 0; i < Lines.Length; i++) f.Says.Add(new Say { Text = Lines[i], Path = "opt:" + i, Best = i == 0 });
        f.More.AddRange(new[] { "Tim Wolf (Assistant Manager)", "Rodrigo M\u00e9ndez (First Team Coach)" }.Select((s, i) => new Say { Text = s, Path = "opt:8/" + i }));
        return f;
    }

    // Half-time: the score, this match's marks, one gone off for another, the staff's advice taken
    internal static DayFacts Break()
    {
        var f = After(); f.Score = "0 - 1"; f.Stage = "Half-time"; f.Advice[0].Done = true; f.Against[0] = new Against { P = f.Against[0].P, Said = "Mark tightly, press", Set = true };
        var off = f.Us.Eleven[8]; var on = f.Us.Bench[5]; f.Us.Eleven[8] = on; f.Us.Bench.Remove(on); f.Us.Bench.Add(off);
        int i = 0; foreach (var m in f.Us.Eleven) { m.Live = true; m.Rating = 6.4 + i++ % 5 * 0.4; } foreach (var m in f.Us.Bench) { m.Live = true; m.Rating = m == off ? 6.8 : double.NaN; } off.Hurt = true;
        return f;
    }
    // A league of so many clubs
    internal static DayFacts Clubs(int n)
    {
        var f = Roda(); while (f.Table.Count > n) f.Table.RemoveAt(f.Table.Count - 1);
        while (f.Table.Count < n) { int at = f.Table.Count + 1; f.Table.Add(new CompRow { Pos = at, Team = W("Wolverhampton Wanderers " + at, "c_az"), Played = "12", Won = "1", Drawn = "3", Lost = "8", Diff = "-14", Points = "6", Zone = 9 }); }
        return f;
    }
    internal static DayFacts After()
    {
        var f = Roda(); f.Said = Lines[0]; f.Done = true;
        foreach (string s in new[] { "Trujillo:Fired up:22", "Gilberto:Motivated:21", "Breant:Motivated:21", "Kad\u00fa:Fired up:22", "Conesa:Anxious:5", "Borowicz:Motivated:21", "Willems:Motivated:21", "Renzo:Motivated:21" })
        { var q = s.Split(':'); var m = f.Away.Eleven.Concat(f.Away.Bench).First(x => x.Shirt == q[0]); m.Took = q[1]; m.TookLevel = int.Parse(q[2]); }
        foreach (var m in f.Away.Eleven.Concat(f.Away.Bench)) if (m.Took == "") { m.Took = "Normal"; m.TookLevel = 12; }
        return f;
    }

    // As FM has it once the squad has been spoken to (the owner's match of 24 Dec 2026, 20:56): the squad's button is gone, the groups are open and none is chosen
    internal static DayFacts Given() { var f = After(); f.Done = false; f.Said = ""; f.Says.Clear(); f.Groups = f.Groups.Skip(1).ToArray(); f.Closed = new bool[4]; f.Group = -1; f.GroupKey = ""; return f; }
    // ... with FM's own words for how each took it (0.45.1 in FM, 27 Dec 2026: "14 Others" ran out of its box, "Appeared more confi..." in the list), five matches won and two men out
    internal static DayFacts Heard()
    {
        var f = Given(); f.Last.Add(G("4/9/2033", false, "3 - 1", "Cambuur", "c_cambuur")); f.Last.Add(G("26/8/2033", true, "1 - 0", "NAC", "c_nac"));
        var said = new[] { "Seemed pleased", "Looked happy", "Seemed pleased", "Looked happy", "Seemed pleased", "No reaction noted", "Appeared inspired", "Appeared more confident and happier", "Seemed motivated", "Seemed relaxed", "Looked happy" }; var men = f.Us.Eleven.Concat(f.Us.Bench).ToList();
        for (int i = 0; i < men.Count; i++) { bool up = i < said.Length && i != 5; men[i].Took = i < said.Length ? said[i] : i % 3 == 0 ? "No reaction noted" : "Nothing specific noted"; men[i].TookLevel = up ? 6 : 4; } return f;
    }
    // ... and every one in other words, all of them long, some with a long name
    internal static DayFacts Wordy()
    {
        var f = Heard(); var men = f.Us.Eleven.Concat(f.Us.Bench).ToList(); string[] how = { "Appeared more confident and happier", "Seemed a little more anxious and unhappier", "Looked frustrated and demotivated", "Nothing specific noted", "Appeared to have gained confidence", "Seemed a little unhappier", "Looked nervous", "Looked fired-up", "Appeared to have lost confidence", "Seemed motivated", "Appeared uninterested" };
        int[] level = { 7, 2, 1, 4, 7, 1, 2, 8, 1, 6, 2 }; for (int i = 0; i < men.Count; i++) { men[i].Took = how[i % how.Length]; men[i].TookLevel = level[i % how.Length]; }
        men[1].Shirt = "Alexander-Arnold"; men[14].Shirt = "Papastathopoulos"; return f;
    }
    // ... and then with the attackers chosen, and four lines for them (his picture of 21:04)
    internal static DayFacts OneGroup() { var f = Given(); f.Says.AddRange(Roda().Says.Take(4)); f.Group = 2; f.GroupKey = "Attackers"; return f; }

    internal static List<Say> Three(params string[][] of)
    {
        var o = new List<Say>(); string[] names = { "Positive", "Neutral", "Negative" };
        for (int i = 0; i < of.Length; i++) { var h = new Say { Text = names[i % 3], Head = true, Path = "opt:" + i }; for (int j = 0; j < of[i].Length; j++) h.In.Add(new Say { Text = of[i][j], Path = $"opt:{i}/{j}" }); o.Add(h); }
        return o;
    }
    internal static DayFacts Press(DayFacts f)
    {
        f.Says.Clear(); f.MoreName = "Additional actions"; f.Said = ""; f.Done = false; f.Past.Clear(); f.You.Name = "Sam Carter"; f.You.Raw = "Sam Carter"; f.You.Ref = "j_boss"; f.Past.Add(("Roda have made a perfect start to the season. Can you keep it up?", "We take it one match at a time, and the next one is always the hardest."));
        f.Says.AddRange(Three(new[] { "It's something that can provide a little bit of an edge and a boost in confidence. We know we'll have the upper hand and believe we can win.", "It gives us the confidence to go out there and really take the game to them. They'll be aware of the record too but they have the pressure of trying to bring it to an end." },
            new[] { "I'm not going to get drawn into a discussion about statistics that don't matter. The only thing I'm concerned about is how my team matches up to theirs." },
            new[] { "I hope it doesn't lead to complacency. What has happened in the past bears no relation to what could happen in the future and we need to approach the match in the right frame of mind.", "These runs always have to come to an end at some point and when they do they should be celebrated because the bar has then been set for everybody else." }));
        return f;
    }

    // Long names, five substitutes too many, a wordy assistant, a league of 24, eleven in a shape with a crowded line
    internal static DayFacts Long()
    {
        var f = Roda(); f.OursHome = true; (f.Home, f.Away) = (f.Away, f.Home); f.Open = "more";
        f.Title = "You have only named five of the nine substitutes allowed, and Thabiso Bartlett is not fully fit. Proceed to match?";
        f.Home.H.Team = W("Borussia M\u00f6nchengladbach", "roda", 0, "M'gladbach"); f.Away.H.Team = W("Wolverhampton Wanderers", "gron", 0, "Wolves"); f.Ground = "the Philips Stadion of Eindhoven and Surroundings"; f.Day = "Wednesday 28 September"; f.Sky = "light snow, -11\u00b0C"; f.League = W("UEFA Champions League", "", 2);
        f.Home.H.Form = new() { 1, 0, -1, 0, 1 }; f.Home.Boss = "Bartholomew Featherstonehaugh"; f.Away.Boss = "Aleksandar Konstantinopoulos"; f.Win = 91; f.Draw = 6; f.Lose = 3;
        string[] names = { "Papastathopoulos", "Hudson-Odoi", "Aleksandrowicz", "van der Heijden", "Oxlade-Chamberlain", "Papadopoulos", "Mkhitaryan", "Kvaratskhelia", "Alexander-Arnold", "Schweinsteiger", "van Nistelrooij" };
        int i = 0; foreach (var m in f.Home.Eleven) { m.Shirt = names[i]; m.P = W("Maximilian " + names[i], ""); m.No = 88; m.Captain = i == 3; m.Hurt = i % 4 == 1; i++; }
        i = 0; foreach (var m in f.Away.Eleven) { m.Shirt = names[10 - i]; m.P = W("Maximilian " + names[10 - i], ""); m.No = 77; i++; }
        string[] at = { "GK", "DR", "DL", "DCL", "DC", "DCR", "MR", "ML", "MCL", "MCR", "ST" }; for (i = 0; i < 11; i++) f.Away.Eleven[i].Pos = Mask(at[i]);
        for (i = 0; i < 3; i++) { f.Home.Bench.Add(M($"9{i} Hendricks|Constantijn van den Hendricksen||D/WB (RL), DM, M (C)|||12000|2|{-60 + 30 * i}|Torn hamstring")); f.Away.Bench.Add(new DayMan { No = 60 + i, P = W("Constantijn van den Hendricksen") }); }
        for (i = 0; i < 6; i++) { f.Home.H.Out.Add(ReportPlan.Read("Constantijn van den Hendricksen out (twisted ankle and concussion)", "Back in 3 to 5 months")); f.Table.Add(new CompRow { Pos = 19 + i, Team = W("Wolverhampton Wanderers " + i, null, 0, "Wolves " + i), Played = "38", Won = "20", Drawn = "10", Lost = "8", Diff = "+110", Points = "100" }); }
        f.Advice.Clear(); for (i = 0; i < 3; i++) f.Advice.Add(new Advice { Who = W("Bartholomew Featherstonehaugh"), Text = "It would be a good idea to always press and to show Maximilian Oxlade-Chamberlain on to the weaker foot, because the defence behind him is slow to turn and he is their best passer by far.", Do = "Always trigger press and show onto weaker foot", Row = "" + i, Can = true });
        f.Against[0].Set = true; f.Against[0].Said = "Always mark tightly, always press, show onto weaker foot"; f.Against[0].P = W("Maximilian Oxlade-Chamberlain");
        f.Question = "There has been a great deal of talk this week about the future of Maximilian Oxlade-Chamberlain, about the board's view of the last transfer window, and about whether the players still believe in what you are trying to build here. What would you like to say to the supporters who have travelled all this way today?";
        for (i = 0; i < 3; i++) f.Says.Add(new Say { Text = Lines[0] + " " + Lines[4] + " " + Lines[6], Path = "opt:" + (8 + i), Sub = "May not go down well with everybody" });
        return f;
    }
    internal static DayFacts Alone()
    {
        var f = Roda(); f.Alone = true; f.Group = 4; f.GroupKey = "Individuals"; f.Closed = new[] { false, true, false, false, false }; f.Away.Eleven[4].Picked = f.Away.Bench[2].Picked = true; f.Away.Bench[9].Off = true;
        f.OursHome = false; f.Says.RemoveRange(4, 4); f.Table.Clear(); f.Meetings.Clear();
        f.Asked = 3;
        return f;
    }
    internal static DayFacts Bare()
    {
        var f = new DayFacts { Settled = true, Known = true, OursHome = true, Time = "15:00", Day = "Saturday 2 July", League = W("Friendly", "", 2), Groups = new[] { "Squad" } };
        f.Home.H = new HomeSide { Team = W("Roda JC Kerkrade", "roda"), One = 0xE9C31B, Two = 0x15181B }; f.Away.H = new HomeSide { Team = W("Vaalser BC", "") };
        return f;
    }
}
