using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Outlier;

// 0.19 (Nathan 23 Dec 2026 19:49, of Set Piece Analysis: "The analysis text does not make sense - combining set piece types makes it
// unclear"; "Build it as drawn" 20:11): corners and free kicks apart. The game splits them in one place only, the sentences of its own
// insights ("... with 32 of our 43 corners being delivered to this area, compared with 1 to the centre, and 0 to the far post"), so the
// figures are read out of those. What isn't understood is kept as the game wrote it, under its kind. Free of Unity and FM types.
internal static class SetPieceKinds
{
    internal readonly record struct Of(int N, int All)
    {
        internal bool Known => All > 0;
    }

    internal sealed class Kind
    {
        public bool Corners;
        public int[] Zones;                                  // near post, centre, far post: how many went there; null: not told
        public int Sent;                                     // of how many
        public Of Short, Shots, Goals, Against;
        public readonly List<string> Rest = new();           // the game's sentences without a figure we know
        internal bool Any => Zones != null || Short.Known || Shots.Known || Goals.Known || Against.Known;
        internal int Taken => Math.Max(Sent, Short.All);
    }

    internal sealed class Both
    {
        public readonly Kind Corners = new() { Corners = true }, Free = new();
        public readonly List<string> Mixed = new();          // of neither or of both
        internal bool Any => Corners.Any || Free.Any;
    }

    private static readonly string[] Names = { "near post", "centre", "far post" };
    private const string Num = @"(?:only |just |all |a total of )?(\d+|none|no|one|two|three|four|five|six|seven|eight|nine|ten)";
    private static readonly Regex Pair = new(@"\b" + Num + @"(?: \w+)?(?: times?)? (?:out of|of|from) (?:the |our |their |its |these )?(?:last |previous |most recent )?(\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex To = new(@"\b(\d+|none|no) (?:to|at|towards|in) the (near post|centre|center|far post)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static int Value(string s) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n
        : Math.Max(0, Array.IndexOf(new[] { "none", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" }, s.ToLowerInvariant()));

    private static Of First(string s)
    {
        var m = Pair.Match(s);
        if (!m.Success) return default;
        int n = Value(m.Groups[1].Value), all = Value(m.Groups[2].Value);
        return all > 0 && n <= all ? new(n, all) : default;
    }

    private static int Zone(string s)
    {
        int best = -1, at = int.MaxValue;
        for (int i = 0; i < 3; i++) { int k = s.IndexOf(Names[i], StringComparison.Ordinal); if (k >= 0 && k < at) { at = k; best = i; } }
        return best;
    }

    internal static Both Read(IEnumerable<string> attacking, IEnumerable<string> defending)
    {
        var b = new Both();
        foreach (var s in attacking) Add(b, s, false);
        foreach (var s in defending) Add(b, s, true);
        return b;
    }

    private static void Add(Both b, string said, bool defending)
    {
        said = (said ?? "").Trim();
        if (said == "") return;
        string s = said.ToLowerInvariant().Replace("free-kick", "free kick").Replace("center", "centre");
        bool corner = s.Contains("corner"), free = s.Contains("free kick");
        if (corner == free) { b.Mixed.Add(said); return; }
        var k = corner ? b.Corners : b.Free;
        if (!Take(k, s, defending)) k.Rest.Add(said);
    }

    private static bool Take(Kind k, string s, bool defending)
    {
        var first = First(s);
        if (defending)
        {
            if (!first.Known || !s.Contains("conced") || k.Against.Known) return false;
            k.Against = first; return true;
        }
        if (s.Contains("conced")) return false;
        if (s.Contains("short"))
        {
            if (!first.Known || k.Short.Known) return false;
            k.Short = first; return true;
        }
        int zone = Zone(s);
        if (zone >= 0)
        {
            if (!first.Known || k.Zones != null) return false;
            var z = new[] { -1, -1, -1 }; z[zone] = first.N;
            foreach (Match m in To.Matches(s)) { int i = Zone(m.Groups[2].Value); if (i >= 0 && z[i] < 0) z[i] = Value(m.Groups[1].Value); }
            if (z[0] < 0 || z[1] < 0 || z[2] < 0 || z[0] + z[1] + z[2] > first.All) return false;      // only part of the story
            k.Zones = z; k.Sent = first.All; return true;
        }
        if (!first.Known) return false;
        if (s.Contains("goal") && (s.Contains("convert") || s.Contains("resulting in")) || s.Contains("scor"))
        {
            if (k.Goals.Known) return false;
            k.Goals = first; return true;
        }
        if (!k.Corners && s.Contains("shot"))
        {
            if (k.Shots.Known) return false;
            k.Shots = first; return true;
        }
        return false;
    }

    // ---- the words under a kind ----
    internal const int Few = 20;                             // fewer deliveries than this say nothing about what works

    private static readonly string[] Small = { "None", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve" };
    internal static string Word(int n, bool start = false)
    {
        string s = n < Small.Length ? Small[n] : n.ToString(CultureInfo.InvariantCulture);
        return start ? s : s.ToLowerInvariant();
    }

    private static string At(int zone) => zone == 1 ? "the centre" : "the " + Names[zone];

    private static readonly (float F, string S)[] Shares =
    {
        (0.9f, "Nine in ten"), (0.8f, "Four in five"), (0.75f, "Three in four"), (2f / 3f, "Two in three"), (0.6f, "Three in five"), (0.5f, "Half"),
        (0.4f, "Two in five"), (1f / 3f, "One in three"), (0.25f, "One in four"),
    };

    internal static string Share(int n, int all)
    {
        float f = (float)n / all; var best = Shares[0];
        foreach (var s in Shares) if (MathF.Abs(s.F - f) < MathF.Abs(best.F - f)) best = s;
        return MathF.Abs(best.F - f) > 0.035f || all < 10 ? $"{Word(n, true)} of the {Word(all)}" : best.S;
    }

    // What it says, and what is worth trying ("" while there is nothing to go by)
    internal static (string Says, string Try) Words(Kind k)
    {
        string what = k.Corners ? "corners" : "free kicks";
        if (k.Zones == null)
            return (k.Goals.Known ? Scored(k.Goals, "", what) : k.Any ? "" : $"Nothing on your {what} yet: it fills up as they are taken.", "");
        int all = k.Sent, top = 0;
        for (int i = 1; i < 3; i++) if (k.Zones[i] > k.Zones[top]) top = i;
        int n = k.Zones[top]; bool level = false;
        for (int i = 0; i < 3; i++) level |= i != top && k.Zones[i] == n;
        string says = n == 0 ? $"None of the {Word(all)} went into the box." : level ? "They are spread, with no zone ahead of the rest."
            : n == all ? (all == 1 ? $"The only one went to {At(top)}." : $"All {Word(all)} went to {At(top)}.") : $"{Share(n, all)} {(all < Few ? "went" : "go")} to {At(top)}.";
        if (all < Few)
            return (says + $" {Word(all, true)} {(all == 1 ? "is" : "are")} too few to say what works, so there is no advice here yet.", "");
        if (k.Goals.Known) says = says.TrimEnd('.') + ", and " + Scored(k.Goals, all == k.Goals.All ? "the " : "the last ", "");
        // advice only where nearly everything goes to one place and little comes of it
        string go = "";
        if (!level && n >= 0.6f * all && k.Goals.Known && k.Goals.All >= Few && k.Goals.N < 0.04f * k.Goals.All)
        {
            var rare = new List<string>();
            for (int i = 0; i < 3; i++) if (i != top && k.Zones[i] <= 0.1f * all) rare.Add(At(i));
            if (rare.Count > 0) go = $"send some to {string.Join(" and ", rare)}, which you hardly use.";
        }
        return (says, go);
    }

    private static string Scored(Of g, string the, string what)
    {
        if (the == "") return $"{Word(g.N, true)} of the last {g.All} {what} {(g.N == 1 ? "has" : "have")} been scored.";
        return $"{Word(g.N)} of {the}{g.All} {(g.N == 1 ? "has" : "have")} been scored.";
    }

    // The rows beside a kind's box: what, how many, of what
    internal static List<(string What, string N, string Of)> Rows(Kind k)
    {
        var to = new List<(string, string, string)>();
        void Row(string what, Of f, string of) { if (f.Known) to.Add((what, f.N.ToString(CultureInfo.InvariantCulture), of + f.All.ToString(CultureInfo.InvariantCulture))); }
        if (k.Corners) Row("Played short", k.Short, "of ");
        else if (k.Shots.Known) to.Add(("Shot at goal directly", k.Shots.N.ToString(CultureInfo.InvariantCulture), $"of {k.Shots.All} chance{(k.Shots.All == 1 ? "" : "s")}"));
        Row("Goals", k.Goals, k.Goals.All == k.Taken ? "from " : "from the last ");
        Row("Conceded from theirs", k.Against, "of the last ");
        return to;
    }

    internal static string Count(Kind k) => k.Taken == 0 ? "" : k.Corners ? $"{k.Taken} taken" : $"{k.Taken} crossed into the box";

    // ---- first to the ball in their box: both kinds together, so read against where each kind goes ----
    internal static string Contacts(float[] won, Both b, bool pop = false)
    {
        if (won == null || won.Length != 3 || b == null || b.Corners.Zones == null && b.Free.Zones == null) return null;
        var c = b.Corners.Zones; var f = b.Free.Zones; var all = new int[3]; int top = 0;
        for (int i = 0; i < 3; i++) all[i] = (c?[i] ?? 0) + (f?[i] ?? 0);
        for (int i = 1; i < 3; i++) if (all[i] > all[top]) top = i;
        int total = all[0] + all[1] + all[2];
        if (total < 10 || all[top] * 2 <= total) return null;
        string main = c != null && c[top] * 2 > c[0] + c[1] + c[2] ? "corners" : "deliveries";
        string pc(int i) => won[i].ToString("0.#", CultureInfo.InvariantCulture) + "%";
        var rare = new List<int>();
        for (int i = 0; i < 3; i++) if (i != top && all[i] <= 3 && (won[i] >= 99.5f || won[i] <= 0f)) rare.Add(i);
        if (!pop)
        {
            string s = $"You are first to {pc(top)} at {At(top)}, where most of your {main} go.".Replace("at the centre", "in the centre");
            if (rare.Count == 1) s += $" Hardly any go to {At(rare[0])}, so its {pc(rare[0])} says little.";
            else if (rare.Count == 2) s += " Hardly any go elsewhere, so those two figures say little.";
            return s;
        }
        string all3 = $"{pc(0)} at the near post, {pc(1)} in the centre and {pc(2)} at the far post.";
        string most = main == "corners" ? $"{Cap(At(top))} is where {c[top]} of your {b.Corners.Sent} corners go, so its {pc(top)} tells you most." : $"{Cap(At(top))} is where {all[top]} of the {total} balls into the box go, so its {pc(top)} tells you most.";
        string few = "";
        foreach (int i in rare)
        {
            string of = c == null ? $"the {b.Free.Sent} free kicks" : f == null ? $"the {b.Corners.Sent} corners" : $"the {b.Corners.Sent} corners or {b.Free.Sent} free kicks";
            few += "\n\n" + (all[i] == 0 ? $"None of {of} the analyst describes went to {At(i)}." : $"Only {all[i]} of {of.Replace(" or ", " and ")} went to {At(i)}.") + $" Its {pc(i)} rests on very few balls.";
        }
        return all3 + "\n\n" + most + few;
    }

    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

    // The pop-up's foot: "32 near post, 1 centre, 0 far post, 10 short"
    internal static string Line(Kind k) => k.Zones == null ? "" : $"{k.Zones[0]} near post, {k.Zones[1]} centre, {k.Zones[2]} far post" + (k.Short.Known ? $", {k.Short.N} short" : "");
}
