using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Outlier;

// What is kept of FM's messages (owner 2 Jan 2027: "Can you look at implementing an ability to archive messages? Currently the game only seems to hold 150"). FM's inbox gives the newest
// 150 and a save holds 75 of them (read in FM's code), so every message is kept here as text as it comes, and those that are archived by hand as a picture too.
// One file a career, lines only ever added to its end: a game that closes half-way through a line costs that line and nothing before it. No FM or Unity types (MessageBookTests).
internal sealed class KeptMessage
{
    public string Key = "", Time = "", From = "", FromRaw = "", Title = "", Body = "";      // Body, FromRaw: FM's own words, with the links in them
    public int Uid, Day;                       // FM's number of it; 20270331
    public List<int> Tags = new();             // FM's numbers (MessageRule.Kinds)
    public bool Mine;                          // archived by hand
    public string Pic = ""; public float PicW;    // the picture of its cards, and how many units wide it was on the screen
    internal int Order; private string _find;
    internal string Find => _find ??= MessageRule.Fold(From + "\n" + Title + "\n" + MessageRule.Plain(Body));
    internal void Anew() => _find = null;
}

internal sealed class MessageBook
{
    internal const string Head = "olr-messages 1";
    public string Career = "";
    private readonly Dictionary<string, KeptMessage> _all = new();
    private readonly HashSet<string> _gone = new();        // deleted: FM may still have it, and it isn't taken again
    private int _order;
    public int Version { get; private set; }
    public int Count => _all.Count;
    public int Mine { get; private set; }
    public int Odd { get; private set; }                   // lines that could not be read
    public IEnumerable<KeptMessage> All => _all.Values;
    public KeptMessage Of(string key) => key != null && _all.TryGetValue(key, out var m) ? m : null;
    public bool Gone(string key) => _gone.Contains(key);
    // The same message under another number: should FM give its messages new ones when a career is loaded, none is kept twice
    public KeptMessage Twin(KeptMessage m, ICollection<string> taken) => m.Body == "" ? null : _all.Values.FirstOrDefault(x => x.Key != m.Key && x.Day == m.Day && x.Title == m.Title && x.Time == m.Time && x.Body == m.Body && !taken.Contains(x.Key));

    // ---- changes: each gives the line to be added to the file ------------------------------------------------------------------------------------------------------

    public string Keep(KeptMessage m) => Did(Line("m", m.Key, m.Uid.ToString(CultureInfo.InvariantCulture), m.Day.ToString(CultureInfo.InvariantCulture), m.Time, m.From, m.FromRaw,
        string.Join(",", m.Tags.Select(t => t.ToString(CultureInfo.InvariantCulture))), m.Title, m.Body));
    public string Archive(string key, string pic, float wide) => Did(Line("a", key, pic, wide.ToString("0.##", CultureInfo.InvariantCulture)));
    public string Back(string key) => Did(Line("i", key));
    public string Delete(string key) => Did(Line("x", key));
    private string Did(string line) { Take(line); return line; }

    // ---- the file ---------------------------------------------------------------------------------------------------------------------------------------------------

    public static string Begin(string career) => Line(Head, career);
    private static string Line(params string[] of) => string.Join("\t", of.Select(Safe));

    public static string CareerOf(string first) { var p = (first ?? "").TrimEnd('\r').Split('\t'); return p.Length == 2 && p[0] == Head ? Raw(p[1]) : null; }

    public static MessageBook Read(IEnumerable<string> lines)
    {
        var b = new MessageBook(); bool first = true;
        foreach (string l in lines)
        {
            if (first) { first = false; b.Career = CareerOf(l) ?? throw new FormatException("not a file of kept messages"); continue; }
            if (l.Length > 0 && !b.Take(l)) b.Odd++;
        }
        if (first) throw new FormatException("an empty file");
        return b;
    }

    private bool Take(string line)
    {
        var p = line.TrimEnd('\r').Split('\t'); if (p.Length < 2) return false;
        for (int i = 0; i < p.Length; i++) p[i] = Raw(p[i]);
        string key = p[1]; if (key == "") return false;
        switch (p[0])
        {
            case "m" when p.Length == 10 && int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid) && int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int day):
                if (!_all.TryGetValue(key, out var m)) { m = _all[key] = new KeptMessage { Key = key, Order = ++_order }; _gone.Remove(key); }
                m.Uid = uid; m.Day = day; m.Time = p[4]; m.From = p[5]; m.FromRaw = p[6]; m.Title = p[8]; m.Body = p[9]; m.Anew();
                m.Tags = p[7].Split(',').Select(s => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int t) ? t : -1).Where(t => t >= 0).ToList(); break;
            case "a" when p.Length == 4 && _all.TryGetValue(key, out var a):
                if (!a.Mine) Mine++; a.Mine = true; a.Pic = p[2]; a.PicW = float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float w) ? w : 0; break;
            case "i" when _all.TryGetValue(key, out var i): if (i.Mine) Mine--; i.Mine = false; break;
            case "x": if (_all.Remove(key, out var x) && x.Mine) Mine--; _gone.Add(key); break;
            default: return false;
        }
        Version++; return true;
    }

    // One line, whatever FM's words hold: its links have characters of their own, and a tab or a new line would end the field
    internal static string Safe(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var o = new StringBuilder(s.Length + 8);
        foreach (char c in s) if (c < ' ' || c == '\\' || c is >= '\u007f' and <= '\u009f' or '\u2028' or '\u2029' || char.IsSurrogate(c)) o.Append('\\').Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)); else o.Append(c);
        return o.ToString();
    }
    internal static string Raw(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var o = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
            if (s[i] == '\\' && i + 4 < s.Length && int.TryParse(s.AsSpan(i + 1, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int c)) { o.Append((char)c); i += 4; } else o.Append(s[i]);
        return o.ToString();
    }
}

internal static class MessageRule
{
    private const uint Teal = 0x2F9C86, Plum = 0x8A4FC0, Pink = 0xA8438F;
    // FM's kinds of message by their number (NewsItemPossibleTagsDataCollection, 27.2.1), and the colour FM has for each
    internal static readonly (string Name, uint Ink)[] Kinds =
    {
        ("Affiliates", Olr.Main), ("Agent", Teal), ("Awards", Plum), ("Competition", Pink), ("Contracts", Teal), ("Discipline", Olr.Forward), ("Finances", Olr.Main), ("Injuries", Olr.Defence), ("Jobs", Teal),
        ("Match", Olr.Defence), ("Media", Plum), ("Form", Olr.EdgeStrong), ("Records", Plum), ("Scouting", Teal), ("Training", Olr.Defence), ("Transfers", Teal), ("Pre-Match", Olr.EdgeStrong), ("Board", Olr.Main),
        ("Statement", Olr.EdgeStrong), ("Unfolding", Olr.EdgeStrong), ("Takeover", Olr.EdgeStrong), ("Move Cancelled", Olr.EdgeStrong), ("Done Deal", Olr.EdgeStrong), ("Introduction", Olr.Defence), ("Facilities", Olr.Main),
        ("Interactions", Olr.Forward), ("Tactics", Olr.Defence), ("Staff Advice", Olr.Midfield), ("Transfer Rumour", Olr.EdgeStrong), ("Offer Made", Olr.EdgeStrong), ("In Talks", Olr.EdgeStrong), ("In Doubt", Olr.EdgeStrong),
    };
    internal static string Kind(int tag) => tag >= 0 && tag < Kinds.Length ? Kinds[tag].Name : "";

    // FM's number of a message, its day and its title: a number that comes again in another way the career went is another message
    private const string TypeOf = "825307168", NoOf = "1852404845";      // NoOf: 'nitm', NewsItemReference.UID; '110 ': which kind of thing it is, the same for every message
    // FM's number of a message, from what FM calls it: "825307168:70,1852404845:4711", kinds of number and numbers. NewsItemReference has a field for it that FM never fills (27.2.1), so
    // what FM was given is read: the message's own number wherever it is there, whatever stands beside it. Else the only other one; of several, one made of them all, the same each time. 0: FM says nothing of it
    internal static int Number(string called)
    {
        var all = (called ?? "").Split(',').Where(p => p.IndexOf(':') > 0 && !p.StartsWith(TypeOf + ":", StringComparison.Ordinal)).ToList(); if (all.Count == 0) return 0;
        string own = all.Find(p => p.StartsWith(NoOf + ":", StringComparison.Ordinal)) ?? (all.Count == 1 ? all[0] : null);
        if (own != null && int.TryParse(own.AsSpan(own.IndexOf(':') + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int one) && one != 0) return one;
        uint h = 2166136261; foreach (char c in string.Join(",", all)) h = unchecked((h ^ c) * 16777619); return h == 0 ? 1 : unchecked((int)h);
    }

    internal static string Key(int uid, int day, string title) => FormattableString.Invariant($"{uid}:{day}:") + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(title ?? "")))[..8].ToLowerInvariant();

    internal static string FileOf(string career) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(career ?? "")))[..12].ToLowerInvariant();

    // Which of the files is this career's: its own; else the one that may be it, where there is only one such (CareerName); null: none yet
    internal static string Whose(IEnumerable<(string File, string Career)> files, string career)
    {
        var l = files.Where(f => CareerName.Same(f.Career, career)).ToList();
        return l.Where(f => f.Career == career).Select(f => f.File).FirstOrDefault() ?? (l.Count == 1 ? l[0].File : null);
    }

    internal static string Plain(string raw) => string.Join("\n", Parts(raw).Select(ManagerPlan.Prose).Where(s => s != ""));

    private static readonly System.Text.RegularExpressions.Regex Break = new("<br ?/?>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    // A text in its paragraphs, each with the links that are in it. What lies between a link's two first marks is FM's own data, where a new line is none
    internal static List<string> Parts(string raw)
    {
        var o = new List<string>(); var s = new StringBuilder(); raw ??= ""; if (raw.Contains("<br", StringComparison.OrdinalIgnoreCase)) raw = Break.Replace(raw, "\n");
        void End() { string t = s.ToString().Trim(' ', '\r', '\t', '\u00a0'); s.Clear(); if (t != "" && ManagerPlan.Prose(t) != "") o.Add(t); }
        for (int i = 0; i < raw.Length; i++)
        {
            if (raw[i] == '\x01' && raw.IndexOf('\x02', i + 1) is > 0 and var mid) { int end = raw.IndexOf('\x01', mid + 1); if (end < 0) end = raw.Length - 1; s.Append(raw, i, end - i + 1); i = end; }
            else if (raw[i] == '\n') End(); else if (raw[i] != '\x01') s.Append(raw[i]);
        }
        End(); return o;
    }

    // The links of a paragraph: what each one says, in order
    internal static List<string> Links(string raw)
    {
        var o = new List<string>(); int at = 0;
        while (Link(raw, at) is { } l) { o.Add(ManagerPlan.Prose(raw.Substring(l.Mid + 1, l.End - l.Mid - 1))); at = l.End + 1; }
        return o;
    }
    private static (int From, int Mid, int End)? Link(string raw, int at)
    {
        int from = raw.IndexOf('\x01', at), mid = from < 0 ? -1 : raw.IndexOf('\x02', from + 1), end = mid < 0 ? -1 : raw.IndexOf('\x01', mid + 1);
        return end < 0 ? null : (from, mid, end);
    }
    // One of the links alone: what FM opens for who it names
    internal static string One(string raw, int link) { int at = 0, n = 0; while (Link(raw ?? "", at) is { } l) { if (n++ == link) return raw.Substring(l.From, l.End - l.From + 1); at = l.End + 1; } return ""; }

    // With only those links left that still lead to who they name; the others are plain words
    internal static string Only(string raw, Func<int, bool> keep)
    {
        var o = new StringBuilder(raw.Length); int at = 0, n = 0;
        while (Link(raw, at) is { } l) { o.Append(raw, at, l.From - at); if (keep(n++)) o.Append(raw, l.From, l.End - l.From + 1); else o.Append(raw, l.Mid + 1, l.End - l.Mid - 1); at = l.End + 1; }
        return o.Append(raw, at, raw.Length - at).ToString();
    }

    // Is who FM has under a link's number now the one the words name? A number can come to stand for somebody else once a player has gone from the game
    internal static bool Names(string words, string name)
    {
        var a = Fold(words).Split(new[] { ' ', '-', '.', '\'' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 1).ToList(); var b = Fold(name);
        return a.Count > 0 && b != "" && b.Split(new[] { ' ', '-', '.', '\'' }, StringSplitOptions.RemoveEmptyEntries).Contains(a[^1]);
    }

    internal static string Fold(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var o = new StringBuilder(s.Length);
        foreach (char c in s.Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) o.Append(c switch { '\u00d8' or '\u00f8' => 'o', '\u0142' or '\u0141' => 'l', '\u0131' => 'i', '\u2019' => '\'', _ => char.ToLowerInvariant(c) });
        return o.ToString();
    }

    // A season goes from July to June
    internal static string Season(int day) { int y = day / 10000, m = day / 100 % 100; if (day <= 0) return ""; if (m < 7) y--; return $"{y}/{(y + 1) % 100:00}"; }
    private static int Minute(string t) => TimeSpan.TryParseExact(t, new[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out var s) ? (int)s.TotalMinutes : 0;

    internal static List<KeptMessage> Show(MessageBook b, bool mine, int kind, string season, string find)
    {
        var words = Fold(find).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return b.All.Where(m => (!mine || m.Mine) && (kind < 0 || m.Tags.Contains(kind)) && (season == "" || Season(m.Day) == season) && words.All(w => m.Find.Contains(w, StringComparison.Ordinal)))
            .OrderByDescending(m => m.Day).ThenByDescending(m => Minute(m.Time)).ThenByDescending(m => m.Order).ToList();
    }
    internal static List<(int Tag, int Count)> KindsOf(MessageBook b) => b.All.SelectMany(m => m.Tags.Distinct()).Where(t => Kind(t) != "").GroupBy(t => t).Select(g => (g.Key, g.Count())).OrderBy(x => Kind(x.Key), StringComparer.Ordinal).ToList();
    internal static List<(string Season, int Count)> Seasons(MessageBook b) => b.All.Where(m => m.Day > 0).GroupBy(m => Season(m.Day)).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Key, StringComparer.Ordinal).ToList();

    private static DateTime? Date(int day) { try { return day > 0 ? new DateTime(day / 10000, day / 100 % 100, day % 100) : null; } catch (ArgumentException) { return null; } }
    internal static string Month(int day) => Date(day)?.ToString("MMMM yyyy", CultureInfo.InvariantCulture) ?? "Day not known";
    internal static string Short(int day) => Date(day)?.ToString("d MMM", CultureInfo.InvariantCulture) ?? "";
    internal static string Long(KeptMessage m) => string.Join(", ", new[] { Date(m.Day)?.ToString("ddd d MMM yyyy", CultureInfo.InvariantCulture) ?? "", m.Time }.Where(s => s != ""));
}

// Which rows FM's own list shows: all but those archived by hand
internal static class InboxRule
{
    // null: FM's list as it is
    internal static List<int> Left(IReadOnlyList<int> uids, Func<int, bool> away)
    {
        var o = new List<int>(uids.Count); for (int i = 0; i < uids.Count; i++) if (!away(uids[i])) o.Add(i);
        return o.Count == uids.Count ? null : o;
    }
    // FM's place in its own list as a place in the shorter one: the same message, or the next one that is still there
    internal static int Place(List<int> left, int of)
    {
        if (left == null || of < 0) return of; if (left.Count == 0) return -1;
        int at = left.BinarySearch(of); return Math.Min(at >= 0 ? at : ~at, left.Count - 1);
    }
}

// A message's cards are taken slice by slice where they are higher than what can be seen of them at once
internal static class SliceRule
{
    internal const int Most = 8192;
    // How far the message is to be scrolled for each slice, and which part of the cards (from..to, units) is then taken. top, high: the cards within the text; view: what is seen at once
    internal static List<(float Scroll, float From, float To)> Of(float top, float high, float view, float end)
    {
        var o = new List<(float, float, float)>(); if (!(high > 1) || !(view > 20)) return o;
        for (float at = 0; at < high - 0.5f && o.Count < 40;)
        {
            float scroll = Math.Clamp(top + at, 0, Math.Max(0, end)), seen = Math.Min(high, scroll + view - top); if (seen - at < 1) break;
            o.Add((scroll, at, seen)); at = seen;
        }
        return o;
    }

    // The parts one under the other as one picture, four bytes a dot; each part, and the whole, has its lowest row first
    internal static byte[] Join(List<(byte[] Rgba, int H)> parts, int w, out int h)
    {
        h = parts.Sum(p => p.H); var o = new byte[w * h * 4]; int end = o.Length; foreach (var (b, n) in parts) { end -= w * n * 4; Buffer.BlockCopy(b, 0, o, end, w * n * 4); } return o;
    }

    // Without the empty ground to the right of the cards and under them: what has the colour of the dot in its upper right corner, or near enough
    internal static (byte[] Rgba, int W, int H) Crop(byte[] a, int w, int h)
    {
        int c = (h * w - 1) * 4; bool Bare(int x, int y) { int i = (y * w + x) * 4; return Math.Abs(a[i] - a[c]) < 7 && Math.Abs(a[i + 1] - a[c + 1]) < 7 && Math.Abs(a[i + 2] - a[c + 2]) < 7; }
        int right = w, low = 0; bool Col(int x) { for (int y = 0; y < h; y++) if (!Bare(x, y)) return false; return true; } bool Line(int y) { for (int x = 0; x < w; x++) if (!Bare(x, y)) return false; return true; }
        while (right > 1 && Col(right - 1)) right--; while (low < h - 1 && Line(low)) low++; if (right == 1 || low == h - 1) return (a, w, h);      // nothing stands out: as it is
        right = Math.Min(w, right + 4); low = Math.Max(0, low - 4); if (right == w && low == 0) return (a, w, h);
        var o = new byte[right * (h - low) * 4]; for (int y = low; y < h; y++) Buffer.BlockCopy(a, y * w * 4, o, (y - low) * right * 4, right * 4); return (o, right, h - low);
    }
}
