using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Outlier;

// 0.7.66: Outlier's first use of each feature cost milliseconds that later uses don't (B63/B64 logs: the first hover
// card's strip 11.7 ms against 0.6 to 1.0 ms for every later card; census checks of 3 to 28 ms on element kinds seen for
// the first time, with no garbage collection on the hitch lines; first Data Hub frames of keyfindings 23.4, sections
// 18.3, projection 10.9 ms). That fits .NET compiling each method on its first call. So while FM starts up and shows its
// start screen (before a career is loaded, never in a match), Outlier's own methods are compiled ahead
// (RuntimeHelpers.PrepareMethod: compiles only, runs nothing), 1.5 ms a frame on the game's thread. Methods still
// waiting when the career loads compile on first call, as before. One "warm:" line when done.
internal static class Warm
{
    // 0.7.88 (Y2: in the 0.7.87 runs the first Youth Setup visit's look at FM's panel took 3.1 / 4.5 ms and the youth box's
    // first frame 3.9 / 4.1 ms, against 1.7 ms on a later visit): Outlier's own methods were compiled ahead, but not the
    // interop methods they call (FM's and Unity's code as Il2CppInterop wraps it), which .NET compiled on their first call.
    // Offline (Fm Skin/tools/jitwarm), Outlier calls 636 interop methods of 131 types; the 105 the youth code calls take
    // 7.4 ms to compile and their 19 types' static constructors 21 ms (StreamedListView's alone 3.9 to 4.3 ms, first met in
    // the youth panel's look). So each Outlier method's IL is read as it is compiled (IlCallees), and the interop methods it
    // calls and their types' static constructors are compiled ahead too, after Outlier's own. Compiled only: PrepareMethod
    // never runs a static constructor (checked on .NET 6.0.36 and 8.0.34, with tiering on and off), so no game class is
    // set up early by Outlier (an interop static constructor initialises its game class: that still happens on first use).
    private enum Kind : byte { Own, Interop, Cctor }
    private static List<(MethodBase M, RuntimeTypeHandle[] Inst, Kind K)> _todo;
    private static int _next, _done, _failed, _frames, _doneInterop, _doneCctor, _failedInterop, _shortIl, _generic;
    private static double _ms, _worst, _interopMs;
    private static string _worstName = "";
    private static bool _finished;
    private const double PerFrame = 1.5;
    private static readonly HashSet<(IntPtr, IntPtr)> SeenCallee = new();
    private static readonly HashSet<IntPtr> SeenType = new();
    private static readonly Dictionary<Assembly, bool> InteropAsm = new();
    private static readonly List<MethodBase> Found = new();
    private static readonly Func<MethodBase, bool> WantCallee = c => c.DeclaringType != null && IsInterop(c.DeclaringType.Assembly);
    private static readonly Action<MethodBase> AddFound = c => Found.Add(c);

    private static bool IsInterop(Assembly a)
    {
        if (a == null) return false;
        if (InteropAsm.TryGetValue(a, out bool yes)) return yes;
        yes = IlCallees.InteropAssembly(a, typeof(Warm).Assembly);
        InteropAsm[a] = yes;
        return yes;
    }

    // An Outlier method just compiled: the interop methods it calls, and their types' static constructors, join the list
    private static void QueueCallees(MethodBase m)
    {
        Found.Clear();
        if (!IlCallees.Read(m, WantCallee, AddFound)) _shortIl++;
        foreach (var c in Found)
        {
            var t = c.DeclaringType;
            if (c.IsGenericMethod || t.ContainsGenericParameters) { _generic++; continue; }   // a generic method: left to its first call
            if (!SeenCallee.Add((c.MethodHandle.Value, t.TypeHandle.Value))) continue;
            RuntimeTypeHandle[] inst = null;
            try { inst = IlCallees.Instantiation(t); } catch { }
            if (!c.IsAbstract) _todo.Add((c, inst, Kind.Interop));
            if (SeenType.Add(t.TypeHandle.Value))
            {
                ConstructorInfo ti = null;
                try { ti = t.TypeInitializer; } catch { }
                if (ti != null) _todo.Add((ti, inst, Kind.Cctor));
            }
        }
    }
    // start-up, match and file code, and Outlier's IL2CPP-registered component: left to compile on first call
    private static readonly HashSet<string> Skip = new()
    {
        "Plugin", "Runner", "Warm", "InstallCheck", "LayoutGuard", "LayoutGuardFm", "MatchMode", "MatchLoadFade", "HeatProbe", "Out",
    };

    private static void Collect()
    {
        _todo = new List<(MethodBase, RuntimeTypeHandle[], Kind)>();
        Type[] types;
        try { types = typeof(Warm).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, x => x != null); }
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        foreach (var t in types)
        {
            if (t.ContainsGenericParameters || t.IsInterface) continue;
            var outer = t;
            while (outer.DeclaringType != null) outer = outer.DeclaringType;
            if (Skip.Contains(outer.Name)) continue;
            if (typeof(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase).IsAssignableFrom(t)) continue;
            foreach (var m in t.GetMethods(all))
            {
                if (m.IsAbstract || m.ContainsGenericParameters) continue;
                if ((m.MethodImplementationFlags & MethodImplAttributes.InternalCall) != 0 || (m.Attributes & MethodAttributes.PinvokeImpl) != 0) continue;
                _todo.Add((m, null, Kind.Own));
            }
            foreach (var c in t.GetConstructors(all))
                if (!c.IsStatic) _todo.Add((c, null, Kind.Own));   // Outlier's static constructors run on first use, never ahead
        }
    }

    // Each frame; idle = no career loaded yet and no match.
    public static void Tick(bool idle)
    {
        if (_finished || !idle) return;
        if (_todo == null)
        {
            StartExercise();   // first: a quick career load still finds it done
            try { Collect(); }
            catch (Exception e) { _finished = true; Release(); Out.Line("warm: could not list Outlier's methods: " + e.Message); return; }
        }
        if (_next < _todo.Count)
        {
            long until = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * PerFrame / 1000.0);
            _frames++;
            while (_next < _todo.Count)
            {
                var (m, inst, k) = _todo[_next++];
                long a = Stopwatch.GetTimestamp();
                bool ok;
                try
                {
                    if (inst != null) RuntimeHelpers.PrepareMethod(m.MethodHandle, inst); else RuntimeHelpers.PrepareMethod(m.MethodHandle);
                    ok = true;
                }
                catch { ok = false; }
                if (k == Kind.Own) { if (ok) _done++; else _failed++; }
                else if (ok) { if (k == Kind.Cctor) _doneCctor++; else _doneInterop++; }
                else _failedInterop++;
                double ms = (Stopwatch.GetTimestamp() - a) * 1000.0 / Stopwatch.Frequency;
                _ms += ms;
                if (k != Kind.Own) _interopMs += ms;
                if (ms > _worst) { _worst = ms; _worstName = m.DeclaringType?.Name + "." + m.Name; }
                // the interop methods this one calls join the list (read once, from the method as compiled)
                if (k == Kind.Own) { try { QueueCallees(m); } catch { _shortIl++; } }
                if (Stopwatch.GetTimestamp() > until) return;
            }
        }
        string ex = _exercise;
        if (ex == null) return;   // the youth code's thread is still at it (a few milliseconds): the line waits
        _finished = true;
        Out.Line($"warm: {_done} of Outlier's methods, then {_doneInterop} interop methods they call and {_doneCctor} of their types' static constructors " +
                 $"compiled ahead (not run) in {_ms:0} ms ({_interopMs:0} of them for the interop code) over {_frames} frames ({_failed} of Outlier's " +
                 $"and {_failedInterop} interop could not be; {_generic} generic calls left; IL not read to its end in {_shortIl}; slowest {_worst:0.0} ms: {_worstName}); " + ex);
        Release();
    }

    // 0.7.88 (review): once done, the list and the sets that built it are let go (a few thousand entries kept for the session)
    private static void Release()
    {
        _todo = null;
        SeenCallee.Clear(); SeenCallee.TrimExcess();
        SeenType.Clear(); SeenType.TrimExcess();
        InteropAsm.Clear(); InteropAsm.TrimExcess();
        Found.Clear(); Found.TrimExcess();
    }

    // 0.7.87 (0.7.86 run, Y2): compiling a method ahead leaves out the generic code it calls for Outlier's own value types
    // (lists and maps of a struct), which .NET compiles on first use: the youth table's read end took 4.0 / 4.3 ms in a
    // frame at the first Youth Setup visit. Pure code that does so is run once at the start screen, on made-up data, on a
    // thread of its own (code review: about 15 ms offline, a whole frame on the game's thread; compiled code serves every
    // thread). It never touches FM's or Unity's objects and never writes the log itself (BepInEx passes log lines on to
    // Unity's log): the game's thread writes its line.
    private static volatile string _exercise;

    private static void StartExercise()
    {
        try
        {
            var t = new Thread(() =>
            {
                long a = Stopwatch.GetTimestamp();
                string note;
                try
                {
                    YouthRank.Exercise();
                    Insight.Exercise();   // 0.9.2: the Data Hub graphs' plans and layout, the same way
                    OverPlan.Exercise(); CompStatsPlan.Exercise();   // after 0.16: a competition's stats pages, whose first drawing took some 50 ms uncompiled
                    ContinuePlan.Exercise();   // for 0.18: the Continue pop-up
                    RoleShape.Exercise();   // for 0.21.1: a role's run, whose first opening held up a frame (18.6 ms in 0.20, 8.4 in 0.21.0)
                    note = $"youth table, Data Hub graph and competition stats and role run code run once in {(Stopwatch.GetTimestamp() - a) * 1000.0 / Stopwatch.Frequency:0.0} ms on its own thread";
                }
                catch (Exception e) { note = "youth table code not run: " + e.GetType().Name + ": " + e.Message; }
                _exercise = note;
            }) { IsBackground = true, Name = "Outlier warm", Priority = ThreadPriority.BelowNormal };
            t.Start();
        }
        catch (Exception e) { _exercise = "youth table code not run (no thread): " + e.Message; }
    }

    // For the log when a career loads before the work is done.
    public static string State => (_finished ? "done" : _todo == null ? "not started" : $"{_next} of {_todo.Count} methods") +
                                  (_todo != null && _exercise == null ? ", youth table code still running" : "");
}
