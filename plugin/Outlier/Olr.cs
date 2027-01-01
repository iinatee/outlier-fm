namespace Outlier;

// 25 Dec 2026 (owner, 13:38, on 0.30: "I just need EVERYTHING we've worked on to look more intentional. It comes off as slightly cobbled
// together"). Every colour a screen of ours is made of, once. The screens were made one at a time and had come to some 230 greys and blues that
// were nearly but not quite each other's. A new screen takes its colours from here; LookTests.cs fails on one of its own.
// The same values stand in the skin's theme.uss. Colours that judge a figure: Scale.cs. A club's: ClubInk.cs, HomePlan.Fields.
internal static class Olr
{
    // grounds, dark to light: the page, a header or a well, a panel, its heading bar, what is raised on it
    internal const uint Deep = 0x0B1016, Well = 0x111922, Tile = 0x161E28, Bar = 0x1D2632, Lifted = 0x25303E;
    // lines: between rows, round a panel, round a field or a button
    internal const uint Rule = 0x2F3B4A, Edge = 0x3A4757, EdgeStrong = 0x4A5A6E;
    // words: the main ones, a second colour for figures, what is said beside them, labels, what is switched off
    internal const uint White = 0xFFFFFF, Text = 0xE3E8EE, Second = 0xC9D2DC, Soft = 0xA9B3C0, Mute = 0x8A95A5, Dim = 0x5E6B7B;
    // what is ours to press, is chosen, or heads a panel
    internal const uint Accent = 0x9DB9DA, Picked = 0x2B3D52, Action = 0x33475E, ActionEdge = 0x56697F, Main = 0x3F6690, MainEdge = 0x6F93BD;
    // good and bad: on a ground of their own, and as words
    internal const uint Good = 0x3DBE5A, GoodText = 0x6FE0A2, Bad = 0xEC5A60, BadText = 0xF08A8D, Amber = 0xF2A53A, Gold = 0xF2C230;
    // a red card, an injury and the supporters' part of a page: what they are, not how good, so no colour set changes them
    internal const uint Card = 0xE5484D, Still = 0xF0A63E;
    // an injury he has to come off with: a red of its own, filled; a knock he can play on with is Still, as a line round a dark ground
    internal const uint Harm = 0xD92D2D, Knock = 0x2A1E10;
    // letters on a fill of its own (a result, a grade): not the page's colour, though it is as dark
    internal const uint OnFill = 0x0B1016;
    // a player's line: goalkeeper, defence, midfield, attacking midfield, attack
    internal const uint Keeper = 0x7B5488, Defence = 0x3A6FA8, Midfield = 0x4B7F47, Attacking = 0x8A6A24, Forward = 0xA5563A;

    // the pitch, and its darker stripe: of the player's own choosing (Theme.Pitch)
    internal const uint Pitch = 0x1D4A3E, PitchMown = 0x1B4438;
    // behind a player's picture on the pitch and round it, as the templates have them (pitch.py GROUND and RING)
    internal const uint FaceGround = 0x232E3C, FaceRing = 0xC9D6E4;

    // corners: a bar or a mark, a chip, a button or a box in a panel, a panel (its heading bar one less, inside the line)
    internal const float Mark = 2, Chip = 4, Box = 6, Panel = 8, InPanel = 7;
    // the letters of a panel's heading, and of a heading within one
    internal const float HeadSize = 16, SubSize = 14;
    // the letters of a column's name over its figures
    internal const float ColSize = 11;

    // A caption written in capitals, as a sentence: "WAGE LEFT" is "Wage left". Positions and measures known by their letters stay (GK, xG)
    internal static string Words(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        foreach (char c in s) if (char.IsLower(c)) return s;
        var w = s.Split(' ');
        bool first = true;
        for (int i = 0; i < w.Length; i++)
        {
            if (w[i] == "" || System.Array.IndexOf(Letters, w[i]) >= 0) { if (w[i] != "") first = false; continue; }
            string low = w[i].ToLowerInvariant();
            w[i] = first ? char.ToUpperInvariant(low[0]) + low.Substring(1) : low;
            if (char.IsLetter(low[low.Length - 1]) || char.IsLetter(low[0])) first = false;
        }
        return string.Join(" ", w);
    }

    private static readonly string[] Letters = { "GK", "CB", "FB", "WB", "DM", "CM", "W", "AM", "ST", "XG", "XA", "NPXG", "PPDA", "FM" };
}
