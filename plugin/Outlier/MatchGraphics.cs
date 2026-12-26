using System;
using System.Collections.Generic;
using FM.Graphics;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;

namespace Outlier;

// Draws a match with what MatchGraphicsRule finds enough. Two values of FM's are written, both read by its renderer at every frame and neither saved by
// FM: the samples of the pipeline asset in use (m_MSAA), as FM's own PreviewMSAA does it, and "downsample" of the soft shadows' profile (Umbra). FM's settings,
// saved and on show under Custom, stay as chosen. Outside a match FM's samples are put back. The profile needs no way back there: it is looked at again
// whenever it is in use, and FM's two both come with full size. [Views] MatchGraphics = false leaves it all to FM. Log: "graphics:".
internal static class MatchGraphics
{
    private const string Pipeline = "Unity.RenderPipelines.Universal.Runtime.dll"; private const float Every = 0.25f;
    private static readonly Dictionary<IntPtr, int> Own = new();      // FM's samples of each ready-made quality, from before the first change
    private static URPQualityManager _fm; private static IntPtr _light; private static float _next; private static int _notes; private static bool _sought;

    // What is in force, for the log's count of each highlight
    internal static string Said { get; private set; } = "";

    internal static URPQualityManager Fm() => _fm = _fm == null || _fm.WasCollected ? GameSubsystems.Get<IURPQualityManager>()?.TryCast<URPQualityManager>() : _fm;

    internal static unsafe void Tick(float now)
    {
        bool live = MatchMode.Live;
        if (now < _next || !live && Said == "") return;
        _next = now + Every;
        var fm = Fm(); var asset = QualitySettings.renderPipeline; if (fm == null || asset == null) return;
        int* samples = (int*)Field(asset.Pointer, "m_MSAA"); float* size = (float*)Field(asset.Pointer, "m_RenderScale");
        if (samples == null || size == null) throw new MissingFieldException("the pipeline's samples or scale");
        bool custom = (int)fm.m_liveQualityTier == -1, lighter = Display.Graphics.Is("lighter");
        if (!Own.TryGetValue(asset.Pointer, out int own)) Own[asset.Pointer] = own = *samples;
        if (custom) own = (int)fm.m_customMSAA;
        int to = live ? MatchGraphicsRule.Samples(own, *size, lighter) : own;
        if (to is 1 or 2 or 4 or 8 && *samples != to) *samples = to;
        if (!live) { Said = ""; return; }

        bool half = MatchGraphicsRule.HalfShadows(*size, custom ? fm.m_customRadiantGI : (int)fm.m_liveQualityTier == 0, lighter);
        byte* down = Shadows(); if (down != null && *down != (half ? 1 : 0)) *down = (byte)(half ? 1 : 0);
        string said = FormattableString.Invariant($"{(lighter ? "Lighter" : "Full")}, {*samples} samples of FM's {own}, soft shadows {(down == null ? "not in use" : half ? "at half size" : "at full size")}");
        if (said == Said) return;
        Said = said; if (_notes++ < 60) Out.Line(FormattableString.Invariant($"graphics: {said}, scale {*size:0.##}"));
    }

    // The mark in the profile of the light whose soft shadows are drawn now; null without one
    private static unsafe byte* Shadows()
    {
        if (!_sought)
        {
            _sought = true; IntPtr c = IL2CPP.GetIl2CppClass(Pipeline, "Umbra", "UmbraRenderFeature");
            if (c != IntPtr.Zero) _light = IL2CPP.il2cpp_class_get_field_from_name(c, "settings");
            if (_light == IntPtr.Zero) Out.Line("graphics: FM's soft shadows not found");
        }
        if (_light == IntPtr.Zero) return null;
        IntPtr light = IntPtr.Zero; IL2CPP.il2cpp_field_static_get_value(_light, &light); if (light == IntPtr.Zero) return null;
        IntPtr* profile = (IntPtr*)Field(light, "profile");
        return profile == null || *profile == IntPtr.Zero ? null : (byte*)Field(*profile, "downsample");
    }

    private static IntPtr Field(IntPtr of, string name)
    {
        IntPtr f = IL2CPP.il2cpp_class_get_field_from_name(IL2CPP.il2cpp_object_get_class(of), name);
        return f == IntPtr.Zero ? IntPtr.Zero : of + (int)IL2CPP.il2cpp_field_get_offset(f);
    }
}
