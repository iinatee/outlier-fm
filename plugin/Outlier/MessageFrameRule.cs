using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Outlier;

// What a message is about, read from its own words and links (MessageFrame.cs). No Unity or FM types here (MessageFrameTests.cs)
internal enum MsgKind { None, Player, Staff, Match, Club, Competition, Advice }

// A link of a message: what it says and the kind of FM's record behind it (FM.UI.DatabaseTableType: 1 a person, 3 a club, 24 a team, 25 a competition). Ours: our own club or team; Ref: which record it is, Of: FM's own value of it
internal sealed class MsgLink { public string Words = ""; public int Kind = -1; public bool Ours; public object Ref, Of; }

internal sealed class MsgOffer { public string From = "", Job = "", Money = ""; public bool Is => Job != ""; }

internal static class MessageFrameRule
{
    internal const int Person = 1, Club = 3, Team = 24, Comp = 25;

    // The one the message is about, or null where it isn't clear: nobody is better than the wrong one. A person whose name is in the subject, or the only one there is; else another
    // club, likewise; else a competition. Names in a sentence come again and again, whole and shortened: one record, one person
    internal static MsgLink Subject(string title, IReadOnlyList<MsgLink> links)
    {
        title ??= "";
        MsgLink One(IEnumerable<MsgLink> of, bool alone)
        {
            var all = new List<MsgLink>(); foreach (var l in of) if (l.Words != "" && !all.Exists(x => Same(x, l))) all.Add(l);
            var named = all.Where(l => Named(title, l)).ToList(); return named.Count == 1 ? named[0] : named.Count == 0 && alone && all.Count == 1 ? all[0] : null;
        }
        var people = links.Where(l => l.Kind == Person).ToList(); if (people.Count > 0) return One(people, true);
        var clubs = links.Where(l => l.Kind is Club or Team && !l.Ours).ToList(); if (clubs.Count > 0) return One(clubs, true);
        return One(links.Where(l => l.Kind == Comp), true);
    }
    private static bool Same(MsgLink a, MsgLink b) => a.Ref != null && a.Ref.Equals(b.Ref) || string.Equals(a.Words, b.Words, StringComparison.OrdinalIgnoreCase);

    // The whole name in the subject, or a person's last name as a word of its own ("Liverpool approach for Domínguez")
    private static bool Named(string title, MsgLink l)
    {
        bool In(string s) { for (int i = title.IndexOf(s, StringComparison.OrdinalIgnoreCase); i >= 0; i = title.IndexOf(s, i + 1, StringComparison.OrdinalIgnoreCase)) if ((i == 0 || !char.IsLetter(title[i - 1])) && (i + s.Length == title.Length || !char.IsLetter(title[i + s.Length]))) return true; return false; }
        if (In(l.Words)) return true; int cut = l.Words.IndexOf(' '); return l.Kind == Person && cut > 0 && (In(l.Words[(cut + 1)..]) || l.Words[(l.Words.LastIndexOf(' ') + 1)..] is { Length: > 2 } last && In(last));
    }

    // "Liverpool have offered Crystal Palace's Íñigo Domínguez a job as assistant manager. Crystal Palace will be due £2,500,000 in compensation."
    private static readonly Regex Offered = new(@"^(?<from>[^.]+?) (?:have|has) offered .+? (?:a|the) (?:job|role|position|post) (?:as|of) (?:an? |the |their )?(?<job>[^.,]+)", RegexOptions.CultureInvariant);
    private static readonly Regex Due = new(@"(?<sum>[£€$]\s?[\d.,]*\d\s?[KMB]?)(?=[^.]*compensation)|compensation[^.£€$]{0,40}(?<sum>[£€$]\s?[\d.,]*\d\s?[KMB]?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    internal static MsgOffer Offer(string text)
    {
        var o = new MsgOffer(); string s = Regex.Replace(text ?? "", @"\s+", " ").Trim(); var m = Offered.Match(s); if (!m.Success || m.Groups["from"].Length > 50 || m.Groups["job"].Length > 50) return o;
        o.From = m.Groups["from"].Value.Trim(); string job = m.Groups["job"].Value.Trim(); foreach (string end in new[] { " at ", " with ", " for ", " and " }) if (job.IndexOf(end, StringComparison.Ordinal) is > 0 and var at) job = job[..at];
        o.Job = Capitals(job); if (Due.Match(s) is { Success: true } d) o.Money = d.Groups["sum"].Value.Trim(); return o;
    }
    internal static string Capitals(string s) => string.Join(" ", s.Split(' ').Select((w, i) => w.Length == 0 || i > 0 && w is "of" or "and" or "the" or "for" ? w : char.ToUpperInvariant(w[0]) + w[1..]));
    internal static string First(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s[1..];

    // The one button to be lit, where FM marks none: the last that does something, and not one that turns it down. -1: none
    private static readonly string[] No = { "reject", "cancel", "ignore", "decline", "dismiss", "no", "don't", "do not", "refuse", "not interested", "withdraw", "delete", "release", "sack", "view", "open", "see", "ask me later", "remind", "delay", "later", "end" };
    internal static int Main(IReadOnlyList<(string Says, bool Lit, bool Can)> all)
    {
        if (all.Count == 0 || all.Any(b => b.Lit)) return -1;
        for (int i = all.Count - 1; i >= 0; i--) if (all[i].Can && all[i].Says != "" && !No.Any(n => all[i].Says.StartsWith(n, StringComparison.OrdinalIgnoreCase) && (all[i].Says.Length == n.Length || !char.IsLetter(all[i].Says[n.Length])))) return i;
        return -1;
    }

    // "Actions (4)", "Players To Move Between Squads (2)": the words and the number. No number: -1
    internal static (string Says, int N) Count(string s)
    {
        s = (s ?? "").Trim(); int at = s.LastIndexOf('('); return at > 0 && s.EndsWith(")") && int.TryParse(s[(at + 1)..^1], out int n) ? (s[..at].Trim(), n) : (s, -1);
    }

    // FM's findings of a match, by the graph each belongs to: what has a drawing of ours, and the rest. The same graph can have more than one
    internal static List<MsgFinding> Findings(IEnumerable<(string Title, string Says, int Row)> rows)
    {
        var o = new List<MsgFinding>();
        foreach (var (title, says, row) in rows)
        {
            if (says == "" && row < 0) continue; string key = title.Contains("Momentum", StringComparison.OrdinalIgnoreCase) ? "mom" : title.Contains("xG", StringComparison.OrdinalIgnoreCase) && title.Contains("Story", StringComparison.OrdinalIgnoreCase) ? "race" : title.Contains("Pass", StringComparison.OrdinalIgnoreCase) && title.Contains("Map", StringComparison.OrdinalIgnoreCase) ? "net" : "";
            var f = key == "" ? null : o.Find(x => x.Key == key); if (f == null) o.Add(f = new MsgFinding { Key = key, Title = title, Row = row });
            // every row's own graph stays in reach, also where it says the same as another one
            if (says != "" && !f.Says.Contains(says)) { f.Says.Add(says); f.Rows.Add(row); } else if (row >= 0 && row != f.Row) f.More.Add(row);
        }
        return o;
    }

    // Worth a line at the right: FM says "-", "Unknown" or "N/A" of what it doesn't know, and leaves its own marks in a text it couldn't fill
    internal static bool Worth(string s) => !string.IsNullOrWhiteSpace(s) && s != "0" && s.Any(char.IsLetterOrDigit) && !s.Contains('{') && !s.Contains('[') && !s.Equals("Unknown", StringComparison.OrdinalIgnoreCase) && !s.Equals("N/A", StringComparison.OrdinalIgnoreCase) && !s.Equals("None", StringComparison.OrdinalIgnoreCase);

    // What in FM's page does something when it is pressed, or shows what no page of ours does: a page of ours may only stand where none of these is left behind (by the name of its class)
    private static readonly string[] Does = { "Dropdown", "Radio", "CheckBox", "Toggle", "Slider", "Field", "StreamedTable", "TacticsPanel", "Gauge", "GridSelector", "NavigableLink" };
    internal static bool Acts(string kind) => kind is "Button" or "SIButton" or "FMActionButton" || Does.Any(d => (kind ?? "").Contains(d, StringComparison.Ordinal));

    // FM's blocks by name, whatever size and order each of them has at this width ("PlayerBlock_8x4,TextBlock" and "TextBlock,PlayerBlock_6x4" are the same message)
    internal static string Kinds(string names) => string.Join(",", names.Split(',').Select(n => Regex.Replace(n, @"_\d+x\d+.*$", "")).OrderBy(n => n, StringComparer.Ordinal));

    // Of boxes on the page (left, top, right, bottom): how many lie over another one, or beyond one of the sides
    internal static int Amiss(IReadOnlyList<(float L, float T, float R, float B)> all, float left, float right)
    {
        int n = 0; for (int i = 0; i < all.Count; i++)
        {
            var a = all[i]; if (a.R - a.L < 1 || a.B - a.T < 1) continue; if (a.R > right + 3 || a.L < left - 3) n++;
            for (int k = i + 1; k < all.Count; k++) { var b = all[k]; if (Math.Min(a.R, b.R) - Math.Max(a.L, b.L) > 3 && Math.Min(a.B, b.B) - Math.Max(a.T, b.T) > 3) n++; }
        }
        return n;
    }

    // Is there room for a column at the right: always where the text stands alone, else only where FM's boxes keep the columns they need
    internal const float SideW = 336, LeastBeside = 1120, LeastText = 560;
    internal static bool Room(float w, bool boxes) => w - SideW >= (boxes ? LeastBeside : LeastText);
}
// Row: the one FM has its graph with, -1: none. Rows: that of each thing said. More: those that say nothing of their own
internal sealed class MsgFinding { public string Key = "", Title = ""; public int Row; public readonly List<string> Says = new(); public readonly List<int> Rows = new(), More = new(); }
