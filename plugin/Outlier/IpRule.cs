using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// OUR reading of the attributes that count most in a role in possession, by FM's number of it (RoleNames), for where FM marks none: Find Players has to say what a role needs, and at each
// place of the team. FM's own marks stand before it (FindRead). Out of possession: OopRule. No FM types (RoleNamesTests)
internal static class IpRule
{
    private const string Keeper = "Reflexes|Handling|Aerial Reach|Command of Area|Positioning|Concentration|Agility|Communication", Back = "Heading|Marking|Tackling|Positioning|Strength|Jumping Reach|Anticipation|Concentration";
    private static readonly Dictionary<int, string> Of = new()
    {
        [0] = Keeper, [12] = "Passing|Kicking|First Touch|Composure|Reflexes|Handling|Vision|Positioning", [53] = "Reflexes|Handling|Aerial Reach|Command of Area|Concentration|Positioning|Bravery|Agility",
        [1] = Back, [14] = "Passing|First Touch|Composure|Decisions|Technique|Positioning|Tackling|Dribbling", [24] = "Passing|Composure|First Touch|Positioning|Marking|Tackling|Heading|Decisions",
        [29] = "Heading|Marking|Tackling|Strength|Jumping Reach|Bravery|Aggression|Positioning", [51] = "Passing|Tackling|Marking|Positioning|Pace|Dribbling|Composure|Crossing", [54] = "Crossing|Pace|Stamina|Work Rate|Dribbling|Tackling|Off the Ball|Passing",
        [2] = "Tackling|Marking|Positioning|Crossing|Passing|Stamina|Work Rate|Pace", [52] = "Passing|First Touch|Positioning|Composure|Decisions|Tackling|Teamwork|Marking",
        [3] = "Crossing|Pace|Stamina|Work Rate|Dribbling|Off the Ball|Tackling|Technique", [38] = "Crossing|Dribbling|Pace|Acceleration|Stamina|Off the Ball|Technique|Work Rate", [44] = "Passing|First Touch|Decisions|Composure|Technique|Teamwork|Stamina|Tackling", [55] = "Passing|Vision|Technique|First Touch|Decisions|Crossing|Composure|Stamina",
        [4] = "Passing|Tackling|Positioning|Decisions|Teamwork|Anticipation|Concentration|Composure", [15] = "Passing|First Touch|Vision|Technique|Composure|Decisions|Teamwork|Positioning", [16] = "Stamina|Work Rate|Off the Ball|Passing|Tackling|Teamwork|Decisions|Finishing",
        [46] = "Passing|Vision|Stamina|Work Rate|Technique|First Touch|Dribbling|Decisions", [35] = "Positioning|Passing|Composure|Tackling|Marking|Concentration|Anticipation|Decisions",
        [5] = "Passing|First Touch|Decisions|Teamwork|Vision|Technique|Work Rate|Stamina", [57] = "Passing|Vision|Technique|First Touch|Composure|Decisions|Teamwork|Off the Ball", [48] = "Passing|Dribbling|Technique|Crossing|Work Rate|Off the Ball|Stamina|Decisions",
        [6] = "Crossing|Passing|Work Rate|Stamina|Technique|Teamwork|Decisions|First Touch",
        [7] = "Crossing|Dribbling|Pace|Acceleration|Technique|Off the Ball|Agility|Work Rate", [49] = "Dribbling|Passing|Technique|First Touch|Acceleration|Off the Ball|Vision|Agility", [27] = "Dribbling|Finishing|Off the Ball|Acceleration|Technique|First Touch|Pace|Composure",
        [45] = "Off the Ball|Finishing|Pace|Acceleration|Anticipation|First Touch|Composure|Heading", [43] = "Passing|Vision|Technique|Dribbling|First Touch|Crossing|Flair|Composure",
        [9] = "Passing|First Touch|Technique|Off the Ball|Decisions|Vision|Dribbling|Long Shots", [17] = "Passing|Vision|Technique|First Touch|Composure|Decisions|Flair|Off the Ball", [56] = "Off the Ball|Passing|Dribbling|Technique|Acceleration|First Touch|Anticipation|Finishing",
        [32] = "Flair|Vision|Technique|Passing|First Touch|Dribbling|Off the Ball|Composure", [41] = "Off the Ball|Finishing|Anticipation|Composure|Acceleration|First Touch|Stamina|Work Rate",
        [11] = "Finishing|Off the Ball|First Touch|Composure|Anticipation|Heading|Strength|Technique", [31] = "Off the Ball|Acceleration|Pace|Dribbling|Finishing|Work Rate|First Touch|Anticipation", [10] = "First Touch|Passing|Technique|Composure|Strength|Off the Ball|Teamwork|Vision",
        [40] = "Passing|First Touch|Technique|Vision|Dribbling|Off the Ball|Composure|Finishing", [19] = "Finishing|Off the Ball|Anticipation|Composure|Acceleration|First Touch|Concentration|Heading", [18] = "Heading|Strength|Jumping Reach|First Touch|Bravery|Off the Ball|Balance|Finishing",
    };
    // What counts most in it, the most important first; nothing where the number is none we know
    internal static string[] Keys(double role) => role >= 1 && role < 9e18 && Math.Log2(role) is var b && b == Math.Floor(b) && Of.TryGetValue((int)b, out var s) ? s.Split('|') : Array.Empty<string>();

    // The roles that can be played at every place, the tactic's own first, each with what it needs: with the ball where the place is then, and without it where it goes to (an attacking midfielder who
    // defends in midfield has a midfielder's roles there). own: FM's numbers of the tactic's, nought where not known; marked: FM's own marks for one, nothing where there are none
    internal static void Put(Recruiting f, Func<Need, (long In, long Out)> own, Func<bool, long, string[]> marked = null)
    {
        static int Out(Need n) => RecruitRule.Base(n.Without_) is var m && m != 0 ? m : n.At.Mask;
        foreach (var n in f.Needs)
        {
            var (a, b) = own(n); n.With.Clear(); n.Without.Clear();
            void All(bool with, long no, int mask, int places) { Add(with, no, no); foreach (long r in RoleNames.Here(with, mask, places)) Add(with, r, no); }
            void Add(bool with, long no, long mine)
            {
                var to = with ? n.With : n.Without; if (no == 0 || to.Exists(r => r.Mask == no) || RoleNames.Said(with, no) is not { Length: > 0 } name) return;
                to.Add(new TacticRole { Mask = no, With = with, Name = name, Own = no == mine, Keys = marked?.Invoke(with, no) ?? (with ? Keys(no) : OopRule.Marks(name).Where(x => x.Value == 2).Select(x => x.Key).ToArray()) });
            }
            All(true, a, n.At.Mask, n.Places); int mask = Out(n); All(false, b, mask, f.Needs.Count(o => Out(o) == mask));
        }
    }
}
