using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-D09 part 2 (attempt 2). Verdict chips ("Performing much better than average") in narrow tiles cut their
// text. The datahub-look.uss wrap rule (0.7.38) did not take on the Portal DATA HUB tile (B10/09), so the chip
// label is wrapped inline here, and its chip may grow in height. The first chip seen is dumped (d09-chip) so the
// USS rule can be put right. Verdict chips are Data's (ownership.md); nothing else is touched. Logged as "chip:".
internal static class ChipWrap
{
    private static readonly HashSet<IntPtr> Done = new();
    private static int _notes;

    public static bool Wants(VisualElement e) => e.name == "Label" && e.parent != null && e.parent.ClassListContains("data_display-string-thematic-accent");

    public static void Notice(VisualElement label)
    {
        if (Done.Contains(label.Pointer)) return;
        var te = label.TryCast<TextElement>();
        if (te == null) return;
        string txt = Fm.Text(te.text ?? "");
        if (!txt.StartsWith("Performing", StringComparison.OrdinalIgnoreCase)) return;
        float w = te.layout.width;
        if (float.IsNaN(w) || w < 20) return;   // not laid out yet: next census pass
        if (Done.Count > 300) Done.Clear();
        Done.Add(label.Pointer);
        var chip = label.parent;
        var rs = te.resolvedStyle;
        if (_notes++ < 6)
            Out.Line($"chip: '{txt}' label {te.layout.width:0}x{te.layout.height:0} ws {rs.whiteSpace}, chip {chip.layout.width:0}x{chip.layout.height:0} in #{chip.parent?.name}");
        if (_notes == 1) Dump.Now("d09-chip-2", chip.parent?.parent ?? chip);
        // 0.7.40 (attempt 3, B11 dump d09-chip): the label wrapped but stayed 15.8 tall (Yoga measured it at its
        // one-line basis 166.7, then shrank it to 145.7 without measuring again), and the chip and its four
        // wrappers up to #performance-feedback_Frame carry flex-basis 25.19, which fixes their height in the
        // column. So: the label gets its laid-out width as a FIXED width (measured at that width, so its
        // height is two lines), and the chip and its wrappers get basis/height auto.
        te.style.whiteSpace = WhiteSpace.Normal;
        te.style.textOverflow = TextOverflow.Clip;
        te.style.width = w;
        te.style.flexShrink = 0;
        te.style.flexBasis = StyleKeyword.Auto;
        chip.style.height = StyleKeyword.Auto;
        chip.style.minHeight = 24;
        chip.style.paddingTop = 3; chip.style.paddingBottom = 3;
        int n = 0;
        for (var a = (VisualElement)chip; a != null && n < 8 && a.name != "performance-feedback_Frame"; a = a.hierarchy.parent, n++)
        {
            a.style.flexBasis = StyleKeyword.Auto;
            a.style.height = StyleKeyword.Auto;
            a.style.flexShrink = 0;
        }
    }
}
