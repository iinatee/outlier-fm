using System.Collections.Generic;

namespace Outlier;

// What is known of one of FM's message views. Up: FM's own word that its page is the one turned to; null where FM doesn't say
internal struct PortalSight
{
    public bool? Up; public bool Shown, Visible, Inside; public float Opacity, X, Y; public int Pages;
    public readonly bool Seen => Shown && Visible && Inside && Opacity > 0.01f;
    public override readonly string ToString() => $"{(Up == true ? "up" : Up == false ? "not up" : "up not said")} of {Pages}, {(Shown ? "laid out" : "off")}{(Visible ? "" : ", hidden")}{(Inside ? "" : ", outside")}, opacity {Opacity:0.00}, at {X:0},{Y:0}";
}

internal static class PortalPick
{
    // The one FM has turned to, one that can be seen before one that can't. Without FM's word, or where none of them is said to be up, the last that can be seen: it lies on
    // top. -1: none
    internal static int Of(List<PortalSight> all)
    {
        int up = -1, seen = -1; bool told = all.Exists(s => s.Up == true);
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i]; if (!s.Shown || told && s.Up == false) continue;
            if (s.Up == true) { if (up < 0 || s.Seen && !all[up].Seen) up = i; }
            else if (s.Seen) seen = i;
        }
        // another tool's view may still stand under it, with a page of its own turned to
        return up >= 0 && (all[up].Seen || seen < 0) ? up : seen;
    }
}
