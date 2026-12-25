using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SI.Core;
using UnityEngine;

namespace Outlier;

// After 0.35 (Nathan on the match at 120, 144 and 180: "Mid-highlight seems capped at ~110fps. Big strain on the graphics card"): the log gave whole
// minutes only, highlight and match page together. Now each highlight says how many frames a second it was drawn at, how even they were, and how
// long the processor and the graphics card needed for one, where Unity knows; and each match begins with FM's own 3D settings. Only the log: nothing
// is set here.
internal static class HighlightPace
{
    private const float Least = 3f, Sample = 0.25f;
    private static bool _in, _off, _blind; private static int _notes, _frames, _over; private static float _sum, _next, _told = -1, _longest;
    private static int _asked; private static double _cpu, _render, _gpu; private static Il2CppStructArray<FrameTiming> _one;

    // Every frame of a match
    internal static void Frame(float dt, float now)
    {
        if (_off) return;
        try
        {
            if (_told < MatchMode.EndedAt || _told < 0) { _told = now; Say(Threes()); }
            if (now - MatchGround.HighlightAt < 0.1f)
            {
                if (!_in) { _in = true; _frames = _over = _asked = 0; _sum = _longest = 0; _cpu = _render = _gpu = 0; _next = now + Sample; return; }
                _frames++; _sum += dt; if (dt > _longest) _longest = dt; if (dt > 1.5f / Display.Rate(true)) _over++;
                if (now >= _next && !_blind) { _next = now + Sample; Times(); }
            }
            else if (_in) { _in = false; if (_sum >= Least) Say(Text()); }
        }
        catch (Exception e) { _off = true; Say("off for this session: " + Hover.FirstLine(e.Message)); }
    }

    private static string Text() => FormattableString.Invariant($"a highlight of {_sum:0} s: {_frames / _sum:0} frames a second (chosen {Display.Rate(true)}), {100f * _over / _frames:0}% of them late, the longest {_longest * 1000:0} ms; ") +
        (_asked == 0 ? "Unity gives no times for the processor and the card" : FormattableString.Invariant($"a frame took the game {_cpu / _asked:0.0} ms, its drawing thread {_render / _asked:0.0} ms, the graphics card {_gpu / _asked:0.0} ms"));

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

    // As FM saved them (URPQualityManager, 27.2.1). Its ready-made tiers: 0 High (8 samples a dot, Radiant GI), 1 Balanced (4), 2 Low (2), 3 Very low; -1 own choices, -2 never chosen
    private static string Threes()
    {
        int tier = SaveSettings.GetInt("CurrentQualityTierSave", -2);
        string s = $"FM's 3D quality {tier}, {Screen.width} x {Screen.height}";
        return tier != -1 ? s : FormattableString.Invariant($"{s}: anti-aliasing {SaveSettings.GetInt("CustomTier.MSAAQuality", 1)}, scale {SaveSettings.GetFloat("CustomTier.RenderScale", 1):0.##}, shadows {SaveSettings.GetInt("CustomTier.ShadowQuality", 2)}, Radiant GI {SaveSettings.GetBool("CustomTier.RadiantGI", false)}");
    }
    private static void Say(string s) { if (_notes++ < 40) Out.Line("highlight: " + s); }
}
