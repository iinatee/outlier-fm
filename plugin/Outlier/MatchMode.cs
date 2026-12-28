using System;
using FM.Match;
using FM.UI;
using HarmonyLib;
using SI.Core;
using UnityEngine;

namespace Outlier;

// The owner 22:32 on B59: "It's the in-game performance. It's still jittery." While a match is on, Outlier runs only its
// match work: Probe.Tick skips every game-world part (screen scans, Data Hub views, the league read, colour checks), and
// the census walk only looks for the match's Key Statistics tables, at most 0.25 ms a frame and once every 10 s.
// The match = FM's MatchPlaybackController, a MonoBehaviour that lives for the match scene: its Start turns match mode
// on; OnDestroy, ExitMatchScene, LeaveMatch or Shutdown turn it off, and twice a second the controller is checked
// (destroyed or disabled = off), so a missed hook can never leave Outlier's views off in the game world.
// The cost is measured, not guessed: one "perf: match" line a minute and one for the whole match (frames, Outlier's
// average and worst ms a frame, game frames over 80 ms and what Outlier did in the frame before each).
internal static class MatchMode
{
    public static bool Live { get; private set; }
    public static float EndedAt { get; private set; } = -1000f;   // 0.7.78: when the last match ended (realtimeSinceStartup)
    public static bool Hooked { get; private set; }   // 0.7.78: FM's match start is watched (Live can be trusted)
    private static MatchPlaybackController _ctl;
    private static float _checkAt, _since, _minuteAt;
    private static int _notes, _minuteNotes;

    // per minute and per match: frames, Outlier's ms, game hitches
    private sealed class Acc
    {
        public int Frames, Hitches;
        public double OutSum, OutMax, HitchMax, OutBeforeHitchMax;
        public string OutMaxTop = "";
        public void Clear() { Frames = Hitches = 0; OutSum = OutMax = HitchMax = OutBeforeHitchMax = 0; OutMaxTop = ""; }
        // 0.7.79: the frame's slowest parts as text only for a new worst frame (it was made every frame)
        public void Add(float dt, double prevOutMs, double outMs, Func<string> top)
        {
            Frames++;
            OutSum += outMs;
            if (outMs > OutMax) { OutMax = outMs; OutMaxTop = top(); }
            if (dt > 0.08f)
            {
                Hitches++;
                if (dt * 1000.0 > HitchMax) HitchMax = dt * 1000.0;
                if (prevOutMs > OutBeforeHitchMax) OutBeforeHitchMax = prevOutMs;
            }
        }
        public string Text() => Frames == 0 ? "no frames" :
            $"{Frames} frames, Outlier {OutSum / Frames:0.000} ms a frame on average, worst {OutMax:0.00} ms{(OutMaxTop.Length > 0 ? " (" + OutMaxTop + ")" : "")}; game frames over 80 ms: {Hitches}{(Hitches > 0 ? $" (worst {HitchMax:0} ms, Outlier at most {OutBeforeHitchMax:0.00} ms in the frame before)" : "")}";
    }
    private static readonly Acc Minute = new(), Whole = new();

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(MatchPlaybackController), "Start"), postfix: new HarmonyMethod(typeof(MatchMode), nameof(StartPostfix)));
            Hooked = true;
            Out.Line("match: watching for FM's match (while one is on, Outlier runs only its match work)");
        }
        catch (Exception e) { Out.Line("match: could not watch FM's match; game-world work keeps running in matches: " + e.Message); return; }
        foreach (var m in new[] { "OnDestroy", "ExitMatchScene", "LeaveMatch", "Shutdown" })
        {
            try { h.Patch(AccessTools.Method(typeof(MatchPlaybackController), m), prefix: new HarmonyMethod(typeof(MatchMode), nameof(EndPrefix))); }
            catch (Exception e) { Out.Line($"match: {m} not watched ({e.Message}); the twice-a-second check ends match mode"); }
        }
        try { h.Patch(AccessTools.PropertySetter(typeof(AdaptiveLayoutsDataHandler), nameof(AdaptiveLayoutsDataHandler.UseMatchScaleSetting)), prefix: new HarmonyMethod(typeof(MatchMode), nameof(ScalePrefix))); }
        catch (Exception e) { Out.Line($"match: FM's switch for a match's own size not watched ({e.Message}); it is looked at twice a second"); }
    }

    // ---- the size of a match's interface (0.21) ---------------------------------------------------------------------------------------------------------------
    // The owner on 0.20, 24 Dec 2026: "I don't understand why there's such a difference between the zoom of this, and the between-highlight menu. The
    // scale of the UI should be the same as the out of match menus." FM has two sizes, one for the menus and one for matches (Preferences), and a
    // switch between them that its match turns on as it begins and off as it ends: 2257 x 945 units on his screen outside of a match, 3237 x 1355
    // in it. The switch stays off, so a match has the menus' size, and Outlier's templates and pages are drawn for that. [Views] MatchScale.
    private static int _scaled;
    private static void ScalePrefix(ref bool value)
    {
        try { if (!value || !Settings.On("MatchScale")) return; value = false; if (_scaled++ < 6) Out.Line("match: FM would have gone over to a match's own interface size; it stays at the menus'"); } catch { }
    }
    // Should FM have got past that
    private static void Scale()
    {
        try
        {
            if (!Settings.On("MatchScale") || ManualSingleton<AdaptiveLayoutsDataHandler>.Instance is not { } sizes || !sizes.UseMatchScaleSetting) return;
            sizes.UseMatchScaleSetting = false; if (_scaled++ < 6) Out.Line("match: FM had a match's own interface size on; it is off again");
        }
        catch (Exception e) { if (_scaled++ < 6) Out.Line("match: the interface size: " + Settings.FirstLine(e.Message)); }
    }

    private static void StartPostfix(MatchPlaybackController __instance)
    {
        try
        {
            _ctl = __instance;
            if (Live) return;
            Live = true;
            SaveLoad.MatchBegins();
            try { ContinueCard.Cut("a match"); } catch { }
            _since = _minuteAt = Time.realtimeSinceStartup;
            _checkAt = _since + 0.5f;
            Minute.Clear(); Whole.Clear();
            try { Projection.GiveBackEarly(); } catch { }   // 0.7.63: no FM graph left hidden while the game-world work pauses
            try { KeyFindings.DropLeague("a match started"); } catch { }   // 0.7.84: the clubs' figures change with it
            if (_notes++ < 20) Out.Line("match: on (FM's match started): Outlier runs only its match work until it ends");
        }
        catch { }
    }

    private static void EndPrefix(MatchPlaybackController __instance)
    {
        try { if (Live && (_ctl == null || _ctl.Pointer == __instance.Pointer)) End("FM closed the match"); } catch { }
    }

    private static void End(string why)
    {
        if (!Live) return;
        Live = false;
        _ctl = null;
        EndedAt = Time.realtimeSinceStartup;
        try { KeyFindings.DropLeague("a match ended"); } catch { }   // 0.7.84
        try { Youth.Stale("a match ended"); } catch { }   // 0.7.85: FM plays the day's other games with it
        if (_notes++ < 20)
            Out.Line($"match: off ({why}) after {(Time.realtimeSinceStartup - _since) / 60f:0.0} min; whole match: {Whole.Text()}");
    }

    // First in every Probe.Tick: is the match still there?
    public static void Tick(float now)
    {
        if (!Live || now < _checkAt) return;
        _checkAt = now + 0.5f;
        bool alive;
        try { alive = _ctl != null && !_ctl.WasCollected && _ctl.isActiveAndEnabled; }
        catch { alive = false; }
        if (!alive) End("the match controller is gone or disabled"); else Scale();
    }

    // From Probe.EndFrame while a match is on: dt = the game frame that just ended, prevOutMs = Outlier's work in it.
    public static void Frame(float dt, double prevOutMs, double outMs, Func<string> top)
    {
        if (!Live) return;
        Minute.Add(dt, prevOutMs, outMs, top);
        Whole.Add(dt, prevOutMs, outMs, top);
        float now = Time.realtimeSinceStartup;
        HighlightPace.Frame(dt, now);
        CrowdKeep.Frame(now);
        if (now - _minuteAt < 60f) return;
        if (_minuteNotes++ < 20) Out.Line($"perf: match minute {(now - _since) / 60f:0}: {Minute.Text()}");
        Minute.Clear();
        _minuteAt = now;
    }
}
