using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The scroll wheel on the player's profile. The page scrolls, and so does the list in each of its lower tiles (season, career, form,
// training): a page on the move brought a list under the pointer, and the list took the next turn. Which of them gets a turn:
// PageHold.cs. FM's own code still does the scrolling, at its own pace.
internal static class PageWheel
{
    private const string Page = "PlayerReport", On = "olr-page-wheel";     // a mark on the element: FM's addresses are used again

    private static readonly PageHold Hold = new();
    private static EventCallback<WheelEvent> _listen;
    private static Action<WheelEvent> _keep;
    private static bool _bad, _told;

    // FM opened a screen (Fade's hook)
    public static void Opened(VisualElement screen)
    {
        if (_bad || screen == null) return;
        try
        {
            for (int i = 0; i < 4 && screen.name != Page; i++) if ((screen = screen.hierarchy.parent) == null) return;
            if (screen.name != Page || screen.ClassListContains(On)) return;
            if (_listen == null)
            {
                _keep = Turned;
                _listen = DelegateSupport.ConvertDelegate<EventCallback<WheelEvent>>(_keep);
            }
            screen.RegisterCallback<WheelEvent>(_listen, TrickleDown.TrickleDown);
            screen.AddToClassList(On);
        }
        catch (Exception e) { Off(e); }
    }

    private static void Turned(WheelEvent e)
    {
        try
        {
            float way = e.delta.y;
            if (way == 0) return;
            ScrollView page = null;
            bool list = false, moves = false, inner = false;
            int i = 0;
            for (var at = e.target?.TryCast<VisualElement>(); at != null && i < 80 && !at.ClassListContains(On); at = at.hierarchy.parent, i++)
            {
                var view = at.TryCast<ScrollView>();
                var bar = view?.verticalScroller;
                if (bar == null || bar.highValue - bar.lowValue < 0.5f) continue;
                if (page != null) { inner = true; list |= moves; }                // the one before was a list: the page is the outermost
                page = view;
                moves = PageHold.Moves(bar.value, bar.lowValue, bar.highValue, way);
            }
            if (page == null) return;
            var p = e.mousePosition;
            if (!Hold.Page(list, moves, p.x, p.y, Time.realtimeSinceStartup) || !inner) return;
            page.OnScrollWheel(e);
            e.StopPropagation();
            if (!_told) { _told = true; Out.Line("pagewheel: the profile kept the wheel over a list"); }
        }
        catch (Exception x) { Off(x); }
    }

    private static void Off(Exception e) { _bad = true; Out.Line("pagewheel: off: " + e.Message); }
}
