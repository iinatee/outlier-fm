using System;
using System.Linq;
using System.Runtime.InteropServices;
using static System.Globalization.CultureInfo;

namespace Outlier;

// The exact spot of every shot, from the match engine's own notes (ShotMemory.cs), for the two maps of shots (ShotMap.cs). A spot is only used where it agrees with FM's
// own counts by area (ShotFit.cs); what was found is written down beside those, so that a played match shows whether the spots are right. FM's memory is read, never written, and no code of FM's is touched. Every two seconds of a
// match. [Views] ShotSpots = false leaves it out. Log: "shotspots:", without a name.
internal static class ShotSpots
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
    [DllImport("kernel32.dll")] private static extern bool ReadProcessMemory(IntPtr process, IntPtr at, byte[] into, IntPtr size, out IntPtr read);
    // Windows reads for us: an address with nothing at it is an answer, not a crash
    private static bool Look(long at, byte[] into) => ReadProcessMemory(new IntPtr(-1), new IntPtr(at), into, new IntPtr(into.Length), out var n) && n.ToInt64() == into.Length;

    private static readonly ShotFit Fit = new(); private static string _fit = ""; private static MatchNow.Match _m; private static ShotMemory _mem; private static bool _off, _asked; private static float _next; private static int _notes, _told, _ended, _sum = -1; private static string _why = ""; private static long _which; private static string _found = ""; private static int _foundNotes; private static double _most;
    private static void Note(string s) { if (_notes++ < 160) Out.Line("shotspots: " + s); }
    private static string N(float v) => float.IsNaN(v) ? "-" : v.ToString("0.0", InvariantCulture);

    // Every frame of a match
    internal static void Tick(MatchNow.Match m, float now)
    {
        if (_off || now < _next) return; _next = now + 2;
        try
        {
            if (!_asked)
            {
                _asked = true; if (!Settings.On("ShotSpots")) { _off = true; return; }
                long file = GetModuleHandleW("game_plugin.dll").ToInt64(); if (file == 0 || !ShotMemory.Right(file, Look)) { _off = true; Note(file == 0 ? "the match engine's file isn't there" : "another version of the match engine: left alone"); return; }
                _mem = new ShotMemory(file, Look);
            }
            if (_m != m) { _m = m; _sum = -1; }
            long began = System.Diagnostics.Stopwatch.GetTimestamp(); bool ok = _mem.Look(); double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (ms > _most + 0.2) { _most = ms; Note($"a look took {ms.ToString("0.00", InvariantCulture)} ms, {_mem.Count} notes, {_mem.Left} left for the next"); }
            if (_mem.Which != _which) { _which = _mem.Which; _told = _ended = 0; _sum = -1; Note($"a match in place {_mem.Slot} ({_mem.How}; {_mem.Found}), pitch {N(2 * _mem.Wide)} by {N(2 * _mem.Long)}, {_mem.Count} notes, engine at {_mem.Slice}, page at {m.F.Minute}'"); }
            if (_mem.Found != _found && _foundNotes++ < 20) { _found = _mem.Found; Note($"{_found}, {(_mem.How == "" ? "none of them ours" : _mem.How)}, {_mem.Count} notes, engine at {_mem.Slice}, page at {m.F.Minute}'"); }
            if (_mem.Why != _why) { _why = _mem.Why; if (_why != "") Note(_why); } if (!ok) return;
            if (_mem.Shots.Count < _told) _told = _ended = 0;
            for (; _told < _mem.Shots.Count; _told++) { var s = _mem.Shots[_told]; Note($"shot {s.Key} at {s.Minute}:{s.Second:00} (slice {s.Slice}, engine {_mem.Slice}, page {m.F.Minute}'), kind {s.Kind}/{s.Under}, side {s.Side}, man {s.Man}, spot {N(s.X)} {N(s.Y)}, to {N(s.ToX)} {N(s.ToY)}, way {N(s.Far)}, flags {s.Flags:x}, xg {string.Join(" ", s.Xg.Select(v => v.ToString("0.###", InvariantCulture)))}"); }
            int ended = _mem.Shots.Count(s => s.End > 0); if (ended != _ended) { _ended = ended; Note("ends: " + string.Join(", ", _mem.Shots.Where(s => s.End > 0).TakeLast(6).Select(s => $"{s.Key} {End(s.End)} at slice {s.EndSlice} (tied {s.Tied})"))); }
            Compare(m); Fit.Take(_mem.Which, _mem.Wide, _mem.Long, _mem.Shots); if (Put(m.F, 1)) m.Mark("shots");
        }
        catch (Exception e) { _off = true; Note("off for this session: " + Hover.FirstLine(e.Message)); }
    }

    // FM has counted another one: its spot with it, not two seconds later
    internal static void At(MatchNow.Match m, float now) { _next = 0; Tick(m, now); }

    // The report of a match that is over, or at a break: the spots seen while it was played. Six shots that all lie right are no other match's
    internal static bool Past(NowFacts f)
    {
        if (_off || Fit.Which == 0) return false; try { return Put(f, 6); } catch (Exception e) { _off = true; Note("off for this session: " + Hover.FirstLine(e.Message)); return false; }
    }
    private static bool Put(NowFacts f, int least)
    {
        var h = f.Home.Log.All; var a = f.Away.Log.All; bool any = Fit.Place(h, a, least); string say = $"{h.Count(q => q.Exact)} of {h.Count} and {a.Count(q => q.Exact)} of {a.Count} with their spot, {Fit.Ways} ways fit" + (Fit.Sure is { } w ? $", home is side {w.Home}, {(w.Turned ? "turned" : "as it lies")}{(w.Kicks ? ", penalties apart" : "")}" : "");
        if (say != _fit && h.Count + a.Count > 0) { _fit = say; Note("maps: " + say); } return any;
    }

    internal static string End(int e) => e switch { 1 => "goal", 2 => "off target", 3 => "woodwork", 4 => "saved", 5 => "blocked", _ => "not known" };

    // Beside what FM counts, whenever FM's count has moved: which side is which, and which way is left, are what fits
    private static void Compare(MatchNow.Match m)
    {
        int fm = m.F.Home.Shots.Sum(q => q.N) + m.F.Away.Shots.Sum(q => q.N); if (fm == _sum || fm == 0) return; _sum = fm; var sides = _mem.Shots.Select(s => s.Side).Distinct().OrderBy(s => s).ToList();
        Note($"FM counts {m.F.Home.Shots.Sum(q => q.N)} and {m.F.Away.Shots.Sum(q => q.N)} at {m.F.Minute}', the engine noted {_mem.Shots.Count}: " + string.Join("; ", sides.Select(s => { var l = _mem.Shots.Where(q => q.Side == s && q.Kind == ShotMemory.Shot).ToList(); return $"side {s} {l.Count}, {l.Count(q => q.End == 1)} goals, apart as home {Off(l, m.F.Home, false)}/{Off(l, m.F.Home, true)}, as away {Off(l, m.F.Away, false)}/{Off(l, m.F.Away, true)}"; })));
    }
    private static int Off(System.Collections.Generic.List<EngineShot> l, NowSide s, bool turned) => ShotMemory.Apart(l, _mem.Wide, _mem.Long, turned, s.Shots, LastMatchPlan.Cells);
}
