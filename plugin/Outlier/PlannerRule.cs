using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Recruitment > Squad Planner (owner 1 Jan 2027: "Can the squad planner UI be overhauled to be more fluid and intuitive also? It could be more fun and beneficial to use I feel."): what the
// page knows, and what a press or a drop makes of it. No Unity or FM types (PlannerTests). FM keeps one list of players for each position and role of the tactic, in each of three seasons. Two
// places that are alike (two centre-backs with one role) may share a list: it is dealt out to them in turn, the first and third to one, the second and fourth to the other.
internal sealed class PlanList { public int Mask; public double Role = double.NaN; public object MaskOf, RoleOf; }      // one of FM's lists; MaskOf, RoleOf: FM's own values of its position and role
internal sealed class PlanSeat { public int List, Nth, Of = 1, In = -1; public Posn.Spot At; public float X, Y; public double Role; }      // a place of the tactic: the Nth of the Of that share the list; X, Y: where it stands (PlannerRule.Stand); In: which of Eleven it is, where that is known
internal sealed class PlanMan
{
    public readonly Named P = new(); public string Id = "", Words = "", WageText = "", Value = "", Playing = ""; public object Src;
    public int Masks, Best; public double Age = double.NaN; public DealRule.Stars Now, Could, Oop; public string Pkd = "", OopRole = ""; public (int Year, int Month, int Day) End;
    public bool Own, Out, In, Listed, Injured, Leaving, Renewed;       // Out: lent to another club, In: lent to us
}
internal sealed class PlanFacts
{
    public readonly List<PlanList> Lists = new(); public readonly List<PlanSeat> Seats = new();
    public List<string>[][] Plans = PlannerRule.None(0);              // by season, then list: the players in order
    public readonly Dictionary<string, PlanMan> Men = new();
    public readonly Dictionary<(string Man, int Season, int List), DealRule.Stars> Stars = new();
    public readonly List<(string Name, int No, object Row)> Tactics = new(); public int Tactic = -1;
    public readonly List<(int Mask, double Role, string Man)> Eleven = new();       // the tactic in use and who is picked in it
    public readonly List<int> Slots = new();                                        // and FM's number of each of those places (TeamSelectionIndex)
    public readonly Dictionary<string, double[]> Last = new(); public readonly Dictionary<string, double> Effect = new();
    public List<(string Name, object Row)> Asks = new();              // what the assistant can be asked to do here, in FM's words
    public bool PlansIn, MenIn, ShortIn, AsksIn; public (int Year, int Month, int Day) Today; public object Team;
    public PlanMan Man(string id) => id != null && Men.TryGetValue(id, out var m) ? m : null;
    public DealRule.Stars At(string id, int season, int list) => Stars.TryGetValue((id, season, list), out var s) ? s : default;
}

internal static class PlannerRule
{
    internal const int Seasons = 3, Most = 50;      // Most: FM puts no more into one list
    internal static readonly string[] Names = { "Current Season", "Next Season", "Season After" };
    internal static List<string>[][] None(int lists) => Enumerable.Range(0, Seasons).Select(_ => Enumerable.Range(0, lists).Select(_ => new List<string>()).ToArray()).ToArray();
    internal static List<string>[][] Copy(List<string>[][] p) => p.Select(s => s.Select(l => l.ToList()).ToArray()).ToArray();
    internal static bool Same(List<string>[][] a, List<string>[][] b) => a.Length == b.Length && a.Zip(b).All(q => q.First.Length == q.Second.Length && q.First.Zip(q.Second).All(l => l.First.SequenceEqual(l.Second)));

    // ---- which tactic's plan --------------------------------------------------------------------------------------------------------------------------------------------------------

    // FM's page comes back with the tactic in use each time. The one whose plan was looked at stays on ours, by its name: a number is only its place among the tactics. -1: it is gone
    internal static int Still(string name, int no, IReadOnlyList<(string Name, int No, object Row)> now) { foreach (var t in now) if (t.No == no && (name == "" || t.Name == name)) return no; foreach (var t in now) if (name != "" && t.Name == name) return t.No; return -1; }
    // The first look in a career: where nobody is down for anything in this tactic, the next one that hasn't been looked at. -1: all were
    internal static int Next(IEnumerable<int> tactics, ICollection<int> bare) { foreach (int t in tactics) if (!bare.Contains(t)) return t; return -1; }

    // ---- the places -------------------------------------------------------------------------------------------------------------------------------------------------------------

    // Which place of the tactic in use this is, for Find Players: FM's number of it (-1: not known) and its position with FM's finer marks
    internal static (int Place, int Mask) Stands(PlanFacts f, PlanSeat s)
    {
        int mask = s.List < f.Lists.Count ? f.Lists[s.List].Mask : s.At.Mask, i = s.In; var l = f.Eleven;
        if (i < 0 || i >= l.Count) i = l.FindIndex(e => e.Mask == mask && e.Role.Equals(s.Role)); if (i < 0) i = l.FindIndex(e => e.Mask == mask);
        return i < 0 ? (-1, mask) : (i < f.Slots.Count ? f.Slots[i] : -1, l[i].Mask);
    }

    // tactic: the eleven of the tactic in use. It says how many places share a list, where it is the tactic the plan is for; else every list is one place
    internal static void Seat(PlanFacts f)
    {
        f.Seats.Clear(); var at = new List<int>(); var roles = new List<double>();
        if (f.Lists.Count < 11 && f.Eleven.Count == 11)
        {
            foreach (var (mask, role, _) in f.Eleven)
            {
                // the very same position and role, then the position, and both again without FM's finer marks of a position (which centre-back)
                int b = RecruitRule.Base(mask), hit = f.Lists.FindIndex(l => l.Mask == mask && l.Role.Equals(role)); if (hit < 0) hit = f.Lists.FindIndex(l => l.Mask == mask); if (hit < 0) hit = f.Lists.FindIndex(l => RecruitRule.Base(l.Mask) == b && l.Role.Equals(role)); if (hit < 0) hit = f.Lists.FindIndex(l => RecruitRule.Base(l.Mask) == b); at.Add(hit); roles.Add(role);
            }
            if (at.Contains(-1) || at.Distinct().Count() != f.Lists.Count) at.Clear();
        }
        if (at.Count == 0) at.AddRange(Enumerable.Range(0, f.Lists.Count));
        var nth = new Dictionary<int, int>(); for (int q = 0; q < at.Count; q++) { int l = at[q]; nth.TryGetValue(l, out int n); nth[l] = n + 1; f.Seats.Add(new PlanSeat { List = l, Nth = n, In = roles.Count == at.Count ? q : -1, Of = at.Count(o => o == l), At = Posn.Of(RecruitRule.Base(f.Lists[l].Mask)), Role = roles.Count == at.Count ? roles[q] : f.Lists[l].Role }); }
        f.Seats.RemoveAll(s => s.At == null);
        // from our goal to theirs, and in each line from left to right
        var lines = f.Seats.GroupBy(s => Line(s.At.Mask)).OrderBy(g => g.Key).Select(g => g.OrderBy(s => s.At.X).ThenBy(s => RecruitRule.SideOf(Stands(f, s).Mask)).ToList()).ToList(); Stand(lines, s => RecruitRule.SideOf(Stands(f, s).Mask)); f.Seats.Clear(); f.Seats.AddRange(lines.SelectMany(l => l));
    }
    private static int Line(int mask) => mask switch { 1 => 0, 4 or 8 or 16 => 1, 32 or 64 or 128 => 2, 256 or 512 or 1024 => 3, 2048 or 4096 or 8192 => 4, _ => 5 };

    // Where each place stands, as in the formation on Tactics: our goal at the bottom, left and right at their sides. X: hundredths of the pitch. Y: the row, from 0 at our goal. Those at the sides
    // whose line has nobody in the middle stand between two rows, where there is room beside the players in them
    internal const float Side = 10, Room = 19.5f;
    private static void Stand(List<List<PlanSeat>> lines, Func<PlanSeat, int> leans)
    {
        bool Alone(int i) => i > 0 && i < lines.Count - 1 && lines[i].All(s => s.At.X != 0);
        for (int i = 0; i < lines.Count; i++)
        {
            var mid = lines[i].Where(s => s.At.X == 0).ToList(); bool sides = lines[i].Count > mid.Count, tight = sides || i > 0 && Alone(i - 1) || i + 1 < lines.Count && Alone(i + 1);
            foreach (var s in lines[i].Where(s => s.At.X != 0)) s.X = s.At.X < 0 ? Side : 100 - Side;
            var x = mid.Count switch { 1 => new[] { 50f + 9 * leans(mid[0]) }, 2 => new[] { 37f, 63f }, 3 => tight ? new[] { 30f, 50f, 70f } : new[] { 25f, 50f, 75f }, _ => Enumerable.Range(0, mid.Count).Select(k => Side + 80f * k / Math.Max(1, mid.Count - 1)).ToArray() }; for (int k = 0; k < mid.Count; k++) mid[k].X = x[k];
        }
        float row = -1; for (int i = 0; i < lines.Count; i++)
        {
            bool free = Alone(i) && !lines[i].Any(s => lines[i - 1].Concat(lines[i + 1]).Any(o => Math.Abs(o.X - s.X) < Room)); if (free) foreach (var s in lines[i]) s.Y = row + 0.5f; else { row++; foreach (var s in lines[i]) s.Y = row; }
        }
    }

    // Who is down for a place, in order
    internal static List<string> Of(PlanFacts f, int season, PlanSeat s) => f.Plans[season].Length <= s.List ? new() : f.Plans[season][s.List].Where((_, i) => i % s.Of == s.Nth).ToList();
    // Where the one who is to be k-th at a place stands in FM's list
    internal static int Order(PlanSeat s, int k) => k * s.Of + s.Nth;

    // ---- what a plan says ------------------------------------------------------------------------------------------------------------------------------------------------------

    // The year a season ends in. Seasons go from July to June, as FM's own Contracts page here counts them
    internal static int Ends(PlanFacts f, int season) => ContractPlan.SeasonEnd(f.Today.Year, f.Today.Month) + season;
    internal static string Years(PlanFacts f, int season) => f.Today.Year == 0 ? "" : $"{Ends(f, season) - 1}/{Ends(f, season) % 100:00}";
    private static int Last(PlanMan m) => m.End.Year == 0 || m.In || m.Renewed ? 0 : ContractPlan.SeasonEnd(m.End.Year, m.End.Month);
    // The contract is over before the season begins
    internal static bool Gone(PlanFacts f, PlanMan m, int season) => m is { Own: true } && Last(m) is > 0 and var e && e < Ends(f, season);
    internal static bool Final(PlanFacts f, PlanMan m, int season) => m is { Own: true } && Last(m) is > 0 and var e && e == Ends(f, season);
    internal static List<string> Live(PlanFacts f, int season, PlanSeat s) => Of(f, season, s).Where(id => !Gone(f, f.Man(id), season)).ToList();
    internal const double Low = 2.5;
    // Our own reading, for every place alike
    internal static string Gap(PlanFacts f, int season, PlanSeat s)
    {
        if (!f.PlansIn) return ""; var l = Live(f, season, s); if (l.Count == 0) return "Nobody for this place"; if (l.Count == 1) return "No cover";
        return f.At(l[0], season, s.List) is { Known: true } a && (a.Youth || a.Value <= Low) ? "Low ability" : "";
    }
    internal static int Gaps(PlanFacts f, int season) => f.Seats.Count(s => Gap(f, season, s) != "");
    internal static DealRule.Stars Average(PlanFacts f, int season)
    {
        var v = f.Seats.Select(s => Live(f, season, s).Select(id => f.At(id, season, s.List)).FirstOrDefault()).Where(s => s.Known && !s.Youth).Select(s => s.Value).ToList();
        if (v.Count < 8 || v.Count < f.Seats.Count - 2) return default; double h = Math.Round(v.Average() * 2); return DealRule.Stars.Halves(h, h);
    }

    internal enum Tone { Plain, Warn, Bad }
    internal static (string Words, Tone Tone) Word(PlanFacts f, PlanMan m, int season)
    {
        if (m == null) return ("", Tone.Plain); if (Gone(f, m, season)) return ($"Contract ends {m.End.Year}", Tone.Bad); if (Final(f, m, season)) return (season == 0 ? $"Contract ends {Month(m.End.Month)}" : "Last year of contract", Tone.Warn);
        if (!m.Own) return (m.Value == "" ? m.Listed ? "On your shortlist" : "Not in your squad" : (m.Listed ? "Shortlist, " : "") + m.Value, Tone.Plain); if (m.Out && season == 0) return ("Out on loan", Tone.Plain); if (m.In) return (season == 0 ? "On loan" : "On loan this season", Tone.Plain);
        return (double.IsNaN(m.Age) ? "" : $"Age {m.Age + season:0}", Tone.Plain);
    }
    private static string Month(int m) => m is >= 1 and <= 12 ? "in " + new System.Globalization.CultureInfo("en-GB").DateTimeFormat.GetMonthName(m) : "this season";

    // Ours who are in none of a season's lists, the best first
    internal static List<PlanMan> Out(PlanFacts f, int season) { var on = f.Plans[season].SelectMany(l => l).ToHashSet(); return f.Men.Values.Where(m => m.Own && m.P.Is && !on.Contains(m.Id) && !Gone(f, m, season) && !(m.In && season > 0)).OrderByDescending(m => Worth(m.Now)).ThenBy(m => m.P.Name, StringComparer.Ordinal).ToList(); }
    private static double Worth(DealRule.Stars s) => !s.Known ? -1 : s.Value + (s.Youth ? 0 : 10);

    internal static readonly string[] Filters = { "All players", "Not first choice elsewhere", "Not injured" };
    // Who could be added to a place
    internal static List<PlanMan> Others(PlanFacts f, int season, PlanSeat s, bool ours, int filter)
    {
        var here = f.Plans[season].Length > s.List ? f.Plans[season][s.List] : new(); var first = f.Seats.Select(q => Of(f, season, q).FirstOrDefault()).Where(id => id != null).ToHashSet();
        return f.Men.Values.Where(m => m.P.Is && (ours ? m.Own : !m.Own && m.Listed) && !here.Contains(m.Id) && !Gone(f, m, season) && !(filter == 1 && first.Contains(m.Id)) && !(filter == 2 && m.Injured))
            .Where(m => ours || (m.Masks & s.At.Mask) != 0).OrderByDescending(m => (m.Masks & s.At.Mask) != 0).ThenByDescending(m => Worth(f.At(m.Id, season, s.List))).ThenByDescending(m => Worth(m.Now)).ThenBy(m => m.P.Name, StringComparer.Ordinal).ToList();
    }
    internal static bool Plays(PlanMan m, PlanSeat s) => m != null && (m.Masks & s.At.Mask) != 0;

    // ---- changes ---------------------------------------------------------------------------------------------------------------------------------------------------------------

    // man goes to be k-th at seat to (null: to none), away from seat from (null: he comes from none, or stays there too)
    internal static List<string>[][] Put(List<string>[][] was, string man, int season, PlanSeat from, int into, PlanSeat to, int k)
    {
        var p = Copy(was); if (from != null) p[season][from.List].Remove(man); if (to == null) return p;
        var l = p[into][to.List]; l.Remove(man); if (l.Count >= Most) return Copy(was); l.Insert(Math.Clamp(Order(to, k), 0, l.Count), man); return p;
    }

    // Is an ask that is open for the plan of a season, a tactic and a position for this list? The position can come without FM's finer marks (which centre-back), where no other list could be meant
    internal static bool Meant(PlanFacts f, int season, int tactic, int list, double s, double t, double mask)
    {
        if (s != season || !double.IsNaN(t) && t != tactic || list < 0 || list >= f.Lists.Count) return false; int mine = f.Lists[list].Mask; if (mask == mine) return true;
        return !f.Lists.Exists(l => l.Mask == mask) && RecruitRule.Base((int)mask) == RecruitRule.Base(mine) && f.Lists.Count(l => RecruitRule.Base(l.Mask) == RecruitRule.Base(mine)) == 1;
    }
    // FM names the first three of each place in a season's plan, and all of them only where it is asked for that place alone. cut: the lists it has named no more than the first of
    internal const int First = 3;
    // What was read, with the rest of a list FM cut short as it was last known or wished for: a list isn't another because its end wasn't named
    internal static List<string>[][] Beyond(List<string>[][] said, List<string>[][] known, ICollection<(int Season, int List)> cut)
    {
        var p = Copy(said); if (known == null) return p;
        foreach (var (s, l) in cut) if (s < p.Length && l < p[s].Length && l < known[s].Length && known[s][l].Count > p[s][l].Count && known[s][l].Take(p[s][l].Count).SequenceEqual(p[s][l])) p[s][l] = known[s][l].ToList();
        return p;
    }

    internal enum Do { Remove, Add, Move }
    internal readonly record struct Step(Do What, int Season, int List, string Man, int To);
    // What FM has to be told, a list at a time: who goes, who comes (always last), then who stands where. Lists that somebody comes to are first: one who goes from a place to another
    // is for a moment at both, never at none, so a page left in the middle of it loses nobody
    internal static List<Step> Steps(List<string>[][] has, List<string>[][] wants)
    {
        var o = new List<Step>();
        foreach (bool comes in new[] { true, false }) for (int s = 0; s < has.Length; s++) for (int l = 0; l < has[s].Length && l < wants[s].Length; l++)
        {
            var at = has[s][l].ToList(); var to = wants[s][l]; if (at.SequenceEqual(to) || to.Except(at).Any() != comes) continue;
            foreach (string m in at.Except(to).ToList()) { o.Add(new(Do.Remove, s, l, m, -1)); at.Remove(m); }
            foreach (string m in to.Except(at).ToList()) { o.Add(new(Do.Add, s, l, m, -1)); at.Add(m); }
            // the one who has furthest to go first: one who was carried is told in one step, not all those he passed
            while (!at.SequenceEqual(to)) { string m = at.OrderByDescending(x => Math.Abs(at.IndexOf(x) - to.IndexOf(x))).First(); int i = to.IndexOf(m); at.Remove(m); at.Insert(i, m); o.Add(new(Do.Move, s, l, m, i)); }
        }
        return o;
    }
    internal static void Done(List<string>[][] p, Step s) { var l = p[s.Season][s.List]; l.Remove(s.Man); if (s.What == Do.Add) l.Add(s.Man); else if (s.What == Do.Move) l.Insert(Math.Clamp(s.To, 0, l.Count), s.Man); }

    // ---- roles -----------------------------------------------------------------------------------------------------------------------------------------------------------------

    // FM's in possession roles by their number (FM.UI.InPossessionRole, one bit each), as FM's game in English has them
    private static readonly Dictionary<int, string> Roles = new()
    {
        [0] = "Goalkeeper", [12] = "Ball-Playing Goalkeeper", [53] = "No-Nonsense Goalkeeper", [1] = "Centre-Back", [14] = "Advanced Centre-Back", [24] = "Ball-Playing Centre-Back", [29] = "No-Nonsense Centre-Back", [51] = "Wide Centre-Back", [54] = "Overlapping Centre-Back",
        [2] = "Full-Back", [36] = "No-Nonsense Full-Back", [52] = "Inverted Full-Back", [3] = "Wing-Back", [38] = "Advanced Wing-Back", [44] = "Inverted Wing-Back", [55] = "Playmaking Wing-Back", [4] = "Defensive Midfielder", [15] = "Deep-Lying Playmaker", [16] = "Box-to-Box Midfielder",
        [46] = "Box-to-Box Playmaker", [35] = "Half-Back", [28] = "Ball-Winning Midfielder", [5] = "Central Midfielder", [57] = "Midfield Playmaker", [48] = "Wide Central Midfielder", [6] = "Wide Midfielder", [7] = "Winger", [49] = "Inside Winger", [27] = "Inside Forward", [45] = "Wide Forward",
        [43] = "Playmaking Winger", [9] = "Attacking Midfielder", [17] = "Advanced Playmaker", [56] = "Channel Midfielder", [32] = "Free Role", [41] = "Second Striker", [11] = "Centre Forward", [31] = "Channel Forward", [10] = "Deep-Lying Forward", [40] = "False Nine", [19] = "Poacher", [18] = "Target Forward",
    };
    internal static readonly Dictionary<double, string> Said = new();      // as FM's own tactic says them, which stand before ours
    internal static string Role(double role) => Said.TryGetValue(role, out var s) ? s : role >= 1 && role < 9e18 && Math.Log2(role) is var b && b == Math.Floor(b) && Roles.TryGetValue((int)b, out s) ? s : "";
}
