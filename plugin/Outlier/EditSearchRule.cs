using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Edit Search, "Add Condition" and the search box beside it (EditSearch.cs, EditSearchPanel.cs): FM's one long list of conditions sorted
// into groups, how a group stands in the panel, and which conditions the typed letters mean. No Unity types here (tests).
internal static class EditSearchRule
{
    // FM's names for the groups of its own console version of the page (personsearch.Conditions<name>FiltersAndCount)
    internal static readonly string[] Groups = { "Overview", "Personal", "Performance", "Career", "Stats" };
    // Its list on a PC has some 350 conditions and those groups name 195 of them (his log of 0.16): 153 stood under "Other", and 122
    // under "Stats". So five more, and each that was still left over (59 in his log of 0.17) where one would look for it. The words are
    // English ones: in another language what they would hold stays where FM has it, or under "Other"
    internal const string Contract = "Contract", Clauses = "Clauses and bonuses", Keepers = "Goalkeeping", Per90 = "Stats per 90", Attributes = "Attributes", Rest = "Other", General = "General", Coaching = "Coaching";
    private static readonly string[] Heads = { "Overview", "Personal", Contract, Clauses, "Performance", "Career", "Stats", Keepers, Per90, Coaching, Attributes, Rest };
    private static readonly string[] OfClauses = { "clause", "bonus", "extension", "percentage", "compensation", "relegation", "promotion", " fee" },
        OfContract = { "wage", "salary", "contract", "loan from", "part time", "release", "agent and", "player rights" },
        OfCoaching = { "coaching", "qualification", "formation", "playing style", "mentality", "pressing", "marking", "tactic", "training" },      // staff, when FM's headings can't be read
        OfKeepers = { "saves", "saved", "save ratio", "conceded", "shutout", "clean sheet", "prevented", "penalties faced" };
    private static readonly Dictionary<string, string> Home = new[]
    {
        ("Overview", "Job|Preferred Job|Employed|Club|On Shortlist|Current Ability|Potential Ability|Current Reputation|Home Reputation|World Reputation|Position|Morale|Player Style|Strongest Area of Game|Weakest Area of Game|Scouted|Knowledge|Days since scout reports created|Transfer Options|Is newgen"),
        ("Personal", "Age|Nationality|Gender|Personality|Media Handling Style|Languages Spoken|Based|Date Of Birth|Home-Grown Status|Work Permit Chance|Work Permit Required|WP Pts"),
        ("Performance", "Last 5 First-Team Games|Last 5 Games"),
        ("Career", "Division|Drafted Club|Last Club|International Caps|Starting Appearances|Youth Apps|Youth Goals|Cup Competitions Played In"),
        ("Stats", "Fouls Against|Fouls Made|Team Goals"),
        (Attributes, "Adaptability|Ambition|Consistency|Controversy|Dirtiness|Important Matches|Injury Proneness|Loyalty|Pressure|Professionalism|Sportsmanship|Temperament|Versatility"),
    }.SelectMany(g => g.Item2.Split('|').Select(n => (Name: n, Head: g.Item1))).ToDictionary(x => x.Name, x => x.Head, StringComparer.OrdinalIgnoreCase);

    internal sealed class Item { public string Name, Of; public int At; }       // Of: FM's name for it; At: its place in the list
    internal sealed class Block { public string Head; public List<Item> Items = new(); }

    // Every condition of FM's list once, each in the first group that names it; one that no group has stands under "Other", so none is lost
    // under: the heading each has in FM's list, said beside the name where two have the same. ticks: the attributes to tick at the top
    // of the page, by FM's own names for them.
    // tops: the heading at the top of each. FM's groups are those of its search for players and say little or nothing of the conditions
    // for staff: those stand in groups by FM's headings, as in its own menu, and what has no heading there under "General"
    internal static List<Block> Sort(IReadOnlyList<string> list, IReadOnlyList<IReadOnlyList<string>> groups, IReadOnlyList<string> under = null, IReadOnlyCollection<string> ticks = null, IReadOnlyList<string> tops = null)
    {
        bool own = tops != null && !Covers(list, groups) && tops.Count(t => !string.IsNullOrWhiteSpace(t)) * 2 >= list.Count;
        var order = own ? tops.Where(t => !string.IsNullOrWhiteSpace(t)).Prepend(General).Distinct().ToArray() : Heads;
        var of = new Dictionary<string, string>(); var seen = new Dictionary<string, int>();
        for (int g = Math.Min(groups.Count, Groups.Length) - 1; g >= 0; g--) foreach (string s in groups[g] ?? Array.Empty<string>()) of[s] = Groups[g];
        foreach (string s in list) if (!string.IsNullOrWhiteSpace(s)) seen[s] = seen.GetValueOrDefault(s) + 1;
        var blocks = order.ToDictionary(h => h, h => new Block { Head = h });
        for (int i = 0; i < list.Count; i++)
        {
            string name = list[i];
            if (string.IsNullOrWhiteSpace(name)) continue;
            string head = under != null && i < under.Count ? under[i] : "";
            bool twice = !string.IsNullOrWhiteSpace(head) && seen[name] > 1;
            string at = own ? string.IsNullOrWhiteSpace(tops[i]) ? General : tops[i] : Place(name, of.GetValueOrDefault(name), ticks);
            blocks[at].Items.Add(new Item { Name = twice ? $"{name} ({head})" : name, Of = name, At = i });
        }
        foreach (var b in blocks.Values) b.Items = b.Items.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return order.Select(h => blocks[h]).Where(b => b.Items.Count > 0).ToList();
    }

    private static string Place(string name, string fm, IReadOnlyCollection<string> ticks)
    {
        bool Has(string word) => name.Contains(word, StringComparison.OrdinalIgnoreCase);
        if (fm == null && ticks != null && ticks.Contains(name)) return Attributes;
        if (fm is null or "Stats" && Has(" per 90")) return Per90;
        if (fm is null or "Stats" && OfKeepers.Any(Has) && !Has("bonus")) return Keepers;
        if (fm is null or "Overview" or "Personal")
        {
            if (OfClauses.Any(Has)) return Clauses;
            if (OfContract.Any(Has)) return Contract;
        }
        return fm ?? Home.GetValueOrDefault(name) ?? (Has("opinion") ? "Overview" : OfCoaching.Any(Has) ? Coaching : Rest);
    }

    // FM's groups sort this list: two of them name some of it, and all of them together half of it
    internal static bool Covers(IReadOnlyList<string> list, IReadOnlyList<IReadOnlyList<string>> groups)
    {
        var lists = groups.Where(g => g != null).Select(g => new HashSet<string>(g)).ToList();
        return lists.Count(l => list.Any(l.Contains)) >= 2 && list.Count(s => lists.Any(l => l.Contains(s))) * 2 >= list.Count(s => !string.IsNullOrWhiteSpace(s));
    }

    // Worth showing in place of FM's own list: nine of ten have a name, or half of them when FM was asked for the others three times. The
    // rest are reached by a line that opens FM's own list, so none is lost. How they are sorted is no reason to leave them out: until
    // 0.47.2 it was, and staff had no panel
    internal static bool Enough(IReadOnlyList<string> list, bool asked) => list.Count > 0 && list.Count(s => !string.IsNullOrWhiteSpace(s)) * 10 >= list.Count * (asked ? 5 : 9);

    // ---- the panel: the groups at its left, one of them beside that in columns ----

    // The columns are all as wide, for every group: a line made once stays where it is and only says something else (a group opens
    // without anything being made or moved). A name longer than its column goes over two lines, and takes two places. Nothing scrolls:
    // the page scrolled away under the panel of 0.16 (owner 23 Dec 2026: "This can cause to scroll off the screen")
    internal const float Size = 14f, Pad = 8f, RailW = 214f, RailRow = 26f, Widest = 300f, Least = 200f, Beside = 40f, Gap = 6f;   // Beside: a line's edge, padding and tick
    internal const int Low = 8;                                  // lines a column has before a group takes a second one
    private static readonly (float RowH, float Text)[] Looks = { (26f, 14f), (24f, 14f), (22f, 13.5f), (20f, 12.5f) };

    internal readonly record struct Spot(int Col, int Row, int Tall);
    internal enum Stand { Under, Over, Across }                  // the button: hangs from it, stands on it, or lies over it and the whole page
    internal sealed record Shape(int Cols, int Rows, float ColW, float RowH, float Text, Stand At, float High)
    {
        internal float Wide => RailW + Cols * ColW + 3 * Pad;
    }

    // How many places a name takes: words don't break where the line ends, so a line of several holds less than its width
    internal static int Tall(float wide, float room)
    {
        int n = 1;
        while (wide > room * (n == 1 ? 1f : 0.05f + 0.85f * n)) n++;
        return n;
    }

    // Where the lines of one group stand: from top to bottom, then the next column, in as few rows as the columns allow. rows: the most
    // there are. Null where they are too many
    internal static List<Spot> Lay(IReadOnlyList<int> tall, int cols, int rows)
    {
        for (int r = Math.Min(rows, Low); r <= rows; r++)
        {
            var at = new List<Spot>(tall.Count);
            int c = 0, y = 0;
            foreach (int t in tall)
            {
                if (y + t > r) { c++; y = 0; }
                if (c >= cols || t > r) break;
                at.Add(new Spot(c, y, t)); y += t;
            }
            if (at.Count == tall.Count) return at;
        }
        return null;
    }

    internal static IReadOnlyList<int> Talls(IReadOnlyList<float> names, Shape s) => names.Select(w => Tall(w * s.Text / Size, s.ColW - Beside)).ToList();

    // names: how wide each name is in letters of Size, by group. below, above: the room under the button and over it. extra: lines beside the groups' own. The panel hangs from
    // the button if every group can stand there; else it stands on it; else it takes the page. Null: not even there (then FM's own list opens)
    internal static Shape Fit(IReadOnlyList<IReadOnlyList<float>> names, float pageW, float below, float above, float whole, int extra = 0)
    {
        float rail = (names.Count + extra) * RailRow + 2 * Pad, wide = pageW - RailW - 3 * Pad - 8f;
        foreach (var (stand, room) in new[] { (Stand.Under, below), (Stand.Over, above), (Stand.Across, whole) })
            foreach (var (rowH, text) in Looks)
            {
                int rows = (int)((room - 2 * Pad) / rowH);
                if (rows < 1 || rail > room) continue;
                if (stand == Stand.Under && rowH < 22f) continue;                 // over the button before small letters
                for (int cols = 1; wide / cols >= Least; cols++)
                {
                    var s = new Shape(cols, rows, MathF.Floor(Math.Min(Widest, wide / cols)), rowH, text, stand, 0f);
                    var at = names.Select(n => Lay(Talls(n, s), cols, rows)).ToList();
                    if (at.Any(l => l == null)) continue;
                    int most = at.Max(l => l.Count == 0 ? 0 : l.Max(p => p.Row + p.Tall));
                    return s with { Rows = most, High = Math.Max(rail, most * rowH + 2 * Pad) };
                }
            }
        return null;
    }

    // ---- the search box ----

    // What is typed for the figures everybody knows by their letters
    private static readonly Dictionary<string, string> Known = new() { ["xg"] = "expected goals", ["xa"] = "expected assists", ["npxg"] = "non penalty expected goals", ["ca"] = "current ability", ["pa"] = "potential ability", ["dob"] = "date of birth" };

    internal sealed class Entry { public Item Item; public string Group, Low; }

    internal static List<Entry> Index(IEnumerable<Block> blocks) => blocks.SelectMany(b => b.Items.Select(i => new Entry { Item = i, Group = b.Head, Low = Plain(i.Name) })).ToList();

    // small letters without accents or signs: "Non-Penalty xG" and "non penalty xg" are the same
    internal static string Plain(string s)
    {
        var o = new System.Text.StringBuilder(s.Length);
        foreach (char c in s.Normalize(System.Text.NormalizationForm.FormD))
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark || c is '\'' or '\u2019') continue;
            char l = char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ';
            if (l != ' ' || o.Length > 0 && o[^1] != ' ') o.Append(l);
        }
        return o.ToString().TrimEnd();
    }

    // The conditions that have every word that was typed: first those whose name begins with it, then those with a word that begins with
    // it, then those that have it anywhere. Of these the shorter name first: "Goals" before "Goals Conceded"
    internal static List<Entry> Find(IReadOnlyList<Entry> all, string typed)
    {
        string q = Plain(typed ?? "");
        if (q == "") return new();
        var ranks = Rank(all, q);
        string full = string.Join(' ', q.Split(' ').Select(w => Known.GetValueOrDefault(w, w)));
        if (full != q) ranks = Rank(all, full).Select(x => (x.E, x.How - 3)).Concat(ranks);
        return ranks.OrderBy(x => x.How).ThenBy(x => x.E.Low.Length).ThenBy(x => x.E.Low, StringComparer.Ordinal).Select(x => x.E).Distinct().ToList();
    }

    private static IEnumerable<(Entry E, int How)> Rank(IReadOnlyList<Entry> all, string q)
    {
        var words = q.Split(' ');
        foreach (var e in all)
        {
            if (e.Low.StartsWith(q, StringComparison.Ordinal)) { yield return (e, 0); continue; }
            int how = 1;
            foreach (string w in words)
            {
                int at = e.Low.IndexOf(w, StringComparison.Ordinal);
                if (at < 0) { how = -1; break; }
                if (at > 0 && !(" " + e.Low).Contains(" " + w, StringComparison.Ordinal)) how = 2;
            }
            if (how > 0) yield return (e, how);
        }
    }

    // Did the press do it: FM's list of what is set grew
    internal enum Came { Wait, Yes, No }
    internal static Came Added(int before, int now, float since) => now > before ? Came.Yes : since > 1.2f ? Came.No : Came.Wait;

    // ---- conditions without the attributes ----

    // The word before a condition, of FM's LogicalOperatorSelection: true is "And", false "Or". null: FM hasn't said
    internal static bool? And(double n, string s) => !double.IsNaN(n) ? n != 0 : s?.Trim().ToLowerInvariant() switch { "true" => true, "false" => false, _ => null };

    // "Where" stands before the first row that shows, and not the two words: FM has "And" there. said: what it last said of it, lit: its own switch. Not
    // said yet is no "Or": on 0.57.0 the words came back for a moment with every condition that was added, as all is asked again then
    internal static bool Where(bool? said, bool lit, float waited) => lit || (said ?? waited < 1f);

    // ---- a condition's name in its column: one line, or two in smaller letters, which is all a row of 40 has room for ----

    // What is said shorter where the whole name takes more, one after the other until it fits. Names of FM's in English; the whole one is in the tooltip
    private static readonly (string Of, string By)[] Shorter =
    {
        ("Assistant manager's opinion of this player's ", "Assistant manager: "), ("Assistant manager's opinion of ", "Assistant manager: "), ("Scout's opinion of this player's ", "Scout: "), ("Scout's opinion of ", "Scout: "),
        (" per 90 minutes", " per 90"), ("Clubs In Continental Competitions", "Continental Clubs"), ("Domestic Clubs in Higher Division", "Higher Division"), ("Minimum Fee", "Min. Fee"), ("One Year Extension", "1-Year Extension"),
        ("Seasonal Landmark", "Season"), ("Combined Goal And Assist", "Goal and Assist"), ("After Reaching", "After"), ("Assistant manager: ", "Assistant: "), ("Avoid Relegation Final Season", "Relegation Avoided"),
        ("Promoted Final Season", "Promoted"), (" Release Clause", " Release"), (" - Number Of Assists", ", Assists"), (" - Number Of Goals", ", Goals"), ("International", "Int."), (" - Expiry Date", ", Expiry"),
        (" After League Games", ", League Games"), ("Relegation Avoided", "Not Relegated"), ("Continental Clubs", "Continental"), ("Domestic Clubs", "Domestic"), ("Foreign Clubs", "Foreign"), ("Higher Division", "Higher Div."),
        ("League Games", "Games"), ("Not Relegated", "Stays Up"), ("best tactical role", "best role"),
    };
    // An amount's box and a name's column as the template has them (editsearch.py, columns), and what is left of the box for the words: less its outline,
    // FM's two buttons, the room before and after the words and the arrow (editsearch.uss), and one for the edges, which come to whole pixels.
    // At 16:9 there is no arrow. tests/test_editsearch.py holds them together
    internal const float AmountWide = 176f, AmountWideSlim = 128f, AmountRoom = 89f, AmountRoomSlim = 75f, AmountArrow = 20f, NameWide = 224f, NameWideSlim = 151f;

    // How much wider the boxes of a row's amounts get so that both are said whole ("£20,000 p/w"). a, b: how wide their words are (b 0: there is one);
    // free: what the row has left at its end, slack: what the name's column has beside the name. First what is free; then the arrows go, which only say
    // that a press opens a list; then the name's column gives way; what still doesn't fit gets smaller letters. had: how much wider the boxes of this
    // condition are already. They don't get narrower again while that fits, or the + would walk from under the mouse as it is pressed
    internal static (float A, float B, bool Arrow, float Name, float Size) Amounts(float a, float b, bool slim, float free, float slack, float hadA = 0f, float hadB = 0f)
    {
        float room = slim ? AmountRoomSlim : AmountRoom;
        float Lack(float need) => need > 0f ? Math.Max(0f, (float)Math.Ceiling(need + 2f - room)) : 0f;
        free = (float)Math.Floor(Math.Max(0f, free)); slack = (float)Math.Floor(Math.Max(0f, slack));
        float x = Lack(a), y = Lack(b); bool arrow = true;
        if (x + y > free && !slim) { arrow = false; room += AmountArrow; x = Lack(a); y = Lack(b); }
        float keepA = Math.Max(x, hadA), keepB = b > 0f ? Math.Max(y, hadB) : 0f;
        if (keepA + keepB <= free) return (keepA, keepB, arrow, 0f, 1f);
        if (x + y <= free + slack) return (x, y, arrow, Math.Max(0f, x + y - free), 1f);
        float size = 1f, have = free + slack;
        for (int i = 1; i <= 12 && x + y > have; i++) { size = 1f - 0.025f * i; x = Lack(a * size); y = Lack(b * size); }
        if (x + y > have) { float part = have / (x + y); x = (float)Math.Floor(x * part); y = (float)Math.Floor(y * part); }
        return (x, y, arrow, Math.Max(0f, x + y - free), size);
    }

    internal const float NameSize = 14f, NameSlim = 12f;         // of a name in one line, as the template has it (editsearch.py)

    // room: the column's width; wide: how wide words are in letters of the template's size. Size 0: that one
    internal static (string Text, float Size) Called(string name, float room, bool slim, Func<string, float> wide) => Called(name, room, slim, wide, Shorter);

    // An attribute in the narrow column beside its group. With two values ("Is Between") at 16:9 a long word alone has no room: then it is
    // cut with "…", and the whole name is at the mouse
    internal static (string Text, float Size) Attribute(string name, float room, bool slim, Func<string, float> wide)
    {
        var (text, size) = Called(name, room, slim, wide, StaffShorter);
        if (size > 0f) room *= (slim ? NameSlim : NameSize) / size;
        text = string.Join(" ", text.Split(' ').Select(w => { string cut = w; while (wide(cut) > room && w.Length > 3) { w = w[..^1]; cut = w + "…"; } return cut; }));
        while (text.LastIndexOf(' ') is > 0 and var last && Takes(text, room, wide) > 2) text = text[..last].TrimEnd('…') + "…";
        return (text, size);
    }
    private static readonly (string Of, string By)[] StaffShorter = { ("Working With ", "With "), ("Judging Player ", "Judging "), (" Management", " Mgmt."), ("With ", "") };

    private static (string Text, float Size) Called(string name, float room, bool slim, Func<string, float> wide, (string Of, string By)[] shorter)
    {
        float full = slim ? NameSlim : NameSize;
        var small = slim ? new[] { 12f, 11f } : new[] { 13f, 12f };
        string said = name;
        for (int i = -1; i < shorter.Length; i++)
        {
            if (i >= 0) { if (!said.Contains(shorter[i].Of)) continue; said = said.Replace(shorter[i].Of, shorter[i].By); }
            if (Takes(said, room, wide) == 1) return (said, 0f);
            foreach (float z in small) if (Takes(said, room * full / z, wide) <= 2) return (said, z == full ? 0f : z);
        }
        return (said, small[^1]);
    }

    // 99: a word alone is wider than that
    internal static int Takes(string text, float room, Func<string, float> wide)
    {
        int n = 1; string line = "";
        foreach (string word in text.Split(' '))
        {
            string with = line == "" ? word : line + " " + word;
            if (wide(with) <= room) { line = with; continue; }
            if (line == "" || wide(word) > room) return 99;
            n++; line = word;
        }
        return n;
    }

    // The rows of FM's combined list that stand under Conditions: all but the attributes, which have a list of their own. One with "Or"
    // before it stays, or nothing would show that the search has it. null: all of them
    internal static int[] Own(bool[] attribute, IReadOnlySet<int> or)
    {
        var show = new List<int>(attribute.Length);
        for (int i = 0; i < attribute.Length; i++) if (!attribute[i] || i > 0 && or.Contains(i)) show.Add(i);
        return show.Count == attribute.Length ? null : show.ToArray();
    }

    // An arrow moved a row past one that is left out, which nobody sees: its place among the rows that show, for the same press once
    // more. was and now: which of all the rows are left out. -1: what moved is seen, or something else changed
    internal static int Passed(bool[] was, bool[] now, bool up)
    {
        if (was == null || was.Length != now.Length) return -1;
        int i = 0;
        while (i < now.Length && was[i] == now[i]) i++;
        if (i + 1 >= now.Length || was[i] != up || was[i + 1] == up || now[i + 1] != up) return -1;      // up: the one left out stood before it
        for (int j = i + 2; j < now.Length; j++) if (was[j] != now[j]) return -1;
        int row = 0;
        for (int j = 0; j < i; j++) if (!now[j]) row++;
        return row;
    }

    // An attribute's row: the switch for its group, its name, how it is compared, "and" between two values, and the room between them. two:
    // one of them has two values ("Is Between"), null: FM's row as editsearch.py made it. At 21:9 there are 918 units for it, at 16:9 642
    internal static (float Switch, float Name, float How, float And, float Gap) GroupColumns(bool slim, bool? two) => slim
        ? two switch { true => (70f, 82f, 112f, 22f, 4f), false => (72f, 151f, 118f, 28f, 6f), _ => (0f, 151f, 118f, 28f, 6f) }
        : two switch { true => (88f, 154f, 164f, 36f, 10f), false => (88f, 205f, 164f, 36f, 10f), _ => (0f, 224f, 164f, 36f, 10f) };

    // FM's "Conditions (3)" with another number, in any language
    internal static string Counted(string words, int n)
    {
        if (string.IsNullOrEmpty(words)) return words;
        int to = words.Length;
        while (to > 0 && !char.IsDigit(words[to - 1])) to--;
        int from = to;
        while (from > 0 && char.IsDigit(words[from - 1])) from--;
        return from == to ? words : words[..from] + n + words[to..];
    }

    // ---- the positions ----

    // FM's pitch (FMTacticsPanel, 27.2.1) keeps what was pressed in a memory of its own. A press adds to that, and all of it is
    // written to the search. The other way round nothing happens: after "Clear all" the pitch is dark and its memory is not, and the
    // next press brings every old position back. A search that was opened or loaded with positions in it has the opposite: the first
    // press writes that one alone. Here is what the memory must be, by what the search says; null: leave it.
    internal sealed class Memory
    {
        internal const float Answer = 0.6f;                      // for a press to reach the search
        private ulong _agreed, _panel;
        private float _since = -1f;
        private bool _said;

        // any: the search says that every position will do, which is FM's word for "none picked"
        internal ulong? Settle(ulong rule, ulong panel, float now, bool any = false)
        {
            if (rule != 0 || any) _said = true;
            if (rule == panel) { _agreed = _panel = panel; _since = -1f; return null; }
            if (!_said) return null;                             // no position yet, or FM's answer can't be read: then nothing is dropped
            if (panel != _agreed)                                // a press the search hasn't answered
            {
                if (panel != _panel || _since < 0) { _panel = panel; _since = now; }
                if (now - _since < Answer) return null;
            }
            _agreed = _panel = rule; _since = -1f;
            return rule;
        }
    }

    // FM's bits for positions (PlayingDataFlags.PositionMask), in the order FM names them
    private static readonly (string Name, int R, int L, int C)[] Lines =
        { ("GK", 0, 0, 1), ("D", 4, 8, 16), ("WB", 32, 64, 0), ("DM", 0, 0, 128), ("M", 256, 512, 1024), ("AM", 2048, 4096, 8192), ("ST", 32768, 65536, 16384) };

    internal const int OnPitch = 1 | 4 | 8 | 16 | 32 | 64 | 128 | 256 | 512 | 1024 | 2048 | 4096 | 8192 | 16384 | 32768 | 65536;

    // A search with no position in it has all of them set (65535 in his log of 0.16), not none. Read as picks, the first press took that
    // one off and left the thirteen others: with nothing picked a press picks that one alone, as FM's own pitch does
    private const int Whole = OnPitch & ~(32768 | 65536);        // the strikers at the sides have no place on FM's pitch
    internal static bool Any(int mask) => (mask & Whole) is 0 or Whole;

    // "D (LC), WB (RL), DM", as on a player, in place of "Defender (Left, Centre), Wing-Back (Right, Left), Defensive Midfielder"
    internal static string Short(int mask)
    {
        var said = new List<string>();
        foreach (var (name, r, l, c) in Lines)
        {
            string sides = ((mask & r) != 0 ? "R" : "") + ((mask & l) != 0 ? "L" : "") + ((mask & c) != 0 ? "C" : "");
            if (sides != "") said.Add(name is "GK" or "DM" ? name : $"{name} ({sides})");
        }
        return string.Join(", ", said);
    }

    internal static string Picked(int n) => n == 0 ? "Any" : $"{n} picked";
}
