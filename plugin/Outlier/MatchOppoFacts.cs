using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Outlier;

// Opposition Instructions during a match (Nathan 23 Dec 2026 23:09 "Build all as drawn": Fm Skin/screens/matchday-overhaul/v2, drawing 6). What the
// page says: MatchOppoPlan puts it in its places, MatchOppo asks FM and presses. No Unity or FM types here (tests: MatchOppoTests.cs; pictures:
// tools/club-preview/MatchOpposition.cs).

// One of theirs, as FM's own table lists him: his place on the pitch, and what your team is told to do about him
internal sealed class OppoMan
{
    public Named P = new(); public string Shirt = ""; public int No = -1, Rec = -1, Pos;
    public readonly int[] Set = { -1, -1, -1, -1 };                          // by OppoRule.Kinds; 0 nothing, -1 FM hasn't said
    private readonly int[] _row = { -1, -1, -1, -1 };                        // what FM's row of him said last
    // Said by FM's row of him. It may say for long what was set before (FM works a figure out once while anybody has it open, its own page too), so only
    // another answer than the last tells of a change. True: it did
    public bool Hear(int kind, int v) { if (v < 0 || _row[kind] == v) return false; _row[kind] = v; if (Set[kind] == v) return false; Set[kind] = v; return true; }
    // The same man in a list of before: what has been set for him since FM's row said so stays
    public void After(OppoMan was) { for (int k = 0; k < 4; k++) { if (_row[k] < 0 || _row[k] == was._row[k]) { _row[k] = was._row[k]; Set[k] = was.Set[k]; } } }
    public NowMan M; public bool On, Gone;                                    // M: the same man in this match, with his figures
    public string Says => M?.Says is { Length: > 0 } s ? s : Shirt != "" ? Shirt : OfferFigures.Surname(P.Name);
    public Named Who => P.Name != "" || M == null ? P : M.P;
    public bool Any => Set.Any(v => v > 0);
}

// One piece of your assistant's advice. Off: FM says it is no longer to be taken; Left: FM doesn't list it any more; Did: it was taken from this page
internal sealed class OppoTip
{
    public string Said = ""; public int Rec = -1, Kind = -1; public bool Off, Left, Did; public Named P = new(); public OppoMan Man;
    public bool Done => (Off || Left || Did) && Man is { Any: true };
}

internal sealed class OppoFacts
{
    public StageFacts Stage;                                                 // the match with what was known before it: colours, form, place
    public StageFacts Of() => Stage ??= new StageFacts { Now = Match ?? new NowFacts() };
    public NowFacts Match; public bool Home, Known, Listed, Told, Waits;       // Home: they are the home side; Listed: FM's table has come; Told: so has the advice; Waits: something waits for Confirm
    public readonly List<OppoMan> Men = new(); public readonly List<OppoTip> Tips = new(); public string Adviser = "";
    public readonly List<(string Who, string Of)>[] Best = { new(), new(), new() }; public readonly bool[] BestIn = new bool[3];
    public readonly Dictionary<(int Kind, int Value), string> Called = new();     // FM's word for each value of each field
    public Dictionary<(int Rec, int Kind), int> Still;                        // what was set when nothing waited for Confirm
    public IEnumerable<OppoMan> On => Men.Where(m => m.On && !m.Gone);
    public IEnumerable<OppoMan> Bench => Men.Where(m => !m.On && !m.Gone);
}

// The fields of FM's own table, read as they stand on its page. FM uses a row again for another man, so what it holds counts once it has held it twice for
// the same one. A field is only believed if it says the same as FM's row does before anything has been changed
internal sealed class OppoCells
{
    private readonly Dictionary<long, (int Rec, int[] V)> _row = new(); private readonly Dictionary<(int Rec, int Kind), int> _last = new(); private readonly int[] _same = new int[4], _other = new int[4];
    public void Away() => _row.Clear();                                      // FM's page is gone, its rows with it
    public bool Settled(long row, int rec, int[] v) { bool same = _row.TryGetValue(row, out var was) && was.Rec == rec && was.V.SequenceEqual(v); _row[row] = (rec, v); return same; }
    public bool Believed(int kind) => _other[kind] == 0;
    // calm: nothing has been pressed that may have changed one. True: FM has set something else for him
    public bool Heard(OppoMan m, int kind, int v, bool calm)
    {
        if (v < 0) return false;
        if (!_last.TryGetValue((m.Rec, kind), out int was)) { if (m.Set[kind] < 0) return false; was = m.Set[kind]; if (was == v) _same[kind]++; else if (calm) _other[kind]++; }
        _last[(m.Rec, kind)] = v; if (was == v) return false; if (!Believed(kind) || m.Set[kind] == v) return false; m.Set[kind] = v; return true;
    }
    public override string ToString() => string.Join(", ", OppoRule.Kinds.Select((k, i) => $"{k.Column} {_same[i]} as its rows say, {_other[i]} not"));
}

internal static class OppoRule
{
    // Heading here, the word on the pitch, and what FM calls it: the value and its words of a player, and the column of its table
    internal static readonly (string Head, string Tag, string Path, string Column)[] Kinds = {
        ("Tight marking", "Mark", "OppositionPlayerMarking", "marking"), ("Pressing", "Press", "OppositionPlayerPressingTrigger", "pressing"),
        ("Tackling", "Tackle", "OppositionPlayerTackling", "tackling"), ("Show onto", "Foot", "OppositionPlayerShowOnToFoot", "showonfoot") };
    internal static readonly (string Name, string Path)[] Bests = { ("Goals", "TopXGoalscorers"), ("Assists", "TopXAssists"), ("Dribbles a match", "TopXDribblesPerMatch") };

    // What is set, in a word on the pitch: Against, where it tells your team to leave him alone (FM's numbers: its OppositionInstructions...Icons; marking
    // and pressing 1 never, 2 always; tackling 1 normal, 2 easy, 3 hard)
    internal static (string Word, bool Against) Tag(OppoMan m, int kind) => (kind, m.Set[kind]) switch { (0 or 1, 1) => ("No " + char.ToLowerInvariant(Kinds[kind].Tag[0]) + Kinds[kind].Tag[1..], true), (2, 2) => ("Ease off", true), _ => (Kinds[kind].Tag, false) };

    internal static string Value(OppoFacts f, OppoMan m, int kind) => m.Set[kind] <= 0 ? "Not set" : f.Called.TryGetValue((kind, m.Set[kind]), out string w) ? w : (kind, m.Set[kind]) switch { (0 or 1, 1) => "Never", (0 or 1, _) => "Always", (2, 1) => "Normal", (2, 2) => "Easy", (2, _) => "Hard", _ => "Set" };

    // FM's men put to the match's: by FM's number of the player, his shirt's number or his name. Who is on the pitch is what the match says; where it
    // says nothing yet, whoever has a place in FM's table
    internal static void Match(OppoFacts f)
    {
        var s = f.Match?.Of(f.Home); bool sure = s != null && s.Men.Count >= 7; var all = s == null ? new List<NowMan>() : s.Men.Concat(s.Rest).ToList();
        foreach (var m in f.Men)
        {
            m.M = (m.Rec >= 0 ? all.Find(x => x.Rec == m.Rec) : null) ?? all.Find(x => m.No > 0 && x.No == m.No && (x.Rec < 0 || m.Rec < 0)) ?? all.Find(x => m.P.Name != "" && x.P.Name == m.P.Name && (x.Rec < 0 || m.Rec < 0));
            m.On = sure && m.M != null ? s.Men.Contains(m.M) && !m.M.Red : Spots.Line(m.Pos).Row >= 0; m.Gone = m.M is { } q && (q.Red || !m.On && q.Off > 0);
        }
        foreach (var t in f.Tips) t.Man = f.Men.Find(m => t.Rec >= 0 && m.Rec == t.Rec) ?? f.Men.Find(m => t.P.Name != "" && m.P.Name == t.P.Name);
    }
    internal static int Pos(OppoMan m) => m.M is { } q && Spots.Line(q.Pos).Row >= 0 ? q.Pos : m.Pos;

    // ---- the advice --------------------------------------------------------------------------------------------------------------------------------------------

    // FM's new list of advice put to the one that is shown: what was there stays in its place, also where FM has dropped it because it was taken
    internal static void Merge(List<OppoTip> shown, List<OppoTip> now)
    {
        foreach (var t in shown)
        {
            var same = now.Find(x => Same(x, t)); t.Left = same == null; if (same == null) continue;
            t.Off = same.Off; t.Kind = same.Kind; if (same.P.Name != "") t.P = same.P; if (same.Rec >= 0) t.Rec = same.Rec;
        }
        foreach (var t in now) if (!shown.Exists(x => Same(x, t))) shown.Add(t);
        shown.RemoveAll(t => t.Left && t.Man is not { On: true, Any: true });
    }
    internal static bool Same(OppoTip a, OppoTip b) => a.Said == b.Said && (a.Rec < 0 || b.Rec < 0 || a.Rec == b.Rec);
    internal static int Open(OppoFacts f) => f.Tips.Count(t => !t.Done && !t.Left);

    // FM's sentence in few words, where it plainly says one of the four things; else as FM has it. Never a guess: a word like "not" that isn't part of
    // what is known here leaves the sentence as it is
    private static readonly Regex Not = new(@"\b(never|not|no|avoid\w*|without|stop\w*|rather than|instead of|less|refrain\w*|don't|shouldn't|resist\w*|hesitat\w*)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NoPress = new(@"\b(never|not|avoid|don't)\s+(to\s+)?(be\s+)?(trigger\w*|press\w*)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Press = new(@"\b(trigger\w* (a|the|our) press|press(ing)?\b|clos(e|ing) (him |them )?down)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Mark = new(@"\b(tight(ly)?[- ]mark\w*|mark(ing|ed)?\b.*\btight(ly)?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Foot = new(@"\bonto (his|her|their|the) (weaker|weak|left|right)([ -]?(side|foot))?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Hard = new(@"\b(tackl\w*( \S+){0,4} hard(er)?|go(ing)? in hard|hard(er)? tackl\w*|hard(er)? in(to)? the tackle)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    // Which of the four a sentence plainly asks for, and the value of it (0: any); null: it doesn't say so plainly
    internal static (int Kind, int Value)? Asks(string said)
    {
        if (string.IsNullOrEmpty(said)) return null; bool press = Press.IsMatch(said), mark = Mark.IsMatch(said), hard = Hard.IsMatch(said), foot = Foot.IsMatch(said); if ((press ? 1 : 0) + (mark ? 1 : 0) + (hard ? 1 : 0) + (foot ? 1 : 0) != 1) return null;
        int nots = Not.Matches(said).Count; if (press && nots == 1 && NoPress.IsMatch(said)) return (1, 1); if (nots > 0) return null; return press ? (1, 2) : mark ? (0, 2) : hard ? (2, 3) : (3, 0);
    }
    // Whether what is set for the one it speaks of is what it asks for; null: that can't be told
    internal static bool? Follows(string said, IEnumerable<(string Name, int[] Set)> men)
    {
        if (Asks(said) is not { } q) return null; var l = men.Where(m => m.Name != "" && said.Contains(m.Name, StringComparison.OrdinalIgnoreCase)).ToList(); if (l.Count != 1 || l[0].Set[q.Kind] < 0) return null;
        return q.Value == 0 ? l[0].Set[q.Kind] > 0 : l[0].Set[q.Kind] == q.Value;
    }
    internal static string Short(string said, string who)
    {
        if (string.IsNullOrEmpty(said) || string.IsNullOrEmpty(who)) return said ?? "";
        bool press = Press.IsMatch(said), mark = Mark.IsMatch(said), hard = Hard.IsMatch(said); var foot = Foot.Match(said); if ((press ? 1 : 0) + (mark ? 1 : 0) + (hard ? 1 : 0) + (foot.Success ? 1 : 0) != 1) return said;
        int nots = Not.Matches(said).Count; if (press && nots == 1 && NoPress.IsMatch(said)) return $"Never press {who} on the ball."; if (nots > 0) return said;
        if (press) return $"Press {who} on the ball."; if (mark) return $"Mark {who} tightly."; if (hard) return $"Tackle {who} hard.";
        string side = foot.Groups[2].Value.ToLowerInvariant(); return $"Show {who} onto the {(side == "weak" ? "weaker" : side)} foot.";
    }

    // What is written beside "Do it"; should FM give no more than the player's name, that there is something to be set for him
    internal static string Told(OppoTip t)
    {
        string who = t.Man?.Says ?? "", said = Short(t.Said, who); if (who == "") who = t.P.Name;
        return said == "" || said == who || said == t.P.Name || said == t.Man?.P.Name ? $"An instruction for {(who == "" ? "one of them" : who)}." : said;
    }

    // ---- what waits ------------------------------------------------------------------------------------------------------------------------------------------------

    internal static Dictionary<(int, int), int> Now(OppoFacts f) { var d = new Dictionary<(int, int), int>(); foreach (var m in f.Men) for (int k = 0; k < Kinds.Length; k++) if (m.Rec >= 0 && m.Set[k] >= 0) d[(m.Rec, k)] = m.Set[k]; return d; }
    private const float WaitW = 1300;                                       // of the bar's 2,218, beside its three buttons
    internal static (string Count, string Who) Waiting(OppoFacts f)
    {
        if (!f.Waits) return ("", ""); var l = f.Still == null ? new() : Now(f).Where(x => f.Still.TryGetValue(x.Key, out int was) && was != x.Value).Select(x => (Man: f.Men.Find(m => m.Rec == x.Key.Item1), Kind: x.Key.Item2)).ToList(); if (l.Count == 0) return ("Changes waiting", "Applied once confirmed");
        // each man by name with what is new for him, as far as the bar has room: "Koster: pressing Always, tackling Hard; Strika: tackling Hard"
        string Next(int i) { var (m, kind) = l[i]; string v = Value(f, m, kind); return (i == 0 ? m.Says + ": " : l[i - 1].Man == m ? ", " : $"; {m.Says}: ") + Kinds[kind].Head.ToLowerInvariant() + " " + (v == "Not set" ? "not set" : v); }
        string said = Next(0); int k = 1; for (; k < l.Count && Sheet.Wide($"{said}{Next(k)} and 99 more", 14) <= WaitW; k++) said += Next(k);
        return (l.Count == 1 ? "1 change waiting" : $"{l.Count} changes waiting", k < l.Count ? $"{said} and {l.Count - k} more" : said);
    }

    // ---- what stands out ------------------------------------------------------------------------------------------------------------------------------------------

    // For each on the pitch what the figures beside him don't say by themselves: what he did, and what he is the first of his side in. Two things at the
    // most. In the first ten minutes nobody is the best at anything yet
    internal static Dictionary<OppoMan, List<string>> Stands(OppoFacts f)
    {
        var o = new Dictionary<OppoMan, List<string>>(); var on = f.On.Where(m => m.M != null).ToList(); if (on.Count == 0) return o; bool early = f.Match.Minute is >= 0 and < 10;
        // one alone has the most of it, and enough to speak of
        NowMan First(Func<NowMan, double> of, double least) { if (early) return null; var l = on.Select(m => (m.M, V: of(m.M))).Where(x => !double.IsNaN(x.V)).OrderByDescending(x => x.V).ToList(); return l.Count > 1 && l[0].V >= least && l[0].V > l[1].V + 1e-9 ? l[0].M : null; }
        var xg = First(m => m.V[NowRule.Xg], 0.15); var pass = First(m => m.V[NowRule.Pass], 15); var lost = First(m => m.V[NowRule.Lost], 5); var key = First(m => m.V[NowRule.Key], 2); var past = First(m => m.V[NowRule.Past], 2);
        var best = First(m => m.Rating > 0 ? m.Rating : double.NaN, 7); var worst = First(m => m.Rating > 0 ? -m.Rating : double.NaN, -6.4); var tired = First(m => double.IsNaN(m.Fit) ? double.NaN : 100 - m.Fit, 35); var cuts = First(m => m.V[NowRule.Tackle] + m.V[NowRule.Cut], 5);
        foreach (var x in on)
        {
            var m = x.M; var l = new List<string>();
            if (m.Goals > 0) l.Add(m.Goals == 1 ? "Scored" : $"{m.Goals} goals"); if (m.Assists > 0) l.Add(m.Assists == 1 ? "1 assist" : $"{m.Assists} assists");
            if (m.Yellow) { int at = f.Match.Events.Find(e => e.Kind == NowKind.Yellow && e.Home == f.Home && (e.Who == m.Says || e.Who == m.P.Name))?.Minute ?? -1; l.Add(at > 0 ? $"Booked, {at}'" : "Booked"); }
            if (m.Hurt) l.Add("Hurt"); if (m.On > 0) l.Add($"On since {m.On}'");
            if (m == xg) l.Add("Most xG"); if (m == past) l.Add($"{m.V[NowRule.Past]:0} dribbles past us"); if (m == key) l.Add("Most key passes"); if (m == best) l.Add("Highest rated"); if (m == worst) l.Add("Lowest rated");
            if (m == lost) l.Add("Most possession lost"); if (m == pass) l.Add($"Most passes, {m.V[NowRule.Pass]:0}"); if (m == cuts) l.Add("Most possession won"); if (m == tired) l.Add($"Tired, {m.Fit:0}%");
            if (l.Count > 0) o[x] = l.Take(2).ToList();
        }
        return o;
    }
    // Two of them where there is room for both: "Scored, most xG"
    internal static string Said(List<string> l, float w, float size)
    {
        if (l == null || l.Count == 0) return ""; if (l.Count == 1) return l[0]; string b = l[1]; if (b.Length > 1 && char.IsLower(b[1])) b = char.ToLowerInvariant(b[0]) + b[1..]; string two = $"{l[0]}, {b}";
        return Sheet.Wide(two, size) * 1.04f <= w ? two : l[0];
    }
}
