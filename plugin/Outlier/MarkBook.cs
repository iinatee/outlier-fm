using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Outlier;

// 0.12: what is in the bookmarks of the page list, and in which order (Marks.cs draws it). The owner, 23 Dec: collapsible
// categories, "initially sorted automatically, but able to be customised", and any screen of the game as a bookmark.
//  * A bookmark of FM's (one of the 32 of its own panel) is known by the number of its page. FM keeps which of them are
//    chosen; here is only where each one stands. One FM no longer shows keeps its place, so it comes back to it.
//  * A page he bookmarked himself ("p1", "p2"...) is kept here whole: the page, and what it was opened for.
//  * A category remembers which kinds of page start out in it, also under another name; whoever takes a deleted one's
//    bookmarks takes those too.
// No game types, so the tests can run it.
internal sealed class MarkBook
{
    internal const string Head = "outlier bookmarks 1";
    internal const int Season = 0, Team = 1, Transfers = 2, Club = 3, Custom = 4;
    private static readonly string[] Names = { "Season", "Team", "Transfers", "Club", "Custom" };
    internal const int LongestName = 40;

    internal sealed class Group
    {
        public string Name; public bool Shut;
        public readonly List<int> Kinds = new();
        public readonly List<string> Marks = new();
    }

    // What a page was opened for. Kind: 'm' one of ours, by name (our club, whichever it is by then), 'r' a record of the game
    // ("kind:index:unique number", the last one empty while the game hasn't said it), 'i' 'u' 'b' 'f' 's' a plain value.
    internal readonly record struct Arg(string Name, char Kind, string Value)
    {
        public (int Kind, int Index, string Unique) Record
        {
            get
            {
                var p = (Value ?? "").Split(':');
                return Kind == 'r' && p.Length == 3 && int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int k) && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? (k, i, p[2]) : (-1, -1, "");
            }
        }
        public bool Same(Arg o) => Name.Equals(o.Name, StringComparison.OrdinalIgnoreCase) && Kind == o.Kind && (Kind == 'r' ? (Record.Kind, Record.Index) == (o.Record.Kind, o.Record.Index) : Value == o.Value);
    }

    internal sealed class Page
    {
        public string Id = "", Title = "", Guid = "", Career = ""; public uint Uid;
        public string Lacks;                                        // not in the file: what it was kept without (Check), null: nothing
        public readonly List<Arg> Args = new();
        public bool OfOne => Args.Any(a => a.Kind == 'r');          // about one club, player...: only in the career it was made in
        public bool Same(Page o) => Uid == o.Uid && Args.Count == o.Args.Count && Args.All(a => o.Args.Any(a.Same)) && (!OfOne || CareerName.Same(Career, o.Career));
        // Whether it shows in this career: one of ours does in every one, and so does one kept before the game had said which career it was
        public bool In(string career) => !OfOne || Career == "" || career != "" && CareerName.Same(Career, career);
    }

    // One row of the list: a category (Mark null) or a bookmark in it. Count: the bookmarks of the category that show.
    internal readonly record struct Row(int Group, string Mark, int Count);

    internal readonly List<Group> Groups = new();
    internal readonly Dictionary<string, Page> Pages = new();
    internal string Trying = "";       // a page of his that was being opened: still here at the next start, FM closed on it

    // ---- where FM's bookmarks start out ----------------------------------------------------------------------------------------

    // by the page's number (PanelID); the main tab FM files it under decides for one that isn't here (GroupOfTab)
    private static readonly Dictionary<uint, int> Kinds = new()
    {
        [3199626752] = Season, [837367296] = Season, [3574631936] = Season, [3954349056] = Season, [1208069888] = Season, [3720559105] = Season, [3720559107] = Season, [2001025792] = Season, [3720559118] = Season,
        [1381513472] = Team, [4045698048] = Team, [2384599296] = Team, [305880064] = Team, [2263778048] = Team, [1504632576] = Team, [761096192] = Team, [1407063808] = Team, [1331635968] = Team,
        [3173313024] = Transfers, [1361953024] = Transfers, [811968000] = Transfers, [3400157696] = Transfers, [3689735168] = Transfers, [1786106624] = Transfers, [3638344704] = Transfers, [3849794560] = Transfers,
        [3291442688] = Transfers, [2703606784] = Transfers, [221703168] = Transfers, [3145537024] = Transfers, [4253857792] = Transfers, [2286250752] = Transfers, [3254644224] = Transfers, [300058171] = Transfers,
        [3146487296] = Club, [1204137728] = Club, [3128627712] = Club, [5585921] = Club, [3247718912] = Club, [3932303360] = Club,
    };

    internal static int GroupOfTab(string guid) => guid switch
    {
        "2d1049f4571df444eb050b39a5b8aaec" => Season,                                                              // Portal
        "17dc969bb3a64ee478862f101adb1a48" or "a69d2d19d0ea8054b82d191ecfea01be" or "ceb0e5333c8c69c448f04279129fdb38" => Team,   // Squad, Tactics, Training
        "fba8a55c175acc34d9b0eb9ea1eb6671" => Transfers,                                                           // Recruitment
        _ => Club,
    };

    // 0.19.1 (owner 23 Dec 22:34: "I don't want bookmarks of screens that are already available on the left hand side."): the page each row of
    // the list above opens (navigation.py). A bookmark of one of them doesn't show and can't be made; the file keeps it where it stood.
    private static readonly HashSet<uint> Listed_ = new()
    {
        989379584, 3199626752, 837367296, 3574631936, 3720559105,           // Home, Messages, Fixtures (Fixture Schedule), Competitions, News
        1381513472, 195478016, 305880064, 2384599296, 4045698048,           // Squad (First Team), Tactics, Training, Data Hub, Youth Setup
        445212160, 3173313024, 3689735168, 1361953024,                      // Scouting, Player Database, Squad Planner, Deals (Transfer Activity)
        3706171392, 5585921, 1204137728, 2078922496,                        // Club, Finances, Staff, Career (My Profile)
    };
    internal static bool Listed(uint uid) => Listed_.Contains(uid);
    // A page of his own is the row's too, unless it is about somebody else, or stands on a tab further in
    internal static bool Listed(Page p) => Listed(p.Uid) && !p.OfOne && !p.Args.Any(a => Tab(a.Name) && a.Kind is 'i' or 'u' && a.Value != "0" && !a.Name.Equals("calendartab", StringComparison.OrdinalIgnoreCase));

    internal static string Of(uint uid) => uid.ToString(CultureInfo.InvariantCulture);
    internal static bool Own(string mark) => mark != null && mark.StartsWith('p');

    // Every bookmark FM shows that has no place yet goes to the end of its category. True: something changed.
    internal bool Sort(IEnumerable<(uint Uid, string Tab)> fm)
    {
        bool any = false;
        foreach (var (uid, tab) in fm)
        {
            string id = Of(uid);
            if (Groups.Any(g => g.Marks.Contains(id))) continue;
            Groups[For(Kinds.TryGetValue(uid, out int k) ? k : GroupOfTab(tab))].Marks.Add(id);
            any = true;
        }
        return any;
    }

    // the category such pages go to; made in its usual place the first time one is needed
    private int For(int kind)
    {
        int at = Groups.FindIndex(g => g.Kinds.Contains(kind));
        if (at >= 0) return at;
        at = kind == Custom ? -1 : Groups.FindIndex(g => g.Kinds.Count > 0 && g.Kinds.Min() > kind && !g.Kinds.Contains(Custom));
        var n = new Group { Name = Free(Names[kind]) }; n.Kinds.Add(kind);
        if (kind == Custom) at = 0;       // the ones he made himself stand first
        else if (at < 0) at = Groups.Count;
        Groups.Insert(at, n);
        return at;
    }

    private string Free(string name)
    {
        string n = name;
        for (int i = 2; Groups.Any(g => g.Name.Equals(n, StringComparison.CurrentCultureIgnoreCase)); i++) n = name + " " + i;
        return n;
    }

    // ---- what shows ------------------------------------------------------------------------------------------------------------

    // there: whether a bookmark shows now (FM has it chosen; his own page is of this career). A category whose bookmarks all
    // wait elsewhere is left out; one with none at all stays, to put some in.
    internal List<Row> Rows(Func<string, bool> there)
    {
        var o = new List<Row>();
        for (int g = 0; g < Groups.Count; g++)
        {
            var on = Groups[g].Marks.Where(there).ToList();
            if (on.Count == 0 && Groups[g].Marks.Count > 0) continue;
            o.Add(new Row(g, null, on.Count));
            if (!Groups[g].Shut) foreach (var m in on) o.Add(new Row(g, m, 0));
        }
        return o;
    }

    // ---- what he changes -------------------------------------------------------------------------------------------------------

    internal static string Clean(string s)
    {
        s = new string((s ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return s.Length <= LongestName ? s : s[..LongestName].TrimEnd();
    }

    internal bool Fold(int g) { Groups[g].Shut = !Groups[g].Shut; return Groups[g].Shut; }

    internal int Add(string name, int after = -1)
    {
        int at = after >= 0 && after < Groups.Count ? after + 1 : 0;
        Groups.Insert(at, new Group { Name = Free(Clean(name)) });
        return at;
    }

    internal bool Rename(int g, string name)
    {
        name = Clean(name);
        if (name == "" || name == Groups[g].Name) return false;
        Groups[g].Name = name;
        return true;
    }

    // Its bookmarks go to the category above it (the one below, for the first). The last category stays.
    internal bool Delete(int g)
    {
        if (Groups.Count < 2) return false;
        var from = Groups[g]; var to = Groups[g > 0 ? g - 1 : 1];
        if (g > 0) to.Marks.AddRange(from.Marks); else to.Marks.InsertRange(0, from.Marks);
        to.Kinds.AddRange(from.Kinds);
        Groups.RemoveAt(g);
        return true;
    }

    // Past the next category that shows, up (-1) or down (1). The place it has then, or -1: there is none that way.
    internal int Move(int g, int way, Func<string, bool> there)
    {
        var shown = Rows(there).Where(r => r.Mark == null).Select(r => r.Group).ToList();
        int i = shown.IndexOf(g) + way;
        if (i < 0 || i >= shown.Count) return -1;
        var x = Groups[g]; int to = shown[i];
        Groups.RemoveAt(g); Groups.Insert(to, x);
        return to;
    }

    // Into category g, before another bookmark of it (null: at the end)
    internal bool Put(string mark, int g, string before = null)
    {
        int old = Groups.FindIndex(x => x.Marks.Contains(mark));
        if (old < 0 || mark == before) return false;
        var list = Groups[g].Marks; int was = Groups[old].Marks.IndexOf(mark);
        Groups[old].Marks.RemoveAt(was);
        int at = before == null ? list.Count : list.IndexOf(before);
        if (at < 0) at = list.Count;
        list.Insert(at, mark);
        return old != g || at != was;
    }

    // The bookmark to light as a page begins, before FM says what the page is about. lit: the one that is ("": none). uid: the page's
    // number; whole: that is all there is to it. own: the number of a page of his own, 0 for FM's
    internal static string Guess(string lit, uint uid, bool whole, Func<string, bool> there, Func<string, uint> own)
    {
        string fm = Of(uid);
        if (!string.IsNullOrEmpty(lit) && (lit == fm || own(lit) == uid)) return lit;      // the same page, maybe of another club: seen in a moment
        return whole && there(fm) ? fm : "";
    }

    // No bookmark was found for the page: how long until it is looked at again, 0 for no more. looks: so far; read: FM said what it is about;
    // pressed: it was opened by a bookmark, so there is one
    internal static float Again(int looks, bool read, bool pressed) => looks == 1 ? 0.15f : looks == 2 && (!read || pressed) ? 0.45f : 0f;

    internal Page Find(Page like) => Pages.Values.FirstOrDefault(p => p.Same(like));

    // A page of his own, to the end of category g (-1: the one for his own pages). One of the same page that can't be opened for want
    // of what it was about is mended by it, where it stands.
    internal string Keep(Page p, int g)
    {
        if (Pages.Values.FirstOrDefault(x => x.Lacks != null && x.Uid == p.Uid) is { } old)
        {
            p.Id = old.Id; p.Title = Clean(p.Title); Pages[p.Id] = p;
            if (g >= 0 && g < Groups.Count && !Groups[g].Marks.Contains(p.Id)) Put(p.Id, g);
            return p.Id;
        }
        int n = 1;
        while (Pages.ContainsKey("p" + n) || Groups.Any(x => x.Marks.Contains("p" + n))) n++;
        p.Id = "p" + n; p.Title = Clean(p.Title);
        Pages[p.Id] = p;
        Groups[g >= 0 && g < Groups.Count ? g : For(Custom)].Marks.Add(p.Id);
        return p.Id;
    }

    internal bool Remove(string mark)
    {
        if (!Pages.Remove(mark ?? "")) return false;
        foreach (var g in Groups) g.Marks.Remove(mark);
        // the category made for his own pages goes with the last of them, unless he made it his own
        if (Groups.Count > 1) Groups.RemoveAll(g => g.Marks.Count == 0 && g.Kinds.Count == 1 && g.Kinds[0] == Custom && g.Name == Names[Custom]);
        return true;
    }

    // ---- a page as a bookmark ----------------------------------------------------------------------------------------------------

    // What was found under one name of the page. Live: there, but it only means something while the game runs (a tactic, an offer).
    internal enum State { Absent, Nothing, Live, Kept }
    internal readonly record struct Got(State State, char Kind = ' ', string Value = "");
    internal sealed record Taken(List<Arg> Args, string Why, string Said);       // Why "": all it needs is here. Said: for the log

    // 0.13: a page is kept with all it needs or not at all. 0.12 kept a club's page without its club, and FM then opened the page of
    // no club: empty (owner, 23 Dec 04:45). What FM can do without is left out where the page has nothing there or it can't be kept.
    internal static Taken Take(PageTable.Need[] needs, Func<string, Got> on)
    {
        var args = new List<Arg>(); string why = ""; var said = new List<string>();
        foreach (var n in needs)
        {
            var g = on(n.Name);
            said.Add(n.Name + "=" + g.State switch { State.Kept => g.Kind + g.Value, State.Nothing => "nothing", State.Live => "can't be kept", _ => "not there" });
            if (g.State == State.Kept) args.Add(new(n.Name, g.Kind, g.Value));
            else if (n.Must && why == "") why = g.State == State.Live ? "FM can't open this from a bookmark" : Word(n.Name) is { } w ? "Couldn't read which " + w : "Couldn't read all of this page";
        }
        return new(args, why, string.Join(" ", said));
    }

    // What a page is about: "club", "player"; "": nothing in particular
    internal static string About(Page p) => p.Args.Where(a => a.Kind == 'r').Select(a => Word(a.Name)).FirstOrDefault(w => w != null) ?? "";
    internal static string Word(string need) => need.ToLowerInvariant() switch
    {
        "club" or "teamcontainer" or "buyingclub" => "club", "team" or "nationalteam" or "ntcontainer" => "team", "comp" => "competition", "player" or "selectedplayer" => "player",
        "person" => "person", "human" or "manager" => "manager", "nation" => "nation", "continent" => "continent", _ => null,
    };

    // What a kept page can't be opened without and doesn't have; null: it has it all
    internal static string Lacks(Page p, PageTable.Need[] needs)
    {
        foreach (var n in needs ?? Array.Empty<PageTable.Need>())
            if (n.Must && !p.Args.Any(a => a.Name.Equals(n.Name, StringComparison.OrdinalIgnoreCase))) return n.Name;
        return null;
    }
    internal static string Without(string need) => Word(need) is { } w ? "Saved without its " + w : "Saved without all it needs";
    internal void Check(Func<uint, PageTable.Need[]> needs) { foreach (var p in Pages.Values) p.Lacks = Lacks(p, needs(p.Uid)); }

    // What isn't on the page's own list of what it needs is kept only where it says which tab is open
    internal static bool Tab(string name) => (name ?? "").ToLowerInvariant().Contains("tab");

    // FM's words for a page are "AFC Ajax: Overview". On a page of our own the club's name says nothing; one word alone ("Overview")
    // says too little beside other bookmarks, so the name of the page it is a tab of stands before it.
    internal static string Title(string words, bool ours, string main)
    {
        words = Clean(words is { Length: > LongestName } && words.IndexOf(": ", StringComparison.Ordinal) is > 0 and var cut && words.Length - cut <= 20 ? words[..Math.Max(1, LongestName - 1 - (words.Length - cut))].TrimEnd() + "\u2026" + words[cut..] : words);
        if (!ours) return words;
        int at = words.IndexOf(": ", StringComparison.Ordinal);
        string page = at > 0 ? words[(at + 2)..].Trim() : words;
        main = Clean(main);
        if (page == "") return main != "" ? main : words;
        return main == "" || page.Contains(' ') || page.Equals(main, StringComparison.CurrentCultureIgnoreCase) ? page : Clean(main + ": " + page);
    }

    // "Champions League: Player Stats" where it doesn't fit: who it is about is cut, never which page, "Champions L\u2026: Player Stats"
    internal static string Fit(string words, Func<string, bool> fits)
    {
        int at = words.IndexOf(": ", StringComparison.Ordinal);
        if (at < 5 || fits(words)) return words;
        for (int n = at - 1; n >= 4; n--) if (fits(words[..n].TrimEnd() + "\u2026" + words[at..])) return words[..n].TrimEnd() + "\u2026" + words[at..];
        return words;
    }

    // ---- where a dragged one lands ----------------------------------------------------------------------------------------------

    internal const float GroupH = 22f, MarkH = 20f, Gap = 3f;

    internal static float Top(IReadOnlyList<Row> rows, int at)
    {
        float y = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Mark == null && i > 0) y += Gap;
            if (i == at) return y;
            y += rows[i].Mark == null ? GroupH : MarkH;
        }
        return y;
    }

    // y: down the rows. Group: where it goes; Before: which bookmark it comes before (null: last); Line: how far down the mark for
    // it is drawn, -1 for a shut category (it goes in at the end, the category itself is lit)
    internal (int Group, string Before, float Line) Spot(IReadOnlyList<Row> rows, float y)
    {
        if (rows.Count == 0) return (-1, null, -1f);
        int i = 0; float top = 0;
        for (; i < rows.Count - 1; i++) { top = Top(rows, i); if (y < Top(rows, i + 1) - (rows[i + 1].Mark == null ? Gap : 0)) break; }
        top = Top(rows, i);
        var r = rows[i];
        if (r.Mark == null)
        {
            if (Groups[r.Group].Shut) return (r.Group, null, -1f);
            return (r.Group, i + 1 < rows.Count ? rows[i + 1].Mark : null, top + GroupH);
        }
        if (y < top + MarkH / 2) return (r.Group, r.Mark, top);
        return (r.Group, i + 1 < rows.Count && rows[i + 1].Mark != null ? rows[i + 1].Mark : null, top + MarkH);
    }

    // ---- the file --------------------------------------------------------------------------------------------------------------

    private static string Esc(string s) => (s ?? "").Replace("%", "%25").Replace("\t", "%09").Replace("\n", "%0A").Replace("\r", "%0D").Replace("|", "%7C").Replace("=", "%3D");
    private static string Un(string s) => Uri.UnescapeDataString(s);

    internal string Write()
    {
        var o = new StringBuilder(Head).Append('\n');
        foreach (var g in Groups) o.Append("category\t").Append(Esc(g.Name)).Append('\t').Append(g.Shut ? "shut" : "open").Append('\t').Append(string.Join(",", g.Kinds)).Append('\t').Append(string.Join(",", g.Marks)).Append('\n');
        foreach (var p in Pages.Values)
            o.Append("page\t").Append(p.Id).Append('\t').Append(Of(p.Uid)).Append('\t').Append(Esc(p.Guid)).Append('\t').Append(Esc(p.Title)).Append('\t').Append(Esc(p.Career)).Append('\t')
             .Append(string.Join("|", p.Args.Select(a => Esc(a.Name) + "=" + a.Kind + Esc(a.Value)))).Append('\n');
        if (Trying != "") o.Append("trying\t").Append(Trying).Append('\n');
        return o.ToString();
    }

    // bad: lines that could not be read. A file of something else: null.
    internal static MarkBook Read(string text, out int bad)
    {
        bad = 0;
        var lines = (text ?? "").Replace("\r", "").TrimStart('\uFEFF').Split('\n');
        if (lines[0].Trim() != Head) return null;
        var b = new MarkBook(); var seen = new HashSet<string>();
        foreach (var line in lines.Skip(1))
        {
            if (line.Trim() == "") continue;
            var f = line.Split('\t');
            if (f[0] == "category" && f.Length == 5)
            {
                var g = new Group { Name = Clean(Un(f[1])), Shut = f[2] == "shut" };
                if (g.Name == "") { bad++; continue; }
                foreach (var k in f[3].Split(',')) if (int.TryParse(k, out int n) && n >= 0 && n < Names.Length && !g.Kinds.Contains(n) && !b.Groups.Any(x => x.Kinds.Contains(n))) g.Kinds.Add(n);
                foreach (var m in f[4].Split(',')) if (m != "" && seen.Add(m)) g.Marks.Add(m);
                b.Groups.Add(g);
            }
            else if (f[0] == "page" && f.Length == 7 && Own(f[1]) && uint.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out uint uid) && !b.Pages.ContainsKey(f[1]))
            {
                var p = new Page { Id = f[1], Uid = uid, Guid = Un(f[3]), Title = Clean(Un(f[4])), Career = Un(f[5]) };
                bool fine = true;
                foreach (var a in f[6].Split('|'))
                {
                    if (a == "") continue;
                    int e = a.IndexOf('=');
                    if (e < 1 || e + 1 >= a.Length || "mriubfs".IndexOf(a[e + 1]) < 0) { fine = false; break; }
                    p.Args.Add(new Arg(Un(a[..e]), a[e + 1], Un(a[(e + 2)..])));
                }
                if (fine) b.Pages[p.Id] = p; else bad++;
            }
            else if (f[0] == "trying" && f.Length == 2) b.Trying = f[1];
            else bad++;
        }
        foreach (var g in b.Groups) g.Marks.RemoveAll(m => Own(m) && !b.Pages.ContainsKey(m));
        foreach (var p in b.Pages.Keys.Where(id => !b.Groups.Any(g => g.Marks.Contains(id))).ToList()) b.Groups[b.For(Custom)].Marks.Add(p);
        if (!b.Pages.ContainsKey(b.Trying)) b.Trying = "";
        return b;
    }
}

// Which career something kept beside FM's saves belongs to: bookmarks, the players turned down on Find Players. FM gives the DAY a career was made and nothing that is its alone, so two made on
// one day were one and the same (the owner's Arsenal and Liverpool, both of 29/10/2026). As the kept statistics do it (BookRule.Whose): the day it was made, the day its game began, and the first
// club its manager had, which a new job doesn't change: "29/10/2026|17-8-2026|Arsenal|24:12". The last part is that club's number in the game: a new name for the club, or another language, leaves it be.
// To 0.58.1 it was the day alone, and it still is where FM doesn't say who was first. Such a one is every career's of its day: nobody can say whose it was, and none is to go missing.
internal static class CareerName
{
    internal readonly record struct Job(string Club, string No, int From);      // No: the team's number; From: the day it began, 0 if FM doesn't say

    internal static string Of(string day, string start, IEnumerable<Job> jobs)
    {
        day = Part(day); if (day == "") return "";
        var l = jobs.OrderBy(j => j.From).ThenBy(j => j.Club, StringComparer.Ordinal).ToList();
        if (l.Count == 0 || l.Count > 1 && l.Any(j => j.From <= 0) || Part(l[0].Club) == "") return day;
        return $"{day}|{string.Join("-", System.Text.RegularExpressions.Regex.Matches(start ?? "", "[0-9]+"))}|{Part(l[0].Club)}|{Part(l[0].No)}";      // "England - 17/8/2026": the nation's name goes by the language
    }

    internal static bool Same(string a, string b)
    {
        if (a == b) return true;
        var x = (a ?? "").Split('|'); var y = (b ?? "").Split('|');
        if (x[0] != y[0]) return false;
        if (x.Length < 4 || y.Length < 4) return true;
        if (x[1] != "" && y[1] != "" && x[1] != y[1]) return false;
        return x[3] != "" && x[3] == y[3] || x[2].Equals(y[2], StringComparison.OrdinalIgnoreCase);
    }

    private static string Part(string s) => (s ?? "").Replace('|', ' ').Replace('\t', ' ').Replace('\n', ' ').Trim();
}
