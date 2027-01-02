using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's one frame for everything that comes up at the mouse, kept to the one tooltip that is shown in it (TipFrameRule says why), and a player card with
// its DATA panel drawn as large as the screen has room for. Called by Hover, ahead of FM's Show and with every card.
internal static class TipFrame
{
    private static int _notes, _fits;

    // Ahead of FM's Show. true: that tooltip is up already, FM only points the frame at another place
    internal static bool Before(Tooltip.Visuals vis, Tooltip tip)
    {
        if (vis == null || tip == null) return false;
        var active = vis.ActiveTooltip; bool up = vis.IsVisible;
        Empty(vis, up ? active?.Root : null);
        return up && active != null && active.Pointer == tip.Pointer;
    }

    // Everything but keep out of the frame, what Outlier added beside a point of a graph too (ScatterPop puts it back). The tooltip FM has down as the last one goes FM's own way: it is unbound, and can be shown again
    private static void Empty(Tooltip.Visuals vis, VisualElement keep)
    {
        var c = vis.m_contentContainer; if (c == null) return;
        int n = c.childCount; if (n == 0 || n == 1 && keep != null && c[0].Pointer == keep.Pointer) return;
        var held = new List<long>(n); for (int i = 0; i < n; i++) held.Add(c[i].Pointer.ToInt64());
        foreach (int i in TipFrameRule.Over(held, keep?.Pointer.ToInt64() ?? 0))
        {
            var e = c[i]; var last = vis.ActiveTooltip;
            if (last?.Root is { } r && r.Pointer == e.Pointer) vis.DisconnectCurrentTooltip();
            if (e.hierarchy.parent == null) continue;
            e.TryCast<BindingRoot>()?.Unbind(false);
            e.RemoveFromHierarchy();
        }
        if (_notes++ < 8) Out.Line($"tipframe: {n} in FM's pop-up frame before the next one, {c.childCount} now ({(keep != null ? "it was up" : "it had gone down by itself")})");
    }

    // The whole of a card with the DATA panel (less: how much lower it is than with all of it) as large as the screen has room for. now: it has been laid
    // out, so its own size counts. FM then moves it until it stands on the screen. true: its size has changed
    internal static bool Fit(Tooltip tip, float less, bool now)
    {
        var own = tip?.Root; var screen = own?.panel?.visualTree ?? tip?.panel?.visualTree; if (own == null || screen == null) return false;
        float w = TipFrameRule.Wide, h = TipFrameRule.High - less;
        if (now && own.layout is var l && l.width > 200 && l.height > 200) { w = l.width; h = l.height; }
        var room = screen.layout; float rw = room.width, rh = room.height;
        // FM's layer over the screen, less the edge it keeps at the top and at the left
        if (Tooltip.Visuals.s_floatingElement?.Root is { panel: not null } layer && layer.layout is var y && y.width > 200 && y.height > 200) { rw = y.width - layer.resolvedStyle.paddingLeft; rh = y.height - layer.resolvedStyle.paddingTop; }
        float k = TipFrameRule.Size(w, h, rw, rh), was = own.resolvedStyle.scale.value.x;
        if (k == 1f && !(was < 0.9995f)) return false;
        var s = own.style; float right = TipFrameRule.Less(w, k), foot = TipFrameRule.Less(h, k);
        if (Mathf.Abs(was - k) < 0.0005f && Mathf.Abs(own.resolvedStyle.marginBottom - foot) < 1f) return false;
        if (k == 1f) { s.scale = new StyleScale(StyleKeyword.Null); s.transformOrigin = new StyleTransformOrigin(StyleKeyword.Null); s.marginRight = s.marginBottom = new StyleLength(StyleKeyword.Null); }
        else
        {
            s.transformOrigin = new StyleTransformOrigin(new TransformOrigin(0, 0, 0)); s.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(k, k, 1)));
            s.marginRight = right; s.marginBottom = foot;
        }
        if (_fits++ < 6) Out.Line($"tipframe: a player card of {w:0}x{h:0} on {rw:0}x{rh:0}: drawn at {k:0.000}");
        return true;
    }

    // Once the card stands: one tooltip in the frame, DATA under the card, all of it on the screen. false: DATA stood over it
    private static int _stood;
    internal static bool Stands(Tooltip tip, VisualElement card, VisualElement data)
    {
        var vis = Tooltip.s_visuals; var c = vis?.m_contentContainer; if (c == null) return true;
        if (c.childCount > 1 && vis.IsVisible && vis.ActiveTooltip?.Pointer == tip.Pointer) Empty(vis, tip.Root);
        var g = card.worldBound; var d = data.worldBound; bool under = TipFrameRule.Under(g.yMax, d.yMin);
        var all = c.worldBound; var screen = c.panel.visualTree.worldBound; bool on = all.yMin >= screen.yMin - 1 && all.yMax <= screen.yMax + 1 && all.xMin >= screen.xMin - 1 && all.xMax <= screen.xMax + 1;
        if (!under || !on ? _notes++ < 16 : _stood++ < 4)
            Out.Line($"tipframe: {(under ? "DATA under the card" : "DATA NOT UNDER THE CARD")}: card {g.yMin:0} to {g.yMax:0}, DATA {d.yMin:0} to {d.yMax:0}; all of it {all.x:0},{all.y:0} {all.width:0}x{all.height:0} on {screen.width:0}x{screen.height:0}{(on ? "" : ", NOT ALL ON THE SCREEN")}");
        return under;
    }
}
