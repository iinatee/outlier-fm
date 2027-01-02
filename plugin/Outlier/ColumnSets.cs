using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Ready-made columns for each list (owner 1 Jan 2027: "add in useful pre-sets throughout"): one press puts all of them in, the most telling first, as many as there is room for. Every list keeps its
// name, and position, age, club or date where it comes with them. No Unity types (ColumnTests)
internal static class ColumnSets
{
    internal const string Group = "Ready-made sets";
    private static readonly string[] Always = { "date", "age", "position", "club" };
    private static string A(string names) => string.Join(",", names.Split(',').Select(n => "a:" + n.Replace(" ", "").ToLowerInvariant()));
    private static string S(string keys) => string.Join(",", keys.Split(',').Select(k => "s:" + k.ToLowerInvariant()));
    private static readonly (string Name, string Keys)[] OfPlayers =
    {
        ("Season so far", "average,apps,goals,assists,best,minutes,morale"),
        ("Fitness", "condition,sharp,risk,missed,load,morale"),
        ("Contract and value", "wage,expires,ends,left,value,playing,release,clubs,status,share,fee"),
        ("Ability and potential", "now,ability,then,grow,score,personality,found,rank"),
        ("Attributes: goalkeeper", A("Reflexes,One on Ones,Handling,Aerial Reach,Command of Area,Kicking,Throwing,Communication,Rushing Out,Positioning,Concentration,Agility")),
        ("Attributes: defender", A("Tackling,Marking,Positioning,Heading,Strength,Jumping Reach,Anticipation,Concentration,Pace,Acceleration,Passing,Composure")),
        ("Attributes: midfielder", A("Passing,Vision,First Touch,Technique,Decisions,Work Rate,Stamina,Teamwork,Tackling,Anticipation,Composure,Positioning")),
        ("Attributes: winger", A("Pace,Acceleration,Dribbling,Crossing,Technique,First Touch,Flair,Agility,Off the Ball,Passing,Finishing,Work Rate")),
        ("Attributes: forward", A("Finishing,Off the Ball,Composure,Pace,Acceleration,First Touch,Anticipation,Heading,Technique,Dribbling,Strength,Long Shots")),
        ("Stats: attacking", S("G,xG,npxG,Sh,SoT,npxGxA,Drb")), ("Stats: creating", S("Ast,xA,KP,OKP,CC,Prog,Pas%,CrA")),
        ("Stats: defending", S("Tck,Tck%,Int,Hdr%,Clr,Blk,PossW,Press")), ("Stats: goalkeeping", S("xGP,Sv%,xSv%,CS,Con,Sav,Held%")),
    };
    // of the lists of players to sign: those of scouting before the others, and what the scouts say in two of them
    private static readonly (string Name, string Keys)[] OfSigning = new[] { ("Scouting", "position,age,club,side,scouts,ability,known,found,scout,report") }.Concat(OfPlayers.Where(s => s.Name != "Fitness").Select(s => s.Name switch { "Ability and potential" => (s.Name, "ability,role,score,scouts,known,side,personality"), "Contract and value" => (s.Name, "value,wage,ends,joins,release,clubs,playing,fee"), _ => s })).ToArray();
    private static readonly (string Name, string Keys)[] OfTable =
    {
        ("Results", "played,won,drawn,lost,for,against,diff,points,form"), ("Form and matches", "played,diff,points,form,last,next"), ("Expected goals", "played,points,xg,xga,xgd,xgg,xgag,ball"),
        ("Per game", "played,points,ppg,win,gfg,gag,xgg,xgag"), ("Defence and discipline", "played,points,against,gag,xga,clean,yellow,red"),
    };

    private static readonly Dictionary<string, List<(string Name, List<string> Keys)>> Known = new();
    // A set of a list's own that isn't always the same, before all others (FindTable: what the role needs)
    internal static readonly Dictionary<string, (string Name, List<string> Keys)> Before = new();
    internal static List<(string Name, List<string> Keys)> Of(ColList l)
    {
        var all = Kept(l); return Before.TryGetValue(l.Id, out var b) ? all.Prepend((b.Name, b.Keys.Where(k => l.Of(k) != null).ToList())).ToList() : all;
    }
    private static List<(string Name, List<string> Keys)> Kept(ColList l)
    {
        if (Known.TryGetValue(l.Id, out var o)) return o; o = new();
        var all = l.Id == "league-table" ? OfTable : l.Id.StartsWith("teams-", StringComparison.Ordinal) ? l.All.Where(c => c.Key != l.First).GroupBy(c => c.Group).Select(g => (g.Key, string.Join(",", g.Select(c => c.Key)))).Append(("The whole picture", "gf,ga,xg,xga,share,ppda,sot,cs")).ToArray() : l.Of("side") != null ? OfSigning : OfPlayers;
        var before = all == OfPlayers || all == OfSigning ? Always.Where(k => l.Standard.Contains(k) && l.Of(k) != null).ToList() : new();
        foreach (var (name, keys) in all)
        {
            var k = keys.Split(',').Where(q => l.Of(q) != null && !before.Contains(q)).ToList(); if (k.Count < 2) continue;
            // in the list's own order: what stands before the name there (a deal's date) stays before it
            o.Add((name, l.Standard.Where(q => q == l.First || before.Contains(q)).Concat(k).ToList()));
        }
        return Known[l.Id] = o;
    }
    // As many of a set as the list has room for, the first ones first
    internal static List<string> Fitting(ColList l, List<string> keys, float room, float gap) { var o = new List<ListCol>(); foreach (string k in keys) { var c = l.Of(k); o.Add(c); if (!ColumnRule.Fits(o, room, gap)) o.RemoveAt(o.Count - 1); } return o.Select(c => c.Key).ToList(); }
}
