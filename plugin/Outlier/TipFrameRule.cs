using System;
using System.Collections.Generic;

namespace Outlier;

// What may stand in FM's one pop-up frame, and how large a player card is drawn in it (TipFrame, Hover). Pure, so it is tested
// without the game.
//
// Owner 2 Jan 2027 11:08, in a match: "Data should never be above". FM has a single frame for everything that comes up at the mouse,
// and moves a tooltip's content into it. It takes the last one out again only if the frame is still up when the next one is shown
// (Tooltip.Visuals.Show). A frame that went down by itself keeps it: whenever what was pointed at leaves the screen, as the rows
// of a match do with every change. Then two cards' contents are in the frame, one over the other, and the DATA panel stood in the
// first, which had emptied by then. A card left in there also can't be shown itself (CanShowTooltip): a hover that brings nothing.
internal static class TipFrameRule
{
    // The places in the frame that are to be emptied (held: what is in it, in order). keep: the content of the tooltip that is up, which
    // FM takes out itself when the next one comes; 0: the frame is down, so nothing in it is wanted
    public static List<int> Over(IReadOnlyList<long> held, long keep)
    {
        var l = new List<int>();
        for (int i = held.Count - 1; i >= 0; i--) if (keep == 0 || held[i] != keep) l.Add(i);      // from the end: the places before stay right
        return l;
    }

    // The card, the DATA panel under it and FM's edge round both, as they are laid out: 1,156 x 664, 236 and the gap, 18
    public const float Wide = 1175f, High = 922f, Clear = 2f;

    // How large the whole of it is drawn so that nothing leaves the screen: 1, or less where the screen has less room than it takes (a larger
    // Interface Scaling). FM moves a pop-up up and to the side until it stands on the screen, but what is taller than the
    // screen would lose its foot, which is DATA
    public static float Size(float w, float h, float roomW, float roomH)
    {
        if (!(w > 1) || !(h > 1) || !(roomW > 100) || !(roomH > 100)) return 1f;      // not laid out yet
        float k = Math.Min((roomW - Clear) / w, (roomH - Clear) / h);
        return w <= roomW && h <= roomH ? 1f : Math.Max(0.5f, (float)Math.Floor(k * 1000f) / 1000f);
    }

    // What the layout gives up at the right and at the foot of something drawn smaller from its top left corner
    public static float Less(float size, float k) => -(size - size * k);

    // DATA stands under the card: its top isn't over the card's foot
    public static bool Under(float cardFoot, float dataTop) => float.IsNaN(cardFoot) || float.IsNaN(dataTop) || dataTop >= cardFoot - 1f;
}
