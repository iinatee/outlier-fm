using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The in-game editor's panel (the owner 1 Jan 2027, on 0.57.0: "Tabs were fine, just make them nicer to use. Have a similar menu/panel selection as the data hub
// team analysis?", then "Build it as drawn": Fm Skin/screens/ingame-editor/v3). What stands in it: every section of the page by group, a count beside each list, and for a
// club's kits a group for each kit with its parts. No Unity or FM types here (tests: EditorTests.cs; pictures: tools/club-preview). EditorPage reads and acts.

// One of FM's sections (or a section in one)
internal sealed class EdSection
{
    public string Name = ""; public object Ref;
    public int Lines = -1;                                       // how many lines its list has; -1: it is no list, or FM hasn't said
    public readonly List<string> Parts = new();                  // a kit's: shirt, text, icon, shorts, socks
    public readonly List<EdSection> In = new(), Beside = new();  // behind FM's second row of buttons; behind its third (a club's finances and transfer clauses)
}

// One thing to press: a section, or several that belong together, or one part of a kit
internal sealed class EdChoice { public string Key = "", Name = ""; public int Count = -1, Part = -1; public readonly List<EdSection> Shows = new(); }
internal sealed class EdGroup { public string Name = ""; public readonly List<EdChoice> All = new(); }

internal enum EdHeld { It, Another, Nothing, Unknown }
internal enum EdKeep { Fine, Back, Follow, Leave }

internal static class EditorPlan
{
    internal const float H = 112, Rows = 3, RowH = 25, Top = 32, PadX = 18, Col = 12;
    internal const int Together = 5;                             // as many cards as ingameeditor.py has places for

    private static bool Says(string name, params string[] words) => words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
    // Figures that are read side by side
    internal static bool Figures(string name) => Says(name, "attribute", "position", "ability", "staff roles");

    // The sections that are open to a press, in FM's order, each with the one it stands in
    private static IEnumerable<(EdSection Of, EdSection In)> Leaves(IEnumerable<EdSection> all) { foreach (var s in all) if (s.In.Count == 0) yield return (s, null); else foreach (var k in s.In) yield return (k, s); }

    // kits: each section is a kit
    internal static List<EdGroup> Groups(List<EdSection> all, bool kits)
    {
        var o = new List<EdGroup>(); int n = 0; EdGroup Of(string name) { var g = o.Find(x => x.Name == name); if (g == null) o.Add(g = new() { Name = name }); return g; }
        EdChoice Add(EdGroup g, string name, int count, int part, params EdSection[] shows) { var c = new EdChoice { Key = "s" + n++, Name = name, Count = count, Part = part }; c.Shows.AddRange(shows); g.All.Add(c); return c; }
        if (kits)
        {
            foreach (var k in all) { var g = new EdGroup { Name = k.Name }; o.Add(g); if (k.Parts.Count == 0) Add(g, "All Parts", k.Lines, -1, k); for (int i = 0; i < k.Parts.Count; i++) Add(g, k.Parts[i] == "" ? $"Part {i + 1}" : k.Parts[i], -1, i, k); }
            return o;
        }
        var leaves = Leaves(all).ToList(); var figures = leaves.Where(l => l.Of.Beside.Count == 0 && Figures(l.Of.Name)).Select(l => l.Of).ToList(); if (figures.Count > Together) figures = figures.Take(Together).ToList();
        if (figures.Count > 0) Add(Of("Attributes"), figures.Count == 1 ? figures[0].Name : "All Attributes", -1, -1, figures.ToArray());
        bool person = leaves.Any(l => Says(l.Of.Name, "favourite", "disliked")), club = leaves.Any(l => l.Of.Beside.Count > 0); string home = person ? "Personal" : club ? "Club" : figures.Count > 0 ? "Other" : "Sections";
        foreach (var (s, _) in leaves)
        {
            if (figures.Contains(s)) continue;
            if (s.Beside.Count > 0) { var g = Of(s.Name); foreach (var b in s.Beside) Add(g, b.Name, b.Lines, -1, b); continue; }
            Add(Of(Says(s.Name, "relationship", "affiliat") ? "Relations" : Says(s.Name, "favourite", "disliked") ? "Likes and dislikes" : Says(s.Name, "fitness", "injur", "ban") ? "Condition" : Says(s.Name, "trait", "trained") ? "Career" : home), s.Name, s.Lines, -1, s);
        }
        // what a person or a club is comes first, then the groups in FM's order; whom it is tied to last
        int Place(EdGroup g) => g.Name == "Attributes" ? 0 : g.Name == home && home != "Other" ? 1 : g.Name is "Relations" ? 3 : 2;
        return o.Select((g, i) => (g, i)).OrderBy(x => Place(x.g)).ThenBy(x => x.i).Select(x => x.g).ToList();
    }

    // Which of FM's places for sections is the open one: the one that shows best (EditorPage.Seen, at least so well), of those that show alike the one we have, then one in the page FM
    // announced, then the last, which lies on top. None: -1
    internal static int Open(List<(int Seen, bool InPage, bool Ours)> all, int least)
    {
        int at = -1; for (int i = 0; i < all.Count; i++) { var x = all[i]; if (x.Seen >= Math.Max(1, least) && (at < 0 || (x.Seen, x.Ours, x.InPage).CompareTo((all[at].Seen, all[at].Ours, all[at].InPage)) >= 0)) at = i; } return at;
    }

    // FM holds another section than the one chosen, or none: the chosen one goes back six times, then the panel follows FM. What can't be told is left alone: 0.58.1 took the panel away over it
    internal static EdKeep Keep(EdHeld held, int again) => held switch
    {
        EdHeld.It => EdKeep.Fine, EdHeld.Another => again < 6 ? EdKeep.Back : EdKeep.Follow, EdHeld.Nothing => again < 6 ? EdKeep.Back : EdKeep.Leave, _ => EdKeep.Leave
    };

    internal static EdChoice Find(List<EdGroup> all, string key) => all.SelectMany(g => g.All).FirstOrDefault(c => c.Key == key);
    internal static int Choices(List<EdGroup> all) => all.Sum(g => g.All.Count);
    // The choice that says the same after FM has said its sections anew: the one in the same group with the same name
    internal static EdChoice Again(List<EdGroup> was, List<EdGroup> now, string key)
    {
        foreach (var g in was) foreach (var c in g.All) if (c.Key == key) { var h = now.Find(x => x.Name == g.Name); return h == null ? null : h.All.Find(x => x.Name == c.Name && x.Part == c.Part) ?? (c.Part >= 0 && h.All.Count > 0 ? h.All[Math.Min(c.Part, h.All.Count - 1)] : null); }
        return null;
    }

    private static int Columns(EdGroup g) => Math.Max(1, (int)Math.Ceiling(g.All.Count / Rows));
    private static float Need(EdChoice c, float size) => 8 + Wide(c.Name, size) + (c.Count >= 0 ? 34 : 6);

    // The panel, w wide: groups beside each other with a line between them, each filled down and then to the right
    internal static Bx Build(List<EdGroup> all, string chosen, float w)
    {
        var page = new Bx { W = w, H = H, Pick = chosen ?? "" }; var t = page.Add(new Bx { Key = "panel", W = w, H = H, Fill = Olr.Well, Edge = Edge, Round = Olr.Panel }); if (all.Count == 0) return page;
        int cols = all.Sum(Columns); float size = 14, free = w - 2 - all.Count * 2 * PadX + PadX - 16 - (cols - all.Count) * Col;
        List<float> Least() => all.SelectMany(g => Enumerable.Range(0, Columns(g)).Select(c => Math.Max(c == 0 && Columns(g) == 1 ? Wide(g.Name.ToUpperInvariant(), 13) * 0.8f : 0, g.All.Skip(c * (int)Rows).Take((int)Rows).Max(q => Need(q, size))))).ToList();
        var least = Least(); while (size > 12 && least.Sum() > free) { size -= 1; least = Least(); }
        // equal columns where they all have room in one, else what is left over goes to each alike
        float each = free / cols; if (least.Max() > each) { float more = (free - least.Sum()) / cols; least = more >= 0 ? least.ConvertAll(l => l + more) : least.ConvertAll(l => l * free / least.Sum()); } else least = least.ConvertAll(_ => each);
        float x = PadX / 2 + 8; int at = 0;
        foreach (var g in all)
        {
            if (g != all[0]) { t.Add(new Bx { X = (float)Math.Round(x - PadX), Y = 10, W = 1, H = H - 22, Fill = Line, FillA = 0.12f }); }
            float from = x; int n = Columns(g); float gw = least.Skip(at).Take(n).Sum() + (n - 1) * Col;
            t.Add(new Bx { X = from + 8, Y = 9, W = gw - 8, H = 19, Text = g.Name.ToUpperInvariant(), Size = 13, Ink = Head, Bold = true, Narrow = true });
            for (int c = 0; c < n; c++)
            {
                float cw = (float)Math.Floor(least[at++]);
                for (int r = 0; r < Rows && c * (int)Rows + r < g.All.Count; r++)
                {
                    var q = g.All[c * (int)Rows + r]; var row = t.Add(new Bx { X = (float)Math.Round(x), Y = Top + r * RowH, W = cw, H = RowH - 1, Round = Olr.Chip, Do = "open:" + q.Key, Pick = q.Key, Lit = true, Clip = true });
                    float room = cw - 8 - (q.Count >= 0 ? 34 : 4); T(row, 8, (float)Math.Round((RowH - 1 - Math.Ceiling(size * 1.4f)) / 2), room, StaffDutiesPlan.Cut(q.Name, room, size), size, Txt); if (q.Count >= 0) T(row, cw - 38, 3, 30, q.Count.ToString(Inv), 13, Soft, false, 1);
                }
                x += cw + Col;
            }
            x += 2 * PadX - Col;
        }
        return page;
    }

    // ---- a list's lines that FM gives no name ------------------------------------------------------------------------------------------------------------

    // FM's own words for the line, else what its first fields say ("Appearances: 20, Fee: £500K"); nothing: null
    internal static string Words(string rowString, string display, IEnumerable<(string Name, string Value)> fields)
    {
        foreach (string s in new[] { rowString, display }) if (Real(s)) return s.Trim();
        var l = fields.Where(f => Real(f.Value)).Select(f => Real(f.Name) ? $"{f.Name.Trim()}: {f.Value.Trim()}" : f.Value.Trim()).Take(3).ToList(); return l.Count == 0 ? null : string.Join(", ", l);
    }
    // (FM's classes answer with their own name where there are no words)
    private static bool Real(string s) => !string.IsNullOrWhiteSpace(s) && s.Trim() is not ("0" or "-1" or "null") && !s.Contains("SI.") && !s.Contains("FM.") && !s.Contains("Il2Cpp") && !s.Contains("System.");
}
