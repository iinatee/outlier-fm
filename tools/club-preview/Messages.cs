using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Messages in their one frame (MessageFramePlan), drawn whole: the header and the foot stand for the skin's. People and figures made up
internal static class Messages
{
    private const float W = 1542, H = 860; private static readonly List<string> A = new() { "Attacking|13", "Defending|14", "Fitness|11", "Mental|15", "Set Pieces|10", "Tactical|16", "Technical|12", "Working With Youngsters|14" }, B = new() { "Adaptability|15", "Authority|14", "Determination|16", "Motivating|17", "People Management|15" }, C = new() { "Judging Player Ability|15", "Judging Player Potential|13", "Judging Staff Ability|12", "Negotiating|11", "Tactical Knowledge|16" };
    private static List<ManagerPlan.Attr> L(List<string> l) => l.Select(s => new ManagerPlan.Attr { Name = s.Split('|')[0], Value = double.Parse(s.Split('|')[1]) }).ToList();
    private static Bx Whole(string title, string from, MsgFacts f, params (string, bool)[] buttons)
    {
        var p = new Bx { W = W, H = H }; var hd = p.Add(new Bx { Key = "hd", W = W, H = 78, Fill = Olr.Bar }); hd.Add(new Bx { X = 29, Y = 14, W = 48, H = 48, Face = new Named(from) { Ref = "player" } }); Sheet.T(hd, 89, 10, 1200, title, 23, Olr.White, true); Sheet.T(hd, 89, 44, 600, from, 14, Olr.Soft); Sheet.T(hd, W - 100, 28, 70, "09:00", 14, Olr.Soft, false, 1); hd.Add(new Bx { Y = 76, W = W, H = 2, Fill = 0xC8102E });
        float h = H - 78 - 72, w = W - MessageFramePlan.SideW; if (f.Own) { var m = MessageFramePlan.Main(f, w, h); m.Y = 78; m.Key = "m"; p.Add(m); } var s = MessageFramePlan.Side(f, h); s.X = w; s.Y = 78; s.Key = "s"; p.Add(s); p.Add(new Bx { Key = "ln", X = w, Y = 78, W = 1, H = h, Fill = Olr.Rule });
        var ft = MessageFramePlan.Foot(W, buttons.Length > 1 ? buttons[1].Item1 : "", true, buttons.Length > 0 ? buttons[0].Item1 : "", true); ft.Y = H - 72; ft.Key = "ft"; p.Add(ft); return p;
    }
    internal static IEnumerable<(string, Bx)> Pages()
    {
        var f = new MsgFacts { Kind = MsgKind.Staff, Who = new("Íñigo Domínguez") { Ref = "player" }, Job = "Assistant Manager", Staff = new StaffFacts { Own = L(A), Mental = L(B), Knowledge = L(C) } }; f.Text.Add(new("Liverpool have offered Crystal Palace\u2019s Íñigo Domínguez a job as assistant manager. Crystal Palace will be due \u00a32,500,000 in compensation."));
        f.About.Put("Age", "48"); f.About.Put("Club", "Crystal Palace"); f.About.Put("Wage", "\u00a315K p/w"); var o = f.Part("Offer"); o.Put("From", "Liverpool"); o.Put("Job", "Assistant Manager"); o.Put("Compensation", "\u00a32,500,000");
        yield return ("msg-offer", Whole("Liverpool approach for Domínguez", "Markus Krösche", f, ("Ask Domínguez to Stay", true), ("View Profile", false)));
        f = new MsgFacts { Kind = MsgKind.Match, Home = new("Fulham") { Ref = "club" }, Away = new("Crystal Palace") { Ref = "club" }, Score = "1 - 4", Match = MatchPasts.Facts(false) }; f.Text.Add(new("Here\u2019s an analysis report of the team\u2019s recent performance against Fulham, a match we won 4-1. We should be very happy with the result. We outplayed the opposition and the scoreline reflects the quality we showed."));
        f.About.Put("Competition", "Premier League"); f.About.Put("Date", "5 September 2026"); f.About.Put("Kick-off", "16:30"); f.About.Put("Stadium", "Craven Cottage"); f.About.Put("Attendance", "29,589"); var g = f.Part("Expected goals"); g.Put("Fulham", "0.67"); g.Put("Crystal Palace", "2.12");
        f.Findings = MessageFrameRule.Findings(new[] { ("Match Momentum", "We were fairly well dominated throughout the first half.", 0), ("Match Momentum", "We were the more dominant side in the second half.", 1), ("xG Match Story", "We won the match deservedly as we created better opportunities than our opponent.", 2), ("Pass Map", "We completed a large number of passes in the match.", 3), ("Pass Map", "They completed a decent number of passes in the match.", 4) });
        yield return ("msg-findings", Whole("Premier League: Fulham 1-4 Crystal Palace: Key Findings", "Jordi Melero", f, ("Open Match Report", false)));
        f.Findings.Add(new MsgFinding { Title = "Shot Map", Row = 5 }); f.Findings[^1].Says.Add("Most of our shots came from inside the penalty area, which is great to see."); yield return ("msg-findings-more", Whole("Premier League: Fulham 1-4 Crystal Palace: Key Findings", "Jordi Melero", f, ("Open Match Report", false))); f.Match = null; yield return ("msg-findings-none", Whole("Premier League: Fulham 1-4 Crystal Palace: Key Findings", "Jordi Melero", f));
        f = new MsgFacts { Kind = MsgKind.Player, Who = new("Vitor Roque") { Ref = "player" }, Job = "Striker" }; f.Text.Add(new("Crystal Palace\u2019s channel forward Vitor Roque has wowed the fans at Selhurst Park this month with some outstanding performances and has duly won the English Premier League Young Player of the Month.")); f.Text.Add(new("The 22 year-old channel forward has been in excellent form, scoring an impressive two goals in two appearances."));
        f.About.Put("Age", "22"); f.About.Put("Club", "Crystal Palace"); var m = f.Part("Award"); m.Put("Award", "Young Player of the Month"); m.Put("Appearances", "2"); m.Put("Goals", "2"); f.Voices = new() { new() { Who = new("Crystal Palace") { Ref = "club" }, IsClub = true, Says = "Vitor Roque has been presented with Young Player of the Month for being March\u2019s best. #Palace" }, new() { Who = new("Alessandro Dean"), Fake = true, Initials = "AD", Says = "Haha, he wasn\u2019t even in the top three most deserving this month, but reputations count for more don\u2019t they? #VitorRoque #Palace" }, new() { Who = new("Finlay Egan-Riley"), Fake = true, Initials = "FE", Says = "Woohoo! An award for Vitor Roque! #VitorRoque #Palace" } };
        yield return ("msg-award", Whole("Crystal Palace\u2019s Vitor Roque named March\u2019s Young Player of the Month", "Nico Armstrong", f, ("Congratulate Vitor Roque on Award", true), ("Premier League News", false)));
        f = new MsgFacts { Kind = MsgKind.Advice }; f.Places.AddRange(new[] { new MsgPlace { Title = "Actions", Says = "All", N = 4, On = true, Do = "a" }, new() { Title = "Actions", Says = "Suitable Vice Captain", N = 1, Do = "b" }, new() { Title = "Actions", Says = "Players To Move Between Squads", N = 2, Do = "c" }, new() { Title = "Observations", Says = "All", N = 15, Do = "d" } });
        yield return ("msg-advice", Whole("Development Advice", "Bernardo Cueva", f, ("Apply Available Actions", true), ("Acknowledge All Advice", false)));
    }
}
