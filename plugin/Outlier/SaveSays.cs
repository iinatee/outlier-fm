using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.10.23: what the game holds for a manager or a club, in one log line, and what about it can't be right (SaveCheck). Free of
// Unity and FM types, so Outlier.Tests checks it without the game.
internal static class SaveSays
{
    // One of FM's records: FM.UI.DatabaseTableType and its number. Kind -1: no record, or no answer.
    internal readonly record struct Rec(int Kind, int Index)
    {
        internal static readonly Rec None = new(-1, 0);
        public bool Is => Kind >= 0;
        public override string ToString() => !Is ? "none" : (Kind switch { 1 => "person", 3 => "club", 9 => "nation", 24 => "team", _ => "record " + Kind }) + " " + Index;
    }

    // contractClub, contractTeam: from the job the manager holds, which no build ever wrote to. ourTeam: the one you manage.
    internal static string Manager(bool you, Rec club, Rec contractClub, Rec team, Rec contractTeam, Rec ourTeam, string gender, string job, IReadOnlyList<string> silent) =>
        End(Holds(you ? "you" : "a manager", club, contractClub, team, contractTeam, gender, job), Wrong(you, club, contractClub, team, contractTeam, ourTeam, gender), silent);

    // The one verdict on you right after a save loads. views: whether you may see the playing time of some of your own players (null:
    // not answered). What wasn't answered is not known, never fine.
    internal static string Load(Rec club, Rec contractClub, Rec team, Rec contractTeam, Rec ourTeam, string gender, string job, IReadOnlyList<string> silent, IReadOnlyList<bool?> views)
    {
        var wrong = Wrong(true, club, contractClub, team, contractTeam, ourTeam, gender);
        if (!club.Is && contractClub.Is) wrong.Add("no club, though the contract is with one");
        if (team.Is && team.Kind == 24 && ourTeam.Is && team != ourTeam) wrong.Add("the team is not the one you manage");
        if (views.Any(v => v == false)) wrong.Add("the playing time of a player of your own is closed to you");
        var open = silent.ToList();
        if (!club.Is && !contractClub.Is && !open.Contains("Club")) open.Add("Club");
        if (views.Count == 0) open.Add("your players");
        return Holds("you", club, contractClub, team, contractTeam, gender, job) + $", playing time open for {views.Count(v => v == true)} of {views.Count} of your players"
            + (wrong.Count > 0 ? "; NOT AS EXPECTED: " + string.Join(", ", wrong) : "") + (open.Count > 0 ? "; NOT KNOWN: no answer to " + string.Join(", ", open) : "")
            + (wrong.Count + open.Count == 0 ? "; all as expected" : "");
    }

    private static string Holds(string who, Rec club, Rec contractClub, Rec team, Rec contractTeam, string gender, string job) =>
        $"{who}: club {club} (contract {contractClub}), team {team} (contract {contractTeam}), gender '{gender}', job '{job}'";

    private static List<string> Wrong(bool you, Rec club, Rec contractClub, Rec team, Rec contractTeam, Rec ourTeam, string gender)
    {
        var wrong = new List<string>();
        if (club.Is && club.Kind is not (3 or 9)) wrong.Add("the club is no club");
        else if (club.Is && contractClub.Is && club != contractClub) wrong.Add("the club is not the contract's");
        if (team.Is && team.Kind != 24) wrong.Add("the team is no team");
        else if (!you && team.Is && team == ourTeam && contractTeam.Is && contractTeam != ourTeam) wrong.Add("the team is yours, not theirs");
        if (gender == "2" || gender.StartsWith("2 ")) wrong.Add("gender 2 is no one's");
        return wrong;
    }

    // A club's own gender may be 2, both, in the game itself: compare a club never opened before with one that was
    internal static string Club(Rec club, string gender, string teamGender, IReadOnlyList<string> silent) =>
        End($"{club}: gender '{gender}', its first team's '{teamGender}'", new List<string>(), silent);

    private static string End(string s, List<string> wrong, IReadOnlyList<string> silent) =>
        s + (silent.Count > 0 ? "; not answered: " + string.Join(", ", silent) : "") + (wrong.Count > 0 ? "; LOOKS WRONG: " + string.Join(", ", wrong) : silent.Count == 0 ? "; fine" : "");
}
