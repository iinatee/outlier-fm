using System;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// 0.21 (log of 0.21.0, 24 Dec 2026: two NullReferenceExceptions as FM closed from Last Match). As FM closes it empties its subsystems first
// (InitSubsystems.Deinitialise -> GameSubsystems.Clear) and takes the open page apart after that: a chart and a layout grid then ask for the
// subsystem that holds the bindings, which is gone (SICartesianChart.ReleaseChartPointsScope, BindableGridLayoutElement.UnbindPageAvailability).
// It is FM's own order, with Outlier or without. There is nothing left to let go of by then, so a switch doesn't try.
internal static class Closing
{
    private static bool _cleared, _said;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(GameSubsystems), nameof(GameSubsystems.Clear)), prefix: new HarmonyMethod(typeof(Closing), nameof(ClearPrefix)));
        foreach (var m in new[] { nameof(BindableSwitchElement.UnbindFromData), nameof(BindableSwitchElement.ElementVisibilityChanged) })
            h.Patch(AccessTools.Method(typeof(BindableSwitchElement), m), prefix: new HarmonyMethod(typeof(Closing), nameof(SwitchPrefix)) { priority = Priority.First });
    }

    // FM has let go of its bindings as a whole. Looked up only once FM has begun to empty its subsystems: until then this is one flag.
    internal static bool Gone
    {
        get
        {
            if (!_cleared) return false;
            try { var map = GameSubsystems.s_typeToSubsystem; return map == null || !map.ContainsKey(Il2CppType.Of<BindingSubsystem>()); }
            catch { return false; }
        }
    }

    private static void ClearPrefix() => _cleared = true;

    private static bool SwitchPrefix()
    {
        if (!_cleared || !Gone) return true;
        if (!_said) { _said = true; Out.Line("closing: FM's bindings are gone, its page is left as it stands"); }
        return false;
    }
}
