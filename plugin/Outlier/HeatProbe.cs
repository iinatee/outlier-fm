using System;
using System.Text;
using FM.UI;
using HarmonyLib;
using SI.Core;
using UnityEngine.UIElements;

namespace Outlier;

// Team heat map (Nathan 14 Dec 19:38: "whole-team heat maps ... available within the game but only for players").
// Probe first: what FM's heat map binds and how its grid is held, logged the first few times any heat map gets data
// ("heatprobe:"). No drawing, no work outside FM's own data-changed call; at most 4 reports.
internal static class HeatProbe
{
    private static int _n;

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(FMHeatMap), "OnBindingDataValueChanged"),
                postfix: new HarmonyMethod(typeof(HeatProbe), nameof(DataPostfix)));
            Out.Line("heatprobe: watching FM heat maps (first 4 data changes are logged)");
        }
        catch (Exception e) { Out.Line("heatprobe: could not hook: " + e.Message); }
    }

    private static void DataPostfix(FMHeatMap __instance)
    {
        if (_n >= 4) return;
        _n++;
        var sb = new StringBuilder("heatprobe: #" + _n);
        void Try(string what, Func<string> f) { try { sb.Append(" | ").Append(what).Append(' ').Append(f()); } catch (Exception e) { sb.Append(" | ").Append(what).Append(" ERR ").Append(e.Message); } }
        Try("path", () => __instance.DataBinding?.ToString() ?? "null");
        Try("lenPath", () => __instance.GridCellsAlongLengthBinding?.ToString() ?? "null");
        Try("widPath", () => __instance.GridCellsAcrossWidthBinding?.ToString() ?? "null");
        Try("cells", () => $"{__instance.m_gridCellsAlongLength}x{__instance.m_gridCellsAcrossWidth}");
        Try("key", () => __instance.m_bindingDataKey.ToString());
        Try("grid", () =>
        {
            var g = __instance.m_gridData;
            if (g == null) return "null";
            var s = g.GetType().FullName;
            // a few values if it is an array/list of numbers
            // FM's grid is an IL2CPP array the interop can't type (likely float[,]): read its header and values raw.
            // Il2CppArray (64-bit): 16 header, bounds* at 16, max_length at 24, data at 32; bounds = {u64 length, i32 lower} each.
            try
            {
                IntPtr p = g.Pointer;
                IntPtr klass = Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(p);
                string cname = System.Runtime.InteropServices.Marshal.PtrToStringAnsi(Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_name(klass)) ?? "?";
                s += " il2cpp " + cname;
                if (!cname.Contains("[")) return s;
                IntPtr bounds = System.Runtime.InteropServices.Marshal.ReadIntPtr(p, 16);
                long max = System.Runtime.InteropServices.Marshal.ReadInt64(p, 24);
                s += $" max_length {max}";
                if (bounds != IntPtr.Zero)
                {
                    long d0 = System.Runtime.InteropServices.Marshal.ReadInt64(bounds, 0), d1 = System.Runtime.InteropServices.Marshal.ReadInt64(bounds, 16);
                    s += $" dims {d0}x{d1}";
                }
                if (max > 0 && max < 100000)
                {
                    double sum = 0; float mx = float.MinValue; int nz = 0;
                    var first = new StringBuilder();
                    for (int i = 0; i < max; i++)
                    {
                        float v = BitConverter.Int32BitsToSingle(System.Runtime.InteropServices.Marshal.ReadInt32(p, 32 + 4 * i));
                        sum += v; if (v > mx) mx = v; if (v != 0) nz++;
                        if (i < 12) first.Append(v.ToString("0.###")).Append(' ');
                    }
                    s += $" as float32: sum {sum:0.###} max {mx:0.###} nonzero {nz}; first {first}";
                }
            }
            catch (Exception e) { s += " raw read failed " + e.Message; }
            return s;
        });
        Try("ctx", () =>
        {
            var parts = new StringBuilder();
            foreach (var n in new[] { "player", "heatmap", "match", "fixture", "team", "value", "binding" })
            {
                var v = Fm.Context(__instance, n, out var where, true);
                if (v != null) parts.Append(n).Append('=').Append(Fm.Describe(v)).Append(" @").Append(where).Append("; ");
            }
            return parts.ToString();
        });
        Try("up", () =>
        {
            var p = new StringBuilder();
            VisualElement e = __instance;
            for (int i = 0; i < 10 && e != null; i++, e = e.hierarchy.parent) p.Append('#').Append(e.name).Append('[').Append(e.GetType().Name).Append("] < ");
            return p.ToString();
        });
        Try("size", () => $"{__instance.layout.width:0}x{__instance.layout.height:0}");
        Out.Line(sb.ToString());
        if (_n == 1) { try { Outlier.Dump.Now("heatmap", __instance.hierarchy.parent?.hierarchy.parent ?? __instance); } catch { } }
    }
}
