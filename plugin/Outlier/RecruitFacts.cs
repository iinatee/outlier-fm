using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The recruitment pages (Find Players, Transfers; the owner 22 Dec 2026 22:28 "a complete recruitment overhaul",
// 22:44 "Build it as drawn"): what is known, free of Unity and FM types. RecruitRead.cs fills it from FM, RecruitRule.cs says
// what follows from it, and the three plan files draw it. docs/superpowers/specs/2026-12-22-recruitment-overhaul-design.md
//
// Known* and *In: FM has answered. Until then a page says nothing about that part, never "none".

[Flags] internal enum By { None = 0, Scouts = 1, Focus = 2, Shortlist = 4, Data = 8 }

// A player, ours or one found
internal sealed class Prospect
{
    public readonly Named P = new(), Club = new();
    public string Id = "", Words = "", Group = "", League = "";    // Words: FM's words for the positions; Group: the data's (CB, W...)
    public int Mask;                                               // the best position, as FM's bit for it
    public By By;
    public double Age = double.NaN, Mins = double.NaN, Wage = double.NaN, Lo = double.NaN, Hi = double.NaN;   // Lo, Hi: the transfer value
    public string WageText = "", ValueText = "", Grade = "", Report = "";
    public (int Year, int Month, int Day) End;
    public DealRule.Stars Now, Could;                              // FM's stars: ability now and what it may become
    public int Score = -1, Peers, Days = -1, Suitors = -1;         // Days: since the last report; Suitors: clubs watching
    public int[] Pct = Array.Empty<int>(), W = Array.Empty<int>(); // percentile a measure (-1 none), and the position's weights
    public float[] Vals;                                           // the measures themselves, as far as they are known (ScoreRule.Raws)
    public bool Ours, Injured, LoanIn, LoanOut, Listed, Scouted, Renewed, Leaving;   // Scouted: a scout is on it now
    public readonly List<Named> Clubs = new();                     // the clubs after the player, as far as FM names them
    public object Tag;                                             // FM's player, for RecruitRead
    public Depth More = new();                                      // Find Players: what is asked only of those near the top (FindRead)
    public readonly List<Hunt> Hunts = new();                      // the focuses that found the player
    public bool Free;                                              // no club
    public string NoData = "";                                     // why there is no score: RecruitRule.Reading, NoLeague, or nothing (the minutes say it)

    public bool Known => P.Is;
    public string Last => RecruitRule.Last(P.Name);
    public double Value => double.IsNaN(Lo) ? Hi : double.IsNaN(Hi) ? Lo : (Lo + Hi) / 2;
    public bool HasData => Score >= 0;
}

// Who stands where in the tactic: FM's number of the place (TeamSelectionIndex), the position with the ball and without it (FM's bits, with its own for left and right of the middle), and the player picked
internal sealed class TeamPlace { public int Slot = -1, With, Without; public string Id = "", Name = ""; public bool Open; }      // Open: FM says that nobody is picked there

// A place in our team, or a position where the tactic isn't known. Every one of the eleven is a place of its own, with its own roles and its own player (owner 1 Jan 2027, on 0.57.0: "you need to show
// each position in the tactic rather than trying to clump positions together"). Those in one position have the same lists of players
internal sealed class Need
{
    public int Mask, Places = 1;                                   // Places: how many play in this position
    public Posn.Spot At;
    public int Slot = -1, Stands, Without_;                        // FM's number of the place; its bits with the ball (Spots.LeftOf, RightOf among them), and without it
    public sbyte Side;                                             // of those in this position: -1 the left one, 1 the right one, 0 the middle one or alone
    private string _key;
    public string Key { get => _key ?? At?.Key ?? ""; set => _key = value; }      // no other place has it
    public string Name => At == null ? "" : RecruitRule.Upper(Places < 2 || At.X != 0 || _key == null ? At.One : $"{(Side < 0 ? "left" : Side > 0 ? "right" : "middle")} {At.One}");
    public string ManId = "", ManName = ""; public Prospect Man;   // who is picked there, in the tactic's words, and among our own
    public bool Open;                                              // nobody is picked there, FM says so: Man is the best we have for it
    public DealRule.Stars Level;                                   // FM's, for the position
    public string Title = "", Body = "";                           // FM's own analysis of it, in the hint
    public List<Prospect> Own = new(), Targets = new();            // best first; places in one position share them
    public readonly List<Prospect> Also = new();                   // those of ours who stand in another place's list and can play here too
    public double Stars = double.NaN;                              // the level in stars
    public double Urgency;
    public readonly List<TacticRole> With = new(), Without = new();       // the roles to be had here in and out of possession, the tactic's first
    public bool Read;                                              // everyone at the top of its list has been asked about
    public int State;                                              // 3 needed most, 2 needed, 1 could be stronger, 0 well covered
    public string Why = "";
}

internal sealed class Hunt { public int Mask = -1;             // the positions it looks for, 0: any, -1: not known
    public string Name = "", Where = "", Who = "", State = ""; public int Found = -1, Near = -1; public bool Struggling, Done;
}
internal sealed class Spotter { public readonly Named P = new(); public readonly List<string> On = new(); public double Ability = double.NaN, Potential = double.NaN; public int Tasks = -1; }   // On: the focuses FM names; Tasks: how many, -1 not known

// A transfer offer, in or out (owner 23 Dec 2026 04:51 "one place where I can easily access, manage and negotiate all incoming and
// outgoing transfer offers")
internal sealed class Dealing
{
    public Prospect P = new();                                     // one for all the offers for the same player
    public Named Club = new();                                     // the other club
    public string Id = "";                                         // FM's number of the offer: the same one in two of FM's lists is one offer
    public bool In, Answer;                                        // Answer: it waits for ours
    public int Code;                                               // FM's number for how far it is (RecruitRule.Where), 0: not said
    public string Fee = "", FeeMore = "", Kind = "", Status = "", Length = "";
    public bool Loan;
    public double Sum = double.NaN, Wage = double.NaN;             // Wage: what the player is to cost us, a week
    public readonly List<(string What, string Much)> Terms = new();   // every fee, clause and option of it, in FM's words
    public bool? CanAccept, CanStall, CanEnd, CanTalk;             // what FM allows with it now, as far as it said
    public object Tag;                                             // FM's offer, for its buttons
    public string Ref = "";                                        // which of FM's own it is just now: a button for another is made again
    public Reply Reply;
    public bool Left;                                              // rejected, and FM's lists are without it: shown in its place until the page is left
    public bool Kept;                                              // answered while the page is open: it stays under "Needs You" until that is left
    public int Place;                                              // where it stands while the page is open, 0: by the rule (RecruitRule.Ordered)
}

// What was answered to an offer, until FM shows what came of it (Replies). Rejected: one that waited for an answer; Ended: one of
// ours withdrawn, or a deal called off
internal enum Reply : byte { None, Accepted, Stalled, Rejected, Ended }

// A club that looks for a player like ours (TransferRoom)
internal sealed class Wanted { public readonly Named Club = new(); public string Words = "", As = "", Fits = ""; public int Mask, Count = -1; public bool Loan; }

internal sealed class Purse
{
    public string Sign = "", Per = "";
    public double Transfer = double.NaN, Wages = double.NaN, Scouting = double.NaN, ScoutedThisMonth = double.NaN, ScoutedThisSeason = double.NaN;
    public string Window = ""; public double WindowDays = double.NaN;
    public double KeepsPercent = double.NaN;                       // of a sale
    public double WagesAfter = double.NaN;                         // with every deal under way done, as FM works it out (OfferRule.Wages)
    public string Range = "";                                      // the scouting range's name
}

internal sealed class Recruiting
{
    public string Club = "", Formation = "", Season = "";
    public string[] Measures = Array.Empty<string>();              // what each percentile of a player is of
    public readonly Named Us = new() { Kind = 1 };                 // our club, with its badge
    public object ClubRef, TeamRef;                                // FM's own, for FM's buttons
    public (int Year, int Month, int Day) Today;
    public readonly Purse Purse = new();
    public readonly List<Prospect> Own = new(), Found = new();     // Found: one entry a player, whoever found him or her
    public readonly List<Need> Needs = new(); public string Team = "";      // Team: the tactic's places they were made of (RecruitRule.Signed), "" where they come from elsewhere
    public readonly List<Hunt> Hunts = new();
    public readonly List<Spotter> Scouts = new();
    public readonly List<Dealing> Deals = new();
    public readonly List<Wanted> Wanted = new();
    public int WantedAll = -1, LeagueDeals = -1; public double LeagueSpent = double.NaN;
    public readonly Dictionary<string, Crowd> Crowds = new();      // Find Players: the picked leagues' players, by position
    public Told Told;                                              // what FM was found to answer of a player
    public bool OwnIn, FoundIn, HuntsIn, ScoutsIn, DealsIn, WantedIn, ListIn;
    public bool Done;                                              // read to the end: what isn't in by now FM didn't answer

    public Need Of(string key) => Needs.FirstOrDefault(n => n.Key == key);
    public Need NeedOf(Prospect p, string first = "") => Of(first) is { } at && (at.Targets.Contains(p) || at.Own.Contains(p)) ? at : Needs.FirstOrDefault(n => n.Targets.Contains(p) || n.Own.Contains(p));
    // One of each position: for what is said of all who are found, each of them once
    public IEnumerable<Need> Kinds => Needs.GroupBy(n => n.At.Mask).Select(g => g.First());
}

// What is chosen on the pages
internal sealed class RecruitView
{
    public string Pos = "", Sel = "";                              // the position, the player (Id)
    public ColumnBook Cols = new(); public ColPick Pick = new();   // the columns of the list on Find Players, and the menu of them
    public Func<string, string, ColVal> Of; public Func<string, string, bool> Known;           // what stands under a column of any player (ColumnRead)
    public Func<List<Prospect>, object> Many;                       // several of them as the one thing a button of FM's is for
    public readonly FindView Find = new();
    public string Offer = "", Show = "";                           // Deals: the offer (Id), and which are listed: all, "need", "in", "out"
}

// The positions of a pitch, by FM's bits for them
internal static class Posn
{
    internal sealed class Spot { public int Mask; public string Key = "", Pill = "", Title = "", Group = "", Many = "", One = ""; public float X, Y; public uint Ink; }

    private const uint Gk = Olr.Keeper, Back = Olr.Defence, Wide = Olr.Midfield, Mid = Olr.Midfield, Att = Olr.Attacking, Str = Olr.Forward;
    private static Spot S(int mask, string key, string pill, string title, string one, string many, string group, float x, float y, uint ink) =>
        new() { Mask = mask, Key = key, Pill = pill, Title = title, One = one, Many = many, Group = group, X = x, Y = y, Ink = ink };

    internal static readonly Spot[] All =
    {
        S(1, "GK", "GK", "Goalkeeper", "goalkeeper", "goalkeepers", "GK", 0, 0, Gk),
        S(4, "DR", "D (R)", "Right-back", "right-back", "right-backs", "FB", 1, 1, Back), S(16, "DC", "D (C)", "Centre-back", "centre-back", "centre-backs", "CB", 0, 1, Back),
        S(8, "DL", "D (L)", "Left-back", "left-back", "left-backs", "FB", -1, 1, Back),
        S(32, "WBR", "WB (R)", "Right wing-back", "right wing-back", "right wing-backs", "FB", 1, 1.6f, Wide), S(64, "WBL", "WB (L)", "Left wing-back", "left wing-back", "left wing-backs", "FB", -1, 1.6f, Wide),
        S(128, "DM", "DM", "Defensive midfield", "defensive midfielder", "defensive midfielders", "DM", 0, 2, Wide),
        S(256, "MR", "M (R)", "Right midfield", "right midfielder", "right midfielders", "W", 1, 3, Mid), S(1024, "MC", "M (C)", "Central midfield", "central midfielder", "central midfielders", "CM", 0, 3, Mid),
        S(512, "ML", "M (L)", "Left midfield", "left midfielder", "left midfielders", "W", -1, 3, Mid),
        S(2048, "AMR", "AM (R)", "Right wing", "right winger", "right wingers", "W", 1, 4, Att), S(8192, "AMC", "AM (C)", "Attacking midfield", "attacking midfielder", "attacking midfielders", "AM", 0, 4, Att),
        S(4096, "AML", "AM (L)", "Left wing", "left winger", "left wingers", "W", -1, 4, Att), S(16384, "ST", "ST (C)", "Striker", "striker", "strikers", "ST", 0, 5, Str),
    };

    internal static Spot Of(int mask) { foreach (var s in All) if ((s.Mask & mask) != 0) return s; return null; }
    internal static Spot Named(string key) { foreach (var s in All) if (s.Key == key) return s; return null; }

    // FM's words ("D/WB (L)", "DM, M (RL)", "AM (C), ST (C)", "GK") and Outlier's own short ones ("DC", "WBL"): the bits of
    // all of them. 0: not read (another language)
    internal static int Parse(string words)
    {
        int m = 0;
        foreach (string part in (words ?? "").ToUpperInvariant().Split(','))
        {
            string p = part.Trim(), sides = "";
            int a = p.IndexOf('('), b = p.IndexOf(')');
            if (a >= 0) { sides = p.Substring(a + 1, Math.Max(0, (b < 0 ? p.Length : b) - a - 1)); p = p.Substring(0, a); }
            foreach (string l0 in p.Split('/'))
            {
                string l = l0.Trim(), s = sides;
                if (Named(l) is { } own) { m |= own.Mask; continue; }
                if (l == "") continue;
                if (l is "S" or "F" or "CF" or "STC") { m |= 16384; continue; }
                if (l is "AM" or "M" or "D" && s == "") s = "C";
                if (l == "ST") { m |= 16384; continue; }
                foreach (char c in s) if (Named(l + c) is { } x) m |= x.Mask;
            }
        }
        return m;
    }

    // The first position named: FM puts the best one first
    internal static int First(string words)
    {
        foreach (string part in (words ?? "").Split(',')) { int m = Parse(part); if (m != 0) return Lowest(m); }
        return 0;
    }
    private static int Lowest(int m) => m & -m;

    // Which of the tactic's positions someone belongs to: the one nearest on the pitch to the best position. A goalkeeper is
    // only ever one. all: every position the player can play, for a tie between two near ones.
    internal static Need Nearest(IEnumerable<Need> needs, int mask, int all = 0)
    {
        var me = Of(mask);
        if (me == null) return null;
        Need best = null; float least = float.MaxValue;
        foreach (var n in needs)
        {
            if ((n.At.Mask == 1) != (me.Mask == 1)) continue;
            float d = Math.Abs(n.At.Y - me.Y) + 2 * Math.Abs(n.At.X - me.X);
            if (d > 0 && (n.At.Mask & all) != 0) d *= 0.5f;
            if (d < least - 0.001f) { least = d; best = n; }
        }
        return best;
    }
}
