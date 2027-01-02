using System;
using HarmonyLib;
using SI.Bindable;

namespace Outlier;

// 0.10.17: whether FM is still answering what the screens ask. FM keeps two counts for its own profiler, changed as an ask
// is opened, answered or let go, and hands them on at the end of every round of its bindings (Bindings.Metric.Update, read
// in 27.2.1): they are added up here just before. Nothing is walked and nothing asked. Without it (another FM version)
// Known stays false and a screen goes by its tables alone.
internal static class Flow
{
    public static bool Known { get; private set; }
    public static bool Active { get; private set; }     // something was asked or answered since the last frame
    public static int Pending { get; private set; }     // open asks without an answer, from an unknown start
    public static int Calm { get; private set; }        // the same when it last stood still
    private static bool _moved;
    private static int _still;

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(Bindings.Metric), nameof(Bindings.Metric.Update)), prefix: new HarmonyMethod(typeof(Flow), nameof(Before)));
        }
        catch (Exception e) { Out.Line("flow: FM's open asks can't be followed, screens are shown by their tables: " + Hover.FirstLine(e.Message)); }
    }

    private static bool _failed;
    private static void Before()
    {
        EditSearchOwn.Round(); EditSearchGroups.Round(); EditSearchCompare.Round(); EditSearchStill.Round(); SearchGroups.Round();      // what this round brought is on the screen with this frame
        if (_failed) return;
        try
        {
            int data = Bindings.Metric.s_openPendingDataDelta;
            if (data != 0) { Pending += data; _moved = true; }
            else if (Bindings.Metric.s_openChannelDelta != 0) _moved = true;
            Known = true;
        }
        catch (Exception e) { _failed = true; Known = false; Out.Line("flow: off: " + Hover.FirstLine(e.Message)); }
    }

    // once a frame, before anything reads it
    public static void Tick()
    {
        Active = _moved;
        _moved = false;
        if (Active) _still = 0;
        else if (++_still == 6) Calm = Pending;
    }
}
