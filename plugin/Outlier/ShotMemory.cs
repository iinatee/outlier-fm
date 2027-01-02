using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// One shot as FM's match engine wrote it down when it was taken. X, Y: where, in metres from the centre spot (X across the pitch, Y along it); ToX, ToY: where it was
// going, NaN without one; Far: its way to the goal line of the side that took it; Slice: FM's clock of the match, four to a second; Side, Man: the engine's own numbers;
// End: 1 goal, 2 off target, 3 woodwork, 4 saved, 5 blocked, 0 not known; Xg: what the engine measured for it, as it lies there
internal sealed class EngineShot { public int Key, Kind, Under, Slice, Minute, Second, Side, Man, Flags, End, EndSlice = -1; public float X, Y, ToX, ToY, Far; public float[] Xg = Array.Empty<float>(); public string Tied = ""; internal long At; internal int Looks; }

// FM's match engine notes every touch, pass and shot of a match with its spot. FM's pages only show the shots counted by thirteen areas, made from these notes. This
// reads the notes, and only reads: no code of FM's is called, held up or changed. look: reads that much at an address, false where there is nothing (ShotSpots.cs).
// The places are those of FM 27.2.1 (Stamp, Size); with any other file it never starts. No Unity or FM types (tests: ShotMemoryTests.cs)
internal sealed class ShotMemory
{
    internal const uint Stamp = 0x6b1bd38e, Size = 0x188ff000;                // the match engine's file, as its own head says
    internal const long Watched = 0x58c9890, Viewer = 0x5101b58, Match = 0x4ff0078, GameMatch = 0x4e58a48, Measured = 0x4ff0a68;      // from where the file lies: the list of matches being watched; then what each of them, a match (two kinds) and a measured shot begin with
    internal const int First = 0x10, Last = 0x18, Held = 0xf8, Notes = 0x14a78 + 0xf0, Clock = 0x15474, Now = 0x154fc, Pitch = 0x15408, HalfWide = 0x278, HalfLong = 0x27c;
    // The match being watched is a copy for the page: it never gets a note, and its clock stands still (log of 0.60.0). The one that is played hangs on the list of fixtures to play:
    // that list, and what it and a fixture played in full begin with; its three lists; in each fixture to play the fixture itself and the match. The page's copy says which fixture it is of
    internal const long Playing = 0x58c9720, Manager = 0x4e67d58, InFull = 0x4e67df8; internal const int Fixture = 0x08, Played = 0x50, Shown = 0x140, Other = 0x4c, MostFixtures = 600;
    internal static readonly int[] Lists = { 0x08, 0x20, 0x38 };
    internal const int AtATime = 256;                                         // notes of the list read in one piece: the whole of it, thousands every two seconds, would be much for .NET to clear away again
    internal const int Most = 60000, AtOnce = 250;                            // notes of a match; new ones at one look, so that none takes long
    internal const int Shot = 0x15, Chance = 0x17, Kick = 0x0b;               // a shot; the same one again when it is a good chance; a penalty

    private readonly Func<long, byte[], bool> _look; private readonly long _file;
    private readonly byte[] _one = new byte[0x70], _eight = new byte[8]; private readonly byte[] _piece = new byte[AtATime * 16];
    private readonly Dictionary<int, (int Kind, int Slice)> _seen = new();
    internal readonly List<EngineShot> Shots = new(); internal long Which; internal int Slot = -1, Count, Slice = -1, Left; internal float Wide, Long; internal string Why = "";

    internal ShotMemory(long file, Func<long, byte[], bool> look) { _file = file; _look = look; }

    // Whether it is the file these places are of
    internal static bool Right(long file, Func<long, byte[], bool> look)
    {
        var b = new byte[4]; if (!look(file + 0x3c, b)) return false; int pe = BitConverter.ToInt32(b); if (pe is < 0x40 or > 0x1000) return false;
        return look(file + pe + 8, b) && BitConverter.ToUInt32(b) == Stamp && look(file + pe + 0x50, b) && BitConverter.ToUInt32(b) == Size;
    }

    private long Long8(long at) => _look(at, _eight) ? BitConverter.ToInt64(_eight) : 0;
    private static bool Place(long at) => at is > 0x10000 and < 0x7fffffffffff && (at & 7) == 0;
    private int Int(long at) => _look(at, _eight) ? BitConverter.ToInt32(_eight) : int.MinValue;
    private float Num(long at) => _look(at, _eight) ? BitConverter.ToSingle(_eight) : float.NaN;
    private static bool On(float v, float most) => !float.IsNaN(v) && Math.Abs(v) <= most;

    // One look: what has come since the last. False: there is no match, or nothing in it that could be one (Why)
    internal bool Look()
    {
        long list = Long8(_file + Watched); if (!Place(list)) { Why = "no list of matches"; return false; } long from = Long8(list + First), to = Long8(list + Last); int n = Place(from) && to > from && to - from <= 16 * 16 ? (int)((to - from) / 16) : 0;
        for (int i = 0; i < n; i++)
        {
            long viewer = Long8(from + i * 16); if (!Place(viewer) || Long8(viewer) != _file + Viewer) continue; long copy = Long8(viewer + Held); if (!Place(copy) || !IsMatch(copy)) continue;
            long of = Long8(viewer + Shown); if (of != _of) { _of = of; _played = false; } Slot = i; long m = Real(of);
            if (m != 0) _played = true;
            // the match is over and put away: what was noted of it stays, the copy has nothing to add
            else if (_played) { Why = "the match played is gone"; return false; } else { m = copy; How = "the page's copy"; }
            if (m != Which) { Which = m; Clear(); } return Read(m);
        }
        Why = "no match"; return false;
    }
    private long _of; private bool _played;
    internal string How = "", Found = "";      // how the match was told from others, and what was there, for the log
    private bool IsMatch(long m) => Long8(m) - _file is Match or GameMatch;

    // The match that is played for this fixture, 0 without one: the fixture itself, else one with the same two numbers, else the only one there is (its spots must agree with FM's counts anyway: ShotFit)
    private long Real(long fixture)
    {
        long all = Long8(_file + Playing); if (!Place(all) || Long8(all) != _file + Manager) { Found = "no fixtures to play"; return 0; }
        var found = new List<(long Fixture, long Match)>(); var sizes = new int[Lists.Length]; int full = 0;
        for (int l = 0; l < Lists.Length; l++)
        {
            long from = Long8(all + Lists[l]), to = Long8(all + Lists[l] + 8), n = (to - from) / 8; if (!Place(from) || to <= from || (to - from) % 8 != 0 || n > 100000) continue; sizes[l] = (int)n;
            for (int i = 0; i < Math.Min(n, MostFixtures); i++)
            {
                long e = Long8(from + i * 8L); if (!Place(e) || Long8(e) != _file + InFull) continue; full++; long m = Long8(e + Played), f = Long8(e + Fixture); if (!Place(m) || !IsMatch(m) || found.Exists(q => q.Match == m)) continue; found.Add((f, m));
            }
        }
        long at = 0; How = "";
        if (Place(fixture)) { at = found.Find(q => q.Fixture == fixture).Match; How = "the same fixture"; if (at == 0) { var id = Numbers(fixture); at = id == null ? 0 : found.Find(q => Numbers(q.Fixture) == id).Match; How = "the fixture's numbers"; } }
        if (at == 0 && found.Count == 1) { at = found[0].Match; How = "the only one"; }
        Found = $"{string.Join("/", sizes)} fixtures to play, {full} in full, {found.Count} with a match"; return at;
    }
    private (int, int)? Numbers(long fixture) { if (!Place(fixture)) return null; long p = Long8(fixture + 8); if (!Place(p)) return null; int a = Int(p + 8), b = Int(fixture + Other); return a == int.MinValue || b == int.MinValue ? null : (a, b); }

    private void Clear() { _seen.Clear(); Shots.Clear(); Count = 0; Left = 0; Wide = Long = 0; }

    private bool Read(long m)
    {
        Slice = Int(m + Now); if (Long <= 0) { long p = Long8(m + Pitch); if (Place(p)) { Wide = Num(p + HalfWide); Long = Num(p + HalfLong); } if (!(Wide is > 20 and < 60) || !(Long is > 40 and < 75)) { Why = $"a pitch of {2 * Wide:0.#} by {2 * Long:0.#}"; Wide = Long = 0; return false; } }
        long from = Long8(m + Notes), to = Long8(m + Notes + 8); if (from == 0 && to == 0) { Why = "no notes yet"; return true; }
        long n = (to - from) / 16; if (!Place(from) || n < 0 || n > Most || (to - from) % 16 != 0) { Why = $"{n} notes"; return false; }
        // FM began anew under the same address: another match
        if (n < Count / 2 && Count > 40) Clear(); Count = (int)n; if (n == 0) return true;
        int fresh = 0; Left = 0; var b = _piece;
        for (int i = 0; i < n; i++)
        {
            int j = i % AtATime; if (j == 0) { int k = (int)Math.Min(AtATime, n - i); b = k == AtATime ? _piece : new byte[k * 16]; if (!_look(from + i * 16L, b)) { Why = "the notes moved"; return true; } }
            int key = BitConverter.ToInt32(b, j * 16); if (_seen.ContainsKey(key)) continue; if (fresh >= AtOnce) { Left++; continue; }
            long at = BitConverter.ToInt64(b, j * 16 + 8); if (!Place(at) || !_look(at, _one) || BitConverter.ToInt32(_one, 0x40) != key) continue; fresh++;
            _seen[key] = (_one[0x68], BitConverter.ToInt32(_one, 0x44)); if (Taken(key, at, _one) is { } s) Shots.Add(s);
        }
        foreach (var s in Shots) if (s.End == 0 && s.Looks < 400) { s.Looks++; Ended(s); }
        Why = ""; return true;
    }

    private EngineShot Taken(int key, long at, byte[] b)
    {
        int kind = b[0x68]; if (kind is not (Shot or Kick)) return null; float F(int o) => BitConverter.ToSingle(b, o); float x = F(0), y = F(4); if (!On(x, Wide + 3) || !On(y, Long + 3)) return null;
        var s = new EngineShot { Key = key, At = at, Kind = kind, Under = b[0x69], X = x, Y = y, ToX = F(0x10), ToY = F(0x14), Far = F(0x60), Flags = BitConverter.ToInt32(b, 0x64), Slice = BitConverter.ToInt32(b, 0x44), Side = b[0x6a], Man = b[0x6b], Minute = b[0x6c], Second = b[0x6d] };
        if (!On(s.ToX, 200) || !On(s.ToY, 200) || s.ToX == 0 && s.ToY == 0) s.ToX = s.ToY = float.NaN; Weigh(s, b); return s;
    }

    // its xG lies in one of the things hung on the note
    private void Weigh(EngineShot s, byte[] b)
    {
        long from = BitConverter.ToInt64(b, 0x48), to = BitConverter.ToInt64(b, 0x50); if (!Place(from) || to <= from || to - from > 64) return; var d = new byte[0x38];
        for (long a = from; a < to; a += 8) { long p = Long8(a); if (!Place(p) || Long8(p) != _file + Measured || !_look(p, d)) continue; s.Xg = Enumerable.Range(2, 11).Select(i => BitConverter.ToSingle(d, i * 4)).ToArray(); return; }
    }

    // what came of it is the first end that is noted after it and before the next shot. Each note also hangs together with up to four others: for the log, which of those it is
    private void Ended(EngineShot s)
    {
        if (!_look(s.At, _one) || BitConverter.ToInt32(_one, 0x40) != s.Key) return; if (s.Xg.Length == 0) Weigh(s, _one);
        s.Tied = string.Join(" ", new[] { 0x20, 0x28, 0x30, 0x38 }.Select(o => { long id = BitConverter.ToInt64(_one, o); int k = Place(id) ? Int(id + 4) : -1; return k < 0 ? "-" : _seen.TryGetValue(k, out var q) ? $"{k}:{q.Kind}" : $"{k}"; }));
        for (int k = s.Key + 1; k < s.Key + 200 && _seen.TryGetValue(k, out var q); k++) { if (q.Kind is Shot or Kick && q.Slice > s.Slice) return; if (q.Kind is >= 1 and <= 5) { s.End = q.Kind; s.EndSlice = q.Slice; return; } }
    }

    // ---- where it was, as it is drawn: the goal they shoot at is at the top. Across from the left, 0 to 68; Down from the goal line
    internal static (float Across, float Down) Drawn(EngineShot s, float wide, float @long, bool turned)
    {
        float x = s.Y >= 0 ? s.X : -s.X; if (turned) x = -x; return ((x + wide) * 34 / wide, @long - Math.Abs(s.Y));
    }

    // FM's area that spot is in, or -1
    internal static int Cell(float across, float down, IReadOnlyList<(float X, float Y, float W, float H)> cells)
    {
        across = Math.Clamp(across, 0, 67.99f); down = Math.Max(0, down); for (int i = 0; i < cells.Count; i++) { var c = cells[i]; if (across >= c.X && across < c.X + c.W && down >= c.Y && down < c.Y + c.H) return i; } return down >= 31.5f ? cells.Count - 1 : -1;
    }

    // How many shots FM counts in another area than our spots lie in: 0 when the two agree
    internal static int Apart(IEnumerable<EngineShot> shots, float wide, float @long, bool turned, IReadOnlyList<(int N, double Xg)> fm, IReadOnlyList<(float X, float Y, float W, float H)> cells)
    {
        var n = new int[cells.Count]; int lost = 0; foreach (var s in shots) { var (a, d) = Drawn(s, wide, @long, turned); int c = Cell(a, d, cells); if (c < 0) lost++; else n[c]++; } int off = 0; for (int i = 0; i < n.Length; i++) off += Math.Abs(n[i] - fm[i].N); return lost + off;
    }
}
