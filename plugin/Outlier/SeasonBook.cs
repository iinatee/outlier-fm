using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Outlier;

// What Outlier keeps of a career, as FM starts its statistics anew each season and has no figures of a stretch of one (owner 1 Jan 2027: "filter for periods of time, to
// for example check for how changes to a tactic have affected the statistics ... as statistics reset each season, I want outlier to save an uber efficient copy"). Two things:
//  * every match of the team's, with both sides' figures and each of our players': any stretch of time is the sum of its matches;
//  * the league as it stood when a season was last read: every club's and every player's figures, one reading a season, the newer in the place of the older.
// SeasonKeep.cs fills it. A figure is kept under its name: a later Outlier may keep more of them, and reads what an earlier one wrote. One that FM didn't give is NaN, never 0.
// What is in a book is not changed any more, only added to or replaced whole, so that it can be written from a copy of its lists on another thread. No Unity or FM types: it is tested.
internal sealed class BookMan
{
    public int Rec = -1, Pos; public long Role; public string Name = ""; public bool Began; public double Mins = double.NaN; public double[] V = Array.Empty<double>();      // V: by Book.ManKeys
}
internal sealed class BookMatch
{
    public int Day; public string Team = "", Opp = "", Comp = "", Shape = "", Tactic = ""; public bool Home, Neutral; public int For, Against, Place;      // Place: the opponent's in its league, 0: not said
    public double[] Us = Array.Empty<double>(), Them = Array.Empty<double>(), Set = Array.Empty<double>();      // by Book.TeamKeys, and by Book.SetKeys: what the tactic said right after it. Empty: read later than that
    public List<BookMan> Men = new();
    public bool Thin => Us.All(double.IsNaN) || Men.Count < 7;      // FM gave little more than the result
    public BookSeen Seen => new(Day, Opp, Home, For, Against);
}
internal readonly record struct BookSeen(int Day, string Opp, bool Home, int For, int Against);
internal sealed class BookPlayer { public int Rec = -1, Club = -1; public string Name = ""; public double[] V = Array.Empty<double>(); }      // V: by Book.LeagueKeys
internal sealed class BookClub { public string Name = ""; public Dictionary<string, double> V = new(); }
internal sealed class BookLeague
{
    public int Day, Ends; public string Comp = ""; public bool Same;      // Ends: the day FM goes over to the next season, 0: not said. Same: of the same season as the one before it (another league, after a new job)
    public List<BookClub> Clubs = new(); public List<BookPlayer> Men = new();
}

internal sealed class Book
{
    public string Career = ""; public long Written; public int Fork; public string File = "";      // Fork: the day from which it goes its own way, having begun as a copy of another
    public List<string> TeamKeys = new(), ManKeys = new(), SetKeys = new(), LeagueKeys = new();
    public List<BookMatch> Matches = new(); public List<BookLeague> Leagues = new();

    public Book Copy() => new() { Career = Career, Written = Written, Fork = Fork, File = File, TeamKeys = new(TeamKeys), ManKeys = new(ManKeys), SetKeys = new(SetKeys), LeagueKeys = new(LeagueKeys), Matches = new(Matches), Leagues = new(Leagues) };
    public int Last => Math.Max(Matches.Count > 0 ? Matches[^1].Day : 0, Leagues.Count > 0 ? Leagues[^1].Day : 0);

    public static double Of(double[] row, List<string> keys, string key) { int i = keys.IndexOf(key); return i >= 0 && i < row.Length ? row[i] : double.NaN; }
    // A row in the order of the book's own names; those it hasn't had yet are added to them
    public static double[] Row(List<string> keys, IReadOnlyList<string> names, IReadOnlyList<double> v)
    {
        foreach (string n in names) if (!keys.Contains(n)) keys.Add(n);
        var o = new double[keys.Count]; Array.Fill(o, double.NaN); for (int i = 0; i < names.Count; i++) o[keys.IndexOf(names[i])] = double.IsInfinity(v[i]) ? double.NaN : v[i]; return o;
    }

    public void Put(BookMatch m)
    {
        int i = Matches.FindIndex(q => BookRule.Same(q, m.Seen) && string.Equals(q.Team, m.Team, StringComparison.OrdinalIgnoreCase)); if (i >= 0) { Matches[i] = m; return; }
        i = Matches.FindLastIndex(q => q.Day <= m.Day); Matches.Insert(i + 1, m);
    }
}

internal static class BookRule
{
    internal static int Day(DateTime d) => (int)(d.Date - DateTime.MinValue).TotalDays;
    internal static DateTime Date(int day) => DateTime.MinValue.AddDays(Math.Max(0, day));
    private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    internal static bool Same(BookMatch a, BookSeen b) => a.Day == b.Day && a.Home == b.Home && Is(a.Opp, b.Opp);

    // ---- whose book it is --------------------------------------------------------------------------------------------------------------------------------------
    //
    // FM names the day a career was made, and no more: two of one day had one book (the owner's Arsenal and Liverpool, 0.58.1). So a career is told by that day, the day its game began and
    // the first club its manager had, which a new job doesn't change: "29/10/2026|17/8/2026|Arsenal". Up to 0.58.1 it was the two days alone, and such a book is given to who it belongs to.
    internal static string Owner(string career) { var p = career.Split('|'); return p.Length > 2 ? p[2] : ""; }

    // days: the two; jobs: the clubs the manager has been at, the first one first if dated; team: the one now. Gives the career's whole name, its books among all those of the two days, and
    // the two halves of each mixed one: Left keeps the file, with the matches of the clubs this manager was never at
    internal static (string Career, List<Book> Books, List<(Book Mine, Book Left)> Divided) Whose(IEnumerable<Book> all, string days, IReadOnlyList<string> jobs, bool dated, string team)
    {
        var l = new List<Book>(); var rest = new List<(Book, Book)>(); string first = jobs.Count > 0 ? jobs[0] : team, career = days + "|" + first; var old = new List<Book>(); bool Held(string club) => Is(club, team) || jobs.Any(j => Is(j, club));
        foreach (var b in all) { string o = Owner(b.Career); if (o == "") old.Add(b); else if (dated || jobs.Count < 2 ? Is(o, first) : Held(o)) { career = b.Career; l.Add(b); } }
        foreach (var b in old)
        {
            int ours = b.Matches.Count(m => Held(m.Team)); if (b.Matches.Count > 0 && ours == 0) continue; if (ours == b.Matches.Count) { l.Add(b); continue; }
            var o = b.Copy(); o.File = ""; o.Matches.RemoveAll(m => !Held(m.Team)); var r = b.Copy(); r.Matches.RemoveAll(m => Held(m.Team));
            // a reading of the league doesn't say whose it was: it is that one's who played last before it, or nobody's where both did on one day. It is read again anyway
            int Before(Book q, int day) => q.Matches.FindLast(m => m.Day <= day)?.Day ?? 0;
            o.Leagues.RemoveAll(x => Before(o, x.Day) <= Before(r, x.Day)); r.Leagues.RemoveAll(x => Before(r, x.Day) <= Before(o, x.Day)); l.Add(o); rest.Add((o, r));
        }
        foreach (var b in l) b.Career = career; return (career, l, rest);
    }

    // They part where somebody goes back to an older save and plays on. So a book is held against what the save on
    // screen says was played: the first day on which the two differ. Nothing of the book from that day on is this save's. 0: they agree

    // all: what FM lists, the oldest first, with everything between its first and its last. team: whose list it is
    internal static int Parts(Book b, string team, IReadOnlyList<BookSeen> all, int today)
    {
        int at = int.MaxValue; var own = b.Matches.FindAll(m => Is(m.Team, team)); if (own.Count == 0) return 0;      // another club's matches of before a new job say nothing of this one's
        foreach (var f in all)
        {
            var m = own.Find(q => Same(q, f));
            if (m != null) { if (m.For != f.For || m.Against != f.Against) at = Math.Min(at, f.Day); }
            else if (f.Day > own[0].Day && f.Day <= own[^1].Day) at = Math.Min(at, f.Day);      // it was never played in the book's
        }
        if (all.Count > 0) foreach (var m in own) if (m.Day > all[0].Day && m.Day < today && !all.Any(f => Same(m, f))) at = Math.Min(at, m.Day);
        return at == int.MaxValue ? 0 : at;
    }

    // The last match, asked of FM once more: played again with the same score, its figures are others. What one of the two lacks says nothing
    internal static bool Replayed(BookMatch was, double[] us, double[] them)
    {
        bool Off(double[] a, double[] b) => Enumerable.Range(0, Math.Min(a.Length, b.Length)).Any(i => !double.IsNaN(a[i]) && !double.IsNaN(b[i]) && Math.Abs(a[i] - b[i]) > 0.0051);
        return Off(was.Us, us) || Off(was.Them, them);
    }

    // The book that fits this save best, and the day it parts from it (0: it doesn't). men: the players of the squad, for two books nothing else tells apart. null: none is of this career
    internal static (Book Book, int Parts) Pick(IEnumerable<Book> all, string career, string team, IReadOnlyList<BookSeen> fm, int today, IReadOnlyCollection<string> men)
    {
        int Met(Book b, int parts) => b.Matches.Count(m => (parts == 0 || m.Day < parts) && fm.Any(f => Same(m, f)));
        int Known(Book b) => b.Matches.FindLast(m => m.Day <= today && m.Men.Count > 0) is { } last ? last.Men.Count(p => men.Contains(p.Name)) : 0;
        return all.Where(b => b.Career == career && career != "").Select(b => (Book: b, Parts: Parts(b, team, fm, today)))
            .OrderBy(x => x.Parts == 0 ? 0 : 1).ThenByDescending(x => x.Parts).ThenByDescending(x => Met(x.Book, x.Parts)).ThenByDescending(x => Known(x.Book)).ThenByDescending(x => x.Book.Written).FirstOrDefault();
    }

    // What is left of a book for a save that parts from it on this day: a book of its own, and the other stays as it is
    internal static Book Part(Book b, int day)
    {
        var o = b.Copy(); o.Fork = day; o.File = ""; o.Written = 0; o.Matches.RemoveAll(m => m.Day >= day); o.Leagues.RemoveAll(l => l.Day >= day); return o;
    }

    // Which books of a career go once there are more than so many: those with the fewest matches of their own, the older first. Never the one in use
    internal static List<Book> Spare(IEnumerable<Book> all, Book mine, int most)
    {
        var l = all.Where(b => b.Career == mine.Career && b.File != mine.File).ToList();
        return l.OrderBy(b => b.Matches.Count(m => m.Day >= b.Fork)).ThenBy(b => b.Written).Take(Math.Max(0, l.Count + 1 - most)).ToList();
    }

    // Which of FM's matches are still to be read, in the order that never leaves a hole in the book when it is broken off: what came after its last, the oldest first; then what was
    // before its first, the newest first. An empty book begins with the newest
    internal static List<BookSeen> Missing(Book b, string team, IReadOnlyList<BookSeen> fm)
    {
        var own = b.Matches.FindAll(m => Is(m.Team, team)); var l = fm.Where(f => !own.Any(m => Same(m, f))).ToList(); if (own.Count == 0) return l.OrderByDescending(f => f.Day).ToList();
        return l.Where(f => f.Day >= own[0].Day).OrderBy(f => f.Day).Concat(l.Where(f => f.Day < own[0].Day).OrderByDescending(f => f.Day)).ToList();
    }
    // Matches FM gave too little of when they were read: once a session they are asked for again, the newest few
    internal static List<BookSeen> Thin(Book b, string team, IReadOnlyList<BookSeen> fm, int most) => b.Matches.Where(m => Is(m.Team, team) && m.Thin && fm.Any(f => Same(m, f))).OrderByDescending(m => m.Day).Take(most).Select(m => m.Seen).ToList();

    // How long he played. on, off: the minutes FM has (NaN: none); unsaid: he came on and FM doesn't say when. FM has no minutes of a past match, nor how long it was: a change well after the
    // 90th tells of extra time (one within stoppage time doesn't)
    internal static double Mins(bool began, bool unsaid, double on, double off, double whole)
    {
        if (unsaid || !began && !(on > 0)) return unsaid ? double.NaN : 0; return Math.Max(1, Math.Min(off > 0 ? off : whole, whole) - (began ? 0 : Math.Min(on, whole)));
    }
    internal static double Whole(IEnumerable<double> changes) => changes.Any(x => x > 96) ? 120 : 90;

    // How many of FM's past fixtures to ask for: all it has the first time, and after that those since the last look
    internal static int Back(int last, int today) => last <= 0 || today < last ? 70 : Math.Clamp((today - last) / 2 + 4, 6, 70);

    // The day FM turns the season, from what it says on a day: one that is over was the last turn, so the next is a year on. 0: it doesn't say
    internal static int Ends(int said, int today) { if (said <= 0 || Math.Abs(said - today) > 800) return 0; while (said < today) said = Day(Date(said).AddYears(1)); return said; }

    // ---- the league's readings --------------------------------------------------------------------------------------------------------------------------------

    private static double Minutes(Book b, BookLeague l) => l.Men.Select(m => Book.Of(m.V, b.LeagueKeys, "min")).Where(v => !double.IsNaN(v)).DefaultIfEmpty(0).Average();

    // Is this reading of another season than that one? By the day FM turns the season; where it doesn't say, by the players' minutes, which begin again
    internal static bool Turned(Book b, BookLeague was, BookLeague now) =>
        was.Ends > 0 && now.Ends > 0 ? now.Ends - was.Ends > 60 : Minutes(b, was) is > 0 and var m && Minutes(b, now) < m * 0.5;

    // Takes a reading in. False: the book has come further than this save (an older one was loaded), or the reading has nobody in it
    internal static bool Take(Book b, BookLeague now)
    {
        if (now.Men.Count == 0 && now.Clubs.Count == 0 || now.Day < b.Last) return false;
        if (b.Leagues.Count > 0)
        {
            var was = b.Leagues[^1];
            if (!Turned(b, was, now)) { now.Same = was.Same; if (Is(was.Comp, now.Comp)) { if (now.Ends == 0) now.Ends = was.Ends; b.Leagues[^1] = now; return true; } now.Same = true; }
        }
        b.Leagues.Add(now); return true;
    }

    // Whether the league is to be read again for the book's sake. Each reading Outlier makes for its pages is taken over anyway (every half hour): one more costs FM some 18,000 questions, so
    // only where the book's is well behind, or the season is about to turn and every day may be the last with its figures. left: days until then, negative: not known
    internal static bool Due(int day, int read, int left) => day > read && (read == 0 || day - read >= (left is >= 0 and <= 10 ? 3 : left < 0 ? 28 : 42));

    // ---- seasons --------------------------------------------------------------------------------------------------------------------------------------------------

    internal sealed class Season { public int From, To; public string Name = ""; public BookLeague League; public List<BookMatch> Matches = new(); }      // League: null where none was read

    // "2026/27"; a season that begins and ends within a year: "2026"
    internal static string Name(int first, int last) { var (a, b) = (Date(first), Date(last)); return a.Year == b.Year ? $"{a.Year}" : $"{b.Year - 1}/{b.Year % 100:00}"; }

    // The book's seasons, the oldest first, with the matches of each. today: what lies after it is another save's
    internal static List<Season> Seasons(Book b, int today)
    {
        var l = b.Leagues.Where(x => x.Day <= today).ToList(); var ms = b.Matches.Where(m => m.Day <= today).ToList(); var ends = new List<int>();
        for (int i = 0; i + 1 < l.Count; i++) if (!l[i + 1].Same) ends.Add(End(l[i], l[i + 1].Day, ms));
        // matches from before the first season that was read: a year back from its end, and so on
        int known = l.FirstOrDefault()?.Ends ?? 0; if (ends.Count > 0) known = ends[0]; if (known == 0 && ms.Count > 0) known = July(ms[^1].Day);
        for (int e = known - 365; ms.Count > 0 && e >= ms[0].Day; e -= 365) ends.Insert(0, e);
        var o = new List<Season>(); int from = 0;
        foreach (int end in ends.Append(int.MaxValue))
        {
            var s = new Season { Matches = ms.Where(m => m.Day >= from && m.Day <= end).ToList(), League = l.LastOrDefault(x => x.Day >= from && x.Day <= end) }; from = end == int.MaxValue ? from : end + 1;
            if (s.Matches.Count == 0 && s.League == null) continue;
            s.From = s.Matches.Count > 0 ? s.Matches[0].Day : s.League.Day; s.To = Math.Max(s.Matches.Count > 0 ? s.Matches[^1].Day : 0, s.League?.Day ?? 0);
            // named by where the season ends, as its last match so far may be in its first year
            int to = s.League?.Ends > 0 ? s.League.Ends : end != int.MaxValue ? end : July(s.To); s.Name = Name(Math.Min(s.From, to - 330), to); o.Add(s);
        }
        return o;
    }
    private static int July(int day) { var d = Date(day); return Day(new DateTime(d.Month > 6 ? d.Year + 1 : d.Year, 6, 30)); }
    // The last day of a season read before the next one was: FM's word for it, or the middle of the longest time without a match round the turn
    private static int End(BookLeague was, int next, List<BookMatch> ms)
    {
        if (was.Ends > 0) return was.Ends; var near = ms.Where(m => m.Day >= was.Day - 45 && m.Day <= next).Select(m => m.Day).Append(next).ToList(); int at = was.Day, best = 0;
        for (int i = 0; i + 1 < near.Count; i++) if (near[i + 1] - near[i] > best) (best, at) = (near[i + 1] - near[i], (near[i] + near[i + 1]) / 2);
        return at;
    }
}

// The book as a file: a mark, the version, a sum over the rest, then everything packed. Figures stand by column, each in the fewest places it needs (none, or thousandths), which packs well.
// Measured on a whole season (55 matches, 640 players of 20 clubs): SeasonBookTests
internal static class BookFile
{
    private const uint Mark = 0x534C4F52; internal const byte Version = 1; private const double Most = 9e12;

    internal static byte[] Write(Book b)
    {
        using var body = new MemoryStream(); var w = new BinaryWriter(body, Encoding.UTF8); var words = new Dictionary<string, int>();
        void Int(long v) => w.Write7BitEncodedInt64((v << 1) ^ (v >> 63));
        void Word(string s) { s ??= ""; if (words.TryGetValue(s, out int i)) { Int(i); return; } Int(-1); w.Write(s); words[s] = words.Count; }
        void Keys(List<string> l) { Int(l.Count); foreach (string s in l) Word(s); }
        void Rows(IReadOnlyList<double[]> rows, int n)
        {
            for (int k = 0; k < n; k++)
            {
                double At(int r) => k < rows[r].Length && Math.Abs(rows[r][k]) < Most ? rows[r][k] : double.NaN;
                int scale = 1; for (int r = 0; r < rows.Count; r++) if (At(r) is var v && !double.IsNaN(v) && v != Math.Floor(v)) { scale = 1000; break; }
                Int(scale); for (int r = 0; r < rows.Count; r++) { double v = At(r); if (double.IsNaN(v)) w.Write7BitEncodedInt64(0); else { long q = (long)Math.Round(v * scale); w.Write7BitEncodedInt64(((q << 1) ^ (q >> 63)) + 1); } }
            }
        }
        Word(b.Career); Int(b.Written); Int(b.Fork); Keys(b.TeamKeys); Keys(b.ManKeys); Keys(b.SetKeys); Keys(b.LeagueKeys);
        Int(b.Matches.Count); foreach (var m in b.Matches)
        {
            Int(m.Day); Word(m.Team); Word(m.Opp); Word(m.Comp); Word(m.Shape); Word(m.Tactic); Int((m.Home ? 1 : 0) | (m.Neutral ? 2 : 0)); Int(m.For); Int(m.Against); Int(m.Place); Int(m.Set.Length); Int(m.Men.Count);
            foreach (var p in m.Men) { Int(p.Rec); Word(p.Name); Int(p.Pos); Int(p.Role); Int(p.Began ? 1 : 0); Int(double.IsNaN(p.Mins) ? -1 : (long)p.Mins); }
        }
        Rows(b.Matches.SelectMany(m => new[] { m.Us, m.Them }).ToList(), b.TeamKeys.Count); Rows(b.Matches.Where(m => m.Set.Length > 0).Select(m => m.Set).ToList(), b.SetKeys.Count); Rows(b.Matches.SelectMany(m => m.Men).Select(p => p.V).ToList(), b.ManKeys.Count);
        Int(b.Leagues.Count); foreach (var l in b.Leagues)
        {
            Int(l.Day); Int(l.Ends); Word(l.Comp); Int(l.Same ? 1 : 0); var keys = l.Clubs.SelectMany(c => c.V.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList(); Keys(keys); Int(l.Clubs.Count); foreach (var c in l.Clubs) Word(c.Name);
            Rows(l.Clubs.Select(c => keys.Select(k => c.V.TryGetValue(k, out double v) ? v : double.NaN).ToArray()).ToList(), keys.Count);
            Int(l.Men.Count); foreach (var p in l.Men) { Int(p.Rec); Int(p.Club); Word(p.Name); } Rows(l.Men.Select(p => p.V).ToList(), b.LeagueKeys.Count);
        }
        w.Flush(); var plain = body.ToArray(); using var o = new MemoryStream(); var h = new BinaryWriter(o); h.Write(Mark); h.Write(Version); h.Write(Sum(plain)); h.Write(plain.Length); h.Flush();
        using (var z = new DeflateStream(o, CompressionLevel.Optimal, true)) z.Write(plain, 0, plain.Length); return o.ToArray();
    }

    // Anything but a whole and sound file of a version this Outlier knows throws
    internal static Book Read(byte[] file)
    {
        using var f = new MemoryStream(file); var h = new BinaryReader(f); if (file.Length < 13 || h.ReadUInt32() != Mark) throw new InvalidDataException("not a file of Outlier's"); int version = h.ReadByte(); if (version > Version) throw new InvalidDataException("written by a later Outlier");
        uint sum = h.ReadUInt32(); int size = h.ReadInt32(); if (size is < 0 or > 200_000_000) throw new InvalidDataException("damaged"); var plain = new byte[size];
        using (var z = new DeflateStream(f, CompressionMode.Decompress)) { int at = 0, n; while (at < size && (n = z.Read(plain, at, size - at)) > 0) at += n; if (at < size) throw new InvalidDataException("cut short"); } if (Sum(plain) != sum) throw new InvalidDataException("damaged");
        var r = new BinaryReader(new MemoryStream(plain), Encoding.UTF8); var words = new List<string>();
        long Int() { long v = r.Read7BitEncodedInt64(); return (long)((ulong)v >> 1) ^ -(v & 1); }
        int N() => (int)Int();
        string Word() { int i = N(); if (i >= 0) return words[i]; string s = r.ReadString(); words.Add(s); return s; }
        List<string> Keys() { int n = N(); var l = new List<string>(); while (n-- > 0) l.Add(Word()); return l; }
        List<double[]> Rows(int rows, int n)
        {
            var l = new List<double[]>(); for (int i = 0; i < rows; i++) l.Add(new double[n]);
            for (int k = 0; k < n; k++) { double scale = N(); for (int i = 0; i < rows; i++) { long v = r.Read7BitEncodedInt64(); if (v == 0) l[i][k] = double.NaN; else { v--; l[i][k] = ((long)((ulong)v >> 1) ^ -(v & 1)) / scale; } } }
            return l;
        }
        var b = new Book { Career = Word(), Written = Int(), Fork = N(), TeamKeys = Keys(), ManKeys = Keys(), SetKeys = Keys(), LeagueKeys = Keys() }; var set = new List<BookMatch>();
        for (int i = N(); i > 0; i--)
        {
            var m = new BookMatch { Day = N(), Team = Word(), Opp = Word(), Comp = Word(), Shape = Word(), Tactic = Word() }; int q = N(); m.Home = (q & 1) != 0; m.Neutral = (q & 2) != 0; m.For = N(); m.Against = N(); m.Place = N(); if (N() > 0) set.Add(m);
            for (int j = N(); j > 0; j--) { var p = new BookMan { Rec = N(), Name = Word(), Pos = N(), Role = Int(), Began = N() == 1, Mins = Int() }; if (p.Mins < 0) p.Mins = double.NaN; m.Men.Add(p); } b.Matches.Add(m);
        }
        var t = Rows(b.Matches.Count * 2, b.TeamKeys.Count); for (int i = 0; i < b.Matches.Count; i++) (b.Matches[i].Us, b.Matches[i].Them) = (t[2 * i], t[2 * i + 1]);
        var s = Rows(set.Count, b.SetKeys.Count); for (int i = 0; i < set.Count; i++) set[i].Set = s[i];
        var men = b.Matches.SelectMany(m => m.Men).ToList(); var v = Rows(men.Count, b.ManKeys.Count); for (int i = 0; i < men.Count; i++) men[i].V = v[i];
        for (int i = N(); i > 0; i--)
        {
            var l = new BookLeague { Day = N(), Ends = N(), Comp = Word(), Same = N() == 1 }; var keys = Keys(); for (int j = N(); j > 0; j--) l.Clubs.Add(new BookClub { Name = Word() });
            var c = Rows(l.Clubs.Count, keys.Count); for (int j = 0; j < c.Count; j++) for (int k = 0; k < keys.Count; k++) if (!double.IsNaN(c[j][k])) l.Clubs[j].V[keys[k]] = c[j][k];
            for (int j = N(); j > 0; j--) l.Men.Add(new BookPlayer { Rec = N(), Club = N(), Name = Word() }); var p = Rows(l.Men.Count, b.LeagueKeys.Count); for (int j = 0; j < p.Count; j++) l.Men[j].V = p[j]; b.Leagues.Add(l);
        }
        return b;
    }

    private static uint Sum(byte[] b) { uint h = 2166136261; foreach (byte x in b) h = (h ^ x) * 16777619; return h; }
}
