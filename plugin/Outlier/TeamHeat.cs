using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The two teams' heat maps of a match, read from FM for Last Match (LastMatch.cs draws them). FM answers for one player at a time, by the
// names its own pages give beside the ask (fixture.HomeHeatMap with person and possessionmode; both teams have their list of players in
// the fixture). A player's map is 6,500 values: one is asked for at a time and the next once it has come, FM's own function puts it
// together (FMHeatMap.BuildGrid), and it is added up in the frame it comes. What is read stays for the session's last matches; FM's are
// let go at once. Logged as "teamheat:".
internal static class TeamHeat
{
    internal sealed class Side
    {
        public readonly TeamHeatPlan Plan = new();
        public List<TypedValue> Men;
        public int Next, Came;
        public bool Done;
        public float[] Cells;                                                 // the added up map as it lies on the screen
        public bool Any => Cells != null;
        public readonly Phase[] Phases = { new(), new(), new() };             // each player's own map, for the opened graph: the match, with the ball, without it
        private Texture2D _picture; private uint _rgb; private Task<byte[]> _making; private uint _makes;
        // In this colour. Worked out beside the game (0.4 million dots); until it is there the last one stands, or none
        public Texture2D Picture(uint rgb, Match m)
        {
            if (Cells == null || _picture != null && _rgb == rgb) return _picture;
            if (_making == null)
            {
                var cells = Cells; int rows = Plan.Across, cols = Plan.Along; _makes = rgb;
                _making = Task.Run(() => TeamHeatPlan.Picture(cells, rows, cols, rgb));
                if (!m.Making.Contains(this)) m.Making.Add(this);
            }
            return _picture;
        }
        // True when it is over
        public unsafe bool Made(Match m)
        {
            if (_making == null) return true;
            if (!_making.IsCompleted) return false;
            var dots = _making.IsFaulted ? null : _making.Result; _making = null;
            if (dots == null) { Cells = null; m.Version++; return true; }
            var t = new Texture2D(Plan.Along * TeamHeatPlan.Fine, Plan.Across * TeamHeatPlan.Fine, TextureFormat.RGBA32, false, false)
                { name = "olr-teamheat", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            fixed (byte* p = dots) t.LoadRawTextureData((IntPtr)p, dots.Length);                 // 1.7 MB: not copied into an array of the game's first
            t.Apply(false, true);
            Free(); _picture = t; _rgb = _makes; m.Version++;
            return true;
        }
        public void Free() { if (_picture != null) UnityEngine.Object.Destroy(_picture); _picture = null; }
    }

    // 6.5 KB a player: his map a byte to a cell
    internal sealed class Phase
    {
        public byte[][] Grids; public int Next, Came; public bool Done; public float SentAt;
        public void Put(int i, int all, float[] grid) { Grids ??= new byte[all][]; if (i >= Grids.Length) return; var b = new byte[grid.Length]; for (int k = 0; k < b.Length; k++) b[k] = grid[k] > 0f ? (byte)Math.Clamp((int)MathF.Ceiling(grid[k] * 255f), 1, 255) : (byte)0; Grids[i] = b; }
    }

    internal sealed class Match
    {
        public int Key, Version;                                              // Version: something new to draw
        public TypedValue Fixture;
        public readonly Side Home = new(), Away = new();
        public readonly List<Side> Making = new();
        public bool OursHome, Given;                                          // Given: FM has no maps of this match, or not in time
        public readonly MatchGoals Goals = new();
        public ClubAsk A, B; public float Born = -1f, SentAt; public bool Listed;
        public Side Of(bool home) => home ? Home : Away;
    }

    private const int Keep = 6;
    private const float Patient = 6f, Slow = 0.6f;                            // for a match's lists; for one player
    private static readonly List<Match> Known = new();                        // the last asked for at the end
    private static int _faults, _notes;
    private static bool Off => _faults >= 4;

    public static void NewSave() { foreach (var m in Known) { m.A?.End(); m.B?.End(); m.Goals.End(); m.Home.Free(); m.Away.Free(); } Known.Clear(); }

    // The match a graph of Last Match is of; null when it can't be told
    public static Match Find(VisualElement graph)
    {
        if (Off) return null;
        try
        {
            var v = Fm.Rewrap(Fm.Context(graph, "fixture", out _, true));
            var id = v?.Get()?.TryCast<InteropReference>();
            if (id == null) return null;
            int key = id.GetHashCode();
            for (int i = Known.Count - 1; i >= 0; i--)
                if (Known[i].Key == key)
                {
                    var had = Known[i];
                    if (i < Known.Count - 1) { Known.RemoveAt(i); Known.Add(had); }
                    return had;
                }
            while (Known.Count >= Keep) { var old = Known[0]; Known.RemoveAt(0); old.A?.End(); old.B?.End(); old.Goals.End(); old.Home.Free(); old.Away.Free(); }
            var m = new Match { Key = key, Fixture = v, OursHome = true };
            Known.Add(m);
            return m;
        }
        catch (Exception x) { Fault("match", x); return null; }
    }

    public static void Tick(float now)
    {
        if (Known.Count == 0 || Off) return;
        var m = Known[^1];                                                    // the one on the screen
        for (int i = m.Making.Count - 1; i >= 0; i--)
            try { if (m.Making[i].Made(m)) { m.Making.RemoveAt(i); break; } }      // one picture a frame
            catch (Exception x) { m.Making.RemoveAt(i); Fault("picture", x); }
        if (m.Given || m.Home.Done && m.Away.Done) return;
        try { Step(m, now); }
        catch (Exception x) { Fault("read", x); m.A?.End(); m.Given = true; m.Version++; }
    }

    private static void Step(Match m, float now)
    {
        if (m.A == null)
        {
            if (!ClubOurs.Who(now) || ClubOurs.Human == null) { if (m.Born < 0f) m.Born = now; if (now - m.Born > Patient) Give(m, "nobody to ask for"); return; }
            m.Born = now;
            m.A = new ClubAsk("teamheat") { Stays = true };
            m.A.At = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", m.Fixture), ("possessionmode", TypedValue.Create(0)));
            m.A.List(m.Fixture, "HeatMapHomeTeamPlayerList", l => { if (l.Count > 0) m.Home.Men ??= l; }, most: 30);
            m.A.List(m.Fixture, "HeatMapAwayTeamPlayerList", l => { if (l.Count > 0) m.Away.Men ??= l; }, most: 30);
        }
        m.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2000);
        if (!m.Listed)
        {
            if (m.Home.Men == null || m.Away.Men == null) { if (now - m.Born > Patient) Give(m, $"no players: {m.Home.Men?.Count ?? 0} and {m.Away.Men?.Count ?? 0}"); return; }
            m.Listed = true;
        }
        var s = m.Of(m.OursHome); bool home = m.OursHome;                    // ours first
        if (s.Done) { home = !home; s = m.Of(home); }
        if (s.Next > s.Came && now - m.SentAt < Slow) return;                 // on its way
        if (s.Next < s.Men.Count) { Send(m, s, home, s.Next++, now); return; }
        if (s.Next > s.Came && now - m.SentAt < 3f * Slow) return;            // the last ones
        s.Cells = s.Plan.Lying(); s.Done = true; m.Version++;
        bool all = m.Home.Done && m.Away.Done;
        if (all)
        {
            m.A.End();
            if (!m.Home.Any && !m.Away.Any) { Give(m, "every map empty"); return; }
        }
        if (_notes++ < 12) Out.Line($"teamheat: {(home == m.OursHome ? "our" : "their")} {s.Plan.Players} players of {s.Men.Count} added up, {s.Came} maps came, {s.Plan.Across}x{s.Plan.Along}{(s.Plan.Turned ? ", turned round" : "")}, {(now - m.Born) * 1000f:0} ms after the page asked, at most {_most:0.0} ms for one");
    }

    private static double _most;

    private static void Send(Match m, Side s, bool home, int i, float now)
    {
        m.SentAt = now;
        // a place of its own: FM shares one answer between asks that have the same names beside them
        var at = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", m.Fixture), ("person", s.Men[i]), ("possessionmode", TypedValue.Create(0)));
        bool had = false;
        m.A.Ask(m.Fixture, (home ? "HomeHeatMap" : "AwayHeatMap") + ".SubjectTeamPlayerData", v =>
        {
            if (had || s.Done) return;                                        // FM may say the same again
            long from = Stopwatch.GetTimestamp();
            var grid = Read(v, out int across, out int along);
            if (grid == null) return;
            had = true; s.Came++;
            s.Plan.Add(grid, across, along); s.Phases[0].Put(i, s.Men.Count, grid);
            _most = Math.Max(_most, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
        }, true, at);
        m.A.Pump(Stopwatch.GetTimestamp());
    }

    // The players' maps of one phase alone (1 with the ball, 2 without it), asked for while the graph is open, one at a time as above.
    // Called in each frame; true when all that FM has of them is there
    public static bool Ask(Match m, bool home, int phase, float now)
    {
        var s = m.Of(home);
        if (Off || m.Given || phase == 0 && s.Done) return true;
        if (!s.Done || s.Men == null) return false;
        var p = s.Phases[phase];
        if (p.Done) return true;
        if (p.Next > p.Came && now - p.SentAt < (p.Next < s.Men.Count ? Slow : 3f * Slow)) return false;
        if (p.Next >= s.Men.Count)
        {
            p.Done = true; m.Version++;
            if (_notes++ < 24) Out.Line($"teamheat: {(home == m.OursHome ? "our" : "their")} players {(phase == 1 ? "with" : "without")} the ball: {p.Came} maps of {s.Men.Count}");
            return true;
        }
        int i = p.Next++; p.SentAt = now; m.B ??= new ClubAsk("teamheat") { Stays = true };
        var at = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", m.Fixture), ("person", s.Men[i]), ("possessionmode", TypedValue.Create(phase)));
        bool had = false;
        m.B.Ask(m.Fixture, (home ? "HomeHeatMap" : "AwayHeatMap") + ".SubjectTeamPlayerData", v =>
        {
            if (had || Read(v, out _, out _) is not { } grid) return;
            had = true; p.Came++; p.Put(i, s.Men.Count, grid);
        }, true, at);
        m.B.Pump(Stopwatch.GetTimestamp());
        return false;
    }

    // FM's rows of values as one block of numbers. An array of two dimensions has no type in the interop DLLs: its size and what it holds
    // are read as they lie there (16 bytes of head, where its sizes are, how many it holds, then the values; seen in the owner's 0.7.58 log)
    internal static float[] Read(TypedValue v, out int across, out int along)
    {
        across = along = 0;
        var rows = v?.Get()?.TryCast<Il2CppSystem.Collections.Generic.List<TypedValue>>();
        if (rows == null || rows.Count < 2) return null;
        var g = FMHeatMap.BuildGrid(rows);
        if (g == null) return null;
        IntPtr p = g.Pointer;
        string kind = Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(IL2CPP.il2cpp_object_get_class(p))) ?? "";
        if (kind != "Single[,]") throw new InvalidOperationException("FM's map is a " + kind);
        IntPtr bounds = Marshal.ReadIntPtr(p, 16); long n = Marshal.ReadInt64(p, 24);
        if (bounds == IntPtr.Zero || n < 4 || n > 100000) return null;
        long a = Marshal.ReadInt64(bounds, 0), l = Marshal.ReadInt64(bounds, 16);
        if (a < 2 || l < 2 || a * l != n) return null;
        var o = new float[n];
        Marshal.Copy(p + 32, o, 0, (int)n);
        GC.KeepAlive(g);
        across = (int)a; along = (int)l;
        return o;
    }

    private static void Give(Match m, string why)
    {
        m.Given = true; m.Version++; m.A?.End();
        if (_notes++ < 12) Out.Line($"teamheat: FM's own graphs stay for this match: {why}");
    }

    private static void Fault(string where, Exception x)
    {
        if (_faults++ < 4) Out.Line($"teamheat: {where}: {Settings.FirstLine(x.Message)}");
    }
}
