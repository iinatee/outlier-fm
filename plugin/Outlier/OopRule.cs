using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The roles out of possession, by the words of their names: FM's number of each (RoleNames), which FM is asked with for the attributes that count in it, and OUR reading of those attributes, for
// where FM gives none (owner, on 0.56.0: "Nothing shows for OOP"). FM's lists of a player's attributes are marked for roles in possession only. No FM types (TrainingTests)
internal static class OopRule
{
    private sealed record Kind(string Picture, string Key, string Good, params (string Word, string End, string Key, string Good)[] Ways);
    // The plain role, then what each way of playing it asks for on top
    private static readonly Dictionary<string, Kind> Kinds = new()
    {
        ["gk"] = new("OPGoalkeeper", "Aerial Reach|Command of Area|Handling|Reflexes|Positioning|Concentration", "Communication|One on Ones|Agility|Anticipation|Decisions|Throwing",
            ("sweep", "-Sweeper", "Rushing Out|Anticipation|One on Ones", "Acceleration|Composure"), ("hold", "-LineHolding", "Agility", "Bravery")),
        ["cb"] = new("OPCentralDefender", "Marking|Tackling|Heading|Positioning|Jumping Reach|Strength", "Anticipation|Concentration|Bravery|Decisions|Composure|Aggression|Pace",
            ("stopp", "-Stopping", "Aggression|Bravery|Anticipation", "Acceleration"), ("cover", "-Covering", "Anticipation|Concentration|Pace", "Acceleration")),
        ["wcb"] = new("OPWideCentralDefender", "Marking|Tackling|Positioning|Heading|Strength|Jumping Reach", "Anticipation|Concentration|Pace|Acceleration|Agility|Decisions|Work Rate",
            ("stopp", "-Stopper", "Aggression|Bravery|Anticipation", ""), ("cover", "-Covering", "Anticipation|Concentration|Pace", "")),
        ["fb"] = new("OPFullBack", "Marking|Tackling|Positioning|Concentration|Anticipation", "Teamwork|Work Rate|Stamina|Pace|Acceleration|Decisions|Strength",
            ("press", "-Pressing", "Work Rate|Aggression|Stamina", "Bravery"), ("hold", "-Holding", "Decisions", "Heading|Jumping Reach")),
        ["wb"] = new("OPWingBack", "Marking|Tackling|Positioning|Work Rate|Stamina", "Teamwork|Anticipation|Concentration|Pace|Acceleration|Decisions",
            ("press", "-Pressing", "Aggression|Anticipation", "Bravery"), ("hold", "-Holding", "Concentration|Anticipation", "Heading|Strength")),
        ["dm"] = new("OPDefensiveMidfielder", "Tackling|Positioning|Anticipation|Concentration|Teamwork", "Marking|Decisions|Work Rate|Strength|Aggression|Stamina",
            ("drop", "-Dropping", "Marking|Heading", "Jumping Reach|Bravery"), ("press", "-Pressing", "Work Rate|Aggression|Stamina", "Acceleration|Bravery"), ("screen", "-Screener", "Decisions", ""), ("cover", "-WideCover", "Work Rate", "Pace|Acceleration|Agility")),
        ["cm"] = new("OPCentralMidfielder", "Tackling|Positioning|Teamwork|Work Rate", "Anticipation|Concentration|Decisions|Stamina|Marking|Aggression",
            ("press", "-Pressing", "Aggression|Stamina|Anticipation", "Acceleration|Bravery"), ("screen", "-Screener", "Concentration|Anticipation|Decisions", ""), ("cover", "-WideCover", "Stamina", "Pace|Acceleration|Agility")),
        ["am"] = new("OPAttackingMidfielder", "Work Rate|Teamwork|Anticipation", "Stamina|Decisions|Aggression|Acceleration|Positioning",
            ("track", "-Tracking", "Marking|Tackling|Positioning|Stamina", "Concentration"), ("central", "-CentralOutlet", "Off the Ball", "Pace|Composure"), ("split", "-SplittingOutlet", "Off the Ball|Acceleration", "Pace|Agility")),
        ["wm"] = new("OPWideMidfielder", "Work Rate|Teamwork|Positioning|Stamina", "Tackling|Marking|Anticipation|Concentration|Decisions|Pace",
            ("track", "-Tracker", "Marking|Tackling|Concentration", ""), ("outlet", "-WideOutlet", "Off the Ball|Acceleration", "Agility")),
        ["w"] = new("OPWinger", "Work Rate|Teamwork|Anticipation", "Stamina|Pace|Acceleration|Positioning|Decisions|Aggression",
            ("track", "-Tracker", "Marking|Tackling|Positioning|Stamina", "Concentration"), ("invert", "-InvertingOutlet", "Off the Ball|Acceleration", "Agility|Composure"), ("outlet", "-WideOutlet", "Off the Ball|Pace|Acceleration", "Agility")),
        ["cf"] = new("OPCentreForward", "Work Rate|Anticipation|Teamwork", "Aggression|Stamina|Acceleration|Decisions|Bravery",
            ("track", "-Tracker", "Stamina|Positioning|Tackling", "Marking|Concentration"), ("central", " - CentralOutlet", "Off the Ball|Strength", "Pace|Composure|Balance"), ("split", "-SplittingOutlet", "Off the Ball|Acceleration", "Pace|Agility")),
    };

    private static (Kind Of, int Way) Find(string role)
    {
        string s = (role ?? "").ToLowerInvariant().Replace('-', ' '); bool Has(string w) => s.Contains(w); bool wide = Has("wide");
        string k = Has("keeper") ? "gk" : Has("centre back") || Has("center back") || Has("central defender") ? wide ? "wcb" : "cb" : Has("full back") || Has("fullback") ? "fb" : Has("wing back") || Has("wingback") ? "wb" : Has("defensive midfielder") ? "dm" : Has("attacking midfielder") ? "am"
            : Has("central midfielder") ? "cm" : Has("wide midfielder") ? "wm" : Has("winger") ? "w" : Has("forward") || Has("striker") ? "cf" : "";
        if (k == "") return (null, -1); var of = Kinds[k]; if (k == "gk") s = s.Replace("keeper", ""); if (k == "w") s = s.Replace("inside", "invert");      // (FM's Inside Outlet Winger)
        return (of, Array.FindIndex(of.Ways, w => s.Contains(w.Word)));
    }
    // FM's number of it, nought where the name isn't known
    internal static long Number(string role) { var (k, way) = Find(role); return k == null ? 0 : RoleNames.Number(false, k.Picture + (way < 0 ? "" : k.Ways[way].End)); }
    // The attributes: 2 key, 1 preferable, as FM marks them
    internal static Dictionary<string, int> Marks(string role)
    {
        var o = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); var (k, way) = Find(role); if (k == null) return o;
        void Put(string all, int mark) { foreach (string a in all.Split('|', StringSplitOptions.RemoveEmptyEntries)) o[a] = Math.Max(mark, o.GetValueOrDefault(a)); }
        Put(k.Key, 2); Put(k.Good, 1); if (way >= 0) { Put(k.Ways[way].Key, 2); Put(k.Ways[way].Good, 1); } return o;
    }
}
