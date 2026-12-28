using System;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.41.0 (Nathan 27 Dec 2026, on 0.41: "Still slower to FM's screens"): the tenth of a second FM does nothing in.
//
// Before FM turns a page on, it waits for all its parts to say that they are ready, 0.1 s at most (UISectionTracking), and then turns it on all the same. Most pages have a
// part that never says so: in his log Messages, Squad, Fixtures, News, Scouting, a player's page and more were all there 0.105 to 0.115 s after FM had begun on them, with
// nothing done meanwhile; those that do say it take 0.035 to 0.07 s. FM has a number of its own that all those waits are multiplied by (TimeoutScale, 1). It is Scale from
// the moment a page is asked for until FM has it, and then as it was. Nothing of FM's code is changed by it. A page is out of sight until it is filled in any case (Fade),
// so what comes later than that isn't seen coming. Not in a match, and not where a picture of the page is up: there FM's long frame may come late.
// [Views] ShortWaits. Log: "openwait:".
internal static class OpenWait
{
    internal const float Scale = 0.45f, Most = 1f;
    private static float _was = 1f, _since;
    private static bool _broken;
    private static int _notes;

    internal static bool On { get; private set; }

    // FM is asked for a page
    internal static void Begin()
    {
        if (_broken || !Settings.On("ShortWaits") || !Fade.HoldsPages || ContinueCard.On || Closing.Gone) return;
        try
        {
            _since = Time.realtimeSinceStartup;
            if (On) return;
            float was = UISectionTracking._TimeoutScale_k__BackingField;
            if (!(was > Scale && was < 100f)) return;                  // it is shorter already
            _was = was; On = true; UISectionTracking._TimeoutScale_k__BackingField = was * Scale;
            if (_notes++ == 0) Out.Line($"openwait: FM's wait for a page's parts is {Scale * 100:0} % of its own while a page opens (its number was {was:0.##})");
        }
        catch (Exception x) { Fail(x); }
    }

    // FM has it (Fade, for every panel FM announces)
    internal static void Opened(VisualElement element)
    {
        if (!On) return;
        try { int up = 0; for (var a = element?.hierarchy.parent; a != null && up < 6; a = a.hierarchy.parent, up++) if (a.name is "MenuBody" or "ReportBody" or "Report") { End(); return; } }
        catch (Exception x) { Fail(x); }
    }

    internal static void Tick(float now) { if (On && now - _since > Most) End(); }

    internal static void End()
    {
        if (!On) return;
        On = false;
        try { UISectionTracking._TimeoutScale_k__BackingField = _was; } catch (Exception x) { Fail(x); }
    }

    private static void Fail(Exception x)
    {
        _broken = true; On = false;
        try { UISectionTracking._TimeoutScale_k__BackingField = _was; } catch { }
        Out.Line("openwait: off for this session: " + Hover.FirstLine(x.Message));
    }
}
