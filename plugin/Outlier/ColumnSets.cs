using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Ready-made columns for each list (owner 1 Jan 2027: "add in useful pre-sets throughout"). What a list is there for always stays (owner 2 Jan 2027, on Individual Training: "none of the pre-sets were suitable
// because they changed the function of the list"): its Core, such as what sets a player's training. A set only says what stands beside that, the most telling first, as many as there is room for. Each list has
// sets of its own, for what it holds; those for a position are only offered while the list is of that position (Places). No Unity types (ColumnTests)
internal static class ColumnSets
{
    internal const string Group = "Ready-made sets";
    private static string A(string names) => string.Join(",", names.Split(',').Select(n => "a:" + n.Replace(" ", "").ToLowerInvariant()));
    private static string S(string keys) => string.Join(",", keys.Split(',').Select(k => "s:" + k.ToLowerInvariant()));

    // For: the positions (Posn.Group) a set is for; "": any. Mixed: also where players of every position stand together
    private sealed record Set(string Name, string Keys, string For = "", bool Mixed = true);
    private sealed record Plan(string Core, params Set[] Sets);

    private static readonly Set Season = new("Season so far", "average,apps,goals,assists,best"), Body = new("Physical attributes", A("Natural Fitness,Stamina,Pace,Acceleration,Strength,Agility,Balance,Jumping Reach"));
    private static readonly Set[] Stats =
    {
        new("Stats: attacking", S("G,xG,npxG,Sh,SoT,npxGxA,Drb"), "CM AM W ST"), new("Stats: creating", S("Ast,xA,KP,OKP,CC,Prog,Pas%,CrA"), "FB DM CM AM W ST"), new("Stats: defending", S("Tck,Tck%,Int,Hdr%,Clr,Blk,PossW,Press"), "CB FB DM CM"),
        new("Stats: goalkeeping", S("xGP,Sv%,xSv%,CS,Con,Sav,Held%"), "GK", false),
    };
    private static readonly Set[] Attributes =
    {
        new("Attributes: goalkeeper", A("Reflexes,One on Ones,Handling,Aerial Reach,Command of Area,Kicking,Throwing,Communication,Rushing Out,Positioning,Concentration,Agility"), "GK", false),
        new("Attributes: centre-back", A("Tackling,Marking,Positioning,Heading,Strength,Jumping Reach,Anticipation,Concentration,Pace,Acceleration,Passing,Composure"), "CB", false),
        new("Attributes: full-back", A("Crossing,Tackling,Marking,Positioning,Pace,Acceleration,Stamina,Work Rate,Dribbling,Teamwork,Passing,Anticipation"), "FB", false),
        new("Attributes: midfielder", A("Passing,Vision,First Touch,Technique,Decisions,Work Rate,Stamina,Teamwork,Tackling,Anticipation,Composure,Positioning"), "DM CM AM", false),
        new("Attributes: winger", A("Pace,Acceleration,Dribbling,Crossing,Technique,First Touch,Flair,Agility,Off the Ball,Passing,Finishing,Work Rate"), "W", false),
        new("Attributes: forward", A("Finishing,Off the Ball,Composure,Pace,Acceleration,First Touch,Anticipation,Heading,Technique,Dribbling,Strength,Long Shots"), "ST", false),
    };

    private static Plan Deals(string mine, params Set[] more) => new("date,name,club" + mine, new[] { new Set("Season so far", "position,apps,goals,assists,average,best") }.Concat(more).ToArray());
    private static readonly Dictionary<string, Plan> Plans = new()
    {
        ["individual"] = new("name,position,rating,praise,focus,role,oop", new("Progress", "recent,changes,works,now,then"), new("Fitness", "condition,risk,load,sharp,missed"), new("Workload and intensity", "load,intensity,condition,risk"),
            new("Potential", "age,now,then,grow,personality"), new("Character and mentoring", "mentor,personality,morale," + A("Determination,Work Rate,Teamwork")), new("Matches played", "average,apps,morale,goals,assists"), Body),
        ["development"] = new("name,age,position,now,then,line,changes,focus", new("Focus and roles", "works,role,oop"), new("Training lately", "rating,recent,load,praise,intensity"), new("Potential and character", "grow,personality,mentor," + A("Determination,Work Rate")),
            new("Matches played", "apps,average,goals,assists,morale"), new("Fitness", "condition,sharp,risk,missed"), Body),
        ["intensity"] = new("name,condition,intensity", new("Injury risk", "risk,load,missed,position"), new("Match fitness", "sharp,apps,load,position"), new("In training", "rating,load,recent,focus"), new("Made for hard work", A("Natural Fitness,Stamina,Work Rate,Strength") + ",age,risk")),
        ["players"] = new("name,club,age,position,minutes,score", new[] { new Set("Strengths and weakness", "best1,best2,best3,weak"), new Set("Cost and contract", "value,wage,ends,release,clubs,status"), new Set("Scouting", "scouts,now,then,personality,value"), new Set("Season so far", "average,apps,goals,assists,best,value") }.Concat(Stats).Concat(Attributes).ToArray()),
        ["find-players"] = new("name,age,side,ability,role", new[] { new Set("Scouting", "club,scouts,known,found,report,scout"), new Set("Cost and contract", "club,value,wage,joins,ends,release,clubs"), new Set("Season so far", "club,score,average,apps,goals,assists,best") }.Concat(Stats).ToArray()),
        // nobody has watched these: no attributes and no grade
        ["find-unseen"] = new("name,age,club", new[] { new Set("How they came up", "found,position,score,nation,value"), new Set("Season so far", "apps,average,score,goals,assists,best"), new Set("Cost and contract", "value,wage,ends,joins,release,clubs,status") }.Concat(Stats).ToArray()),
        ["scout-reports"] = new("name,position,age,side,scouts,ability", new("The report", "club,found,report,scout,known"), new("Role and character", "role,score,personality,foot,height"), new("Cost and contract", "club,value,wage,joins,ends,release,clubs"), new("Season so far", "club,score,average,apps,goals,assists")),
        ["contracts"] = new("name,age,expires,seasons", new("Terms", "share,wage,release,playing"), new("Keep or sell", "value,clubs,status,left"), new("Worth the wage", "share,now,average,apps,goals,assists"), new("Ability and potential", "now,then,grow,value")),
        ["wages"] = new("name,position,playing,wage,advised", new("Length of contract", "age,expires,left,release"), new("Worth the wage", "average,apps,goals,assists,now,part"), new("Keep or sell", "expires,value,clubs,status"), new("Ability and potential", "age,now,then,grow,part")),
        ["deals-in"] = Deals(",fee", new("The deal", "age,position,addons,board,value"), new("How good they are", "age,position,now,then,average"), new("Contract now", "age,wage,expires,value,playing")),
        ["deals-sold"] = Deals(",fee,profit", new("The deal", "age,position,addons,board"), new("Worth now", "age,position,value,average")),
        ["deals-loan"] = Deals(",apps", new("Coming along", "age,position,now,then,average"), new("Contract and value", "age,expires,wage,value")),
        ["planner"] = new("place,order,name,role,ability", new("Years ahead", "potential,age,expires,status"), new("Contract and value", "age,wage,expires,left,value,release,status"), new("Season so far", "average,apps,goals,assists,best,last5"), new("Fitness", "condition,sharp,risk,missed,morale")),
        ["plannerform"] = new("pkd,name,ability,oop,effect,last,last5", Season, new("Goals and chances", "goals,s:xg,assists,s:xa,s:sh,s:kp"), new("Without the ball", S("Tck,Int,PossW,Press,Hdr%")), new("Fitness", "condition,sharp,risk,missed,morale")),
        ["league-table"] = new("team,played,points", new("Results", "won,drawn,lost,for,against,diff,form"), new("Form and matches", "diff,form,last,next"), new("Expected goals", "xg,xga,xgd,xgg,xgag,ball"), new("Per game", "ppg,win,gfg,gag,xgg,xgag"), new("Defence and discipline", "against,gag,xga,clean,yellow,red")),
        // a competition's teams, tab by tab: each stays what its tab says
        ["teams-overview"] = new("team,gf,ga", new("Goals and chances", "xg,xga,conv,oconv"), new("With the ball", "oposs,share,third,shots"), new("Keeping them out", "xga,cs,faced,ppda")),
        ["teams-attack"] = new("team,shots,sot", new("Finishing", "gf,xg,conv,xgs"), new("Kinds of goals", "gf,npxg,sp"), new("How they get there", "poss,third,comp,xg")),
        ["teams-passing"] = new("team,poss,comp", new("Territory", "share,third,pass"), new("What comes of it", "third,shots,xg,gf"), new("Against the press", "pass,ppda,share")),
        ["teams-defence"] = new("team,faced,ga", new("Chances given away", "xga,oconv,cs"), new("Pressing", "ppda,tck,oposs"), new("At the back", "blk,clr,hdrp,tck")),
        ["teams-duels"] = new("team,hdrp,tck", new("In the air", "hdr,clr,sp"), new("On the ground", "tcka,ppda,blk"), new("Discipline", "yel,red,tcka")),
    };

    // The positions a list has players of at this moment (Posn.Group), where the page knows; without them players of every kind stand together
    internal static readonly Dictionary<string, List<string>> Places = new();
    // A set of a list's own that isn't always the same, before all others (FindTable: what the role needs); only what stands beside the Core
    internal static readonly Dictionary<string, (string Name, List<string> Keys)> Before = new();
    // Columns FM has nothing for at this moment (a cup without figures, no advice on wages): they are in no set. Each page that knows says so
    internal static readonly Dictionary<string, Func<string, bool>> Lacks = new();
    private static bool Has(ColList l, string key) => l.Of(key) != null && (key == l.First || !Lacks.TryGetValue(l.Id, out var no) || !no(key));
    internal static List<string> Core(ColList l) => Plans[l.Id].Core.Split(',').Where(k => Has(l, k)).ToList();
    internal static IEnumerable<string> Named(ColList l) => Plans[l.Id].Core.Split(',').Concat(Plans[l.Id].Sets.SelectMany(s => s.Keys.Split(',')));
    // Each with the Core first: that is what must have room
    internal static List<(string Name, List<string> Keys)> Of(ColList l)
    {
        var o = new List<(string, List<string>)>(); if (!Plans.TryGetValue(l.Id, out var p)) return o; var core = Core(l); var at = Places.TryGetValue(l.Id, out var q) && q.Count > 0 ? q : null;
        void Add(string name, IEnumerable<string> keys) { var k = core.Concat(keys.Where(q => Has(l, q))).Distinct().ToList(); if (k.Count > core.Count) o.Add((name, k)); }
        if (Before.TryGetValue(l.Id, out var b)) Add(b.Name, b.Keys);
        foreach (var s in p.Sets) if (s.For == "" || (at == null ? s.Mixed : s.For.Split(' ').Any(at.Contains))) Add(s.Name, s.Keys.Split(','));
        return o;
    }
    // As many of a set as the list has room for, the first ones first; then as they stand in the list when it comes, and what it doesn't come with at the end
    internal static List<string> Fitting(ColList l, List<string> keys, float room, float gap)
    {
        var o = new List<ListCol>(); foreach (string k in keys) { var c = l.Of(k); o.Add(c); if (!ColumnRule.Fits(o, room, gap)) o.RemoveAt(o.Count - 1); }
        var has = o.Select(c => c.Key).ToList(); return l.Standard.Where(has.Contains).Concat(has.Where(k => !l.Standard.Contains(k))).ToList();
    }
    // What the menu offers: no set that has no room for anything beside the Core, and none twice
    internal static List<(string Name, List<string> Keys)> Offered(ColList l, float room, float gap)
    {
        var o = new List<(string Name, List<string> Keys)>(); var core = Core(l);
        foreach (var (name, keys) in Of(l)) { var k = Fitting(l, keys, room, gap); if (k.Any(q => !core.Contains(q)) && !o.Exists(q => q.Keys.SequenceEqual(k))) o.Add((name, k)); }
        return o;
    }
}
