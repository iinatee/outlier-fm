using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using FM.Graphics;
using SI.Core;
using UnityEngine;

namespace Outlier;

// After 0.35 (Nathan on the match at 120, 144 and 180: "Mid-highlight seems capped at ~110fps. Big strain on the graphics card"): the log gave whole
// minutes only, highlight and match page together. Now each highlight says how many frames a second it was drawn at, how even they were, and how
// long the processor and the graphics card needed for one, where Unity knows; and each match begins with FM's own 3D settings. Only the log: nothing
// is set here. After 0.39.1 (Nathan: the crowd "seem to be the FPS bottleneck") a change of FM's 3D settings during a highlight begins a new count,
// and each line says what was set: with and without the crowd, anti-aliasing or Radiant GI can be compared.
internal static class HighlightPace
{
    private const float Least = 3f, Sample = 0.25f, Settle = 2f;
    private static bool _in, _off, _blind; private static int _notes, _frames, _over; private static float _sum, _next, _told = -1, _longest;
    private static int _asked; private static double _cpu, _render, _gpu; private static Il2CppStructArray<FrameTiming> _one;
    private static URPQualityManager _fm; private static string _set = ""; private static float _look, _from;

    // Every frame of a match
    internal static void Frame(float dt, float now)
    {
        if (_off) return;
        try
        {
            if (_told < MatchMode.EndedAt || _told < 0) { _told = now; _set = Threes(); Say(_set); }
            if (now - MatchGround.HighlightAt < 0.1f)
            {
                if (!_in) { _in = true; _set = Threes(); _look = now + Sample; Fresh(now); return; }
                // FM builds the crowd again after a change: not counted
                if (now >= _look) { _look = now + Sample; string set = Threes(); if (set != _set) { if (_sum >= Least) Say(Text()); _set = set; Fresh(now + Settle); } }
                if (now < _from) return;
                _frames++; _sum += dt; if (dt > _longest) _longest = dt; if (dt > 1.5f / Display.Rate(true)) _over++;
                if (now >= _next && !_blind) { _next = now + Sample; Times(); }
            }
            else if (_in) { _in = false; if (_sum >= Least) Say(Text()); }
        }
        catch (Exception e) { _off = true; Say("off for this session: " + Hover.FirstLine(e.Message)); }
    }

    private static void Fresh(float from) { _from = from; _frames = _over = _asked = 0; _sum = _longest = 0; _cpu = _render = _gpu = 0; _next = from + Sample; }

    private static string Text() => FormattableString.Invariant($"a highlight of {_sum:0} s: {_frames / _sum:0} frames a second, {100f * _over / _frames:0}% of them late, the longest {_longest * 1000:0} ms; ") +
        (_asked == 0 ? "Unity gives no times for the processor and the card" : FormattableString.Invariant($"a frame took the game {_cpu / _asked:0.0} ms, its drawing thread {_render / _asked:0.0} ms, the graphics card {_gpu / _asked:0.0} ms")) + "; " + _set;

    private static void Times()
    {
        try
        {
            _one ??= new Il2CppStructArray<FrameTiming>(1);
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, _one) < 1) return;
            var t = _one[0]; if (t.gpuFrameTime <= 0 && t.cpuMainThreadFrameTime <= 0) return;
            _asked++; _cpu += t.cpuMainThreadFrameTime; _render += t.cpuRenderThreadFrameTime; _gpu += t.gpuFrameTime;
        }
        catch (Exception e) { _blind = true; Say("no times: " + Hover.FirstLine(e.Message)); }
    }

    // As they are now (URPQualityManager, 27.2.1), also while Preferences only tries one out. FM's ready-made tiers: 0 High (8 samples a dot, Radiant GI), 1 Balanced (4), 2 Low (2),
    // 3 Very low (no people in the stands); -1 own choices. The numbers are FM's own, 0 the least of each
    private static string Threes()
    {
        if (_fm == null || _fm.WasCollected) _fm = GameSubsystems.Get<IURPQualityManager>()?.TryCast<URPQualityManager>();
        string s = $"at most {Display.Rate(true)}, FM's 3D quality {(_fm == null ? "not known" : ((int)_fm.m_liveQualityTier).ToString())}, {Screen.width} x {Screen.height}";
        return _fm == null || (int)_fm.m_liveQualityTier != -1 ? s : FormattableString.Invariant($"{s}: crowd {(int)_fm.m_customCrowd}, anti-aliasing {(int)_fm.m_customMSAA}, Radiant GI {_fm.m_customRadiantGI}, shadows {(int)_fm.m_customShadows}, meshes {(int)_fm.m_customMeshes}, textures {(int)_fm.m_customTextures}, scale {_fm.m_customRenderScale:0.##}");
    }
    private static void Say(string s) { if (_notes++ < 80) Out.Line("highlight: " + s); }
}
