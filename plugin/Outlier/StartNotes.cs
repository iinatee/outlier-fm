using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Outlier;

// What the start screen says about the last career (owner 25 Dec 2026 00:04, on the drawing with a picture from the last match: "Go with 1"). FM gives a save's club
// and date there, nothing of its league or its matches. So Outlier notes them as Home reads them (StartKeep.cs), in a file each, and the start screen shows the note
// that belongs to the save (StartScreen.cs). Plain .NET, no Unity or FM types (tests: StartNotesTests.cs).
internal sealed class StartMatch
{
    public string Opp = "", Score = "", Time = "", Comp = "", Badge = "";      // Score: ours first; Badge: the file with the other side's
    public bool Home, Neutral;
    public (int Y, int M, int D) Date;
}

internal sealed class StartNote
{
    public string Club = "", Id = "", Place = "", League = "";                  // Id: FM's number of the team; Place: "3rd, 18 points"
    public (int Y, int M, int D) Date;
    public uint? Colour;
    public List<int> Form = new();                                              // the last five, the latest last: 1, 0, -1
    public StartMatch Last, Next;
}

internal static class StartNotes
{
    internal const int Notes = 40, Pictures = 6;                                // how many are kept

    // ---- the file: a name and a value a line
    internal static string Write(StartNote n)
    {
        var b = new StringBuilder("outlier-start=1\n");
        void P(string k, string v) { if (!string.IsNullOrEmpty(v)) b.Append(k).Append('=').Append(v.Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n")).Append('\n'); }
        P("club", n.Club); P("id", n.Id); P("date", Day(n.Date)); P("place", n.Place); P("league", n.League); P("colour", n.Colour is { } c ? c.ToString("X6", Inv) : ""); P("form", string.Join(",", n.Form));
        foreach (var (m, at) in new[] { (n.Last, "last."), (n.Next, "next.") })
            if (m != null) { P(at + "opp", m.Opp); P(at + "score", m.Score); P(at + "date", Day(m.Date)); P(at + "time", m.Time); P(at + "comp", m.Comp); P(at + "badge", m.Badge); P(at + "at", m.Neutral ? "neutral" : m.Home ? "home" : "away"); }
        return b.ToString();
    }

    internal static StartNote Read(string text)
    {
        var v = new Dictionary<string, string>();
        foreach (string line in (text ?? "").Split('\n')) { int i = line.IndexOf('='); if (i > 0) v[line.Substring(0, i)] = Plain(line.Substring(i + 1).TrimEnd('\r')); }
        string G(string k) => v.TryGetValue(k, out var s) ? s : "";
        if (G("club") == "") return null;
        StartMatch M(string at) => G(at + "opp") == "" ? null : new StartMatch { Opp = G(at + "opp"), Score = G(at + "score"), Date = DayOf(G(at + "date")), Time = G(at + "time"), Comp = G(at + "comp"), Badge = G(at + "badge"), Home = G(at + "at") == "home", Neutral = G(at + "at") == "neutral" };
        return new StartNote
        {
            Club = G("club"), Id = G("id"), Date = DayOf(G("date")), Place = G("place"), League = G("league"), Last = M("last."), Next = M("next."),
            Colour = uint.TryParse(G("colour"), NumberStyles.HexNumber, Inv, out uint c) ? c & Olr.White : null,
            Form = G("form").Split(',').Select(s => int.TryParse(s, NumberStyles.Integer, Inv, out int x) && x is >= -1 and <= 1 ? x : 2).Where(x => x != 2).ToList(),
        };
    }
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string Plain(string s) { var b = new StringBuilder(); for (int i = 0; i < s.Length; i++) if (s[i] == '\\' && i + 1 < s.Length) b.Append(s[++i] == 'n' ? '\n' : s[i]); else b.Append(s[i]); return b.ToString(); }
    private static string Day((int Y, int M, int D) d) => d.Y == 0 ? "" : $"{d.Y}-{d.M}-{d.D}";
    private static (int, int, int) DayOf(string s) { var p = s.Split('-'); return p.Length == 3 && int.TryParse(p[0], out int y) && int.TryParse(p[1], out int m) && int.TryParse(p[2], out int d) ? Real(y, m, d) : default; }
    private static (int, int, int) Real(int y, int m, int d) => y is >= 1900 and <= 2300 && m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m) ? (y, m, d) : default;

    // ---- the day of a save, in FM's words: "6th October 2033"
    private static readonly string[] Months = { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" };
    internal static (int Y, int M, int D) DateOf(string said)
    {
        var n = new List<int>(); int month = 0;
        foreach (string w in (said ?? "").ToLowerInvariant().Split(new[] { ' ', '/', '.', ',', '-' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string num = new(w.TakeWhile(char.IsDigit).ToArray());
            if (num != "" && num.Length < 5) n.Add(int.Parse(num, Inv));
            else if (month == 0 && w.Length >= 3) month = Array.IndexOf(Months, w.Substring(0, 3)) + 1;
        }
        if (month > 0 && n.Count == 2) return n[0] > 31 ? Real(n[0], month, n[1]) : Real(n[1], month, n[0]);
        return month == 0 && n.Count == 3 ? n[0] > 31 ? Real(n[0], n[1], n[2]) : Real(n[2], n[1], n[0]) : default;
    }

    // ---- which note belongs to a save
    // The same name, or the same number of FM's; without both numbers one name may be the short one ("Roda JC")
    internal static bool Same(string id, string name, string otherId, string otherName)
    {
        string a = Slug(name), b = Slug(otherName); if (a != "" && a == b) return true;
        if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(otherId)) return id == otherId;
        return Math.Min(a.Length, b.Length) >= 4 && (a.StartsWith(b + "-", StringComparison.Ordinal) || b.StartsWith(a + "-", StringComparison.Ordinal));
    }

    // The note made on the day of the save, whole. Without one, the last before it, as long as no match of yours can have come between: then without the position, since
    // others may have played. A later one is from play that was not saved.
    internal static StartNote For(IEnumerable<StartNote> all, string id, string club, (int Y, int M, int D) save)
    {
        if (save.Y == 0) return null;
        var n = all.Where(x => x != null && x.Date.Y > 0 && Same(x.Id, x.Club, id, club) && x.Date.CompareTo(save) <= 0).OrderByDescending(x => x.Date).FirstOrDefault();
        if (n == null || n.Date == save) return n;
        if (n.Next == null || n.Next.Date.CompareTo(save) <= 0) return null;
        var m = Read(Write(n)); m.Place = ""; return m;
    }

    // ---- the words
    internal static string Stands(StartNote n)
    {
        if (n.Place == "" || n.League == "") return n.Place;
        int i = n.Place.IndexOf(','); string place = i < 0 ? n.Place : n.Place.Substring(0, i), rest = i < 0 ? "" : n.Place.Substring(i);
        return $"{place} in {(The(n.League) ? "the " : "")}{n.League}{rest}";
    }
    private static bool The(string league)
    {
        string[] w = league.Split(' ');
        return w[0] is not ("The" or "Serie" or "LaLiga" or "La" or "Liga" or "Ligue" or "Série" or "Major" or "MLS" or "Primera") && !char.IsDigit(league[^1]);
    }
    internal static string DayText((int Y, int M, int D) d) => d.Y == 0 ? "" : new DateTime(d.Y, d.M, d.D).ToString("dddd d MMMM", Inv);
    internal static string NextHead(StartNote n) => DayText(n.Next.Date) is { Length: > 0 } d ? "Next match, " + d : "Next match";
    internal static string NextLine(StartNote n) => n.Next.Opp + (n.Next.Neutral ? "" : n.Next.Home ? ", home" : ", away");
    internal static string NextMore(StartNote n) => string.Join(", ", new[] { DayText(n.Next.Date), n.Next.Time, n.Next.Comp }.Where(s => s != ""));
    internal static string LastLine(StartNote n) => $"{n.Last.Opp} {n.Last.Score}".Trim();

    // The club's name as large as its place beside the next match takes it: FM's narrow face is just under half as wide as it is high
    internal static float NameSize(string club, float screen) => Math.Clamp((float)Math.Floor(0.42f * screen / (0.45f * Math.Max(1, club.Length))), 60, 108);

    // How strong the club's field is at a place of the screen (0 to 1 from the left and from the top): it comes up behind the club, is strongest where the wall of the
    // dressing room begins and has gone before the last shirts. The middle of its badge
    internal const float MarkAt = 0.60f;
    internal static float FieldAt(float x, float y)
    {
        static float Step(float a, float b, float v) { float t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        return (0.05f + 0.55f * Step(0.05f, 0.66f, x)) * (1 - Step(0.68f, 0.97f, x)) * (1 - 0.45f * Step(0.45f, 1, y));
    }

    // How far a button has grown under the mouse, and how large it is then: quick at first, slower at the end, from wherever it stands. Sizes as in startmenus.uss
    internal const float ContinueBig = 1.12f, ChoiceBig = 1.14f, SwellTime = 0.16f;
    internal static float SwellStep(float p, bool over, float by) => Math.Clamp(p + (over ? by : -by) / SwellTime, 0, 1);
    internal static float SwellSize(float p, float big) => 1 + (big - 1) * p * (2 - p);

    // The field as a picture: white, as see-through as it is at each place. With grain: over so wide and dark a field each step of the screen's colours is some thirty
    // dots wide and stood as a band (the owner's picture of 0.30.0). A step here is less than half of one on the screen, so three of them either way hide it and are not seen
    // themselves. The grain is a signed number: kept unsigned, as in 0.31 and 0.32, every second dot wrapped round to full strength and the screen was speckled
    internal static (byte[] Rgba, int W, int H) FieldDots()
    {
        const int w = 1376, h = 576; var dots = new byte[w * h * 4]; var across = new float[w]; uint r = 2463534242;
        for (int x = 0; x < w; x++) across[x] = FieldAt((x + 0.5f) / w, 0) * 255;
        for (int y = 0, i = 0; y < h; y++)
        {
            float down = FieldAt(0.5f, 1 - (y + 0.5f) / h) / FieldAt(0.5f, 0);
            for (int x = 0; x < w; x++, i += 4)
            {
                r ^= r << 13; r ^= r >> 17; r ^= r << 5; float a = across[x] * down, grain = ((int)(r & 1023) + (int)(r >> 10 & 1023) - 1023) * (FieldGrain / 1023) * Math.Min(1, a / 6);
                dots[i] = dots[i + 1] = dots[i + 2] = 255; dots[i + 3] = (byte)Math.Clamp(a + 0.5f + grain, 0, 255);
            }
        }
        return (dots, w, h);
    }
    internal const float FieldGrain = 3;

    // The next match, large: as far as the shirts at the right edge
    internal static float LineSize(string line, float screen) => Math.Clamp((float)Math.Floor(0.27f * screen / (0.41f * Math.Max(1, line.Length))), 41, 81);

    // Black or white on the club's colour: the one that is read more easily, white where both are
    internal static uint InkOn(uint c) { const uint dark = 0x14130A; double w = ClubInk.Contrast(Olr.White, c); return w >= 4.5 || w >= ClubInk.Contrast(dark, c) ? Olr.White : dark; }

    // ---- the files
    internal static string Slug(string s)
    {
        var b = new StringBuilder(); bool odd = false;
        foreach (char ch in (s ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9') b.Append(ch);
            else if (char.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) { }
            else { if (char.IsLetter(ch)) odd = true; if (b.Length > 0 && b[^1] != '-') b.Append('-'); }
        }
        string t = b.ToString().Trim('-');
        if (odd) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; t = (t == "" ? "x" : t) + "-" + h.ToString("x8", Inv); }
        return t;
    }
    internal static List<string> TooMany(IEnumerable<(string File, DateTime At)> files, int most) => files.OrderByDescending(f => f.At).Skip(most).Select(f => f.File).ToList();
}
