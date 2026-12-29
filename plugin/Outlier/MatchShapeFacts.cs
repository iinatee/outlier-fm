using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Tactics during a match (owner 23 Dec 2026 22:34 on 0.19: "Awful and lazy, too."; 23:09 he chose "Build all as drawn": Fm Skin/screens/
// matchday-overhaul/v2, drawing 4). What the page says: MatchShapePlan puts it in its places, MatchShape asks FM and presses. No Unity or FM types
// here (tests: MatchShapeTests.cs; pictures: tools/club-preview/MatchShapes.cs).

// One of yours: M holds what the match knows of him, the rest is of the tactic and of the season
internal sealed class ShapeMan
{
    public NowMan M = new(); public int Slot = Unsaid, Held = Unsaid;          // FM's place for him: 0 to 10 on the pitch, -1 on the bench or gone. Held: the one he had before changes waited
    internal const int Unsaid = -2;                                          // FM hasn't said
    public bool Sub, Came, Went;                                             // a substitute; came on; went off
    public string With = "", Without = "";                                   // his roles in letters, with the ball and without it
    public string Happy = "", Plays = ""; public int HappyLevel = -1; public double Season = double.NaN; public bool Out;
    public bool On => (!Sub || Came) && !Went && !M.Red;                        // on the pitch at this moment
    public bool Planned => Slot is >= 0 and < 11;                            // on it once the changes are made
    public int No => M.No;
}

internal sealed class ShapeFacts
{
    public readonly List<ShapeMan> Men = new(); public NowFacts Match; public bool Home = true;
    public int Subs = -1, SubsOf = -1, Stops = -1, StopsOf = -1; public bool Waits, Known;
    public string Mentality = ""; public int Bolder; public bool Compared;      // Bolder: than at kick-off (1), more careful (-1), the same (0)
    public readonly List<string> Tweaks = new(); public int TweakN; public string Shout = "";
    public bool RolesWith = true, RolesWithout = true;                       // which of his two roles FM's table can change as it stands: with one phase on its pitch only that one
    public int Picked = -1;                                                  // the number of the substitute who has been pressed: whom does he come on for?
    public ShapeMan Of(int no) => Men.FirstOrDefault(m => m.No == no);
}

internal readonly record struct Swap(ShapeMan Off, ShapeMan On, bool Waits);

internal static class ShapeRule
{
    // The same place but for a last small step of FM's page
    internal static bool Nearly((float X, float Y, float W, float H) a, (float X, float Y, float W, float H) b) => Math.Abs(a.X - b.X) < 5 && Math.Abs(a.Y - b.Y) < 5 && Math.Abs(a.W - b.W) < 5 && Math.Abs(a.H - b.H) < 5;

    // On the pitch, from the back; where FM has them side by side, from the right as its own table has it
    internal static List<ShapeMan> Eleven(ShapeFacts f) => f.Men.Where(m => m.On).OrderBy(m => Order(m.M.Pos)).ThenBy(m => Seat(m)).ToList();
    internal static List<ShapeMan> Bench(ShapeFacts f) => f.Men.Where(m => !m.On && !m.Went && !m.M.Red).OrderBy(Seat).ThenBy(m => m.No).ToList();
    private static int Seat(ShapeMan m) => m.Held >= 0 ? m.Held : m.Slot >= 0 ? m.Slot : 99;
    private static int Order(int pos) { var (r, s) = Spots.Line(pos); return r < 0 ? 99 : (r is 2 or 3 ? 2 : r) * 10 + (s > 0 ? 0 : s == 0 ? 4 : 8); }

    // How happy he is with his playing time, as FM steps it (its PlayingTimeHappinessDataCollection: a step holds up to this number); 0: nothing to say, 4: content
    internal static readonly int[] HappyTo = { -101, -40, -30, -20, 20, 49, 74, 100 }, HappyWords = { 25565, 31040, 31041, 31042, 31043, 26950, 26949, 26948 };
    internal static int Happy(double n) { if (double.IsNaN(n)) return 0; int i = Array.FindIndex(HappyTo, x => n <= x); return i < 0 ? HappyTo.Length - 1 : i; }

    // Taken off by a change that waits. FM's place for a man who came on is trusted only once it has given him one: its squad bar never does
    internal static bool Leaves(ShapeMan m) => m.On && !m.Planned && m.Slot > ShapeMan.Unsaid && (!m.Came || m.Held >= 0);
    // Those FM's list of the squad no longer has, and who don't play: gone off
    internal static void Gone(ShapeFacts f, IEnumerable<int> listed, IEnumerable<int> playing)
    {
        var there = new HashSet<int>(listed); there.UnionWith(playing);
        foreach (var m in f.Men) if (!there.Contains(m.No)) { m.Sub = true; m.Came = false; m.Went = true; }
    }

    // Who comes on for whom, once FM makes the changes: he who takes another's place in FM's list, and one for one in the order of the list else
    internal static List<Swap> Changes(ShapeFacts f)
    {
        // whoever goes off has no place any more (-1: 0.21.1 at minute 35, Paul 8 > -1, Misffut -1 > 8)
        var off = f.Men.Where(Leaves).OrderBy(Seat).ToList(); var on = f.Men.Where(m => !m.On && !m.Went && m.Planned).OrderBy(m => m.Slot).ToList(); var l = new List<Swap>();
        if (off.Count > on.Count + 3) return l;                              // FM is filling its list again: nobody takes four men off for nothing
        foreach (var x in off.ToList()) if (on.Find(q => q.Slot == x.Held) is { } q) { l.Add(new Swap(x, q, true)); off.Remove(x); on.Remove(q); }
        for (int i = 0; i < Math.Max(off.Count, on.Count); i++) l.Add(new Swap(i < off.Count ? off[i] : null, i < on.Count ? on[i] : null, true));
        return l;
    }

    // The least width ours can be drawn in: its narrower page at four fifths of its size (MatchShape.Room)
    internal const float Least = 0.8f * MatchShapePlan.MinW;

    // Where our page begins. FM's engine gives a page that isn't shown yet no place (0): 0.21.3 and 0.21.4 took that for a page lying on FM's pitch, waited for it
    // to move away and never showed ours. Till it is shown, its place is the one it has been given
    internal static float Begins(bool shown, float seen, float panel, float given) => shown ? seen : panel + given;
    // Whether its place has stood long enough to show it; FM's page is held out of sight for a moment only
    internal static bool Settled(float still, float since) => still > 0.08f || since > 0.5f;
    // Whether it is to be drawn: its place was the same in that many looks, one a frame; or FM's page doesn't come to rest
    internal static bool Drawn(int still, float since) => still >= 4 || since > 0.4f;
    // Room between the band on top and FM's page that is worth taking and can be nothing but what FM kept for its own bars (37 on a wide screen)
    internal static bool Lifts(float gap) => gap is > 4 and < 60;

    // FM's list has others on the pitch than play: changes wait, or have been confirmed and wait for the next break. The places of before are kept till then
    internal static bool Moving(ShapeFacts f) => f.Men.Exists(m => Leaves(m) || !m.On && m.Planned && !m.Went && !m.M.Red);

    // FM's PlayerTacticsUnavailabilityStatus: -1 nothing, 0 slightly hurt, 1 injured (he has to come off), 2 abroad, 3 suspended, 4 otherwise not available
    internal static bool Hurt(int status) => status is 0 or 1;
    internal static bool Out(int status) => status >= 1;

    // Whether FM took a change that was pressed: one of the two has another place, or changes wait that didn't before. Unknown counts as taken
    internal static bool Took(int offWas, int offIs, int onWas, int onIs, bool waited, bool waits) =>
        offWas != offIs || onWas != onIs || waits && !waited || waited && (offIs == ShapeMan.Unsaid || onIs == ShapeMan.Unsaid);

    // Whether FM has had its time to take a press: three seconds, and two rounds in which it said everybody's place (the first may have begun before the
    // press). Rounds without an answer prove nothing; after eight seconds FM's page is the better one all the same
    internal static bool Late(float since, int rounds) => since > 3f && rounds >= 2 || since > 8f;

    // Who has which place, by the markers on FM's pitch: the number of each one's man (0 and below: none, or not heard yet) and its place, 0 to 10. With both pitches on
    // the page each man stands there twice. Null: they don't say yet, or one pitch is a moment behind the other. Where a place isn't told, its turn on the pitch does
    internal static Dictionary<int, int> Stand(int[] nos, int[] slots)
    {
        var l = new Dictionary<int, int>(); bool told = nos.Select((n, i) => n <= 0 || slots[i] is >= 0 and < 11).All(x => x);
        for (int i = 0; i < nos.Length; i++)
        {
            if (nos[i] <= 0) continue;
            if (l.TryGetValue(nos[i], out int was)) { if (told && was != slots[i]) return null; continue; }
            l[nos[i]] = told ? slots[i] : l.Count;
        }
        return l.Count is >= 7 and <= 11 && l.Values.Distinct().Count() == l.Count ? l : null;
    }

    // His place then: on the pitch where it stands, else his turn on the bench (11 and up) if FM's bar has said it, for the order of the bench
    internal static int Slot(Dictionary<int, int> stand, int no, int bar) => stand.TryGetValue(no, out int at) ? at : bar >= 11 ? bar : -1;

    // "D/WB (R), M (RLC)" as FM writes it: every place he can play
    internal static int Places(string s)
    {
        int mask = 0;
        foreach (string part in (s ?? "").Split(','))
        {
            int b = part.IndexOf('('); string lines = (b < 0 ? part : part[..b]).Trim(), sides = b < 0 ? "" : part[(b + 1)..].Replace(")", "").Trim();
            foreach (string line in lines.Split('/'))
            {
                string n = line.Trim(); if (n == "") continue;
                if (n is "GK" or "DM" or "ST") { mask |= Spots.Mask(n); continue; }
                foreach (char c in sides) mask |= Spots.Mask(n + c);
            }
        }
        return mask;
    }
    private static bool Keeper(ShapeMan m) => ((m.On ? Spots.Plain(m.M.Pos) : Places(m.Plays)) & Spots.Mask("GK")) != 0;
    // how many lines from where he plays to the other's place
    private static int Away(ShapeMan sub, ShapeMan on) { int row = Spots.Line(on.M.Pos).Row, best = 9, mask = Places(sub.Plays); for (int b = 0; b < 31; b++) if ((mask & 1 << b) != 0 && Spots.Line(1 << b).Row >= 0) best = Math.Min(best, Math.Abs(Spots.Line(1 << b).Row - row)); return best; }
    internal static bool Fits(ShapeMan sub, ShapeMan on) => (Places(sub.Plays) & Spots.Plain(on.M.Pos)) != 0;

    // ---- what stands out in a man's match -------------------------------------------------------------------------------------------------------------------

    private static string Times(int n, string one, string many) => n == 1 ? one : $"{n} {many}";

    // In words, the weightiest first and two at most, and whether it is something to act on. all: the 22 he is set against
    // praise: only what speaks for him, where he is named as the best of them
    internal static (string Text, bool Bad) Stands(NowMan m, IReadOnlyCollection<NowMan> all, bool praise = false)
    {
        var bad = new List<string>(); var good = new List<string>(); double V(int k) => double.IsNaN(m.V[k]) ? 0 : m.V[k];
        bool Most(int k, double least) => V(k) >= least && all.All(x => ReferenceEquals(x, m) || double.IsNaN(x.V[k]) || x.V[k] < m.V[k]);
        if (m.Hurt) bad.Add("Hurt");
        if (m.Yellow) bad.Add(V(NowRule.Foul) >= 2 ? $"Booked, {V(NowRule.Foul):0} fouls" : "Booked");
        if (m.Fit < 66) bad.Add("Tiring");
        if (V(NowRule.AirOf) >= 4 && V(NowRule.Air) < V(NowRule.AirOf) * 0.4) bad.Add($"Lost {V(NowRule.AirOf) - V(NowRule.Air):0} of {V(NowRule.AirOf):0} headers");
        if (Most(NowRule.Lost, 8)) bad.Add($"Possession lost: {V(NowRule.Lost):0}");
        if (V(NowRule.Shot) >= 2 && V(NowRule.OnGoal) == 0) bad.Add($"{V(NowRule.Shot):0} shots, none on target");
        if (m.Goals > 0) good.Add(Times(m.Goals, "Goal", "goals")); if (m.Assists > 0) good.Add(Times(m.Assists, "Assist", "assists"));
        if (V(NowRule.Key) >= 2) good.Add($"{V(NowRule.Key):0} key passes"); if (V(NowRule.OnGoal) >= 2) good.Add($"{V(NowRule.OnGoal):0} shots on target"); if (V(NowRule.Saves) >= 2) good.Add($"{V(NowRule.Saves):0} saves");
        if (Most(NowRule.Pass, 15)) good.Add("Most passes"); if (Most(NowRule.Cut, 3)) good.Add($"Most interceptions: {V(NowRule.Cut):0}");
        if (V(NowRule.TackleOf) >= 4 && V(NowRule.Tackle) >= V(NowRule.TackleOf) * 0.7) good.Add($"Won {V(NowRule.Tackle):0} of {V(NowRule.TackleOf):0} tackles"); if (V(NowRule.Past) >= 3) good.Add($"{V(NowRule.Past):0} dribbles");
        if (praise) bad.Clear();
        // a goal goes before a card; what calls for a change goes before the rest
        bool scored = m.Goals + m.Assists > 0; var l = (scored ? good.Take(1).Concat(bad).Concat(good.Skip(1)) : bad.Concat(good)).Take(2).ToList();
        return (l.Count == 0 ? "" : l[0] + string.Concat(l.Skip(1).Select(x => ", " + char.ToLowerInvariant(x[0]) + x[1..])), bad.Count > 0 && !scored);
    }

    internal static IReadOnlyCollection<NowMan> All(ShapeFacts f) => f.Match is { } n && n.Home.Men.Count > 0 ? n.Home.Men.Concat(n.Away.Men).ToList() : f.Men.Where(m => m.On).Select(m => m.M).ToList();

    // Two phrases where they have the room at a size to be read, else the first alone
    internal static string Within(string s, float w, float size) { int cut = s.LastIndexOf(", ", StringComparison.Ordinal); return cut > 0 && Sheet.Wide(s, size) * 1.03f > w ? Within(s[..cut], w, size) : s; }

    // FM's own words for how he does, where they are not what it says of half the team
    internal static string Fms(ShapeMan m, ShapeFacts f)
    {
        string s = m.M.Doing.TrimEnd('.', ' ');
        return s.Length < 3 || f.Men.Count(x => x.On && x.M.Doing == m.M.Doing) > 2 ? "" : s;
    }

    // ---- worth a change ---------------------------------------------------------------------------------------------------------------------------------------

    // How much a man on the pitch asks to come off, 0 to about 100
    internal static double Need(ShapeMan m)
    {
        double n = 0; var q = m.M;
        if (q.Hurt) n += q.Knock ? 30 : 60; if (q.Fit < 70) n += (70 - q.Fit) * 1.6; if (q.Rating < 6.6) n += (6.6 - q.Rating) * 28;
        double fouls = double.IsNaN(q.V[NowRule.Foul]) ? 0 : q.V[NowRule.Foul]; if (q.Yellow) n += 9 + Math.Min(4, fouls) * 4;
        if (q.V[NowRule.AirOf] >= 5 && q.V[NowRule.Air] < q.V[NowRule.AirOf] * 0.4) n += 9;
        if (m.Came) n -= 15; if (Spots.Line(q.Pos).Row == 0 && !q.Hurt) n -= 30;
        return n - Math.Min(2, q.Goals) * 8;
    }

    // Changes that wait, then the likeliest others: who asks most to come off, each for the best of the bench who plays there. One man is named once
    internal static List<Swap> Worth(ShapeFacts f, int most)
    {
        var all = Changes(f); var pairs = all.Where(s => s.Off != null && s.On != null).ToList(); var l = pairs.Take(most).ToList(); int left = f.Subs < 0 ? 5 : f.Subs - pairs.Count;
        // a hurt man who goes off for nobody can still have somebody come on
        var used = new HashSet<int>(all.SelectMany(s => new[] { s.On == null && s.Off.M.Hurt ? -1 : s.Off?.No ?? -1, s.On?.No ?? -1 }));
        if (left > 0 && l.Count >= most && l.Count > 0 && f.Men.Exists(m => m.On && m.M.Hurt && !used.Contains(m.No))) l.RemoveAt(l.Count - 1);          // he comes before one that waits already
        foreach (var m in f.Men.Where(m => m.On && !used.Contains(m.No)).Select(m => (m, Need(m))).Where(x => x.Item2 >= 9).OrderByDescending(x => x.Item2).Select(x => x.m))
        {
            if (l.Count >= most || left <= 0) break;
            var best = Bench(f).Where(s => !used.Contains(s.No) && !s.M.Hurt && !s.Out && Fits(s, m) && !(s.M.Fit < m.M.Fit + 8)).OrderByDescending(s => (double.IsNaN(s.Season) ? 6.6 : s.Season) * 10 + (double.IsNaN(s.M.Fit) ? 90 : s.M.Fit) / 5).FirstOrDefault();
            // a hurt man has to go off: for whoever plays nearest to it, and if nobody does, for anyone who can (FM lets nobody play on before that)
            if (best == null && m.M.Hurt) best = Bench(f).Where(s => !used.Contains(s.No) && !s.Out).OrderBy(s => Keeper(s) != Keeper(m)).ThenBy(s => s.M.Hurt).ThenByDescending(s => Fits(s, m)).ThenBy(s => Away(s, m)).ThenByDescending(s => double.IsNaN(s.M.Fit) ? 90 : s.M.Fit).FirstOrDefault();
            if (best == null) continue;
            used.Add(m.No); used.Add(best.No); left--; l.Add(new Swap(m, best, false));
        }
        return l;
    }
    internal static string Why(ShapeMan m)
    {
        var q = m.M; var l = new List<string>(); double foul = double.IsNaN(q.V[NowRule.Foul]) ? 0 : q.V[NowRule.Foul];
        if (q.Hurt) l.Add(q.Harmed); if (q.Yellow) l.Add(foul >= 2 ? $"Booked, {foul:0} fouls" : "Booked");
        if (!double.IsNaN(q.Fit) && (q.Fit < 70 || l.Count == 0)) l.Add($"{q.Fit:0}%"); if (q.Rating > 0 && l.Sum(x => x.Length) < 9) l.Add($"rated {q.Rating.ToString("0.0", Sheet.Inv)}");
        return string.Join(", ", l.Take(2));
    }
    internal static string Offer(ShapeMan sub, ShapeMan for_) => string.Join(", ", new[] { double.IsNaN(sub.M.Fit) ? "" : $"{sub.M.Fit:0}%", for_ != null && Fits(sub, for_) ? NowRule.Place(for_.M.Pos) : sub.Plays.Split(',')[0].Trim() }.Where(s => s != ""));

    internal static List<ShapeMan> For(ShapeFacts f, ShapeMan sub, int most)
    {
        bool keeper = (Places(sub.Plays) & Spots.Mask("GK")) != 0; if (f.Subs == 0) return new(); return f.Men.Where(m => m.On && Fits(sub, m) && (keeper || (Spots.Plain(m.M.Pos) & Spots.Mask("GK")) == 0)).OrderByDescending(Need).Take(most).ToList();
    }
    // Whom a substitute could come on for, the one who asks for it most first
    internal static (string Text, bool Bad) For(ShapeFacts f, ShapeMan sub)
    {
        if (sub.Out) return ("Unavailable", true); if (sub.M.Hurt) return (sub.M.Harmed, true);
        bool keeper = (Places(sub.Plays) & Spots.Mask("GK")) != 0;
        return (string.Join(", ", f.Men.Where(m => m.On && Fits(sub, m) && (!keeper || m.M.Hurt)).OrderByDescending(Need).Take(3).Select(m => m.M.Says)), false);
    }

    // The other side's two best and two worst of the moment, best first
    internal static List<NowMan> Theirs(ShapeFacts f)
    {
        var l = f.Match?.Of(!f.Home).Men.Where(m => m.Rating > 0).OrderByDescending(m => m.Rating).ToList() ?? new();
        return l.Count <= 4 ? l : l.Take(2).Concat(l.Skip(l.Count - 2)).ToList();
    }

    // The changes in words, for the bar beside FM's buttons
    internal static (string Count, string Who) Waiting(ShapeFacts f, IReadOnlyList<string> orders = null)
    {
        var l = Changes(f); if (!f.Waits) return ("", "");
        int all = l.Count + (orders?.Count ?? 0); if (all == 0) return ("Changes waiting", "Positions, roles or instructions, not confirmed yet");
        string One(Swap s) => s.On == null ? $"{s.Off.M.Says} off" : s.Off == null ? $"{s.On.M.Says} on" : $"{s.On.M.Says} on for {s.Off.M.Says}";
        // who comes on first, then the instructions: "Breant on for Capobianco, Tempo to Higher"; five have room in the bar
        var said = l.Select(One).Concat(orders ?? Array.Empty<string>()).ToList(); return (all == 1 ? "1 change waiting" : $"{all} changes waiting", string.Join(", ", said.Take(5)) + (all > 5 ? $" and {all - 5} more" : ""));
    }
}

// The longest frame in the first half second of something, by the length of each frame (ms)
internal sealed class Smooth
{
    internal const double For = 500; private double _all, _worst; private int _at, _over; internal int Frames { get; private set; }
    // True: the time is up
    internal bool Add(double ms) { Frames++; _all += ms; if (ms > 34) _over++; if (ms > _worst) { _worst = ms; _at = Frames; } return _all >= For; }
    internal string Says => FormattableString.Invariant($"longest frame {_worst:0} ms (number {_at} of {Frames} in {_all:0} ms), {_over} over 34 ms");
}
