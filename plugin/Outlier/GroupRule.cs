namespace Outlier;

// Who a player is compared with in the Data Hub: the players of their part of the team, defenders with defenders (the owner, 1 Jan 2027, on 0.55: "Can this
// change so that players are compared with their general position? Defenders with defenders, midfielders with midfielders?"; 0.55 had every player of the
// league, before it those of the exact position). The parts are FM's own, as its graphs are titled ("TACKLING - MIDFIELDERS"): beside the numbers of dots in
// two leagues' logs, wing-backs are defenders, holding and attacking midfielders are midfielders, wingers are attackers. No Unity or FM types: it is tested.
internal static class GroupRule
{
    internal static readonly string[] Keys = { "GK", "DEF", "MID", "ATT" };

    // The part a position belongs to, by League.Template's short name. Null: no position
    internal static string Of(string pos) => pos switch
    {
        "GK" => "GK", "CB" or "FB" => "DEF", "DM" or "CM" or "AM" => "MID", "W" or "ST" => "ATT", _ => null,
    };
}
