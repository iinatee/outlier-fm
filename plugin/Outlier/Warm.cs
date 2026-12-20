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
    private static List<MethodBase> _todo;
    private static int _next, _done, _failed, _frames;
    private static double _ms, _worst;
    private static string _worstName = "";
    private static bool _finished;
    private const double PerFrame = 1.5;
    // start-up, match and file code, and Outlier's IL2CPP-registered component: left to compile on first call
    private static readonly HashSet<string> Skip = new()
    {
        "Plugin", "Runner", "Warm", "InstallCheck", "LayoutGuard", "LayoutGuardFm", "MatchMode", "MatchLoadFade", "HeatProbe", "Out",
    };

    private static void Collect()
    {
        _todo = new List<MethodBase>();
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
                _todo.Add(m);
            }
            foreach (var c in t.GetConstructors(all))
                if (!c.IsStatic) _todo.Add(c);   // static constructors run on first use, never ahead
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
            catch (Exception e) { _finished = true; Out.Line("warm: could not list Outlier's methods: " + e.Message); return; }
        }
        if (_next < _todo.Count)
        {
            long until = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * PerFrame / 1000.0);
            _frames++;
            while (_next < _todo.Count)
            {
                var m = _todo[_next++];
                long a = Stopwatch.GetTimestamp();
                try { RuntimeHelpers.PrepareMethod(m.MethodHandle); _done++; }
                catch { _failed++; }
                double ms = (Stopwatch.GetTimestamp() - a) * 1000.0 / Stopwatch.Frequency;
                _ms += ms;
                if (ms > _worst) { _worst = ms; _worstName = m.DeclaringType?.Name + "." + m.Name; }
                if (Stopwatch.GetTimestamp() > until) return;
            }
        }
        string ex = _exercise;
        if (ex == null) return;   // the youth code's thread is still at it (a few milliseconds): the line waits
        _finished = true;
        Out.Line($"warm: {_done} of Outlier's methods compiled ahead in {_ms:0} ms over {_frames} frames ({_failed} could not be; slowest {_worst:0.0} ms: {_worstName}); " + ex);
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
                    note = $"youth table code run once in {(Stopwatch.GetTimestamp() - a) * 1000.0 / Stopwatch.Frequency:0.0} ms on its own thread";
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
